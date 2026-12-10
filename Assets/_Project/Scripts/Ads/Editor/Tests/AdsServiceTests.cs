using CutiePie.Core.Data;
using NUnit.Framework;
using UnityEditor;

namespace CutiePie.Ads.Editor.Tests
{
    /// <summary>
    /// Reklam servisi seçimi ve reklamlar kapalıyken "reklam yok" davranışı için Edit Mode testleri.
    /// </summary>
    public class AdsServiceTests
    {
        private const string GameConfigPath = "Assets/_Project/Data/GameConfig.asset";

        [Test]
        public void Factory_AdsDisabled_ReturnsDisabledService()
        {
            IAdsService ads = AdsServiceFactory.Create(false, null, 1f);

            Assert.IsInstanceOf<DisabledAdsService>(ads);
            Assert.IsFalse(ads.IsEnabled);
            Assert.IsFalse(ads.IsRewardedReady);
        }

        [Test]
        public void Factory_AdsEnabled_ReturnsEnabledService()
        {
            IAdsService ads = AdsServiceFactory.Create(true, null, 1f);

            Assert.IsInstanceOf<FakeAdsService>(ads);
            Assert.IsTrue(ads.IsEnabled);
            Assert.IsTrue(ads.IsRewardedReady);
        }

        [Test]
        public void Disabled_ShowRewarded_CompletesImmediatelyWithFalse()
        {
            var ads = new DisabledAdsService();
            int calls = 0;
            bool result = true;

            ads.ShowRewarded(watched =>
            {
                calls++;
                result = watched;
            });

            // Geri dönüş aynı çağrı içinde, bir kez ve false ile gelmeli (bekleyen akış kalmaz).
            Assert.AreEqual(1, calls);
            Assert.IsFalse(result);
        }

        [Test]
        public void Disabled_ShowRewarded_NullCallback_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => new DisabledAdsService().ShowRewarded(null));
        }

        [Test]
        public void GameConfig_AdsDisabledForFirstRelease()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);

            Assert.IsNotNull(config, "GameConfig bulunamadı: " + GameConfigPath);
            Assert.IsFalse(config.adsEnabled, "İlk sürüm reklamsız: GameConfig.adsEnabled kapalı olmalı.");
        }
    }
}
