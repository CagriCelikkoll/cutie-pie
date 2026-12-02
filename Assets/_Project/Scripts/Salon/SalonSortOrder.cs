namespace CutiePie.Salon
{
    /// <summary>
    /// Salon'daki SpriteRenderer / SortingGroup sıralama değerleri. Sorting Layer (ortak dosya) yerine
    /// tek katmanda sortingOrder kullanılır. Hem çalışma zamanı kodu hem SalonSceneBuilder buradan okur.
    /// </summary>
    public static class SalonSortOrder
    {
        /// <summary>Kamerayı kaplayan arka plan görseli; her şeyin arkasında.</summary>
        public const int Background = -100;

        public const int Floor = 0;
        public const int Door = 1;

        /// <summary>Hazırlama alanında sabit duran görseller (raf ikonları, fiş, sayfa okları).</summary>
        public const int PrepFixture = 3;

        /// <summary>Sabit görsellerin üstündeki ek (vitrindeki dilim sayısı).</summary>
        public const int PrepFixtureOverlay = 4;

        /// <summary>Hazırlama alanında taşınan parçalar (tepsi, tabak, dilim, bardak).</summary>
        public const int PrepItem = 5;

        /// <summary>Hazırlık tezgâhının çerçevesi (yığınların, tezgâhın ve çöpün arkasında).</summary>
        public const int PrepFrame = -1;

        // Masa başı, arkadan öne: sandalye → oturan müşteri → masa → masadaki parçalar.
        public const int Chair = 8;

        /// <summary>Oturan / yiyen görselli müşteri: masanın arkasında.</summary>
        public const int CustomerSeated = 9;

        public const int Table = 10;
        public const int TableLock = 11;

        /// <summary>Masadaki servis tabağı, vazo ve kirli tabak.</summary>
        public const int TableItem = 12;

        /// <summary>Masadaki bardak (tabağın önünde).</summary>
        public const int TableItemFront = 13;

        /// <summary>Görselsiz (yer tutucu) müşteri.</summary>
        public const int Customer = 20;

        /// <summary>Masaya teslim edilmiş tepsi (müşterinin önünde, balonların altında).</summary>
        public const int TrayOnTable = 21;

        /// <summary>Masa temizlenirken çıkan parıltı (masadaki tabağın üstünde).</summary>
        public const int TableSparkle = 22;

        // Yürüyen müşteriler (23-29): tüm masaların ve masadaki parçaların önünde, balonların altında.
        private const int CustomerWalkingFirst = 23;
        private const int CustomerWalkingCount = 7;

        /// <summary>Yürüyen müşterinin sırası; kimliğe göre değişir ki üst üste gelen iki müşteri titremesin.</summary>
        public static int CustomerWalking(int customerId) => CustomerWalkingFirst + customerId % CustomerWalkingCount;

        public const int Overlay = 30;
        public const int OverlayContent = 31;

        /// <summary>Teslimde yükselen altın yazısı.</summary>
        public const int Popup = 40;

        /// <summary>Sürüklenen parça her şeyin üstünde çizilir.</summary>
        public const int Dragged = 100;

        // Parça içi (SortingGroup içinde) sıralar: gövde 0, üstüne konanlar 1+.
        public const int PlateInTray = 1;
        public const int DrinkInTray = 2;
        public const int SliceOnPlate = 1;

    }
}
