using System;
using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranının işleyişi (G28-B): seçili krema, "Üstünü kapla", "Torbayla sık", geri al ve temizle.
    /// Kontroller CakeDecorator'da, çizim CakeView'da, dokunma CakeTopPaintArea'dadır; bu bileşen onları CakeDecorState
    /// üzerinde birleştirir. Süsle/Dilimle ekranı (CakeFinishPanel) kullanır; özel sipariş ekranı D adımında aynısını kullanır.
    /// - Krema satırına dokunmak yalnızca kremayı seçer (alet o kremayla çalışır).
    /// - Üstünü kapla: spatula parmağı takip eder; üst elipsin DecorateArtSettings.coverThreshold kadarı sürülünce üst o kremayla
    ///   kaplanır (sürülürken krema giderek belirir). Yarım kalan sürme aynı kremayla sonraki dokunuşta sürer.
    /// - Torbayla sık: torba basılıyken parmağı takip eder, bırakınca solar. Parmak bir gül yuvasının (roseSlots) yakınında
    ///   hareket ettikçe o yuvadaki gül azar azar büyür (roseGrowDistance yol = tam boy); parmak dururken büyüme durur, torba
    ///   gevşer. Yarım gül o boyda kalır, sonra üstünden geçince büyümeye devam eder (kendi tadıyla); parmak kalkınca
    ///   roseMinSize altındaki güller silinir. Tatlar karışabilir; boş ve yarım yuvalar kesik çizgili daireyle görünür.
    ///   Bir sürüklemede yapılan her şey tek "Geri al" adımıdır; gül boyları CakeDecorState'te saklanır.
    /// - Geri al: son işlem (bir kaplama, bir torba hareketi, bir süs) geri döner. Temizle: her şey gider (geri alınabilir).
    /// G28-B geçici: süs kartına dokunmak puana giren süsü pastanın ortasına koyar (tek süs); sürükleme C adımında gelir.
    /// </summary>
    public class CakeDecorateController : MonoBehaviour
    {
        [SerializeField] private DecorateArtSettings art;
        [SerializeField] private CakeDecorator decorator;
        [SerializeField] private CakeView cakeView;
        [SerializeField] private CakeTopPaintArea paintArea;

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

        // Torbayla sık: hareket başındaki hâl (tek geri alma kaydı), parmağın son yeri (dokunma alanının biriminde) ve gülün
        // son büyüdüğü an (torba ezilmesi buna göre gevşer).
        private CakeDecorState strokeBefore;
        private Vector2 pipeLocal;
        private bool hasPipePoint;
        private float lastGrowTime = float.NegativeInfinity;

        private const int NoSlot = -1;

        /// <summary>Hâl, krema seçimi ya da alet değişti (ekran aşçı balonunu ve Tamam'ı yeniler).</summary>
        public event Action Changed;

        public CakeDecorState State => state;

        public CakePartData SelectedCream => selectedCream;

        public DecorateTool Tool => decorator != null ? decorator.Tool : DecorateTool.Cover;

        /// <summary>Pastada en az bir süs var mı.</summary>
        public bool HasDecoration => state.decorations.Count > 0;

        private void Awake()
        {
            if (art == null || decorator == null || cakeView == null || paintArea == null)
            {
                Debug.LogError("[CakeDecorateController] Referanslar eksik; 'Cutie Pie/UI/Süsle-Dilimle Oluştur' menüsünü çalıştırın.", this);
            }

            if (decorator != null)
            {
                decorator.CreamClicked += HandleCreamClicked;
                decorator.DecorationClicked += HandleDecorationClicked;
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
                decorator.DecorationClicked -= HandleDecorationClicked;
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

        /// <summary>Boş pastayla (yalnızca gövde) süslemeyi başlatır; geçmiş ve seçim sıfırlanır, alet "Üstünü kapla" olur.</summary>
        public void Begin(KitchenSettings kitchenSettings, string cakeBaseId)
        {
            kitchen = kitchenSettings;
            baseId = cakeBaseId;
            active = true;
            state.Clear();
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

        /// <summary>Süsleme bitti (Tamam ya da çıkış): basılı hareket iptal, hayaletler ve sürülen krema gizlenir. Hâl korunur.</summary>
        public void End()
        {
            active = false;
            if (paintArea != null)
            {
                paintArea.Cancel();
            }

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
        public CakeBuild ToBuild()
        {
            var build = new CakeBuild { baseId = baseId, creamId = state.coverCreamId };
            foreach (DecorationPlacement placement in state.decorations)
            {
                CakePartData part = placement != null && kitchen != null ? kitchen.FindPart(placement.decorationId) : null;
                if (part != null && part.type == CakePartType.Decoration)
                {
                    build.decorations.Add(new DecorationPlacement { decorationId = part.id, position = placement.position });
                }
            }

            return build;
        }

        /// <summary>
        /// Fırın puanına giden süs: tarifteki süs konduysa o, değilse konan ilk puanlı süs; hiç yoksa null.
        /// </summary>
        public string ScoredToppingId(RecipeData recipe)
        {
            string first = null;
            foreach (DecorationPlacement placement in ToBuild().decorations)
            {
                if (recipe != null && recipe.perfectTopping != null && placement.decorationId == recipe.perfectTopping.id)
                {
                    return placement.decorationId;
                }

                first ??= placement.decorationId;
            }

            return first;
        }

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

        // G28-B geçici: puana giren süs pastanın ortasına konur (tek süs). Yalnızca görsel süsler C adımında (sürükleme) çalışır.
        private void HandleDecorationClicked(DecorateArtSettings.DecorationArt decoration)
        {
            if (!active || decoration == null || !decoration.IsScored)
            {
                return;
            }

            CakeDecorState before = state.Clone();
            state.decorations.Clear();
            state.decorations.Add(new DecorationPlacement { decorationId = decoration.DecorationId, position = TopCenter });
            history.Record(before, state);
            Render();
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

        // Parmak pastadayken geri alma / temizleme beklenir (yarım torba hareketi kaydı bozulmasın).
        private bool IsPainting => paintArea != null && paintArea.IsPressed;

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
            }
        }

        private void HandleMoved(Vector2 screenPoint, Camera camera)
        {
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
                Paint(point);
            }
        }

        // Hareket bitti: küçük kalan güller silinir; bu sürüklemede yapılan her şey tek geri alma kaydıdır.
        private void HandleReleased()
        {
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

            float needed = paintableCount * art.coverThreshold;
            float progress = needed > 0f ? paintedCount / needed : 1f;
            if (progress < 1f)
            {
                if (cakeView != null)
                {
                    cakeView.SetCreamPaint(selectedCream, progress);
                }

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

        // ------------------------------------------------------------------ Görünüm

        private void Render()
        {
            if (cakeView != null)
            {
                cakeView.Render(ToBuild(), kitchen, state);
            }
        }

        private void NotifyChanged()
        {
            if (decorator != null)
            {
                string decorationId = state.decorations.Count > 0 ? state.decorations[0].decorationId : null;
                decorator.ShowSelection(selectedCream != null ? selectedCream.id : null, decorationId);
                decorator.SetHistoryAvailable(active && history.Count > 0, active && !state.IsEmpty);
            }

            Changed?.Invoke();
        }
    }
}
