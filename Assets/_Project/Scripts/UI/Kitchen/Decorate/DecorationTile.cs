using System;
using CutiePie.Core.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranındaki "Süsler" ızgarasının tek kartı (G28): süs resmi + adı. Süs DecorateArtSettings.DecorationArt'tır;
    /// Core parçasına bağlı olabilir (puana girer) ya da yalnızca görsel olabilir. Kart CakeDecorator'daki kapalı şablondan
    /// kopyalanır; dokununca Clicked yayınlanır.
    /// G28-C: karttan sürükleme olayları (uGUI EventSystem) yayınlanır; kart ızgarada kalır, sürüklenen görseli ve bırakmayı
    /// CakeDecorateController yürütür.
    /// </summary>
    public class DecorationTile : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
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

        /// <summary>Karttan sürükleme başladı (sol tuş ya da dokunma).</summary>
        public event Action<DecorationTile, PointerEventData> DragStarted;

        public event Action<DecorationTile, PointerEventData> Dragged;

        /// <summary>Parmak / fare bırakıldı.</summary>
        public event Action<DecorationTile, PointerEventData> DragEnded;

        private bool dragging;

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

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragging = Decoration != null && eventData.button == PointerEventData.InputButton.Left &&
                       (button == null || button.IsInteractable());
            if (dragging)
            {
                DragStarted?.Invoke(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging)
            {
                Dragged?.Invoke(this, eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            DragEnded?.Invoke(this, eventData);
        }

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
