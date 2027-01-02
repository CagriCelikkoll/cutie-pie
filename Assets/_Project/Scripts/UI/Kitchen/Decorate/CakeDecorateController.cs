using System;
using System.Collections;
using CutiePie.Core.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranının işleyişi (G28-B): seçili krema, "Üstünü kapla", "Torbayla sık", geri al ve temizle.
    /// Kontroller CakeDecorator'da, çizim CakeView'da, dokunma CakeTopPaintArea'dadır; bu bileşen onları CakeDecorState
    /// üzerinde birleştirir. Süsle/Dilimle ekranı (CakeFinishPanel) kullanır; özel sipariş ekranı (CakeBuilder, Süsle adımı) da aynısını kullanır.
    /// - Krema satırına dokunmak yalnızca kremayı seçer (alet o kremayla çalışır).
    /// - Üstünü kapla: spatula parmağı takip eder; üst elipsin DecorateArtSettings.coverThreshold kadarı sürülünce üst o kremayla
    ///   kaplanır. Parmak hep aynı yerde dolansa da krema yayılır ve en geç coverSpreadSeconds'ta biter; coverMinSeconds'tan
    ///   kısa sürme (tek dokunuş, tek çizik) bitirmez. Sürülürken krema yarı saydamdır (coverPaintMaxAlpha), bitince tam
    ///   görünür. Yarım kalan sürme aynı kremayla sonraki dokunuşta sürer. Daha önce sıkılan güller kaplamanın üstünde kalır.
    /// - Torbayla sık: torba basılıyken parmağı takip eder, bırakınca solar. Parmak bir gül yuvasının (roseSlots) yakınında
    ///   hareket ettikçe o yuvadaki gül azar azar büyür (roseGrowDistance yol = tam boy); parmak dururken büyüme durur, torba
    ///   gevşer. Yarım gül o boyda kalır, sonra üstünden geçince büyümeye devam eder (kendi tadıyla); parmak kalkınca
    ///   roseMinSize altındaki güller silinir. Tatlar karışabilir; boş ve yarım yuvalar kesik çizgili daireyle görünür.
    ///   Bir sürüklemede yapılan her şey tek "Geri al" adımıdır; gül boyları CakeDecorState'te saklanır.
    /// - Süsler (G28-C): süs kartından sürüklenen süs parmağın biraz üstünde (dragLift) onu takip eder; pastanın üst yüzüne
    ///   (elips; kenara decorationSnapDistance kadar yakınsa kenara çekilerek) bırakılınca konur. Kart ızgarada kalır, aynı
    ///   süsten birden fazla konabilir. Pastadaki süse basıp sürükleyince yeri değişir (bu dokunma alanı üzerinden; alet ve
    ///   krema seçimi gerekmez); pastanın dışına bırakılırsa küçülüp solarak silinir. En fazla maxDecorations süs; dolunca
    ///   CakeFull yayınlanır. Kurallar CakeDecorState.DropDecoration'dadır.
    /// - Geri al: son işlem (bir kaplama, bir torba hareketi, bir süs koyma / taşıma / silme) geri döner. Temizle: her şey
    ///   gider (geri alınabilir).
    /// </summary>
    public class CakeDecorateController : MonoBehaviour
    {
        [SerializeField] private DecorateArtSettings art;
        [SerializeField] private CakeDecorator decorator;
        [SerializeField] private CakeView cakeView;
        [SerializeField] private CakeTopPaintArea paintArea;

        [Tooltip("Sürüklenen süsün görseli (tıklama almaz; süsleme grubunun en önünde, kapalı durur).")]
        [SerializeField] private Image dragGhost;

        private static readonly Vector2 TopCenter = new Vector2(0.5f, 0.5f);

        private readonly CakeDecorState state = new CakeDecorState();
        private readonly CakeDecorHistory history = new CakeDecorHistory();
        private KitchenSettings kitchen;
        private string baseId;
        private CakePartData selectedCream;
        private bool active;

        // Üstünü kapla: sürülmekte olan krema ve elipsin sürülen hücreleri.
        private string paintCreamId;
        private bool[] paintedCells;
        private int paintedCount;
        private int paintableCount;
        private Vector2 lastPaintPoint;
        private bool hasLastPaintPoint;

        // Sürme süresi yalnızca parmak gerçekten gezerken işler: son sayılan yer (dokunma alanının biriminde) ve anı.
        private float paintSeconds;
        private Vector2 paintAnchor;
        private float paintAnchorTime;
        private bool hasPaintAnchor;

        // Torbayla sık: hareket başındaki hâl (tek geri alma kaydı), parmağın son yeri (dokunma alanının biriminde) ve gülün
        // son büyüdüğü an (torba ezilmesi buna göre gevşer).
        private CakeDecorState strokeBefore;
        private Vector2 pipeLocal;
        private bool hasPipePoint;
        private float lastGrowTime = float.NegativeInfinity;

        private const int NoSlot = -1;

        // Süs sürükleme: ızgaradan (yeni süs, dragIndex = NewDecoration) ya da pastadan (dragIndex = süsün sırası).
        private enum DragSource
        {
            None,
            Grid,
            Cake
        }

        private DragSource dragSource = DragSource.None;
        private string dragDecorationId;
        private int dragIndex = CakeDecorState.NewDecoration;
        private int dragPointerId;
        private Vector2 dragScreen;
        private Camera dragCamera;

        // Görselin parmağa göre yeri (sürükleme katmanının biriminde): pastadan tutulan süs önce tutulduğu yerde kalır
        // (grabOffset), parmak dragLiftBlend yol alınca parmağın üstüne (dragLift) çıkar.
        private Vector2 grabOffset;
        private Vector2 dragStartLocal;
        private float liftBlend;
        private Coroutine fadeRoutine;

        /// <summary>Hâl, krema seçimi ya da alet değişti (ekran aşçı balonunu ve Tamam'ı yeniler).</summary>
        public event Action Changed;

        /// <summary>Kaplama sürülürken ilerledi (CoverProgress değişti; kaplama bitince Changed yayınlanır).</summary>
        public event Action CoverProgressChanged;

        /// <summary>Pasta dolu (maxDecorations): yeni süs konamadı. Ekran aşçıya "Pasta doldu!" dedirtir.</summary>
        public event Action CakeFull;

        public CakeDecorState State => state;

        public CakePartData SelectedCream => selectedCream;

        public DecorateTool Tool => decorator != null ? decorator.Tool : DecorateTool.Cover;

        /// <summary>Kaplamanın ilerlemesi (0–1); üst kaplıysa 1.</summary>
        public float CoverProgress => state.IsCovered ? 1f : PaintProgress;

        /// <summary>Bütün gül yuvaları dolu mu.</summary>
        public bool RosesFull => art != null && art.roseSlots != null && art.roseSlots.Length > 0 &&
                                 state.RoseCount >= art.roseSlots.Length;

        /// <summary>Pastada en az bir süs var mı.</summary>
        public bool HasDecoration => state.decorations.Count > 0;

        private void Awake()
        {
            if (art == null || decorator == null || cakeView == null || paintArea == null || dragGhost == null)
            {
                Debug.LogError("[CakeDecorateController] Referanslar eksik; 'Cutie Pie/UI/Süsle-Dilimle Oluştur' menüsünü çalıştırın.", this);
            }

            KitchenUIUtil.SetActive(dragGhost, false);
            if (decorator != null)
            {
                decorator.CreamClicked += HandleCreamClicked;
                decorator.DecorationDragStarted += HandleGridDragStarted;
                decorator.DecorationDragged += HandleGridDragged;
                decorator.DecorationDragEnded += HandleGridDragEnded;
                decorator.ToolChanged += HandleToolChanged;
                decorator.UndoClicked += HandleUndo;
                decorator.ClearClicked += HandleClear;
            }

            if (paintArea != null)
            {
                paintArea.Pressed += HandlePressed;
                paintArea.Moved += HandleMoved;
                paintArea.Released += HandleReleased;
            }
        }

        // Gül büyürken torba ezik durur; parmak durunca bagRelaxDuration içinde gevşeyip normal boyuna döner.
        private void Update()
        {
            if (!active || Tool != DecorateTool.Pipe || paintArea == null || !paintArea.IsPressed || art == null)
            {
                return;
            }

            float relax = Mathf.Clamp01((Time.unscaledTime - lastGrowTime) / Mathf.Max(0.01f, art.bagRelaxDuration));
            paintArea.SetCursorSquash(art.bagSquash * (1f - relax));
        }

        private void OnDestroy()
        {
            if (decorator != null)
            {
                decorator.CreamClicked -= HandleCreamClicked;
                decorator.DecorationDragStarted -= HandleGridDragStarted;
                decorator.DecorationDragged -= HandleGridDragged;
                decorator.DecorationDragEnded -= HandleGridDragEnded;
                decorator.ToolChanged -= HandleToolChanged;
                decorator.UndoClicked -= HandleUndo;
                decorator.ClearClicked -= HandleClear;
            }

            if (paintArea != null)
            {
                paintArea.Pressed -= HandlePressed;
                paintArea.Moved -= HandleMoved;
                paintArea.Released -= HandleReleased;
            }
        }

        // ------------------------------------------------------------------ Dış API

        /// <summary>
        /// Süslemeyi başlatır: initial verilirse o hâlden (kopyası alınır; özel siparişte fişin taslağı), yoksa boş pastadan
        /// (yalnızca gövde). Geçmiş ve krema seçimi sıfırlanır, alet "Üstünü kapla" olur.
        /// </summary>
        public void Begin(KitchenSettings kitchenSettings, string cakeBaseId, CakeDecorState initial = null)
        {
            kitchen = kitchenSettings;
            baseId = cakeBaseId;
            active = true;
            AbortDrag();
            HideGhost();
            state.Clear();
            state.CopyFrom(initial);
            history.Clear();
            selectedCream = null;
            strokeBefore = null;
            hasPipePoint = false;
            ResetPaint(null);

            if (decorator != null)
            {
                decorator.Build(kitchen);
                decorator.SetTool(DecorateTool.Cover);
            }

            if (cakeView != null)
            {
                cakeView.SetInteractive(false);
            }

            ApplyToolLook();
            Render();
            NotifyChanged();
        }

        /// <summary>
        /// Süsleme bitti (Tamam ya da çıkış): basılı hareket ve süs sürükleme iptal (süs yerinde kalır), hayaletler ve sürülen
        /// krema gizlenir. Hâl korunur; pasta son hâliyle çizili kalır (dilimleme ve özet aynı süsleri gösterir).
        /// </summary>
        public void End()
        {
            active = false;
            if (paintArea != null)
            {
                paintArea.Cancel();
            }

            // Pastadan tutulan süs (Cancel → Released içinde) ya da ızgaradan gelen süs: sürükleme iptal, görsel gizlenir.
            AbortDrag();
            HideGhost();

            ResetPaint(null);
            if (cakeView != null)
            {
                cakeView.SetRoseGhosts(false);
                cakeView.SetCreamPaint(null, 0f);
            }
        }

        /// <summary>Test aracı: üstü verilen kremayla kaplar ve süsü ortaya koyar (geri alınabilir).</summary>
        public void ApplyPerfect(CakePartData frosting, CakePartData topping)
        {
            if (!active || frosting == null || topping == null)
            {
                return;
            }

            AbortDrag();
            CakeDecorState before = state.Clone();
            state.coverCreamId = frosting.id;
            state.decorations.Clear();
            state.decorations.Add(new DecorationPlacement { decorationId = topping.id, position = TopCenter });
            history.Record(before, state);
            selectedCream = frosting;
            ResetPaint(null);
            Render();
            NotifyChanged();
        }

        /// <summary>
        /// Puan için CakeBuild: taban, kapak kreması ve Core parçasına bağlı süsler. Güller ve yalnızca görsel süsler girmez.
        /// </summary>
        public CakeBuild ToBuild() => state.ToBuild(baseId, null, IsScoredDecoration);

        /// <summary>
        /// Fırın puanına giden süs: tarifteki süs konduysa o, değilse konan ilk puanlı süs; hiç yoksa null.
        /// </summary>
        public string ScoredToppingId(RecipeData recipe) =>
            state.ScoredToppingId(IsScoredDecoration, recipe != null && recipe.perfectTopping != null ? recipe.perfectTopping.id : null);

        // Süs Core'daki bir Decoration parçasına bağlıysa puana girer (CakeBuild'e yazılır).
        private bool IsScoredDecoration(string decorationId) => CakeDecorState.IsScoredDecoration(kitchen, decorationId);

        // ------------------------------------------------------------------ Kontroller

        private void HandleCreamClicked(CakePartData cream)
        {
            if (!active || cream == null)
            {
                return;
            }

            selectedCream = cream;
            ApplyToolLook();
            NotifyChanged();
        }

        private void HandleToolChanged(DecorateTool tool)
        {
            if (paintArea != null)
            {
                paintArea.Cancel();
            }

            ApplyToolLook();
            NotifyChanged();
        }

        private void HandleUndo()
        {
            if (!active || IsPainting || !history.TryUndo(state))
            {
                return;
            }

            ResetPaint(null);
            Render();
            NotifyChanged();
        }

        private void HandleClear()
        {
            if (!active || state.IsEmpty || IsPainting)
            {
                return;
            }

            CakeDecorState before = state.Clone();
            state.Clear();
            history.Record(before, state);
            ResetPaint(null);
            Render();
            NotifyChanged();
        }

        // Parmak pastadayken ya da süs sürüklenirken geri alma / temizleme beklenir (yarım hareketin kaydı bozulmasın).
        private bool IsPainting => (paintArea != null && paintArea.IsPressed) || dragSource != DragSource.None;

        // Alet çizimi (seçili kremanın torbası ya da spatula) ve gül hayaletleri.
        private void ApplyToolLook()
        {
            bool pipe = Tool == DecorateTool.Pipe;
            if (cakeView != null)
            {
                cakeView.SetRoseGhosts(active && pipe);
            }

            if (paintArea == null || art == null)
            {
                return;
            }

            paintArea.SetFadeDuration(art.cursorFadeDuration);
            if (selectedCream == null)
            {
                paintArea.SetCursor(null, Vector2.zero, Vector2.zero, 0f);
            }
            else if (pipe)
            {
                Sprite bag = art.BagSprite(selectedCream.id);
                paintArea.SetCursor(bag, bag != null ? bag.rect.size * art.bagScale : Vector2.zero, art.bagPivot, 0f);
            }
            else
            {
                Sprite spatula = art.spatula;
                paintArea.SetCursor(spatula, spatula != null ? spatula.rect.size * art.spatulaScale : Vector2.zero, art.spatulaPivot,
                    art.spatulaAngle);
            }
        }

        // ------------------------------------------------------------------ Dokunma

        private void HandlePressed(Vector2 screenPoint, Camera camera)
        {
            // Pastadaki süse basıldıysa (alet ve krema fark etmez) süs taşınır; alet çizimi gizlenir.
            if (active && dragSource == DragSource.None && cakeView != null &&
                cakeView.TryHitDecoration(screenPoint, camera, out int hit) && BeginCakeDrag(hit, screenPoint, camera))
            {
                return;
            }

            if (!active || selectedCream == null || !TryGetEllipsePoint(screenPoint, camera, out Vector2 point))
            {
                return;
            }

            if (Tool == DecorateTool.Pipe)
            {
                // Basmak büyütmez; yalnızca hareketin başı kaydedilir.
                strokeBefore = state.Clone();
                hasPipePoint = paintArea != null && paintArea.TryGetLocalPoint(screenPoint, camera, out pipeLocal);
            }
            else
            {
                hasLastPaintPoint = false;
                Paint(point);
                hasPaintAnchor = paintArea != null && paintArea.TryGetLocalPoint(screenPoint, camera, out paintAnchor);
                paintAnchorTime = Time.unscaledTime;
            }
        }

        private void HandleMoved(Vector2 screenPoint, Camera camera)
        {
            if (dragSource == DragSource.Cake)
            {
                MoveDrag(screenPoint, camera);
                return;
            }

            if (!active || selectedCream == null || !TryGetEllipsePoint(screenPoint, camera, out Vector2 point))
            {
                return;
            }

            if (Tool == DecorateTool.Pipe)
            {
                if (paintArea == null || !paintArea.TryGetLocalPoint(screenPoint, camera, out Vector2 local))
                {
                    return;
                }

                float moved = hasPipePoint ? Vector2.Distance(pipeLocal, local) : 0f;
                pipeLocal = local;
                hasPipePoint = true;
                Pipe(point, moved);
            }
            else
            {
                TrackPaintTime(screenPoint, camera, point);
                Paint(point);
            }
        }

        // Hareket bitti: küçük kalan güller silinir; bu sürüklemede yapılan her şey tek geri alma kaydıdır.
        private void HandleReleased()
        {
            if (dragSource == DragSource.Cake)
            {
                // Süsleme bittiyse (End) süs yerinde kalır; değilse son parmak noktasına bırakılır.
                if (active)
                {
                    FinishDrag();
                }
                else
                {
                    AbortDrag();
                }

                return;
            }

            hasLastPaintPoint = false;
            hasPipePoint = false;
            if (strokeBefore == null)
            {
                return;
            }

            if (RemoveSmallRoses())
            {
                Render();
            }

            history.Record(strokeBefore, state);
            strokeBefore = null;
            NotifyChanged();
        }

        // Ekran noktası → elips uzayı: üst elipsin merkezi (0,0), kenarı yarıçap 1 (y yukarı).
        private bool TryGetEllipsePoint(Vector2 screenPoint, Camera camera, out Vector2 point)
        {
            point = Vector2.zero;
            if (cakeView == null || !cakeView.TryGetSurfacePoint(screenPoint, camera, out Vector2 normalized))
            {
                return false;
            }

            point = ToEllipse(normalized);
            return true;
        }

        private static Vector2 ToEllipse(Vector2 normalized) => (normalized - TopCenter) * 2f;

        // ------------------------------------------------------------------ Üstünü kapla

        // Spatulanın geçtiği hücreler sürülür; son noktadan bu noktaya fırça yarıçapının yarısı aralıkla örneklenir.
        private void Paint(Vector2 point)
        {
            if (art == null || state.coverCreamId == selectedCream.id)
            {
                hasLastPaintPoint = false;
                return;
            }

            if (paintCreamId != selectedCream.id)
            {
                ResetPaint(selectedCream.id);
            }

            Vector2 from = hasLastPaintPoint ? lastPaintPoint : point;
            float step = Mathf.Max(0.01f, art.coverBrushRadius * 0.5f);
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, point) / step));
            for (int i = 1; i <= samples; i++)
            {
                MarkCells(Vector2.Lerp(from, point, (float)i / samples));
            }

            lastPaintPoint = point;
            hasLastPaintPoint = true;

            SpreadCells(point);
            float progress = PaintProgress;
            if (progress < 1f)
            {
                if (cakeView != null)
                {
                    cakeView.SetCreamPaint(selectedCream, progress * art.coverPaintMaxAlpha);
                }

                CoverProgressChanged?.Invoke();
                return;
            }

            // Kaplandı: tek geri alma kaydı.
            CakeDecorState before = state.Clone();
            state.coverCreamId = selectedCream.id;
            history.Record(before, state);
            ResetPaint(null);
            Render();
            NotifyChanged();
        }

        private float NeededCells => art != null ? paintableCount * art.coverThreshold : 0f;

        // Sürülen alan ve sürme süresinden geride olanı.
        private float PaintProgress
        {
            get
            {
                if (paintCreamId == null || art == null)
                {
                    return 0f;
                }

                float area = NeededCells > 0f ? paintedCount / NeededCells : 1f;
                float time = art.coverMinSeconds > 0f ? paintSeconds / art.coverMinSeconds : 1f;
                return Mathf.Clamp01(Mathf.Min(area, time));
            }
        }

        // Parmak pastanın üstünde coverMoveStep kadar gezdikçe geçen süre eklenir; duran ya da titreyen parmak saymaz.
        private void TrackPaintTime(Vector2 screenPoint, Camera camera, Vector2 point)
        {
            if (art == null || paintArea == null || !paintArea.TryGetLocalPoint(screenPoint, camera, out Vector2 local))
            {
                return;
            }

            float now = Time.unscaledTime;
            if (hasPaintAnchor && Vector2.Distance(paintAnchor, local) < art.coverMoveStep)
            {
                return;
            }

            if (hasPaintAnchor && point.magnitude <= 1f + art.coverBrushRadius)
            {
                paintSeconds += Mathf.Min(now - paintAnchorTime, art.coverMaxStepSeconds);
            }

            paintAnchor = local;
            paintAnchorTime = now;
            hasPaintAnchor = true;
        }

        // Aynı yerde sürülen krema boş yerlere yayılır: süreye düşen hücre sayısına kadar parmağa en yakın boşlar dolar.
        private void SpreadCells(Vector2 point)
        {
            float share = Mathf.Clamp01(paintSeconds / Mathf.Max(0.1f, art.coverSpreadSeconds));
            int target = Mathf.Min(paintableCount, Mathf.CeilToInt(NeededCells * share));
            Vector2Int grid = CoverGrid;
            while (paintedCount < target)
            {
                int best = NoSlot;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < paintedCells.Length; i++)
                {
                    Vector2 center = CellCenter(i % grid.x, i / grid.x, grid);
                    float distance = (center - point).sqrMagnitude;
                    if (!paintedCells[i] && center.sqrMagnitude <= 1f && distance < bestDistance)
                    {
                        best = i;
                        bestDistance = distance;
                    }
                }

                if (best == NoSlot)
                {
                    return;
                }

                paintedCells[best] = true;
                paintedCount++;
            }
        }

        private void MarkCells(Vector2 point)
        {
            Vector2Int grid = CoverGrid;
            float radius = art.coverBrushRadius;
            for (int y = 0; y < grid.y; y++)
            {
                for (int x = 0; x < grid.x; x++)
                {
                    int index = y * grid.x + x;
                    if (paintedCells[index])
                    {
                        continue;
                    }

                    Vector2 center = CellCenter(x, y, grid);
                    if (center.sqrMagnitude <= 1f && (center - point).sqrMagnitude <= radius * radius)
                    {
                        paintedCells[index] = true;
                        paintedCount++;
                    }
                }
            }
        }

        // Sürme ilerlemesi sıfırlanır; creamId verilirse o kremayla yeniden başlar.
        private void ResetPaint(string creamId)
        {
            paintCreamId = creamId;
            paintedCount = 0;
            paintSeconds = 0f;
            hasPaintAnchor = false;
            hasLastPaintPoint = false;

            Vector2Int grid = CoverGrid;
            int cells = grid.x * grid.y;
            if (paintedCells == null || paintedCells.Length != cells)
            {
                paintedCells = new bool[cells];
            }
            else
            {
                Array.Clear(paintedCells, 0, cells);
            }

            paintableCount = 0;
            for (int y = 0; y < grid.y; y++)
            {
                for (int x = 0; x < grid.x; x++)
                {
                    if (CellCenter(x, y, grid).sqrMagnitude <= 1f)
                    {
                        paintableCount++;
                    }
                }
            }

            if (cakeView != null)
            {
                cakeView.SetCreamPaint(null, 0f);
            }
        }

        private Vector2Int CoverGrid =>
            art != null ? new Vector2Int(Mathf.Max(1, art.coverGrid.x), Mathf.Max(1, art.coverGrid.y)) : Vector2Int.one;

        private static Vector2 CellCenter(int x, int y, Vector2Int grid) =>
            new Vector2(-1f + (x + 0.5f) * 2f / grid.x, -1f + (y + 0.5f) * 2f / grid.y);

        // ------------------------------------------------------------------ Torbayla sık

        // Parmak moved kadar (dokunma alanının biriminde) yol aldı: en yakın büyüyebilecek yuvadaki gül (boş yuvada seçili
        // kremayla yeni, yarım gülde kendi tadıyla) moved / roseGrowDistance kadar büyür. Parmak dururken çağrılmaz.
        private void Pipe(Vector2 point, float moved)
        {
            if (art == null || moved <= 0f)
            {
                return;
            }

            int slot = FindGrowSlot(point);
            if (slot == NoSlot)
            {
                return;
            }

            string creamId = state.RoseAt(slot);
            bool isNew = creamId == null;
            float size = state.RoseSize(slot) + moved / Mathf.Max(1f, art.roseGrowDistance);
            if (!state.SetRose(slot, isNew ? selectedCream.id : creamId, size))
            {
                return;
            }

            lastGrowTime = Time.unscaledTime;
            Render();
            if (isNew)
            {
                // Temizle düğmesi açılır.
                NotifyChanged();
            }
        }

        // Parmağa en yakın, pipeSnapRadius içindeki, tam boya gelmemiş yuva; yoksa NoSlot.
        private int FindGrowSlot(Vector2 point)
        {
            Vector2[] slots = art.roseSlots;
            if (slots == null)
            {
                return NoSlot;
            }

            int best = NoSlot;
            float bestDistance = art.pipeSnapRadius * art.pipeSnapRadius;
            for (int i = 0; i < slots.Length; i++)
            {
                if (state.RoseSize(i) >= 1f)
                {
                    continue;
                }

                float distance = (ToEllipse(slots[i]) - point).sqrMagnitude;
                if (distance <= bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // roseMinSize altında kalan güller silinir. Silindiyse true.
        private bool RemoveSmallRoses()
        {
            bool removed = false;
            int count = art != null && art.roseSlots != null ? art.roseSlots.Length : 0;
            for (int i = 0; i < count; i++)
            {
                if (state.RoseAt(i) != null && state.RoseSize(i) < art.roseMinSize)
                {
                    removed |= state.SetRose(i, null);
                }
            }

            return removed;
        }

        // ------------------------------------------------------------------ Süsleri sürükleme (G28-C)

        // Izgaradaki karttan: pasta doluysa sürükleme başlamaz, aşçı "Pasta doldu!" der.
        private void HandleGridDragStarted(DecorateArtSettings.DecorationArt decoration, PointerEventData eventData)
        {
            if (!active || decoration == null || dragSource != DragSource.None || (paintArea != null && paintArea.IsPressed))
            {
                return;
            }

            if (art != null && state.IsFull(art.maxDecorations))
            {
                CakeFull?.Invoke();
                return;
            }

            string decorationId = decoration.DecorationId;
            if (!ShowGhost(decorationId))
            {
                return;
            }

            dragSource = DragSource.Grid;
            dragDecorationId = decorationId;
            dragIndex = CakeDecorState.NewDecoration;
            dragPointerId = eventData.pointerId;

            // Izgaradan gelen süs baştan parmağın üstündedir.
            grabOffset = LiftOffset;
            liftBlend = 1f;
            TryGetDragLocal(eventData.position, eventData.pressEventCamera, out dragStartLocal);
            MoveDrag(eventData.position, eventData.pressEventCamera);
        }

        private void HandleGridDragged(PointerEventData eventData)
        {
            if (dragSource == DragSource.Grid && eventData.pointerId == dragPointerId)
            {
                MoveDrag(eventData.position, eventData.pressEventCamera);
            }
        }

        private void HandleGridDragEnded(PointerEventData eventData)
        {
            if (dragSource != DragSource.Grid || eventData.pointerId != dragPointerId)
            {
                return;
            }

            MoveDrag(eventData.position, eventData.pressEventCamera);
            FinishDrag();
        }

        // Pastadaki süs tutuldu: süs pastada gizlenir, yerine aynı görünümdeki sürükleme görseli tutulduğu yerde belirir.
        private bool BeginCakeDrag(int index, Vector2 screenPoint, Camera camera)
        {
            if (index < 0 || index >= state.decorations.Count || state.decorations[index] == null)
            {
                return false;
            }

            DecorationPlacement placement = state.decorations[index];
            if (!ShowGhost(placement.decorationId) || !TryGetDragLocal(screenPoint, camera, out dragStartLocal))
            {
                HideGhost();
                return false;
            }

            dragSource = DragSource.Cake;
            dragDecorationId = placement.decorationId;
            dragIndex = index;

            RectTransform parent = GhostParent;
            Vector3 seatWorld = cakeView.SurfaceToWorld(placement.position);
            grabOffset = (Vector2)parent.InverseTransformPoint(seatWorld) - dragStartLocal;
            liftBlend = 0f;

            if (paintArea != null)
            {
                paintArea.SetCursor(null, Vector2.zero, Vector2.zero, 0f);
            }

            Render();
            MoveDrag(screenPoint, camera);
            return true;
        }

        private void MoveDrag(Vector2 screenPoint, Camera camera)
        {
            dragScreen = screenPoint;
            dragCamera = camera;
            if (dragGhost == null || !TryGetDragLocal(screenPoint, camera, out Vector2 local))
            {
                return;
            }

            // Pastadan tutulan süs, parmak yol aldıkça tutulduğu yerden parmağın üstüne çıkar (geri inmez).
            if (liftBlend < 1f && art != null)
            {
                float progress = Vector2.Distance(local, dragStartLocal) / Mathf.Max(1f, art.dragLiftBlend);
                liftBlend = Mathf.Max(liftBlend, Mathf.Clamp01(progress));
            }

            dragGhost.rectTransform.localPosition = local + Vector2.Lerp(grabOffset, LiftOffset, liftBlend);
        }

        // Bırakma: görselin oturma noktası (pivot) pastanın neresine geldiyse kural CakeDecorState.DropDecoration'dadır.
        // Koyma, taşıma ve silme ayrı birer geri alma adımıdır. Pastadaki süse yalnızca dokunulduysa (parmak kıpırdamadı)
        // hiçbir şey değişmez.
        private void FinishDrag()
        {
            DragSource source = dragSource;
            dragSource = DragSource.None;
            if (source == DragSource.None)
            {
                return;
            }

            if (source == DragSource.Cake)
            {
                ApplyToolLook();
                if (liftBlend <= 0f)
                {
                    HideGhost();
                    Render();
                    return;
                }
            }

            CakeDecorState before = state.Clone();
            DecorDropResult result = DecorDropResult.None;
            Vector2 seatScreen = RectTransformUtility.WorldToScreenPoint(dragCamera, dragGhost.rectTransform.position);
            if (art != null && cakeView != null && cakeView.TryGetSurfacePoint(seatScreen, dragCamera, out Vector2 surfacePoint))
            {
                result = state.DropDecoration(dragDecorationId, dragIndex, surfacePoint, cakeView.SurfaceArtPixels,
                    art.decorationSnapDistance, art.maxDecorations);
            }

            // Konan / taşınan süs pastada belirir; konamayan ya da silinen süs bırakıldığı yerde küçülüp solar.
            if (result == DecorDropResult.Removed || result == DecorDropResult.Outside || result == DecorDropResult.Full)
            {
                FadeOutGhost();
            }
            else
            {
                HideGhost();
            }

            history.Record(before, state);
            Render();
            NotifyChanged();
            if (result == DecorDropResult.Full)
            {
                CakeFull?.Invoke();
            }
        }

        // Sürükleme hiçbir şey değiştirmeden biter (süsleme bitti / yeni pasta); pastadan tutulan süs yerinde yeniden görünür.
        private void AbortDrag()
        {
            DragSource source = dragSource;
            dragSource = DragSource.None;
            if (source == DragSource.None)
            {
                return;
            }

            HideGhost();
            if (source == DragSource.Cake)
            {
                ApplyToolLook();
                Render();
            }
        }

        private bool ShowGhost(string decorationId)
        {
            StopFade();
            if (dragGhost == null || cakeView == null || GhostParent == null ||
                !cakeView.ApplyDecorationGhost(dragGhost, decorationId, kitchen, art != null ? art.dragScale : 1f))
            {
                return false;
            }

            dragGhost.rectTransform.SetAsLastSibling();
            KitchenUIUtil.SetActive(dragGhost, true);
            return true;
        }

        private void HideGhost()
        {
            StopFade();
            KitchenUIUtil.SetActive(dragGhost, false);
        }

        private void FadeOutGhost()
        {
            StopFade();
            if (dragGhost == null || art == null || art.removeDuration <= 0f || !isActiveAndEnabled)
            {
                HideGhost();
                return;
            }

            fadeRoutine = StartCoroutine(FadeGhost(art.removeDuration));
        }

        // Görsel küçülerek ve solarak kaybolur (gerçek zamanla).
        private IEnumerator FadeGhost(float duration)
        {
            RectTransform tf = dragGhost.rectTransform;
            Vector3 startScale = tf.localScale;
            Color color = dragGhost.color;
            float startAlpha = color.a;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = 1f - t / duration;
                tf.localScale = startScale * k;
                color.a = startAlpha * k;
                dragGhost.color = color;
                yield return null;
            }

            fadeRoutine = null;
            KitchenUIUtil.SetActive(dragGhost, false);
        }

        private void StopFade()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }
        }

        private RectTransform GhostParent => dragGhost != null ? dragGhost.rectTransform.parent as RectTransform : null;

        private Vector2 LiftOffset => new Vector2(0f, art != null ? art.dragLift : 0f);

        private bool TryGetDragLocal(Vector2 screenPoint, Camera camera, out Vector2 local)
        {
            local = Vector2.zero;
            RectTransform parent = GhostParent;
            return parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, camera, out local);
        }

        // ------------------------------------------------------------------ Görünüm

        // Pastadan sürüklenen süs, sürüklenirken pastada çizilmez.
        private void Render()
        {
            if (cakeView != null)
            {
                cakeView.Render(ToBuild(), kitchen, state, dragSource == DragSource.Cake ? dragIndex : -1);
            }
        }

        private void NotifyChanged()
        {
            if (decorator != null)
            {
                // Aynı süsten birden fazla konabildiği için ızgarada seçili kart yoktur.
                decorator.ShowSelection(selectedCream != null ? selectedCream.id : null, null);
                decorator.SetHistoryAvailable(active && history.Count > 0, active && !state.IsEmpty);
            }

            Changed?.Invoke();
        }
    }
}
