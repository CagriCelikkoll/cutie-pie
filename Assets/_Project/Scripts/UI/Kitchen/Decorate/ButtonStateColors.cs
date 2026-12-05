using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Kenarlıklı düğmenin kenar, dolgu ve yazı renklerini düğmenin açık/kapalı (interactable) hâline göre değiştirir (G28).
    /// Ör. Süsle ekranındaki Tamam: kapalıyken Geri al / Temizle gibi soluk beyaz, açıkken canlı pembe.
    /// Renkleri builder yazar; Button'un kendi renk tonu (basınca koyulaşma, kapalıyken soluklaşma) dolguya ayrıca uygulanır.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ButtonStateColors : MonoBehaviour
    {
        [SerializeField] private Button button;

        [Tooltip("Dış görsel (kenar).")]
        [SerializeField] private Image border;

        [Tooltip("İç görsel (dolgu).")]
        [SerializeField] private Image fill;

        [SerializeField] private Graphic label;

        [Header("Açık")]
        [SerializeField] private Color borderColor = Color.white;
        [SerializeField] private Color fillColor = Color.white;
        [SerializeField] private Color labelColor = Color.black;

        [Header("Kapalı")]
        [SerializeField] private Color disabledBorderColor = Color.white;
        [SerializeField] private Color disabledFillColor = Color.white;
        [SerializeField] private Color disabledLabelColor = Color.black;

        private bool hasApplied;
        private bool appliedState;

        private void OnEnable() => Apply(true);

        // interactable'ı başka bileşenler değiştirir (olay yok); değişince renkler uygulanır.
        private void LateUpdate() => Apply(false);

        private void Apply(bool force)
        {
            if (button == null)
            {
                return;
            }

            bool on = button.IsInteractable();
            if (!force && hasApplied && appliedState == on)
            {
                return;
            }

            hasApplied = true;
            appliedState = on;
            SetColor(border, on ? borderColor : disabledBorderColor);
            SetColor(fill, on ? fillColor : disabledFillColor);
            SetColor(label, on ? labelColor : disabledLabelColor);
        }

        private static void SetColor(Graphic graphic, Color color)
        {
            if (graphic != null)
            {
                graphic.color = color;
            }
        }
    }
}
