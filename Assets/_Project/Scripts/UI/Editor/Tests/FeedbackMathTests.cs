using NUnit.Framework;
using UnityEngine;

namespace CutiePie.UI.Editor.Tests
{
    /// <summary>
    /// G43a: düğmeye basma efekti ve konfetinin saf hesapları (FeedbackMath). Edit Mode testleridir
    /// (Window › General › Test Runner › EditMode); sahne, prefab ve kayıt kullanmazlar.
    /// </summary>
    public class FeedbackMathTests
    {
        private const float Epsilon = 0.0001f;
        private const int Normal = 60;
        private const int Big = 90;

        // ------------------------------------------------------------------ Düğme

        [Test]
        public void StepPress_ReachesPressedScaleInDuration()
        {
            float factor = 1f;
            for (int i = 0; i < 10; i++)
            {
                factor = FeedbackMath.StepPress(factor, 0.9f, 0.1f, 0.01f);
            }

            Assert.AreEqual(0.9f, factor, Epsilon);
        }

        [Test]
        public void StepPress_HalfwayAfterHalfDuration()
        {
            Assert.AreEqual(0.95f, FeedbackMath.StepPress(1f, 0.9f, 0.1f, 0.05f), Epsilon);
        }

        [Test]
        public void StepPress_NeverOvershootsPressedScale()
        {
            Assert.AreEqual(0.9f, FeedbackMath.StepPress(1f, 0.9f, 0.1f, 5f), Epsilon);
        }

        [Test]
        public void StepPress_ZeroDurationJumpsToPressed()
        {
            Assert.AreEqual(0.9f, FeedbackMath.StepPress(1f, 0.9f, 0f, 0.01f), Epsilon);
        }

        [Test]
        public void ReleaseScale_StartsAtFromAndEndsAtOne()
        {
            Assert.AreEqual(0.92f, FeedbackMath.ReleaseScale(0f, 0.92f, 1.05f), Epsilon);
            Assert.AreEqual(1f, FeedbackMath.ReleaseScale(1f, 0.92f, 1.05f), Epsilon);
            Assert.AreEqual(1f, FeedbackMath.ReleaseScale(3f, 0.92f, 1.05f), Epsilon);
        }

        [Test]
        public void ReleaseScale_PeaksAtOvershootHalfway()
        {
            Assert.AreEqual(1.05f, FeedbackMath.ReleaseScale(0.5f, 0.92f, 1.05f), Epsilon);
        }

        [Test]
        public void ReleaseScale_WithoutOvershootStaysBetweenFromAndOne()
        {
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                float scale = FeedbackMath.ReleaseScale(t, 0.92f, 1f);
                Assert.GreaterOrEqual(scale, 0.92f - Epsilon);
                Assert.LessOrEqual(scale, 1f + Epsilon);
            }
        }

        [Test]
        public void ReleaseScale_NegativeTimeIsClampedToStart()
        {
            Assert.AreEqual(0.92f, FeedbackMath.ReleaseScale(-1f, 0.92f, 1.05f), Epsilon);
        }

        // ------------------------------------------------------------------ Round sonu konfetisi

        [Test]
        public void ConfettiCount_NoneWithoutAllStarsOrRecord()
        {
            Assert.AreEqual(0, FeedbackMath.RoundEndConfettiCount(2, 3, false, Normal, Big));
            Assert.AreEqual(0, FeedbackMath.RoundEndConfettiCount(0, 3, false, Normal, Big));
        }

        [Test]
        public void ConfettiCount_NormalForAllStarsOnly()
        {
            Assert.AreEqual(Normal, FeedbackMath.RoundEndConfettiCount(3, 3, false, Normal, Big));
        }

        [Test]
        public void ConfettiCount_NormalForRecordOnly()
        {
            Assert.AreEqual(Normal, FeedbackMath.RoundEndConfettiCount(1, 3, true, Normal, Big));
        }

        [Test]
        public void ConfettiCount_BigForAllStarsAndRecord()
        {
            Assert.AreEqual(Big, FeedbackMath.RoundEndConfettiCount(3, 3, true, Normal, Big));
        }

