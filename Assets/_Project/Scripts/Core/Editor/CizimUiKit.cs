using System;
using System.IO;
using CutiePie.Core.Localization;
using CutiePie.Core.Shop;
using CutiePie.UI;
using CutiePie.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor
{
    /// <summary>
    /// Yalnızca editörde: çizim paketinin (Art/Cizim/Giris/ui) parçalarıyla arayüz kuran builder'ların ortak yardımcıları
    /// (ShopSceneBuilder, KitchenTopBarBuilder). Görünüm değerleri Data/Shop/ShopScreenStyle'dan, konum ve boyutlar
    /// Art/Cizim/Giris/yerlesim.json'dan (1920x1080, sol üstten) gelir. Hepsi tekrar çalıştırılabilir: objeler adla bulunur,
    /// yoksa oluşturulur; aynı girdiyle ikinci çalıştırma sahnede fark üretmez.
    /// </summary>
    internal static class CizimUiKit
    {
        public const int UiLayer = 5;

        // ------------------------------------------------------------------ yerlesim.json

        [Serializable]
        internal class Layout
        {
            public float[] referans;
            public Box[] katmanlar;
            public Box[] bulutlar;
            public Box[] metin_alanlari;
            public Box[] ui_yerlesim;
        }

        [Serializable]
        internal class Box
        {
            public string ad;
            public string dosya;
            public string anahtar;
            public string arkaplan;
            public string ikon;
            public string renk;
            public float x;
            public float y;
            public float w;
            public float h;
            public float boyut;
        }

        /// <summary>Stil + yerlesim.json + çizim klasörü. Hata mesajlarında builder'ın adı (owner) kullanılır.</summary>
        internal sealed class Context
        {
            public readonly string Owner;
            public readonly ShopScreenStyle Style;
            public readonly Layout Layout;
            public readonly string ArtFolder;
            public readonly Vector2 DesignSize;

            public Context(string owner, ShopScreenStyle style)
            {
                Owner = owner;
                if (style == null || style.layout == null || style.font == null)
                {
                    throw new InvalidOperationException($"[{owner}] ShopScreenStyle yok ya da layout/font atanmamış.");
                }

                Style = style;
                Layout = JsonUtility.FromJson<Layout>(style.layout.text);
                ArtFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(style.layout))?.Replace('\\', '/');
                DesignSize = new Vector2(Layout.referans[0], Layout.referans[1]);
            }

            public Sprite Sprite(string file)
            {
                string path = $"{ArtFolder}/{file}";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                {
                    throw new InvalidOperationException($"[{Owner}] '{path}' bulunamadı.");
                }

                return sprite;
            }

            public Box Layer(string file) => Find(Layout.katmanlar, b => b.dosya == file, file);
            public Box Text(string key) => Find(Layout.metin_alanlari, b => b.anahtar == key, key);
            public Box Ui(string name) => Find(Layout.ui_yerlesim, b => b.ad == name, name);

            private Box Find(Box[] boxes, Predicate<Box> match, string what) =>
                (boxes != null ? Array.Find(boxes, match) : null) ??
                throw new InvalidOperationException($"[{Owner}] yerlesim.json'da '{what}' yok.");

            public Color ParseColor(string html) =>
                ColorUtility.TryParseHtmlString(html, out Color color)
                    ? color
                    : throw new InvalidOperationException($"[{Owner}] Geçersiz renk: '{html}'.");
        }

        // ------------------------------------------------------------------ Hazır parçalar

        /// <summary>Altın göstergesi: panel + ikon + sayı (CurrencyDisplay.amountLabel bağlanır). Kutu Place ile sol üste bağlanır.</summary>
        public static void BuildGold(Context ctx, GameObject gold, Box rect, string background, string iconFile)
        {
            Image panel = gold.GetOrAdd<Image>();
            SetSliced(ctx, panel, ctx.Sprite(background), new Vector2(rect.w, rect.h));
            panel.raycastTarget = false;
            Place(panel.rectTransform, rect);

            var group = gold.GetOrAdd<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(ctx.Style.goldPadding);
            group.padding = new RectOffset(padding, padding, 0, Mathf.RoundToInt(ShadowHeight(panel)));
            group.spacing = ctx.Style.goldSpacing;
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;

            Image icon = EnsureChild(gold.transform, "Icon").GetOrAdd<Image>();
            SetSimple(icon, ctx.Sprite(iconFile), true);
            SetPreferredSize(icon.gameObject, NativeSize(ctx, icon.sprite));

            TextMeshProUGUI amount = EnsureChild(gold.transform, "Amount").GetOrAdd<TextMeshProUGUI>();
            StyleText(ctx, amount, ctx.Style.goldFontSize, ctx.Style.goldTextColor, TextAlignmentOptions.Left, false);
            amount.text = "0";

            var display = gold.GetOrAdd<CurrencyDisplay>();
            var so = new SerializedObject(display);
            so.FindProperty("amountLabel").objectReferenceValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Yuvarlak buton: daire çizimi + ortada ikon (yazısız; eski "Label" silinir). Kalıcı onClick korunur.</summary>
        public static void BuildRoundButton(Context ctx, Transform parent, Button button, Box box, string background,
            string iconFile)
        {
            button.transform.SetParent(parent, false);
            Transform oldLabel = button.transform.Find("Label");
            if (oldLabel != null)
            {
                Object.DestroyImmediate(oldLabel.gameObject);
            }

            var image = button.GetComponent<Image>();
            SetSimple(image, ctx.Sprite(background), true);
            image.raycastTarget = true;
            Place(image.rectTransform, box);

            // Daire çiziminin altındaki gölge payı: ikon dairenin yüzünün ortasına oturur.
            Rect spriteRect = image.sprite.rect;
            float drawScale = Mathf.Min(box.w / spriteRect.width, box.h / spriteRect.height);
            float shadow = (spriteRect.height - spriteRect.width) * drawScale;

            Image icon = EnsureChild(button.transform, "Icon").GetOrAdd<Image>();
            SetSimple(icon, ctx.Sprite(iconFile), true);
            var rt = icon.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, shadow * 0.5f);
            rt.sizeDelta = NativeSize(ctx, icon.sprite);
        }

        /// <summary>9-slice buton + yazı (yazı çizimin gölgesinin üstündeki yüzde, ShopScreenStyle'daki dikey hizayla ortalanır).</summary>
        public static TextMeshProUGUI BuildTextButton(Context ctx, Transform parent, Button button, Box box, string key)
        {
            button.transform.SetParent(parent, false);
            Image image = PrepareSlicedButton(ctx, button, box);
            TextMeshProUGUI label = EnsureChild(button.transform, "Label").GetOrAdd<TextMeshProUGUI>();
            FitToFace(label.rectTransform, image, ctx.Style.buttonFaceTopInset);
            StyleText(ctx, label, box.boyut, ctx.ParseColor(box.renk), ButtonAlignment(ctx, HorizontalAlignmentOptions.Center), true);
            SetKey(label, key);
            return label;
        }

        /// <summary>
        /// Basma efekti ve sabit dokunma alanı (G43). Efekt düğmeyi pivotundan küçülttüğü için Place'in köşe pivotu, düğme
        /// ekranda yerinden oynamadan ortaya alınır. Düğmenin yerleşimi (Place / AnchorRight) bittikten sonra çağrılır.
        /// </summary>
        public static void AddPressFeedback(Button button)
        {
            var rt = (RectTransform)button.transform;
            var center = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += Vector2.Scale(center - rt.pivot, rt.sizeDelta);
            rt.pivot = center;
            UIBuilderKit.EnsurePressFeedback(button.gameObject);
            rt.Find(ButtonPressFeedback.HitAreaName).SetAsFirstSibling(); // ikon, yazı ve rozetin arkasında
        }

        public static Image PrepareSlicedButton(Context ctx, Button button, Box box)
        {
            var image = button.GetComponent<Image>();
            SetSliced(ctx, image, ctx.Sprite(box.arkaplan), new Vector2(box.w, box.h));
            image.raycastTarget = true;
            Place(image.rectTransform, box);
            return image;
        }

        /// <summary>Buton yazısı: yatay hiza + ShopScreenStyle'daki dikey hiza.</summary>
        public static TextAlignmentOptions ButtonAlignment(Context ctx, HorizontalAlignmentOptions horizontal) =>
            (TextAlignmentOptions)((int)horizontal | (int)ctx.Style.buttonLabelVerticalAlignment);

        /// <summary>Place ile sol üste bağlı kutuyu, tasarım alanında aynı yerde kalacak şekilde sağ üst köşeye bağlar.</summary>
        public static void AnchorRight(Context ctx, RectTransform rt)
        {
            Vector2 position = rt.anchoredPosition;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(position.x - ctx.DesignSize.x, position.y);
        }

        // ------------------------------------------------------------------ Temel yardımcılar

        public static GameObject EnsureChild(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null)
            {
                return found.gameObject;
            }

            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            go.transform.SetParent(parent, false);
            return go;
        }

        public static T GetOrAdd<T>(this GameObject go) where T : Component =>
            go.GetComponent<T>() != null ? go.GetComponent<T>() : go.AddComponent<T>();

        /// <summary>json kutusu (sol üstten, y aşağı) → üst kutunun sol üst köşesine bağlı RectTransform.</summary>
        public static void Place(RectTransform rt, Box box)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(box.x, -box.y);
            rt.sizeDelta = new Vector2(box.w, box.h);
            rt.localScale = Vector3.one;
        }

        public static RectTransform Stretch(GameObject go)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void SetSimple(Image image, Sprite sprite, bool preserveAspect)
        {
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = preserveAspect;
            image.color = Color.white;
            image.raycastTarget = false;
        }

        /// <summary>ui/ kitindeki 9-slice çizim: kutu kenarların toplamından küçükse çarpan büyütülür (köşeler orantılı küçülür).</summary>
        public static void SetSliced(Context ctx, Image image, Sprite sprite, Vector2 size)
        {
            Vector4 border = sprite.border;
            float multiplier = Mathf.Max(ctx.Style.artPixelsPerUnitMultiplier,
                (border.x + border.z) / Mathf.Max(size.x, 1f), (border.y + border.w) / Mathf.Max(size.y, 1f));
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = multiplier;
            image.preserveAspect = false;
            image.color = Color.white;
        }

        /// <summary>Çizimin altındaki gölge payı (alt kenar − üst kenar), tasarım birimi.</summary>
        public static float ShadowHeight(Image image)
        {
            Vector4 border = image.sprite.border; // x: sol, y: alt, z: sağ, w: üst
            return Mathf.Max(0f, border.y - border.w) / image.pixelsPerUnitMultiplier;
        }

        /// <summary>
        /// Yazı/satır, 9-slice çizimin yüzüne (yuvarlak kenarlar ve alttaki gölge hariç) yayılır. topInset: çizimin üst kenarındaki
        /// dış çizgi + saydam pay (butonlarda ShopScreenStyle.buttonFaceTopInset); yazı açık renkli yüzün ortasına oturur.
        /// </summary>
        public static void FitToFace(RectTransform rt, Image image, float topInset = 0f)
        {
            Vector4 border = image.sprite.border;
            float side = border.x / image.pixelsPerUnitMultiplier;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(side, ShadowHeight(image));
            rt.offsetMax = new Vector2(-side, -topInset);
            rt.localScale = Vector3.one;
        }

        public static Vector2 NativeSize(Context ctx, Sprite sprite) => sprite.rect.size / ctx.Style.artPixelsPerUnitMultiplier;

        public static void SetPreferredSize(GameObject go, Vector2 size)
        {
            var element = go.GetOrAdd<LayoutElement>();
            element.minWidth = element.preferredWidth = size.x;
            element.minHeight = element.preferredHeight = size.y;
        }

        public static void StyleText(Context ctx, TextMeshProUGUI text, float size, Color color, TextAlignmentOptions align,
            bool autoSize)
        {
            text.font = ctx.Style.font;
            text.fontStyle = ctx.Style.bold ? FontStyles.Bold : FontStyles.Normal;
            text.characterSpacing = ctx.Style.characterSpacing;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.enableAutoSizing = autoSize;
            text.fontSize = size;
            text.fontSizeMax = size;
            text.fontSizeMin = size * ctx.Style.autoSizeMinRatio;
        }

        public static void SetKey(TMP_Text text, string key)
        {
            var localized = text.gameObject.GetOrAdd<LocalizedText>();
            var so = new SerializedObject(localized);
            so.FindProperty("key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            text.text = string.Empty;
        }

        public static string Html(Color color) => "#" + ColorUtility.ToHtmlStringRGBA(color);
    }
}
