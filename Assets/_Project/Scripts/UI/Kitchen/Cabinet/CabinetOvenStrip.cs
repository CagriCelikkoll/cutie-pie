using System;
using CutiePie.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Pasta Dolabı'nın üstündeki ince fırın şeridi (G24). Yalnızca görünümdür; değerleri CakeCabinetPanel verir.
    /// - Hazır parti varsa: "Fırında N pasta hazır" + "Çıkar" butonu.
    /// - Pişen parti varsa: "N pasta pişiyor · d:ss" (en yakın bitiş).
    /// İkisi de varsa iki satır, biri varsa tek satır (ortada). Hiçbir şey yoksa şerit gizlenir.
    /// Metinler yalnızca değer değişince yeniden yazılır (geri sayım saniyede bir).
    /// </summary>
    public class CabinetOvenStrip : MonoBehaviour
    {
        private const string KeyReady = "kitchen.cabinet.oven.ready";
        private const string KeyBaking = "kitchen.cabinet.oven.baking";

        [Tooltip("Gösterilip gizlenen görsel (şeridin kendisi).")]
        [SerializeField] private GameObject visual;

        [SerializeField] private LocalizedText readyText;
        [SerializeField] private LocalizedText bakingText;
        [SerializeField] private Button collectButton;

        [Tooltip("Tek satır gösterilirken iki satırın y konumu (üst satır +, alt satır -) yerine 0 kullanılır.")]
        [SerializeField] private float lineOffset = 22f;

        /// <summary>"Çıkar"a basıldı.</summary>
        public event Action CollectClicked;

        private int shownReady = -1;
        private int shownBaking = -1;
        private int shownSeconds = -1;

        public bool IsShown => visual != null && visual.activeSelf;

        private void Awake()
        {
            if (collectButton != null)
            {
                collectButton.onClick.AddListener(HandleCollect);
            }
        }

        private void OnDestroy()
        {
            if (collectButton != null)
            {
                collectButton.onClick.RemoveListener(HandleCollect);
            }
        }

        /// <summary>Şeridi özetle günceller.</summary>
        public void Apply(CabinetOvenMath.Summary summary)
        {
            bool show = !summary.IsEmpty;
            KitchenUIUtil.SetActive(visual, show);
            if (!show)
            {
                shownReady = shownBaking = shownSeconds = -1;
                return;
            }

            int seconds = summary.Baking > 0 ? KitchenUIUtil.ToCountdownSeconds(summary.NearestRemaining) : 0;
            if (summary.Ready == shownReady && summary.Baking == shownBaking && seconds == shownSeconds)
            {
                return;
            }

            bool layoutChanged = (summary.Ready > 0) != (shownReady > 0) || (summary.Baking > 0) != (shownBaking > 0);
            shownReady = summary.Ready;
            shownBaking = summary.Baking;
            shownSeconds = seconds;

            bool hasReady = summary.Ready > 0;
            bool hasBaking = summary.Baking > 0;
            KitchenUIUtil.SetActive(readyText, hasReady);
            KitchenUIUtil.SetActive(bakingText, hasBaking);
            KitchenUIUtil.SetActive(collectButton, hasReady);

            if (hasReady)
            {
                KitchenUIUtil.SetKey(readyText, KeyReady, summary.Ready);
            }

            if (hasBaking)
            {
                KitchenUIUtil.SetKey(bakingText, KeyBaking, summary.Baking, KitchenUIUtil.FormatCountdown(seconds));
            }

            if (layoutChanged)
            {
                bool both = hasReady && hasBaking;
                SetLineY(readyText, both ? lineOffset : 0f);
                SetLineY(bakingText, both ? -lineOffset : 0f);
            }
        }

        private static void SetLineY(Component text, float y)
        {
            if (text == null)
            {
                return;
            }

            var tf = (RectTransform)text.transform;
            tf.anchoredPosition = new Vector2(tf.anchoredPosition.x, y);
        }

        private void HandleCollect() => CollectClicked?.Invoke();
    }
}
