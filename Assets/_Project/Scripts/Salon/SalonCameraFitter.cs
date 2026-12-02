using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Salon kamerasını, SalonSettings.designViewSize alanı (19.2 x 10.8 birim) her ekran oranında tamamen görünecek
    /// şekilde ayarlar. 16:9 ve daha geniş ekranda yükseklik sabittir; dar ekranda (ör. 4:3) görüş alanı büyür.
    /// BackgroundFitter kamera değişince arka planı yeniden sığdırır.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Camera))]
    public class SalonCameraFitter : MonoBehaviour
    {
        [SerializeField] private SalonSettings settings;

        private Camera cam;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            Fit();
        }

        private void Update() => Fit();

        private void Fit()
        {
            if (settings == null || cam.aspect <= Mathf.Epsilon)
            {
                return;
            }

            Vector2 half = settings.designViewSize * 0.5f;
            float target = Mathf.Max(half.y, half.x / cam.aspect);
            if (!Mathf.Approximately(cam.orthographicSize, target))
            {
                cam.orthographicSize = target;
            }
        }
    }
}
