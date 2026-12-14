using System;

namespace CutiePie.Core.Data
{
    /// <summary>Bir round'un sonucu. RoundEnded olayıyla taşınır.</summary>
    [Serializable]
    public class RoundResult
    {
        /// <summary>Round'da kazanılan toplam altın (ödeme + bahşiş + kombo farkı).</summary>
        public int goldEarned;

        /// <summary>Bu toplamın bahşişten gelen kısmı.</summary>
        public int tipsEarned;

        /// <summary>Bu toplamın kombo çarpanından gelen kısmı.</summary>
        public int comboBonusEarned;

        /// <summary>Round içindeki en yüksek art arda doğru teslim sayısı.</summary>
        public int highestCombo;

        /// <summary>Kazanılan yıldız (0-3).</summary>
        public int stars;

        /// <summary>Kaçırılan müşteri sayısı.</summary>
        public int misses;

        /// <summary>Round süre dolarak mı bitti (true), kaçırma sınırıyla erken mi bitti (false).</summary>
        public bool completed;

        // --- Rekor (G33). RoundManager, RoundEnded'dan ÖNCE ProgressService.RecordRound ile doldurur. ---
        // Skor = goldEarned (2x reklam bonusu hariç). Elle yayınlanan sonuçlarda bu alanlar varsayılan kalır.

        /// <summary>Oynanan seviyenin LevelData.id değeri; bilinmiyorsa null (rekor yazılmaz).</summary>
        public string levelId;

        /// <summary>Bu seviye daha önce bitirilmiş miydi (ilk oyunda false; "Yeni rekor!" ilk oyunda gizlenebilir).</summary>
        public bool hadPreviousRecord;

        /// <summary>Bu round'dan önceki en iyi yıldız (ilk oyunda 0).</summary>
        public int previousBestStars;

        /// <summary>Bu round'dan önceki en iyi skor (ilk oyunda 0).</summary>
        public int previousBestScore;

        /// <summary>Yıldız önceki en iyiden yüksek mi (eşitlik rekor değildir).</summary>
        public bool isNewBestStars;

        /// <summary>Skor (goldEarned) önceki en iyiden yüksek mi (eşitlik rekor değildir).</summary>
        public bool isNewBestScore;
    }
}
