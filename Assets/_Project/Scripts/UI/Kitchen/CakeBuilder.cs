using System;
using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Kitchen;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Özel sipariş pasta yapım ekranı (G20, Prefabs/UI/Kitchen/CakeBuilder.prefab). OrderBoard.prefab'ın içinde iç içe durur,
    /// kendi alt Canvas'ı vardır (sıralama 6) ve açılınca tüm ekranı kaplar.
    /// Yerleşim: solda fiş (hedef pasta hep görünür), ortada oyuncunun pastası, iki yanda Geri / İleri.
    /// Adımlar (G28-D): 1 Taban → 2 Süsle → 3 Kutu → Onayla.
    /// - Taban ve Kutu: alttaki seçenek şeridinden seçilir; İleri seçim yoksa kapalıdır. Son adımda İleri yerine Onayla.
    /// - Süsle: Süsle/Dilimle ekranıyla aynı kontroller (CakeDecorator + CakeDecorateController): krema listesi, Üstünü kapla,
    ///   Torbayla sık, süs ızgarası (sürükleme, taşıma, dışarı bırakınca silme), Geri al, Temizle. Başlık aşçı balonu gibi
    ///   yönerge verir. İleri: üst kaplı + en az bir süs.
    /// - Puan (CustomOrderScoring) CakeBuild'den: kapak kreması = creamId, puanlı süsler (Core'daki Decoration parçaları)
    ///   konumlarıyla. Güller ve yalnızca görsel süsler CakeBuild'e yazılmaz, puanı etkilemez; ama Kutu adımında ve sonuçta
    ///   pasta onlarla birlikte (CakeDecorState) çizilir.
    /// - Her adımda Geri; ilk adımda Geri panoya döner. Taslak (taban, süsleme hâli, kutu) fiş başına saklanır: onaylanana ya
    ///   da fiş panodan kalkana kadar korunur (süslemenin geri alma geçmişi adımdan çıkınca sıfırlanır).
    /// - Onayla: ICustomOrderService.Complete hemen çağrılır (altın verilir), sonuç kartı o sonuçla oynar, "Panoya dön" ekranı kapatır.
    /// - Yapılan fiş panodan başka yolla kalkarsa (Kaydı Sil, test menüsü) ekran kapanır.
    /// Süs koordinatı CakeBuild sözleşmesine uyar (pastanın üst yüzeyine oranlı). Animasyonlar gerçek zamanlıdır.
    /// </summary>
    public class CakeBuilder : MonoBehaviour
    {
        /// <summary>Yapım adımları (sırası ekrandaki sıradır).</summary>
        public enum Step
        {
            Base = 0,
            Decorate = 1,
            Box = 2
        }

        private const int StepCount = 3;

        private const string KeyStepCounter = "order.builder.step_counter";
        private const string KeyStepBase = "order.step.base";
        private const string KeyStepBox = "order.step.box";
        private const string KeyNext = "order.builder.next";
        private const string KeyConfirm = "order.builder.confirm";

        // Süsle adımının başlığı (aşçı balonu gibi yönerge).
        private const string KeyHintPickCream = "kitchen.finish.hint.pick_cream";
        private const string KeyHintCover = "kitchen.decorate.hint.cover";
        private const string KeyHintPipe = "kitchen.decorate.hint.pipe";
        private const string KeyHintDrag = "kitchen.decorate.hint.drag";
        private const string KeyHintFull = "kitchen.decorate.hint.full";
        private const string KeyHintReady = "order.decorate.ready";
        private const string KeyHintRosesDone = "kitchen.decorate.hint.roses_done";
        private const string KeyStepCounterProgress = "order.builder.step_counter_progress";
        private const string KeyIdlePickCream = "kitchen.idle.pick_cream";
        private const string KeyIdleCover = "kitchen.idle.cover";
        private const string KeyIdleCoverMore = "kitchen.idle.cover_more";
        private const string KeyIdlePipe = "kitchen.idle.pipe";
        private const string KeyIdleDrag = "kitchen.idle.drag";

        [SerializeField] private OrderUISettings settings;

        [Tooltip("Gösterilip gizlenen içerik (zemin ve tüm ekran).")]
        [SerializeField] private GameObject content;

        [Header("Başlık")]
        [SerializeField] private LocalizedText stepCounterText;
        [SerializeField] private LocalizedText stepTitleText;

        [Header("Fiş (hedef)")]
        [SerializeField] private CakeView ticketCake;
        [SerializeField] private TMP_Text ticketRewardText;

        [Header("Oyuncunun pastası")]
        [SerializeField] private CakeView buildCake;

        [Header("Süsle adımı (G28-D)")]
        [Tooltip("Süsleme kontrollerinin grubu; yalnızca Süsle adımında açık.")]
        [SerializeField] private GameObject decorateGroup;

        [SerializeField] private CakeDecorator decorator;
        [SerializeField] private CakeDecorateController decorateController;

        [Tooltip("Tat adları (Data/Tezgah/DecorateArtSettings.asset).")]
        [SerializeField] private DecorateArtSettings art;

        [Header("Seçenekler")]
        [Tooltip("Alttaki seçenek şeridi (Taban ve Kutu adımlarında açık).")]
        [SerializeField] private GameObject optionBar;

        [Tooltip("Seçenek kartlarının eklendiği kap (HorizontalLayoutGroup).")]
        [SerializeField] private RectTransform optionContainer;

        [Tooltip("Prefabs/UI/Kitchen/PartOption.prefab (PartOption + DecorationDragSource).")]
        [SerializeField] private PartOption optionPrefab;

        [Header("Butonlar")]
        [SerializeField] private Button backButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Image nextButtonImage;
        [SerializeField] private LocalizedText nextLabel;

        [Header("Adım bitişi")]
        [Tooltip("\"Oldu!\" kutlaması ve İleri'nin nabzı (StepCelebrationUIBuilder kurar).")]
        [SerializeField] private StepCelebration celebration;

        [Header("Sonuç")]
        [SerializeField] private OrderResultView resultView;

        /// <summary>Ekran kapandı (panoya dönüldü).</summary>
        public event Action Closed;

        /// <summary>Bir fişin yarım kalan pastası: taban, süsleme hâli (kapak kreması, güller, bütün süsler) ve kutu.</summary>
        private sealed class Draft
        {
            public string baseId;
            public string boxId;
            public readonly CakeDecorState decor = new CakeDecorState();
        }

        private readonly Dictionary<string, Draft> drafts = new Dictionary<string, Draft>();
        private readonly List<PartOption> options = new List<PartOption>();
        private readonly List<CakePartData> partsBuffer = new List<CakePartData>();

        private CustomOrder order;
        private Draft draft;
        private Step step;

        // Süsleme bu taslakla açık (Begin çağrıldı, End henüz çağrılmadı).
        private bool decorateActive;

        // Onayla'ya basıldı: Complete fişi panodan kaldırır; bu arada gelen pano olayı ekranı kapatmasın.
        private bool completing;

        // Son yenilemede üst kaplı mıydı / süsleme bitmiş miydi: kutlama yalnızca yeni bitince oynar.
        private bool wasCovered;
        private bool wasDecorated;
        private readonly KitchenIdleHint idleHint = new KitchenIdleHint();

        public bool IsOpen => content != null && content.activeSelf;

        public Step CurrentStep => step;

        private static GameManager Game => GameManager.Instance;

        private static KitchenSettings Kitchen => Game != null && Game.Config != null ? Game.Config.kitchen : null;

        private static ICustomOrderService Orders => Game != null ? Game.Orders : null;

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            if (settings == null || content == null || ticketCake == null || buildCake == null || optionContainer == null ||
                optionPrefab == null || backButton == null || nextButton == null || resultView == null || optionBar == null ||
                decorateGroup == null || decorator == null || decorateController == null || art == null)
            {
                Debug.LogError("[CakeBuilder] Referanslar eksik; 'Cutie Pie/UI/Sipariş Pasta Yapımını Güncelle' menüsünü çalıştırın.",
                    this);
            }

            AddListener(backButton, HandleBackClicked);
            AddListener(nextButton, HandleNext);

            if (decorateController != null)
            {
                decorateController.Changed += HandleDecorChanged;
                decorateController.CoverProgressChanged += HandleCoverProgress;
                decorateController.CakeFull += HandleCakeFull;
            }

            if (resultView != null)
            {
                resultView.ContinueClicked += HandleResultContinue;
            }

            HideImmediate();
        }

        private void OnDestroy()
        {
            RemoveListener(backButton, HandleBackClicked);
            RemoveListener(nextButton, HandleNext);

            if (decorateController != null)
            {
                decorateController.Changed -= HandleDecorChanged;
                decorateController.CoverProgressChanged -= HandleCoverProgress;
                decorateController.CakeFull -= HandleCakeFull;
            }

            if (resultView != null)
            {
                resultView.ContinueClicked -= HandleResultContinue;
            }

            foreach (PartOption option in options)
            {
                UnbindOption(option);
            }
        }

        private void OnEnable() => GameEvents.CustomOrderBoardChanged += HandleBoardChanged;

        private void OnDisable()
        {
            GameEvents.CustomOrderBoardChanged -= HandleBoardChanged;
            StopDecorating();
        }

        // Süsle adımında bir süre ilerleme olmazsa başlık ne yapılacağını kısaca söyler.
        private void Update()
        {
            if (!decorateActive || celebration == null || IsDecorated)
            {
                return;
            }

            if (idleHint.Tick(Time.unscaledDeltaTime, celebration.IdleHintDelay))
            {
                KitchenUIUtil.SetKey(stepTitleText, IdleHintKey);
            }
        }

        private string IdleHintKey
        {
            get
            {
                if (decorateController.State.IsCovered)
                {
                    return KeyIdleDrag;
                }

                if (decorateController.SelectedCream == null)
                {
                    return KeyIdlePickCream;
                }

                return decorateController.Tool == DecorateTool.Pipe ? KeyIdlePipe
                    : decorateController.CoverProgress > 0f ? KeyIdleCoverMore
                    : KeyIdleCover;
            }
        }

        // ------------------------------------------------------------------ Aç / kapat

        /// <summary>Fişin yapım ekranını açar; fişin taslağı varsa seçimler korunur. İlk adımdan başlar.</summary>
        public void Open(CustomOrder target)
        {
            KitchenSettings kitchen = Kitchen;
            if (target == null || content == null || kitchen == null)
            {
                return;
            }

            order = target;
            completing = false;
            if (!drafts.TryGetValue(target.id, out draft))
            {
                draft = new Draft();
                drafts.Add(target.id, draft);
            }

            content.SetActive(true);
            if (celebration != null)
            {
                celebration.Prepare();
            }

            if (resultView != null)
            {
                resultView.Hide();
            }

            if (ticketCake != null)
            {
                ticketCake.Render(target.target, kitchen);
            }

            if (ticketRewardText != null)
            {
                ticketRewardText.text = Mathf.Max(0, target.baseReward).ToString();
            }

            ShowStep(Step.Base);
        }

        /// <summary>Ekranı kapatır (taslak korunur) ve panoya döner.</summary>
        public void Close()
        {
            bool wasOpen = IsOpen;
            HideImmediate();
            if (wasOpen)
            {
                Closed?.Invoke();
            }
        }

        private void HideImmediate()
        {
            StopDecorating();
            StopCelebration();
            if (resultView != null)
            {
                resultView.Hide();
            }

            if (content != null)
            {
                content.SetActive(false);
            }

            order = null;
            draft = null;
            completing = false;
        }

        // ------------------------------------------------------------------ Adımlar

        // Süsle adımına girince süsleme taslaktan başlar; çıkınca süsleme hâli taslağa yazılır, kontroller kapanır.
        private void ShowStep(Step newStep)
        {
            StopDecorating();
            StopCelebration();
            step = newStep;

            bool decorate = step == Step.Decorate;
            KitchenUIUtil.SetActive(optionBar, !decorate);
            KitchenUIUtil.SetActive(decorateGroup, decorate);
            if (buildCake != null)
            {
                buildCake.SetInteractive(false);
            }

            if (decorate && decorateController != null && draft != null)
            {
                // Grup açıldıktan sonra (kontrollerin Awake'i çalışmış olur).
                decorateController.Begin(Kitchen, draft.baseId, draft.decor);
                decorateActive = true;
                wasCovered = draft.decor.IsCovered;
                wasDecorated = IsDecorated;
            }

            BuildOptions();
            RefreshAll();
        }

        // Süsleme açıksa hâli taslağa yazar ve süslemeyi bitirir (basılı hareket / sürükleme iptal).
        private void StopDecorating()
        {
            if (!decorateActive)
            {
                return;
            }

            decorateActive = false;
            SaveDecor();
            if (decorateController != null)
            {
                decorateController.End();
            }
        }

        private void StopCelebration()
        {
            idleHint.Reset();
            if (celebration != null)
            {
                celebration.Stop();
                celebration.SetPulse(null);
            }
        }

        // "Adım 2/3"; krema sürülürken "Adım 2/3 · %45".
        private void RefreshStepCounter()
        {
            float cover = decorateActive && decorateController != null && !decorateController.State.IsCovered
                ? decorateController.CoverProgress
                : 0f;
            int percent = Mathf.FloorToInt(cover * 100f);
            if (percent > 0)
            {
                KitchenUIUtil.SetKey(stepCounterText, KeyStepCounterProgress, (int)step + 1, StepCount, percent);
            }
            else
            {
                KitchenUIUtil.SetKey(stepCounterText, KeyStepCounter, (int)step + 1, StepCount);
            }
        }

        // Kaplama ya da süsleme yeni bittiyse kısa kutlama; geri alınınca adım yeniden bitmemiş olur.
        private void UpdateCelebration()
        {
            bool covered = decorateController != null && decorateController.State.IsCovered;
            bool decorated = IsDecorated;
            bool finished = (covered && !wasCovered) || (decorated && !wasDecorated);
            bool undone = (wasCovered && !covered) || (wasDecorated && !decorated);
            wasCovered = covered;
            wasDecorated = decorated;
            if (celebration == null)
            {
                return;
            }

            if (undone)
            {
                celebration.Stop();
            }

            if (finished && buildCake != null)
            {
                celebration.Play(buildCake.transform, buildCake.transform);
            }
        }

        private void SaveDecor()
        {
            if (draft != null && decorateController != null)
            {
                draft.decor.CopyFrom(decorateController.State);
            }
        }

        private void BuildOptions()
        {
            partsBuffer.Clear();
            KitchenSettings kitchen = Kitchen;
            if (step != Step.Decorate && kitchen != null && kitchen.cakeParts != null)
            {
                CakePartType type = PartType(step);
                foreach (CakePartData part in kitchen.cakeParts)
                {
                    if (part != null && part.type == type && !string.IsNullOrEmpty(part.id))
                    {
                        partsBuffer.Add(part);
                    }
                }
            }

            EnsureOptions(partsBuffer.Count);
            for (int i = 0; i < options.Count; i++)
            {
                PartOption option = options[i];
                bool used = i < partsBuffer.Count;
                KitchenUIUtil.SetActive(option, used);
                if (used)
                {
                    option.Bind(partsBuffer[i], art);
                }
            }
        }

        private void EnsureOptions(int count)
        {
            if (optionPrefab == null || optionContainer == null)
            {
                return;
            }

            while (options.Count < count)
            {
                PartOption option = Instantiate(optionPrefab, optionContainer, false);
                option.name = $"PartOption_{options.Count + 1}";
                option.Clicked += HandleOptionClicked;
                options.Add(option);
            }
        }

        // Pasta, seçili çerçeveler, başlık ve butonlar taslaktan yenilenir. Süsle adımında pastayı süsleme çizer.
        private void RefreshAll()
        {
            if (draft == null)
            {
                return;
            }

            KitchenSettings kitchen = Kitchen;
            bool decorate = step == Step.Decorate;
            if (buildCake != null && !decorate)
            {
                // Güller ve yalnızca görsel süsler de çizilir (puan CakeBuild'dendir, onlar puana girmez).
                buildCake.Render(BuildFromDraft(), kitchen, draft.decor);
            }

            string selectedId = SelectedId(step);
            foreach (PartOption option in options)
            {
                if (option == null || !option.gameObject.activeSelf || option.Part == null)
                {
                    continue;
                }

                option.SetSelected(option.Part.id == selectedId);
                option.SetAvailable(!completing);
            }

            if (decorate)
            {
                RefreshDecorateTitle();
            }
            else
            {
                KitchenUIUtil.SetKey(stepTitleText, step == Step.Box ? KeyStepBox : KeyStepBase);
            }

            bool last = step == Step.Box;
            KitchenUIUtil.SetKey(nextLabel, last ? KeyConfirm : KeyNext);
            if (nextButtonImage != null && settings != null)
            {
                nextButtonImage.color = last ? settings.confirmButtonColor : settings.nextButtonColor;
            }

            bool canGoOn = decorate ? IsDecorated : !string.IsNullOrEmpty(selectedId);
            KitchenUIUtil.SetInteractable(nextButton, !completing && canGoOn);
            RefreshStepCounter();
            if (decorateActive)
            {
                UpdateCelebration();
            }

            if (celebration != null)
            {
                celebration.SetPulse(nextButton != null && !completing && canGoOn ? nextButton.transform : null);
            }

            KitchenUIUtil.SetInteractable(backButton, !completing);
        }

        // Süsle adımında İleri için: üst kaplı + en az bir süs (yalnızca görsel olanlar da sayılır).
        private bool IsDecorated
        {
            get
            {
                CakeDecorState decor = decorateActive && decorateController != null ? decorateController.State : draft?.decor;
                return decor != null && decor.IsCovered && decor.decorations.Count > 0;
            }
        }

        // Başlık aşçı balonu gibi sıradaki işi söyler: krema seç → üstü kapla (ya da torbayla sık) → süsleri sürükle → İleri.
        private void RefreshDecorateTitle()
        {
            if (decorateController == null)
            {
                return;
            }

            CakeDecorState decor = decorateController.State;
            CakePartData cream = decorateController.SelectedCream;
            if (IsDecorated)
            {
                KitchenUIUtil.SetKey(stepTitleText, KeyHintReady);
            }
            else if (decor.IsCovered)
            {
                KitchenUIUtil.SetKey(stepTitleText, KeyHintDrag);
            }
            else if (cream == null)
            {
                KitchenUIUtil.SetKey(stepTitleText, KeyHintPickCream);
            }
            else
            {
                bool pipe = decorateController.Tool == DecorateTool.Pipe;
                if (pipe && decorateController.RosesFull)
                {
                    // Güller bitti ama üst açık: İleri için kaplama da gerekir.
                    KitchenUIUtil.SetKey(stepTitleText, KeyHintRosesDone);
                    return;
                }

                string key = pipe ? KeyHintPipe : KeyHintCover;
                KitchenUIUtil.SetKey(stepTitleText, key, new LocalizedKeyArg(art != null ? art.CreamNameKey(cream) : cream.nameKey));
            }
        }

        // Taslağın puana giden hâli: taban, kapak kreması, puanlı süsler (konumlarıyla) ve kutu.
        private CakeBuild BuildFromDraft()
        {
            KitchenSettings kitchen = Kitchen;
            return draft.decor.ToBuild(draft.baseId, draft.boxId, id => CakeDecorState.IsScoredDecoration(kitchen, id));
        }

        private string SelectedId(Step s)
        {
            switch (s)
            {
                case Step.Base:
                    return draft.baseId;
                case Step.Box:
                    return draft.boxId;
                default:
                    return null;
            }
        }

        private static CakePartType PartType(Step s) => s == Step.Box ? CakePartType.Box : CakePartType.Base;

        // Süsleme değişti (krema, alet, kaplama, gül, süs, geri al, temizle): taslak, başlık ve İleri yenilenir.
        private void HandleDecorChanged()
        {
            if (!decorateActive)
            {
                return;
            }

            idleHint.Reset();
            SaveDecor();
            RefreshAll();
        }

        // Krema sürülüyor: yalnızca yüzde yenilenir (ipucu çıkmışsa başlık asıl sözüne döner).
        private void HandleCoverProgress()
        {
            if (!decorateActive)
            {
                return;
            }

            if (idleHint.Reset())
            {
                RefreshDecorateTitle();
            }

            RefreshStepCounter();
        }

        // Pasta dolu: başlık bir sonraki değişikliğe kadar "Pasta doldu!" der.
        private void HandleCakeFull()
        {
            if (decorateActive)
            {
                KitchenUIUtil.SetKey(stepTitleText, KeyHintFull);
            }
        }

        // ------------------------------------------------------------------ Seçim ve süsler

        private void HandleOptionClicked(PartOption option)
        {
            if (draft == null || completing || option == null || option.Part == null)
            {
                return;
            }

            // Süsle adımında seçenek şeridi kapalıdır (krema ve süsler CakeDecorator'dan).
            switch (step)
            {
                case Step.Base:
                    draft.baseId = option.Part.id;
                    break;
                case Step.Box:
                    draft.boxId = option.Part.id;
                    break;
                default:
                    return;
            }

            RefreshAll();
        }

        // ------------------------------------------------------------------ Butonlar

        /// <summary>
        /// Android geri tuşu (KitchenScreen'in IBackHandler'ı çağırır): Geri butonuyla aynı (taban adımında panoya, diğer
        /// adımlarda bir önceki adıma). Ekran kapalıysa false; açıksa her zaman true (onaylanırken Geri yok sayılır).
        /// Sonuç kartı açıkken "Mutfağa dön" kararı KitchenScreen'dedir (pano da kapanır).
        /// </summary>
        public bool HandleBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            HandleBackClicked();
            return true;
        }

        private void HandleBackClicked()
        {
            if (completing || draft == null)
            {
                return;
            }

            if (step == Step.Base)
            {
                Close();
            }
            else
            {
                ShowStep(step - 1);
            }
        }

        private void HandleNext()
        {
            if (completing || draft == null)
            {
                return;
            }

            if (step == Step.Box)
            {
                Confirm();
            }
            else
            {
                ShowStep(step + 1);
            }
        }

        private void Confirm()
        {
            ICustomOrderService orders = Orders;
            if (orders == null || order == null || string.IsNullOrEmpty(draft.boxId))
            {
                return;
            }

            completing = true;
            RefreshAll();

            // Puana giden hâl taslaktan yeni bir nesne olarak kurulur (servis kayda yazarken taslakla liste paylaşmaz).
            // Pasta bu arada yapım ekranında süsleriyle çizili kalır.
            string orderId = order.id;
            CakeBuild build = BuildFromDraft();
            CustomOrderResult result = orders.Complete(orderId, build);
            drafts.Remove(orderId);

            if (result == null)
            {
                Debug.LogWarning($"[CakeBuilder] Fiş tamamlanamadı (panoda yok): {orderId}", this);
                Close();
                return;
            }

            if (resultView != null)
            {
                // Sonuç kartında oyuncunun pastası kutusuyla, gülleri ve bütün süsleriyle çizilir (G32).
                resultView.Show(result, build, Kitchen, draft.decor);
            }
            else
            {
                Close();
            }
        }

        private void HandleResultContinue() => Close();

        // ------------------------------------------------------------------ Pano olayı

        // Panodan kalkan fişlerin taslakları silinir; yapılan fiş kalktıysa (onaylama dışında) ekran kapanır.
        private void HandleBoardChanged()
        {
            ICustomOrderService orders = Orders;
            if (orders == null)
            {
                return;
            }

            IReadOnlyList<CustomOrder> board = orders.Board;
            var stale = new List<string>();
            foreach (string id in drafts.Keys)
            {
                if (!Contains(board, id))
                {
                    stale.Add(id);
                }
            }

            foreach (string id in stale)
            {
                drafts.Remove(id);
            }

            if (IsOpen && !completing && order != null && !Contains(board, order.id))
            {
                Close();
            }
        }

        private static bool Contains(IReadOnlyList<CustomOrder> board, string orderId)
        {
            foreach (CustomOrder item in board)
            {
                if (item != null && item.id == orderId)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ Yardımcılar

        private void UnbindOption(PartOption option)
        {
            if (option == null)
            {
                return;
            }

            option.Clicked -= HandleOptionClicked;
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
