using CutiePie.Core.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.Core.Shop
{
    /// <summary>
    /// Sayı gösteren hap rozetlerin ortak tabanı (ör. Shop "N pasta hazır", Mutfak bekleyen sipariş sayısı).
    /// Sayıyı ve dinlenecek olayları türeyen sınıf verir; görünüm OvenReadyBadgeSettings'ten gelir. Sayı 0 ise hap gizlenir.
    /// Bu bileşen her zaman aktif kalan tutucudadır; yalnızca görsel çocuk (pill) açılıp kapanır.
    /// Hap güvenli alanın (çentik; SafeArea.GetSafeArea, editörde taklit edilebilir) dışına taşarsa ekranın içine doğru kaydırılır.
    /// Alan adları sahnelerde serileşmiştir; değiştirilirse Shop ve Kitchen bağlantıları kopar.
    /// </summary>
    public abstract class CountBadge : MonoBehaviour
    {
        [SerializeField] private OvenReadyBadgeSettings settings;

        [Tooltip("Açılıp kapanan hap: beyaz kenar Image'ı, HorizontalLayoutGroup ve ContentSizeFitter taşır.")]
        [SerializeField] private RectTransform pill;

        [SerializeField] private Image borderImage;

        [Tooltip("Yeşil iç zemin; layout dışıdır, hapa kenar kalınlığı kadar içeriden yayılır.")]
        [SerializeField] private Image backgroundImage;

        [SerializeField] private HorizontalLayoutGroup layoutGroup;

        [SerializeField] private TMP_Text label;

        [SerializeField] private LocalizedText localizedLabel;

        private Vector2 _basePosition;
        private Canvas _rootCanvas;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private bool _clampDirty;
        private LocalizationService _subscribedLocalization;

        /// <summary>Sayıya göre yerelleştirme anahtarı: 1 ise oneKey, değilse otherKey.</summary>
        public static string KeyFor(int count, string oneKey, string otherKey) => count == 1 ? oneKey : otherKey;

        private void Awake() => ApplyStyle();

        private void OnEnable()
        {
            Subscribe();

            // Dil değişince yazı genişliği değişir; güvenli alan kontrolü yeniden yapılır.
            if (GameManager.Instance != null)
            {
                _subscribedLocalization = GameManager.Instance.Localization;
                _subscribedLocalization.LanguageChanged += MarkClampDirty;
            }

            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();

            if (_subscribedLocalization != null)
            {
                _subscribedLocalization.LanguageChanged -= MarkClampDirty;
                _subscribedLocalization = null;
            }
        }

        /// <summary>Gösterilecek sayı; servis hazır değilse 0.</summary>
        protected abstract int GetCount();

        /// <summary>Sayıyı değiştiren olaylara abone olur (OnEnable).</summary>
        protected abstract void Subscribe();

        /// <summary>Subscribe'ın karşılığı (OnDisable).</summary>
        protected abstract void Unsubscribe();

        private void MarkClampDirty() => _clampDirty = true;

        /// <summary>Sayıyı sorgular, hapı gösterir/gizler ve metni günceller.</summary>
        public void Refresh()
        {
            if (pill == null)
            {
                return;
            }

            int count = GetCount();

            bool visible = count > 0 && settings != null;
            pill.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            // Hap önce açılır: LocalizedText ilk açılışta Awake/OnEnable ile metni bu anahtarla doldurur.
            localizedLabel.SetKey(KeyFor(count, settings.oneKey, settings.otherKey), count);
            _clampDirty = true;
        }

        private void LateUpdate()
        {
            if (pill == null || !pill.gameObject.activeSelf)
            {
                return;
            }

            // Cihaz döndürülünce (Landscape Left/Right) çentik diğer yana geçer; güvenli alan değişimi izlenir.
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            Rect safeArea = CurrentSafeArea();
            if (safeArea != _lastSafeArea || screenSize != _lastScreenSize)
            {
                _lastSafeArea = safeArea;
                _lastScreenSize = screenSize;
                _clampDirty = true;
            }

            if (_clampDirty)
            {
                _clampDirty = false;
                ClampToSafeArea();
            }
        }

        // Görünüm ve yerleşim değerlerini ayarlardan uygular (sahnede değer tutulmaz).
        private void ApplyStyle()
        {
            if (settings == null)
            {
                Debug.LogWarning($"[{GetType().Name}] Ayarlar (OvenReadyBadgeSettings) atanmamış; rozet gösterilmeyecek.");
                return;
            }

            if (pill == null || borderImage == null || backgroundImage == null || layoutGroup == null || label == null ||
                localizedLabel == null)
            {
                Debug.LogWarning($"[{GetType().Name}] Sahne bağlantıları eksik; rozet gösterilmeyecek.");
                settings = null;
                return;
            }

            // Hap bağlı olduğu kutunun üst kenarına bağlanır (yatay nokta: horizontalAnchor; 1 sağ köşe), ortası üst kenarda durur.
            pill.anchorMin = new Vector2(settings.horizontalAnchor, 1f);
            pill.anchorMax = new Vector2(settings.horizontalAnchor, 1f);
            pill.pivot = new Vector2(settings.horizontalAnchor, 0.5f);
            _basePosition = new Vector2(-settings.insetFromButtonRight, settings.offsetFromButtonTop);
            pill.anchoredPosition = _basePosition;
            pill.sizeDelta = new Vector2(pill.sizeDelta.x, settings.height);

            // Kenar kalınlığı + yazı boşluğu kadar iç boşluk; genişliği ContentSizeFitter yazıya göre verir.
            // Alt boşluk: çizimin alt gölge payı; yazı hapın yüzünde dikeyde ortalanır.
            int padding = Mathf.RoundToInt(settings.borderWidth + settings.horizontalPadding);
            layoutGroup.padding = new RectOffset(padding, padding, 0, Mathf.RoundToInt(settings.labelBottomPadding));

            borderImage.color = settings.borderColor;
            backgroundImage.color = settings.backgroundColor;

            RectTransform background = backgroundImage.rectTransform;
            background.anchorMin = Vector2.zero;
            background.anchorMax = Vector2.one;
            background.offsetMin = new Vector2(settings.borderWidth, settings.borderWidth);
            background.offsetMax = new Vector2(-settings.borderWidth, -settings.borderWidth);

            MakePill(borderImage, settings.height);
            MakePill(backgroundImage, settings.height - 2f * settings.borderWidth);

            if (settings.font != null)
            {
                label.font = settings.font;
            }

            label.fontSize = settings.fontSize;
            label.enableAutoSizing = false;
            label.fontStyle = settings.bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = settings.textColor;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            borderImage.raycastTarget = false;
            backgroundImage.raycastTarget = false;
        }

        /// <summary>
        /// MakePill ile çizilen hapta çizimin alt gölge payının yüksekliği (Canvas birimi). border: sprite.border
        /// (x sol, y alt, z sağ, w üst; piksel). Köşe yarıçapı height/2'ye ölçeklenir; alt+üst kenar yükseklikten büyükse
        /// Unity ikisini birlikte küçültür. Alt kenar üstten büyük değilse 0.
        /// </summary>
        public static float FaceShadowHeight(Vector4 border, float height)
        {
            if (border.x <= 0f || height <= 0f || border.y <= border.w)
            {
                return 0f;
            }

            float drawScale = height * 0.5f / border.x;
            float drawnVertical = (border.y + border.w) * drawScale;
            float shrink = drawnVertical > height ? height / drawnVertical : 1f;
            return (border.y - border.w) * drawScale * shrink;
        }

        // Kök Canvas (önbellekli) ve onun piksel alanındaki güvenli alan (taklit dahil).
        private Canvas RootCanvas()
        {
            if (_rootCanvas == null && pill != null)
            {
                Canvas canvas = pill.GetComponentInParent<Canvas>();
                _rootCanvas = canvas != null ? canvas.rootCanvas : null;
            }

            return _rootCanvas;
        }

        private Rect CurrentSafeArea()
        {
            Canvas root = RootCanvas();
            return SafeArea.GetSafeArea(root != null ? root.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height));
        }

        // Sliced sprite'ın köşe yarıçapını yüksekliğin yarısına eşitler (tam yuvarlak uçlu hap).
        private static void MakePill(Image image, float height)
        {
            if (image.sprite == null || height <= 0f)
            {
                return;
            }

            float borderPixels = image.sprite.border.x;
            float pixelsPerUnit = image.pixelsPerUnit;
            if (borderPixels > 0f && pixelsPerUnit > 0f)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = borderPixels / (height * 0.5f) / pixelsPerUnit;
            }
        }

        // Hap güvenli alan dışına taşıyorsa (ör. 20:9 çentik) ekranın içine doğru kaydırır.
        private void ClampToSafeArea()
        {
            pill.anchoredPosition = _basePosition;
            LayoutRebuilder.ForceRebuildLayoutImmediate(pill);

            Canvas root = RootCanvas();
            if (root == null)
            {
                return;
            }

            Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            float scale = root.scaleFactor > 0f ? root.scaleFactor : 1f;

            var corners = new Vector3[4];
            pill.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);

            Rect safe = SafeArea.GetSafeArea(root.pixelRect);
            float margin = settings.safeAreaMargin * scale;
            Vector2 shift = Vector2.zero;

            if (max.x > safe.xMax - margin)
            {
                shift.x = safe.xMax - margin - max.x;
            }
            else if (min.x < safe.xMin + margin)
            {
                shift.x = safe.xMin + margin - min.x;
            }

            if (max.y > safe.yMax - margin)
            {
                shift.y = safe.yMax - margin - max.y;
            }
            else if (min.y < safe.yMin + margin)
            {
                shift.y = safe.yMin + margin - min.y;
            }

            if (shift != Vector2.zero)
            {
                pill.anchoredPosition = _basePosition + shift / scale;
            }
        }
    }
}
