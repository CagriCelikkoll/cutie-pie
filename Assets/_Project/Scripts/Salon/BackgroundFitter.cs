using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Salon arka planı: SalonSettings.backgroundSprite'ı kameranın görüş alanını tamamen kaplayacak şekilde
    /// ölçekler; SalonSettings.backgroundFocus noktası (kapı) oynanışla olabildiğince hizalı kalır. Ekran oranı görselden genişse (ör. 20:9 telefon) üst/alt kırpılır,
    /// darsa yanlar kırpılır; boşluk kalmaz. Ekran boyutu veya kamera değişince yeniden sığdırılır.
    /// Görsel atanmamışsa hiçbir şey çizilmez.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BackgroundFitter : MonoBehaviour
    {
        [SerializeField] private SalonSettings settings;

        [Tooltip("Boşsa MainCamera kullanılır.")]
        [SerializeField] private Camera targetCamera;

        private SpriteRenderer spriteRenderer;
        private int lastScreenWidth;
        private int lastScreenHeight;
        private float lastOrthoSize;
        private Vector3 lastCameraPosition;

        private void Start()
        {
            Fit();
        }

        private void LateUpdate()
        {
            Camera cam = GetCamera();
            if (cam == null)
            {
                return;
            }

            if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight
                || !Mathf.Approximately(cam.orthographicSize, lastOrthoSize) || cam.transform.position != lastCameraPosition)
            {
                Fit();
            }
        }

        /// <summary>Görseli atar ve kamerayı kaplayacak şekilde sığdırır (kurucu editörde de çağırır).</summary>
        public void Fit()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            Sprite sprite = settings != null ? settings.backgroundSprite : null;
            spriteRenderer.sprite = sprite;
            spriteRenderer.color = Color.white;
            spriteRenderer.drawMode = SpriteDrawMode.Simple;
            spriteRenderer.sortingOrder = SalonSortOrder.Background;
            spriteRenderer.enabled = sprite != null;

            Camera cam = GetCamera();
            if (sprite == null || cam == null || !cam.orthographic)
            {
                return;
            }

            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
            lastOrthoSize = cam.orthographicSize;
            lastCameraPosition = cam.transform.position;

            float viewHeight = cam.orthographicSize * 2f;
            float viewWidth = viewHeight * cam.aspect;
            Vector2 size = sprite.bounds.size;
            if (size.x <= Mathf.Epsilon || size.y <= Mathf.Epsilon)
            {
                return;
            }

            // Kaplama: iki oranın büyüğü (görsel ekrandan taşabilir, boşluk kalmaz).
            float scale = Mathf.Max(viewWidth / size.x, viewHeight / size.y);
            transform.localScale = new Vector3(scale, scale, 1f);

            Vector3 camPos = cam.transform.position;
            Vector3 offset = sprite.bounds.center * scale;
            Vector2 shift = GetFocusShift(size, scale, new Vector2(viewWidth, viewHeight));
            transform.position = new Vector3(camPos.x - offset.x + shift.x, camPos.y - offset.y + shift.y, transform.position.z);
        }

        // Görsel tasarım boyundan büyük çizilince odak (kapı eşiği) kayar; taşma payı kadar geri kaydırılır, boşluk kalmaz.
        private Vector2 GetFocusShift(Vector2 size, float scale, Vector2 view)
        {
            Vector2 design = settings.designViewSize;
            float designScale = Mathf.Max(design.x / size.x, design.y / size.y);
            if (designScale <= Mathf.Epsilon)
            {
                return Vector2.zero;
            }

            Vector2 shift = settings.backgroundFocus * (1f - scale / designScale);
            Vector2 slack = Vector2.Max(Vector2.zero, (size * scale - view) * 0.5f);
            return new Vector2(Mathf.Clamp(shift.x, -slack.x, slack.x), Mathf.Clamp(shift.y, -slack.y, slack.y));
        }

        private Camera GetCamera() => targetCamera != null ? targetCamera : Camera.main;
    }
}
