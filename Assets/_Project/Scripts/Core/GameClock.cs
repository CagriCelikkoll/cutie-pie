using System;

namespace CutiePie.Core
{
    /// <summary>
    /// Gerçek zamanlı sistemlerin (fırın, sipariş panosu) ortak UTC saati.
    /// Build'de doğrudan DateTime.UtcNow'dur; saat kaydırma yalnızca editörde (test menüleri) vardır.
    /// </summary>
    public static class GameClock
    {
        /// <summary>Şimdiki UTC zaman (editörde test kaydırması eklenmiş hâliyle).</summary>
        public static DateTime UtcNow
        {
            get
            {
#if UNITY_EDITOR
                return DateTime.UtcNow + DebugOffset;
#else
                return DateTime.UtcNow;
#endif
            }
        }

        /// <summary>Oyun açılalı beri geçen gerçek süre (saniye). Cihaz saatinden etkilenmez; oyun kapanınca sıfırlanır.</summary>
        public static double RealtimeSeconds
        {
            get
            {
#if UNITY_EDITOR
                return UnityEngine.Time.realtimeSinceStartupAsDouble + DebugRealtimeOffset;
#else
                return UnityEngine.Time.realtimeSinceStartupAsDouble;
#endif
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Yalnızca editör: saate eklenen test kaydırması (cihaz saatini ileri/geri almayı taklit eder).
        /// Bellekte tutulur; Play'den çıkınca (domain reload) sıfırlanır.
        /// </summary>
        public static TimeSpan DebugOffset { get; set; }

        /// <summary>Yalnızca editör testi: RealtimeSeconds'a eklenen kaydırma (saniye).</summary>
        public static double DebugRealtimeOffset { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            DebugOffset = TimeSpan.Zero;
            DebugRealtimeOffset = 0d;
        }
#endif
    }
}
