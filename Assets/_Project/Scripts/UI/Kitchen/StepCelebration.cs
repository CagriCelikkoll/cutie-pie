using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Mutfakta adım bitince çıkan kısa kutlama: "Oldu!" yazısı, birkaç parıltı ve pastanın / kasenin hafif zıplaması.
    /// Tezgâh, Süsle/Dilimle ve özel sipariş ekranlarının prefab'ında birer tane durur (StepCelebrationUIBuilder kurar).
    /// En çok CounterSettings.celebrationDuration sürer ve hiçbir dokunuşu kesmez; oyuncu beklemeden devam eder.
    /// Parıltılar Şule'nin ConfettiBurst havuzundan gelir ve ekran açılınca hazırlanır: kutlama anında nesne üretilmez.
    /// SetPulse, hazır olan İleri / Tamam düğmesine nabız verir. Ölçek Update'te yazılır; ButtonPressFeedback basma
    /// çarpanını LateUpdate'te bunun üstüne uyguladığı için ikisi aynı düğmede çakışmaz.
    /// Süreler gerçek zamanlıdır.
    /// </summary>
    public class StepCelebration : MonoBehaviour
    {
        [SerializeField] private CounterSettings settings;

        [Tooltip("\"Oldu!\" yazısının kutusu; kapalı kaydedilir, tıklama almaz.")]
        [SerializeField] private RectTransform label;

        [SerializeField] private CanvasGroup labelGroup;

        [Tooltip("Parıltı katmanı (ayarı: Data/Tezgah/StepSparkleSettings.asset).")]
        [SerializeField] private ConfettiBurst sparkles;

        [Tooltip("Yazının, kutlanan nesnenin merkezine göre yeri (tasarım alanı pikseli).")]
        [SerializeField] private Vector2 labelOffset;

        private bool playing;
        private float elapsed;
        private Transform origin;
        private Transform bounceTarget;
        private Transform pulseTarget;
        private float pulseTime;

        /// <summary>Kutlama sürüyor mu.</summary>
        public bool IsPlaying => playing;

        /// <summary>Nabız atan düğme; yoksa null.</summary>
        public Transform PulseTarget => pulseTarget;

        /// <summary>İlerleme olmadan ipucu çıkana kadar geçen süre (saniye); ayar yoksa 0 (ipucu yok).</summary>
        public float IdleHintDelay => settings != null ? settings.idleHintDelay : 0f;

        private void Awake() => HideLabel();

        private void OnDisable()
        {
            Stop();
            SetPulse(null);
        }

        /// <summary>Parıltıları önceden üretir (ekran açılırken çağrılır).</summary>
        public void Prepare()
        {
            if (sparkles != null && settings != null)
            {
                sparkles.Prewarm(settings.celebrationSparkles);
            }
        }

        /// <summary>Kutlamayı target'ın üstünde baştan oynatır (target kayarsa yazı onunla gider); bounce verilirse o nesne hafifçe zıplar.</summary>
        public void Play(Transform target, Transform bounce = null)
        {
            if (settings == null || label == null || target == null || !isActiveAndEnabled)
            {
                return;
            }

            Stop();
            playing = true;
            elapsed = 0f;
            origin = target;
            bounceTarget = bounce;
            KitchenUIUtil.SetActive(label, true);
            Apply();
            if (sparkles != null)
            {
                sparkles.Play(label, settings.celebrationSparkles);
            }
        }

        /// <summary>Kutlamayı hemen bitirir; zıplayan nesne kendi boyuna döner.</summary>
        public void Stop()
        {
            if (bounceTarget != null)
            {
                bounceTarget.localScale = Vector3.one;
                bounceTarget = null;
            }

            if (!playing)
            {
                return;
            }

            playing = false;
            HideLabel();
            if (sparkles != null)
            {
                sparkles.Clear();
            }
        }

        /// <summary>Düğmeye nabız verir; null nabzı durdurur ve düğmeyi kendi boyuna getirir.</summary>
        public void SetPulse(Transform target)
        {
            if (pulseTarget == target)
            {
                return;
            }

            if (pulseTarget != null)
            {
                pulseTarget.localScale = Vector3.one;
            }

            pulseTarget = target;
            pulseTime = 0f;
        }

        private void Update()
        {
            if (settings == null)
            {
                return;
            }

            if (playing)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= settings.celebrationDuration)
                {
                    Stop();
                }
                else
                {
                    Apply();
                }
            }

            if (pulseTarget != null)
            {
                pulseTime += Time.unscaledDeltaTime;

                // 1 → tepe → 1 (boy hiç 1'in altına inmez).
                float wave = (1f - Mathf.Cos(pulseTime * settings.nextPulsesPerSecond * 2f * Mathf.PI)) * 0.5f;
                pulseTarget.localScale = Vector3.one * Mathf.Lerp(1f, settings.nextPulseScale, wave);
            }
        }

        // Yazı hafif taşarak belirir, sonda solar; zıplama yarım sinüstür.
        private void Apply()
        {
            if (origin != null)
            {
                Vector2 center = label.parent.InverseTransformPoint(origin.position);
                label.localPosition = center + labelOffset;
            }

            float popIn = Mathf.Max(0.01f, settings.celebrationPopDuration);
            float t = Mathf.Clamp01(elapsed / popIn);
            float scale = t < 1f ? Mathf.Lerp(0.5f, settings.celebrationPopScale, t)
                : Mathf.Lerp(settings.celebrationPopScale, 1f, Mathf.Clamp01((elapsed - popIn) / popIn));
            label.localScale = Vector3.one * scale;
            if (labelGroup != null)
            {
                float left = settings.celebrationDuration - elapsed;
                labelGroup.alpha = Mathf.Clamp01(left / Mathf.Max(0.01f, settings.celebrationFadeDuration));
            }

            if (bounceTarget != null)
            {
                float b = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, settings.celebrationBounceDuration));
                bounceTarget.localScale = Vector3.one * Mathf.Lerp(1f, settings.celebrationBounceScale, Mathf.Sin(b * Mathf.PI));
            }
        }

        private void HideLabel() => KitchenUIUtil.SetActive(label, false);
    }
}
