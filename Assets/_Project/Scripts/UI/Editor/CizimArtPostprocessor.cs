using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: Art/Cizim altındaki PNG'lere ortak içe aktarma ayarlarını uygular (tek Sprite, mipmap kapalı,
    /// Alpha Is Transparency, Max 4096, yüksek kalite sıkıştırma, Full Rect). PNG'lere dokunmaz, yalnızca .meta ayarlanır.
    /// - Yeni görsel (.meta yok): ayarlar ilk içe aktarmada uygulanır.
    /// - .meta'sı Unity varsayılanıyla oluşmuş görsel: EnsureUpToDate (menü ve mutfak builder'ları çağırır) bir kez uygular;
    ///   uygulandığı importer.userData damgasından anlaşılır, sonradan elle yapılan ayarlar korunur.
    /// Giris/ui/*.png'nin 9-slice kenarları Giris/yerlesim.json'daki "ui_9slice" değerlerinden gelir (Sol, Üst, Sağ, Alt).
    /// </summary>
    public class CizimArtPostprocessor : AssetPostprocessor
    {
        private const string ArtRoot = "Assets/_Project/Art/Cizim/";
        private const string UiFolder = ArtRoot + "Giris/ui/";
        private const string LayoutPath = ArtRoot + "Giris/yerlesim.json";
        private const string SliceSection = "\"ui_9slice\"";
        private const string Stamp = "cizim:1";
        private const int MaxTextureSize = 4096;
        private const float PixelsPerUnit = 100f;

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (IsCizimArt(assetPath) && importer.importSettingsMissing)
            {
                ApplySettings(importer, assetPath, LoadBorders());
            }
        }

        /// <summary>Ayarları henüz uygulanmamış (damgasız) görsellere uygular; sayısını döndürür.</summary>
        public static int EnsureUpToDate() => ApplyToAll(false);

        [MenuItem("Cutie Pie/Çizim/Görsel Ayarlarını Uygula (eksikler)")]
        private static void ApplyMissingFromMenu()
        {
            int count = ApplyToAll(false);
            Debug.Log(count > 0
                ? $"[CizimArtPostprocessor] {count} görsele ayar uygulandı."
                : "[CizimArtPostprocessor] Görsel ayarları zaten güncel.");
        }

        [MenuItem("Cutie Pie/Çizim/Görsel Ayarlarını Yeniden Uygula (hepsi)")]
        private static void ReapplyFromMenu() =>
            Debug.Log($"[CizimArtPostprocessor] {ApplyToAll(true)} görsele ayarlar yeniden uygulandı.");

        private static int ApplyToAll(bool force)
        {
            if (!AssetDatabase.IsValidFolder(ArtRoot.TrimEnd('/')))
            {
                return 0;
            }

            Dictionary<string, Vector4> borders = LoadBorders();
            int count = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot.TrimEnd('/') }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!IsCizimArt(path) || !(AssetImporter.GetAtPath(path) is TextureImporter importer) ||
                        (!force && importer.userData == Stamp))
                    {
                        continue;
                    }

                    ApplySettings(importer, path, borders);
                    importer.SaveAndReimport();
                    count++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            return count;
        }

        private static bool IsCizimArt(string path) =>
            path.Replace('\\', '/').StartsWith(ArtRoot) && Path.GetExtension(path).ToLowerInvariant() == ".png";

        private static void ApplySettings(TextureImporter importer, string path, Dictionary<string, Vector4> borders)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;

            // 9-slice çizim ve düzgün kenar için tam dikdörtgen.
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);

            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = MaxTextureSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            if (path.Replace('\\', '/').StartsWith(UiFolder) &&
                borders.TryGetValue(Path.GetFileName(path), out Vector4 border))
            {
                importer.spriteBorder = border;
            }

            importer.userData = Stamp;
        }

        // "ui_9slice" bölümündeki "dosya.png": [Sol, Üst, Sağ, Alt] satırları; Unity sırası Sol, Alt, Sağ, Üst.
        private static Dictionary<string, Vector4> LoadBorders()
        {
            var borders = new Dictionary<string, Vector4>();
            if (!File.Exists(LayoutPath))
            {
                Debug.LogWarning($"[CizimArtPostprocessor] '{LayoutPath}' yok; 9-slice kenarları ayarlanamadı.");
                return borders;
            }

            string json = File.ReadAllText(LayoutPath);
            int start = json.IndexOf(SliceSection, System.StringComparison.Ordinal);
            if (start < 0)
            {
                Debug.LogWarning($"[CizimArtPostprocessor] '{LayoutPath}' içinde ui_9slice yok.");
                return borders;
            }

            const string number = @"\s*([\d.]+)\s*";
            foreach (Match match in Regex.Matches(json.Substring(start),
                         "\"([^\"]+\\.png)\"\\s*:\\s*\\[" + number + "," + number + "," + number + "," + number + "\\]"))
            {
                float left = Parse(match, 2);
                float top = Parse(match, 3);
                float right = Parse(match, 4);
                float bottom = Parse(match, 5);
                borders[match.Groups[1].Value] = new Vector4(left, bottom, right, top);
            }

            return borders;
        }

        private static float Parse(Match match, int group) => float.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    }
}
