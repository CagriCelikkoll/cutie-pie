using System;
using System.Collections;
using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Kitchen;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Mutfak Tezgâh ekranı (G23–G24): seçilen tarifin adım adım yapıldığı ekran. Kendi Canvas'ı olan prefab'dır
    /// (Prefabs/UI/Kitchen/CounterPanel.prefab). Tarif dışarıdan gelir: Begin(recipeId).
    /// Adım 1 (Malzemeler): tepsideki malzemeler herhangi bir sırayla kaseye sürüklenir; aşçı sıradaki malzemeyi önerir,
    /// o kart parlar. Kase dışına bırakılan malzeme yerine döner. Yanlış malzeme yoktur (tepside yalnızca bu tarifinkiler var).
    /// Adım 2 (Karıştır): hepsi eklenince başlar; kasede parmakla daire çizilir. %100'de "Hamur hazır!" görünür ve
    /// BatterReady(recipeId) yayınlanır.
    /// Adım 3 (Fırına koy, G24): tepsi gizlenir, kase sola kayar, yanında boş kalıp belirir, sağda fırın sırası görünür
    /// (GameManager.Instance.Ovens; kart sayısı KitchenSettings.maxOvenCount, açık olmayanlar kilitli).
    /// Kase kalıba sürüklenir ya da kaseye dokunulur → hamur kalıba dökülür. Dolu kalıp boş fırına sürüklenince
    /// Ovens.StartBake çağrılır; boş fırın yoksa aşçı uyarır ve kalıp tezgâhta bekler. Kilitli fırına dokununca
    /// UnlockRequested yayınlanır (dinleyen taraf UpgradesPanel.Open(UpgradeIds.ExtraOven) açar).
    /// Kalıp fırına girince 3. adım biter, aşçı "Pişerken yeni bir pasta yapabilirsin!" der; CounterSettings.bakeCloseDelay
    /// sonra panel kapanır ve BakingStarted(recipeId) yayınlanır (Cancelled gibi, kapanırken).
    /// Geri butonu fırına koymadan önce onay sorar; "Evet" tarifi iptal eder (ceza yok), Cancelled(recipeId) yayınlanır
    /// ve panel kapanır. Fırına koyduktan sonra iptal yoktur (geri butonu bir şey yapmaz).
    /// Tarifin adı ve ikonu GameConfig.kitchen'dan (salt okunur), malzemeler RecipeStepsLibrary'den gelir.
    /// Animasyonlar gerçek zamanla akar (Time.unscaledDeltaTime).
    /// </summary>
    public class CounterPanel : MonoBehaviour
    {
        private enum Stage
        {
            Idle,
            Ingredients,
            Mixing,

            // Adım 3: hamur hazır, kalıba dökülmeyi bekliyor.
            Ready,
            Pouring,

            // Kalıp dolu, boş fırına konmayı bekliyor.
            PanFilled,

            // Kalıp fırında; panel kapanmak üzere.
            Baked
        }

        // Adım çubuğundaki sıra (0 tabanlı).
        private const int StepIngredients = 0;
        private const int StepMix = 1;
        private const int StepBake = 2;

        private const string KeyProgressIngredients = "kitchen.counter.progress.ingredients";
        private const string KeyProgressMix = "kitchen.counter.progress.mix";
        private const string KeyHintMix = "kitchen.counter.hint.mix";
        private const string KeyIdleIngredients = "kitchen.idle.ingredients";
        private const string KeyIdleMix = "kitchen.idle.mix";
        private const string KeyHintPour = "kitchen.counter.hint.pour";
        private const string KeyHintOven = "kitchen.counter.hint.oven";
        private const string KeyHintOvensFull = "kitchen.counter.hint.ovens_full";
        private const string KeyHintBakingStarted = "kitchen.counter.hint.baking_started";
        private const string KeyBarStep = "kitchen.counter.bar.step";
        private const string KeyBarDoIngredients = "kitchen.counter.bar.do.ingredients";
        private const string KeyBarDoMix = "kitchen.counter.bar.do.mix";
        private const string KeyBarDoPour = "kitchen.counter.bar.do.pour";
        private const string KeyBarDoOven = "kitchen.counter.bar.do.oven";
        private const string KeyBarNext = "kitchen.counter.bar.next";

        // Fırına koyunca biten adım sayısı (Malzemeler, Karıştır, Fırına koy).
        private const int StepsDoneAfterBake = 3;

        // İpucu çubuğundaki ilerleme (adım 3 içinde).
        private const float PourProgress = 0f;
        private const float OvenProgress = 0.5f;
        private const float BakedProgress = 1f;

        private static readonly string[] StepNameKeys =
        {
            "kitchen.counter.step.ingredients",
            "kitchen.counter.step.mix",
            "kitchen.counter.step.bake",
            "kitchen.counter.step.decorate",
            "kitchen.counter.step.slice"
        };

        [SerializeField] private CounterSettings settings;
        [SerializeField] private RecipeStepsLibrary library;

        [Tooltip("Pasta görsellerinin eşlemesi (cakeSprites).")]
        [SerializeField] private CakeCabinetSettings cabinetSettings;

        [Tooltip("Gösterilip gizlenen tam ekran kutu (Screen: zemin + tasarım alanı).")]
        [SerializeField] private GameObject screen;

        [Header("Üst bar")]
        [SerializeField] private Button backButton;
        [SerializeField] private LocalizedText titleText;

        [Tooltip("Pastanın küçük ikonu; RecipeData.icon (yoksa ürünün simgesi) boşsa yer tutucu kalır.")]
        [SerializeField] private Image titleIcon;

        [Header("Adımlar ve aşçı")]
        [SerializeField] private StepTracker stepTracker;
        [SerializeField] private LocalizedText chefBubbleText;

        [Header("Tepsi ve kase")]
        [Tooltip("Malzeme tepsisi kutusu; adım 3'te gizlenir.")]
        [SerializeField] private GameObject tray;

        [Tooltip("Malzeme kartlarının eklendiği ızgara (GridLayoutGroup).")]
        [SerializeField] private RectTransform trayContainer;

        [Tooltip("Prefabs/UI/Kitchen/IngredientCard.prefab")]
        [SerializeField] private IngredientCard cardPrefab;

        [SerializeField] private MixingBowl bowl;

        [Tooltip("\"Hamur hazır!\" yazısı (kasenin üstünde).")]
        [SerializeField] private GameObject readyBanner;

        [Header("Adım 3: kalıp ve fırınlar")]
        [SerializeField] private CakePan pan;

        [Tooltip("Fırın kartlarının eklendiği dikey sütun (VerticalLayoutGroup); adım 3'te görünür.")]
        [SerializeField] private RectTransform ovenContainer;

        [Tooltip("Prefabs/UI/Kitchen/CounterOvenCard.prefab")]
        [SerializeField] private CounterOvenCard ovenCardPrefab;

        [Header("Sürükleme")]
        [Tooltip("Sürüklenen görselin çizildiği tam alan katman (tasarım alanının en üstünde).")]
        [SerializeField] private RectTransform dragLayer;

        [Tooltip("Kapalı kaydedilen sürükleme görseli.")]
        [SerializeField] private Image dragGhost;

        [Header("İpucu çubuğu")]
        [SerializeField] private LocalizedText hintStepText;
        [SerializeField] private LocalizedText hintDoText;
        [SerializeField] private LocalizedText hintNextText;

        [Tooltip("İlerleme dolgusu; genişliği anchorMax.x ile (0–1) sürülür.")]
        [SerializeField] private RectTransform hintProgressFill;

        [Header("Adım bitişi")]
        [Tooltip("\"Oldu!\" kutlaması (StepCelebrationUIBuilder kurar).")]
        [SerializeField] private StepCelebration celebration;

        [Header("Bırakma onayı")]
        [SerializeField] private GameObject leaveDialog;
        [SerializeField] private Button leaveYesButton;
        [SerializeField] private Button leaveNoButton;

        /// <summary>Karıştırma bitti, hamur hazır: tarif id'si. Panel açık kalır (adım 3 başlar).</summary>
        public event Action<string> BatterReady;

        /// <summary>
        /// Kalıp fırına girdi ve panel kapandı (bakeCloseDelay sonra): tarif id'si. Pişirme bu andan önce kaydedilmiştir
        /// (GameEvents.BakeStarted fırına girer girmez yayınlanır). Dinleyen taraf Pasta Dolabı'na dönebilir.
        /// </summary>
        public event Action<string> BakingStarted;

        /// <summary>Oyuncu tarifi fırından önce bıraktı (ceza yok): tarif id'si. Panel kapanır.</summary>
        public event Action<string> Cancelled;

        /// <summary>Kilitli fırına dokunuldu. Mutfak sahnesi bunu UpgradesPanel.Open(UpgradeIds.ExtraOven)'a bağlar.</summary>
        public event Action UnlockRequested;

        private readonly List<IngredientCard> cards = new List<IngredientCard>();
        private readonly List<CounterOvenCard> ovenCards = new List<CounterOvenCard>();
        private Stage stage = Stage.Idle;
        private string recipeId;
        private RecipeStepsData steps;
        private Sprite titlePlaceholder;
        private Color titlePlaceholderColor;
        private Sprite ghostPlaceholder;
        private GameObject ghostCopy;
        private IngredientCard draggedCard;
        private bool draggingBowl;
        private bool draggingPan;
        private Coroutine returnRoutine;
        private Action returnDone;
        private Coroutine layoutRoutine;
        private Coroutine pourRoutine;
        private Coroutine closeRoutine;
        private Vector2 bowlHomePosition;
        private bool hasBowlHome;
        private bool shownOvensFull;
        private readonly KitchenIdleHint idleHint = new KitchenIdleHint();

        public bool IsVisible => screen != null && screen.activeSelf;

        /// <summary>Tezgâhtaki tarif; Begin'den önce, iptalden ve fırından sonra null.</summary>
        public string RecipeId => recipeId;

        /// <summary>Hamur hazır (adım 3'teyiz: dökülmeyi ya da fırını bekliyor).</summary>
        public bool IsBatterReady => stage >= Stage.Ready && stage < Stage.Baked;

        /// <summary>Kalıp dolu, fırına konmayı bekliyor.</summary>
        public bool IsPanFilled => stage == Stage.PanFilled;

        private static GameManager Game => GameManager.Instance;

        private static KitchenSettings Kitchen => Game != null && Game.Config != null ? Game.Config.kitchen : null;

        private static IOvenService Ovens => Game != null ? Game.Ovens : null;

        // Adım 3 görünümü (kalıp + fırınlar) açık mı.
        private bool InBakeStep => stage >= Stage.Ready;

        // Kase yeni yerine kayarken ve kalıp belirirken sürükleme/dokunma kabul edilmez.
        private bool LayoutBusy => layoutRoutine != null;

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            if (settings == null || library == null || screen == null || backButton == null || stepTracker == null ||
                tray == null || trayContainer == null || cardPrefab == null || bowl == null || pan == null ||
                ovenContainer == null || ovenCardPrefab == null || dragLayer == null || dragGhost == null ||
                leaveDialog == null || leaveYesButton == null || leaveNoButton == null)
            {
                Debug.LogError("[CounterPanel] Referanslar eksik; 'Cutie Pie/UI/Tezgâh Oluştur' menüsünü çalıştırın.", this);
            }

            if (titleIcon != null)
            {
                titlePlaceholder = titleIcon.sprite;
                titlePlaceholderColor = titleIcon.color;
            }

            if (dragGhost != null)
            {
                ghostPlaceholder = dragGhost.sprite;
            }

            if (bowl != null)
            {
                bowlHomePosition = ((RectTransform)bowl.transform).anchoredPosition;
                hasBowlHome = true;
            }

            AddListener(backButton, HandleBackClicked);
            AddListener(leaveYesButton, HandleLeaveYes);
            AddListener(leaveNoButton, HandleLeaveNo);

            if (bowl != null)
            {
                bowl.MixProgressChanged += HandleMixProgress;
                bowl.MixCompleted += HandleMixCompleted;
                bowl.PourDragStarted += HandleBowlDragStarted;
                bowl.PourDragMoved += HandleBowlDragMoved;
                bowl.PourDragEnded += HandleBowlDragEnded;
                bowl.Tapped += HandleBowlTapped;
            }

            if (pan != null)
            {
                pan.DragStarted += HandlePanDragStarted;
                pan.DragMoved += HandlePanDragMoved;
                pan.DragEnded += HandlePanDragEnded;
            }

            // Tarif gelene kadar ekran kapalı.
            HideDragGhost();
            RestoreLayout();
            KitchenUIUtil.SetActive(leaveDialog, false);
            KitchenUIUtil.SetActive(readyBanner, false);
            KitchenUIUtil.SetActive(screen, false);
        }

        private void OnDestroy()
        {
            RemoveListener(backButton, HandleBackClicked);
            RemoveListener(leaveYesButton, HandleLeaveYes);
            RemoveListener(leaveNoButton, HandleLeaveNo);

            if (bowl != null)
            {
                bowl.MixProgressChanged -= HandleMixProgress;
                bowl.MixCompleted -= HandleMixCompleted;
                bowl.PourDragStarted -= HandleBowlDragStarted;
                bowl.PourDragMoved -= HandleBowlDragMoved;
                bowl.PourDragEnded -= HandleBowlDragEnded;
                bowl.Tapped -= HandleBowlTapped;
            }

            if (pan != null)
            {
                pan.DragStarted -= HandlePanDragStarted;
                pan.DragMoved -= HandlePanDragMoved;
                pan.DragEnded -= HandlePanDragEnded;
            }

            foreach (IngredientCard card in cards)
            {
                UnbindCard(card);
            }

            foreach (CounterOvenCard card in ovenCards)
            {
                if (card != null)
                {
                    card.UnlockClicked -= HandleOvenUnlockClicked;
                }
            }
        }

        // Fırın kartları her karede servisle karşılaştırılır: olayı olmayan değişimler (test aracıyla sıfırlama, saat kaydırma,
        // ek fırın) de bir karede görünür. Geri sayım da buradan akar.
        private void Update()
        {
            if (!IsVisible)
            {
                return;
            }

            UpdateIdleHint();
            if (!InBakeStep)
            {
                return;
            }

            RefreshOvens();

            // Fırınlar dolu / biri boşaldı: aşçının sözü güncellenir.
            if (stage == Stage.PanFilled && shownOvensFull == HasEmptyOven())
            {
                RefreshAll();
            }
        }

        // Malzeme ve karıştırma adımında bir süre ilerleme olmazsa aşçı ne yapılacağını kısaca söyler.
        private void UpdateIdleHint()
        {
            if ((stage != Stage.Ingredients && stage != Stage.Mixing) || celebration == null || IsDialogOpen)
            {
                return;
            }

            if (idleHint.Tick(Time.unscaledDeltaTime, celebration.IdleHintDelay))
            {
                KitchenUIUtil.SetKey(chefBubbleText, stage == Stage.Mixing ? KeyIdleMix : KeyIdleIngredients);
            }
        }

        // Adım bitti: kısa kutlama; hiçbir dokunuşu kesmez.
        private void Celebrate()
        {
            idleHint.Reset();
            if (celebration != null && bowl != null)
            {
                celebration.Play(bowl.transform, bowl.transform);
            }
        }

        private void StopCelebration()
        {
            idleHint.Reset();
            if (celebration != null)
            {
                celebration.Stop();
            }
        }

        // ------------------------------------------------------------------ Dış API

        /// <summary>
        /// Tezgâhı verilen tarifle baştan açar (adım 1). Tarif GameConfig.kitchen'da yoksa, malzemesi yoksa ya da adımları
        /// RecipeStepsLibrary'de yoksa açılmaz ve false döner. Önceki tarif varsa sessizce bırakılır (Cancelled / BakingStarted yayınlanmaz).
        /// </summary>
        public bool Begin(string newRecipeId)
        {
            KitchenSettings kitchen = Kitchen;
            RecipeData recipe = kitchen != null ? kitchen.FindRecipe(newRecipeId) : null;
            if (recipe == null || recipe.ingredients == null || recipe.ingredients.Length == 0)
            {
                Debug.LogError($"[CounterPanel] '{newRecipeId}' tarifi ya da malzemeleri yok (GameConfig.kitchen → RecipeData.ingredients).", this);
                return false;
            }

            RecipeStepsData data = library != null ? library.Find(newRecipeId) : null;
            if (data == null)
            {
                Debug.LogError($"[CounterPanel] '{newRecipeId}' için tezgâh adımları yok (Data/Tezgah/RecipeStepsLibrary).", this);
                return false;
            }

            StopRoutines();
            CancelDrag();
            ClearCards();
            RestoreLayout();
            StopCelebration();
            if (celebration != null)
            {
                celebration.Prepare();
            }

            recipeId = newRecipeId;
            steps = data;
            ApplyTitle(recipe);
            BuildCards(recipe);

            if (bowl != null)
            {
                bowl.ResetBowl(cards.Count, data.mixTurns, data.batterStartColor, data.batterReadyColor);
            }

            KitchenUIUtil.SetActive(readyBanner, false);
            KitchenUIUtil.SetActive(leaveDialog, false);
            KitchenUIUtil.SetActive(screen, true);

            stage = Stage.Ingredients;
            RefreshAll();
            return true;
        }

        /// <summary>Paneli gizler; tarif durumu korunur (Show ile kaldığı yerden görünür).</summary>
        public void Hide()
        {
            CancelDrag();
            KitchenUIUtil.SetActive(leaveDialog, false);
            KitchenUIUtil.SetActive(screen, false);
        }

        /// <summary>Gizlenmiş paneli kaldığı yerden gösterir; tarif yoksa bir şey yapmaz.</summary>
        public void Show()
        {
            if (stage == Stage.Idle)
            {
                return;
            }

            KitchenUIUtil.SetActive(screen, true);
            RefreshAll();
        }

        /// <summary>Test aracı: kalan malzemelerin hepsini kaseye ekler (adım 2 başlar).</summary>
        public void AutoCompleteIngredients()
        {
            if (stage != Stage.Ingredients)
            {
                return;
            }

            CancelDrag();
            foreach (IngredientCard card in cards.ToArray())
            {
                if (card != null && !card.IsAdded && stage == Stage.Ingredients)
                {
                    AddToBowl(card);
                }
            }
        }

        /// <summary>Test aracı: karıştırmayı hemen bitirir (BatterReady yayınlanır).</summary>
        public void AutoCompleteMixing()
        {
            if (stage == Stage.Mixing && bowl != null)
            {
                bowl.CompleteMixing();
            }
        }

        // ------------------------------------------------------------------ Kurulum

        private void ApplyTitle(RecipeData recipe)
        {
            KitchenUIUtil.SetKey(titleText, recipe.nameKey);

            KitchenUIUtil.SetIcon(titleIcon, KitchenUIUtil.GetCakeSprite(recipe, cabinetSettings), titlePlaceholder, titlePlaceholderColor);
        }

        // Tepsideki malzemeler ve sırası yalnızca RecipeData.ingredients'tan gelir; RecipeStepsData yalnızca miktar ve ipucu verir.
        private void BuildCards(RecipeData recipe)
        {
            if (cardPrefab == null || trayContainer == null)
            {
                return;
            }

            foreach (IngredientData ingredient in recipe.ingredients)
            {
                if (ingredient == null)
                {
                    continue;
                }

                IngredientEntry details = steps.Find(ingredient);
                if (details == null)
                {
                    Debug.LogWarning($"[CounterPanel] '{steps.name}' içinde '{ingredient.id}' kaydı yok; kart miktarsız ve ipucusuz açılır.", this);
                }

                IngredientCard card = Instantiate(cardPrefab, trayContainer, false);
                card.name = $"IngredientCard_{ingredient.id}";
                card.Bind(ingredient, details);
                card.DragStarted += HandleDragStarted;
                card.DragMoved += HandleDragMoved;
                card.DragEnded += HandleDragEnded;
                cards.Add(card);
            }

            if (steps.ingredients == null)
            {
                return;
            }

            foreach (IngredientEntry entry in steps.ingredients)
            {
                if (entry != null && entry.ingredient != null && Array.IndexOf(recipe.ingredients, entry.ingredient) < 0)
                {
                    Debug.LogWarning($"[CounterPanel] '{steps.name}' içindeki '{entry.ingredient.id}' kaydı '{recipe.id}' tarifinde yok; yok sayıldı.", this);
                }
            }
        }

        private void ClearCards()
        {
            foreach (IngredientCard card in cards)
            {
                if (card != null)
                {
                    UnbindCard(card);

                    // Destroy kare sonunda işler; kapatılan kart aynı karedeki yerleşim hesabına girmez.
                    card.gameObject.SetActive(false);
                    Destroy(card.gameObject);
                }
            }

            cards.Clear();
        }

        private void UnbindCard(IngredientCard card)
        {
            if (card == null)
            {
                return;
            }

            card.DragStarted -= HandleDragStarted;
            card.DragMoved -= HandleDragMoved;
            card.DragEnded -= HandleDragEnded;
        }

        // Adım 1–2 yerleşimi: tepsi açık, kase kendi yerinde; kalıp ve fırın sütunu kapalı.
        private void RestoreLayout()
        {
            KitchenUIUtil.SetActive(tray, true);
            if (bowl != null && hasBowlHome)
            {
                ((RectTransform)bowl.transform).anchoredPosition = bowlHomePosition;
            }

            if (pan != null)
            {
                pan.ResetPan();
                KitchenUIUtil.SetActive(pan, false);
            }

            KitchenUIUtil.SetActive(ovenContainer, false);
        }

        private void StopRoutines()
        {
            StopRoutine(ref layoutRoutine);
            StopRoutine(ref pourRoutine);
            StopRoutine(ref closeRoutine);
        }

        private void StopRoutine(ref Coroutine routine)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }
        }

        // ------------------------------------------------------------------ Adım 1: sürükle-bırak

        private void HandleDragStarted(IngredientCard card, PointerEventData eventData)
        {
            if (stage != Stage.Ingredients || card.IsAdded || IsDragging || IsDialogOpen)
            {
                return;
            }

            StopReturn();
            draggedCard = card;
            card.SetDragging(true);
            ShowGhost(card.Icon, eventData);
        }

        private void HandleDragMoved(IngredientCard card, PointerEventData eventData)
        {
            if (card != draggedCard)
            {
                return;
            }

            MoveGhost(eventData);
            if (bowl != null)
            {
                bowl.SetHover(bowl.ContainsScreenPoint(eventData.position, eventData.pressEventCamera));
            }
        }

        private void HandleDragEnded(IngredientCard card, PointerEventData eventData)
        {
            if (card != draggedCard)
            {
                return;
            }

            draggedCard = null;
            if (bowl != null)
            {
                bowl.SetHover(false);
            }

            if (stage == Stage.Ingredients && bowl != null && bowl.ContainsScreenPoint(eventData.position, eventData.pressEventCamera))
            {
                HideDragGhost();
                AddToBowl(card);
                return;
            }

            // Kase dışında bırakıldı: görsel karta geri süzülür.
            returnRoutine = StartCoroutine(ReturnGhost(card.Icon != null ? card.Icon.rectTransform : null, () =>
            {
                if (card != null)
                {
                    card.SetDragging(false);
                }
            }));
        }

        private bool IsDragging => draggedCard != null || draggingBowl || draggingPan;

        // Sürüklenen görsel: kaynağın görünümü kopyalanır (kaynak yoksa yer tutucu kutu, verilen renkte).
        private void ShowGhost(Image source, PointerEventData eventData, Color? colorOverride = null)
        {
            if (dragGhost == null)
            {
                return;
            }

            ClearGhostCopy();
            if (source != null)
            {
                dragGhost.sprite = source.sprite;
                dragGhost.type = source.type;
                dragGhost.preserveAspect = source.preserveAspect;
            }
            else
            {
                dragGhost.sprite = ghostPlaceholder;
                dragGhost.type = Image.Type.Sliced;
                dragGhost.preserveAspect = false;
            }

            Color color = colorOverride ?? (source != null ? source.color : Color.white);
            dragGhost.color = new Color(color.r, color.g, color.b, 1f);
            dragGhost.rectTransform.sizeDelta = Vector2.one * (settings != null ? settings.dragIconSize : 110f);
            dragGhost.gameObject.SetActive(true);
            dragGhost.transform.SetAsLastSibling();
            MoveGhost(eventData);
        }

        // Çok parçalı görsel (kase, kalıp) bütün olarak kopyalanır; sürükleme görselinin kendisi görünmez, yalnızca taşır.
        private void ShowGhostCopy(RectTransform source, PointerEventData eventData)
        {
            if (dragGhost == null)
            {
                return;
            }

            ShowGhost(null, eventData);
            if (source == null)
            {
                return;
            }

            ClearGhostCopy();
            dragGhost.enabled = false;
            ghostCopy = Instantiate(source.gameObject, dragGhost.transform, false);
            ghostCopy.name = "GhostCopy";
            var copy = (RectTransform)ghostCopy.transform;
            copy.anchoredPosition = Vector2.zero;
            copy.localRotation = Quaternion.identity;
            copy.localScale = Vector3.one * (settings != null ? settings.ghostCopyScale : 1f);
            foreach (Graphic graphic in ghostCopy.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
            }
        }

        private void ClearGhostCopy()
        {
            if (ghostCopy != null)
            {
                Destroy(ghostCopy);
                ghostCopy = null;
            }

            if (dragGhost != null)
            {
                dragGhost.enabled = true;
            }
        }

        private void MoveGhost(PointerEventData eventData)
        {
            if (dragGhost == null || dragLayer == null || !dragGhost.gameObject.activeSelf)
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, eventData.position, eventData.pressEventCamera,
                    out Vector2 local))
            {
                dragGhost.rectTransform.anchoredPosition = local;
            }
        }

        // Görsel hedefe geri süzülür, sonra gizlenir ve done çağrılır.
        private IEnumerator ReturnGhost(RectTransform target, Action done)
        {
            returnDone = done;
            RectTransform ghost = dragGhost != null ? dragGhost.rectTransform : null;
            if (ghost != null && target != null && dragLayer != null)
            {
                Vector2 from = ghost.anchoredPosition;
                Vector2 to = dragLayer.InverseTransformPoint(target.position);
                float duration = settings != null ? settings.returnDuration : 0.25f;
                for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
                {
                    ghost.anchoredPosition = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                    yield return null;
                }
            }

            returnRoutine = null;
            returnDone = null;
            HideDragGhost();
            done?.Invoke();
        }

        private void AddToBowl(IngredientCard card)
        {
            idleHint.Reset();
            card.MarkAdded();
            if (bowl != null)
            {
                Image icon = card.Icon;
                bowl.AddIngredient(card.Ingredient, icon != null ? icon.sprite : null, icon != null ? icon.color : Color.white,
                    icon != null ? icon.type : Image.Type.Simple);
            }

            if (AddedCount >= cards.Count)
            {
                StartMixing();
            }
            else
            {
                RefreshAll();
            }
        }

        // Yarıdaki sürükleme / geri dönüş hemen bitirilir (panel kapanırken, yeni tarifte, onay açılınca).
        private void CancelDrag()
        {
            StopReturn();
            if (draggedCard != null)
            {
                draggedCard.SetDragging(false);
                draggedCard = null;
            }

            foreach (IngredientCard card in cards)
            {
                if (card != null && !card.IsAdded)
                {
                    card.SetDragging(false);
                }
            }

            draggingBowl = false;
            draggingPan = false;
            if (pan != null)
            {
                pan.SetDragging(false);
                pan.SetHover(false);
            }

            SetOvenHover(null);

            if (bowl != null)
            {
                bowl.SetHover(false);
            }

            HideDragGhost();
        }

        private void StopReturn()
        {
            if (returnRoutine != null)
            {
                StopCoroutine(returnRoutine);
                returnRoutine = null;
            }

            // Yarıda kesilen dönüşün kaynağı (kart / kalıp) soluk kalmasın.
            Action done = returnDone;
            returnDone = null;
            done?.Invoke();
        }

        private void HideDragGhost()
        {
            ClearGhostCopy();
            if (dragGhost != null)
            {
                dragGhost.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ Adım 2: karıştırma

        private void StartMixing()
        {
            stage = Stage.Mixing;
            if (bowl != null)
            {
                bowl.BeginMixing();
            }

            Celebrate();
            RefreshAll();
        }

        private void HandleMixProgress(float progress)
        {
            if (stage == Stage.Mixing)
            {
                idleHint.Reset();
                RefreshAll();
            }
        }

        private void HandleMixCompleted()
        {
            if (stage != Stage.Mixing)
            {
                return;
            }

            stage = Stage.Ready;
            KitchenUIUtil.SetActive(readyBanner, true);
            Celebrate();
            layoutRoutine = StartCoroutine(EnterBakeLayout());
            RefreshAll();
            BatterReady?.Invoke(recipeId);
        }

        // ------------------------------------------------------------------ Adım 3: yerleşim

        // Tepsi gizlenir, fırın sütunu açılır, kase yeni yerine kayar, sonra kalıp büyüyerek belirir.
        private IEnumerator EnterBakeLayout()
        {
            KitchenUIUtil.SetActive(tray, false);
            KitchenUIUtil.SetActive(ovenContainer, true);
            EnsureOvenCards();
            RefreshOvens();

            RectTransform panVisual = null;
            if (pan != null)
            {
                pan.ResetPan();
                KitchenUIUtil.SetActive(pan, true);
                panVisual = pan.Visual;
                if (panVisual != null)
                {
                    panVisual.localScale = Vector3.zero;
                }
            }

            if (bowl != null && settings != null)
            {
                var bowlTf = (RectTransform)bowl.transform;
                Vector2 from = bowlTf.anchoredPosition;
                Vector2 to = settings.bakeBowlPosition;
                for (float t = 0f; t < settings.bowlMoveDuration; t += Time.unscaledDeltaTime)
                {
                    bowlTf.anchoredPosition = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / settings.bowlMoveDuration));
                    yield return null;
                }

                bowlTf.anchoredPosition = to;
            }

            if (panVisual != null && settings != null)
            {
                for (float t = 0f; t < settings.panAppearDuration; t += Time.unscaledDeltaTime)
                {
                    panVisual.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, t / settings.panAppearDuration);
                    yield return null;
                }

                panVisual.localScale = Vector3.one;
            }

            layoutRoutine = null;
        }

        private void EnsureOvenCards()
        {
            if (ovenCards.Count > 0 || ovenCardPrefab == null || ovenContainer == null)
            {
                return;
            }

            KitchenSettings kitchen = Kitchen;
            IOvenService ovens = Ovens;
            if (kitchen == null || ovens == null)
            {
                Debug.LogError("[CounterPanel] GameConfig.kitchen veya fırın servisi yok; fırın sırası kurulamadı.", this);
                return;
            }

            int count = Mathf.Max(kitchen.maxOvenCount, ovens.Count);
            for (int i = 0; i < count; i++)
            {
                CounterOvenCard card = Instantiate(ovenCardPrefab, ovenContainer, false);
                card.name = $"CounterOvenCard_{i + 1}";
                card.Bind(i);
                card.UnlockClicked += HandleOvenUnlockClicked;
                ovenCards.Add(card);
            }
        }

        private void RefreshOvens()
        {
            IOvenService ovens = Ovens;
            if (ovens == null)
            {
                return;
            }

            foreach (CounterOvenCard card in ovenCards)
            {
                if (card == null)
                {
                    continue;
                }

                CounterOvenCard.View view = DesiredView(card, ovens, out RecipeData recipe);
                card.Apply(view, recipe, view == CounterOvenCard.View.Baking ? ovens.GetRemainingSeconds(card.Index) : 0f);
            }
        }

        // Servisin durumundan kartın görünümü. Tarifi bilinmeyen dolu fırın boş sayılır (OvenService de öyle döner).
        // Kart aynı tarifi gösteriyorsa tarif yeniden aranmaz.
        private static CounterOvenCard.View DesiredView(CounterOvenCard card, IOvenService ovens, out RecipeData recipe)
        {
            recipe = null;
            int i = card.Index;
            if (i >= ovens.Count)
            {
                return CounterOvenCard.View.Locked;
            }

            OvenState state = ovens.GetState(i);
            if (state == OvenState.Empty)
            {
                return CounterOvenCard.View.Empty;
            }

            string id = ovens.GetRecipeId(i);
            recipe = card.Recipe != null && card.Recipe.id == id ? card.Recipe
                : Kitchen != null ? Kitchen.FindRecipe(id) : null;
            if (recipe == null)
            {
                return CounterOvenCard.View.Empty;
            }

            return state == OvenState.Ready ? CounterOvenCard.View.Ready : CounterOvenCard.View.Baking;
        }

        private static bool HasEmptyOven()
        {
            IOvenService ovens = Ovens;
            if (ovens == null)
            {
                return false;
            }

            for (int i = 0; i < ovens.Count; i++)
            {
                if (ovens.GetState(i) == OvenState.Empty)
                {
                    return true;
                }
            }

            return false;
        }

        private void HandleOvenUnlockClicked(CounterOvenCard card)
        {
            if (!IsDialogOpen && stage != Stage.Baked)
            {
                UnlockRequested?.Invoke();
            }
        }

        // ------------------------------------------------------------------ Adım 3: kalıba dökme

        private bool CanPour => stage == Stage.Ready && !LayoutBusy && !IsDialogOpen;

        private void HandleBowlTapped()
        {
            if (CanPour && !IsDragging)
            {
                StartPour();
            }
        }

        private void HandleBowlDragStarted(PointerEventData eventData)
        {
            if (!CanPour || IsDragging)
            {
                return;
            }

            StopReturn();
            draggingBowl = true;
            ShowGhostCopy(bowl != null ? bowl.Visual : null, eventData);
        }

        private void HandleBowlDragMoved(PointerEventData eventData)
        {
            if (!draggingBowl)
            {
                return;
            }

            MoveGhost(eventData);
            if (pan != null)
            {
                pan.SetHover(pan.ContainsScreenPoint(eventData.position, eventData.pressEventCamera));
            }
        }

        private void HandleBowlDragEnded(PointerEventData eventData)
        {
            if (!draggingBowl)
            {
                return;
            }

            draggingBowl = false;
            if (pan != null)
            {
                pan.SetHover(false);
            }

            if (stage == Stage.Ready && pan != null && pan.ContainsScreenPoint(eventData.position, eventData.pressEventCamera))
            {
                HideDragGhost();
                StartPour();
                return;
            }

            returnRoutine = StartCoroutine(ReturnGhost(bowl != null ? (RectTransform)bowl.transform : null, null));
        }

        private void StartPour()
        {
            stage = Stage.Pouring;
            KitchenUIUtil.SetActive(readyBanner, false);
            if (bowl != null)
            {
                bowl.BeginPour();
            }

            pourRoutine = StartCoroutine(Pour());
            RefreshAll();
        }

        // Kase eğilip geri döner, hamuru azalır; kalıp aynı anda dolar.
        private IEnumerator Pour()
        {
            float duration = settings != null ? settings.pourDuration : 0.7f;
            float tilt = settings != null ? settings.pourTiltDegrees : 35f;
            Color color = bowl != null ? bowl.BatterColor : Color.white;

            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                if (bowl != null)
                {
                    bowl.SetPour(k, tilt);
                }

                if (pan != null)
                {
                    pan.SetFill(Mathf.SmoothStep(0f, 1f, k), color);
                }

                yield return null;
            }

            if (bowl != null)
            {
                bowl.SetPour(1f, tilt);
            }

            if (pan != null)
            {
                pan.SetFill(1f, color);
            }

            pourRoutine = null;
            stage = Stage.PanFilled;
            RefreshAll();
        }

        // ------------------------------------------------------------------ Adım 3: kalıbı fırına koyma

        private void HandlePanDragStarted(CakePan source, PointerEventData eventData)
        {
            if (stage != Stage.PanFilled || IsDragging || IsDialogOpen)
            {
                return;
            }

            StopReturn();
            draggingPan = true;
            source.SetDragging(true);
            ShowGhostCopy(source.Body, eventData);
        }

        private void HandlePanDragMoved(CakePan source, PointerEventData eventData)
        {
            if (!draggingPan)
            {
                return;
            }

            MoveGhost(eventData);
            CounterOvenCard target = OvenAt(eventData);
            SetOvenHover(target != null && target.CurrentView == CounterOvenCard.View.Empty ? target : null);
        }

        private void HandlePanDragEnded(CakePan source, PointerEventData eventData)
        {
            if (!draggingPan)
            {
                return;
            }

            draggingPan = false;
            SetOvenHover(null);

            CounterOvenCard target = OvenAt(eventData);
            if (stage == Stage.PanFilled && target != null && target.CurrentView == CounterOvenCard.View.Empty &&
                TryStartBake(target.Index))
            {
                HideDragGhost();
                source.SetDragging(false);
                OnBaked();
                return;
            }

            // Boş olmayan fırına ya da dışarı bırakıldı: kalıp tezgâhta bekler. Boş fırın yoksa aşçı zaten uyarıyor.
            returnRoutine = StartCoroutine(ReturnGhost(source.Batter != null ? source.Batter.rectTransform : null,
                () => source.SetDragging(false)));
        }

        private bool TryStartBake(int ovenIndex)
        {
            IOvenService ovens = Ovens;
            if (ovens == null || string.IsNullOrEmpty(recipeId))
            {
                return false;
            }

            if (ovens.StartBake(ovenIndex, recipeId))
            {
                return true;
            }

            Debug.LogWarning($"[CounterPanel] Fırın {ovenIndex}: '{recipeId}' pişirilemedi.", this);
            RefreshOvens();
            return false;
        }

        private CounterOvenCard OvenAt(PointerEventData eventData)
        {
            foreach (CounterOvenCard card in ovenCards)
            {
                if (card != null && card.ContainsScreenPoint(eventData.position, eventData.pressEventCamera))
                {
                    return card;
                }
            }

            return null;
        }

        private void SetOvenHover(CounterOvenCard hovered)
        {
            foreach (CounterOvenCard card in ovenCards)
            {
                if (card != null)
                {
                    card.SetHover(card == hovered);
                }
            }
        }

        // Kalıp fırında: 3. adım biter, aşçı konuşur; kısa süre sonra panel kapanır ve BakingStarted yayınlanır.
        private void OnBaked()
        {
            stage = Stage.Baked;
            KitchenUIUtil.SetActive(pan, false);
            KitchenUIUtil.SetActive(leaveDialog, false);
            RefreshOvens();
            RefreshAll();
            closeRoutine = StartCoroutine(CloseAfterBake());
        }

        private IEnumerator CloseAfterBake()
        {
            float delay = settings != null ? settings.bakeCloseDelay : 1.5f;
            for (float t = 0f; t < delay; t += Time.unscaledDeltaTime)
            {
                yield return null;
            }

            closeRoutine = null;
            string bakedId = recipeId;
            ResetToIdle();
            BakingStarted?.Invoke(bakedId);
        }

        // Tarif biter (fırın ya da iptal): her şey adım 1 yerleşimine döner, panel kapanır.
        private void ResetToIdle()
        {
            StopRoutines();
            StopCelebration();
            KitchenUIUtil.SetActive(leaveDialog, false);
            CancelDrag();
            ClearCards();
            stage = Stage.Idle;
            recipeId = null;
            steps = null;
            KitchenUIUtil.SetActive(readyBanner, false);
            RestoreLayout();
            KitchenUIUtil.SetActive(screen, false);
        }

        // ------------------------------------------------------------------ Bırakma onayı

        private bool IsDialogOpen => leaveDialog != null && leaveDialog.activeSelf;

        private void HandleBackClicked()
        {
            // Fırına koyduktan sonra iptal yok.
            if (stage == Stage.Idle || stage == Stage.Baked)
            {
                return;
            }

            CancelDrag();
            KitchenUIUtil.SetActive(leaveDialog, true);
        }

        private void HandleLeaveNo() => KitchenUIUtil.SetActive(leaveDialog, false);

        /// <summary>
        /// Android geri tuşu (KitchenScreen'in IBackHandler'ı çağırır): bırakma onayı açıksa "Hayır", değilse Geri butonu.
        /// Tezgâh görünmüyorsa false (olay alttakine geçer); görünüyorsa her zaman true (geri tezgâhtan dışarı sızmaz).
        /// </summary>
        public bool HandleBack()
        {
            if (!IsVisible)
            {
                return false;
            }

            if (IsDialogOpen)
            {
                HandleLeaveNo();
            }
            else
            {
                HandleBackClicked();
            }

            return true;
        }

        private void HandleLeaveYes()
        {
            if (stage == Stage.Baked)
            {
                KitchenUIUtil.SetActive(leaveDialog, false);
                return;
            }

            string cancelledId = recipeId;
            ResetToIdle();
            Cancelled?.Invoke(cancelledId);
        }

        // ------------------------------------------------------------------ Görünüm

        private int AddedCount
        {
            get
            {
                int added = 0;
                foreach (IngredientCard card in cards)
                {
                    if (card != null && card.IsAdded)
                    {
                        added++;
                    }
                }

                return added;
            }
        }

        // Sıradaki öneri: listede henüz eklenmemiş ilk malzeme.
        private IngredientCard NextCard
        {
            get
            {
                foreach (IngredientCard card in cards)
                {
                    if (card != null && !card.IsAdded)
                    {
                        return card;
                    }
                }

                return null;
            }
        }

        private void RefreshAll()
        {
            int total = cards.Count;
            int added = AddedCount;
            IngredientCard next = stage == Stage.Ingredients ? NextCard : null;

            foreach (IngredientCard card in cards)
            {
                if (card != null)
                {
                    card.SetSuggested(card == next);
                }
            }

            int mixPercent = bowl != null ? Mathf.RoundToInt(bowl.MixProgress * 100f) : 0;
            switch (stage)
            {
                case Stage.Ingredients:
                    ShowSteps(StepIngredients, KeyProgressIngredients, added, total);
                    KitchenUIUtil.SetKey(chefBubbleText, next != null ? next.HintKey : string.Empty);
                    ShowHintBar(StepIngredients, KeyBarDoIngredients, total > 0 ? (float)added / total : 0f);
                    break;
                case Stage.Mixing:
                    ShowSteps(StepMix, KeyProgressMix, mixPercent);
                    KitchenUIUtil.SetKey(chefBubbleText, KeyHintMix);
                    ShowHintBar(StepMix, KeyBarDoMix, bowl != null ? bowl.MixProgress : 0f);
                    break;
                case Stage.Ready:
                case Stage.Pouring:
                    ShowSteps(StepBake, null);
                    KitchenUIUtil.SetKey(chefBubbleText, KeyHintPour);
                    ShowHintBar(StepBake, KeyBarDoPour, PourProgress);
                    break;
                case Stage.PanFilled:
                    shownOvensFull = !HasEmptyOven();
                    ShowSteps(StepBake, null);
                    KitchenUIUtil.SetKey(chefBubbleText, shownOvensFull ? KeyHintOvensFull : KeyHintOven);
                    ShowHintBar(StepBake, KeyBarDoOven, OvenProgress);
                    break;
                case Stage.Baked:
                    if (stepTracker != null)
                    {
                        stepTracker.ShowCompleted(StepsDoneAfterBake);
                    }

                    KitchenUIUtil.SetKey(chefBubbleText, KeyHintBakingStarted);
                    ShowHintBar(StepBake, KeyBarDoOven, BakedProgress);
                    break;
            }
        }

        private void ShowSteps(int activeIndex, string subKey, params object[] args)
        {
            if (stepTracker != null)
            {
                stepTracker.Show(activeIndex, subKey, args);
            }
        }

        // "Adım 2 · Kasede parmağınla daire çiz · Sıradaki: Fırına koy" + ilerleme çubuğu.
        private void ShowHintBar(int stepIndex, string doKey, float progress)
        {
            KitchenUIUtil.SetKey(hintStepText, KeyBarStep, stepIndex + 1);
            KitchenUIUtil.SetKey(hintDoText, doKey);

            int nextIndex = stepIndex + 1;
            bool hasNext = nextIndex < StepNameKeys.Length;
            KitchenUIUtil.SetActive(hintNextText, hasNext);
            if (hasNext)
            {
                KitchenUIUtil.SetKey(hintNextText, KeyBarNext, new LocalizedKeyArg(StepNameKeys[nextIndex]));
            }

            if (hintProgressFill != null)
            {
                hintProgressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), hintProgressFill.anchorMax.y);
            }
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }
    }
}
