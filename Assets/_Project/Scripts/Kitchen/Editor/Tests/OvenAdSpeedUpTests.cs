using System;
using CutiePie.Ads;
using NUnit.Framework;
using W = CutiePie.Kitchen.Editor.Tests.KitchenTestWorld;

namespace CutiePie.Kitchen.Editor.Tests
{
    /// <summary>
    /// Reklamlar kapalıyken fırın hızlandırma için Edit Mode testleri: reklam istenmez, parti pişmeye devam eder.
    /// </summary>
    public class OvenAdSpeedUpTests
    {
        private W _world;

        [SetUp]
        public void SetUp() => _world = new W();

        [TearDown]
        public void TearDown() => _world.Dispose();

        [Test]
        public void SpeedUpWithAd_AdsDisabled_FailsAndKeepsBaking()
        {
            _world.LoadWith(0, W.BakingStart);
            var ovens = new OvenService(_world.Settings, _world.Stock, new DisabledAdsService(), null);
            ovens.Initialize();

            bool? result = null;
            ovens.SpeedUpWithAd(0, ok => result = ok);

            Assert.AreEqual(false, result, "Geri dönüş hemen ve false ile gelmeli.");
            Assert.AreEqual(OvenState.Baking, ovens.GetState(0));
        }

        [Test]
        public void SpeedUpWithAd_NotEnabledButReady_DoesNotShowAd()
        {
            _world.LoadWith(0, W.BakingStart);
            var ads = new StubAds { Enabled = false };
            var ovens = new OvenService(_world.Settings, _world.Stock, ads, null);
            ovens.Initialize();

            bool? result = null;
            ovens.SpeedUpWithAd(0, ok => result = ok);

            // Hazır görünse bile reklamlar kapalıysa reklam hiç istenmemeli.
            Assert.AreEqual(0, ads.ShowCalls);
            Assert.AreEqual(false, result);
            Assert.AreEqual(OvenState.Baking, ovens.GetState(0));
        }

        [Test]
        public void SpeedUpWithAd_Enabled_MakesReady()
        {
            _world.LoadWith(0, W.BakingStart);
            var ads = new StubAds { Enabled = true };
            var ovens = new OvenService(_world.Settings, _world.Stock, ads, null);
            ovens.Initialize();

            bool? result = null;
            ovens.SpeedUpWithAd(0, ok => result = ok);

            Assert.AreEqual(1, ads.ShowCalls);
            Assert.AreEqual(true, result);
            Assert.AreEqual(OvenState.Ready, ovens.GetState(0));
        }

        // Her zaman hazır görünen, izlendi diyen sahte servis; yalnızca IsEnabled değişir.
        private sealed class StubAds : IAdsService
        {
            public bool Enabled;
            public int ShowCalls;

            public bool IsEnabled => Enabled;

            public bool IsRewardedReady => true;

            public void ShowRewarded(Action<bool> onCompleted)
            {
                ShowCalls++;
                onCompleted?.Invoke(true);
            }
        }
    }
}
