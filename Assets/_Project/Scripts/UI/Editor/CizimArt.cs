using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: mutfak builder'larının çizim (Art/Cizim) yardımcıları (G26).
    /// Kural: bir Image'ın sprite'ı yalnızca boşsa ya da yer tutucuysa (Art/Salon/Placeholders) çizimle değiştirilir, rengi
    /// beyaz olur. Elle takılmış sprite'a dokunulmaz. Çizim zaten takılıysa hiçbir şey değişmez (ikinci çalıştırma "zaten güncel").
    /// Çizimi takılamayan görselin yer tutucu parçaları da kapatılmaz.
    /// </summary>
    internal static class CizimArt
    {
        public const string Mutfak = "Assets/_Project/Art/Cizim/Mutfak/";
        public const string Ui = "Assets/_Project/Art/Cizim/Giris/ui/";

        // G28 süsleme ekranı (yandan görünüm) çizimleri.
        public const string Susle = "Assets/_Project/Art/Cizim/Susle/";

        // Giris/yerlesim.json ui_9slice notu: 4x çizilmiş parçalar için Image.pixelsPerUnitMultiplier.
        private const float UiPixelsPerUnitMultiplier = 2.67f;

        private static readonly Vector2 DesignSize = new Vector2(1920f, 1080f);

        // 02_tezgah_arkaplan'daki mermer üst kenarı (yerlesim.json y=639) tasarım merkezine göre.
        public static readonly Vector2 CounterFocus = new Vector2(0f, -99f);

        private static readonly (string recipeId, string file)[] CakeFiles =
        {
            ("cake_chocolate", "pastalar/pasta_cikolata"),
            ("cake_strawberry", "pastalar/pasta_cilek")
        };

        private static readonly (string recipeId, string file)[] SliceFiles =
        {
            ("cake_chocolate", "pastalar/dilim_cikolata"),
            ("cake_strawberry", "pastalar/dilim_cilek")
        };

        public static Sprite Kitchen(string name) => Load(Mutfak + name + ".png");

        public static Sprite UiSprite(string name) => Load(Ui + name + ".png");

        public static Sprite SusleSprite(string name) => Load(Susle + name + ".png");

        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"[CizimArt] '{path}' bulunamadı; yer tutucu kalıyor.");
            }

            return sprite;
        }

        // ------------------------------------------------------------------ Image

        /// <summary>Çizimi basit (dilimlenmemiş) takar. Çizim takılıysa true.</summary>
        public static bool Ensure(Image image, Sprite art, ref bool changed, bool preserveAspect = true)
        {
            if (!TryAssign(image, art, ref changed, out bool assigned))
            {
                return false;
            }

            if (assigned)
            {
                image.type = Image.Type.Simple;
                image.preserveAspect = preserveAspect;
            }

            return true;
        }

        /// <summary>
        /// ui/ kitindeki 9-slice çizimi takar. Kutu kenarların toplamından küçükse çarpan büyütülür (köşeler orantılı küçülür).
        /// Çizim takılıysa true.
        /// </summary>
        public static bool EnsureSliced(Image image, Sprite art, Vector2 size, ref bool changed)
        {
            if (!TryAssign(image, art, ref changed, out bool assigned))
            {
                return false;
            }

            if (assigned)
            {
                Vector4 border = art.border;
                image.type = Image.Type.Sliced;
                image.preserveAspect = false;
                image.fillCenter = true;
                image.pixelsPerUnitMultiplier = Mathf.Max(UiPixelsPerUnitMultiplier,
                    Mathf.Max((border.x + border.z) / Mathf.Max(1f, size.x), (border.y + border.w) / Mathf.Max(1f, size.y)));
            }

            return true;
        }

        /// <summary>Kenarlıklı kutu (dış + Inner): çizim dışa takılır, Inner'ın yer tutucu görseli kapatılır (çocukları kalır).</summary>
        public static bool EnsureBox(Transform outer, Sprite art, bool sliced, Vector2 size, ref bool changed)
        {
            Image image = outer.GetComponent<Image>();
            bool ready = sliced ? EnsureSliced(image, art, size, ref changed) : Ensure(image, art, ref changed, false);
            if (ready)
            {
                DisablePlaceholder(UIBuilderKit.FindChild(outer, "Inner"), ref changed);
            }

            return ready;
        }

        /// <summary>Kutu butonu: EnsureBox + dokunma tonu dış görsele uygulanır.</summary>
        public static bool EnsureButton(Button button, Sprite art, Vector2 size, ref bool changed)
        {
            if (button == null || !EnsureBox(button.transform, art, true, size, ref changed))
            {
                return false;
            }

            Graphic target = button.GetComponent<Image>();
            UIBuilderKit.SetIfDifferent(ref changed, button.targetGraphic, target, v => button.targetGraphic = v);
            return true;
        }

        /// <summary>Yer tutucu görseli (Image bileşeni) kapatır; elle takılmış sprite varsa dokunmaz.</summary>
        public static void DisablePlaceholder(Transform tf, ref bool changed)
        {
            Image image = tf != null ? tf.GetComponent<Image>() : null;
            if (image != null && IsReplaceable(image.sprite))
            {
                UIBuilderKit.SetIfDifferent(ref changed, image.enabled, false, v => image.enabled = v);
            }
        }

        /// <summary>Adı verilen yer tutucu çocukları (nesneyi) kapatır; elle takılmış sprite varsa dokunmaz.</summary>
        public static void HidePlaceholders(Transform parent, ref bool changed, params string[] names)
        {
            foreach (string name in names)
            {
                Transform child = UIBuilderKit.FindChild(parent, name);
                Image image = child != null ? child.GetComponent<Image>() : null;
                if (image != null && IsReplaceable(image.sprite))
                {
                    UIBuilderKit.EnsureActive(child.gameObject, false, ref changed);
                }
            }
        }

        /// <summary>Tam ekran arka plan: çizim + BackgroundCoverFitter (focus: içerikle hizalı kalacak nokta).</summary>
        public static bool EnsureBackground(Image background, Sprite art, Vector2 focus, ref bool changed)
        {
            if (!Ensure(background, art, ref changed, false))
            {
                return false;
            }

            BackgroundCoverFitter fitter = background.GetComponent<BackgroundCoverFitter>();
            if (fitter == null)
            {
                UIBuilderKit.EnsureRect(background.rectTransform, Vector2.zero, DesignSize, ref changed);
                fitter = background.gameObject.AddComponent<BackgroundCoverFitter>();
                changed = true;
            }

            var so = new SerializedObject(fitter);
            UIBuilderShapes.EnsureVector2(so, "designSize", DesignSize, ref changed);
            UIBuilderShapes.EnsureVector2(so, "focus", focus, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>
        /// Görselde builder'ın eskiden taktığı çizim (from) duruyorsa yenisiyle (to) değiştirir; elle takılmış başka çizime
        /// dokunmaz. Değiştirildiyse ya da zaten yenisi takılıysa true.
        /// </summary>
        public static bool Swap(Image image, Sprite from, Sprite to, ref bool changed)
        {
            if (image == null || to == null)
            {
                return false;
            }

            if (image.sprite == to)
            {
                return true;
            }

            if (from == null || image.sprite != from)
            {
                return false;
            }

            image.sprite = to;
            image.color = Color.white;
            changed = true;
            return true;
        }

        /// <summary>Otomatik boyutlu metnin en büyük punto değeri.</summary>
        public static void EnsureFontSize(TMP_Text text, float size, ref bool changed)
        {
            if (!Mathf.Approximately(text.fontSizeMax, size))
            {
                text.fontSizeMin = Mathf.Min(text.fontSizeMin, size);
                text.fontSizeMax = size;
                changed = true;
            }
        }

        private static bool IsReplaceable(Sprite sprite) =>
            sprite == null || AssetDatabase.GetAssetPath(sprite).StartsWith(UIBuilderShapes.PlaceholderFolder + "/");

        private static bool TryAssign(Image image, Sprite art, ref bool changed, out bool assigned)
        {
            assigned = false;
            if (image == null || art == null)
            {
                return false;
            }

            if (image.sprite == art)
            {
                return true;
            }

            if (!IsReplaceable(image.sprite))
            {
                return false;
            }

            image.sprite = art;
            image.color = Color.white;
            assigned = true;
            changed = true;
            return true;
        }

        // ------------------------------------------------------------------ Veri

        /// <summary>CakeCabinetSettings.cakeSprites'taki boş kayıtları doldurur (dolu olanlara dokunmaz).</summary>
        public static void EnsureCakeSprites(CakeCabinetSettings settings)
        {
            if (FillEntries(ref settings.cakeSprites, CakeFiles))
            {
                EditorUtility.SetDirty(settings);
                Debug.Log("[CizimArt] CakeCabinetSettings.cakeSprites dolduruldu.", settings);
            }
        }

        /// <summary>CakeFinishSettings.sliceSprites'taki boş kayıtları doldurur (dolu olanlara dokunmaz).</summary>
        public static void EnsureSliceSprites(CakeFinishSettings settings)
        {
            if (FillEntries(ref settings.sliceSprites, SliceFiles))
            {
                EditorUtility.SetDirty(settings);
                Debug.Log("[CizimArt] CakeFinishSettings.sliceSprites dolduruldu.", settings);
            }
        }

        private static bool FillEntries(ref RecipeSpriteEntry[] entries, (string recipeId, string file)[] defaults)
        {
            var list = new List<RecipeSpriteEntry>(entries ?? new RecipeSpriteEntry[0]);
            bool changed = false;
            foreach ((string recipeId, string file) in defaults)
            {
                RecipeSpriteEntry entry = list.Find(e => e != null && e.recipeId == recipeId);
                if (entry != null && entry.sprite != null)
                {
                    continue;
                }

                Sprite sprite = Kitchen(file);
                if (sprite == null)
                {
                    continue;
                }

                if (entry == null)
                {
                    entry = new RecipeSpriteEntry { recipeId = recipeId };
                    list.Add(entry);
                }

                entry.sprite = sprite;
                changed = true;
            }

            if (changed)
            {
                entries = list.ToArray();
            }

            return changed;
        }
    }
}
