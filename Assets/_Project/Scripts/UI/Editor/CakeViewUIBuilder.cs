using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: Prefabs/UI/Kitchen/CakeView.prefab'ı yandan görünüme (G28) yerinde günceller.
    /// "Cutie Pie/UI/Süsle-Dilimle Oluştur" ve "Cutie Pie/UI/Sipariş Ekranını Kur" önce bunu çağırır.
    /// Kök: Box (kutu yer tutucu, kapalı kaydedilir) → BoxBack (G32 kutu arkası, kapalı) → Art (AspectRatioFitter,
    /// DecorateArtSettings.artSize oranı) → BoxFront (G32 kutu önü, kapalı). Art'ın içi:
    /// Stand → Base (gövde) → Cream (üst krema, kapalı kaydedilir) → CreamPaint (sürülen krema) → TopMarks (üst yüz çizgileri) → Roses (güller) → Surface → TopOverlay (süslerin de üstü) (üst elipsi çevreleyen dikdörtgen) > DecorationTemplate.
    /// Eski (üstten görünüm) prefab'daki Base, Cream ve Surface silinmeden Art'ın altına taşınır; fileID'ler korunur,
    /// OrderCard / CakeBuilder / CakeFinishPanel içindeki iç içe örnekler kopmaz. Değişiklik yoksa kaydedilmez.
    /// </summary>
    internal static class CakeViewUIBuilder
    {
        public const string PrefabPath = UIBuilderKit.KitchenPrefabFolder + "/CakeView.prefab";

        // Yeni prefab'ın kök boyu (örnekler kendi boyunu verir).
        private const float DefaultSize = 200f;

        /// <summary>Prefab'ı (ve DecorateArtSettings'i) yerinde günceller; prefab asset'ini döndürür.</summary>
        public static GameObject BuildPrefab()
        {
            CizimArtPostprocessor.EnsureUpToDate();
            OrderUISettings order = OrderUIBuilder.GetOrCreateOrderSettings();
            DecorateArtSettings art = DecorateUIBuilder.GetOrCreateArtSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();
            Sprite circle = UIBuilderKit.GetOrCreateCircleSprite();
            UIBuilderKit.EnsureFolder(UIBuilderKit.KitchenPrefabFolder);

            return UIBuilderKit.UpdatePrefabInPlace(PrefabPath, "CakeView", root => Ensure(root, order, art, rounded, circle));
        }

        private static bool Ensure(GameObject root, OrderUISettings order, DecorateArtSettings art, Sprite rounded, Sprite circle)
        {
            bool changed = false;
            var tf = (RectTransform)root.transform;
            if (tf.sizeDelta == Vector2.zero)
            {
                tf.sizeDelta = Vector2.one * DefaultSize;
                changed = true;
            }

            CakeView view = UIBuilderKit.EnsureComponent<CakeView>(root, ref changed);

            // Kutu: kökü kaplar, pastanın arkasında; kayıtta kapalı (Render seçilen kutuyu açar).
            bool boxExisted = UIBuilderKit.FindChild(tf, "Box") != null;
            Image box = UIBuilderShapes.EnsureStretchedImage(tf, "Box", 0f, rounded, order.missingPartColor, true, false, ref changed);
            if (!boxExisted)
            {
                box.gameObject.SetActive(false);
            }

            // G32: kutu çizimi (arka Art'ın arkasında, ön Art'ın önünde). Kayıtta kapalı ve kökü kaplar; Render kutu seçiliyse
            // açar ve kutu çerçevesine yerleştirir. Yerleşimine burada dokunulmaz (oyunda CakeView sürer).
            Image boxBack = EnsureBoxLayer(tf, "BoxBack", ref changed);
            Image boxFront = EnsureBoxLayer(tf, "BoxFront", ref changed);

            // Tuval: oranı AspectRatioFitter sürer; yalnızca ilk eklenişte yayılır, sonra yerleşimine dokunulmaz.
            RectTransform artRoot = UIBuilderKit.EnsureChild(tf, "Art", () => UIBuilderKit.CreateStretched(tf, "Art"), ref changed);
            AspectRatioFitter fitter = UIBuilderKit.EnsureComponent<AspectRatioFitter>(artRoot.gameObject, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, fitter.aspectMode, AspectRatioFitter.AspectMode.FitInParent,
                v => fitter.aspectMode = v);
            float ratio = art.artSize.y > 0f ? art.artSize.x / art.artSize.y : 1f;
            if (!Mathf.Approximately(fitter.aspectRatio, ratio))
            {
                fitter.aspectRatio = ratio;
                changed = true;
            }

            MoveUnder(tf, artRoot, "Base", ref changed);
            MoveUnder(tf, artRoot, "Cream", ref changed);
            MoveUnder(tf, artRoot, "Surface", ref changed);

            Image stand = EnsureLayer(artRoot, "Stand", art.stand, ref changed);
            CizimArt.Ensure(stand, art.stand, ref changed, false);

            // Eski daire yer tutucular editörde de yandan görünsün diye varsayılan çizimle değiştirilir (oyunda Render çizer).
            Image body = EnsureLayer(artRoot, "Base", art.defaultBody, ref changed);
            CizimArt.Swap(body, circle, art.defaultBody, ref changed);
            Image cream = EnsureLayer(artRoot, "Cream", art.defaultTop, ref changed);
            CizimArt.Swap(cream, circle, art.defaultTop, ref changed);

            // Krema seçilene kadar görünmesin: kapalı kaydedilir, Render seçilen kremayla açar.
            UIBuilderKit.EnsureActive(cream.gameObject, false, ref changed);

            // Sürülmekte olan krema (G28-B): kapak kremasının üstünde, kapalı kaydedilir.
            Image creamPaint = EnsureLayer(artRoot, "CreamPaint", art.defaultTop, ref changed);
            UIBuilderKit.EnsureActive(creamPaint.gameObject, false, ref changed);

            // Üst yüz katmanı (ör. dilim çizgileri) ve güller: süs yüzeyiyle aynı dikdörtgen (CakeView her çizimde ayardan
            // eşitler). Sıra: krema < üst yüz çizgileri < güller < süsler.
            RectTransform topMarks = EnsureSurfaceLayer(artRoot, "TopMarks", art, ref changed);
            RectTransform roses = EnsureSurfaceLayer(artRoot, "Roses", art, ref changed);

            RectTransform surface = UIBuilderKit.EnsureChild(artRoot, "Surface", () => UIBuilderKit.CreateStretched(artRoot, "Surface"),
                ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, surface.anchorMin, art.topSurfaceMin, v => surface.anchorMin = v);
            UIBuilderKit.SetIfDifferent(ref changed, surface.anchorMax, art.topSurfaceMax, v => surface.anchorMax = v);
            UIBuilderKit.SetIfDifferent(ref changed, surface.offsetMin, Vector2.zero, v => surface.offsetMin = v);
            UIBuilderKit.SetIfDifferent(ref changed, surface.offsetMax, Vector2.zero, v => surface.offsetMax = v);

            RectTransform decoTf = UIBuilderKit.EnsureChild(surface, "DecorationTemplate", () =>
            {
                RectTransform created = UIBuilderKit.CreateStretched(surface, "DecorationTemplate");
                Image image = created.gameObject.AddComponent<Image>();
                image.sprite = circle;
                image.type = Image.Type.Simple;
                image.raycastTarget = false;

                // Düzenlenebilir modda konulmuş süse dokunulur.
                created.gameObject.AddComponent<CakeDecorationHandle>();
                created.gameObject.SetActive(false);
                return created;
            }, ref changed);
            UIBuilderKit.EnsureComponent<CakeDecorationHandle>(decoTf.gameObject, ref changed);

            // En üst katman: süslerin ve güllerin de üstünde (ör. kesilecek yeri gösteren kesik çizgiler).
            RectTransform topOverlay = EnsureSurfaceLayer(artRoot, "TopOverlay", art, ref changed);

            // Kayıtta kutusuz hâl: fitter açık (oyunda kutulu çizimde CakeView kapatır).
            UIBuilderKit.SetIfDifferent(ref changed, fitter.enabled, true, v => fitter.enabled = v);

            UIBuilderShapes.EnsureSiblingOrder(tf, ref changed, "Box", "BoxBack", "Art", "BoxFront");
            UIBuilderShapes.EnsureSiblingOrder(artRoot, ref changed, "Stand", "Base", "Cream", "CreamPaint", "TopMarks", "Roses",
                "Surface", "TopOverlay");

            // Listede olmayan eski bir çocuk kalsa da en üst katman en sonda (en önde) çizilir.
            UIBuilderShapes.EnsureLast(artRoot, "TopOverlay", ref changed);

            var so = new SerializedObject(view);
            UIBuilderKit.EnsureReference(so, "settings", order, ref changed);
            UIBuilderKit.EnsureReference(so, "art", art, ref changed);
            UIBuilderKit.EnsureReference(so, "boxImage", box, ref changed);
            UIBuilderKit.EnsureReference(so, "boxBackImage", boxBack, ref changed);
            UIBuilderKit.EnsureReference(so, "boxFrontImage", boxFront, ref changed);
            UIBuilderKit.EnsureReference(so, "artRoot", artRoot, ref changed);
            UIBuilderKit.EnsureReference(so, "artFitter", fitter, ref changed);
            UIBuilderKit.EnsureReference(so, "standImage", stand, ref changed);
            UIBuilderKit.EnsureReference(so, "baseImage", body, ref changed);
            UIBuilderKit.EnsureReference(so, "creamImage", cream, ref changed);
            UIBuilderKit.EnsureReference(so, "creamPaintImage", creamPaint, ref changed);
            UIBuilderKit.EnsureReference(so, "roseLayer", roses, ref changed);
            UIBuilderKit.EnsureReference(so, "topMarks", topMarks, ref changed);
            UIBuilderKit.EnsureReference(so, "topOverlay", topOverlay, ref changed);
            UIBuilderKit.EnsureReference(so, "surface", surface, ref changed);
            UIBuilderKit.EnsureReference(so, "decorationTemplate", decoTf.GetComponent<Image>(), ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // Tuvali dolduran, tıklama almayan katman; yoksa verilen çizimle eklenir. Oranı Art verir.
        private static Image EnsureLayer(RectTransform artRoot, string name, Sprite sprite, ref bool changed)
        {
            Image image = UIBuilderShapes.EnsureStretchedImage(artRoot, name, 0f, sprite, Color.white, false, false, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, image.type, Image.Type.Simple, v => image.type = v);
            UIBuilderKit.SetIfDifferent(ref changed, image.preserveAspect, false, v => image.preserveAspect = v);
            UIBuilderKit.SetIfDifferent(ref changed, image.raycastTarget, false, v => image.raycastTarget = v);
            return image;
        }

        // Kutu çizim katmanı: kökü kaplar, tıklama almaz, ilk eklenişte kapalı (Render açar).
        private static Image EnsureBoxLayer(RectTransform root, string name, ref bool changed)
        {
            bool existed = UIBuilderKit.FindChild(root, name) != null;
            RectTransform tf = UIBuilderKit.EnsureChild(root, name, () =>
            {
                RectTransform created = UIBuilderKit.CreateStretched(root, name);
                Image image = created.gameObject.AddComponent<Image>();
                image.type = Image.Type.Simple;
                image.preserveAspect = false;
                image.raycastTarget = false;
                image.color = Color.white;
                return created;
            }, ref changed);

            Image layer = UIBuilderKit.EnsureComponent<Image>(tf.gameObject, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, layer.raycastTarget, false, v => layer.raycastTarget = v);
            if (!existed)
            {
                tf.gameObject.SetActive(false);
            }

            return layer;
        }

        // Süs yüzeyiyle aynı dikdörtgende boş katman (anchor'ları üst elipsi çevreler).
        private static RectTransform EnsureSurfaceLayer(RectTransform artRoot, string name, DecorateArtSettings art, ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureChild(artRoot, name, () => UIBuilderKit.CreateStretched(artRoot, name), ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchorMin, art.topSurfaceMin, v => tf.anchorMin = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchorMax, art.topSurfaceMax, v => tf.anchorMax = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.offsetMin, Vector2.zero, v => tf.offsetMin = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.offsetMax, Vector2.zero, v => tf.offsetMax = v);
            return tf;
        }

        // Eski prefab'da kökte duran katmanı (silmeden) tuvalin altına taşır.
        private static void MoveUnder(Transform from, Transform to, string name, ref bool changed)
        {
            Transform child = UIBuilderKit.FindChild(from, name);
            if (child == null || UIBuilderKit.FindChild(to, name) != null)
            {
                return;
            }

            child.SetParent(to, false);
            changed = true;
        }
    }
}
