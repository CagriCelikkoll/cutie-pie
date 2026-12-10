using System;

namespace CutiePie.Ads
{
    /// <summary>
    /// Reklam servisi arayüzü. Reklamlar kapalıyken DisabledAdsService, açıkken geliştirmede FakeAdsService,
    /// yayında AdMobAdsService. Seçim AdsServiceFactory'dedir.
    /// Erişim noktası: GameManager.Instance.Ads (somut sınıfa doğrudan bağlanmayın).
    /// </summary>
    public interface IAdsService
    {
        /// <summary>
        /// Bu sürümde reklam var mı. false ise reklam butonları hiç gösterilmemelidir (gizlenir, pasif gösterilmez).
        /// </summary>
        bool IsEnabled { get; }

        /// <summary>Ödüllü reklam şu an gösterilebilir mi (anlık durum; false iken buton pasif görünür).</summary>
        bool IsRewardedReady { get; }

        /// <summary>Ödüllü reklamı gösterir. onCompleted(true): izlendi, ödül verilmeli.</summary>
        void ShowRewarded(Action<bool> onCompleted);
    }
}
