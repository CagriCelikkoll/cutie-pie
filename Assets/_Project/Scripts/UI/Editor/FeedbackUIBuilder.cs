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
    ///   ve sabit dokunma alanı (PressHitArea) ekler. İç içe prefab örneklerindeki düğmeler atlanır (kendi prefab'ında eklenir,
    ///   örnek oradan alır). Görünmez düğmelere (rehberin "dokun, geç" alanı TapArea gibi) eklenmez; daha önce eklendiyse
    ///   kaldırılır. Yeni kurulan düğmelere efekti zaten UIBuilderKit.AddButton ekler.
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

        // Görünmez olsa da adıyla atlanan düğmeler: rehberin tam ekran "dokun, geç" alanı (TutorialOverlay.tapArea).
        // Rehber bu alanın Graphic'ini açıp kapatarak dokunuşu yönetir; içine dokunma alanı çocuğu girmemeli.
        private static readonly string[] SkippedButtonNames = { "TapArea" };

        // Bu saydamlığın altındaki görsel görünmez sayılır.
        private const float InvisibleAlpha = 0.01f;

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
            int updatedButtons = 0;
            int removedButtons = 0;
            int fixedRenderers = 0;
            foreach (string path in paths)
            {
                // Düğmesi olmayan prefab açılmaz bile.
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentsInChildren<Button>(true).Length == 0)
                {
                    continue;
                }

                // Önceki sürümün kurduğu dokunma alanlarında CanvasRenderer yoktu. Eksiklik asset'te (OnEnable çalışmaz) önceden
                // sayılır: prefab içeriği açılınca PressHitArea.OnEnable onu kendisi ekleyebilir ve değişiklik görünmeyebilir;
                // o durumda da prefab kaydedilsin diye. İç içe prefab örneklerindekiler kendi prefab'ında düzeltilir.
                int missingRenderers = asset.GetComponentsInChildren<PressHitArea>(true)
                    .Count(area => !PrefabUtility.IsPartOfPrefabInstance(area) && area.GetComponent<CanvasRenderer>() == null);

                int updated = 0;
                int removed = 0;
                UIBuilderKit.UpdatePrefabInPlace(path, Path.GetFileNameWithoutExtension(path),
                    root => EnsureFeedbackOnButtons(root, ref updated, ref removed) | missingRenderers > 0);
                if (updated > 0 || removed > 0 || missingRenderers > 0)
                {
                    updatedPrefabs++;
                    updatedButtons += updated;
                    removedButtons += removed;
                    fixedRenderers += missingRenderers;
                    report.AppendLine($"{path}: {updated} düğme güncellendi" +
                                      (removed > 0 ? $", {removed} görünmez düğmeden kaldırıldı" : "") +
                                      (missingRenderers > 0 ? $", {missingRenderers} dokunma alanına CanvasRenderer eklendi" : ""));
                }
            }

            string summary = $"{updatedPrefabs} prefab güncellendi: {updatedButtons} düğmeye efekt/dokunma alanı eklendi, " +
                             $"{removedButtons} görünmez düğmeden efekt kaldırıldı, " +
                             $"{fixedRenderers} dokunma alanına CanvasRenderer eklendi.";
            Debug.Log($"[FeedbackUIBuilder] {summary}\n{report}");
            EditorUtility.DisplayDialog("Düğme Basma Efekti", summary + "\nAyrıntı Console'da.", "Tamam");
        }

        // Prefab'ın kendi düğmelerine (iç içe prefab örneklerininkiler hariç) efekti ve dokunma alanını ekler; görünmez
        // düğmelerden kaldırır. Değişiklik olduysa true.
        private static bool EnsureFeedbackOnButtons(GameObject root, ref int updated, ref int removed)
        {
            bool changed = false;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(button.gameObject))
                {
                    continue;
                }

                if (IsInvisibleButton(button))
                {
                    if (UIBuilderKit.RemovePressFeedback(button.gameObject))
                    {
                        removed++;
                        changed = true;
                    }

                    continue;
                }

                if (UIBuilderKit.EnsurePressFeedback(button.gameObject))
                {
                    updated++;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>
        /// Görünmez düğme: adı SkippedButtonNames'te, ya da kendi görseli yok / saydam ve görünür bir alt görseli de yok
        /// (ör. tam ekran "dokun, geç" alanı). Küçülecek bir şeyi olmadığı için efekt eklenmez.
        /// Kökü saydam ama içinde görünür görseller olan düğme (ör. çizimi alt nesnede olan kart) görünür sayılır.
        /// </summary>
        private static bool IsInvisibleButton(Button button)
        {
            if (SkippedButtonNames.Contains(button.gameObject.name))
            {
                return true;
            }

            foreach (Graphic graphic in button.GetComponentsInChildren<Graphic>(true))
            {
                if (!(graphic is PressHitArea) && graphic.enabled && graphic.color.a > InvisibleAlpha)
                {
                    return false;
                }
            }

            return true;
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
