using System;
using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// İlk açılış rehberinin görünümü (G34). Kendi Canvas'ı olan prefab'dır (Prefabs/UI/TutorialOverlay.prefab, sıralama 50);
    /// TutorialUIBuilder kurar. Ne zaman açılacağını bilmez: ScreenTutorial Show(id, adımlar, kaçınılacaklar) çağırır.
    /// - Ekran kararır; her vurgulanan hedefin etrafında yuvarlak köşeli ayrı bir delik ve ayrı bir çerçeve olur (balon
    ///   groupTargets diyorsa hepsi tek delik). Üst üste binen delikler birleşir. Karartma, deliklerin kenarlarından bölünen
    ///   yatay şeritlerdeki kutularla çizilir (kutular gerektikçe çoğaltılır); deliklerin köşelerini "HoleCorners" yuvarlatır.
    ///   Çerçeve hafifçe nabız atar (büyüyüp küçülür, parlar).
    /// - Kaçınılacak öğeler (ör. Mutfak üst barındaki altın / Geri): delikler onlara değmeyecek şekilde daraltılır
    ///   (nabızla büyüyen çerçeve de değmez).
    /// - Hedef görünmüyorsa ve balonun emptyKey'i varsa o metin vurgusuz gösterilir; karar balon açılırken verilir.
    /// - Ok ilk (en önemli) hedefin deliğinin hemen dışında durur, deliğe bakar ve deliğe doğru zıplar. Yalnızca boş alana
    ///   konur: hedefin kardeş öğeleri (liste/ızgaradaki diğer kartlar), diğer delikler ve kaçınılacak öğeler dolu sayılır.
    ///   Kenar sırası: balonun arrowSide tercihi; yoksa liste/ızgara öğesinde sağ, sol; sonra ekranın ortasına bakan kenarlar.
    ///   Boş kenar yoksa en az kapatan kenar; hiçbir kenarda yer yoksa ok gizlenir. Kenar seçimi zamana bağlı değildir.
    /// - Aşçı + balon güvenli alan içinde, delikleri, oku ve "Atla"yı en az kapatan yere konur (köşeler önce, sonra kenar
    ///   ortaları; hiçbiri boş değilse küçültülerek yeniden denenir). Sağ yarıdaysa aşçı aynalanır ve balonun sağına geçer.
    /// - "Atla" sağ altta, güvenli alanın içindedir (her ekranda aynı yer).
    /// - Ekrana dokununca sonraki balon; son balondan sonra ya da "Atla" ile rehber kapanır ve gösterildi olarak işaretlenir.
    /// - Açıkken alttaki ekrana dokunulmaz (tam ekran dokunma alanı). Zamanı durdurmaz; Salon'da bunu SalonTutorial yapar.
    /// - Eylem bekleyen balon (TutorialStep.waitForAction, G40): dokunmak geçirmez, "dokun" ipucu gizlenir; tam ekran dokunma
    ///   alanı kapanır, karartma kutuları dokunuşu keser, delikten dokunuş alttaki ekrana (Salon'da sürüklemeye) geçer.
    ///   Delikler adım başında bir kez ölçülür (sürüklenen parça hedefin altındayken delik uzamasın); ekran boyutu değişirse
    ///   yeniden ölçülür. Sonraki balonu çağıran ShowStep ile seçer (ileri ya da geri).
    /// - Balonun kapatılmayacak ek alanları (TutorialStep.keepClear, çalışma anında): aşçı grubu onlara deliklerden sonra en
    ///   pahalı maliyetle değer (eşitlikte önceki aday kalır); ok da onlara değmeyen yanı tercih eder (hedefin içinde durduğu
    ///   alan hariç). keepClear boşken (Pastane, Dolap, Pano) yerleşim eskisiyle aynıdır.
    /// - Android geri tuşu (GameManager.Instance.Back): açıkken "Atla" gibi davranır. Açılınca kaydolduğu için en üsttedir.
    /// - Bileşen kapanırsa (ör. sahne değişti) rehber işaretlenmeden kapanır; ekran bir sonraki açılışta yeniden gösterir.
    /// Animasyonlar gerçek zamanlıdır (Time.timeScale 0 iken de oynar).
    /// </summary>
    public class TutorialOverlay : MonoBehaviour, IBackHandler
    {
        [Tooltip("Açılıp kapanan içerik (kapalı kaydedilir).")]
        [SerializeField] private GameObject content;

        [Tooltip("Tam ekran yerleşim alanı (pivot ortada); delik ve aşçı bunun koordinatlarında yerleşir.")]
        [SerializeField] private RectTransform area;

        [Header("Karartma (ilk kutu kalıptır; gerektikçe kopyalanır)")]
        [SerializeField] private RectTransform dimTop;
        [SerializeField] private RectTransform dimBottom;
        [SerializeField] private RectTransform dimLeft;
        [SerializeField] private RectTransform dimRight;

        [Tooltip("Deliğin köşelerini yuvarlatan karartma (9-slice, deliğin tam üstüne oturur; delik başına bir kopya).")]
        [SerializeField] private RectTransform holeCorners;

        [Header("Vurgu")]
        [Tooltip("Yuvarlak köşeli halka (9-slice; delik başına bir kopya).")]
        [SerializeField] private Image frame;

        [Tooltip("Ok çizimi sağa bakar; kod döndürür.")]
        [SerializeField] private RectTransform arrow;

        [Header("Aşçı ve balon")]
        [Tooltip("Aşçı + balon grubu; vurguyla çakışmayan yere taşınır.")]
        [SerializeField] private RectTransform guide;

        [Tooltip("Grup sağ yarıdayken aynalanan parçalar (aşçı, balon, balonun sivri ucu).")]
        [SerializeField] private RectTransform guideChef;

        [SerializeField] private RectTransform guideBubble;
        [SerializeField] private RectTransform guideTail;

        [SerializeField] private LocalizedText bubbleText;

        [Tooltip("Balondaki \"Devam etmek için dokun\" ipucu; eylem bekleyen balonda gizlenir.")]
        [SerializeField] private GameObject tapHint;

        [Header("Düğmeler")]
        [Tooltip("Tam ekran, görünmez dokunma alanı: sonraki balon.")]
        [SerializeField] private Button tapArea;

        [SerializeField] private Button skipButton;

        [Header("Yerleşim ve animasyon (referans piksel, gerçek zamanlı saniye)")]
        [Tooltip("Deliğin hedefin çevresinde bıraktığı pay.")]
        [SerializeField] private float holePadding = 18f;

        [Tooltip("Delik (nabızla büyüyen çerçeve dahil) ile kaçınılacak öğe arasındaki boşluk.")]
        [SerializeField] private float avoidMargin = 6f;

        [Tooltip("Okun ucu ile delik arasındaki boşluk (zıplamanın en alt noktasında).")]
        [SerializeField] private float arrowGap = 8f;

        [Tooltip("Okun zıplama yüksekliği.")]
        [SerializeField] private float arrowBounceHeight = 16f;

        [Tooltip("Okun zıplama hızı (radyan/saniye; bir zıplama π/hız saniye).")]
        [SerializeField] private float arrowBounceSpeed = 5f;

        [Tooltip("Çerçeve nabzının hızı (radyan/saniye).")]
        [SerializeField] private float pulseSpeed = 4f;

        [Tooltip("Nabızda çerçevenin dışa doğru büyüme payı.")]
        [SerializeField] private float framePulseGrow = 6f;

        [Tooltip("Çerçeve nabzının en sönük saydamlığı (en parlak: 1).")]
        [Range(0f, 1f)]
        [SerializeField] private float frameMinAlpha = 0.55f;

        [Tooltip("Aşçı grubunun güvenli alan kenarına ve \"Atla\"ya uzaklığı.")]
        [SerializeField] private float guideMargin = 24f;

        [Tooltip("Hiçbir yer boş değilse aşçı grubu bu ölçekle yeniden denenir.")]
        [Range(0.5f, 1f)]
        [SerializeField] private float guideFallbackScale = 0.8f;

        [Tooltip("Balon açıldıktan sonra bu kadar süre dokunma yok sayılır (yanlışlıkla iki balon geçilmesin).")]
        [SerializeField] private float minStepSeconds = 0.35f;

        /// <summary>Rehber açıldı (ilk balon görünüyor).</summary>
        public event Action Opened;

        /// <summary>Rehber kapandı (bitti, atlandı ya da bileşen kapandı).</summary>
        public event Action Closed;

        /// <summary>Açıkken başka bir balona geçildi (dokunmayla ya da ShowStep ile).</summary>
        public event Action StepChanged;

        public bool IsOpen { get; private set; }

        /// <summary>Şu an gösterilen balon; kapalıyken null.</summary>
        public TutorialStep CurrentStep => IsOpen && stepIndex >= 0 && stepIndex < steps.Count ? steps[stepIndex] : null;

        /// <summary>Gösterilen balon eylem bekliyor mu (dokunmak geçirmez, alttaki ekrana deliklerden dokunulur)?</summary>
        public bool IsWaitingForAction => CurrentStep != null && CurrentStep.waitForAction;

        /// <summary>Tek delik; Primary: okun baktığı (en önemli hedefin) deliği.</summary>
        private struct Hole
        {
            public Rect Rect;
            public bool Primary;
        }

        // Okun dört kenarı: ok deliğin bu yanında durur ve deliğe bakar. Çizim sağa baktığı için dönüş açısı verilir.
        private const int SideTop = 0;
        private const int SideBottom = 1;
        private const int SideLeft = 2;
        private const int SideRight = 3;
        private static readonly Vector2[] ArrowSides = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        private static readonly float[] ArrowAngles = { -90f, 90f, 0f, 180f };
        private static readonly Comparison<Vector2> ByStart = (a, b) => a.x.CompareTo(b.x);

        private readonly List<TutorialStep> steps = new List<TutorialStep>();
        private readonly List<Transform> avoidTargets = new List<Transform>();
        private readonly List<Hole> holes = new List<Hole>();
        private readonly List<Rect> avoidRects = new List<Rect>();
        private readonly List<Rect> keepClearRects = new List<Rect>();
        private readonly List<Rect> blockers = new List<Rect>();
        private readonly List<Renderer> rendererBuffer = new List<Renderer>();
        private readonly Vector3[] cornerBuffer = new Vector3[4];
        private readonly List<Vector2> candidateBuffer = new List<Vector2>();
        private readonly List<float> bandEdges = new List<float>();
        private readonly List<Vector2> intervals = new List<Vector2>();
        private readonly int[] sideOrder = new int[4];

        // Gerektikçe kopyalanan parçalar (ilki prefab'daki kalıp).
        private readonly List<RectTransform> dimPool = new List<RectTransform>();
        private readonly List<RectTransform> cornersPool = new List<RectTransform>();
        private readonly List<Image> framePool = new List<Image>();

        private string tutorialId;
        private int stepIndex;
        private float stepShownAt;
        private bool registeredBack;
        private bool showingEmptyVariant;

        // Eylem bekleyen balonda delikler adım başında bir kez ölçülür (alan boyutu değişince yeniden).
        private bool holesMeasured;
        private Vector2 measuredAreaSize;

        // Aynalama için prefab'daki (sol yarı) konumlar.
        private Vector2 chefBasePosition;
        private Vector3 chefBaseScale;
        private Vector2 bubbleBasePosition;
        private Vector2 tailBasePosition;
        private bool mirrored;
        private Transform skipArea;

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            if (content == null || area == null || dimTop == null || dimBottom == null || dimLeft == null || dimRight == null ||
                holeCorners == null || frame == null || arrow == null || guide == null || guideChef == null ||
                guideBubble == null || guideTail == null || bubbleText == null || tapArea == null || skipButton == null)
            {
                Debug.LogError("[TutorialOverlay] Referanslar eksik; 'Cutie Pie/UI/Rehber Prefab'larını Kur' menüsünü çalıştırın.", this);
            }

            AddToPool(dimPool, dimTop);
            AddToPool(dimPool, dimBottom);
            AddToPool(dimPool, dimLeft);
            AddToPool(dimPool, dimRight);
            AddToPool(cornersPool, holeCorners);
            AddToPool(framePool, frame);

            if (guideChef != null)
            {
                chefBasePosition = guideChef.anchoredPosition;
                chefBaseScale = guideChef.localScale;
            }

            if (guideBubble != null)
            {
                bubbleBasePosition = guideBubble.anchoredPosition;
            }

            if (guideTail != null)
            {
                tailBasePosition = guideTail.anchoredPosition;
            }

            if (tapArea != null)
            {
                tapArea.onClick.AddListener(Next);
            }

            if (skipButton != null)
            {
                skipButton.onClick.AddListener(Skip);
            }

            if (content != null && !IsOpen)
            {
                content.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (tapArea != null)
            {
                tapArea.onClick.RemoveListener(Next);
            }

            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(Skip);
            }
        }

        // Sahne değişimi vb.: işaretlenmeden kapanır.
        private void OnDisable() => Close(false);

        private void LateUpdate()
        {
            if (IsOpen)
            {
                Layout();
            }
        }

        // ------------------------------------------------------------------ Dış API

        /// <summary>
        /// Rehberi açar. Atlanacak balonlar (TutorialStep.ShouldSkip) geçilir; gösterilecek balon kalmazsa rehber gösterildi
        /// sayılır ve false döner. Zaten açıksa false. avoid: deliklerin ve okun değmeyeceği öğeler (ör. ekranın üst barı).
        /// </summary>
        public bool Show(string id, IReadOnlyList<TutorialStep> tutorialSteps, IReadOnlyList<Transform> avoid = null)
        {
            if (IsOpen || content == null || tutorialSteps == null)
            {
                return false;
            }

            tutorialId = id;
            steps.Clear();
            foreach (TutorialStep step in tutorialSteps)
            {
                if (step != null && !string.IsNullOrEmpty(step.key))
                {
                    steps.Add(step);
                }
            }

            avoidTargets.Clear();
            if (avoid != null)
            {
                foreach (Transform target in avoid)
                {
                    if (target != null)
                    {
                        avoidTargets.Add(target);
                    }
                }
            }

            stepIndex = -1;
            if (!MoveToNextVisibleStep())
            {
                TutorialProgress.MarkShown(tutorialId);
                return false;
            }

            IsOpen = true;

            // Anahtar etkinleşmeden önce verilir; LocalizedText ilk OnEnable'da doğru metni yazar.
            ResolveStepText();
            content.SetActive(true);
            ApplyStep();
            RegisterBack();
            Opened?.Invoke();
            return true;
        }

        /// <summary>Sonraki balon; son balondaysa rehber biter. Eylem bekleyen balonda dokunma yok sayılır.</summary>
        public void Next()
        {
            if (!IsOpen || IsWaitingForAction || Time.unscaledTime - stepShownAt < minStepSeconds)
            {
                return;
            }

            if (MoveToNextVisibleStep())
            {
                ApplyStep();
                StepChanged?.Invoke();
            }
            else
            {
                Close(true);
            }
        }

        /// <summary>
        /// Açık rehberde verilen balona geçer (ileri ya da geri; atlanacak balon kuralı uygulanmaz). Balon zaten
        /// gösteriliyorsa hiçbir şey değişmez (delikler yeniden ölçülmez). Rehber kapalıysa ya da balon bu rehberde yoksa false.
        /// </summary>
        public bool ShowStep(TutorialStep step)
        {
            if (!IsOpen || step == null)
            {
                return false;
            }

            int index = steps.IndexOf(step);
            if (index < 0)
            {
                return false;
            }

            if (index == stepIndex)
            {
                return true;
            }

            stepIndex = index;
            ApplyStep();
            StepChanged?.Invoke();
            return true;
        }

        /// <summary>Rehberi bitirir ve gösterildi olarak işaretler.</summary>
        public void Skip() => Close(true);

        /// <summary>Rehberi gösterildi saymadan kapatır (ör. Salon'da gereken dilim kalmadı); sonra yeniden açılabilir.</summary>
        public void Dismiss() => Close(false);

        /// <summary>Android geri tuşu: açıksa "Atla"; değilse tüketilmez.</summary>
        public bool HandleBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            Skip();
            return true;
        }

        // ------------------------------------------------------------------ Adımlar

        private bool MoveToNextVisibleStep()
        {
            stepIndex++;
            while (stepIndex < steps.Count && steps[stepIndex].ShouldSkip())
            {
                stepIndex++;
            }

            return stepIndex < steps.Count;
        }

        // Hedef görünmüyorsa ve emptyKey varsa balon boyunca vurgusuz metin gösterilir (sonradan hedef belirse de değişmez).
        private void ResolveStepText()
        {
            TutorialStep step = CurrentStep;
            showingEmptyVariant = step.UsesEmptyVariant();
            bubbleText.SetKey(showingEmptyVariant ? step.emptyKey : step.key);
        }

        private void ApplyStep()
        {
            stepShownAt = Time.unscaledTime;
            holesMeasured = false;
            ResolveStepText();
            ApplyInputMode(CurrentStep.waitForAction);
            Layout();
        }

        // Eylem bekleyen balonda tam ekran dokunma alanı kapanır, karartma kutuları dokunuşu keser; delikler boş kaldığı için
        // oradaki dokunuş alttaki ekrana geçer. Köşe yuvarlatma kutuları deliğin tamamını kapladığı için dokunuş yakalamaz.
        // Kopya kutular kalıbın (ilk kutu) o anki ayarıyla üretilir; burada bütün havuz eşitlenir.
        private void ApplyInputMode(bool waitForAction)
        {
            Graphic tapGraphic = tapArea != null ? tapArea.GetComponent<Graphic>() : null;
            if (tapGraphic != null)
            {
                tapGraphic.raycastTarget = !waitForAction;
            }

            foreach (RectTransform dim in dimPool)
            {
                var image = dim != null ? dim.GetComponent<Graphic>() : null;
                if (image != null)
                {
                    image.raycastTarget = waitForAction;
                }
            }

            if (tapHint != null && tapHint.activeSelf == waitForAction)
            {
                tapHint.SetActive(!waitForAction);
            }
        }

        private void Close(bool markShown)
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            if (markShown)
            {
                TutorialProgress.MarkShown(tutorialId);
            }

            steps.Clear();
            avoidTargets.Clear();
            stepIndex = -1;
            holesMeasured = false;

            // Dokunma düzeni burada sıfırlanmaz: her Show ilk balonda ApplyStep ile yeniden kurar.
            if (content != null)
            {
                content.SetActive(false);
            }

            UnregisterBack();
            Closed?.Invoke();
        }

        private void RegisterBack()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.Back.Register(this);
                registeredBack = true;
            }
        }

        private void UnregisterBack()
        {
            if (registeredBack && GameManager.Instance != null)
            {
                GameManager.Instance.Back.Unregister(this);
            }

            registeredBack = false;
        }

        // ------------------------------------------------------------------ Yerleşim

        private void Layout()
        {
            TutorialStep step = CurrentStep;
            if (step == null || area == null)
            {
                return;
            }

            Rect bounds = area.rect;
            Rect safe = GetSafeBounds(bounds);

            // Dokunmalı balonda delikler her karede hedefi izler; eylem bekleyen balonda adım başında sabitlenir.
            if (!step.waitForAction || !holesMeasured || bounds.size != measuredAreaSize)
            {
                CollectAvoidRects();
                CollectKeepClearRects(step);
                BuildHoles(step, bounds);
                holesMeasured = true;
                measuredAreaSize = bounds.size;
            }

            LayoutDim(bounds);

            float time = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * pulseSpeed);
            float bounce = Mathf.Abs(Mathf.Sin(time * arrowBounceSpeed)) * arrowBounceHeight;

            LayoutFrames(pulse);
            Rect arrowArea = LayoutArrow(step, safe, bounce);
            LayoutGuide(arrowArea, safe);
        }

        // ---- Delikler

        private void CollectAvoidRects()
        {
            avoidRects.Clear();
            foreach (Transform target in avoidTargets)
            {
                if (TryGetTargetRect(target, out Rect rect))
                {
                    avoidRects.Add(rect);
                }
            }
        }

        // Balonun ek kaçınma alanları (TutorialStep.keepClear); görünmeyen öğe atlanır. Diğer rehberlerde liste boştur.
        private void CollectKeepClearRects(TutorialStep step)
        {
            keepClearRects.Clear();
            if (step.keepClear == null)
            {
                return;
            }

            foreach (Transform target in step.keepClear)
            {
                if (TryGetTargetRect(target, out Rect rect))
                {
                    keepClearRects.Add(rect);
                }
            }
        }

        private void BuildHoles(TutorialStep step, Rect bounds)
        {
            holes.Clear();
            if (showingEmptyVariant || step.targets == null)
            {
                return;
            }

            if (step.groupTargets)
            {
                bool any = false;
                Rect union = default;
                foreach (Transform target in step.targets)
                {
                    if (TryGetTargetRect(target, out Rect rect))
                    {
                        union = any ? Union(union, rect) : rect;
                        any = true;
                    }
                }

                if (any)
                {
                    AddHole(union, true, bounds);
                }
            }
            else
            {
                bool primaryGiven = false;
                foreach (Transform target in step.targets)
                {
                    if (TryGetTargetRect(target, out Rect rect))
                    {
                        AddHole(rect, !primaryGiven, bounds);
                        primaryGiven = true;
                    }
                }
            }

            MergeOverlappingHoles();
        }

        private void AddHole(Rect target, bool primary, Rect bounds)
        {
            Rect hole = TrimAwayFromAvoided(Clamp(Expand(target, holePadding), bounds));
            if (hole.width > 0f && hole.height > 0f)
            {
                holes.Add(new Hole { Rect = hole, Primary = primary });
            }
        }

        // Delik, nabızla büyüyen çerçeve de kaçınılacak öğeye değmesin diye daraltılır: her çakışmada en çok alan bırakan
        // yandan (üst, alt, sol, sağ) kesilir; hiç alan kalmazsa delik düşer.
        private Rect TrimAwayFromAvoided(Rect hole)
        {
            float margin = avoidMargin + framePulseGrow;
            foreach (Rect avoided in avoidRects)
            {
                if (hole.width <= 0f || hole.height <= 0f)
                {
                    break;
                }

                hole = TrimAway(hole, Expand(avoided, margin));
            }

            return hole;
        }

        private static Rect TrimAway(Rect hole, Rect block)
        {
            if (OverlapArea(hole, block) <= 0f)
            {
                return hole;
            }

            Rect best = Rect.zero;
            float bestArea = 0f;
            Consider(Rect.MinMaxRect(hole.xMin, hole.yMin, hole.xMax, Mathf.Min(hole.yMax, block.yMin)), ref best, ref bestArea);
            Consider(Rect.MinMaxRect(hole.xMin, Mathf.Max(hole.yMin, block.yMax), hole.xMax, hole.yMax), ref best, ref bestArea);
            Consider(Rect.MinMaxRect(Mathf.Max(hole.xMin, block.xMax), hole.yMin, hole.xMax, hole.yMax), ref best, ref bestArea);
            Consider(Rect.MinMaxRect(hole.xMin, hole.yMin, Mathf.Min(hole.xMax, block.xMin), hole.yMax), ref best, ref bestArea);
            return best;
        }

        private static void Consider(Rect candidate, ref Rect best, ref float bestArea)
        {
            float candidateArea = candidate.width > 0f && candidate.height > 0f ? candidate.width * candidate.height : 0f;
            if (candidateArea > bestArea)
            {
                best = candidate;
                bestArea = candidateArea;
            }
        }

        // Üst üste binen delikler tek delik olur (karartma ve köşeler çakışmasın); birleşen delik yeniden daraltılır.
        private void MergeOverlappingHoles()
        {
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < holes.Count && !merged; i++)
                {
                    for (int j = i + 1; j < holes.Count; j++)
                    {
                        if (OverlapArea(holes[i].Rect, holes[j].Rect) <= 0f)
                        {
                            continue;
                        }

                        Rect union = TrimAwayFromAvoided(Union(holes[i].Rect, holes[j].Rect));
                        bool primary = holes[i].Primary || holes[j].Primary;
                        holes.RemoveAt(j);
                        if (union.width > 0f && union.height > 0f)
                        {
                            holes[i] = new Hole { Rect = union, Primary = primary };
                        }
                        else
                        {
                            holes.RemoveAt(i);
                        }

                        merged = true;
                        break;
                    }
                }
            }
        }

        // ---- Karartma: deliklerin alt/üst kenarlarından bölünen her yatay şeritte deliklerin arasında kalan kısımlar.

        private void LayoutDim(Rect bounds)
        {
            int used = 0;
            if (holes.Count == 0)
            {
                SetDim(used++, bounds);
            }
            else
            {
                bandEdges.Clear();
                bandEdges.Add(bounds.yMin);
                bandEdges.Add(bounds.yMax);
                foreach (Hole hole in holes)
                {
                    bandEdges.Add(hole.Rect.yMin);
                    bandEdges.Add(hole.Rect.yMax);
                }

                bandEdges.Sort();
                for (int i = 0; i + 1 < bandEdges.Count; i++)
                {
                    float y0 = bandEdges[i];
                    float y1 = bandEdges[i + 1];
                    if (y1 - y0 <= 0f)
                    {
                        continue;
                    }

                    float middle = (y0 + y1) * 0.5f;
                    intervals.Clear();
                    foreach (Hole hole in holes)
                    {
                        if (hole.Rect.yMin < middle && hole.Rect.yMax > middle)
                        {
                            intervals.Add(new Vector2(hole.Rect.xMin, hole.Rect.xMax));
                        }
                    }

                    intervals.Sort(ByStart);
                    float x = bounds.xMin;
                    foreach (Vector2 interval in intervals)
                    {
                        if (interval.x > x)
                        {
                            SetDim(used++, Rect.MinMaxRect(x, y0, interval.x, y1));
                        }

                        x = Mathf.Max(x, interval.y);
                    }

                    if (x < bounds.xMax)
                    {
                        SetDim(used++, Rect.MinMaxRect(x, y0, bounds.xMax, y1));
                    }
                }
            }

            HideFrom(dimPool, used);

            for (int i = 0; i < holes.Count; i++)
            {
                RectTransform corners = GetPooled(cornersPool, i);
                SetActive(corners.gameObject, true);
                SetBox(corners, holes[i].Rect);
            }

            HideFrom(cornersPool, holes.Count);
        }

        private void SetDim(int index, Rect rect)
        {
            RectTransform dim = GetPooled(dimPool, index);
            SetActive(dim.gameObject, true);
            SetBox(dim, rect);
        }

        // Nabız: halka deliğin kenarından dışa doğru biraz büyüyüp küçülür ve parlaklığı değişir.
        private void LayoutFrames(float pulse)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                Image ring = GetPooled(framePool, i);
                SetActive(ring.gameObject, true);
                SetBox(ring.rectTransform, Expand(holes[i].Rect, pulse * framePulseGrow));
                Color color = ring.color;
                color.a = Mathf.Lerp(frameMinAlpha, 1f, pulse);
                ring.color = color;
            }

            HideFrom(framePool, holes.Count);
        }

        // ---- Ok

        /// <summary>Okun yerleşimi (bkz. sınıf özeti). Dönen dikdörtgen okun zıplama boyunca kapladığı yerdir.</summary>
        private Rect LayoutArrow(TutorialStep step, Rect safe, float bounce)
        {
            int primary = PrimaryHoleIndex();
            if (primary < 0)
            {
                SetActive(arrow.gameObject, false);
                return Rect.zero;
            }

            Rect hole = holes[primary].Rect;
            CollectBlockers(step, primary, hole);
            FillSideOrder(step, hole, safe);

            Vector2 size = arrow.rect.size;
            float length = Mathf.Max(size.x, size.y);
            int chosen = ChooseArrowSide(hole, safe, length, arrowGap + length + arrowBounceHeight);
            if (chosen < 0)
            {
                // Zıplama payı olmasa da ok sığıyorsa yine konur.
                chosen = ChooseArrowSide(hole, safe, length, arrowGap + length);
            }

            SetActive(arrow.gameObject, chosen >= 0);
            if (chosen < 0)
            {
                return Rect.zero;
            }

            Vector2 direction = ArrowSides[chosen];
            Vector2 anchor = ArrowAnchor(chosen, hole, safe, length * 0.5f);
            arrow.anchoredPosition = anchor + direction * (arrowGap + length * 0.5f + bounce);
            arrow.localRotation = Quaternion.Euler(0f, 0f, ArrowAngles[chosen]);
            return ArrowArea(chosen, hole, safe, length);
        }

        private int PrimaryHoleIndex()
        {
            for (int i = 0; i < holes.Count; i++)
            {
                if (holes[i].Primary)
                {
                    return i;
                }
            }

            return holes.Count > 0 ? 0 : -1;
        }

        // Yeri olan kenarlardan sırayla ilk boş olanı; boş yoksa en az kapatanı seçer. Yeri olan kenar yoksa -1.
        private int ChooseArrowSide(Rect hole, Rect safe, float length, float neededSpace)
        {
            int chosen = -1;
            float chosenCost = float.MaxValue;
            foreach (int side in sideOrder)
            {
                if (FreeSpace(side, hole, safe) < neededSpace)
                {
                    continue;
                }

                float cost = BlockedArea(ArrowArea(side, hole, safe, length));
                if (cost < chosenCost)
                {
                    chosen = side;
                    chosenCost = cost;
                    if (cost <= 0f)
                    {
                        break;
                    }
                }
            }

            return chosen;
        }

        // Kenar sırası: balonun tercihi; yoksa liste/ızgara öğesinde sağ, sol; kalanlar ekranın ortasına bakma sırasıyla.
        private void FillSideOrder(TutorialStep step, Rect hole, Rect safe)
        {
            int count = 0;
            switch (step.arrowSide)
            {
                case TutorialArrowSide.Right:
                    sideOrder[count++] = SideRight;
                    break;
                case TutorialArrowSide.Left:
                    sideOrder[count++] = SideLeft;
                    break;
                case TutorialArrowSide.Top:
                    sideOrder[count++] = SideTop;
                    break;
                case TutorialArrowSide.Bottom:
                    sideOrder[count++] = SideBottom;
                    break;
                default:
                    if (step.HasListTarget())
                    {
                        sideOrder[count++] = SideRight;
                        sideOrder[count++] = SideLeft;
                    }

                    break;
            }

            Vector2 toCenter = safe.center - hole.center;
            while (count < sideOrder.Length)
            {
                int best = -1;
                float bestScore = float.MinValue;
                for (int side = 0; side < ArrowSides.Length; side++)
                {
                    if (Contains(sideOrder, count, side))
                    {
                        continue;
                    }

                    float score = Vector2.Dot(ArrowSides[side], toCenter);
                    if (score > bestScore)
                    {
                        best = side;
                        bestScore = score;
                    }
                }

                sideOrder[count++] = best;
            }
        }

        private static bool Contains(int[] values, int count, int value)
        {
            for (int i = 0; i < count; i++)
            {
                if (values[i] == value)
                {
                    return true;
                }
            }

            return false;
        }

        // Kenarın ortası; uzun kenarda ok ekrandan taşmasın diye güvenli alana sıkıştırılır.
        private static Vector2 ArrowAnchor(int side, Rect hole, Rect safe, float half)
        {
            Vector2 direction = ArrowSides[side];
            Vector2 anchor = hole.center + Vector2.Scale(direction, hole.size * 0.5f);
            if (direction.y != 0f)
            {
                anchor.x = Mathf.Clamp(anchor.x, safe.xMin + half, Mathf.Max(safe.xMin + half, safe.xMax - half));
            }
            else
            {
                anchor.y = Mathf.Clamp(anchor.y, safe.yMin + half, Mathf.Max(safe.yMin + half, safe.yMax - half));
            }

            return anchor;
        }

        // Okun zıplama boyunca kapladığı yer (zamandan bağımsız; seçim titremesin).
        private Rect ArrowArea(int side, Rect hole, Rect safe, float length)
        {
            Vector2 direction = ArrowSides[side];
            Vector2 anchor = ArrowAnchor(side, hole, safe, length * 0.5f);
            Vector2 middle = anchor + direction * (arrowGap + length * 0.5f + arrowBounceHeight * 0.5f);
            Vector2 extent = Vector2.one * length + new Vector2(Mathf.Abs(direction.x), Mathf.Abs(direction.y)) * arrowBounceHeight;
            return new Rect(middle - extent * 0.5f, extent);
        }

        private static float FreeSpace(int side, Rect hole, Rect safe)
        {
            switch (side)
            {
                case SideTop: return safe.yMax - hole.yMax;
                case SideBottom: return hole.yMin - safe.yMin;
                case SideLeft: return hole.xMin - safe.xMin;
                default: return safe.xMax - hole.xMax;
            }
        }

        // Okun konamayacağı dolu alanlar: kaçınılacak öğeler, diğer delikler ve hedefin görünür kardeşleri (liste/ızgaradaki
        // diğer kartlar vb.). Hedefi tamamen içine alan kardeş (arka plan) dolu sayılmaz.
        private void CollectBlockers(TutorialStep step, int primary, Rect hole)
        {
            blockers.Clear();
            blockers.AddRange(avoidRects);

            // Kapatılmayacak ek alanlar da dolu sayılır; ama vurgulanan deliğe değen alan (ör. hedefin içinde durduğu raf)
            // sayılmaz, yoksa okun hiçbir yanı boş kalmazdı. Ok her durumda hedefe bakar.
            foreach (Rect keep in keepClearRects)
            {
                if (OverlapArea(keep, hole) <= 0f)
                {
                    blockers.Add(keep);
                }
            }

            for (int i = 0; i < holes.Count; i++)
            {
                if (i != primary)
                {
                    blockers.Add(holes[i].Rect);
                }
            }

            if (step.targets == null)
            {
                return;
            }

            foreach (Transform target in step.targets)
            {
                if (!(target is RectTransform) || !target.gameObject.activeInHierarchy || target.parent == null)
                {
                    continue;
                }

                Transform parent = target.parent;
                for (int i = 0; i < parent.childCount; i++)
                {
                    var sibling = parent.GetChild(i) as RectTransform;
                    if (sibling == null || sibling == target || !sibling.gameObject.activeInHierarchy ||
                        sibling.IsChildOf(transform) || sibling.GetComponentInChildren<Graphic>() == null)
                    {
                        continue;
                    }

                    if (TryGetTargetRect(sibling, out Rect rect) && !(rect.Contains(hole.min) && rect.Contains(hole.max)))
                    {
                        blockers.Add(rect);
                    }
                }
            }
        }

        private float BlockedArea(Rect rect)
        {
            float total = 0f;
            foreach (Rect blocker in blockers)
            {
                total += OverlapArea(rect, blocker);
            }

            return total;
        }

        // ---- Aşçı ve balon

        // "Geç"in yerleşimde ölçülen kutusu: basınca küçülen düğme değil, boyu sabit kalan dokunma alanı (balon oynamasın).
        private Transform SkipArea
        {
            get
            {
                if (skipArea == null && skipButton != null)
                {
                    PressHitArea hitArea = skipButton.GetComponentInChildren<PressHitArea>(true);
                    skipArea = hitArea != null ? hitArea.transform : skipButton.transform;
                }

                return skipArea;
            }
        }

        /// <summary>
        /// Aşçı + balon güvenli alanda, maliyeti en düşük yere konur: delikleri kapatmak en pahalı, sonra ok, sonra "Atla".
        /// Adaylar tercih sırasıyla denenir (köşeler, sonra kenar ortaları); eşitlikte önceki kalır. Hiçbir aday boş değilse
        /// grup küçültülüp yeniden denenir; yine de boş yer yoksa en az kapatan aday (tam boy) seçilir.
        /// Sağ alt köşe adayı "Atla"nın üstünde başlar. Delik yoksa önce alt orta denenir.
        /// </summary>
        private void LayoutGuide(Rect arrowArea, Rect safe)
        {
            bool hasSkip = TryGetTargetRect(SkipArea, out Rect skip);
            float bestCost = float.MaxValue;
            Vector2 bestPosition = guide.anchoredPosition;
            float bestScale = 1f;
            for (int pass = 0; pass < 2; pass++)
            {
                float scale = pass == 0 ? 1f : guideFallbackScale;
                Vector2 size = guide.rect.size * scale;
                FillGuideCandidates(size, safe, hasSkip, skip, holes.Count == 0);
                foreach (Vector2 candidate in candidateBuffer)
                {
                    var rect = new Rect(candidate - size * 0.5f, size);
                    float cost = 2f * OverlapArea(rect, arrowArea) + (hasSkip ? OverlapArea(rect, skip) : 0f);
                    foreach (Hole hole in holes)
                    {
                        cost += 4f * OverlapArea(rect, hole.Rect);
                    }

                    // Eylemin gideceği yer (keepClear): deliklerden ucuz, oktan pahalı.
                    foreach (Rect keep in keepClearRects)
                    {
                        cost += 3f * OverlapArea(rect, keep);
                    }

                    // Küçültülmüş grup yalnızca hiç çakışmıyorsa tercih edilir.
                    bool accept = scale < 1f ? cost <= 0f && bestCost > 0f : cost < bestCost;
                    if (accept)
                    {
                        bestCost = cost;
                        bestPosition = candidate;
                        bestScale = scale;
                    }
                }

                if (bestCost <= 0f)
                {
                    break;
                }
            }

            guide.anchoredPosition = bestPosition;
            guide.localScale = Vector3.one * bestScale;
            SetMirrored(bestPosition.x > safe.center.x);
        }

        private void FillGuideCandidates(Vector2 size, Rect safe, bool hasSkip, Rect skip, bool centerFirst)
        {
            candidateBuffer.Clear();
            float left = safe.xMin + guideMargin + size.x * 0.5f;
            float right = safe.xMax - guideMargin - size.x * 0.5f;
            float centerX = safe.center.x;
            float bottom = safe.yMin + guideMargin + size.y * 0.5f;
            float top = safe.yMax - guideMargin - size.y * 0.5f;
            float middle = safe.center.y;

            // Sağ alt: "Atla"nın üstünde.
            float rightBottom = hasSkip ? Mathf.Max(bottom, skip.yMax + guideMargin + size.y * 0.5f) : bottom;

            if (centerFirst)
            {
                candidateBuffer.Add(new Vector2(centerX, bottom));
            }

            candidateBuffer.Add(new Vector2(left, bottom));
            candidateBuffer.Add(new Vector2(right, rightBottom));
            candidateBuffer.Add(new Vector2(left, top));
            candidateBuffer.Add(new Vector2(right, top));
            candidateBuffer.Add(new Vector2(centerX, bottom));
            candidateBuffer.Add(new Vector2(centerX, top));
            candidateBuffer.Add(new Vector2(left, middle));
            candidateBuffer.Add(new Vector2(right, middle));
        }

        // Sağ yarıda aşçı aynalanır ve balonun sağına geçer (balon ile sivri uç da yer değiştirir; metin aynalanmaz).
        private void SetMirrored(bool value)
        {
            if (mirrored == value || guideChef == null || guideBubble == null || guideTail == null)
            {
                return;
            }

            mirrored = value;
            float sign = value ? -1f : 1f;
            guideChef.anchoredPosition = new Vector2(chefBasePosition.x * sign, chefBasePosition.y);
            guideChef.localScale = new Vector3(Mathf.Abs(chefBaseScale.x) * sign, chefBaseScale.y, chefBaseScale.z);
            guideBubble.anchoredPosition = new Vector2(bubbleBasePosition.x * sign, bubbleBasePosition.y);
            guideTail.anchoredPosition = new Vector2(tailBasePosition.x * sign, tailBasePosition.y);
        }

        // ------------------------------------------------------------------ Hedefin ekrandaki yeri

        // Cihazın güvenli alanı (çentik vb.) alan koordinatında; geçersizse bütün alan.
        private Rect GetSafeBounds(Rect bounds)
        {
            Rect screenSafe = Screen.safeArea;
            Vector2 min = ToLocal(screenSafe.min);
            Vector2 max = ToLocal(screenSafe.max);
            Rect safe = Rect.MinMaxRect(Mathf.Max(min.x, bounds.xMin), Mathf.Max(min.y, bounds.yMin),
                Mathf.Min(max.x, bounds.xMax), Mathf.Min(max.y, bounds.yMax));
            return safe.width > 0f && safe.height > 0f ? safe : bounds;
        }

        // Tek hedefin alan (area) koordinatındaki dikdörtgeni: UI öğesi köşelerinden, dünya nesnesi Renderer sınırlarından.
        private bool TryGetTargetRect(Transform target, out Rect rect)
        {
            rect = default;
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                return false;
            }

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            bool any = target is RectTransform ui ? AddUiCorners(ui, ref min, ref max) : AddWorldBounds(target, ref min, ref max);
            if (!any)
            {
                return false;
            }

            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        private bool AddUiCorners(RectTransform target, ref Vector2 min, ref Vector2 max)
        {
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Canvas root = canvas != null ? canvas.rootCanvas : null;
            Camera camera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;

            target.GetWorldCorners(cornerBuffer);
            foreach (Vector3 corner in cornerBuffer)
            {
                Encapsulate(ToLocal(RectTransformUtility.WorldToScreenPoint(camera, corner)), ref min, ref max);
            }

            return true;
        }

        private bool AddWorldBounds(Transform target, ref Vector2 min, ref Vector2 max)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return false;
            }

            bool any = false;
            Bounds bounds = default;
            target.GetComponentsInChildren(false, rendererBuffer);
            foreach (Renderer renderer in rendererBuffer)
            {
                Bounds b = renderer.bounds;
                if (!renderer.enabled || b.size == Vector3.zero)
                {
                    continue;
                }

                if (any)
                {
                    bounds.Encapsulate(b);
                }
                else
                {
                    bounds = b;
                    any = true;
                }
            }

            rendererBuffer.Clear();
            if (!any)
            {
                return false;
            }

            Encapsulate(ToLocal(camera.WorldToScreenPoint(bounds.min)), ref min, ref max);
            Encapsulate(ToLocal(camera.WorldToScreenPoint(bounds.max)), ref min, ref max);
            return true;
        }

        private static void Encapsulate(Vector2 local, ref Vector2 min, ref Vector2 max)
        {
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }

        // Rehber Canvas'ı Screen Space Overlay'dir: kamera null.
        private Vector2 ToLocal(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, null, out Vector2 local);
            return local;
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static void AddToPool<T>(List<T> pool, T item) where T : Component
        {
            if (item != null)
            {
                pool.Add(item);
            }
        }

        // Kalıbın kopyası kalıp grubunun hemen arkasına (aynı çizim katmanına) eklenir.
        private static T GetPooled<T>(List<T> pool, int index) where T : Component
        {
            while (pool.Count <= index)
            {
                T template = pool[0];
                T last = pool[pool.Count - 1];
                T clone = Instantiate(template, template.transform.parent, false);
                clone.name = $"{template.name}_{pool.Count}";
                clone.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);
                pool.Add(clone);
            }

            return pool[index];
        }

        private static void HideFrom<T>(List<T> pool, int firstUnused) where T : Component
        {
            for (int i = firstUnused; i < pool.Count; i++)
            {
                SetActive(pool[i].gameObject, false);
            }
        }

        // Kutu: anchor ve pivot ortada (alanın pivotu da ortada), konum ve boyut alan koordinatından.
        private static void SetBox(RectTransform box, Rect rect)
        {
            if (box == null)
            {
                return;
            }

            float width = Mathf.Max(0f, rect.width);
            float height = Mathf.Max(0f, rect.height);
            box.anchoredPosition = new Vector2(rect.xMin + width * 0.5f, rect.yMin + height * 0.5f);
            box.sizeDelta = new Vector2(width, height);
        }

        private static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static Rect Expand(Rect rect, float amount) =>
            Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);

        private static Rect Clamp(Rect rect, Rect bounds) =>
            Rect.MinMaxRect(Mathf.Max(rect.xMin, bounds.xMin), Mathf.Max(rect.yMin, bounds.yMin),
                Mathf.Min(rect.xMax, bounds.xMax), Mathf.Min(rect.yMax, bounds.yMax));

        private static float OverlapArea(Rect a, Rect b)
        {
            float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return width > 0f && height > 0f ? width * height : 0f;
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }
    }
}
