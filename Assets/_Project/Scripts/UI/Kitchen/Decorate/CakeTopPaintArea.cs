using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranında pastanın üstündeki görünmez dokunma alanı (G28): basma, sürükleme ve bırakmayı olay olarak yayınlar;
    /// basılıyken alet çizimi (spatula ya da krema torbası) parmağı takip eder. Ne yapılacağına CakeDecorateController karar verir.
    /// Aynı anda tek parmak izlenir. Alan kapanınca (OnDisable) basılı hareket iptal edilir.
    /// </summary>
    public class CakeTopPaintArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Tooltip("Parmağı takip eden alet çizimi (tıklama almaz; alanın üst kutusunda, en önde).")]
        [SerializeField] private Image cursor;

        private const int NoPointer = int.MinValue;

        private int pointerId = NoPointer;
        private bool cursorEnabled;

        /// <summary>Basıldı: ekran noktası, olayın kamerası (Overlay Canvas'ta null).</summary>
        public event Action<Vector2, Camera> Pressed;

        /// <summary>Basılıyken parmak kaydı.</summary>
        public event Action<Vector2, Camera> Moved;

        /// <summary>Parmak kalktı ya da hareket iptal edildi.</summary>
        public event Action Released;

        public bool IsPressed => pointerId != NoPointer;

        private void Awake() => KitchenUIUtil.SetActive(cursor, false);

        private void OnDisable() => Cancel();

        /// <summary>
        /// Basılıyken gösterilecek alet: çizim, tasarım alanı biriminde boy, parmağın durduğu nokta (çizime oranlı) ve eğiklik.
        /// sprite null ise alet gösterilmez.
        /// </summary>
        public void SetCursor(Sprite sprite, Vector2 size, Vector2 pivot, float angle)
        {
            cursorEnabled = sprite != null;
            if (cursor == null)
            {
                return;
            }

            cursor.sprite = sprite;
            cursor.preserveAspect = true;
            cursor.raycastTarget = false;
            RectTransform tf = cursor.rectTransform;
            tf.anchorMin = tf.anchorMax = new Vector2(0.5f, 0.5f);
            tf.pivot = pivot;
            tf.sizeDelta = size;
            tf.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (!cursorEnabled)
            {
                KitchenUIUtil.SetActive(cursor, false);
            }
        }

        /// <summary>Basılı hareketi bitirir (Released yayınlanır) ve aleti gizler.</summary>
        public void Cancel()
        {
            if (pointerId == NoPointer)
            {
                return;
            }

            pointerId = NoPointer;
            KitchenUIUtil.SetActive(cursor, false);
            Released?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointerId != NoPointer)
            {
                return;
            }

            pointerId = eventData.pointerId;
            Pressed?.Invoke(eventData.position, eventData.pressEventCamera);

            // Pressed içinde alet değişmiş olabilir; konum ondan sonra uygulanır.
            MoveCursor(eventData.position, eventData.pressEventCamera);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != pointerId)
            {
                return;
            }

            MoveCursor(eventData.position, eventData.pressEventCamera);
            Moved?.Invoke(eventData.position, eventData.pressEventCamera);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == pointerId)
            {
                Cancel();
            }
        }

        private void MoveCursor(Vector2 screenPoint, Camera camera)
        {
            if (cursor == null || !cursorEnabled || pointerId == NoPointer)
            {
                return;
            }

            var parent = cursor.rectTransform.parent as RectTransform;
            if (parent == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, camera, out Vector2 local))
            {
                return;
            }

            cursor.rectTransform.localPosition = local;
            KitchenUIUtil.SetActive(cursor, true);
        }
    }
}
