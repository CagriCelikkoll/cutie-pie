using UnityEngine;

namespace CutiePie.Ads
{
    /// <summary>
    /// Reklam servisini GameConfig.adsEnabled ayarına göre seçer. GameManager açılışta bir kez çağırır.
    /// </summary>
    public static class AdsServiceFactory
    {
        /// <param name="adsEnabled">Reklamlar açık mı (GameConfig.adsEnabled).</param>
        /// <param name="coroutineRunner">Sahte reklamın bekleme coroutine'ini çalıştıracak kalıcı obje.</param>
        /// <param name="fakeAdDurationSeconds">Sahte reklamın süresi (GameConfig.fakeAdDurationSeconds).</param>
        public static IAdsService Create(bool adsEnabled, MonoBehaviour coroutineRunner, float fakeAdDurationSeconds)
        {
            if (!adsEnabled)
            {
                return new DisabledAdsService();
            }

            // TODO (yayın): AdMobAdsService hazır olunca reklamlar açıkken yayın build'inde o seçilecek.
            return new FakeAdsService(coroutineRunner, fakeAdDurationSeconds);
        }
    }
}
