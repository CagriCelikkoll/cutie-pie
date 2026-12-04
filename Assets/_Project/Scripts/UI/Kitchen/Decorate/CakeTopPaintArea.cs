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

        // Parmak kalkınca alet solarak kaybolur (gerçek zamanla).
        private float fadeDuration;
        private float fadeLeft;
        private bool fading;

        /// <summary>Basıldı: ekran noktası, olayın kamerası (Overlay Canvas'ta null).</summary>
        public event Action<Vector2, Camera> Pressed;

        /// <summary>Basılıyken parmak kaydı.</summary>
        public event Action<Vector2, Camera> Moved;

        /// <summary>Parmak kalktı ya da hareket iptal edildi.</summary>
        public event Action Released;

        public bool IsPressed => pointerId != NoPointer;

        private void Awake() => KitchenUIUtil.SetActive(cursor, false);

        // Kapanınca solma beklenmez: alet hemen gizlenir.
        private void OnDisable()
        {
            Cancel();
            HideCursor();
        }

        private void Update()
        {
            if (!fading)
            {
                return;
            }

            fadeLeft -= Time.unscaledDeltaTime;
            if (fadeLeft <= 0f || fadeDuration <= 0f)
            {
                HideCursor();
                return;
            }

            SetCursorAlpha(fadeLeft / fadeDuration);
        }

        /// <summary>Ekran noktası, alanın kendi biriminde (tasarım alanı pikseli); parmağın aldığı yolu ölçmek için.</summary>
        public bool TryGetLocalPoint(Vector2 screenPoint, Camera camera, out Vector2 local) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screenPoint, camera, out local);

        /// <summary>Parmak kalkınca aletin solma süresi (saniye); 0 ise hemen gizlenir.</summary>
        public void SetFadeDuration(float seconds) => fadeDuration = Mathf.Max(0f, seconds);

        /// <summary>
        /// Aleti ezer (krema sıkılırken): boyu amount kadar kısalır, eni amount kadar genişler; 0 normal boy. Parmağın durduğu
        /// nokta (pivot) yerinde kalır.
        /// </summary>
        public void SetCursorSquash(float amount)
        {
            if (cursor != null)
            {
                cursor.rectTransform.localScale = new Vector3(1f + amount, 1f - amount, 1f);
            }
        }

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
                HideCursor();
            }
        }

        /// <summary>Basılı hareketi bitirir (Released yayınlanır); alet SetFadeDuration süresinde solarak kaybolur.</summary>
        public void Cancel()
        {
            if (pointerId == NoPointer)
            {
                return;
            }

            pointerId = NoPointer;
            SetCursorSquash(0f);
            if (cursor != null && cursor.gameObject.activeSelf && fadeDuration > 0f && isActiveAndEnabled)
            {
                fading = true;
                fadeLeft = fadeDuration;
            }
            else
            {
                HideCursor();
            }

            Released?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pointerId != NoPointer)
            {
                return;
            }

            // Önceki dokunuşun solması kesilir; alet tam görünür, normal boyda.
            fading = false;
            SetCursorAlpha(1f);
            SetCursorSquash(0f);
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

        private void HideCursor()
        {
            fading = false;
            SetCursorAlpha(1f);
            SetCursorSquash(0f);
            KitchenUIUtil.SetActive(cursor, false);
        }

        private void SetCursorAlpha(float alpha)
        {
            if (cursor != null)
            {
                Color color = cursor.color;
                color.a = Mathf.Clamp01(alpha);
                cursor.color = color;
            }
        }
    }
}
