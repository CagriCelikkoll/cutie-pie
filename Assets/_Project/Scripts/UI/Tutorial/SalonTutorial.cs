using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Salon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CutiePie.UI
{
    /// <summary>
    /// Salon'un ilk açılış rehberi (G34, G40: adım adım ve eylem bekleyen). Salon.unity'de SalonTutorial.prefab örneğinin
    /// kökündedir; sahne bağlantılarını "Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle" menüsü yapar.
    /// - Siparişi karşılanabilen ilk müşteri masasına oturunca (GameEvents.CustomerSeated) açılır; rehber gösterildiyse hiç
    ///   dinlemez. İstenen pasta ne stokta ne tepside ne de oyuncunun elindeyse sonraki müşteri beklenir. O sırada bir parça
    ///   sürükleniyorsa ya da tepsi yerine dönüyorsa bitmesi beklenir (vurgu tepsinin tezgâhtaki yerinde ölçülsün).
    ///   Stok uyarısı açıkken müşteri gelmediği için ikisi çakışmaz.
    /// - Gereken dilim rehber sırasında kalmazsa (ör. son dilim çöpe gitti) rehber gösterildi sayılmadan kapanır, zaman akar ve
    ///   siparişi karşılanabilen sonraki müşteride yeniden açılır.
    /// - Balonlar (her birinde yalnızca o yer açıktır; oyuncu doğru eylemi yapmadan geçilmez):
    ///   1) tepsi yığını, 2) tabak yığını, 3) vitrinde müşterinin istediği pastanın yuvası, 4) siparişteki içeceğin makinesi,
    ///   5) müşteri + tezgâhtaki tepsi (tepsi tutulabilsin diye ikinci delik), yedek: çöp kutusu + tepsi (yanlış parça),
    ///   son: vurgusuz "Harika!" (dokununca kapanır).
    ///   Aşçı + balon eylemin gideceği yeri kapatmaz (ScreenTutorial.SetKeepClear): hazırlık adımlarında hazırlama alanı
    ///   (tezgâhtaki tepsi dahil), teslimde masa ve tezgâh, yanlış parçada çöp kutusu ve tezgâh.
    /// - Adım sırası sayılmaz; her değişiklikte durumdan "ilk eksik adım" hesaplanır (ComputeStep). Böylece çöpe atınca geri
    ///   dönülür, siparişte pasta yoksa 2-3, hazır tepsi istasyonu tabaklı tepsi koyduysa 1-2 atlanır.
    ///   Dinlenen olaylar: PrepCounter.TraysChanged, Tray.ContentsChanged, GameEvents.CustomerServed (yeni olay yok).
    ///   Bir teslim aynı anda birkaç olay yayınladığı için (tezgâh boşalır, sonra servis) hesap LateUpdate'e ertelenir.
    /// - Rehber açıkken zaman durur: Time.timeScale = 0 (round süresi, sabır, müşteri üretimi, hazır tepsi istasyonu).
    ///   Sürüklemenin geri dönüşü gerçek zamanlıdır (DragItem). Fizik adımı da durduğu için taşınan parçaların collider'ları
    ///   her adım hesabında Physics2D.SyncTransforms ile eşitlenir (yoksa tezgâhtaki tepsi tutulamaz). SalonInput eylem bekleyen balonda açık, son balonda kilitlidir;
    ///   Mola düğmesi karartmanın altında kaldığı için açılamaz.
    ///   Yalnızca kendi yaptığını geri alır (zamanı o durdurduysa 1'e döndürür, girdiyi o kilitlediyse açar). Rehber kapanınca,
    ///   bileşen kapanınca ve aktif sahne değişince MUTLAKA geri alınır. "Atla" ve geri tuşu rehberi her adımda bitirir.
    /// </summary>
    [RequireComponent(typeof(ScreenTutorial))]
    public class SalonTutorial : MonoBehaviour
    {
        // Geri yüklenen zaman ölçeği (oyunun normal hızı; denge değeri değildir).
        private const float NormalTimeScale = 1f;

        // Balon sırası TutorialUIBuilder.SalonSteps ile aynıdır.
        private const int StepTray = 0;
        private const int StepPlate = 1;
        private const int StepCake = 2;
        private const int StepDrink = 3;
        private const int StepDeliver = 4;
        private const int StepWrong = 5;
        private const int StepDone = 6;

        [SerializeField] private ScreenTutorial tutorial;

        [Tooltip("Müşterinin masasını bulmak için.")]
        [SerializeField] private TableManager tableManager;

        [SerializeField] private TrayStack trayStack;
        [SerializeField] private PlateStack plateStack;

        [Tooltip("Tepsinin durduğu hazırlık tezgâhı.")]
        [SerializeField] private PrepCounter prepCounter;

        [Tooltip("Pasta vitrini (ProductShelf, kategori: pasta).")]
        [SerializeField] private ProductShelf cakeShelf;

        [Tooltip("İçecek makineleri (ProductShelf, kategori: içecek).")]
        [SerializeField] private ProductShelf drinkShelf;

        [SerializeField] private TrashBin trashBin;

        // Oturdu, rehberin açılması için eldeki parçanın bırakılması bekleniyor.
        private Customer waiting;
        private Customer customer;
        private Tray watchedTray;
        private bool flowActive;
        private bool served;
        private bool refreshPending;
        private bool pausedTime;
        private bool lockedInput;

        /// <summary>Rehber şu an ekranda mı?</summary>
        public bool IsOpen => tutorial != null && tutorial.IsOpen;

        private void Awake()
        {
            if (tutorial == null)
            {
                tutorial = GetComponent<ScreenTutorial>();
            }

            if (tableManager == null || trayStack == null || plateStack == null || prepCounter == null || cakeShelf == null ||
                drinkShelf == null || trashBin == null)
            {
                Debug.LogWarning("[SalonTutorial] Sahne bağlantıları eksik; 'Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle' " +
                                 "menüsünü çalıştırın. Eksik hedefler vurgulanmaz.", this);
            }
        }

        private void OnEnable()
        {
            if (tutorial != null && tutorial.Overlay != null)
            {
                tutorial.Overlay.Opened += HandleOpened;
                tutorial.Overlay.Closed += HandleClosed;
                tutorial.Overlay.StepChanged += HandleStepChanged;
            }

            ListenForCustomer();
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
        }

        private void OnDisable()
        {
            if (tutorial != null && tutorial.Overlay != null)
            {
                tutorial.Overlay.Opened -= HandleOpened;
                tutorial.Overlay.Closed -= HandleClosed;
                tutorial.Overlay.StepChanged -= HandleStepChanged;
            }

            GameEvents.CustomerSeated -= HandleCustomerSeated;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            waiting = null;
            StopFlow();
            Restore();
        }

        private void LateUpdate()
        {
            if (!ReferenceEquals(waiting, null))
            {
                TryOpenForWaiting();
            }

            if (refreshPending)
            {
                refreshPending = false;
                Refresh();
            }
        }

        // ------------------------------------------------------------------ Açılış

        private void ListenForCustomer()
        {
            GameEvents.CustomerSeated -= HandleCustomerSeated;
            if (tutorial != null && !tutorial.IsDone)
            {
                GameEvents.CustomerSeated += HandleCustomerSeated;
            }
        }

        private void HandleCustomerSeated(CustomerInfo info)
        {
            if (tutorial == null || tutorial.IsDone)
            {
                GameEvents.CustomerSeated -= HandleCustomerSeated;
                return;
            }

            Table table = null;
            if (tableManager != null)
            {
                tableManager.TryGetTable(info.TableIndex, out table);
            }

            // Siparişi okunamayan ya da karşılanamayan müşteriyle rehber açılmaz; sonraki müşteri beklenir.
            Customer seated = table != null ? table.Occupant : null;
            if (waiting != null || seated == null || seated.Order == null || !IsCakeAvailable(seated.Order))
            {
                return;
            }

            waiting = seated;
        }

        // Eldeki parça bırakılıp tepsi yerine oturunca açar. Beklerken zaman akar; müşteri ve stok yeniden denetlenir.
        private void TryOpenForWaiting()
        {
            if (waiting == null || waiting.State != CustomerState.Seated)
            {
                waiting = null;
                return;
            }

            if (SalonInput.IsLocked || DragItem.IsAnyDragActive || !IsTrayAtHome())
            {
                return;
            }

            Customer seated = waiting;
            waiting = null;
            if (IsCakeAvailable(seated.Order))
            {
                Open(seated);
            }
        }

        private bool IsTrayAtHome()
        {
            Tray tray = prepCounter != null ? prepCounter.CurrentTray : null;
            return tray == null || tray.HomeSlot == null ||
                   (tray.transform.position - tray.HomeSlot.position).sqrMagnitude <= Mathf.Epsilon;
        }

        // İstenen pastanın dilimi tepside, oyuncunun elinde ya da stokta mı? İçecekler stoklu değildir.
        private bool IsCakeAvailable(CustomerOrder order)
        {
            if (order.Cake == null)
            {
                return true;
            }

            Tray tray = prepCounter != null ? prepCounter.CurrentTray : null;
            if ((tray != null && IsSliceOf(tray.Slice, order.Cake)) || IsSliceOf(DragItem.ActiveItem, order.Cake))
            {
                return true;
            }

            return GameManager.Instance != null && GameManager.Instance.Stock.Get(order.Cake.id) > 0;
        }

        private static bool IsSliceOf(ServingItem item, ProductData cake) =>
            item != null && item.Kind == ServingItemKind.CakeSlice && item.Product == cake;

        private void Open(Customer seated)
        {
            customer = seated;
            served = false;
            tutorial.SetTargets(StepTray, TransformOf(trayStack));
            tutorial.SetTargets(StepPlate, TransformOf(plateStack));
            tutorial.SetTargets(StepDone);

            // Hazırlık adımlarında balon hazırlama alanını (tezgâhtaki tepsi dahil) kapatmasın; Salon'da bu alan solda olduğu
            // için balon sağa (masaların altına) geçer ve aşçı aynalanır. Müşteri de (sipariş balonuyla) açık kalır.
            Transform[] prepArea = PrepArea();
            tutorial.SetKeepClear(StepTray, prepArea);
            tutorial.SetKeepClear(StepPlate, prepArea);
            tutorial.SetKeepClear(StepCake, prepArea);
            tutorial.SetKeepClear(StepDrink, prepArea);
            tutorial.SetKeepClear(StepDone);

            if (!tutorial.TryShow())
            {
                customer = null;
                return;
            }

            GameEvents.CustomerSeated -= HandleCustomerSeated;
            StartFlow();
            Refresh();
        }

        // ------------------------------------------------------------------ Adım akışı

        private void StartFlow()
        {
            if (flowActive)
            {
                return;
            }

            flowActive = true;
            if (prepCounter != null)
            {
                prepCounter.TraysChanged += HandleTraysChanged;
            }

            GameEvents.CustomerServed += HandleCustomerServed;
            GameEvents.StockChanged += HandleStockChanged;
        }

        private void StopFlow()
        {
            if (flowActive)
            {
                flowActive = false;
                if (prepCounter != null)
                {
                    prepCounter.TraysChanged -= HandleTraysChanged;
                }

                GameEvents.CustomerServed -= HandleCustomerServed;
                GameEvents.StockChanged -= HandleStockChanged;
            }

            WatchTray(null);
            customer = null;
            served = false;
            refreshPending = false;
        }

        private void HandleTraysChanged() => refreshPending = true;

        private void HandleTrayContentsChanged(Tray tray) => refreshPending = true;

        private void HandleStockChanged(string productId, int amount) => refreshPending = true;

        private void HandleCustomerServed(CustomerInfo info, int payment, int tip)
        {
            // CustomerInfo.CustomerId, Customer.Id ile aynı numaradır (Customer.Info üretir).
            if (customer != null && info.CustomerId == customer.Id)
            {
                served = true;
            }

            refreshPending = true;
        }

        // Durumu okuyup ilk eksik adımın hedeflerini verir ve o balona geçer.
        private void Refresh()
        {
            if (!flowActive || tutorial == null || !tutorial.IsOpen)
            {
                return;
            }

            // Zaman durunca (timeScale 0) FixedUpdate'te çalışan 2D fizik adımı da durur ve otomatik eşitleme kapalı olduğu için
            // (Physics2DSettings: autoSyncTransforms 0) rehber sırasında yığından çıkıp tezgâha taşınan tepsinin collider'ı
            // yığının yerinde kalır; tezgâhtaki tepsiye dokunuş isabet etmez. Her değişiklikten sonra elle eşitlenir.
            if (pausedTime)
            {
                Physics2D.SyncTransforms();
            }

            WatchTray(prepCounter != null ? prepCounter.CurrentTray : null);

            // Müşteri kalmadıysa (beklenmez: zaman durur) rehber atlanmış sayılır; oyun normal sürer.
            if (!served && (customer == null || customer.Order == null))
            {
                tutorial.Overlay.Skip();
                return;
            }

            int step = ComputeStep();
            if (step != StepDone)
            {
                if (!IsCakeAvailable(customer.Order))
                {
                    tutorial.Overlay.Dismiss();
                    return;
                }

                // Eldeki dilim ıskalanırsa olay yayınlanmaz; bırakılana kadar her karede yeniden denetlenir.
                refreshPending = IsSliceOf(DragItem.ActiveItem, customer.Order.Cake);
            }

            ApplyTargets(step);
            tutorial.ShowStep(step);
            UpdateInputLock();
        }

        private int ComputeStep()
        {
            if (served || customer.State == CustomerState.Eating || customer.State == CustomerState.LeavingHappy)
            {
                return StepDone;
            }

            Tray tray = watchedTray;
            if (tray == null)
            {
                return StepTray;
            }

            CustomerOrder order = customer.Order;
            bool wrongSlice = tray.Slice != null && tray.Slice.Product != order.Cake;
            bool wrongDrink = tray.Drink != null && tray.Drink.Product != order.Drink;
            if (wrongSlice || wrongDrink)
            {
                return StepWrong;
            }

            // Pastasız siparişte (stok bitti) tabak ve dilim adımları atlanır.
            if (order.Cake != null && tray.Plate == null)
            {
                return StepPlate;
            }

            if (order.Cake != null && tray.Slice == null)
            {
                return StepCake;
            }

            if (order.Drink != null && tray.Drink == null)
            {
                return StepDrink;
            }

            return StepDeliver;
        }

        // Çalışma anında belli olan hedefler (müşterinin pastası/içeceği, tezgâhtaki tepsi). Hedefler balon gösterilirken
        // bir kez ölçüldüğü için balon değişmeden önce verilir.
        private void ApplyTargets(int step)
        {
            Transform tray = watchedTray != null ? watchedTray.transform : null;
            switch (step)
            {
                case StepCake:
                    tutorial.SetTargets(StepCake, ProductSlot(cakeShelf, customer.Order.Cake));
                    break;
                case StepDrink:
                    tutorial.SetTargets(StepDrink, ProductSlot(drinkShelf, customer.Order.Drink));
                    break;
                case StepDeliver:
                    // Tepsinin bırakılacağı masa ve tepsinin durduğu tezgâh da açık kalsın.
                    tutorial.SetTargets(StepDeliver, customer.transform, tray);
                    tutorial.SetKeepClear(StepDeliver, TransformOf(customer.Table), TransformOf(prepCounter));
                    break;
                case StepWrong:
                    tutorial.SetTargets(StepWrong, TransformOf(trashBin), tray);
                    tutorial.SetKeepClear(StepWrong, TransformOf(trashBin), TransformOf(prepCounter), customer.transform);
                    break;
            }
        }

        // Hazırlama alanı: tezgâh (üstündeki tepsiyle), tepsi ve tabak yığını, vitrin, içecek makineleri, çöp kutusu; ayrıca müşteri.
        private Transform[] PrepArea() => new[]
        {
            TransformOf(prepCounter),
            TransformOf(trayStack),
            TransformOf(plateStack),
            TransformOf(cakeShelf),
            TransformOf(drinkShelf),
            TransformOf(trashBin),
            TransformOf(customer),
        };

        // Ürünün yuvası (raf gerekirse o sayfaya geçer); bulunamazsa rafın tamamı vurgulanır.
        private static Transform ProductSlot(ProductShelf shelf, ProductData product)
        {
            if (shelf == null)
            {
                return null;
            }

            return shelf.TryShowProduct(product, out ShelfSlot slot) ? slot.transform : shelf.transform;
        }

        private void WatchTray(Tray tray)
        {
            if (watchedTray == tray)
            {
                return;
            }

            if (watchedTray != null)
            {
                watchedTray.ContentsChanged -= HandleTrayContentsChanged;
            }

            watchedTray = tray;
            if (watchedTray != null)
            {
                watchedTray.ContentsChanged += HandleTrayContentsChanged;
            }
        }

        private static Transform TransformOf(Component component) => component != null ? component.transform : null;

        // ------------------------------------------------------------------ Duraklatma ve girdi

        private void HandleOpened()
        {
            if (!pausedTime && Time.timeScale > 0f)
            {
                Time.timeScale = 0f;
                pausedTime = true;
            }

            UpdateInputLock();
        }

        private void HandleStepChanged() => UpdateInputLock();

        // Eylem bekleyen balonda oyuncu sürükleyebilmeli; dokunmalı balonda (son balon) girdi kilitli.
        private void UpdateInputLock()
        {
            bool wantLocked = tutorial != null && tutorial.IsOpen && !tutorial.IsWaitingForAction;
            if (wantLocked && !lockedInput && !SalonInput.IsLocked)
            {
                SalonInput.Lock();
                lockedInput = true;
            }
            else if (!wantLocked && lockedInput)
            {
                lockedInput = false;
                SalonInput.Unlock();
            }
        }

        // Gösterildi sayılmadan kapandıysa sonraki müşteri yeniden dinlenir.
        private void HandleClosed()
        {
            StopFlow();
            Restore();
            if (isActiveAndEnabled)
            {
                ListenForCustomer();
            }
        }

        private void HandleActiveSceneChanged(Scene previous, Scene next)
        {
            StopFlow();
            Restore();
        }

        private void Restore()
        {
            if (pausedTime)
            {
                pausedTime = false;
                Time.timeScale = NormalTimeScale;
            }

            if (lockedInput)
            {
                lockedInput = false;
                SalonInput.Unlock();
            }
        }
    }
}
