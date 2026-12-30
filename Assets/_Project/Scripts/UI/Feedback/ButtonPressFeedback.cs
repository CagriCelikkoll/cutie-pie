using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// G43 düğmeye basma efekti: basınca küçülür, bırakınca hafifçe taşarak eski boyuna döner. Gerçek zamanlıdır
    /// (Mola ve rehber timeScale 0 iken de oynar). Düğme (Selectable) pasifse tepki vermez; basılıyken pasifleşirse geri döner.
    /// Bileşen sürükleme arayüzü UYGULAMAZ: uygulasaydı ScrollRect'in ve sürüklenebilir kartların sürüklemesini çalardı.
    /// Basılıyken sürükleme başlarsa (kaydırma), parmak düğmeden çıkarsa veya düğme kapanırsa taşmadan eski boyuna döner.
    /// Ölçek LateUpdate'te, o karede başka bir kodun yazdığı ölçeğin üstüne çarpılarak uygulanır; böylece kodla nabız atan
    /// düğmelerle (ör. "Mutfağa git", "Topla") birlikte çalışır. Boştayken hiçbir şey yazmaz.
    /// Dokunma alanı sabittir: düğmenin ilk çocuğu olan görünmez PressHitArea küçülme çarpanının tersiyle ölçeklenir, böylece
    /// basılmamış boydaki alan dokunuş almaya devam eder (kenara kısa basınca tıklama kaybolmaz); yalnızca görsel küçülür.
    /// Alan prefab'da yoksa (elle eklenmiş bileşen) Awake'te oluşturulur.
    /// UIBuilderKit.AddButton yeni düğmelere ekler; var olan prefab'lara "Cutie Pie/UI/Geri Bildirim/Düğme Basma Efektini Kur".
    /// Görünmez düğmelere (ör. rehberin "dokun, geç" alanı TapArea) eklenmez.
    /// </summary>
    [DisallowMultipleComponent]
    public class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        /// <summary>Dokunma alanı çocuğunun adı (builder ve çalışma anı aynı adı kullanır).</summary>
        public const string HitAreaName = "PressHitArea";

        [SerializeField] private UIFeedbackSettings settings;

        [Tooltip("Ölçeklenen nesne; boşsa bu nesne.")]
        [SerializeField] private Transform target;

        [Tooltip("Basılmamış boyda kalan görünmez dokunma alanı (bu nesnenin çocuğu); builder kurar, yoksa Awake'te oluşur.")]
        [SerializeField] private PressHitArea hitArea;

        private enum Phase
        {
            Idle,
            Pressed,
            Releasing
        }

        private Selectable selectable;
        private Phase phase = Phase.Idle;
        private PointerEventData pressData;
        private int pressPointerId;

        // Uygulanan çarpan (1 = boy değişmedi); bırakınca dönüşün başladığı çarpan ve taşma ölçeği.
        private float factor = 1f;
        private float releaseFrom = 1f;
        private float releaseOvershoot = 1f;
        private float releaseElapsed;

        // Çarpanın uygulandığı taban ölçek ve en son yazılan ölçek: ikisi farklıysa o karede başka bir kod ölçeği yazmıştır.
        private Vector3 baseScale;
        private Vector3 lastWritten;
        private bool hasWritten;

        /// <summary>Builder çağırır: ayarları (ve gerekiyorsa hedefi) verir.</summary>
        public void Configure(UIFeedbackSettings feedbackSettings, Transform scaleTarget = null)
        {
            settings = feedbackSettings;
            target = scaleTarget;
        }

        private Transform Target => target != null ? target : transform;

        // Dokunma alanı yalnızca düğmenin kendisi ölçeklenirken gerekir (görsel bir alt nesne ölçekleniyorsa alan zaten sabittir).
        private bool CompensatesHitArea => hitArea != null && Target == transform;

        /// <summary>
        /// parent'ın ilk çocuğu olarak ona yayılan görünmez dokunma alanını oluşturur (builder ve çalışma anı ortak kullanır).
        /// </summary>
        public static PressHitArea CreateHitArea(RectTransform parent)
        {
            // CanvasRenderer baştan eklenir: GraphicRaycaster her Graphic'te onu okur.
            var go = new GameObject(HitAreaName, typeof(RectTransform), typeof(CanvasRenderer));
            var tf = (RectTransform)go.transform;
            tf.SetParent(parent, false);
            tf.SetAsFirstSibling();
            tf.anchorMin = Vector2.zero;
            tf.anchorMax = Vector2.one;
            tf.pivot = new Vector2(0.5f, 0.5f);
            tf.offsetMin = tf.offsetMax = Vector2.zero;

            PressHitArea area = go.AddComponent<PressHitArea>();
            area.raycastTarget = true;
            return area;
        }

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
            if (hitArea == null && target == null && transform is RectTransform rect)
            {
                hitArea = CreateHitArea(rect);
            }
        }

        private void OnDisable()
        {
            // Düğme basılıyken kapanırsa (ör. "Devam et" kartı kapatır) bir sonraki açılışta küçük kalmasın.
            if (hasWritten)
            {
                Target.localScale = baseScale;
            }

            SetHitAreaFactor(1f);
            ResetState();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (settings == null || phase == Phase.Pressed || eventData.button != PointerEventData.InputButton.Left ||
                !IsInteractable())
            {
                return;
            }

            pressData = eventData;
            pressPointerId = eventData.pointerId;
            phase = Phase.Pressed;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (phase == Phase.Pressed && eventData.pointerId == pressPointerId)
            {
                Release(true);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (phase == Phase.Pressed && eventData.pointerId == pressPointerId)
            {
                Release(false);
            }
        }

        private void LateUpdate()
        {
            if (phase == Phase.Idle || settings == null)
            {
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            if (phase == Phase.Pressed)
            {
                // Kaydırma başladıysa ya da düğme bu arada pasifleştiyse basış iptal: taşmadan döner.
                if ((pressData != null && pressData.dragging) || !IsInteractable())
                {
                    Release(false);
                }
                else
                {
                    factor = FeedbackMath.StepPress(factor, settings.buttonPressedScale, settings.buttonPressDuration, deltaTime);
                }
            }

            if (phase == Phase.Releasing)
            {
                releaseElapsed += deltaTime;
                float t = settings.buttonReleaseDuration > 0f ? releaseElapsed / settings.buttonReleaseDuration : 1f;
                factor = FeedbackMath.ReleaseScale(t, releaseFrom, releaseOvershoot);
                if (t >= 1f)
                {
                    phase = Phase.Idle;
                }
            }

            Apply();
        }

        private void Release(bool overshoot)
        {
            phase = Phase.Releasing;
            pressData = null;
            releaseFrom = factor;
            releaseOvershoot = overshoot && settings != null ? settings.buttonReleaseOvershoot : 1f;
            releaseElapsed = 0f;
        }

        // Çarpanı, o karedeki taban ölçeğin üstüne yazar. Efekt bitince taban ölçek aynen geri kalır.
        private void Apply()
        {
            Transform tf = Target;
            Vector3 current = tf.localScale;
            if (!hasWritten || current != lastWritten)
            {
                baseScale = current;
            }

            if (phase == Phase.Idle)
            {
                tf.localScale = baseScale;
                SetHitAreaFactor(1f);
                ResetState();
                return;
            }

            lastWritten = baseScale * factor;
            tf.localScale = lastWritten;
            SetHitAreaFactor(factor);
            hasWritten = true;
        }

        // Dokunma alanı düğmenin küçülme / taşma çarpanının tersiyle ölçeklenir: dünyadaki boyu basılmamış düğmeyle aynı kalır.
        // Başka kodun yazdığı ölçek (ör. nabız) telafi edilmez; alan o boyla birlikte değişir (efekt yokken olduğu gibi).
        private void SetHitAreaFactor(float appliedFactor)
        {
            if (!CompensatesHitArea)
            {
                return;
            }

            Vector3 scale = appliedFactor > 0f ? Vector3.one / appliedFactor : Vector3.one;
            if (hitArea.rectTransform.localScale != scale)
            {
                hitArea.rectTransform.localScale = scale;
            }
        }

        private void ResetState()
        {
            phase = Phase.Idle;
            pressData = null;
            factor = 1f;
            hasWritten = false;
        }

        private bool IsInteractable() => selectable == null || selectable.IsInteractable();
    }
}
