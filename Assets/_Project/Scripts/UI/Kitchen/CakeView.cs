using System;
using System.Collections.Generic;
using CutiePie.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Bir CakeBuild'i yandan görünümde çizen tek bileşen (Prefabs/UI/Kitchen/CakeView.prefab, G28).
    /// Fiş kartındaki küçük hedef pasta, sipariş yapım ekranı ve Süsle/Dilimle ekranı aynı prefab'ı kullanır.
    /// Katmanlar (alttan üste): kutu (kök boyunda, yer tutucu) → kutu arkası → Art: stand → gövde (taban) → üst krema → süs yüzeyi
    /// → süsler → kutu önü.
    /// G32: kutunun çizimi varsa (DecorateArtSettings.boxes) stand gizlenir, kutu çerçevesi (boxSize oranı) köke sığar ve Art
    /// bu çerçevenin içinde boxCakeOffset'e göre durur; pasta kutuya sığmak için küçülür. Çizimi olmayan kutu eskisi gibi
    /// pastanın arkasında renkli yer tutucudur; kutusuz pasta Art'ın kendi AspectRatioFitter'ıyla eski boyundadır.
    /// Art, DecorateArtSettings.artSize oranını koruyarak kökün içine sığar (AspectRatioFitter); bütün çizimler bu tuvalde
    /// üst üste durur, böylece kök kare de olsa dikdörtgen de olsa yerler kaymaz.
    /// Süs yüzeyi (Surface) pastanın üst elipsini çevreleyen dikdörtgendir ve CakeBuild sözleşmesinin referans dikdörtgenidir:
    /// (0,0) sol alt, (1,1) sağ üst, konum süsün yüzeye oturduğu noktadır. Süs boyu tuvale oranlıdır (anchor ile), arkadaki süs
    /// (y büyük) önce çizilir.
    /// Çizimler DecorateArtSettings'ten gelir; eşlemesi olmayan parça varsayılan çizimle, parçanın rengiyle boyanarak çizilir.
    /// Seçilmemiş krema çizilmez (gövdenin kendi üstü görünür); seçilmemiş taban soluk varsayılan gövdeyle, kutu hiç çizilmez.
    /// Düzenlenebilir modda (SetInteractive) konulmuş süse dokunulunca DecorationTapped yayınlanır;
    /// TryGetCakePosition ekran noktasını pasta koordinatına çevirir (süs bırakma).
    /// </summary>
    public class CakeView : MonoBehaviour
    {
        [SerializeField] private OrderUISettings settings;

        [Tooltip("Yandan görünüm çizimleri ve tat eşlemesi (Data/Tezgah/DecorateArtSettings.asset).")]
        [SerializeField] private DecorateArtSettings art;

        [Tooltip("Çizimi olmayan kutunun yer tutucusu (kök boyunda, pastanın arkasında).")]
        [SerializeField] private Image boxImage;

        [Tooltip("Kutunun arkası (kutu_<renk>_arka); Art'tan önce çizilir. G32.")]
        [SerializeField] private Image boxBackImage;

        [Tooltip("Kutunun ön paneli (kutu_<renk>_on); Art'tan sonra, her şeyin önünde çizilir. G32.")]
        [SerializeField] private Image boxFrontImage;

        [Tooltip("Pasta tuvali (Art). Kutulu çizimde kutu çerçevesinin içine yerleştirilir.")]
        [SerializeField] private RectTransform artRoot;

        [Tooltip("Art'ın AspectRatioFitter'ı: kutusuz çizimde tuvali köke sığdırır, kutulu çizimde kapatılır.")]
        [SerializeField] private AspectRatioFitter artFitter;

        [Tooltip("Pasta standı (Art altında; Art tuvali AspectRatioFitter ile artSize oranında tutulur).")]
        [SerializeField] private Image standImage;

        [Tooltip("Pasta gövdesi (taban).")]
        [SerializeField] private Image baseImage;

        [Tooltip("\"Üstünü kapla\" katmanı (krema).")]
        [SerializeField] private Image creamImage;

        [Tooltip("Sürülmekte olan kremanın katmanı (kaplama ilerledikçe belirginleşir; eski kremanın üstünde).")]
        [SerializeField] private Image creamPaintImage;

        [Tooltip("Güllerin ve gül yuvası hayaletlerinin katmanı (süs yüzeyiyle aynı dikdörtgen, süslerin arkasında).")]
        [SerializeField] private RectTransform roseLayer;

        [Tooltip("Kremanın üstünde, güllerin ve süslerin altında boş katman (süs yüzeyiyle aynı dikdörtgen). " +
                 "Ekranlar üst yüze çizilecek şeyleri (ör. dilim çizgileri) buraya koyar.")]
        [SerializeField] private RectTransform topMarks;

        [Tooltip("Süslerin ve güllerin de üstünde boş katman (süs yüzeyiyle aynı dikdörtgen). Hiçbir süsün kapatmaması gereken " +
                 "işaretler (ör. kesilecek yeri gösteren kesik çizgiler) buraya konur.")]
        [SerializeField] private RectTransform topOverlay;

        [Tooltip("Süslerin konduğu yüzey: üst elipsi çevreleyen dikdörtgen (CakeBuild pasta koordinatının referans dikdörtgeni).")]
        [SerializeField] private RectTransform surface;

        [Tooltip("Süs görseli şablonu (kapalı durur, kopyalanır).")]
        [SerializeField] private Image decorationTemplate;

        private readonly List<Image> decorations = new List<Image>();
        private readonly List<CakeDecorationHandle> handles = new List<CakeDecorationHandle>();
        private readonly List<int> drawOrder = new List<int>();
        private readonly List<Image> roses = new List<Image>();
        private readonly List<int> roseOrder = new List<int>();
        private bool interactive;
        private int shownDecorations;
        private bool showRoseGhosts;
        private CakeDecorState lastDecor;
        private KitchenSettings lastKitchen;

        // Pasta şu an kutu çiziminin içinde mi (kök boyu değişince çerçeve yeniden hesaplanır).
        private bool boxed;

        /// <summary>
        /// Düzenlenebilir modda konulmuş bir süse dokunuldu; değer CakeBuild.decorations içindeki sırasıdır.
        /// </summary>
        public event Action<int> DecorationTapped;

        // Prefab'daki yer tutucu şekiller (çizimi olmayan kutu/süs bunlarla çizilir).
        private PartLook boxLook;
        private PartLook decorationLook;
        private bool defaultsCaptured;

        /// <summary>Süs yüzeyi; ekran noktasını pasta koordinatına çevirmek için kullanılır.</summary>
        public RectTransform Surface => surface;

        /// <summary>Çizim eşlemesi (sürüklenen süsün görünümü için).</summary>
        public DecorateArtSettings Art => art;

        /// <summary>Üst yüz katmanı: üst elipsi çevreleyen dikdörtgen, kremanın üstünde, güllerin ve süslerin altında.</summary>
        public RectTransform TopMarks => topMarks;

        /// <summary>En üst katman: üst elipsi çevreleyen dikdörtgen, güllerin ve süslerin de üstünde.</summary>
        public RectTransform TopOverlay => topOverlay;

        private void Awake() => CaptureDefaults();

        private void OnDestroy()
        {
            foreach (CakeDecorationHandle handle in handles)
            {
                if (handle != null)
                {
                    handle.Tapped -= HandleDecorationTapped;
                }
            }
        }

        /// <summary>Düzenlenebilir modda konulmuş süslere dokunulabilir (DecorationTapped); değilse süsler tıklama almaz.</summary>
        public void SetInteractive(bool value)
        {
            interactive = value;
            foreach (Image image in decorations)
            {
                if (image != null)
                {
                    image.raycastTarget = value;
                }
            }
        }

        /// <summary>
        /// Ekran noktasını pasta koordinatına çevirir (CakeBuild sözleşmesi): yüzeyin yerel noktası
        /// (ScreenPointToLocalPointInRectangle) → Rect.PointToNormalized. Nokta üst elipsin içindeyse ya da en fazla
        /// DecorateArtSettings.dropMargin kadar dışındaysa kabul edilir (dışındaysa elipsin kenarına çekilir); değilse false.
        /// camera: Screen Space Overlay Canvas'ta null.
        /// </summary>
        public bool TryGetCakePosition(Vector2 screenPoint, Camera camera, out Vector2 position)
        {
            position = Vector2.zero;
            if (surface == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, screenPoint, camera, out Vector2 local))
            {
                return false;
            }

            Rect rect = surface.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return false;
            }

            // Elips merkezine göre -1..1; uzunluk 1 elipsin kenarıdır.
            Vector2 normalized = Rect.PointToNormalized(rect, local);
            var offset = new Vector2((local.x - rect.center.x) / (rect.width * 0.5f), (local.y - rect.center.y) / (rect.height * 0.5f));
            float distance = offset.magnitude;
            float margin = art != null ? art.dropMargin : 0f;
            if (distance > 1f + margin)
            {
                return false;
            }

            if (distance > 1f)
            {
                offset /= distance;
                normalized = new Vector2(0.5f + offset.x * 0.5f, 0.5f + offset.y * 0.5f);
            }

            position = new Vector2(Mathf.Clamp01(normalized.x), Mathf.Clamp01(normalized.y));
            return true;
        }

        /// <summary>
        /// Ekran noktasının süs yüzeyindeki yeri, sınırlamadan (0–1 yüzeyin içi; dışı da döner). Spatula ve torba için.
        /// </summary>
        public bool TryGetSurfacePoint(Vector2 screenPoint, Camera camera, out Vector2 normalized)
        {
            normalized = Vector2.zero;
            if (surface == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, screenPoint, camera, out Vector2 local))
            {
                return false;
            }

            Rect rect = surface.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return false;
            }

            normalized = new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
            return true;
        }

        /// <summary>
        /// Sürülmekte olan kremayı gösterir: kapak kremasının üstünde, alpha 0–1 (kaplama ilerlemesi). cream null ya da
        /// alpha 0 ise gizlenir.
        /// </summary>
        public void SetCreamPaint(CakePartData cream, float alpha)
        {
            if (creamPaintImage == null)
            {
                return;
            }

            Sprite sprite = CreamTopSprite(cream, out Color color);
            bool show = cream != null && sprite != null && alpha > 0f;
            KitchenUIUtil.SetActive(creamPaintImage, show);
            if (show)
            {
                color.a *= Mathf.Clamp01(alpha);
                SetArt(creamPaintImage, sprite, color);
            }
        }

        /// <summary>Boş gül yuvalarında kesik çizgili daireleri gösterir ("Torbayla sık" seçiliyken).</summary>
        public void SetRoseGhosts(bool show)
        {
            if (showRoseGhosts == show)
            {
                return;
            }

            showRoseGhosts = show;
            RenderRoses(lastDecor, lastKitchen);
        }

        /// <summary>Verilen görsele süs parçasının görünümünü uygular (ör. sürüklenen süs); pastadaki süslerle aynı görünür.</summary>
        public void ApplyDecorationLook(Image image, CakePartData part)
        {
            CaptureDefaults();
            if (part != null)
            {
                ApplyPart(image, art != null ? art.DecorationCakeSprite(part) : part.sprite, decorationLook, part.color);
            }
        }

        /// <summary>
        /// Süsün pastadaki boyu, yüzeyin yerel biriminde (sürüklenen görseli aynı boyda göstermek için).
        /// Çizimi yoksa yüzey genişliğinin OrderUISettings.decorationSizeRatio'su kadar kare.
        /// </summary>
        public Vector2 GetDecorationLocalSize(CakePartData part)
        {
            if (surface == null)
            {
                return Vector2.zero;
            }

            Vector2 fraction = DecorationFraction(art != null ? art.FindDecoration(part != null ? part.id : null) : null,
                art != null ? art.DecorationCakeSprite(part) : null);
            Rect rect = surface.rect;
            return new Vector2(fraction.x * rect.width, fraction.y * rect.height);
        }

        /// <summary>
        /// Pastayı çizer. build null ise boş pasta çizilir; kitchen null ise parçalar bulunamaz (varsayılan çizim kalır).
        /// decor verilirse kenardaki güller de çizilir (yalnızca ekranda yaşayan süsleme hâli); null ise gül yoktur.
        /// G28-C: decor verilirse süsler de ondan çizilir (yalnızca görsel süsler dahil; CakeBuild'de yalnızca puanlılar var);
        /// hiddenDecoration o listedeki bir süsün sırasıysa o süs çizilmez (sürüklenirken).
        /// </summary>
        public void Render(CakeBuild build, KitchenSettings kitchen, CakeDecorState decor = null, int hiddenDecoration = -1)
        {
            CaptureDefaults();
            ApplySurfaceLayout();
            build ??= EmptyBuild;
            lastDecor = decor;
            lastKitchen = kitchen;

            RenderBox(build.boxId, kitchen);

            RenderBody(Find(kitchen, build.baseId));
            RenderCream(Find(kitchen, build.creamId));
            RenderRoses(decor, kitchen);
            RenderDecorations(decor != null ? decor.decorations : build.decorations, kitchen, hiddenDecoration);
        }

        /// <summary>Üst yüzeyin pasta tuvali pikseli cinsinden boyu (süs bırakma payı bu birimdedir).</summary>
        public Vector2 SurfaceArtPixels => SurfaceArtSize();

        /// <summary>
        /// Ekran noktasının altındaki en öndeki süsün sırası (Render'a verilen süs listesinde). Süs çiziminin kutusu sayılır;
        /// gizli (sürüklenen) süs sayılmaz. Yoksa false.
        /// </summary>
        public bool TryHitDecoration(Vector2 screenPoint, Camera camera, out int index)
        {
            index = -1;
            for (int i = shownDecorations - 1; i >= 0; i--)
            {
                Image image = decorations[i];
                if (image != null && image.gameObject.activeSelf &&
                    RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform, screenPoint, camera))
                {
                    index = handles[i].DecorationIndex;
                    return index >= 0;
                }
            }

            return false;
        }

        /// <summary>Süs yüzeyine oranlı noktanın (0,0 sol alt) dünya konumu.</summary>
        public Vector3 SurfaceToWorld(Vector2 normalized)
        {
            if (surface == null)
            {
                return transform.position;
            }

            return surface.TransformPoint(Rect.NormalizedToPoint(surface.rect, normalized));
        }

        /// <summary>
        /// Sürüklenen süs görselini pastadaki süsle aynı görünüme ve (scale ile çarpılmış) ekran boyuna getirir; pivot süsün
        /// yüzeye oturduğu noktadır, böylece görselin konumu bırakılacak noktadır. Süs bulunamazsa false.
        /// </summary>
        public bool ApplyDecorationGhost(Image ghost, string decorationId, KitchenSettings kitchen, float scale)
        {
            CaptureDefaults();
            DecorateArtSettings.DecorationArt entry = art != null ? art.FindDecoration(decorationId) : null;
            CakePartData part = Find(kitchen, decorationId);
            if (ghost == null || surface == null || (entry == null && part == null))
            {
                return false;
            }

            Sprite sprite = DecorationSprite(entry, part);
            RectTransform tf = ghost.rectTransform;
            var parent = tf.parent as RectTransform;
            Vector3 surfaceScale = surface.lossyScale;
            Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
            Vector2 fraction = DecorationFraction(entry, sprite);
            Rect rect = surface.rect;
            var size = new Vector2(
                fraction.x * rect.width * SafeRatio(surfaceScale.x, parentScale.x),
                fraction.y * rect.height * SafeRatio(surfaceScale.y, parentScale.y));

            tf.anchorMin = tf.anchorMax = new Vector2(0.5f, 0.5f);
            tf.pivot = new Vector2(0.5f, entry != null ? entry.pivotY : 0.5f);
            tf.sizeDelta = size * Mathf.Max(0f, scale);
            tf.localRotation = Quaternion.identity;
            tf.localScale = Vector3.one;
            ApplyPart(ghost, sprite, decorationLook, part != null ? part.color : Color.white);
            if (sprite != null)
            {
                ghost.preserveAspect = false;
            }

            ghost.raycastTarget = false;
            return true;
        }

        private static float SafeRatio(float a, float b) => Mathf.Approximately(b, 0f) ? 1f : a / b;

        // Pastadaki süs resmi: eşlemedeki (onCake, yoksa icon), yoksa Core parçasının resmi.
        private static Sprite DecorationSprite(DecorateArtSettings.DecorationArt entry, CakePartData part)
        {
            Sprite sprite = entry != null ? entry.CakeSprite : null;
            if (sprite == null && part != null)
            {
                sprite = part.sprite;
            }

            return sprite;
        }

        // ------------------------------------------------------------------ Kutu (G32)

        // Kök boyu değişirse kutu çerçevesi yeni orana göre yeniden yerleşir (kutusuz hâli AspectRatioFitter sürer).
        private void OnRectTransformDimensionsChange()
        {
            if (boxed)
            {
                ApplyBoxedLayout();
            }
        }

        // Kutu çizimi varsa: stand gizli, kutu arkası ve önü açık, Art kutunun içinde. Çizimi yoksa: seçili kutu renkli yer
        // tutucuyla, stand açık, Art eski yerinde. Kutu seçilmemişse yalnızca stand.
        private void RenderBox(string boxId, KitchenSettings kitchen)
        {
            DecorateArtSettings.BoxArt boxArt = art != null ? art.FindBox(boxId) : null;
            boxed = boxArt != null && boxArt.HasArt && boxBackImage != null && boxFrontImage != null && artRoot != null;

            CakePartData box = Find(kitchen, boxId);
            bool placeholder = !boxed && box != null;
            KitchenUIUtil.SetActive(boxImage, placeholder);
            if (placeholder)
            {
                Color boxColor = box.color;
                boxColor.a *= settings != null ? settings.boxAlpha : 1f;
                ApplyPart(boxImage, null, boxLook, boxColor);
            }

            KitchenUIUtil.SetActive(boxBackImage, boxed);
            KitchenUIUtil.SetActive(boxFrontImage, boxed);
            KitchenUIUtil.SetActive(standImage, !boxed);
            if (!boxed && standImage != null && art != null && art.stand != null)
            {
                SetArt(standImage, art.stand, Color.white);
            }

            if (boxed)
            {
                SetArt(boxBackImage, boxArt.back, Color.white);
                SetArt(boxFrontImage, boxArt.front, Color.white);
                ApplyBoxedLayout();
            }
            else
            {
                ApplyUnboxedLayout();
            }
        }

        // Kutu çerçevesi (boxSize oranı) köke sığar ve ortalanır; kutu arkası ve önü çerçeveyi, Art çerçevenin içindeki pasta
        // dikdörtgenini (CakeRectInBox) kaplar. Hepsi anchor'la, kökle birlikte ölçeklenir.
        private void ApplyBoxedLayout()
        {
            if (art == null || artRoot == null)
            {
                return;
            }

            if (artFitter != null && artFitter.enabled)
            {
                artFitter.enabled = false;
            }

            Rect rootRect = ((RectTransform)transform).rect;
            float rootAspect = rootRect.height > 0f ? rootRect.width / rootRect.height : 1f;
            float boxAspect = art.boxSize.y > 0f ? art.boxSize.x / art.boxSize.y : 1f;
            var frameSize = rootAspect > boxAspect
                ? new Vector2(boxAspect / rootAspect, 1f)
                : new Vector2(1f, rootAspect / boxAspect);
            Vector2 frameMin = (Vector2.one - frameSize) * 0.5f;

            SetAnchors(boxBackImage != null ? boxBackImage.rectTransform : null, frameMin, frameMin + frameSize);
            SetAnchors(boxFrontImage != null ? boxFrontImage.rectTransform : null, frameMin, frameMin + frameSize);

            Rect cake = art.CakeRectInBox;
            SetAnchors(artRoot, frameMin + Vector2.Scale(cake.min, frameSize), frameMin + Vector2.Scale(cake.max, frameSize));
        }

        // Kutusuz: Art yeniden AspectRatioFitter'la köke sığar (eski boy ve yer).
        private void ApplyUnboxedLayout()
        {
            if (artRoot == null || artFitter == null || artFitter.enabled)
            {
                return;
            }

            SetAnchors(artRoot, Vector2.zero, Vector2.one);
            artFitter.enabled = true;
        }

        private static void SetAnchors(RectTransform tf, Vector2 min, Vector2 max)
        {
            if (tf == null)
            {
                return;
            }

            tf.anchorMin = min;
            tf.anchorMax = max;
            tf.offsetMin = tf.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------ Katmanlar

        // Yüzey dikdörtgeni ayardan her çizimde uygulanır; asset değişince prefab'ı yeniden kurmak gerekmez.
        private void ApplySurfaceLayout()
        {
            if (art == null || surface == null)
            {
                return;
            }

            surface.anchorMin = art.topSurfaceMin;
            surface.anchorMax = art.topSurfaceMax;
            surface.offsetMin = surface.offsetMax = Vector2.zero;

            FitToSurface(roseLayer);
            FitToSurface(topMarks);
            FitToSurface(topOverlay);

            // En üst katman her zaman tuvalin son çocuğu: sonradan eklenen bir şey kesik çizgileri örtmesin.
            if (topOverlay != null && topOverlay.parent != null &&
                topOverlay.GetSiblingIndex() != topOverlay.parent.childCount - 1)
            {
                topOverlay.SetAsLastSibling();
            }
        }

        private void FitToSurface(RectTransform tf)
        {
            if (tf != null)
            {
                tf.anchorMin = art.topSurfaceMin;
                tf.anchorMax = art.topSurfaceMax;
                tf.offsetMin = tf.offsetMax = Vector2.zero;
            }
        }

        // Gövde: eşlemedeki çizim; eşleme yoksa varsayılan gövde parçanın rengiyle. Taban seçilmemişse soluk gri siluet
        // (DecorateArtSettings.emptyBodyColor), böylece seçilmemiş taban vanilyalı/kremalı kek gibi görünmez.
        private void RenderBody(CakePartData basePart)
        {
            if (baseImage == null)
            {
                return;
            }

            DecorateArtSettings.BaseArt entry = art != null && basePart != null ? art.FindBase(basePart.id) : null;
            if (entry != null && entry.body != null)
            {
                SetArt(baseImage, entry.body, Color.white);
                return;
            }

            Color missing = art != null ? art.emptyBodyColor : settings != null ? settings.missingPartColor : Color.white;
            SetArt(baseImage, art != null ? art.defaultBody : null, basePart != null ? basePart.color : missing);
        }

        // Üst krema: seçilmemişse çizilmez; eşleme yoksa varsayılan üst katman kremanın rengiyle.
        private void RenderCream(CakePartData cream)
        {
            if (creamImage == null)
            {
                return;
            }

            Sprite sprite = CreamTopSprite(cream, out Color color);
            bool show = cream != null && sprite != null;
            KitchenUIUtil.SetActive(creamImage, show);
            if (show)
            {
                SetArt(creamImage, sprite, color);
            }
        }

        // Kremanın üst katmanı: eşlemedeki çizim beyazla; yoksa varsayılan üst katman kremanın rengiyle.
        private Sprite CreamTopSprite(CakePartData cream, out Color color)
        {
            color = Color.white;
            if (cream == null)
            {
                return null;
            }

            DecorateArtSettings.CreamArt entry = art != null ? art.FindCream(cream.id) : null;
            if (entry != null && entry.top != null)
            {
                return entry.top;
            }

            color = cream.color;
            return art != null ? art.defaultTop : null;
        }

        // ------------------------------------------------------------------ Güller

        // Dolu yuvada kremanın gülü, kendi boyunda (CakeDecorState.RoseSize; tabanı yüzeye oturur, oradan büyür). Hayaletler
        // açıksa boş ya da yarım yuvada kesik çizgili daire (yuvanın ortasında). Arkadaki (y büyük) önce çizilir.
        private void RenderRoses(CakeDecorState decor, KitchenSettings kitchen)
        {
            int shown = 0;
            Vector2[] slots = art != null ? art.roseSlots : null;
            if (roseLayer != null && slots != null)
            {
                roseOrder.Clear();
                for (int i = 0; i < slots.Length; i++)
                {
                    roseOrder.Add(i);
                }

                roseOrder.Sort((a, b) => slots[b].y.CompareTo(slots[a].y));
                foreach (int slot in roseOrder)
                {
                    string creamId = decor != null ? decor.RoseAt(slot) : null;
                    float size = decor != null ? decor.RoseSize(slot) : 0f;
                    if (showRoseGhosts && size < 1f && art.roseGhost != null)
                    {
                        ShowRose(shown++, art.roseGhost, Color.white, slots[slot], GhostPivot, 1f);
                    }

                    if (creamId == null || size <= 0f)
                    {
                        continue;
                    }

                    Sprite sprite = RoseSprite(creamId, kitchen, out Color color);
                    if (sprite != null)
                    {
                        ShowRose(shown++, sprite, color, slots[slot], art.rosePivot, size);
                    }
                }
            }

            for (int i = shown; i < roses.Count; i++)
            {
                KitchenUIUtil.SetActive(roses[i], false);
            }
        }

        private void ShowRose(int index, Sprite sprite, Color color, Vector2 slot, Vector2 pivot, float scale)
        {
            Image image = GetRose(index);
            RectTransform tf = image.rectTransform;
            tf.pivot = pivot;
            PlaceDecoration(tf, slot, RoseFraction(sprite), pivot);
            tf.localScale = Vector3.one * Mathf.Clamp01(scale);
            tf.SetAsLastSibling();
            SetArt(image, sprite, color);
            KitchenUIUtil.SetActive(image, true);
        }

        // Gül yuvası hayaleti (kesik çizgili daire) yuvanın ortasına oturur.
        private static readonly Vector2 GhostPivot = new Vector2(0.5f, 0.5f);

        // Kremanın gülü; çizimi olmayan krema için hayalet daire kremanın rengiyle.
        private Sprite RoseSprite(string creamId, KitchenSettings kitchen, out Color color)
        {
            color = Color.white;
            Sprite sprite = art != null ? art.RoseSprite(creamId) : null;
            if (sprite != null || art == null)
            {
                return sprite;
            }

            CakePartData part = Find(kitchen, creamId);
            color = part != null ? part.color : Color.white;
            return art.roseGhost;
        }

        // Gülün yüzeye oranlı boyu: çizimin piksel boyu × roseScale, tuvale oranlanıp yüzeye çevrilir.
        private Vector2 RoseFraction(Sprite sprite)
        {
            Vector2 pixels = sprite.rect.size * art.roseScale;
            Vector2 surfaceArt = SurfaceArtSize();
            return new Vector2(pixels.x / surfaceArt.x, pixels.y / surfaceArt.y);
        }

        private Image GetRose(int index)
        {
            while (roses.Count <= index)
            {
                roses.Add(CreateRoseImage($"Rose_{roses.Count + 1}"));
            }

            return roses[index];
        }

        private Image CreateRoseImage(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(roseLayer, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        // Tuvali dolduran katman: oran Art kutusundan gelir, preserveAspect gerekmez.
        private static void SetArt(Image image, Sprite sprite, Color color)
        {
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.color = sprite != null ? color : Color.clear;
        }

        // ------------------------------------------------------------------ Süsler

        // Süs eşlemesi (DecorateArtSettings) ya da Core parçası olan her süs çizilir; ikisi de yoksa atlanır.
        private void RenderDecorations(List<DecorationPlacement> list, KitchenSettings kitchen, int hiddenDecoration)
        {
            int shown = 0;
            drawOrder.Clear();
            if (list != null && surface != null && decorationTemplate != null)
            {
                for (int index = 0; index < list.Count; index++)
                {
                    DecorationPlacement placement = list[index];
                    if (placement != null && index != hiddenDecoration &&
                        (FindArt(placement.decorationId) != null || Find(kitchen, placement.decorationId) != null))
                    {
                        drawOrder.Add(index);
                    }
                }

                // Arkadaki (y büyük) süs önce çizilir; önündeki onu örter. Aynı yükseklikte önce konan önce çizilir.
                drawOrder.Sort((a, b) =>
                {
                    int byDepth = list[b].position.y.CompareTo(list[a].position.y);
                    return byDepth != 0 ? byDepth : a.CompareTo(b);
                });

                foreach (int index in drawOrder)
                {
                    DecorationPlacement placement = list[index];
                    DecorateArtSettings.DecorationArt entry = FindArt(placement.decorationId);
                    CakePartData part = Find(kitchen, placement.decorationId);

                    Image image = GetDecoration(shown);
                    handles[shown].DecorationIndex = index;
                    image.raycastTarget = interactive;
                    shown++;

                    // Süs tabanından (pivotY) yüzeye oturur.
                    Sprite sprite = DecorationSprite(entry, part);
                    PlaceDecoration(image.rectTransform, placement.position, DecorationFraction(entry, sprite),
                        entry != null ? entry.pivotY : 0.5f);
                    image.rectTransform.SetAsLastSibling();

                    ApplyPart(image, sprite, decorationLook, part != null ? part.color : Color.white);
                    if (sprite != null)
                    {
                        // Oran anchor kutusundan gelir (tuvalle aynı oranda).
                        image.preserveAspect = false;
                    }

                    KitchenUIUtil.SetActive(image, true);
                }
            }

            shownDecorations = shown;
            for (int i = shown; i < decorations.Count; i++)
            {
                KitchenUIUtil.SetActive(decorations[i], false);
            }
        }

        private DecorateArtSettings.DecorationArt FindArt(string decorationId) =>
            art != null ? art.FindDecoration(decorationId) : null;

        // Süsün yüzeye oranlı boyu. Çizimi varsa piksel boyu × ölçek, tuvale oranlanıp yüzeye çevrilir (tuval oranı sabit
        // olduğundan ekranda çizimin kendi oranı korunur); yoksa yüzey genişliğinin decorationSizeRatio'su kadar kare.
        private Vector2 DecorationFraction(DecorateArtSettings.DecorationArt entry, Sprite sprite)
        {
            Vector2 surfaceArt = SurfaceArtSize();
            if (sprite != null && surfaceArt.x > 0f && surfaceArt.y > 0f)
            {
                float scale = entry != null ? entry.scaleOnCake : DefaultScaleOnCake;
                Vector2 pixels = sprite.rect.size * scale;
                return new Vector2(pixels.x / surfaceArt.x, pixels.y / surfaceArt.y);
            }

            float ratio = settings != null ? settings.decorationSizeRatio : DefaultDecorationRatio;
            float aspect = surfaceArt.y > 0f ? surfaceArt.x / surfaceArt.y : 1f;
            return new Vector2(ratio, ratio * aspect);
        }

        // Yüzeyin tuval pikseli cinsinden boyu.
        private Vector2 SurfaceArtSize()
        {
            if (art == null)
            {
                return Vector2.one;
            }

            Vector2 span = art.topSurfaceMax - art.topSurfaceMin;
            return new Vector2(span.x * art.artSize.x, span.y * art.artSize.y);
        }

        // Anchor kutusu: oturma noktası pivotY yüksekliğinde; offset sıfır, yüzeyle birlikte ölçeklenir.
        private static void PlaceDecoration(RectTransform tf, Vector2 position, Vector2 fraction, float pivotY) =>
            PlaceDecoration(tf, position, fraction, new Vector2(0.5f, pivotY));

        // pivot: çizimde yüzeye oturan nokta (çizime oranlı, 0,0 sol alt).
        private static void PlaceDecoration(RectTransform tf, Vector2 position, Vector2 fraction, Vector2 pivot)
        {
            var point = new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y));
            Vector2 min = point - Vector2.Scale(fraction, pivot);
            tf.anchorMin = min;
            tf.anchorMax = min + fraction;
            tf.offsetMin = tf.offsetMax = Vector2.zero;
        }

        private Image GetDecoration(int index)
        {
            while (decorations.Count <= index)
            {
                Image copy = Instantiate(decorationTemplate, surface, false);
                copy.name = $"Decoration_{decorations.Count + 1}";
                CakeDecorationHandle handle = copy.GetComponent<CakeDecorationHandle>();
                if (handle == null)
                {
                    handle = copy.gameObject.AddComponent<CakeDecorationHandle>();
                }

                handle.Tapped += HandleDecorationTapped;
                decorations.Add(copy);
                handles.Add(handle);
            }

            return decorations[index];
        }

        private void HandleDecorationTapped(CakeDecorationHandle handle)
        {
            if (interactive && handle != null && handle.DecorationIndex >= 0)
            {
                DecorationTapped?.Invoke(handle.DecorationIndex);
            }
        }

        // ------------------------------------------------------------------ Parça görseli

        // Gerçek görsel varsa beyazla (renk katmadan) çizilir; yoksa yer tutucu şekil parçanın rengini alır.
        private static void ApplyPart(Image image, Sprite sprite, PartLook look, Color placeholderColor)
        {
            if (image == null)
            {
                return;
            }

            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                image.color = Color.white;
            }
            else
            {
                image.sprite = look.Sprite;
                image.type = look.Type;
                image.preserveAspect = false;
                image.color = placeholderColor;
            }
        }

        private static CakePartData Find(KitchenSettings kitchen, string partId) =>
            kitchen != null ? kitchen.FindPart(partId) : null;

        private void CaptureDefaults()
        {
            if (defaultsCaptured)
            {
                return;
            }

            defaultsCaptured = true;
            boxLook = PartLook.From(boxImage);
            decorationLook = PartLook.From(decorationTemplate);

            if (decorationTemplate != null)
            {
                decorationTemplate.gameObject.SetActive(false);
            }
        }

        // Ayar asset'leri atanmamışsa kullanılan değerler (yalnızca güvenlik; asıl değerler OrderUISettings / DecorateArtSettings'te).
        private const float DefaultDecorationRatio = 0.2f;
        private const float DefaultScaleOnCake = 0.45f;

        private static readonly CakeBuild EmptyBuild = new CakeBuild();

        /// <summary>Prefab'daki yer tutucu şekil: sprite ve çizim türü.</summary>
        private readonly struct PartLook
        {
            public readonly Sprite Sprite;
            public readonly Image.Type Type;

            private PartLook(Sprite sprite, Image.Type type)
            {
                Sprite = sprite;
                Type = type;
            }

            public static PartLook From(Image image) =>
                image != null ? new PartLook(image.sprite, image.type) : new PartLook(null, Image.Type.Simple);
        }
    }
}
