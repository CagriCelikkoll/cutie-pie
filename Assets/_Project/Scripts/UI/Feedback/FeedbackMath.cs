using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// G43 geri bildirim efektlerinin saf hesapları (sahne, zaman ve rastgelelik kullanmaz; EditMode testleri FeedbackMathTests'te).
    /// </summary>
    public static class FeedbackMath
    {
        // ------------------------------------------------------------------ Düğme

        /// <summary>
        /// Basılıyken ölçek çarpanı: current'tan pressed'e duration sürede sabit hızla ilerler (duration 0 ise hemen varır).
        /// </summary>
        public static float StepPress(float current, float pressed, float duration, float deltaTime)
        {
            if (duration <= 0f)
            {
                return pressed;
            }

            // Tam yol (1 → pressed) duration'da alınır; yarıda bırakılmış basıştan devam ederken de aynı hız.
            float speed = Mathf.Abs(1f - pressed) / duration;
            return Mathf.MoveTowards(current, pressed, speed * deltaTime);
        }

        /// <summary>
        /// Bırakınca ölçek çarpanı. t: 0..1 (bırakmadan beri geçen süre / dönme süresi). İlk yarıda from'dan overshoot'a,
        /// ikinci yarıda overshoot'tan 1'e yumuşakça gider; overshoot 1 ise doğrudan 1'e döner. t ≥ 1'de tam 1.
        /// </summary>
        public static float ReleaseScale(float t, float from, float overshoot)
        {
            if (t >= 1f)
            {
                return 1f;
            }

            t = Mathf.Max(0f, t);
            if (Mathf.Approximately(overshoot, 1f))
            {
                return Mathf.Lerp(from, 1f, SmoothStep(t));
            }

            return t < 0.5f
                ? Mathf.Lerp(from, overshoot, SmoothStep(t * 2f))
                : Mathf.Lerp(overshoot, 1f, SmoothStep((t - 0.5f) * 2f));
        }

        // ------------------------------------------------------------------ Round sonu konfetisi

        /// <summary>
        /// Round sonunda patlayacak konfeti adedi: tüm yıldızlar (stars ≥ maxStars, maxStars &gt; 0) veya yeni rekor varsa
        /// normalCount, ikisi birden varsa bigCount; hiçbiri yoksa 0.
        /// </summary>
        public static int RoundEndConfettiCount(int stars, int maxStars, bool newRecord, int normalCount, int bigCount)
        {
            bool allStars = maxStars > 0 && stars >= maxStars;
            if (allStars && newRecord)
            {
                return Mathf.Max(0, bigCount);
            }

            return allStars || newRecord ? Mathf.Max(0, normalCount) : 0;
        }

        /// <summary>Round sonu ekranındaki "Yeni rekor!" rozetiyle aynı kural: önceki rekor varken skor veya yıldız rekoru.</summary>
        public static bool IsNewRecord(bool hadPreviousRecord, bool isNewBestScore, bool isNewBestStars) =>
            hadPreviousRecord && (isNewBestScore || isNewBestStars);

        // ------------------------------------------------------------------ Konfeti parçası

        /// <summary>Yukarıdan (0°) sağa pozitif, sola negatif açıyla (derece) verilen yönde speed büyüklüğünde hız.</summary>
        public static Vector2 LaunchVelocity(float angleFromUpDegrees, float speed)
        {
            float radians = angleFromUpDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * speed;
        }

        /// <summary>Bir adımda hız: hava direnci (drag, saniyede oransal) ve yerçekimi (aşağı) uygulanır.</summary>
        public static Vector2 StepVelocity(Vector2 velocity, float gravity, float drag, float deltaTime)
        {
            float damping = 1f / (1f + Mathf.Max(0f, drag) * deltaTime);
            velocity *= damping;
            velocity.y -= gravity * deltaTime;
            return velocity;
        }

        /// <summary>Ömrün son fadeDuration saniyesinde 1'den 0'a inen saydamlık çarpanı; ömür bittiyse 0.</summary>
        public static float FadeAlpha(float age, float lifetime, float fadeDuration)
        {
            if (age >= lifetime)
            {
                return 0f;
            }

            float remaining = lifetime - age;
            return fadeDuration > 0f && remaining < fadeDuration ? remaining / fadeDuration : 1f;
        }

        private static float SmoothStep(float t) => t * t * (3f - 2f * t);
    }
}
