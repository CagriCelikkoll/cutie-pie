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
    /// UIBuilderKit.AddButton yeni düğmelere ekler; var olan prefab'lara "Cutie Pie/UI/Geri Bildirim/Düğme Basma Efektini Kur".
    /// </summary>
    [DisallowMultipleComponent]
    public class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private UIFeedbackSettings settings;

        [Tooltip("Ölçeklenen nesne; boşsa bu nesne.")]
        [SerializeField] private Transform target;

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

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
        }

        private void OnDisable()
        {
            // Düğme basılıyken kapanırsa (ör. "Devam et" kartı kapatır) bir sonraki açılışta küçük kalmasın.
            if (hasWritten)
            {
                Target.localScale = baseScale;
            }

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
                ResetState();
                return;
            }

            lastWritten = baseScale * factor;
            tf.localScale = lastWritten;
            hasWritten = true;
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