        [Test]
        public void ConfettiCount_NoStarsInRowMeansNoAllStars()
        {
            // Yıldız satırı yoksa (maxStars 0) "tüm yıldızlar" sayılmaz; yalnızca rekor patlatır.
            Assert.AreEqual(0, FeedbackMath.RoundEndConfettiCount(0, 0, false, Normal, Big));
            Assert.AreEqual(Normal, FeedbackMath.RoundEndConfettiCount(0, 0, true, Normal, Big));
        }

        [Test]
        public void ConfettiCount_NegativeSettingsGiveZero()
        {
            Assert.AreEqual(0, FeedbackMath.RoundEndConfettiCount(3, 3, false, -5, Big));
            Assert.AreEqual(0, FeedbackMath.RoundEndConfettiCount(3, 3, true, Normal, -5));
        }

        [Test]
        public void IsNewRecord_MatchesRecordBadgeRule()
        {
            Assert.IsFalse(FeedbackMath.IsNewRecord(false, true, true), "İlk oyun yeni rekor sayılmaz.");
            Assert.IsFalse(FeedbackMath.IsNewRecord(true, false, false));
            Assert.IsTrue(FeedbackMath.IsNewRecord(true, true, false));
            Assert.IsTrue(FeedbackMath.IsNewRecord(true, false, true));
        }

        // ------------------------------------------------------------------ Konfeti parçası

        [Test]
        public void LaunchVelocity_ZeroAngleGoesStraightUp()
        {
            Vector2 velocity = FeedbackMath.LaunchVelocity(0f, 100f);
            Assert.AreEqual(0f, velocity.x, Epsilon);
            Assert.AreEqual(100f, velocity.y, Epsilon);
        }

        [Test]
        public void LaunchVelocity_PositiveAngleGoesRight()
        {
            Vector2 velocity = FeedbackMath.LaunchVelocity(90f, 100f);
            Assert.AreEqual(100f, velocity.x, Epsilon);
            Assert.AreEqual(0f, velocity.y, Epsilon);
            Assert.Less(FeedbackMath.LaunchVelocity(-45f, 100f).x, 0f);
        }

        [Test]
        public void StepVelocity_GravityPullsDown()
        {
            Vector2 velocity = FeedbackMath.StepVelocity(Vector2.zero, 1000f, 0f, 0.1f);
            Assert.AreEqual(0f, velocity.x, Epsilon);
            Assert.AreEqual(-100f, velocity.y, Epsilon);
        }

        [Test]
        public void StepVelocity_DragSlowsWithoutReversing()
        {
            Vector2 velocity = FeedbackMath.StepVelocity(new Vector2(100f, 0f), 0f, 2f, 0.1f);
            Assert.Less(velocity.x, 100f);
            Assert.Greater(velocity.x, 0f);
        }

        [Test]
        public void FadeAlpha_FullUntilFadeThenZero()
        {
            Assert.AreEqual(1f, FeedbackMath.FadeAlpha(0f, 2f, 0.4f), Epsilon);
            Assert.AreEqual(1f, FeedbackMath.FadeAlpha(1.6f, 2f, 0.4f), Epsilon);
            Assert.AreEqual(0.5f, FeedbackMath.FadeAlpha(1.8f, 2f, 0.4f), Epsilon);
            Assert.AreEqual(0f, FeedbackMath.FadeAlpha(2f, 2f, 0.4f), Epsilon);
            Assert.AreEqual(0f, FeedbackMath.FadeAlpha(5f, 2f, 0.4f), Epsilon);
        }

        [Test]
        public void FadeAlpha_ZeroFadeDurationStaysFullUntilEnd()
        {
            Assert.AreEqual(1f, FeedbackMath.FadeAlpha(1.99f, 2f, 0f), Epsilon);
            Assert.AreEqual(0f, FeedbackMath.FadeAlpha(2f, 2f, 0f), Epsilon);
        }
    }
}
