using System;

namespace CutiePie.Core.Data
{
    /// <summary>Round'un neden bittiği.</summary>
    public enum RoundEndReason
    {
        /// <summary>Süre doldu.</summary>
        TimeUp = 0,

        /// <summary>Kaçırma sınırına ulaşıldı (canlar bitti).</summary>
        TooManyMisses = 1,

        /// <summary>Bütün pastalar bitti, salon erken kapandı.</summary>
        SoldOut = 2
    }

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

        /// <summary>Sabrı bitip giden müşteri sayısı. Pastası olmadığı için gidenler dahil değildir (bkz. customersWithoutCake).</summary>
        public int misses;

        /// <summary>İstediği pasta kalmadığı için giden müşteri sayısı (pastalar bitip round kapanırken içeride kalanlar dahil).</summary>
        public int customersWithoutCake;

        /// <summary>Round normal mi bitti: süre dolduysa veya pastalar bittiyse true, kaçırma sınırıyla erken bittiyse false.</summary>
        public bool completed;

        /// <summary>Round'un neden bittiği.</summary>
        public RoundEndReason endReason;

        /// <summary>
        /// Bitirilen round sayısını (müşteri sabrı basamakları) artırır mı? Süre dolduysa evet; pastalar bittiyse yalnızca en az
        /// 1 yıldız alındıysa; kaçırma sınırıyla bittiyse hayır.
        /// </summary>
        public bool CountsAsCompletedRound => completed && (endReason != RoundEndReason.SoldOut || stars > 0);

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
