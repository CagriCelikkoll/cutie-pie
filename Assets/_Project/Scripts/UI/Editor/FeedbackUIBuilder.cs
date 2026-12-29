using System.IO;
using System.Linq;
using System.Text;
using CutiePie.Core.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: G43a görsel geri bildirimleri kurar. Hepsi yerinde günceller (UIBuilderKit.UpdatePrefabInPlace);
    /// değişiklik yoksa prefab kaydedilmez, hiçbir nesne silinmez.
    /// - "Düğme Basma Efektini Kur": Prefabs/UI altındaki (alt klasörler dahil) prefab'lardaki her Button'a ButtonPressFeedback
    ///   ekler. İç içe prefab örneklerindeki düğmeler atlanır (kendi prefab'ında eklenir, örnek oradan alır). SkippedPrefabs
    ///   listesindekilere dokunulmaz. Yeni kurulan düğmelere efekti zaten UIBuilderKit.AddButton ekler.
    /// - "Round Sonu Konfetisini Kur": RoundEndPanel prefab'ına Content'in son çocuğu olarak tam ekran konfeti katmanı ekler ve
    ///   panele bağlar. "Round Sonu Panelini Kur" baştan kurarken de aynı kodu çağırır.
    /// - "Cutie Pie/UI/Test/Konfeti Önizle/...": oyun modunda round sonu panelini sahte sonuçla açar (RoundEnded yayınlanmaz).
    /// Ayarlar: Data/Salon/UIFeedbackSettings.asset (yoksa oluşturulur).
    /// </summary>
    public static class FeedbackUIBuilder
    {
        private const string MenuRoot = "Cutie Pie/UI/Geri Bildirim/";
        private const string ButtonMenuPath = MenuRoot + "Düğme Basma Efektini Kur";
        private const string ConfettiMenuPath = MenuRoot + "Round Sonu Konfetisini Kur";
        private const string SettingsMenuPath = MenuRoot + "Ayarları Göster";
        private const string PreviewMenuRoot = "Cutie Pie/UI/Test/Konfeti Önizle/";

        private const string RoundEndPrefabPath = UIBuilderKit.PrefabFolder + "/RoundEndPanel.prefab";

        // Başka bir görevde değişen prefab'lar: düğme efekti menüsü bunlara dokunmaz (G43a: geliştirme kartı ve mağazası).
        private static readonly string[] SkippedPrefabs =
        {
            UIBuilderKit.PrefabFolder + "/UpgradeCard.prefab",
            UIBuilderKit.PrefabFolder + "/UpgradesPanel.prefab",
        };

        private const string ConfettiLayerName = "Confetti";
        private const string ConfettiTemplateName = "PieceTemplate";

        // Şablonun yalnızca editörde görünen boyu; çalışma anında her parçaya ayarlardan boy verilir.
        private static readonly Vector2 ConfettiTemplateSize = new Vector2(24f, 12f);

        // ------------------------------------------------------------------ Düğme basma efekti

        [MenuItem(ButtonMenuPath)]
        private static void BuildButtonFeedback()
        {
            UIBuilderKit.GetOrCreateFeedbackSettings();

            string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { UIBuilderKit.PrefabFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path)
                .ToArray();

            var report = new StringBuilder();
            int updatedPrefabs = 0;
            int addedButtons = 0;
            foreach (string path in paths)
            {
                if (SkippedPrefabs.Contains(path))
                {
                    report.AppendLine($"Atlandı (kapsam dışı): {path}");
                    continue;
                }

                // Düğmesi olmayan prefab açılmaz bile.
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentsInChildren<Button>(true).Length == 0)
                {
                    continue;
                }

                int added = 0;
                UIBuilderKit.UpdatePrefabInPlace(path, Path.GetFileNameWithoutExtension(path), root => EnsureFeedbackOnButtons(root, ref added));
                if (added > 0)
                {
                    updatedPrefabs++;
                    addedButtons += added;
                    report.AppendLine($"{path}: {added} düğme");
                }
            }

            string summary = $"{updatedPrefabs} prefab güncellendi, {addedButtons} düğmeye efekt eklendi.";
            Debug.Log($"[FeedbackUIBuilder] {summary}\n{report}");
            EditorUtility.DisplayDialog("Düğme Basma Efekti", summary + "\nAyrıntı Console'da.", "Tamam");
        }

        // Prefab'ın kendi düğmelerine (iç içe prefab örneklerininkiler hariç) efekti ekler; değişiklik olduysa true.
        private static bool EnsureFeedbackOnButtons(GameObject root, ref int added)
        {
            bool changed = false;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(button.gameObject))
                {
                    continue;
                }

                if (UIBuilderKit.EnsurePressFeedback(button.gameObject))
                {
                    added++;
                    changed = true;
                }
            }

            return changed;
        }

        // ------------------------------------------------------------------ Round sonu konfetisi

        [MenuItem(ConfettiMenuPath)]
        private static void BuildRoundEndConfetti()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RoundEndPrefabPath) == null)
            {
                EditorUtility.DisplayDialog("Round Sonu Konfetisi",
                    "RoundEndPanel prefab'ı yok; önce 'Cutie Pie/UI/Round Sonu Panelini Kur' menüsünü çalıştırın.", "Tamam");
                return;
            }

            UIBuilderKit.UpdatePrefabInPlace(RoundEndPrefabPath, "RoundEndPanel", EnsureRoundEndConfetti);
        }

        /// <summary>
        /// RoundEndPanel kökünde Content'in son çocuğu olarak konfeti katmanını kurar ve panelin "confetti" alanına bağlar.
        /// Katman kendi alt Canvas'ındadır (parçalar hareket ederken kartın tamamı yeniden çizilmesin); tıklama almaz.
        /// Değişiklik olduysa true. RoundEndUIBuilder baştan kurarken de çağırır.
        /// </summary>
        public static bool EnsureRoundEndConfetti(GameObject root)
        {
            RoundEndPanel panel = root.GetComponent<RoundEndPanel>();
            Transform content = UIBuilderKit.FindChild(root.transform, "Content");
            if (panel == null || content == null)
            {
                Debug.LogError("[FeedbackUIBuilder] RoundEndPanel / Content bulunamadı; konfeti eklenmedi.", root);
                return false;
            }

            bool changed = false;
            UIFeedbackSettings settings = UIBuilderKit.GetOrCreateFeedbackSettings();
            ConfettiBurst confetti = EnsureConfettiLayer(content, settings, ref changed);

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "confetti", confetti, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        /// <summary>
        /// parent'ın son çocuğu olarak tam ekran konfeti katmanı (alt Canvas + ConfettiBurst + kapalı şablon parça) kurar.
        /// Başka paneller de (ör. ileride Tarif Defteri) aynı katmanı bununla kurabilir.
        /// </summary>
        public static ConfettiBurst EnsureConfettiLayer(Transform parent, UIFeedbackSettings settings, ref bool changed)
        {
            RectTransform layer = UIBuilderKit.EnsureStretchedChild(parent, ConfettiLayerName, ref changed);
            if (layer.GetSiblingIndex() != parent.childCount - 1)
            {
                layer.SetAsLastSibling();
                changed = true;
            }

            // Alt Canvas: sıralama üst Canvas'tan gelir (overrideSorting kapalı), hiyerarşide en sonda olduğu için en üstte çizilir.
            Canvas canvas = UIBuilderKit.EnsureComponent<Canvas>(layer.gameObject, ref changed);
            if (canvas.overrideSorting)
            {
                canvas.overrideSorting = false;
                changed = true;
            }

            RectTransform template = UIBuilderKit.EnsureChild(layer, ConfettiTemplateName, () =>
            {
                RectTransform tf = UIBuilderKit.CreateRect(layer, ConfettiTemplateName, Vector2.zero, ConfettiTemplateSize);
                Image image = tf.gameObject.AddComponent<Image>();
                image.sprite = UIBuilderKit.GetOrCreateRoundedSprite();
                image.type = Image.Type.Simple;
                image.raycastTarget = false;
                return tf;
            }, ref changed);
            UIBuilderKit.EnsureActive(template.gameObject, false, ref changed);

            ConfettiBurst confetti = UIBuilderKit.EnsureComponent<ConfettiBurst>(layer.gameObject, ref changed);
            var so = new SerializedObject(confetti);
            UIBuilderKit.EnsureReference(so, "settings", settings, ref changed);
            UIBuilderKit.EnsureReference(so, "layer", layer, ref changed);
            UIBuilderKit.EnsureReference(so, "pieceTemplate", template.GetComponent<Image>(), ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return confetti;
        }

        // ------------------------------------------------------------------ Ayarlar

        [MenuItem(SettingsMenuPath)]
        private static void ShowSettings()
        {
            UIFeedbackSettings settings = UIBuilderKit.GetOrCreateFeedbackSettings();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        // ------------------------------------------------------------------ Önizleme (editör testi)
        // Oyun modunda, Salon açıkken round sonu paneli sahte sonuçla açılır (RoundEndPanel.PreviewResult): RoundEnded
        // yayınlanmaz, kayıt / rekor / altın değişmez, 2x reklam butonu gizlidir. Arkadaki round durmaz.

        [MenuItem(PreviewMenuRoot + "3 yıldız")]
        private static void PreviewThreeStars() => Preview(new RoundResult
        {
            goldEarned = 1100, tipsEarned = 150, highestCombo = 5, stars = 3, completed = true,
            hadPreviousRecord = true, previousBestScore = 1400, previousBestStars = 3,
        });

        [MenuItem(PreviewMenuRoot + "Yeni rekor (2 yıldız)")]
        private static void PreviewRecord() => Preview(new RoundResult
        {
            goldEarned = 900, tipsEarned = 120, highestCombo = 4, stars = 2, completed = true,
            hadPreviousRecord = true, previousBestScore = 700, previousBestStars = 2, isNewBestScore = true,
        });

        [MenuItem(PreviewMenuRoot + "3 yıldız + yeni rekor (büyük patlama)")]
        private static void PreviewThreeStarsRecord() => Preview(new RoundResult
        {
            goldEarned = 1500, tipsEarned = 210, highestCombo = 8, stars = 3, completed = true,
            hadPreviousRecord = true, previousBestScore = 1200, previousBestStars = 2, isNewBestScore = true, isNewBestStars = true,
        });

        [MenuItem(PreviewMenuRoot + "Konfetisiz (2 yıldız, rekor yok)")]
        private static void PreviewNoConfetti() => Preview(new RoundResult
        {
            goldEarned = 700, tipsEarned = 90, highestCombo = 3, stars = 2, completed = true,
            hadPreviousRecord = true, previousBestScore = 1500, previousBestStars = 3,
        });

        // Açık olan bir konfeti katmanında (ör. round sonu paneli açıkken) ortadan hemen bir patlama.
        [MenuItem(PreviewMenuRoot + "Yalnızca patlama (panel açıkken)")]
        private static void PreviewBurstOnly()
        {
            ConfettiBurst confetti = Object.FindObjectsOfType<ConfettiBurst>().FirstOrDefault(c => c.isActiveAndEnabled);
            if (confetti == null || confetti.Settings == null)
            {
                Debug.LogWarning("[FeedbackUIBuilder] Açık bir konfeti katmanı yok; önce round sonu panelini açın (ör. '3 yıldız').");
                return;
            }

            confetti.Play(Vector2.zero, confetti.Settings.confettiCount);
        }

        [MenuItem(PreviewMenuRoot + "3 yıldız", true)]
        [MenuItem(PreviewMenuRoot + "Yeni rekor (2 yıldız)", true)]
        [MenuItem(PreviewMenuRoot + "3 yıldız + yeni rekor (büyük patlama)", true)]
        [MenuItem(PreviewMenuRoot + "Konfetisiz (2 yıldız, rekor yok)", true)]
        [MenuItem(PreviewMenuRoot + "Yalnızca patlama (panel açıkken)", true)]
        private static bool CanPreview() => EditorApplication.isPlaying;

        private static void Preview(RoundResult fake)
        {
            RoundEndPanel panel = Object.FindObjectOfType<RoundEndPanel>();
            if (panel == null)
            {
                Debug.LogWarning("[FeedbackUIBuilder] Oyun modunda RoundEndPanel bulunamadı; Salon sahnesinde deneyin.");
                return;
            }

            panel.PreviewResult(fake);
        }
    }
}
