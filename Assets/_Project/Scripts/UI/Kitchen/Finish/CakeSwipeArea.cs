using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Dilimle adımında (G26) kekin üstündeki görünmez kaydırma alanı; merkezi kekin merkezidir. Parmak sürüklenirken bıçak
    /// parmağı izler ve hareketin yönüne döner; kaldırılınca Swiped (başlangıç, bitiş; kek merkezine göre) yayınlanır.
    /// Hangi çizginin kesileceğine CakeFinishPanel karar verir. Yalnızca ilk parmak izlenir; kapanınca hareket iptal olur.
    /// </summary>
    public class CakeSwipeArea : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        // Bıçak bu kadar (tasarım pikseli) ilerlemeden yönünü değiştirmez (titreme olmasın).
        private const float MinTurnDistance = 6f;

        [Tooltip("Parmağı izleyen bıçak (kapalı kaydedilir); ağzı çizimde sola bakar.")]
        [SerializeField] private RectTransform knife;

        /// <summary>Kaydırma bitti: başlangıç ve bitiş noktası (kek merkezine göre).</summary>
        public event Action<Vector2, Vector2> Swiped;

        /// <summary>Kaydırma başlayabilir mi (panel verir); null ise her zaman.</summary>
        public Func<bool> CanSwipe { get; set; }

        private bool swiping;
        private int pointerId;
        private Vector2 start;
        private Vector2 turnPoint;

        private void OnDisable() => Cancel();

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                Cancel();
            }
        }

        /// <summary>Yarıdaki kaydırmayı olay yayınlamadan bırakır.</summary>
        public void Cancel()
        {
            swiping = false;
            KitchenUIUtil.SetActive(knife, false);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (swiping || (CanSwipe != null && !CanSwipe()) || !TryGetPoint(eventData, out Vector2 point))
            {
                return;
            }

            swiping = true;
            pointerId = eventData.pointerId;
            start = point;
            turnPoint = point;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsTracked(eventData) || knife == null || !TryGetPoint(eventData, out Vector2 point))
            {
                return;
            }

            Vector2 move = point - turnPoint;
            if (move.magnitude >= MinTurnDistance)
            {
                float angle = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg + 180f;
                knife.localRotation = Quaternion.Euler(0f, 0f, angle);
                turnPoint = point;
            }

            knife.localPosition = point;
            KitchenUIUtil.SetActive(knife, true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!IsTracked(eventData))
            {
                return;
            }

            bool valid = TryGetPoint(eventData, out Vector2 end);
            Cancel();
            if (valid)
            {
                Swiped?.Invoke(start, end);
            }
        }

        private bool IsTracked(PointerEventData eventData) => swiping && eventData.pointerId == pointerId;

        private bool TryGetPoint(PointerEventData eventData, out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position,
                eventData.pressEventCamera, out point);

        // ------------------------------------------------------------------ Hesap

        /// <summary>Kaydırma yeterince uzun mu ve doğru parçası kek merkezinden en fazla maxCenterDistance uzakta mı geçiyor.</summary>
        public static bool IsValidSwipe(Vector2 from, Vector2 to, float minLength, float maxCenterDistance)
        {
            Vector2 swipe = to - from;
            if (swipe.sqrMagnitude <= Mathf.Epsilon || swipe.magnitude < minLength)
            {
                return false;
            }

            float t = Mathf.Clamp01(Vector2.Dot(-from, swipe) / swipe.sqrMagnitude);
            return (from + swipe * t).magnitude <= maxCenterDistance;
        }

        /// <summary>Yönsüz iki doğrunun arasındaki açı (0–90 derece).</summary>
        public static float LineAngleDifference(float degreesA, float degreesB)
        {
            float difference = Mathf.Abs(Mathf.DeltaAngle(degreesA, degreesB));
            return difference > 90f ? 180f - difference : difference;
        }
    }
}
