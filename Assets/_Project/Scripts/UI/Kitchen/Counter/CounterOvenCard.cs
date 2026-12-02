using System;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Tezgâhın sağındaki fırın sırasında tek fırın (G24). Yalnızca görünümdür; servis çağrılarını CounterPanel yapar.
    /// Görünümler: Boş, Pişiyor (tarif adı + dk:sn + ilerleme çubuğu), Hazır, Kilitli (opak, gri; dokununca UnlockClicked).
    /// Kalıp sürüklenirken boş fırın kartı parlar (SetHover). Eski fırın ekranının OvenCard'ından bağımsızdır.
    /// </summary>
    public class CounterOvenCard : MonoBehaviour
    {
        public enum View
        {
            None = 0,
            Locked = 1,
            Empty = 2,
            Baking = 3,
            Ready = 4
        }

        private const string KeyName = "kitchen.counter.oven.name";
        private const string KeyEmpty = "kitchen.counter.oven.empty";
        private const string KeyReady = "kitchen.counter.oven.ready";
        private const string KeyLocked = "kitchen.counter.oven.locked";

        [SerializeField] private CounterSettings settings;

        [Tooltip("Kartın tamamı; yalnızca kilitliyken basılabilir.")]
        [SerializeField] private Button button;

        [Tooltip("Kartın zemini; rengi duruma göre değişir.")]
        [SerializeField] private Image background;

        [Tooltip("Kart her görünümde opaktır (alfa 1).")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Tooltip("Tarifin simgesi; boş ve kilitli fırında gizlenir.")]
        [SerializeField] private Image icon;

        [Tooltip("Fırın çizimi; prefab'daki sprite açık fırındır.")]
        [SerializeField] private Image ovenImage;

        [Tooltip("Kilitli fırının gri çizimi; boşsa çizim değişmez.")]
        [SerializeField] private Sprite lockedOvenSprite;

        [Tooltip("Fırının içindeki ışık (G26); yalnızca pişerken görünür.")]
        [SerializeField] private GameObject ovenLight;

        [Tooltip("Pasta görsellerinin eşlemesi (cakeSprites).")]
        [SerializeField] private CakeCabinetSettings cabinetSettings;

        [SerializeField] private LocalizedText titleText;
        [SerializeField] private LocalizedText statusText;

        [Header("Pişiyor")]
        [SerializeField] private GameObject bakingGroup;
        [SerializeField] private TMP_Text countdownText;

        [Tooltip("İlerleme çubuğunun dolgusu; genişliği anchorMax.x ile ayarlanır.")]
        [SerializeField] private RectTransform progressFill;

        [Tooltip("Kalıp boş fırının üstündeyken görünen çerçeve (nesne açık, bileşen kapalı kaydedilir).")]
        [SerializeField] private Image hoverFrame;

        /// <summary>Kilitli fırına dokunuldu.</summary>
        public event Action<CounterOvenCard> UnlockClicked;

        private Sprite placeholderSprite;
        private Color placeholderColor;
        private Sprite ovenSprite;
        private TMP_Text titleLabel;
        private TMP_Text statusLabel;
        private Color titleColor;
        private Color statusColor;
        private bool defaultsCaptured;
        private int shownCountdown = -1;

        public int Index { get; private set; }

        public View CurrentView { get; private set; } = View.None;

        /// <summary>Kartın gösterdiği tarif (pişiyor/hazır); yoksa null.</summary>
        public RecipeData Recipe { get; private set; }

        private void Awake()
        {
            CaptureDefaults();
            if (button != null)
            {
                button.onClick.AddListener(HandleClicked);
            }
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClicked);
            }
        }

        /// <summary>Kartı fırın indeksine bağlar (başlık "Fırın 1" gibi 1'den başlar).</summary>
        public void Bind(int ovenIndex)
        {
            CaptureDefaults();
            Index = ovenIndex;
            KitchenUIUtil.SetKey(titleText, KeyName, ovenIndex + 1);
        }

        /// <summary>Görünümü uygular; görünüm ve tarif aynıysa yalnızca geri sayımı günceller.</summary>
        public void Apply(View view, RecipeData recipe, float remainingSeconds)
        {
            if (view != CurrentView || recipe != Recipe)
            {
                SetView(view, recipe);
            }

            if (view == View.Baking && recipe != null)
            {
                SetCountdown(remainingSeconds, recipe.bakeSeconds);
            }
        }

        /// <summary>Ekran noktası kartın üstünde mi (Overlay Canvas'ta camera null).</summary>
        public bool ContainsScreenPoint(Vector2 screenPoint, Camera eventCamera) =>
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, screenPoint, eventCamera);

        public void SetHover(bool hover)
        {
            if (hoverFrame != null && hoverFrame.enabled != hover)
            {
                hoverFrame.enabled = hover;
            }
        }

        // ------------------------------------------------------------------ İç işler

        private void SetView(View view, RecipeData recipe)
        {
            CaptureDefaults();
            CurrentView = view;
            Recipe = recipe;
            shownCountdown = -1;

            bool hasRecipe = (view == View.Baking || view == View.Ready) && recipe != null;
            KitchenUIUtil.SetActive(icon, hasRecipe);
            if (hasRecipe)
            {
                KitchenUIUtil.SetIcon(icon, KitchenUIUtil.GetCakeSprite(recipe, cabinetSettings), placeholderSprite, placeholderColor);
            }

            KitchenUIUtil.SetActive(ovenLight, view == View.Baking);
            KitchenUIUtil.SetActive(bakingGroup, view == View.Baking);
            SetHover(false);

            switch (view)
            {
                case View.Locked:
                    KitchenUIUtil.SetKey(statusText, KeyLocked);
                    break;
                case View.Baking:
                    KitchenUIUtil.SetKey(statusText, recipe != null ? recipe.nameKey : KeyEmpty);
                    break;
                case View.Ready:
                    KitchenUIUtil.SetKey(statusText, KeyReady);
                    break;
                default:
                    KitchenUIUtil.SetKey(statusText, KeyEmpty);
                    break;
            }

            if (settings == null)
            {
                return;
            }

            bool locked = view == View.Locked;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            if (background != null)
            {
                Color color = locked ? settings.ovenLockedColor
                    : view == View.Baking ? settings.ovenBakingColor
                    : view == View.Ready ? settings.ovenReadyColor
                    : settings.ovenEmptyColor;
                color.a = 1f;
                background.color = color;
            }

            if (ovenImage != null && lockedOvenSprite != null)
            {
                ovenImage.sprite = locked ? lockedOvenSprite : ovenSprite;
            }

            SetTextColor(titleLabel, locked ? settings.ovenLockedTextColor : titleColor);
            SetTextColor(statusLabel, locked ? settings.ovenLockedTextColor : statusColor);
        }

        private static void SetTextColor(TMP_Text label, Color color)
        {
            if (label != null)
            {
                label.color = color;
            }
        }

        private void SetCountdown(float remainingSeconds, int totalSeconds)
        {
            int seconds = KitchenUIUtil.ToCountdownSeconds(remainingSeconds);
            if (countdownText != null && seconds != shownCountdown)
            {
                shownCountdown = seconds;
                countdownText.text = KitchenUIUtil.FormatCountdown(seconds);
            }

            if (progressFill != null)
            {
                float progress = totalSeconds > 0 ? 1f - Mathf.Clamp01(remainingSeconds / totalSeconds) : 1f;
                Vector2 max = progressFill.anchorMax;
                if (!Mathf.Approximately(max.x, progress))
                {
                    progressFill.anchorMax = new Vector2(progress, max.y);
                }
            }
        }

        private void HandleClicked()
        {
            if (CurrentView == View.Locked)
            {
                UnlockClicked?.Invoke(this);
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
                placeholderSprite = icon.sprite;
                placeholderColor = icon.color;
            }

            if (ovenImage != null)
            {
                ovenSprite = ovenImage.sprite;
            }

            titleLabel = titleText != null ? titleText.GetComponent<TMP_Text>() : null;
            statusLabel = statusText != null ? statusText.GetComponent<TMP_Text>() : null;
            titleColor = titleLabel != null ? titleLabel.color : Color.black;
            statusColor = statusLabel != null ? statusLabel.color : Color.black;
        }
    }
}
