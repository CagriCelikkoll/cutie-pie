using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Salon'daki SpriteRenderer / SortingGroup sıralama değerleri. Sorting Layer (ortak dosya) yerine
    /// tek katmanda sortingOrder kullanılır. Hem çalışma zamanı kodu hem SalonSceneBuilder buradan okur.
    /// Masalar ve müşteriler çalışma anında ayak y'sine göre derinlik aralığında sıralanır (Depth):
    /// ekranda aşağıda olan önde çizilir. Aşağıdaki masa başı sabitleri yalnızca prefab'taki editör varsayılanlarıdır.
    /// </summary>
    public static class SalonSortOrder
    {
        /// <summary>Kamerayı kaplayan arka plan görseli; her şeyin (derinlik aralığı dahil) arkasında.</summary>
        public const int Background = -3000;

        // --- Derinlik (y) sıralaması ---
        // Aralık arka plan ile hazırlama alanı (-1 ve üstü) arasında, negatif bölgededir; böylece balon, sabır barı,
        // altın yazısı ve sürüklenen parça sabit değerleriyle her zaman üstte kalır.

        /// <summary>Derinlik aralığının en arka değeri (en yukarıdaki nesne).</summary>
        public const int DepthBack = -2900;

        /// <summary>Derinlik aralığının en ön değeri (ofset dahil); hazırlama alanı değerlerinin altında kalır.</summary>
        public const int DepthFront = -10;

        /// <summary>Bir y adımındaki sıra sayısı; aynı y'deki parçalar bu aralıkta ofsetle dizilir.</summary>
        public const int DepthStride = 10;

        /// <summary>Bir sıra adımına denk gelen dünya yüksekliği (birim).</summary>
        public const float DepthStepY = 0.05f;

        /// <summary>Adım sayımının başladığı y (kameranın üst kenarı); bunun üstü en arkaya sıkışır.</summary>
        public const float DepthReferenceTopY = 5.4f;

        /// <summary>Ofsetler sığacak şekilde en fazla adım; altındaki y'ler en öne sıkışır.</summary>
        private const int DepthMaxStep = (DepthFront - DepthBack - (DepthStride - 1)) / DepthStride;

        // Aynı y adımında, arkadan öne ofsetler (0 .. DepthStride-1).
        public const int DepthChair = 0;

        /// <summary>Oturan / yiyen müşteri: sandalyenin önünde, masanın arkasında.</summary>
        public const int DepthCustomerSeated = 1;

        /// <summary>Yürüyen müşteri: 1 veya 2 (kimliğe göre, üst üste gelen iki müşteri titremesin). Masanın arkasında kalır.</summary>
        public const int DepthCustomerWalking = 1;
        public const int DepthCustomerWalkingVariants = 2;

        public const int DepthTable = 3;
        public const int DepthTableLock = 4;

        /// <summary>Masadaki servis tabağı, vazo ve kirli tabak.</summary>
        public const int DepthTableItem = 5;

        /// <summary>Masadaki bardak (tabağın önünde).</summary>
        public const int DepthTableItemFront = 6;

        /// <summary>Masaya teslim edilmiş tepsi.</summary>
        public const int DepthTrayOnTable = 7;

        /// <summary>Masa temizlenirken / açılırken çıkan parıltı.</summary>
        public const int DepthTableSparkle = 8;

        /// <summary>
        /// Ayak y'sine göre sıra: y küçüldükçe (ekranda aşağı) değer büyür, nesne önde çizilir.
        /// Sonuç her zaman [DepthBack, DepthFront] aralığındadır; beklenmedik y'ler kenara sıkıştırılır.
        /// </summary>
        public static int Depth(float footY, int layer)
        {
            int step = Mathf.Clamp(Mathf.RoundToInt((DepthReferenceTopY - footY) / DepthStepY), 0, DepthMaxStep);
            int order = DepthBack + step * DepthStride + Mathf.Clamp(layer, 0, DepthStride - 1);
            return Mathf.Clamp(order, DepthBack, DepthFront);
        }

        /// <summary>Yürüyen müşterinin ofseti (kimliğe göre).</summary>
        public static int CustomerWalkingLayer(int customerId) =>
            DepthCustomerWalking + Mathf.Abs(customerId % DepthCustomerWalkingVariants);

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
        // Prefab'taki editör varsayılanları; oyunda Table/Customer bunların yerine Depth() atar.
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
