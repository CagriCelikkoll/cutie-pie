using System;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranındaki "Kremalar" listesinin tek satırı (G28): krema resmi + tat adı ("Vanilyalı krema").
    /// Tat adı ve resim DecorateArtSettings'ten gelir; eşleme yoksa Core'daki ad ve parçanın rengiyle yer tutucu daire.
    /// Satır CakeDecorator'daki kapalı şablondan kopyalanır; dokununca Clicked yayınlanır.
    /// </summary>
    public class CreamListItem : MonoBehaviour
    {
        [SerializeField] private Button button;

        [Tooltip("Seçilince rengi değişen çerçeve.")]
        [SerializeField] private Image frame;

        [SerializeField] private Image icon;
        [SerializeField] private LocalizedText nameText;

        [SerializeField] private Color frameColor = Color.white;
        [SerializeField] private Color selectedFrameColor = Color.green;

        private Sprite placeholder;
        private bool defaultsCaptured;

        /// <summary>Satıra dokunuldu.</summary>
        public event Action<CreamListItem> Clicked;

        /// <summary>Satırın gösterdiği krema (Core parçası, tür: Cream).</summary>
        public CakePartData Part { get; private set; }

        private void Awake()
        {
            CaptureDefaults();
            if (button != null)
            {
                button.onClick.AddListener(HandleClick);
            }
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
            }
        }

        public void Bind(CakePartData part, DecorateArtSettings art)
        {
            CaptureDefaults();
            Part = part;
            if (part == null)
            {
                return;
            }

            DecorateArtSettings.CreamArt entry = art != null ? art.FindCream(part.id) : null;
            KitchenUIUtil.SetIcon(icon, entry != null ? entry.icon : null, placeholder, part.color);
            KitchenUIUtil.SetKey(nameText, art != null ? art.CreamNameKey(part) : part.nameKey);
        }

        public void SetSelected(bool selected)
        {
            if (frame != null)
            {
                frame.color = selected ? selectedFrameColor : frameColor;
            }
        }

        public void SetAvailable(bool available) => KitchenUIUtil.SetInteractable(button, available);

        private void HandleClick()
        {
            if (Part != null)
            {
                Clicked?.Invoke(this);
            }
        }

        private void CaptureDefaults()
        {
            if (defaultsCaptured)
            {
                return;
            }

            defaultsCaptured = true;
            if (icon != null)
            {
                placeholder = icon.sprite;
            }
        }
    }
}
