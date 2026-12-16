using System;
using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Kitchen;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Mutfağın giriş ekranı: Pasta Dolabı (G22). Kendi Canvas'ı olan prefab'dır (Prefabs/UI/Kitchen/CakeCabinetPanel.prefab).
    /// Kafede satılan tatlıları ve her birinden salonda kalan dilimi gösterir; oyuncu bir tatlı seçip "… yap"a basınca
    /// RecipeChosen(tarif id'si) yayınlanır (tezgâh ekranına geçişi dinleyen taraf yapar).
    /// Tarifler varsayılan olarak GameConfig.kitchen.recipes'ten gelir (SetRecipes ile değiştirilebilir).
    /// Stok yalnızca GameManager.Instance.Stock'tan okunur; kartlar GameEvents.StockChanged ile canlı güncellenir.
    /// Kilit bilgisi projede henüz yoktur: LockLevelProvider atanmazsa tüm tarifler açık sayılır.
    /// G24:
    /// - Üstte fırın şeridi (CabinetOvenStrip): pişen ve hazır partiler; "Çıkar" her basışta en küçük indeksli hazır fırını
    ///   CollectHandler ile toplar (varsayılan: DirectOvenCollectHandler, dilimler doğrudan stoğa; G25: bağlayan taraf
    ///   DecorateAndSliceCollectHandler takar, süsleme/dilimleme ekranı araya girer).
    /// - Dolap kapasitesi: stok + fırındaki o üründen gelecek dilim ≥ kapasite (Core: StockManager.GetCapacity) ise
    ///   kartta "Dolu" etiketi görünür ve seçiliyse "… yap" butonu pasif olup "Dolap dolu" yazar.
    /// Fırın durumu GameManager.Instance.Ovens'tan okunur; OvenReady / BatchCollected / BakeStarted / StockChanged ile ve
    /// olaysız değişimler (test aracıyla sıfırlama, saat) için her karede hafif bir kontrolle güncellenir.
    /// G34: dolap ilk kez görününce prefab içindeki ScreenTutorial (kartlar → yap butonu → fırın şeridi; şerit boşsa son balon
    /// vurgusuz) bir kez gösterilir. Delikler Mutfak üst barına değmez; rehber açıkken aşçının kendi balonu gizlenir.
    /// </summary>
    public class CakeCabinetPanel : MonoBehaviour
    {
        private const string KeyPick = "kitchen.cabinet.pick";
        private const string KeyMake = "kitchen.cabinet.make";
        private const string KeyFull = "kitchen.cabinet.full";

        [SerializeField] private CakeCabinetSettings settings;

        [Tooltip("Gösterilip gizlenen tam ekran kutu (Screen: zemin + tasarım alanı).")]
        [SerializeField] private GameObject content;

        [Tooltip("Sahne açılınca panel görünsün mü.")]
        [SerializeField] private bool showOnStart = true;

        [Header("Kartlar")]
        [SerializeField] private ScrollRect scrollRect;

        [Tooltip("Kartların eklendiği kaydırma içeriği (GridLayoutGroup, 2 raf).")]
        [SerializeField] private RectTransform cardContainer;

        [Tooltip("Prefabs/UI/Kitchen/CakeCabinetCard.prefab")]
        [SerializeField] private CakeCabinetCard cardPrefab;

        [Header("Yap butonu")]
        [SerializeField] private Button makeButton;
        [SerializeField] private LocalizedText makeLabel;

        [Header("Fırın şeridi (G24)")]
        [SerializeField] private CabinetOvenStrip ovenStrip;

        [Header("İlk açılış rehberi (G34)")]
        [Tooltip("Prefab içindeki rehber; dolap ilk kez görününce açılır. Boşsa rehber yok.")]
        [SerializeField] private ScreenTutorial tutorial;

        [Tooltip("Dolabın aşçısının konuşma balonu (\"Hangi pastayı yapalım?\"); rehber açıkken gizlenir.")]
        [SerializeField] private GameObject chefBubble;

        // Balonu rehber mi gizledi? Yalnızca kendi gizlediğini geri açar.
        private bool bubbleHiddenByTutorial;

        /// <summary>"… yap"a basıldı: seçilen tarifin id'si.</summary>
        public event Action<string> RecipeChosen;

        private readonly List<CakeCabinetCard> cards = new List<CakeCabinetCard>();
        private IReadOnlyList<RecipeData> recipeOverride;
        private Func<RecipeData, int> lockLevelProvider;
        private ICabinetCollectHandler collectHandler;
        private CakeCabinetCard selected;
        private bool cardsBuilt;
        private bool started;

        // Dolu (pişen + hazır) fırın sayısı; değişince kapasite yeniden hesaplanır.
        private int shownOccupiedOvens = -1;

        public bool IsVisible => content != null && content.activeSelf;

        /// <summary>Seçili tarifin id'si; seçim yoksa null.</summary>
        public string SelectedRecipeId => selected != null && selected.Recipe != null ? selected.Recipe.id : null;

        /// <summary>
        /// Tarifin açılacağı seviye: 0 açık, 0'dan büyükse kilitli ("{0}. seviyede açılır"). null: hepsi açık.
        /// Atanınca kartlar yenilenir; seçili tarif kilitlenirse seçim düşer.
        /// </summary>
        public Func<RecipeData, int> LockLevelProvider
        {
            get => lockLevelProvider;
            set
            {
                lockLevelProvider = value;
                RefreshIfReady();
            }
        }

        /// <summary>
        /// Fırın şeridindeki "Çıkar"ın yaptığı iş. null atanırsa varsayılana (DirectOvenCollectHandler) döner.
        /// G25: new DecorateAndSliceCollectHandler(CakeFinishPanel) atanır; başka hiçbir yer değişmez.
        /// </summary>
        public ICabinetCollectHandler CollectHandler
        {
            get => collectHandler ?? DirectOvenCollectHandler.Instance;
            set => collectHandler = value;
        }

        private static GameManager Game => GameManager.Instance;

        private static IOvenService Ovens => Game != null ? Game.Ovens : null;

        private static KitchenSettings Kitchen => Game != null && Game.Config != null ? Game.Config.kitchen : null;

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            if (settings == null || content == null || scrollRect == null || cardContainer == null || cardPrefab == null ||
                makeButton == null || makeLabel == null || ovenStrip == null)
            {
                Debug.LogError("[CakeCabinetPanel] Referanslar eksik; 'Cutie Pie/UI/Pasta Dolabı Oluştur' menüsünü çalıştırın.", this);
            }

            if (makeButton != null)
            {
                makeButton.onClick.AddListener(HandleMakeClicked);
            }

            if (ovenStrip != null)
            {
                ovenStrip.CollectClicked += HandleCollectClicked;
            }

            if (tutorial != null && tutorial.Overlay != null)
            {
                tutorial.Overlay.Opened += HandleTutorialOpened;
                tutorial.Overlay.Closed += HandleTutorialClosed;
            }
        }

        // Şerit her karede güncellenir (geri sayım); fırın doluluğu değişince kapasite de yeniden hesaplanır.
        private void Update()
        {
            if (!started || !IsVisible)
            {
                return;
            }

            CabinetOvenMath.Summary summary = CabinetOvenMath.Summarize(Ovens);
            if (ovenStrip != null)
            {
                ovenStrip.Apply(summary);
            }

            int occupied = summary.Baking + summary.Ready;
            if (occupied != shownOccupiedOvens && cardsBuilt)
            {
                RefreshFullState();
            }
        }

        private void Start()
        {
            started = true;
            if (showOnStart)
            {
                Show();
            }
            else
            {
                Hide();
            }
        }

        private void OnEnable()
        {
            GameEvents.StockChanged += HandleStockChanged;
            GameEvents.BakeStarted += HandleBakeStarted;
            GameEvents.OvenReady += HandleOvenReady;
            GameEvents.BatchCollected += HandleBatchCollected;

            // İlk yenileme Start'ta yapılır (sahne yüklenirken GameManager henüz Awake olmamış olabilir);
            // sonradan yeniden etkinleşince kapalıyken kaçırılan stok değişimleri burada telafi edilir.
            if (started && IsVisible)
            {
                RefreshAll();
            }
        }

        private void OnDisable()
        {
            GameEvents.StockChanged -= HandleStockChanged;
            GameEvents.BakeStarted -= HandleBakeStarted;
            GameEvents.OvenReady -= HandleOvenReady;
            GameEvents.BatchCollected -= HandleBatchCollected;
        }

        private void OnDestroy()
        {
            if (makeButton != null)
            {
                makeButton.onClick.RemoveListener(HandleMakeClicked);
            }

            if (ovenStrip != null)
            {
                ovenStrip.CollectClicked -= HandleCollectClicked;
            }

            if (tutorial != null && tutorial.Overlay != null)
            {
                tutorial.Overlay.Opened -= HandleTutorialOpened;
                tutorial.Overlay.Closed -= HandleTutorialClosed;
            }

            foreach (CakeCabinetCard card in cards)
            {
                if (card != null)
                {
                    card.Clicked -= HandleCardClicked;
                }
            }
        }

        // ------------------------------------------------------------------ Dış API

        /// <summary>Paneli gösterir ve kartları güncel stokla yeniler. Önceki seçim (hâlâ geçerliyse) korunur.</summary>
        public void Show()
        {
            if (content == null)
            {
                return;
            }

            content.SetActive(true);
            RefreshAll();

            // Start'tan önceki çağrılarda değil (kartlar henüz kurulmadı); Start da Show'u çağırır.
            // Delikler ve ok Mutfak üst barındaki öğelere (altın, Geri...) değmez.
            if (started && tutorial != null && !tutorial.IsDone)
            {
                tutorial.SetAvoid(TutorialScreenQuery.FindTopBarItems(transform));
                tutorial.TryShow();
            }
        }

        // ------------------------------------------------------------------ Rehber (G34)

        // Rehber açıkken dolabın aşçısının kendi balonu gizlenir (iki balon üst üste görünmesin).
        private void HandleTutorialOpened()
        {
            if (chefBubble != null && chefBubble.activeSelf)
            {
                chefBubble.SetActive(false);
                bubbleHiddenByTutorial = true;
            }
        }

        private void HandleTutorialClosed()
        {
            if (bubbleHiddenByTutorial && chefBubble != null)
            {
                chefBubble.SetActive(true);
            }

            bubbleHiddenByTutorial = false;
        }

        public void Hide()
        {
            if (content != null)
            {
                content.SetActive(false);
            }
        }

        /// <summary>
        /// Gösterilecek tarifleri değiştirir (null: GameConfig.kitchen.recipes). Kartlar yeniden üretilir, seçim düşer.
        /// </summary>
        public void SetRecipes(IReadOnlyList<RecipeData> recipes)
        {
            recipeOverride = recipes;
            ClearCards();
            RefreshIfReady();
        }

        public void ClearSelection()
        {
            Select(null);
        }

        // ------------------------------------------------------------------ Kartlar

        private void RefreshIfReady()
        {
            if (started && IsVisible)
            {
                RefreshAll();
            }
        }

        private void RefreshAll()
        {
            RefreshStrip();
            if (!EnsureBuilt())
            {
                UpdateMakeButton();
                return;
            }

            shownOccupiedOvens = OccupiedOvens();
            foreach (CakeCabinetCard card in cards)
            {
                RefreshCard(card);
            }

            // Seçili tarif bu arada kilitlendiyse seçim düşer.
            if (selected != null && selected.IsLocked)
            {
                selected = null;
            }

            UpdateMakeButton();
        }

        private bool EnsureBuilt()
        {
            if (cardsBuilt)
            {
                return true;
            }

            IReadOnlyList<RecipeData> recipes = recipeOverride ?? ConfigRecipes();
            if (recipes == null || cardPrefab == null || cardContainer == null)
            {
                // Bir sonraki Show/OnEnable'da yeniden denenir.
                Debug.LogError("[CakeCabinetPanel] Tarif listesi (GameConfig.kitchen.recipes) veya kart referansları yok; dolap kurulamadı.", this);
                return false;
            }

            var seen = new HashSet<string>();
            foreach (RecipeData recipe in recipes)
            {
                // Ürünü ya da id'si olmayan tarifin stoğu okunamaz; aynı tarif iki kez gösterilmez.
                if (recipe == null || recipe.product == null || string.IsNullOrEmpty(recipe.id) ||
                    string.IsNullOrEmpty(recipe.product.id) || !seen.Add(recipe.id))
                {
                    continue;
                }

                CakeCabinetCard card = Instantiate(cardPrefab, cardContainer, false);
                card.name = $"CakeCabinetCard_{recipe.id}";
                card.Bind(recipe);
                card.Clicked += HandleCardClicked;
                cards.Add(card);
            }

            cardsBuilt = true;

            if (scrollRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardContainer);
                scrollRect.StopMovement();
                scrollRect.horizontalNormalizedPosition = 0f;
            }

            return true;
        }

        private void ClearCards()
        {
            foreach (CakeCabinetCard card in cards)
            {
                if (card != null)
                {
                    card.Clicked -= HandleCardClicked;

                    // Destroy kare sonunda işler; kapatılan kart aynı karedeki yerleşim hesabına girmez.
                    card.gameObject.SetActive(false);
                    Destroy(card.gameObject);
                }
            }

            cards.Clear();
            selected = null;
            cardsBuilt = false;
        }

        private void RefreshCard(CakeCabinetCard card)
        {
            if (card == null || card.Recipe == null)
            {
                return;
            }

            card.SetState(GetStock(card.ProductId), GetLockLevel(card.Recipe));
            card.SetFull(IsCabinetFull(card.Recipe));
            card.SetSelected(card == selected);
        }

        // ------------------------------------------------------------------ Fırın şeridi ve kapasite

        private static bool IsCabinetFull(RecipeData recipe) =>
            CabinetOvenMath.IsFull(Game != null ? Game.Stock : null, Ovens, Kitchen, recipe);

        private static int OccupiedOvens()
        {
            CabinetOvenMath.Summary summary = CabinetOvenMath.Summarize(Ovens);
            return summary.Baking + summary.Ready;
        }

        private void RefreshStrip()
        {
            if (ovenStrip != null)
            {
                ovenStrip.Apply(CabinetOvenMath.Summarize(Ovens));
            }
        }

        // Kartların "Dolu" etiketi ve yap butonu (stok ya da fırın doluluğu değişince).
        private void RefreshFullState()
        {
            shownOccupiedOvens = OccupiedOvens();
            foreach (CakeCabinetCard card in cards)
            {
                if (card != null && card.Recipe != null)
                {
                    card.SetFull(IsCabinetFull(card.Recipe));
                }
            }

            UpdateMakeButton();
        }

        // "Çıkar": en küçük indeksli hazır fırın, değiştirilebilir handler ile toplanır.
        private void HandleCollectClicked()
        {
            CabinetOvenMath.Summary summary = CabinetOvenMath.Summarize(Ovens);
            if (summary.FirstReady >= 0)
            {
                CollectHandler.Collect(summary.FirstReady);
            }

            RefreshStrip();
        }

        private int GetLockLevel(RecipeData recipe)
        {
            if (lockLevelProvider == null || recipe == null)
            {
                return 0;
            }

            return Mathf.Max(0, lockLevelProvider(recipe));
        }

        private static IReadOnlyList<RecipeData> ConfigRecipes() =>
            Game != null && Game.Config != null && Game.Config.kitchen != null ? Game.Config.kitchen.recipes : null;

        private static int GetStock(string productId) =>
            Game != null && Game.Stock != null && !string.IsNullOrEmpty(productId) ? Game.Stock.Get(productId) : 0;

        // ------------------------------------------------------------------ Seçim ve buton

        private void HandleCardClicked(CakeCabinetCard card)
        {
            if (card != null && !card.IsLocked)
            {
                Select(card);
            }
        }

        private void Select(CakeCabinetCard card)
        {
            selected = card;
            foreach (CakeCabinetCard c in cards)
            {
                if (c != null)
                {
                    c.SetSelected(c == selected);
                }
            }

            UpdateMakeButton();
        }

        private void UpdateMakeButton()
        {
            bool hasSelection = selected != null && selected.Recipe != null;
            bool full = hasSelection && selected.IsFull;
            KitchenUIUtil.SetInteractable(makeButton, hasSelection && !full);

            if (makeLabel == null)
            {
                return;
            }

            if (full)
            {
                makeLabel.SetKey(KeyFull);
            }
            else if (hasSelection)
            {
                // Ad, metin her yenilendiğinde (dil değişimi dahil) güncel dilden çözülür.
                makeLabel.SetKey(KeyMake, new LocalizedKeyArg(selected.Recipe.nameKey));
            }
            else
            {
                makeLabel.SetKey(KeyPick);
            }
        }

        private void HandleMakeClicked()
        {
            string recipeId = SelectedRecipeId;
            // Dolap doluysa (buton pasif olsa da) seçim yapılmaz; kapasiteye yeniden bakılır.
            if (recipeId != null && !selected.IsLocked && !IsCabinetFull(selected.Recipe))
            {
                RecipeChosen?.Invoke(recipeId);
            }
        }

        // ------------------------------------------------------------------ Olaylar

        // Kapalıyken gelen değişimler yok sayılır; Show/OnEnable gerçek stokla yeniler.
        private void HandleStockChanged(string productId, int amount)
        {
            if (!IsVisible || !cardsBuilt || string.IsNullOrEmpty(productId))
            {
                return;
            }

            foreach (CakeCabinetCard card in cards)
            {
                if (card != null && card.ProductId == productId)
                {
                    card.SetState(amount, GetLockLevel(card.Recipe));
                    card.SetFull(IsCabinetFull(card.Recipe));
                    card.SetSelected(card == selected);
                }
            }

            UpdateMakeButton();
        }

        // Fırın olayları: şerit hemen, kapasite yeniden hesaplanır (Update de yakalar; olay gecikmesiz gösterir).
        private void HandleBakeStarted(int ovenIndex, string recipeId) => RefreshOvenDependent();

        private void HandleOvenReady(int ovenIndex) => RefreshOvenDependent();

        private void HandleBatchCollected(string productId, int slices) => RefreshOvenDependent();

        private void RefreshOvenDependent()
        {
            if (!started || !IsVisible)
            {
                return;
            }

            RefreshStrip();
            if (cardsBuilt)
            {
                RefreshFullState();
            }
        }

        /// <summary>
        /// Biçim argümanı olarak yerelleştirilmiş metin: string.Format her çağrıldığında anahtarı güncel dilden çözer.
        /// Böylece LocalizedText dil değişince yenilendiğinde "{0} yap" içindeki tarif adı da yeni dilde yazılır.
        /// </summary>
        private sealed class LocalizedKeyArg
        {
            private readonly string key;

            public LocalizedKeyArg(string key) => this.key = key;

            public override string ToString()
            {
                LocalizationService service = Game != null ? Game.Localization : null;
                return service != null ? service.Get(key) : key ?? string.Empty;
            }
        }
    }
}
