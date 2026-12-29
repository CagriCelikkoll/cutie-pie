using System;
using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CutiePie.Salon
{
    /// <summary>
    /// Round boyunca müşteri üretir. İki deneme arası süre LevelData.spawnIntervalCurve'den okunur
    /// (X: round ilerlemesi 0-1, Y: saniye).
    /// Bekleyen sınırı: siparişini bekleyen müşteri sayısı SalonSettings.GetWaitingCustomerLimit'e ulaştıysa o deneme atlanır.
    /// Kapıda bekleme (G41): boş ve temiz masa yoksa müşteri kapının önünde bekler (en fazla SalonSettings.doorQueueCapacity);
    /// kuyruk doluysa o deneme atlanır. Bekleme yerleri girişe göre SalonSettings.GetDoorQueueOffset'ten gelir.
    /// Her karede önce kuyruk işlenir: boşalan masa sıradaki ilk müşteriye verilir (yeni gelenden önce), sipariş o anda seçilir.
    /// Kuyruktan çıkan (masaya giden veya sabrı bitip giden) müşterinin arkasındakiler öne yürür.
    /// Sabır CustomerTypeData.patienceTiers'tan, süresi dolarak biten round sayısına göre gelir; sayı round başında bir kez okunur.
    /// SalonRound, RoundStarted'da StartSpawning, RoundEnded'da StopSpawning çağırır.
    /// Stok ayırma (G16): yeni müşteri bir pastayı ancak o pastanın serbest dilimi varsa ister.
    /// Serbest = stok − ayrılan; ayrılan = max(0, bekleyen sipariş − tezgâhtaki tepsilerdeki dilim).
    /// Bekleyen sipariş: yürüyen veya oturan (henüz teslim almamış) müşterilerin bu pastayı isteyenleri.
    /// Kapıda bekleyenin siparişi henüz olmadığı için dilim ayırmaz.
    /// Tepsideki dilim stoktan zaten düştüğü için bekleyen siparişlerden biri onunla karşılanmış sayılır.
    /// Hiçbir pastanın serbest dilimi yoksa müşteri yalnızca içecek ister.
    /// </summary>
    public class CustomerSpawner : MonoBehaviour
    {
        [SerializeField] private SalonSettings settings;
        [SerializeField] private TableManager tableManager;
        [SerializeField] private Customer customerPrefab;

        [Tooltip("Müşterilerin girip çıktığı nokta (sağ üst).")]
        [SerializeField] private Transform entrance;

        [Tooltip("Oluşturulan müşterilerin konacağı boş nesne.")]
        [SerializeField] private Transform customerContainer;

        private LevelData level;
        private IShowcaseStock stock;
        private PrepCounter prepCounter;
        private Func<ProductData, bool> canOrderCake;
        private int completedRounds;
        private float elapsed;
        private float timeUntilNext;
        private int nextCustomerId = 1;

        // Kapıda bekleyenler, geliş sırasıyla (0 = en ön, ilk boşalan masa onundur).
        private readonly List<Customer> doorQueue = new List<Customer>();

        public bool IsSpawning { get; private set; }

        /// <summary>Şu an kapıda bekleyen müşteri sayısı.</summary>
        public int DoorQueueCount => doorQueue.Count;

        /// <summary>
        /// Önceki round'dan kalan müşterileri siler ve üretimi başlatır; ilk müşteri hemen denenir.
        /// showcaseStock: pasta stoğu (null ise pasta seçimi stoğa bakmaz). counter: tepsideki dilimler için (null olabilir).
        /// </summary>
        public void StartSpawning(LevelData levelData, IShowcaseStock showcaseStock, PrepCounter counter)
        {
            if (showcaseStock == null)
            {
                Debug.LogWarning("[CustomerSpawner] Vitrin stoğu verilmedi; müşteriler stoğa bakmadan pasta ister.", this);
            }

            stock = showcaseStock;
            prepCounter = counter;
            canOrderCake ??= HasFreeSlice;

            if (levelData == null || settings == null || tableManager == null || customerPrefab == null || entrance == null)
            {
                Debug.LogError("[CustomerSpawner] LevelData, SalonSettings, TableManager, Customer prefab'ı veya giriş atanmamış.", this);
                return;
            }

            if (settings.customerTypes.Count == 0)
            {
                Debug.LogError("[CustomerSpawner] SalonSettings.customerTypes boş.", this);
                return;
            }

            ClearCustomers();
            level = levelData;
            completedRounds = GameManager.Instance != null ? GameManager.Instance.Progress.CompletedRounds : 0;
            elapsed = 0f;
            timeUntilNext = 0f;
            IsSpawning = true;
        }

        public void StopSpawning() => IsSpawning = false;

        private void Update()
        {
            if (!IsSpawning)
            {
                return;
            }

            ServeDoorQueue();

            elapsed += Time.deltaTime;
            timeUntilNext -= Time.deltaTime;
            if (timeUntilNext > 0f)
            {
                return;
            }

            TrySpawn();
            timeUntilNext += CurrentInterval();
        }

        // Round ilerlemesi (0-1).
        private float RoundProgress => level.roundDurationSeconds > 0f ? Mathf.Clamp01(elapsed / level.roundDurationSeconds) : 1f;

        /// <summary>Round ilerlemesine göre eğriden okunan aralık; ayarlardaki en kısa süreden aşağı inmez.</summary>
        private float CurrentInterval()
        {
            float interval = level.spawnIntervalCurve != null ? level.spawnIntervalCurve.Evaluate(RoundProgress) : 0f;
            return Mathf.Max(settings.minSpawnIntervalSeconds, interval);
        }

        private void ClearCustomers()
        {
            doorQueue.Clear();
            if (customerContainer == null)
            {
                return;
            }

            for (int i = customerContainer.childCount - 1; i >= 0; i--)
            {
                // Destroy kare sonunda siler; hemen ayrılmazsa yeni round'un ilk denemesi bunları bekleyen müşteri sayar.
                Transform old = customerContainer.GetChild(i);
                old.SetParent(null);
                Destroy(old.gameObject);
            }
        }

        private void TrySpawn()
        {
            int limit = settings.GetWaitingCustomerLimit(RoundProgress);
            if (limit > 0 && CountWaitingCustomers() >= limit)
            {
                return;
            }

            // Boş masa yoksa müşteri kapıda bekler; kuyruk da doluysa bu deneme sessizce atlanır.
            bool hasTable = tableManager.TryGetRandomFreeTable(out Table table);
            if (!hasTable && doorQueue.Count >= settings.doorQueueCapacity)
            {
                return;
            }

            CustomerTypeData type = PickCustomerType();
            if (type == null)
            {
                return;
            }

            if (hasTable)
            {
                SpawnToTable(type, table);
            }
            else
            {
                SpawnAtDoor(type);
            }
        }

        private void SpawnToTable(CustomerTypeData type, Table table)
        {
            Vector3 entrancePosition = entrance.position;
            Customer customer = Instantiate(customerPrefab, entrancePosition, Quaternion.identity, customerContainer);

            // Masa aynı karede ayrılır; böylece iki müşteri aynı masayı seçemez.
            if (!table.Reserve(customer))
            {
                Destroy(customer.gameObject);
                return;
            }

            customer.Init(nextCustomerId++, type, type.GetPatienceSeconds(completedRounds), table, CreateOrder(), entrancePosition, settings);
        }

        private void SpawnAtDoor(CustomerTypeData type)
        {
            Vector3 entrancePosition = entrance.position;
            Customer customer = Instantiate(customerPrefab, entrancePosition, Quaternion.identity, customerContainer);
            Vector3 spot = GetQueuePosition(doorQueue.Count);
            doorQueue.Add(customer);
            customer.InitWaiting(nextCustomerId++, type, type.GetPatienceSeconds(completedRounds), spot, entrancePosition, settings);
        }

        private CustomerOrder CreateOrder() => CustomerOrder.Create(level, stock != null ? canOrderCake : null);

        private Vector3 GetQueuePosition(int slot) => entrance.position + (Vector3)settings.GetDoorQueueOffset(slot);

        /// <summary>
        /// Kapıdan ayrılanları (sabrı bitip giden, yok olan) kuyruktan çıkarır; boş masa oldukça sıradaki ilk müşteriyi
        /// masaya gönderir. Kuyruk değiştiyse kalanlar yeni bekleme yerlerine yürür.
        /// </summary>
        private void ServeDoorQueue()
        {
            if (doorQueue.Count == 0)
            {
                return;
            }

            int before = doorQueue.Count;
            doorQueue.RemoveAll(c => c == null || !c.IsWaitingAtDoor);
            bool changed = doorQueue.Count != before;

            while (doorQueue.Count > 0 && tableManager.TryGetRandomFreeTable(out Table table))
            {
                Customer customer = doorQueue[0];
                if (!table.Reserve(customer))
                {
                    break;
                }

                // Sipariş masa atandığı anda, o anki serbest stoğa göre seçilir.
                if (!customer.AssignTable(table, CreateOrder()))
                {
                    table.Release();
                    break;
                }

                doorQueue.RemoveAt(0);
                changed = true;
            }

            if (!changed)
            {
                return;
            }

            for (int i = 0; i < doorQueue.Count; i++)
            {
                doorQueue[i].MoveToQueueSpot(GetQueuePosition(i));
            }
        }

        // Pastanın ayrılmamış (serbest) dilimi var mı?
        private bool HasFreeSlice(ProductData cake)
        {
            int slices = stock.GetSlices(cake);
            if (slices <= 0)
            {
                return false;
            }

            int onTrays = prepCounter != null ? prepCounter.CountSlices(cake) : 0;
            int reserved = Mathf.Max(0, CountPendingOrders(cake) - onTrays);
            return slices - reserved > 0;
        }

        // Siparişini bekleyen müşteriler: masaya yürüyen, oturup bekleyen ve kapıdakiler. Yiyen ve giden sayılmaz.
        private int CountWaitingCustomers()
        {
            if (customerContainer == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < customerContainer.childCount; i++)
            {
                Customer customer = customerContainer.GetChild(i).GetComponent<Customer>();
                if (customer != null && (customer.State == CustomerState.WalkingIn || customer.State == CustomerState.Seated ||
                                         customer.State == CustomerState.WaitingAtDoor))
                {
                    count++;
                }
            }

            return count;
        }

        // Bu pastayı isteyip henüz teslim almamış (yürüyen veya oturan) müşteri sayısı.
        // Yeni müşteri Instantiate edildiği anda henüz Init almadığı için kendi siparişi sayılmaz.
        private int CountPendingOrders(ProductData cake)
        {
            if (customerContainer == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < customerContainer.childCount; i++)
            {
                Customer customer = customerContainer.GetChild(i).GetComponent<Customer>();
                if (customer == null || customer.Order == null || customer.Order.Cake != cake)
                {
                    continue;
                }

                if (customer.State == CustomerState.WalkingIn || customer.State == CustomerState.Seated)
                {
                    count++;
                }
            }

            return count;
        }

        private CustomerTypeData PickCustomerType()
        {
            CustomerTypeData type = settings.customerTypes[Random.Range(0, settings.customerTypes.Count)];
            if (type == null)
            {
                Debug.LogWarning("[CustomerSpawner] SalonSettings.customerTypes içinde boş eleman var.", this);
            }

            return type;
        }
    }
}
