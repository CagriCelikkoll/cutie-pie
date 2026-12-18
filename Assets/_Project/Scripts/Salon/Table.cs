using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CutiePie.Salon
{
    /// <summary>
    /// Salon'daki tek bir masa yeri. Durumunu tutar ve görünümünü duruma göre günceller.
    /// Tepsi için bırakma hedefidir: hazır tepsi masanın yakınına bırakılınca teslim OrderDelivery'ye devredilir.
    /// Müşteri yiyip kalkınca masa kirlenir (boş tabak kalır); kirli masaya dokununca temizlenir.
    /// Dokunma alanı prefab'taki BoxCollider2D'dir; masadaki tepsiye dokunulsa da tıklama masaya çıkar.
    /// Kilitli masa geliştirmeyle açılınca kısa bir "açılma" animasyonu oynar (gövde büyüyüp küçülür, parıltı söner).
    /// Görünüm: SalonSettings'te masa görselleri varsa sırasına göre renkli masa + sandalye, boşken vazo, kirliyken kirli
    /// tabak, teslimde tepsi yerine servis çizimleri, kilitliyken kilitli masa; yoksa duruma göre renkli kutu.
    /// Sıralama: masanın tüm parçaları ön kenarının y'sine göre derinlik sırası alır (SalonSortOrder.Depth);
    /// aynı y'de sandalye → oturan müşteri → masa → masa üstü → tepsi → parıltı.
    /// </summary>
    public class Table : MonoBehaviour, IDropTarget, IPointerClickHandler
    {
        [Tooltip("Masanın sırası (0-7). Üst sıra soldan sağa 0-3, alt sıra 4-7. Açık masalar ilk N sıradır.")]
        [SerializeField] private int index;

        [Tooltip("Müşterinin yürüyüp duracağı nokta (masanın üst kenarı).")]
        [SerializeField] private Transform seatPoint;

        [Tooltip("Rengi duruma göre değişen masa gövdesi.")]
        [SerializeField] private SpriteRenderer body;

        [Tooltip("Kilitliyken görünen kapak.")]
        [SerializeField] private GameObject lockVisual;

        [Tooltip("Temizlikte büyüyüp sönen parıltı görseli (normalde kapalı).")]
        [SerializeField] private SpriteRenderer sparkle;

        [Header("Çizim parçaları (builder kurar; yalnızca görsel)")]
        [SerializeField] private SpriteRenderer chair;
        [SerializeField] private SpriteRenderer vase;
        [SerializeField] private SpriteRenderer dirtyOverlay;
        [SerializeField] private SpriteRenderer servedPlate;
        [SerializeField] private SpriteRenderer servedDrink;

        private SalonSettings settings;
        private DropTargetRegistry registry;
        private OrderDelivery delivery;
        private Vector3 sparkleBaseScale = Vector3.one;
        private Vector3 bodyBaseScale = Vector3.one;
        private float cleanTimeLeft;
        private float unlockTimeLeft;

        public int Index => index;
        public TableState State { get; private set; } = TableState.Locked;
        public Transform SeatPoint => seatPoint != null ? seatPoint : transform;
        public bool IsFree => State == TableState.Empty;

        /// <summary>Temizlik parıltısı sürüyor (masa bu sırada hâlâ Dirty).</summary>
        public bool IsCleaning { get; private set; }

        /// <summary>Açılma animasyonu sürüyor (masa bu sırada Empty'dir ve müşteri alabilir).</summary>
        public bool IsUnlocking { get; private set; }

        /// <summary>Masaya ayrılmış müşteri (yoldayken de); yoksa null.</summary>
        public Customer Occupant { get; private set; }

        /// <summary>Masaya teslim edilmiş tepsi; yoksa null.</summary>
        public Tray ServedTray { get; private set; }

        /// <summary>Tepsinin bırakılacağı nokta: masanın merkezi (üstündeki müşteri de snapDistance içinde kalır).</summary>
        public Vector3 SnapPoint => transform.position;

        /// <summary>Masa görselinin ön (alt) kenarının dünya y'si; derinlik sırası buna göre hesaplanır.</summary>
        public float FrontY => transform.position.y + (settings != null ? settings.tableVisualBottomY : 0f);

        /// <summary>Bu masanın y adımında verilen ofsetin sırası (SalonSortOrder.Depth* ofsetleri).</summary>
        public int DepthOrder(int layer) => SalonSortOrder.Depth(FrontY, layer);

        /// <summary>Durum her değiştiğinde tetiklenir.</summary>
        public event Action<Table> StateChanged;

        /// <summary>
        /// TableManager kurulumda çağırır: ayarları verir, başlangıç durumunu belirler ve masayı bırakma hedefi olarak kaydeder.
        /// registry veya delivery yoksa masaya tepsi bırakılamaz.
        /// animateUnlock: masa açık kurulacaksa açılma animasyonu oynatılır (TableManager yalnızca yeni açılan masada ister).
        /// </summary>
        public void Initialize(SalonSettings salonSettings, bool open, DropTargetRegistry dropTargets, OrderDelivery orderDelivery,
            bool animateUnlock = false)
        {
            settings = salonSettings;
            delivery = orderDelivery;
            Occupant = null;
            ApplyDepthOrder();
            ClearServedTray();
            StopSparkle();
            StopUnlock();

            if (registry != null && registry != dropTargets)
            {
                registry.Unregister(this);
            }

            registry = dropTargets;
            if (registry != null)
            {
                registry.Register(this);
            }

            SetState(open ? TableState.Empty : TableState.Locked, true);

            if (open && animateUnlock)
            {
                StartUnlock();
            }
        }

        private void Awake()
        {
            if (sparkle != null)
            {
                sparkleBaseScale = sparkle.transform.localScale;
                sparkle.enabled = false;
            }

            if (body != null)
            {
                bodyBaseScale = body.transform.localScale;
            }
        }

        private void OnDestroy()
        {
            if (registry != null)
            {
                registry.Unregister(this);
            }
        }

        private void Update()
        {
            if (IsCleaning)
            {
                UpdateCleaning();
            }
            else if (IsUnlocking)
            {
                UpdateUnlock();
            }
        }

        private void UpdateCleaning()
        {
            cleanTimeLeft -= Time.deltaTime;
            if (cleanTimeLeft > 0f)
            {
                UpdateSparkle(1f - cleanTimeLeft / settings.cleanSparkleDuration, settings.cleanSparkleMaxScale, settings.cleanSparkleColor);
                return;
            }

            StopSparkle();
            SetState(TableState.Empty);
        }

        public void Lock()
        {
            StopUnlock();
            SetState(TableState.Locked);
        }

        public void Unlock()
        {
            if (State == TableState.Locked)
            {
                SetState(TableState.Empty);
            }
        }

        /// <summary>Boş masayı bir müşteriye ayırır. Masa boş değilse false döner.</summary>
        public bool Reserve(Customer occupant)
        {
            if (State != TableState.Empty)
            {
                Debug.LogWarning($"[Table] {index} numaralı masa boş değil ({State}); ayrılamadı.", this);
                return false;
            }

            Occupant = occupant;
            SetState(TableState.Occupied);
            return true;
        }

        /// <summary>Müşteri gidince masayı yeniden boşaltır; masadaki tepsi de kaldırılır.</summary>
        public void Release()
        {
            if (State == TableState.Occupied)
            {
                Occupant = null;
                ClearServedTray();
                SetState(TableState.Empty);
            }
        }

        /// <summary>Müşteri yiyip kalkınca masa kirlenir: tepsideki dilim ve bardak kalkar, boş tabak masada kalır.</summary>
        public void MarkDirty()
        {
            if (State != TableState.Occupied)
            {
                return;
            }

            Occupant = null;

            // Kirli tabak ayrıca çizilir; tepsi ve servis parçaları kaldırılır (iki tabak görünmesin).
            if (HasArt && dirtyOverlay != null && settings.tableDirtyOverlaySprite != null)
            {
                ClearServedTray();
            }
            else if (ServedTray != null)
            {
                // Servis çizimi tepsiyi gizlemiş olabilir; kirli görsel yoksa boş tabaklı tepsi görünür.
                HideServed();
                ServedTray.SetVisible(true);
                ServedTray.ClearFood();
            }

            SetState(TableState.Dirty);
        }

        /// <summary>
        /// Kirli masayı temizler: tabak kalkar, kısa parıltı oynar, parıltı bitince masa boşalır.
        /// Dokunmadan bağımsızdır; ileride "bulaşıkçı" geliştirmesi de bunu doğrudan çağıracak.
        /// Masa kirli değilse veya zaten temizleniyorsa false döner.
        /// </summary>
        public bool Clean()
        {
            if (State != TableState.Dirty || IsCleaning)
            {
                return false;
            }

            ClearServedTray();

            // Parıltı görseli ortaktır; açılma animasyonu sürüyorsa bitirilir.
            StopUnlock();

            // Ayarlar yoksa parıltı oynatılamaz; masa hemen boşalır.
            if (settings == null)
            {
                SetState(TableState.Empty);
                return true;
            }

            IsCleaning = true;
            cleanTimeLeft = settings.cleanSparkleDuration;
            if (sparkle != null)
            {
                sparkle.enabled = true;
            }

            UpdateSparkle(0f, settings.cleanSparkleMaxScale, settings.cleanSparkleColor);
            return true;
        }

        /// <summary>
        /// Oyuncu masaya dokundu: kirliyse temizlenir (round bittiyse yok sayılır), doluysa dokunuş oturan müşteriye iletilir
        /// (müşteri masanın arkasında çizildiği için; oturma ve kilit denetimi müşteridedir).
        /// </summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (Occupant != null)
            {
                Occupant.OnPointerClick(eventData);
                return;
            }

            if (!SalonInput.IsLocked && State == TableState.Dirty)
            {
                Clean();
            }
        }

        /// <summary>OrderDelivery doğru teslimde çağırır: tepsiyi masaya küçültülmüş olarak oturtur.</summary>
        public void PlaceServedTray(Tray tray)
        {
            if (tray == null)
            {
                return;
            }

            ClearServedTray();
            ServedTray = tray;

            // Görselli masada tepsi masanın üst yüzeyine oturur; yer tutucu kutuda merkezde kalır.
            Vector2 offset = HasArt ? settings.trayOnTableOffset : Vector2.zero;
            tray.PlaceOnTable(transform, settings != null ? settings.trayOnTableScale : 1f, DepthOrder(SalonSortOrder.DepthTrayOnTable), offset);

            if (TryShowServed(tray))
            {
                tray.SetVisible(false);
            }
        }

        // Tepsideki her ürünün servis çizimi varsa tepsi yerine onları gösterir; biri eksikse tepsi görünür kalır.
        private bool TryShowServed(Tray tray)
        {
            if (!HasArt || servedPlate == null || servedDrink == null)
            {
                return false;
            }

            Sprite plateArt = tray.Slice != null ? settings.GetServedSprite(tray.Slice.Product) : null;
            Sprite drinkArt = tray.Drink != null ? settings.GetServedSprite(tray.Drink.Product) : null;
            if ((tray.Slice != null && plateArt == null) || (tray.Drink != null && drinkArt == null))
            {
                return false;
            }

            ShowItem(servedPlate, plateArt, settings.servedPlateOffset, plateArt != null);
            ShowItem(servedDrink, drinkArt, settings.servedDrinkOffset, drinkArt != null);
            return true;
        }

        private void HideServed()
        {
            if (servedPlate != null)
            {
                servedPlate.enabled = false;
            }

            if (servedDrink != null)
            {
                servedDrink.enabled = false;
            }
        }

        // Masa üstü çizimleri masa çizimiyle aynı piksel ölçeğindedir.
        private void ShowItem(SpriteRenderer target, Sprite sprite, Vector2 offset, bool visible)
        {
            if (target == null)
            {
                return;
            }

            target.enabled = visible && sprite != null;
            if (target.enabled)
            {
                target.sprite = sprite;
                target.transform.localScale = bodyBaseScale;
                target.transform.localPosition = offset;
            }
        }

        private void ClearServedTray()
        {
            HideServed();
            if (ServedTray != null)
            {
                Destroy(ServedTray.gameObject);
            }

            ServedTray = null;
        }

        // t: 0 → 1 parıltı ilerlemesi; maxScale'e büyür ve söner. Temizlik ve açılma aynı görseli kullanır.
        private void UpdateSparkle(float t, float maxScale, Color baseColor)
        {
            if (sparkle == null)
            {
                return;
            }

            sparkle.transform.localScale = sparkleBaseScale * Mathf.Lerp(1f, maxScale, t);
            Color color = baseColor;
            color.a = Mathf.Lerp(color.a, 0f, t);
            sparkle.color = color;
        }

        // --- Açılma animasyonu ---

        private void StartUnlock()
        {
            // Ayarlar yoksa animasyon oynatılamaz; masa yine de açıktır.
            if (settings == null)
            {
                return;
            }

            IsUnlocking = true;
            unlockTimeLeft = settings.tableUnlockDuration;
            if (sparkle != null)
            {
                sparkle.enabled = true;
            }

            ApplyUnlockProgress(0f);
        }

        private void UpdateUnlock()
        {
            unlockTimeLeft -= Time.deltaTime;
            if (unlockTimeLeft > 0f)
            {
                ApplyUnlockProgress(1f - unlockTimeLeft / settings.tableUnlockDuration);
                return;
            }

            StopUnlock();
        }

        // t: 0 → 1. Gövde sinüs eğrisiyle büyüyüp eski boyuna döner; parıltı büyüyerek söner.
        private void ApplyUnlockProgress(float t)
        {
            if (body != null)
            {
                float pop = Mathf.Sin(t * Mathf.PI);
                body.transform.localScale = bodyBaseScale * Mathf.Lerp(1f, settings.tableUnlockBodyMaxScale, pop);
            }

            UpdateSparkle(t, settings.tableUnlockSparkleMaxScale, settings.tableUnlockSparkleColor);
        }

        private void StopUnlock()
        {
            if (!IsUnlocking)
            {
                return;
            }

            IsUnlocking = false;
            unlockTimeLeft = 0f;
            if (body != null)
            {
                body.transform.localScale = bodyBaseScale;
            }

            if (sparkle != null)
            {
                sparkle.enabled = false;
                sparkle.transform.localScale = sparkleBaseScale;
            }
        }

        private void StopSparkle()
        {
            IsCleaning = false;
            cleanTimeLeft = 0f;
            if (sparkle != null)
            {
                sparkle.enabled = false;
                sparkle.transform.localScale = sparkleBaseScale;
            }
        }

        // --- Bırakma hedefi (IDropTarget): kurallar OrderDelivery'de, masa yalnızca yönlendirir ---

        public bool CanAccept(ServingItem item)
        {
            if (delivery == null || item == null || item.Kind != ServingItemKind.Tray || State != TableState.Occupied)
            {
                return false;
            }

            return delivery.CanDeliver(item.GetComponent<Tray>(), Occupant);
        }

        public void Accept(ServingItem item)
        {
            // Yanlış siparişte tepsi tezgâhta kalır; Tray.OnDropped onu tezgâhtaki yerine geri gönderir.
            delivery.Deliver(item.GetComponent<Tray>(), Occupant);
        }

        private void SetState(TableState newState, bool force = false)
        {
            if (!force && newState == State)
            {
                return;
            }

            State = newState;
            RefreshVisual();
            StateChanged?.Invoke(this);
        }

        /// <summary>SalonSettings'te masa görseli atanmış mı? Değilse renkli kutu yer tutucusu kullanılır.</summary>
        private bool HasArt => settings != null && settings.GetTableSprite(index) != null;

        private void RefreshVisual()
        {
            bool art = HasArt;
            bool locked = State == TableState.Locked;

            // Görselli masada kilit, koyu kapak yerine kilitli masa çizimiyle gösterilir.
            if (lockVisual != null)
            {
                lockVisual.SetActive(State == TableState.Locked && !art);
            }

            if (body == null || settings == null)
            {
                return;
            }

            if (!art)
            {
                body.color = settings.GetTableColor(State);
                return;
            }

            Sprite open = settings.GetTableSprite(index);
            bool lockedArt = locked && settings.tableLockedSprite != null;
            Sprite sprite = lockedArt ? settings.tableLockedSprite : open;
            Color color = locked && !lockedArt ? settings.tableLockedTint : Color.white;

            // Tüm masa görselleri aynı tuvalde, aynı ölçekle çizilir. Collider değişmez.
            FitToTable(body, sprite, color, open);

            // Açılma animasyonu bu ölçeği temel alır (görsel değişince ölçek de değişebilir).
            bodyBaseScale = body.transform.localScale;

            if (chair != null)
            {
                chair.enabled = !locked && settings.chairSprite != null;
                if (chair.enabled)
                {
                    FitToTable(chair, settings.chairSprite, Color.white, open);
                }
            }

            ShowItem(vase, settings.tableVaseSprite, settings.tableVaseOffset, State == TableState.Empty);
            ShowItem(dirtyOverlay, settings.tableDirtyOverlaySprite, settings.tableDirtyOffset, State == TableState.Dirty);
        }

        // Masa yerinden oynamadığı için sıra kurulumda bir kez atanır (prefab'taki varsayılanların yerine).
        private void ApplyDepthOrder()
        {
            SetDepth(chair, SalonSortOrder.DepthChair);
            SetDepth(body, SalonSortOrder.DepthTable);
            SetDepth(lockVisual != null ? lockVisual.GetComponent<SpriteRenderer>() : null, SalonSortOrder.DepthTableLock);
            SetDepth(vase, SalonSortOrder.DepthTableItem);
            SetDepth(dirtyOverlay, SalonSortOrder.DepthTableItem);
            SetDepth(servedPlate, SalonSortOrder.DepthTableItem);
            SetDepth(servedDrink, SalonSortOrder.DepthTableItemFront);
            SetDepth(sparkle, SalonSortOrder.DepthTableSparkle);
        }

        private void SetDepth(SpriteRenderer target, int layer)
        {
            if (target != null)
            {
                target.sortingOrder = DepthOrder(layer);
            }
        }

        private void FitToTable(SpriteRenderer target, Sprite sprite, Color color, Sprite scaleReference)
        {
            SpriteFitter fitter = SpriteFitter.GetOrAdd(target);
            Vector2 size = settings.tableVisualSize;
            fitter.Configure(size, new Vector2(0f, settings.tableVisualBottomY + size.y * 0.5f), FitAlignment.Bottom);
            fitter.Set(sprite, color, true, scaleReference);
        }
    }
}
