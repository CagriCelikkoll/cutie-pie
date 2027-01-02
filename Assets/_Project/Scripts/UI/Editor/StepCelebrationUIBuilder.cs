using System.Collections.Generic;
using CutiePie.Core.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: mutfak ekranlarındaki "Oldu!" kutlamasını (StepCelebration) kurar. Tezgâh, Süsle/Dilimle ve sipariş
    /// yapım builder'ları da aynı kodu çağırır. Menü yalnızca bu parçayı ekler/eşitler; başka nesneye dokunmaz.
    /// </summary>
    public static class StepCelebrationUIBuilder
    {
        private const string MenuPath = "Cutie Pie/UI/Geri Bildirim/Mutfak Adım Kutlamasını Kur";
        public const string LayerName = "Celebration";
        private const string SparkleSettingsPath = "Assets/_Project/Data/Tezgah/StepSparkleSettings.asset";
        private const string KeyDone = "kitchen.step.done";

        private static readonly Vector2 LabelSize = new Vector2(300f, 100f);
        private const float LabelBorder = 6f;
        private const float LabelFontSize = 60f;

        // Yazının kutlanan nesnenin merkezine göre yeri: pastada gövdenin önünde (üstteki krema ve süsler görünür),
        // kasede ağzının üstünde.
        private static readonly Vector2 CakeOffset = new Vector2(0f, 30f);
        private static readonly Vector2 BowlOffset = new Vector2(0f, 150f);

        [MenuItem(MenuPath)]
        public static void BuildAll()
        {
            CounterSettings s = CounterUIBuilder.GetOrCreateSettings();
            Update<CounterPanel>("CounterPanel", "Screen/Content", s);
            Update<CakeFinishPanel>("CakeFinishPanel", "Screen/Content", s);
            Update<CakeBuilder>("CakeBuilder", "Content", s);
            AssetDatabase.SaveAssets();
        }

        private static void Update<T>(string prefab, string contentPath, CounterSettings s) where T : Component
        {
            UIBuilderKit.UpdatePrefabInPlace($"{UIBuilderKit.KitchenPrefabFolder}/{prefab}.prefab", prefab, root =>
            {
                bool changed = false;
                Ensure(root.GetComponent<T>(), (RectTransform)root.transform.Find(contentPath), s, ref changed);
                return changed;
            });
        }

        /// <summary>content'in içine kutlama katmanını kurar ve panelin "celebration" alanına bağlar.</summary>
        public static void Ensure(Component panel, RectTransform content, CounterSettings s, ref bool changed)
        {
            RectTransform layer = UIBuilderKit.EnsureStretchedChild(content, LayerName, ref changed);
            StepCelebration celebration = UIBuilderKit.EnsureComponent<StepCelebration>(layer.gameObject, ref changed);

            Image box = UIBuilderShapes.EnsureImage(layer, "Label", Vector2.zero, LabelSize + Vector2.one * (LabelBorder * 2f),
                UIBuilderKit.GetOrCreateRoundedSprite(), s.pinkBorderColor, true, false, ref changed);
            Image inner = UIBuilderShapes.EnsureImage(box.rectTransform, "Inner", Vector2.zero, LabelSize,
                UIBuilderKit.GetOrCreateRoundedSprite(), s.cardColor, true, true, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, box.raycastTarget, false, v => box.raycastTarget = v);
            UIBuilderKit.SetIfDifferent(ref changed, inner.raycastTarget, false, v => inner.raycastTarget = v);
            TMP_Text text = UIBuilderKit.EnsureText(box.rectTransform, "Text", KeyDone, Vector2.zero, LabelSize, LabelFontSize,
                s.pinkBorderColor, TextAlignmentOptions.Center, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, text.raycastTarget, false, v => text.raycastTarget = v);

            CanvasGroup group = UIBuilderKit.EnsureComponent<CanvasGroup>(box.gameObject, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, group.blocksRaycasts, false, v => group.blocksRaycasts = v);
            UIBuilderKit.SetIfDifferent(ref changed, group.interactable, false, v => group.interactable = v);

            ConfettiBurst sparkles = FeedbackUIBuilder.EnsureConfettiLayer(layer, GetOrCreateSparkleSettings(), ref changed);

            var so = new SerializedObject(celebration);
            UIBuilderKit.EnsureReference(so, "settings", s, ref changed);
            UIBuilderKit.EnsureReference(so, "label", box.rectTransform, ref changed);
            UIBuilderKit.EnsureReference(so, "labelGroup", group, ref changed);
            UIBuilderKit.EnsureReference(so, "sparkles", sparkles, ref changed);
            UIBuilderShapes.EnsureVector2(so, "labelOffset", panel is CounterPanel ? BowlOffset : CakeOffset, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();

            var panelSo = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(panelSo, "celebration", celebration, ref changed);
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            // Onay kutusunun ve sonuç kartının arkasında, geri kalan her şeyin önünde.
            int last = content.childCount - 1;
            foreach (string front in new[] { "LeaveDialog", "Result" })
            {
                if (UIBuilderKit.FindChild(content, front) != null)
                {
                    last--;
                }
            }

            if (layer.GetSiblingIndex() != last)
            {
                layer.SetSiblingIndex(last);
                changed = true;
            }
        }

        // Konfetiyle aynı bileşen, kendi ayarı: az, yavaş ve 1 saniyeden kısa ömürlü parıltılar.
        private static UIFeedbackSettings GetOrCreateSparkleSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<UIFeedbackSettings>(SparkleSettingsPath);
            if (settings != null)
            {
                return settings;
            }

            settings = ScriptableObject.CreateInstance<UIFeedbackSettings>();
            settings.confettiCount = 16;
            settings.confettiBigCount = 16;
            settings.confettiMaxPieces = 16;
            settings.confettiColors = new List<Color>
            {
                new Color(1f, 0.84f, 0.32f, 1f), new Color(1f, 0.93f, 0.6f, 1f), new Color(1f, 0.62f, 0.74f, 1f)
            };
            settings.confettiSprites = new List<Sprite> { UIBuilderKit.GetOrCreateStarSprite() };
            settings.confettiSizeRange = new Vector2(22f, 40f);
            settings.confettiAspectRange = Vector2.one;
            settings.confettiSpeedRange = new Vector2(350f, 750f);
            settings.confettiSpreadAngle = 180f;
            settings.confettiGravity = 500f;
            settings.confettiMaxSpin = 240f;
            settings.confettiSway = Vector2.zero;
            settings.confettiLifetimeRange = new Vector2(0.55f, 0.85f);
            settings.confettiFadeDuration = 0.3f;
            AssetDatabase.CreateAsset(settings, SparkleSettingsPath);
            return settings;
        }
    }
}
