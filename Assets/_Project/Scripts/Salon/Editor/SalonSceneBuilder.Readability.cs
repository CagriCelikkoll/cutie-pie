using System.IO;
using CutiePie.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CutiePie.Salon.Editor
{
    /// <summary>
    /// Yalnızca editörde (G46, Salon okunabilirliği): vitrin sayı rozeti, sayı, "Tükendi" etiketi, "pasta kalmadı" balonu ve
    /// SalonSettings değerlerini yerinde günceller. Nesne silmez ve yeniden kurmaz (fileID'ler korunur); sahneye dokunmaz.
    /// Kural: bir değer yalnızca bilinen eski bir değerdeyse değişir, elle ayarlanmışsa dokunulmaz.
    /// Değişiklik yoksa hiçbir şey kaydedilmez; menü tekrar çalıştırılabilir.
    /// Uyarı renkleri tek yerdedir (SalonSettings "Uyarı renkleri"); menü önce ayarları kaydeder, sonra prefab'lara oradan yazar.
    /// Balonun 1.3 kat büyümesi prefab'ta değil, çalışma anında SalonSettings.orderBubbleScale ile yapılır (Customer uygular).
    /// </summary>
    public static partial class SalonSceneBuilder
    {
        private const string RoundEndSettingsPath = DataFolder + "/RoundEndSettings.asset";

        // Yuvarlak uçlu çubuk (çarpı) için yer tutucu: beyaz daire, sol/sağ yarısı 9-slice kenarı → yalnızca ortası uzar.
        private const string CapsuleSpritePath = PlaceholderFolder + "/Capsule.png";
        private const int CapsuleTextureSize = 64;

        // G46 öncesi varsayılanlar.
        private static readonly Vector2 OldCountBadgeSize = new Vector2(1f, 0.36f);
        private const float OldCountFontSize = 3f;
        private static readonly Vector2 OldCountRectSize = new Vector2(1.2f, 0.5f);
        private const float OldCountTextY = -0.78f;
        private static readonly Vector2 OldSoldOutRectSize = new Vector2(1.2f, 0.5f);
        private static readonly Vector2 OldNoCakeBoxSize = new Vector2(1.65f, 1.1f);
        private static readonly Vector2 OldNoCakeLabelSize = new Vector2(1.45f, 0.36f);
        private const float OldCustomerBubbleOffsetY = 1.04f;
        private const string OldSoldOutFontPath = "Assets/_Project/Art/Fonts/Nunito-Regular SDF.asset";

        // Daha önce kullanılan renkler; yalnızca bunlardan biriyse yeni renge geçilir.
        private static readonly Color OldPinkRed = new Color(0.85f, 0.3f, 0.35f, 1f);
        private static readonly Color OldSoldOutBrownGray = new Color(0.6f, 0.46f, 0.39f, 1f);
        private static readonly Color OldNoCakeTextColor = new Color(0.42f, 0.27f, 0.33f, 1f);
        private static readonly Color OldLowStockRed = new Color(0.78f, 0.16f, 0.2f, 1f);

        [MenuItem(MenuRoot + "9 - Okunabilirlik Ölçülerini Uygula (G46)")]
        private static void ApplyReadabilityFromMenu()
        {
            // Önce ayarlar (prefab'lara yazılan renkler buradan okunur) ve kapsül çizimi (prefab düzenlenmeden önce içe aktarılsın).
            SalonSettings settings = GetOrCreateSettings();
            GetOrCreateCapsuleSprite();
            bool changed = EnsureReadabilitySettings(settings);
            changed |= EditPrefab(ShowcaseSlotPrefabPath, slot => EnsureShowcaseReadability(slot, settings));
            changed |= EditPrefab(CustomerPrefabPath, customer => EnsureNoCakeReadability(customer, settings));

            Debug.Log(changed
                ? "[SalonSceneBuilder] G46 okunabilirlik ölçüleri uygulandı (sahne değişmedi, kaydetmeye gerek yok)."
                : "[SalonSceneBuilder] G46 okunabilirlik ölçüleri zaten güncel.");
        }

        // ------------------------------------------------------------------ Vitrin yuvası

        /// <summary>
        /// Sayı rozeti büyür; sayı Nunito-Bold ve büyük puntoyla rozetin içine, "Tükendi" rozetin iç genişliğine sığar.
        /// "Tükendi" Nunito-Bold ve SalonSettings.warningAccentColor renginde, tam opak yazılır.
        /// </summary>
        private static bool EnsureShowcaseReadability(GameObject slot, SalonSettings settings)
        {
            bool changed = false;

            Transform badgeTf = slot.transform.Find(CountBadgeName);
            SpriteFitter badgeFitter = badgeTf != null ? badgeTf.GetComponent<SpriteFitter>() : null;
            if (badgeFitter != null && badgeFitter.BoxSize == OldCountBadgeSize)
            {
                badgeFitter.Configure(CountBadgeSize, new Vector2(0f, ShelfCountOffsetY), FitAlignment.Center);
                badgeFitter.SetSliced(badgeFitter.Renderer.sprite, badgeFitter.Renderer.color);
                changed = true;
            }

            TMP_FontAsset bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ShowcaseBoldFontPath);
            if (TryGetText(slot.transform, "Count", out TMP_Text count))
            {
                changed |= ReplaceTextBox(count, OldCountRectSize, ShelfCountRectSize);
                changed |= ReplaceTextY(count);
                if (!count.enableAutoSizing && Mathf.Approximately(count.fontSize, OldCountFontSize))
                {
                    count.fontSize = ShelfCountFontSize;
                    changed = true;
                }

                // Elle seçilmiş font korunur; yalnızca TMP varsayılanı (Nunito-Regular) kalın fonta geçer.
                if (bold != null && count.font == TMP_Settings.defaultFontAsset && count.font != bold)
                {
                    SetFont(count, bold);
                    changed = true;
                }
            }

            if (TryGetText(slot.transform, "SoldOut", out TMP_Text soldOut))
            {
                changed |= ReplaceTextBox(soldOut, OldSoldOutRectSize, SoldOutRectSize);
                changed |= ReplaceTextY(soldOut);

                // Bir önceki düzeltmenin normal ağırlığı geri alınır; boyut kuralı (otomatik punto, yazı kutusu) aynıdır.
                TMP_FontAsset oldRegular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OldSoldOutFontPath);
                if (bold != null && oldRegular != null && soldOut.font == oldRegular)
                {
                    SetFont(soldOut, bold);
                    changed = true;
                }

                changed |= ReplaceOldColor(soldOut, settings.warningAccentColor, OldPinkRed, OldSoldOutBrownGray);
            }

            return changed;
        }

        private static void SetFont(TMP_Text text, TMP_FontAsset font)
        {
            text.font = font;
            text.fontSharedMaterial = font.material;
        }

        private static bool SameColor(Color a, Color b) =>
            Mathf.Approximately(a.r, b.r) && Mathf.Approximately(a.g, b.g) && Mathf.Approximately(a.b, b.b) &&
            Mathf.Approximately(a.a, b.a);

        private static bool IsAnyColor(Color color, params Color[] candidates)
        {
            foreach (Color candidate in candidates)
            {
                if (SameColor(color, candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ReplaceOldColor(TMP_Text text, Color newColor, params Color[] oldColors)
        {
            if (SameColor(text.color, newColor) || !IsAnyColor(text.color, oldColors))
            {
                return false;
            }

            text.color = newColor;
            return true;
        }

        private static bool TryGetText(Transform parent, string name, out TMP_Text text)
        {
            Transform tf = parent.Find(name);
            text = tf != null ? tf.GetComponent<TMP_Text>() : null;
            return text != null;
        }

        private static bool ReplaceTextBox(TMP_Text text, Vector2 oldSize, Vector2 newSize)
        {
            if (text.rectTransform.sizeDelta != oldSize)
            {
                return false;
            }

            text.rectTransform.sizeDelta = newSize;
            return true;
        }

        // Yazı, rozet çiziminin görsel ortasına (rozet kutusunun biraz üstü) alınır.
        private static bool ReplaceTextY(TMP_Text text)
        {
            bool changed = false;
            Vector2 position = text.rectTransform.anchoredPosition;
            ReplaceOld(ref position.y, OldCountTextY, ShelfCountTextOffsetY, ref changed);
            text.rectTransform.anchoredPosition = position;
            return changed;
        }

        // ------------------------------------------------------------------ Pasta kalmadı balonu

        /// <summary>
        /// "Pasta kalmadı" kutusu ve yazısı daralır: balon 1.3 ölçekte sağ sütunda kapıdaki müşteriye binmesin.
        /// Çarpı incelir (≈ %65), uçları yuvarlanır ve yazıyla birlikte SalonSettings.warningAccentColor olur.
        /// Pastanın soluk görünmesi çalışma anındadır (OrderBubble, SalonSettings.noCakeIconAlpha).
        /// </summary>
        private static bool EnsureNoCakeReadability(GameObject customer, SalonSettings settings)
        {
            OrderBubble bubble = customer.GetComponentInChildren<OrderBubble>(true);
            Transform root = bubble != null ? bubble.transform.Find(NoCakeName) : null;
            if (root == null)
            {
                Debug.LogWarning("[SalonSceneBuilder] OrderBubble/NoCake bulunamadı; önce '8 - Çizim Görsellerini Uygula' menüsünü çalıştırın.");
                return false;
            }

            bool changed = false;
            Transform boxTf = root.Find("Box");
            SpriteFitter boxFitter = boxTf != null ? boxTf.GetComponent<SpriteFitter>() : null;
            if (boxFitter != null && boxFitter.BoxSize == OldNoCakeBoxSize)
            {
                boxFitter.Configure(NoCakeBoxSize, Vector2.zero, FitAlignment.Center);
                boxFitter.SetSliced(boxFitter.Renderer.sprite, boxFitter.Renderer.color);
                changed = true;
            }

            foreach (string name in new[] { "CrossA", "CrossB" })
            {
                changed |= EnsureCrossBar(root.Find(name), settings.warningAccentColor);
            }

            if (TryGetText(root, "Label", out TMP_Text label))
            {
                changed |= ReplaceTextBox(label, OldNoCakeLabelSize, NoCakeLabelSize);
                changed |= ReplaceOldColor(label, settings.warningAccentColor, OldNoCakeTextColor);
            }

            return changed;
        }

        // Kare yer tutucuyla çizilmiş eski çubuk kapsüle geçer; eski kırmızı renk yeni renge döner. Elle değiştirilmişse dokunulmaz.
        private static bool EnsureCrossBar(Transform tf, Color accent)
        {
            SpriteRenderer bar = tf != null ? tf.GetComponent<SpriteRenderer>() : null;
            if (bar == null)
            {
                return false;
            }

            bool changed = false;
            if (AssetDatabase.GetAssetPath(bar.sprite) == SquareSpritePath)
            {
                ApplyCapsuleBar(bar, NoCakeCrossSize);
                changed = true;
            }

            if (!SameColor(bar.color, accent) && SameColor(bar.color, OldPinkRed))
            {
                bar.color = accent;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Çubuğu yuvarlak uçlu kapsül olarak çizer: kapsül sprite'ı 1 birim yüksekliğinde ve sol/sağ yarısı 9-slice kenarıdır;
        /// nesne kalınlık kadar eşit ölçeklenir, boy yalnızca ortadaki parçayı uzatır. Böylece uçlar her boyda yuvarlak kalır.
        /// </summary>
        private static void ApplyCapsuleBar(SpriteRenderer bar, Vector2 size)
        {
            Sprite capsule = GetOrCreateCapsuleSprite();
            if (capsule == null || size.y <= Mathf.Epsilon)
            {
                return;
            }

            float thickness = size.y;
            bar.sprite = capsule;
            bar.drawMode = SpriteDrawMode.Sliced;
            bar.size = new Vector2(Mathf.Max(1f, size.x / thickness), 1f);
            bar.transform.localScale = new Vector3(thickness, thickness, 1f);
        }

        /// <summary>Beyaz, kenarı yumuşatılmış daire; sol ve sağ yarısı 9-slice kenarı (Full Rect mesh). Yoksa üretilir.</summary>
        private static Sprite GetOrCreateCapsuleSprite()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(CapsuleSpritePath);
            if (existing != null)
            {
                return existing;
            }

            EnsureFolder(PlaceholderFolder);

            int size = CapsuleTextureSize;
            float radius = size * 0.5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Kenarda bir piksellik yumuşak geçiş (tırtıksız yuvarlak uç).
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            File.WriteAllBytes(CapsuleSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(CapsuleSpritePath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(CapsuleSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.spriteBorder = new Vector4(radius, 0f, radius, 0f);

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.SaveAndReimport();

            Debug.Log($"[SalonSceneBuilder] {CapsuleSpritePath} oluşturuldu (commit'e .meta dosyasıyla birlikte ekleyin).");
            return AssetDatabase.LoadAssetAtPath<Sprite>(CapsuleSpritePath);
        }

        // ------------------------------------------------------------------ SalonSettings

        /// <summary>
        /// Balon yüksekliği yeni ölçeğe göre yükselir; vitrinin stok eşiği round sonu ayarlarından okunsun diye bağlanır;
        /// düşük stok rengi eski kırmızılardan yenisine geçer. Yeni alanlar (ör. warningAccentColor, noCakeIconAlpha) asset'te
        /// yoksa asset kaydedilir ki varsayılanlarıyla yazılsın. Değerler yalnızca kodla yazılır (Unity'nin hafızasıyla çakışmaz).
        /// </summary>
        private static bool EnsureReadabilitySettings(SalonSettings s)
        {
            bool changed = false;
            var defaults = ScriptableObject.CreateInstance<SalonSettings>();
            ReplaceOld(ref s.customerBubbleOffsetY, OldCustomerBubbleOffsetY, defaults.customerBubbleOffsetY, ref changed);
            if (!SameColor(s.showcaseLowStockColor, defaults.showcaseLowStockColor) &&
                IsAnyColor(s.showcaseLowStockColor, OldPinkRed, OldLowStockRed))
            {
                s.showcaseLowStockColor = defaults.showcaseLowStockColor;
                changed = true;
            }

            Object.DestroyImmediate(defaults);

            if (s.lowStockSource == null)
            {
                var roundEnd = AssetDatabase.LoadAssetAtPath<RoundEndSettings>(RoundEndSettingsPath);
                if (roundEnd != null)
                {
                    s.lowStockSource = roundEnd;
                    changed = true;
                }
                else
                {
                    Debug.LogWarning($"[SalonSceneBuilder] '{RoundEndSettingsPath}' bulunamadı; vitrinde düşük stok rengi çalışmaz.");
                }
            }

            // Uyarı renkleri başlığının alanları asset'te henüz yoksa kaydetmek onları yazar.
            string path = AssetDatabase.GetAssetPath(s);
            if (!changed && !string.IsNullOrEmpty(path) &&
                !File.ReadAllText(path).Contains(nameof(SalonSettings.warningAccentColor) + ":"))
            {
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
                Debug.Log("[SalonSceneBuilder] SalonSettings okunabilirlik değerleri güncellendi.", s);
            }

            return changed;
        }
    }
}
