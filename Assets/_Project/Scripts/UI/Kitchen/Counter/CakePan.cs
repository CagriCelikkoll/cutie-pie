using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Tezgâhın pasta kalıbı (G24, adım 3). Hamur hazır olunca kasenin yanında belirir.
    /// - Boşken kasenin bırakma alanıdır (ContainsScreenPoint); hamur dökülünce SetFill ile dolar.
    /// - Doluyken sürüklenebilir: sürükleme olaylarını yayınlar, CounterPanel sürüklenen görseli yürütür ve
    ///   hangi fırına bırakıldığına karar verir (IngredientCard ile aynı düzen).
    /// Kendisi servis çağırmaz.
    /// </summary>
    public class CakePan : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private CounterSettings settings;

        [Tooltip("Bırakma alanı (kalıbın kendisi).")]
        [SerializeField] private RectTransform dropArea;

        [Tooltip("Sürüklenirken soluklaşan ve belirirken büyüyen görsel grup.")]
        [SerializeField] private RectTransform visual;

        [Tooltip("Kalıptaki hamur; ölçeği ve rengi SetFill ile sürülür.")]
        [SerializeField] private Image batter;

        [Tooltip("Kalıbın gövdesi (hamur bunun çocuğudur); sürüklerken bütün olarak kopyalanır (G26).")]
        [SerializeField] private Image body;

        [Tooltip("Boş kalıp görseli; boşsa gövdenin sprite'ı değişmez.")]
        [SerializeField] private Sprite emptySprite;

        [Tooltip("Dolu kalıp görseli; boşsa gövdenin sprite'ı değişmez. Rengi boyanmaz, ağzındaki hamur boyanır.")]
        [SerializeField] private Sprite filledSprite;

        [Tooltip("Kase kalıbın üstüne gelince görünen parıltı.")]
        [SerializeField] private Image hoverGlow;

        [Tooltip("Görsel grubun saydamlığı (sürüklenirken soluk).")]
        [SerializeField] private CanvasGroup visualGroup;

        public event Action<CakePan, PointerEventData> DragStarted;
        public event Action<CakePan, PointerEventData> DragMoved;
        public event Action<CakePan, PointerEventData> DragEnded;

        private bool dragging;

        /// <summary>Hamur dökülmüş, fırına konmayı bekliyor.</summary>
        public bool IsFilled { get; private set; }

        /// <summary>Sürüklenen görselin geri döneceği görsel (hamur).</summary>
        public Image Batter => batter;

        /// <summary>Sürüklerken kopyalanacak kalıp (gövde + hamur); atanmamışsa null.</summary>
        public RectTransform Body => body != null ? body.rectTransform : null;

        public RectTransform Visual => visual;

        private void OnDisable()
        {
            dragging = false;
            SetDragging(false);
            SetHover(false);
        }

        /// <summary>Kalıbı boşaltır (yeni tarif).</summary>
        public void ResetPan()
        {
            IsFilled = false;
            dragging = false;
            SetFill(0f, Color.white);
            SetDragging(false);
            SetHover(false);
            if (visual != null)
            {
                visual.localScale = Vector3.one;
            }
        }

        /// <summary>Hamur seviyesi (0–1) ve rengi. 1'de kalıp dolu sayılır ve sürüklenebilir.</summary>
        public void SetFill(float amount, Color color)
        {
            amount = Mathf.Clamp01(amount);
            IsFilled = amount >= 1f;

            Sprite bodySprite = IsFilled ? filledSprite : emptySprite;
            if (body != null && bodySprite != null)
            {
                body.sprite = bodySprite;
            }

            if (batter == null)
            {
                return;
            }

            KitchenUIUtil.SetActive(batter, amount > 0f);
            batter.rectTransform.localScale = new Vector3(Mathf.Lerp(0.6f, 1f, amount), amount, 1f);
            color.a = 1f;
            batter.color = color;
        }

        public bool ContainsScreenPoint(Vector2 screenPoint, Camera eventCamera) =>
            dropArea != null && RectTransformUtility.RectangleContainsScreenPoint(dropArea, screenPoint, eventCamera);

        public void SetHover(bool hover)
        {
            if (hoverGlow == null)
            {
                return;
            }

            hoverGlow.enabled = hover;
            if (hover && settings != null)
            {
                hoverGlow.color = settings.dropHoverColor;
            }
        }

        public void SetDragging(bool value)
        {
            if (visualGroup != null && settings != null)
            {
                visualGroup.alpha = value ? settings.draggingAlpha : 1f;
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!IsFilled)
            {
                return;
            }

            dragging = true;
            DragStarted?.Invoke(this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging)
            {
                DragMoved?.Invoke(this, eventData);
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
    }
}
