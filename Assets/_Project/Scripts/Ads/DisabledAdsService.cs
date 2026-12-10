using System;

namespace CutiePie.Ads
{
    /// <summary>
    /// Reklamlar kapalıyken kullanılan servis: hiçbir reklam göstermez.
    /// ShowRewarded yine de çağrılırsa sonuç hemen (aynı karede) false döner; reklam bekleyen bir akış oluşmaz.
    /// </summary>
    public class DisabledAdsService : IAdsService
    {
        public bool IsEnabled => false;

        public bool IsRewardedReady => false;

        public void ShowRewarded(Action<bool> onCompleted) => onCompleted?.Invoke(false);
    }
}
