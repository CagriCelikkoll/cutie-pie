using System;
using CutiePie.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranındaki "Süsler" ızgarasının tek kartı (G28): süs resmi + adı. Süs DecorateArtSettings.DecorationArt'tır;
    /// Core parçasına bağlı olabilir (puana girer) ya da yalnızca görsel olabilir. Kart CakeDecorator'daki kapalı şablondan
    /// kopyalanır; dokununca Clicked yayınlanır.
    /// </summary>
    public class DecorationTile : MonoBehaviour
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

        /// <summary>Karta dokunuldu.</summary>
        public event Action<DecorationTile> Clicked;

        /// <summary>Kartın gösterdiği süs.</summary>
        public DecorateArtSettings.DecorationArt Decoration { get; private set; }

        public string DecorationId => Decoration != null ? Decoration.DecorationId : null;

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

        public void Bind(DecorateArtSettings.DecorationArt decoration)
        {
            CaptureDefaults();
            Decoration = decoration;
            if (decoration == null)
            {
                return;
            }

            Sprite sprite = decoration.icon != null ? decoration.icon : decoration.part != null ? decoration.part.sprite : null;
            Color color = decoration.part != null ? decoration.part.color : Color.white;
            KitchenUIUtil.SetIcon(icon, sprite, placeholder, color);
            KitchenUIUtil.SetKey(nameText, decoration.nameKey);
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
            if (Decoration != null)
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
