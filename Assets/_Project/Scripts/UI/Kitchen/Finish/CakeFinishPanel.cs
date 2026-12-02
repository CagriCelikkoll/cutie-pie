using System;
using System.Collections;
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
    /// Süsle (adım 4) ve Dilimle (adım 5) ekranı (G25). Kendi Canvas'ı olan prefab'dır (Prefabs/UI/Kitchen/CakeFinishPanel.prefab);
    /// tezgâhla aynı görünüm dili: üst bar, 5 adımlı çubuk (1–3 ✓), aşçı + balon, ipucu çubuğu, onay kutusu.
    /// Açılış: Pasta Dolabı'ndaki "Çıkar" → DecorateAndSliceCollectHandler → Begin(ovenIndex). Opened yayınlanır.
    /// Parti süsleme ve dilimleme boyunca fırında Ready kalır (uygulama kapanırsa kaybolmaz, Shop rozeti bozulmaz);
    /// Core yalnızca en sonda çağrılır:
    /// - Kesimler bitince Ovens.CollectWithDecoration(fırın, krema id, süs id). Krema ve süs tarifteki gibiyse
    ///   (RecipeData.perfectFrosting / perfectTopping) Core bonus dilim ekler; yanlışsa ceza yok.
    /// - Geri → "Pastayı süslemeden dolaba koyalım mı?" Evet → Ovens.Collect (bonussuz). Hayır → devam.
    /// Sonra eklenen dilimler dolap hedefine uçar (SliceFlyAnimator), özet görünür ("+8 dilim", kusursuzsa "+1 bonus!" ve yıldız),
    /// CakeFinishSettings.summaryDuration sonra panel kapanır ve Closed(sonuç) yayınlanır (dinleyen taraf dolabı açar).
    /// Dolap taşarsa (sonuçta lostSlices > 0; Core ayrıca StockOverflow yayınlar) aşçı "Dolap doldu" der.
    /// Parti bu arada fırından kaybolduysa (test aracıyla sıfırlama) sonuç null'dur; aşçı uyarır, panel kapanır, Closed(null).
    /// Doğru krema/süs RecipeData'dan (Core, salt okunur), kek tabanı RecipeStepsData.cakeBase'ten,
    /// seçenekler KitchenSettings.GetParts(Cream / Decoration)'dan gelir. Animasyonlar gerçek zamanla akar.
    /// </summary>
    public class CakeFinishPanel : MonoBehaviour
    {
        private enum Stage
        {
            Idle,
            Decorate,
            Slice,

            // Parti toplandı; dilimler dolaba uçuyor.
            Flying,
            Summary,

            // Toplanamadı (parti fırında değil); panel kapanmak üzere.
            Failed
        }

        // Adım çubuğundaki sıra (0 tabanlı): 1–3 tezgâhta biter.
        private const int StepDecorate = 3;
        private const int StepSlice = 4;
        private const int StepCount = 5;

        // Süsleme seçimleri: krema + süs.
        private const int DecorateChoices = 2;

        private static readonly Vector2 TopCenter = new Vector2(0.5f, 0.5f);

        private const string KeyBarStep = "kitchen.counter.bar.step";
        private const string KeyBarNext = "kitchen.counter.bar.next";
        private const string KeyStepSlice = "kitchen.counter.step.slice";
        private const string KeyProgressDecorate = "kitchen.finish.progress.decorate";
        private const string KeyProgressSlice = "kitchen.finish.progress.slice";
        private const string KeyBarDoDecorate = "kitchen.finish.bar.do.decorate";
        private const string KeyHintPickCream = "kitchen.finish.hint.pick_cream";
        private const string KeyHintPickTopping = "kitchen.finish.hint.pick_topping";
        private const string KeyHintPerfect = "kitchen.finish.hint.perfect";
        private const string KeyHintNotPerfect = "kitchen.finish.hint.not_perfect";
        private const string KeyHintReady = "kitchen.finish.hint.ready";
        private const string KeyHintSwipe = "kitchen.finish.hint.swipe";
        private const string KeyHintCollected = "kitchen.finish.hint.collected";
        private const string KeyHintCollectedPerfect = "kitchen.finish.hint.collected_perfect";
        private const string KeyHintOverflow = "kitchen.finish.hint.overflow";
        private const string KeyHintMissing = "kitchen.finish.hint.missing";
        private const string KeySummarySlices = "kitchen.finish.summary.slices";
        private const string KeySummaryBonus = "kitchen.finish.summary.bonus";

        [SerializeField] private CakeFinishSettings settings;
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

        [Header("Pasta")]
        [Tooltip("Prefabs/UI/Kitchen/CakeView.prefab örneği; iki adımda da ortadaki kek.")]
        [SerializeField] private CakeView cakeView;

        [Header("Adım 4: Süsle")]
        [SerializeField] private GameObject decorateGroup;

        [Tooltip("Krema seçeneklerinin eklendiği ızgara.")]
        [SerializeField] private RectTransform creamContainer;

        [Tooltip("Süs seçeneklerinin eklendiği ızgara.")]
        [SerializeField] private RectTransform toppingContainer;

        [Tooltip("Prefabs/UI/Kitchen/PartOption.prefab")]
        [SerializeField] private PartOption optionPrefab;

        [Tooltip("\"Tarifte:\" kartı; tarifte doğru krema/süs atanmamışsa gizlenir.")]
        [SerializeField] private GameObject recipeCard;

        [SerializeField] private Image recipeCreamSwatch;
        [SerializeField] private LocalizedText recipeCreamName;
        [SerializeField] private Image recipeToppingSwatch;
        [SerializeField] private LocalizedText recipeToppingName;
        [SerializeField] private Button doneButton;

        [Header("Adım 5: Dilimle")]
        [SerializeField] private GameObject sliceGroup;

        [Tooltip("Kekin üstündeki kesik çizgiler (4 çizgi = 8 dilim).")]
        [SerializeField] private CutLine[] cutLines;

        [Tooltip("Dilimlerin uçtuğu \"Pasta Dolabı\" hedefi.")]
        [SerializeField] private RectTransform cabinetTarget;

        [Tooltip("Hedef kutusundaki pasta görseli (cakeSprites; yoksa ürün simgesi, o da yoksa yer tutucu).")]
        [SerializeField] private Image targetIcon;

        [Tooltip("Kekin üstündeki kaydırma alanı (sürükle-kes).")]
        [SerializeField] private CakeSwipeArea swipeArea;

        [SerializeField] private SliceFlyAnimator flyAnimator;

        [Header("Özet")]
        [SerializeField] private GameObject summaryGroup;
        [SerializeField] private LocalizedText summarySlicesText;
        [SerializeField] private GameObject bonusGroup;
        [SerializeField] private LocalizedText bonusText;
        [SerializeField] private RectTransform bonusStar;

        [Header("İpucu çubuğu")]
        [SerializeField] private LocalizedText hintStepText;
        [SerializeField] private LocalizedText hintDoText;
        [SerializeField] private LocalizedText hintNextText;

        [Tooltip("İlerleme dolgusu; genişliği anchorMax.x ile (0–1) sürülür.")]
        [SerializeField] private RectTransform hintProgressFill;

        [Header("Süslemeden bırakma onayı")]
        [SerializeField] private GameObject leaveDialog;
        [SerializeField] private Button leaveYesButton;
        [SerializeField] private Button leaveNoButton;

        /// <summary>Panel açıldı: süslenen fırının indeksi. Dinleyen taraf Pasta Dolabı'nı gizler.</summary>
        public event Action<int> Opened;

        /// <summary>
        /// Panel kapandı. Sonuç: toplanan parti (bonussuz bırakılınca da doldurulur); parti fırında bulunamadıysa null.
        /// Dinleyen taraf Pasta Dolabı'nı yeniden açar.
        /// </summary>
        public event Action<BatchCollectResult> Closed;

        private readonly List<PartOption> creamOptions = new List<PartOption>();
        private readonly List<PartOption> toppingOptions = new List<PartOption>();
        private Stage stage = Stage.Idle;
        private int ovenIndex = -1;
        private RecipeData recipe;
        private RecipeStepsData steps;
        private CakePartData selectedCream;
        private CakePartData selectedTopping;
        private BatchCollectResult result;
        private bool optionsBuilt;
        private Sprite titlePlaceholder;
        private Color titlePlaceholderColor;
        private Sprite swatchPlaceholder;
        private Coroutine closeRoutine;
        private Coroutine targetPopRoutine;
        private Coroutine starRoutine;
        private Coroutine shakeRoutine;
        private Sprite targetPlaceholder;
        private Color targetPlaceholderColor;

        public bool IsVisible => screen != null && screen.activeSelf;

        /// <summary>Bir parti üzerinde çalışılıyor (Begin'den kapanışa kadar).</summary>
        public bool IsBusy => stage != Stage.Idle;

        /// <summary>Süslenen fırın; boştayken -1.</summary>
        public int OvenIndex => ovenIndex;

        /// <summary>Test aracı için aşamanın adı.</summary>
        public string StageName => stage.ToString();

        public string SelectedCreamId => selectedCream != null ? selectedCream.id : null;

        public string SelectedToppingId => selectedTopping != null ? selectedTopping.id : null;

        public int CutCount
        {
            get
            {
                int count = 0;
                if (cutLines != null)
                {
                    foreach (CutLine line in cutLines)
                    {
                        if (line != null && line.IsCut)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }
        }

        private int TotalCuts => cutLines != null ? cutLines.Length : 0;

        private static GameManager Game => GameManager.Instance;

        private static KitchenSettings Kitchen => Game != null && Game.Config != null ? Game.Config.kitchen : null;

        private static IOvenService Ovens => Game != null ? Game.Ovens : null;

        private bool IsDialogOpen => leaveDialog != null && leaveDialog.activeSelf;

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            if (settings == null || library == null || screen == null || backButton == null || stepTracker == null ||
                cakeView == null || decorateGroup == null || creamContainer == null || toppingContainer == null ||
                optionPrefab == null || doneButton == null || sliceGroup == null || cutLines == null || cutLines.Length == 0 ||
                cabinetTarget == null || targetIcon == null || swipeArea == null || flyAnimator == null || summaryGroup == null || leaveDialog == null ||
                leaveYesButton == null || leaveNoButton == null)
            {
                Debug.LogError("[CakeFinishPanel] Referanslar eksik; 'Cutie Pie/UI/Süsle-Dilimle Oluştur' menüsünü çalıştırın.", this);
            }

            if (titleIcon != null)
            {
                titlePlaceholder = titleIcon.sprite;
                titlePlaceholderColor = titleIcon.color;
            }

            if (recipeCreamSwatch != null)
            {
                swatchPlaceholder = recipeCreamSwatch.sprite;
            }

            AddListener(backButton, HandleBackClicked);
            AddListener(doneButton, HandleDoneClicked);
            AddListener(leaveYesButton, HandleLeaveYes);
            AddListener(leaveNoButton, HandleLeaveNo);

            if (targetIcon != null)
            {
                targetPlaceholder = targetIcon.sprite;
                targetPlaceholderColor = targetIcon.color;
            }

            if (swipeArea != null)
            {
                swipeArea.CanSwipe = () => CanCut;
                swipeArea.Swiped += HandleSwiped;
            }

            // Parti gelene kadar ekran kapalı.
            KitchenUIUtil.SetActive(leaveDialog, false);
            KitchenUIUtil.SetActive(summaryGroup, false);
            KitchenUIUtil.SetActive(screen, false);
        }

        // Son kesimin sallanması kapanma yüzünden yarıda kaldıysa, yeniden açılınca toplama yapılır.
        private void OnEnable() => HandleCutDone();

        // Coroutine kapanınca durur; kek eğik kalmasın. Kapanırken toplama yapılmaz (parti fırında Ready kalır).
        private void OnDisable() => StopShake();

        private void OnDestroy()
        {
            RemoveListener(backButton, HandleBackClicked);
            RemoveListener(doneButton, HandleDoneClicked);
            RemoveListener(leaveYesButton, HandleLeaveYes);
            RemoveListener(leaveNoButton, HandleLeaveNo);

            if (swipeArea != null)
            {
                swipeArea.CanSwipe = null;
                swipeArea.Swiped -= HandleSwiped;
            }

            foreach (PartOption option in creamOptions)
            {
                if (option != null)
                {
                    option.Clicked -= HandleOptionClicked;
                }
            }

            foreach (PartOption option in toppingOptions)
            {
                if (option != null)
                {
                    option.Clicked -= HandleOptionClicked;
                }
            }
        }

        // ------------------------------------------------------------------ Dış API

        /// <summary>
        /// Hazır fırındaki partiyle süslemeyi başlatır (adım 4). Panel zaten bir partiyle meşgulse, fırın hazır değilse ya da
        /// tarif bilinmiyorsa açılmaz ve false döner. Fırına dokunulmaz (parti Ready kalır).
        /// </summary>
        public bool Begin(int newOvenIndex)
        {
            if (stage != Stage.Idle)
            {
                return false;
            }

            IOvenService ovens = Ovens;
            KitchenSettings kitchen = Kitchen;
            if (ovens == null || kitchen == null || ovens.GetState(newOvenIndex) != OvenState.Ready)
            {
                Debug.LogWarning($"[CakeFinishPanel] Fırın {newOvenIndex} hazır değil (ya da servis yok); süsleme açılmadı.", this);
                return false;
            }

            RecipeData found = kitchen.FindRecipe(ovens.GetRecipeId(newOvenIndex));
            if (found == null || found.product == null)
            {
                Debug.LogWarning($"[CakeFinishPanel] Fırın {newOvenIndex}: tarif bulunamadı; süsleme açılmadı.", this);
                return false;
            }

            ovenIndex = newOvenIndex;
            recipe = found;
            steps = library != null ? library.Find(found.id) : null;
            if (steps == null || steps.cakeBase == null)
            {
                Debug.LogWarning($"[CakeFinishPanel] '{found.id}' için RecipeStepsData.cakeBase yok; kek yer tutucu renkte çizilir. " +
                                 "'Cutie Pie/UI/Süsle-Dilimle Oluştur' eksik alanları doldurur.", this);
            }

            selectedCream = null;
            selectedTopping = null;
            result = null;

            StopRoutines();
            EnsureOptions();
            ApplyTitle();
            ApplyRecipeCard();
            ResetCutLines();
            ResetSummary();
            KitchenUIUtil.SetActive(leaveDialog, false);

            stage = Stage.Decorate;
            ApplyStageGroups();
            KitchenUIUtil.SetActive(screen, true);

            if (cakeView != null)
            {
                cakeView.HideMissingCream = true;
                cakeView.SetInteractive(false);
            }

            RenderCake();
            RefreshAll();
            Opened?.Invoke(ovenIndex);
            return true;
        }

        /// <summary>Test aracı: tarifteki krema ve süsü seçer (adım 4'te). Tarifte doğru değer yoksa yalnızca log yazar.</summary>
        public void AutoDecoratePerfect()
        {
            if (stage != Stage.Decorate || recipe == null)
            {
                return;
            }

            if (recipe.perfectFrosting == null || recipe.perfectTopping == null)
            {
                Debug.LogWarning($"[CakeFinishPanel] '{recipe.id}' tarifinde perfectFrosting / perfectTopping atanmamış.", this);
                return;
            }

            selectedCream = recipe.perfectFrosting;
            selectedTopping = recipe.perfectTopping;
            KitchenUIUtil.SetActive(leaveDialog, false);
            RenderCake();
            RefreshAll();
        }

        /// <summary>Test aracı: kalan kesimleri animasyonsuz bitirir (adım 5'te); parti toplanır.</summary>
        public void AutoCompleteCuts()
        {
            if (stage != Stage.Slice || cutLines == null)
            {
                return;
            }

            CancelSwipe();
            StopShake();
            KitchenUIUtil.SetActive(leaveDialog, false);
            foreach (CutLine line in cutLines)
            {
                if (line != null && !line.IsCut)
                {
                    line.CutNow(null);
                }
            }

            HandleCutDone();
        }

        // ------------------------------------------------------------------ Kurulum

        private void ApplyTitle()
        {
            KitchenUIUtil.SetKey(titleText, recipe != null ? recipe.nameKey : string.Empty);
            Sprite sprite = KitchenUIUtil.GetCakeSprite(recipe, cabinetSettings);
            KitchenUIUtil.SetIcon(titleIcon, sprite, titlePlaceholder, titlePlaceholderColor);
            KitchenUIUtil.SetIcon(targetIcon, sprite, targetPlaceholder, targetPlaceholderColor);
        }

        // "Tarifte:" kartı doğrudan Core'daki doğru değerleri gösterir (bonusu da Core bunlara göre verir).
        private void ApplyRecipeCard()
        {
            bool hasPerfect = recipe != null && recipe.perfectFrosting != null && recipe.perfectTopping != null;
            KitchenUIUtil.SetActive(recipeCard, hasPerfect);
            if (!hasPerfect)
            {
                return;
            }

            ApplyCardPart(recipeCreamSwatch, recipeCreamName, recipe.perfectFrosting);
            ApplyCardPart(recipeToppingSwatch, recipeToppingName, recipe.perfectTopping);
        }

        private void ApplyCardPart(Image swatch, LocalizedText nameText, CakePartData part)
        {
            Sprite placeholder = swatchPlaceholder != null ? swatchPlaceholder : swatch != null ? swatch.sprite : null;
            KitchenUIUtil.SetIcon(swatch, part.sprite, placeholder, part.color);
            KitchenUIUtil.SetKey(nameText, part.nameKey);
        }

        // Seçenekler bir kez, KitchenSettings.cakeParts sırasıyla kurulur (Core verisi, salt okunur).
        private void EnsureOptions()
        {
            if (optionsBuilt || optionPrefab == null)
            {
                return;
            }

            KitchenSettings kitchen = Kitchen;
            if (kitchen == null)
            {
                return;
            }

            BuildOptions(kitchen.GetParts(CakePartType.Cream), creamContainer, creamOptions);
            BuildOptions(kitchen.GetParts(CakePartType.Decoration), toppingContainer, toppingOptions);
            optionsBuilt = true;
        }

        private void BuildOptions(CakePartData[] parts, RectTransform container, List<PartOption> list)
        {
            if (container == null || parts == null)
            {
                return;
            }

            foreach (CakePartData part in parts)
            {
                PartOption option = Instantiate(optionPrefab, container, false);
                option.name = $"PartOption_{part.id}";
                option.Bind(part);
                option.Clicked += HandleOptionClicked;
                list.Add(option);
            }
        }

        private void ResetCutLines()
        {
            if (cutLines == null)
            {
                return;
            }

            foreach (CutLine line in cutLines)
            {
                if (line != null)
                {
                    line.ResetLine();
                }
            }
        }

        private void ResetSummary()
        {
            KitchenUIUtil.SetActive(summaryGroup, false);
            KitchenUIUtil.SetActive(bonusGroup, false);
            if (bonusStar != null)
            {
                bonusStar.localScale = Vector3.one;
            }

            if (cabinetTarget != null)
            {
                cabinetTarget.localScale = Vector3.one;
            }
        }

        // Süsle: seçenekler ve "Tarifte:" kartı; Dilimle (ve sonrası): kesik çizgiler, dolap hedefi; özet yalnızca sonda.
        private void ApplyStageGroups()
        {
            KitchenUIUtil.SetActive(decorateGroup, stage == Stage.Decorate);
            KitchenUIUtil.SetActive(sliceGroup, stage == Stage.Slice || stage == Stage.Flying || stage == Stage.Summary);
            KitchenUIUtil.SetActive(summaryGroup, stage == Stage.Summary);
        }

        // ------------------------------------------------------------------ Adım 4: süsleme

        private void HandleOptionClicked(PartOption option)
        {
            if (stage != Stage.Decorate || IsDialogOpen || option == null || option.Part == null)
            {
                return;
            }

            // Krema keki kaplar, süs tepeye oturur; ikisi de sonradan değiştirilebilir.
            if (option.Part.type == CakePartType.Cream)
            {
                selectedCream = option.Part;
            }
            else if (option.Part.type == CakePartType.Decoration)
            {
                selectedTopping = option.Part;
            }

            RenderCake();
            RefreshAll();
        }

        private void RenderCake()
        {
            if (cakeView == null)
            {
                return;
            }

            var build = new CakeBuild
            {
                baseId = steps != null && steps.cakeBase != null ? steps.cakeBase.id : null,
                creamId = selectedCream != null ? selectedCream.id : null
            };

            if (selectedTopping != null)
            {
                build.decorations.Add(new DecorationPlacement { decorationId = selectedTopping.id, position = TopCenter });
            }

            cakeView.Render(build, Kitchen);
        }

        private int ChosenCount => (selectedCream != null ? 1 : 0) + (selectedTopping != null ? 1 : 0);

        private void HandleDoneClicked()
        {
            if (stage != Stage.Decorate || IsDialogOpen || ChosenCount < DecorateChoices)
            {
                return;
            }

            stage = Stage.Slice;
            ApplyStageGroups();
            RefreshAll();
        }

        // ------------------------------------------------------------------ Adım 5: dilimleme

        // Pasta sallanırken yeni kesim beklenir (her kaydırma tek kesim).
        private bool CanCut => stage == Stage.Slice && !IsDialogOpen && shakeRoutine == null;

        // Kaydırma geçerliyse açısı en yakın kesilmemiş çizgi kesilir; eşleşme yoksa hiçbir şey olmaz.
        private void HandleSwiped(Vector2 from, Vector2 to)
        {
            CutLine line = CanCut ? FindLine(from, to) : null;
            if (line == null)
            {
                return;
            }

            line.CutNow(null);
            RefreshAll();
            shakeRoutine = StartCoroutine(ShakeThenContinue());
        }

        private CutLine FindLine(Vector2 from, Vector2 to)
        {
            if (settings == null || cutLines == null)
            {
                return null;
            }

            float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
            CutLine best = null;
            float bestDifference = settings.maxSwipeAngle;
            foreach (CutLine line in cutLines)
            {
                if (line == null || line.IsCut || !CakeSwipeArea.IsValidSwipe(from, to, line.Length * settings.minSwipeRatio,
                        line.Length * 0.5f * settings.maxCenterDistanceRatio))
                {
                    continue;
                }

                float difference = CakeSwipeArea.LineAngleDifference(angle, line.Angle);
                if (difference <= bestDifference)
                {
                    best = line;
                    bestDifference = difference;
                }
            }

            return best;
        }

        // Sönümlenen kısa sallanma; bitince kesim sayılır (son kesimse toplama başlar).
        private IEnumerator ShakeThenContinue()
        {
            const float swings = 3f;
            float duration = settings != null ? settings.shakeDuration : 0.3f;
            float degrees = settings != null ? settings.shakeDegrees : 4f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                SetCakeTilt(degrees * (1f - k) * Mathf.Sin(k * swings * Mathf.PI * 2f));
                yield return null;
            }

            shakeRoutine = null;
            SetCakeTilt(0f);
            HandleCutDone();
        }

        // Kek ve üstündeki çizgiler birlikte eğilir.
        private void SetCakeTilt(float degrees)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, degrees);
            if (cakeView != null)
            {
                cakeView.transform.localRotation = rotation;
            }

            if (cutLines != null && cutLines.Length > 0 && cutLines[0] != null)
            {
                cutLines[0].transform.parent.localRotation = rotation;
            }
        }

        private void StopShake()
        {
            if (shakeRoutine != null)
            {
                StopRoutine(ref shakeRoutine);
                SetCakeTilt(0f);
            }
        }

        private void CancelSwipe()
        {
            if (swipeArea != null)
            {
                swipeArea.Cancel();
            }
        }

        private void HandleCutDone()
        {
            if (stage != Stage.Slice)
            {
                return;
            }

            RefreshAll();
            if (CutCount >= TotalCuts)
            {
                CollectDecorated();
            }
        }

        // ------------------------------------------------------------------ Toplama (Core yalnızca burada çağrılır)

        private void CollectDecorated()
        {
            IOvenService ovens = Ovens;
            BatchCollectResult collected = ovens != null ? ovens.CollectWithDecoration(ovenIndex, SelectedCreamId, SelectedToppingId) : null;
            FinishWith(collected);
        }

        // Süslemeden bırakma: bonussuz Collect. Eklenen dilim Core'un BatchCollected olayından okunur (dolapta kırpılmış değer).
        private void CollectPlain()
        {
            IOvenService ovens = Ovens;
            if (ovens == null || recipe == null || recipe.product == null)
            {
                FinishWith(null);
                return;
            }

            string productId = recipe.product.id;
            int added = -1;

            void HandleCollected(string collectedProductId, int slices)
            {
                if (collectedProductId == productId)
                {
                    added = slices;
                }
            }

            bool ok;
            GameEvents.BatchCollected += HandleCollected;
            try
            {
                ok = ovens.Collect(ovenIndex);
            }
            finally
            {
                GameEvents.BatchCollected -= HandleCollected;
            }

            if (!ok)
            {
                FinishWith(null);
                return;
            }

            int baseSlices = Mathf.Max(0, recipe.slicesPerBatch);
            added = added >= 0 ? added : baseSlices;
            FinishWith(new BatchCollectResult
            {
                productId = productId,
                baseSlices = baseSlices,
                bonusSlices = 0,
                perfect = false,
                addedSlices = added,
                lostSlices = Mathf.Max(0, baseSlices - added)
            });
        }

        private void FinishWith(BatchCollectResult collected)
        {
            KitchenUIUtil.SetActive(leaveDialog, false);
            result = collected;

            if (collected == null)
            {
                stage = Stage.Failed;
                KitchenUIUtil.SetKey(chefBubbleText, KeyHintMissing);
                closeRoutine = StartCoroutine(CloseAfter(settings != null ? settings.failCloseDelay : 1.5f));
                return;
            }

            stage = Stage.Flying;

            // Süslemeden bırakıldıysa (kesim yarımdı) kek yine dilimlenmiş görünür: dilimler dolaba uçuyor.
            if (cutLines != null)
            {
                foreach (CutLine line in cutLines)
                {
                    if (line != null && !line.IsCut)
                    {
                        line.CutNow(null);
                    }
                }
            }

            ApplyStageGroups();
            if (stepTracker != null)
            {
                stepTracker.ShowCompleted(StepCount);
            }

            string chefKey = collected.lostSlices > 0 ? KeyHintOverflow
                : collected.perfect && collected.bonusSlices > 0 ? KeyHintCollectedPerfect
                : KeyHintCollected;
            KitchenUIUtil.SetKey(chefBubbleText, chefKey);
            ShowHintBar(StepSlice, KeyHintSwipe, 1f);

            Sprite slice = settings != null && recipe != null ? RecipeSpriteEntry.Find(settings.sliceSprites, recipe.id) : null;
            if (slice == null && recipe != null && recipe.product != null)
            {
                slice = recipe.product.icon;
            }

            RectTransform from = cakeView != null ? (RectTransform)cakeView.transform : null;
            if (flyAnimator != null)
            {
                flyAnimator.Play(from, cabinetTarget, slice, collected.addedSlices, HandleSliceLanded, HandleFlightFinished);
            }
            else
            {
                HandleFlightFinished();
            }
        }

        private void HandleSliceLanded(int index)
        {
            if (stage != Stage.Flying || cabinetTarget == null || !isActiveAndEnabled)
            {
                return;
            }

            if (targetPopRoutine != null)
            {
                StopCoroutine(targetPopRoutine);
            }

            targetPopRoutine = StartCoroutine(Pop(cabinetTarget, settings != null ? settings.targetPopScale : 1.12f,
                settings != null ? settings.targetPopDuration : 0.15f, () => targetPopRoutine = null));
        }

        // Uçuş bitti (ya da panel kapanırken iptal edildi): yalnızca uçuş aşamasındaysak özet açılır.
        private void HandleFlightFinished()
        {
            if (stage != Stage.Flying || result == null)
            {
                return;
            }

            ShowSummary(result);
        }

        // ------------------------------------------------------------------ Özet ve kapanış

        private void ShowSummary(BatchCollectResult collected)
        {
            stage = Stage.Summary;
            ApplyStageGroups();

            // Dolap taştıysa gerçekten giren dilim yazılır (bonus satırı yok); taşmadıysa "+8 dilim" ve kusursuzsa "+1 bonus!".
            bool overflow = collected.lostSlices > 0;
            KitchenUIUtil.SetKey(summarySlicesText, KeySummarySlices, overflow ? collected.addedSlices : collected.baseSlices);

            bool showBonus = !overflow && collected.perfect && collected.bonusSlices > 0;
            KitchenUIUtil.SetActive(bonusGroup, showBonus);
            if (showBonus)
            {
                KitchenUIUtil.SetKey(bonusText, KeySummaryBonus, collected.bonusSlices);
                if (bonusStar != null && isActiveAndEnabled)
                {
                    starRoutine = StartCoroutine(Pop(bonusStar, settings != null ? settings.starPopScale : 1.35f,
                        settings != null ? settings.starPopDuration : 0.35f, () => starRoutine = null, true));
                }
            }

            closeRoutine = StartCoroutine(CloseAfter(settings != null ? settings.summaryDuration : 1.5f));
        }

        private IEnumerator CloseAfter(float delay)
        {
            for (float t = 0f; t < delay; t += Time.unscaledDeltaTime)
            {
                yield return null;
            }

            closeRoutine = null;
            BatchCollectResult closedResult = result;
            ResetToIdle();
            Closed?.Invoke(closedResult);
        }

        // Ölçek "nabzı": 1 → peak → 1. fromZero: sıfırdan büyüyerek belirir (yıldız).
        private static IEnumerator Pop(Transform target, float peak, float duration, Action done, bool fromZero = false)
        {
            float half = duration * 0.5f;
            float start = fromZero ? 0f : 1f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float scale = t < half
                    ? Mathf.Lerp(start, peak, Mathf.SmoothStep(0f, 1f, t / half))
                    : Mathf.Lerp(peak, 1f, Mathf.SmoothStep(0f, 1f, (t - half) / half));
                target.localScale = Vector3.one * scale;
                yield return null;
            }

            target.localScale = Vector3.one;
            done?.Invoke();
        }

        // Parti bitti: her şey ilk hâline döner, panel kapanır. Aşama önce Idle yapılır; uçuş iptali özet açmaz.
        private void ResetToIdle()
        {
            stage = Stage.Idle;
            StopRoutines();
            if (flyAnimator != null)
            {
                flyAnimator.CancelAll();
            }

            KitchenUIUtil.SetActive(leaveDialog, false);
            ResetCutLines();
            ResetSummary();
            selectedCream = null;
            selectedTopping = null;
            recipe = null;
            steps = null;
            result = null;
            ovenIndex = -1;
            KitchenUIUtil.SetActive(screen, false);
        }

        private void StopRoutines()
        {
            StopRoutine(ref closeRoutine);
            StopRoutine(ref targetPopRoutine);
            StopRoutine(ref starRoutine);
            StopShake();
            CancelSwipe();
        }

        private void StopRoutine(ref Coroutine routine)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }
        }

        // ------------------------------------------------------------------ Süslemeden bırakma onayı

        private void HandleBackClicked()
        {
            // Toplama başladıktan sonra geri yok; pasta sallanırken de beklenir (kesim yarıda kalmasın).
            if ((stage != Stage.Decorate && stage != Stage.Slice) || shakeRoutine != null)
            {
                return;
            }

            CancelSwipe();
            KitchenUIUtil.SetActive(leaveDialog, true);
        }

        private void HandleLeaveNo() => KitchenUIUtil.SetActive(leaveDialog, false);

        private void HandleLeaveYes()
        {
            if (stage != Stage.Decorate && stage != Stage.Slice)
            {
                KitchenUIUtil.SetActive(leaveDialog, false);
                return;
            }

            CollectPlain();
        }

        // ------------------------------------------------------------------ Görünüm

        private void RefreshAll()
        {
            switch (stage)
            {
                case Stage.Decorate:
                    RefreshDecorate();
                    break;
                case Stage.Slice:
                    int cuts = CutCount;
                    int total = TotalCuts;
                    ShowSteps(StepSlice, KeyProgressSlice, cuts, total);
                    KitchenUIUtil.SetKey(chefBubbleText, KeyHintSwipe);
                    ShowHintBar(StepSlice, KeyHintSwipe, total > 0 ? (float)cuts / total : 0f);
                    break;
            }
        }

        private void RefreshDecorate()
        {
            int chosen = ChosenCount;
            ShowSteps(StepDecorate, KeyProgressDecorate, chosen, DecorateChoices);
            ShowHintBar(StepDecorate, KeyBarDoDecorate, (float)chosen / DecorateChoices);
            KitchenUIUtil.SetInteractable(doneButton, chosen >= DecorateChoices);

            foreach (PartOption option in creamOptions)
            {
                if (option != null)
                {
                    option.SetSelected(option.Part == selectedCream);
                }
            }

            foreach (PartOption option in toppingOptions)
            {
                if (option != null)
                {
                    option.SetSelected(option.Part == selectedTopping);
                }
            }

            string chefKey;
            if (selectedCream == null)
            {
                chefKey = KeyHintPickCream;
            }
            else if (selectedTopping == null)
            {
                chefKey = KeyHintPickTopping;
            }
            else if (recipe == null || recipe.perfectFrosting == null || recipe.perfectTopping == null)
            {
                // Tarifte doğru değer yoksa bonus da yoktur; yanıltıcı ipucu verilmez.
                chefKey = KeyHintReady;
            }
            else
            {
                chefKey = recipe.IsPerfectDecoration(selectedCream.id, selectedTopping.id) ? KeyHintPerfect : KeyHintNotPerfect;
            }

            KitchenUIUtil.SetKey(chefBubbleText, chefKey);
        }

        private void ShowSteps(int activeIndex, string subKey, params object[] args)
        {
            if (stepTracker != null)
            {
                stepTracker.Show(activeIndex, subKey, args);
            }
        }

        // "Adım 4 · Krema ve süs seç · Sıradaki: Dilimle" + ilerleme çubuğu. Son adımda "Sıradaki" gizlenir.
        private void ShowHintBar(int stepIndex, string doKey, float progress)
        {
            KitchenUIUtil.SetKey(hintStepText, KeyBarStep, stepIndex + 1);
            KitchenUIUtil.SetKey(hintDoText, doKey);

            bool hasNext = stepIndex == StepDecorate;
            KitchenUIUtil.SetActive(hintNextText, hasNext);
            if (hasNext)
            {
                KitchenUIUtil.SetKey(hintNextText, KeyBarNext, new LocalizedKeyArg(KeyStepSlice));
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
