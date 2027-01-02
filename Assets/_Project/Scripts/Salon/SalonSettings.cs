using System.Collections.Generic;
using CutiePie.Core.Data;
using CutiePie.UI;
using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>İkonu olmayan bir ürünün yer tutucu rengi (SalonSettings listesinde).</summary>
    [System.Serializable]
    public struct ProductPlaceholderColor
    {
        public ProductData product;
        public Color color;
    }

    /// <summary>Ürünün Salon'daki çizimleri (G27). Boş alanlarda ProductData.icon kullanılır; ortak ürün verisi değişmez.</summary>
    [System.Serializable]
    public class ProductArt
    {
        public ProductData product;

        [Tooltip("Sipariş balonu, fiş ve tepsideki parça. Boşsa ProductData.icon.")]
        public Sprite icon;

        [Tooltip("Vitrin / içecek rafındaki görsel. Boşsa icon.")]
        public Sprite shelfSprite;

        [Tooltip("Masaya servis edilmiş hâli (tabakta dilim, bardak). Boşsa masada tepsi görünür.")]
        public Sprite servedSprite;
    }

    /// <summary>Bir müşteri karakterinin ifadeleri (G27). Boş ifadelerde normal görsel kullanılır.</summary>
    [System.Serializable]
    public class CustomerLook
    {
        [Tooltip("Otururken, sabır yeşilken (yürüme kareleri boşsa yürürken de).")]
        public Sprite normal;

        [Tooltip("Yerken ve mutlu ayrılırken.")]
        public Sprite happy;

        [Tooltip("Sabır sarıyken.")]
        public Sprite impatient;

        [Tooltip("Sabır kırmızıyken (üzgün yürüme kareleri boşsa kızgın ayrılırken de).")]
        public Sprite angry;

        [Tooltip("Otururken, istediği pasta kalmadığında. Boşsa sabırsız görsel kullanılır.")]
        public Sprite sad;

        [Tooltip("Yürüme animasyonunun 1. karesi (tam boy; büstle aynı piksel ölçeği).")]
        public Sprite walk1;

        [Tooltip("Yürüme animasyonunun 2. karesi.")]
        public Sprite walk2;

        [Tooltip("Sabrı bitip giderken üzgün yürüme animasyonunun 1. karesi (yürüme kareleriyle aynı ölçek). " +
                 "Boşsa normal yürüme kareleri kullanılır.")]
        public Sprite sadWalk1;

        [Tooltip("Üzgün yürüme animasyonunun 2. karesi.")]
        public Sprite sadWalk2;

        /// <summary>İki yürüme karesi de atanmış mı?</summary>
        public bool HasWalk => walk1 != null && walk2 != null;

        /// <summary>İki üzgün yürüme karesi de atanmış mı?</summary>
        public bool HasSadWalk => sadWalk1 != null && sadWalk2 != null;
    }

    /// <summary>"Beyaz Arka Planı Temizle" menüsünde tek bir görsel için farklı tolerans (ör. lekeli veya gri arka plan).</summary>
    [System.Serializable]
    public struct ArtCleanupOverride
    {
        [Tooltip("Kaynak dosyanın uzantısız adı (ör. customer_happy).")]
        public string fileName;

        [Range(0f, 255f)] public float keyTolerance;
        [Range(0f, 255f)] public float stepTolerance;
    }

    /// <summary>
    /// Salon'a özel denge ve görünüm ayarları. Koddaki tüm Salon değerleri buradan okunur.
    /// </summary>
    [CreateAssetMenu(fileName = "SalonSettings", menuName = "Cutie Pie/Salon/Salon Settings")]
    public class SalonSettings : ScriptableObject
    {
        [Header("Müşteri üretimi")]
        [Tooltip("İki müşteri denemesi arası en kısa süre (saniye). Geliş aralığı LevelData.spawnIntervalCurve'den gelir; " +
                 "eğri bundan küçük (veya 0) değer verirse bu kullanılır.")]
        [Min(0.1f)] public float minSpawnIntervalSeconds = 1f;

        [Tooltip("Üretilecek müşteri tipleri; her müşteri için rastgele biri seçilir.")]
        public List<CustomerTypeData> customerTypes = new List<CustomerTypeData>();

        [Header("Bekleyen müşteri sınırı")]
        [Tooltip("Siparişini bekleyen müşteri (masaya yürüyen + oturup bekleyen + kapıdaki) bu sayıya ulaşınca yeni müşteri gelmez. " +
                 "Servis edilip yemek yiyen sayılmaz. 0 ise sınır yoktur.")]
        [Min(0)] public int waitingCustomerLimit = 2;

        [Tooltip("Round'un son bölümünde (busyFinalFraction) geçerli sınır. 0 ise sınır yoktur.")]
        [Min(0)] public int busyWaitingCustomerLimit = 3;

        [Tooltip("Round'un sonundaki yoğun bölümün uzunluğu, round süresine oranla (0.2 = son %20). 0 ise yoğun bölüm yoktur.")]
        [Range(0f, 1f)] public float busyFinalFraction = 0.2f;

        /// <summary>Round ilerlemesine (0-1) göre geçerli bekleyen müşteri sınırı; 0 = sınır yok.</summary>
        public int GetWaitingCustomerLimit(float roundProgress) =>
            busyFinalFraction > 0f && roundProgress >= 1f - busyFinalFraction ? busyWaitingCustomerLimit : waitingCustomerLimit;

        [Header("Pasta isteği ve biten pastalar")]
        [Tooltip("Müşterinin, serbest dilimi olan bir pastayı isteme ağırlığı. Pastanın serbest dilimi: stok − başka müşterilere ayrılan.")]
        [Min(0f)] public float stockedCakeWeight = 3f;

        [Tooltip("Müşterinin, biten (ya da son dilimleri ayrılmış) bir pastayı isteme ağırlığı. 0 ise başka pasta varken istenmez.")]
        [Min(0f)] public float soldOutCakeWeight = 1f;

        [Tooltip("İstediği pasta kalmayan müşterinin gitmeden önce üzgün bekleme süresi (saniye).")]
        [Min(0f)] public float noCakeWaitSeconds = 8f;

        [Tooltip("Açıksa pastası olmadığı için giden müşteri komboyu sıfırlar.")]
        public bool noCakeResetsCombo = true;

        [Tooltip("Açıksa pastası olmadığı için giden müşteri bir can götürür (kombo da sıfırlanır).")]
        public bool noCakeCostsLife;

        [Tooltip("Bütün pastalar bitip içeride karşılanabilecek sipariş kalmayınca round'un kapanmasına kadar geçen süre (saniye).")]
        [Min(0f)] public float soldOutCloseDelaySeconds = 2f;

        /// <summary>Pastanın istenme ağırlığı; hasFreeSlice: başka müşteriye ayrılmamış dilimi var mı.</summary>
        public float GetCakeWeight(bool hasFreeSlice) => hasFreeSlice ? stockedCakeWeight : soldOutCakeWeight;

        [Header("Ek masa kazancı")]
        [Tooltip("Başlangıçtakilerin üstüne açılan her masanın satış ödemesine eklediği yüzde (10 = her ek masa +%10, toplanarak artar). " +
                 "Bahşiş ve özel sipariş artmaz. Ek Masa kartının açıklaması da bu değeri gösterir.")]
        [Min(0)] public int extraTablePaymentPercent = 10;

        /// <summary>
        /// Menü fiyatına ek masa artışını uygular. Kesirli sonuç her zaman yukarı yuvarlanır;
        /// kayan nokta hatası tam sayıyı bir artırmasın diye hesap tam sayılarla yapılır.
        /// </summary>
        public int GetSalePayment(int menuPrice, int extraTables)
        {
            const int hundred = 100;
            int percent = hundred + extraTablePaymentPercent * Mathf.Max(0, extraTables);
            return (menuPrice * percent + hundred - 1) / hundred;
        }

        [Header("Kapıda bekleme")]
        [Tooltip("Boş ve temiz masa yokken kapının önünde aynı anda bekleyebilecek en fazla müşteri. " +
                 "Kuyruk doluysa yeni müşteri gelmez; 0 ise kimse beklemez (masa yoksa müşteri gelmez).")]
        [Min(0)] public int doorQueueCapacity = 2;

        [Tooltip("Kapıda beklerken sabrın azalma hızı, masadakine oranla (0.5 = yarı hızda). " +
                 "Masaya oturunca refillPatienceOnSeat kapalıysa sabır kaldığı yerden masa hızıyla devam eder.")]
        [Range(0f, 1f)] public float doorPatienceDrainMultiplier = 0.5f;

        [Tooltip("Açıksa kapıdan masaya geçen müşterinin sabrı tam dolar; kapalıysa kapıda kaldığı yerden devam eder.")]
        public bool refillPatienceOnSeat = true;

        [Tooltip("Kuyruğun ilk bekleme yeri, giriş noktasına (Entrance) göre (birim). Kapı çiziminin sağ altı.")]
        public Vector2 doorQueueFirstOffset = new Vector2(0.9f, -0.8f);

        [Tooltip("Her sonraki bekleme yerinin bir öncekine göre kayması (birim); kuyruk aşağı doğru dizilir. " +
                 "Aşağı kayma, arkadaki müşterinin y-sıralamasında önde çizilmesini sağlar; y değeri 0 olmamalı. " +
                 "Ayakta figür ≈ 1.0 x 2.42 birim (merkeze göre y -1.49 … 0.93); |y| 2.7'den küçükse arkadakinin sabır barı öndekinin üstüne biner. " +
                 "Tasarım alanının sağ kenarı x = 9.6: girişten x kayması toplamı sabır barının sağ yarısıyla (0.5) bunu aşmamalı.")]
        public Vector2 doorQueueStep = new Vector2(0f, -2.75f);

        [Tooltip("Kapıda ayakta bekleyen müşteride sabır barının yüksekliği (ayakta başın tepesi ≈ 0.93). " +
                 "Masaya oturunca customerPatienceBarOffsetY kullanılır. Bar SalonSortOrder.Overlay ile tüm müşterilerin üstünde çizilir.")]
        public float doorPatienceBarOffsetY = 1.1f;

        /// <summary>Kuyruktaki sırası verilen bekleme yerinin girişe göre konumu (0 = en ön).</summary>
        public Vector2 GetDoorQueueOffset(int slot) => doorQueueFirstOffset + doorQueueStep * Mathf.Max(0, slot);

        [Header("Hareket")]
        [Tooltip("Müşterinin yürüme hızı (birim/saniye).")]
        [Min(0.1f)] public float walkSpeed = 3f;

        [Tooltip("Hedefe bu mesafeden yakınsa varılmış sayılır (birim).")]
        [Min(0.001f)] public float seatReachDistance = 0.05f;

        [Header("Sabır barı")]
        [Tooltip("Oran bu değerin altına inince bar sarı olur.")]
        [Range(0f, 1f)] public float patienceYellowThreshold = 0.5f;

        [Tooltip("Oran bu değerin altına inince bar kırmızı olur.")]
        [Range(0f, 1f)] public float patienceRedThreshold = 0.25f;

        public Color patienceGreenColor = new Color(0.35f, 0.8f, 0.4f, 1f);
        public Color patienceYellowColor = new Color(0.98f, 0.8f, 0.25f, 1f);
        public Color patienceRedColor = new Color(0.9f, 0.3f, 0.3f, 1f);
        public Color patienceBackgroundColor = new Color(0.2f, 0.2f, 0.2f, 0.8f);

        [Header("Sipariş balonu")]
        [Tooltip("Sipariş balonunun bütün hâllerinin (kutu, ikonlar, çarpılı pasta ve yazısı) ölçeği (G46). " +
                 "Değişirse customerBubbleOffsetY de ayarlanmalı: balonun alt kenarı sabır barına binmesin.")]
        [Min(0.1f)] public float orderBubbleScale = 1.3f;

        [Tooltip("Ürün ikonu yokken pasta için kullanılan yer tutucu rengi.")]
        public Color cakePlaceholderColor = new Color(0.85f, 0.55f, 0.35f, 1f);

        [Tooltip("Ürün ikonu yokken içecek için kullanılan yer tutucu rengi.")]
        public Color drinkPlaceholderColor = new Color(0.45f, 0.7f, 0.95f, 1f);

        [Tooltip("İkonu olmayan ürünleri birbirinden ayırmak için ürüne özel yer tutucu renkleri. Listede olmayan ürün kategori rengini alır.")]
        public List<ProductPlaceholderColor> productPlaceholderColors = new List<ProductPlaceholderColor>();

        [Header("Hazırlama alanı")]
        [Tooltip("Bırakılan parça, hedefin oturma noktasına bu mesafeden yakınsa hedefe oturur (birim). Cömert tutulur.")]
        [Min(0.1f)] public float snapDistance = 1.5f;

        [Tooltip("Hedefe oturmayan parçanın başlangıç yerine dönüş hızı (birim/saniye).")]
        [Min(0.1f)] public float dragReturnSpeed = 25f;

        [Tooltip("Sürüklenen parçanın büyüme çarpanı (elde tutuluyor hissi).")]
        [Min(0.1f)] public float dragItemScale = 1.1f;

        [Tooltip("Tezgâhtaki tepsi yeri sayısı. Geliştirmeyle değişmez.")]
        [Min(1)] public int prepTraySlotCount = 1;

        [Tooltip("Vitrin ve içecek rafında sayfa başına ürün yeri.")]
        [Min(1)] public int shelfSlotsPerPage = 4;

        [Tooltip("Müşteriye dokunma alanı (birim); gövdeden büyük tutulur.")]
        public Vector2 customerTapSize = new Vector2(1.3f, 1.6f);

        [Tooltip("İkonu olmayan tepsinin yer tutucu rengi.")]
        public Color trayColor = new Color(0.7f, 0.5f, 0.35f, 1f);

        [Tooltip("İkonu olmayan tabağın yer tutucu rengi.")]
        public Color plateColor = new Color(1f, 1f, 1f, 1f);

        [Header("Görseller (tepsi ve tabak ürün olmadığı için buradan gelir)")]
        [Tooltip("Tepsi görseli: tezgâhtaki ve masadaki tepsi, tepsi yığını. Boşsa trayColor renkli kutu.")]
        public Sprite traySprite;

        [Tooltip("Tabak görseli: tepsideki ve masadaki tabak, tabak yığını. Boşsa plateColor renkli kutu.")]
        public Sprite plateSprite;

        [Tooltip("Hazır tepsi yığını çizimi; varsa kopyalar yerine tek parça çizilir.")]
        public Sprite trayStackSprite;

        [Tooltip("Hazır tabak yığını çizimi; varsa kopyalar yerine tek parça çizilir.")]
        public Sprite plateStackSprite;

        [Tooltip("Ürünlerin Salon çizimleri; listede olmayan ürün ProductData.icon'u kullanır.")]
        public List<ProductArt> productArts = new List<ProductArt>();

        [Tooltip("Tepsi ve tabak yığınında üst üste çizilen kopya sayısı.")]
        [Min(1)] public int stackVisualCount = 4;

        [Tooltip("Yığında her kopyanın bir alttakine göre kayması (birim).")]
        public Vector2 stackVisualStep = new Vector2(0f, 0.12f);

        [Header("Salon görselleri (boşsa renkli yer tutucu kalır)")]
        [Tooltip("Kamerayı tamamen kaplayan arka plan (en arkada).")]
        public Sprite backgroundSprite;

        public Sprite showcaseCabinetSprite;
        public Sprite drinkCounterSprite;
        public Sprite trashBinSprite;

        [Tooltip("Görseli olmayan hazırlama kutularının (ör. hazırlık tezgâhı) saydamlığı (0-1).")]
        [Range(0f, 1f)] public float prepPlaceholderAlpha = 0.5f;

        [Header("Ekran")]
        [Tooltip("Her ekran oranında tamamı görünen oynanış alanı (birim). SalonCameraFitter ve BackgroundFitter kullanır.")]
        public Vector2 designViewSize = new Vector2(19.2f, 10.8f);

        [Tooltip("Arka planda oynanışla hizalı kalacak nokta (kapının eşiği; kamera merkezine göre, birim). " +
                 "Arka plan büyüyünce taşma payı yettiğince yerinde tutulur.")]
        public Vector2 backgroundFocus = new Vector2(8.06f, 1.44f);

        [Header("Masa görselleri (masa, sandalye ve müşteri aynı tuvalde çizilidir)")]
        [Tooltip("Açık masa görselleri; masalara sırayla dağıtılır (Table.Index).")]
        public List<Sprite> tableSprites = new List<Sprite>();

        [Tooltip("Kilitli masa. Boşsa masa görseli tableLockedTint ile soluk çizilir.")]
        public Sprite tableLockedSprite;

        [Tooltip("Kilitli masa çizimi yokken masanın rengi (soluk / gri).")]
        public Color tableLockedTint = new Color(0.6f, 0.6f, 0.65f, 0.6f);

        public Sprite chairSprite;

        [Tooltip("Boş masada duran vazo.")]
        public Sprite tableVaseSprite;

        [Tooltip("Kirli masada masanın üstüne çizilen tabak ve kırıntılar (varken masadaki tepsi kaldırılır).")]
        public Sprite tableDirtyOverlaySprite;

        [Tooltip("Masa görselinin (tuvalin) sığdığı kutu (birim). Collider (1.8 x 1.1) bundan bağımsızdır.")]
        public Vector2 tableVisualSize = new Vector2(2.25f, 2.73f);

        [Tooltip("Masa görselinin tabanının masa merkezine göre yüksekliği (birim).")]
        public float tableVisualBottomY = -0.58f;

        [Tooltip("Masa üstü parçalarının merkezleri (masa merkezine göre, birim).")]
        public Vector2 servedPlateOffset = new Vector2(-0.3f, 0.38f);
        public Vector2 servedDrinkOffset = new Vector2(0.45f, 0.32f);
        public Vector2 tableVaseOffset = new Vector2(0f, 0.43f);
        public Vector2 tableDirtyOffset = new Vector2(0f, 0.2f);

        [Tooltip("Servis çizimi olmayan üründe teslim edilen tepsinin masa merkezine göre yeri (masanın üst yüzeyi).")]
        public Vector2 trayOnTableOffset = new Vector2(0f, 0.4f);

        [Header("Müşteri görselleri (tüm müşteri tipleri için ortak)")]
        [Tooltip("Müşteri karakterleri; her müşteriye rastgele biri verilir.")]
        public List<CustomerLook> customerLooks = new List<CustomerLook>();

        [Tooltip("Müşteri görselinin (tuvalin) sığdığı kutu (birim). Masa kutusuyla aynı olmalı ki otururken hizalansın.")]
        public Vector2 customerVisualSize = new Vector2(2.25f, 2.73f);

        [Tooltip("Müşteri görselinin tabanının müşteri merkezine (masadaki oturma noktası) göre yüksekliği. " +
                 "Masayla hizalı olması için: tableVisualBottomY − SeatPoint yüksekliği (0.95).")]
        public float customerVisualBottomY = -1.53f;

        [Tooltip("Görselli müşteride sabır barının yüksekliği (oturan başın tepesi ≈ 0.49; bar baş ile balonun arasında).")]
        public float customerPatienceBarOffsetY = 0.59f;

        [Tooltip("Görselli müşteride sipariş balonunun yüksekliği. orderBubbleScale 1.3 iken balonun görünen alt kenarı " +
                 "sabır barının ≈ 0.11 üstünde kalır (G46).")]
        public float customerBubbleOffsetY = 1.15f;

        [Tooltip("Yürüme animasyonunda saniyedeki kare sayısı; 0 ise ilk karede durur.")]
        [Min(0f)] public float walkFramesPerSecond = 6f;

        [Tooltip("Müşteri dokunma alanının (customerTapSize) dikey kayması; alt kenar masanın collider'ına taşmasın.")]
        public float customerTapOffsetY = 0.45f;

        [Tooltip("Fişte tamamlanan satırın tik rengi.")]
        public Color ticketTickColor = new Color(0.3f, 0.75f, 0.35f, 1f);

        [Tooltip("Dilimi biten vitrin yuvasının saydamlığı (0-1).")]
        [Range(0f, 1f)] public float slotEmptyAlpha = 0.35f;

        [Header("Vitrin stok uyarısı (G46)")]
        [Tooltip("Eşiğin okunduğu round sonu ayarları: vitrindeki dilim sayısı RoundEndSettings.lowStockSliceThreshold'un " +
                 "ALTINDAYSA (0 hariç; 0'da \"Tükendi\" görünür) sayı kırmızıya döner. Boşsa ya da eşik 0 ise sayı hep normal renktedir.")]
        public RoundEndSettings lowStockSource;

        [Header("Uyarı renkleri (G46; builder ve G46 menüsü de buradan okur)")]
        [Tooltip("Oyunun koyu gül pembesi (#B4536A): vitrindeki \"Tükendi\", pasta kalmadı balonundaki çarpı ve \"Kalmamış!\" yazısı.")]
        public Color warningAccentColor = new Color(0.706f, 0.325f, 0.416f, 1f);

        [Tooltip("Stok azken vitrindeki sayının rengi: krem rozet üzerinde uyarı olarak okunan koyu kırmızı.")]
        public Color showcaseLowStockColor = new Color(0.62f, 0.08f, 0.12f, 1f);

        [Tooltip("Pasta kalmadı balonunda çarpının altındaki pastanın opaklığı (0-1); \"yok\" anlamını çarpı taşır.")]
        [Range(0f, 1f)] public float noCakeIconAlpha = 0.6f;

        /// <summary>Vitrindeki dilim sayısı azaldı mı? Round sonu stok uyarısıyla aynı eşik ve kural (dilim &lt; eşik).</summary>
        public bool IsShowcaseLowStock(int slices)
        {
            int threshold = lowStockSource != null ? lowStockSource.lowStockSliceThreshold : 0;
            return slices > 0 && slices < threshold;
        }

        [Header("Teslim")]
        [Tooltip("Bahşiş = menü fiyatı × bu oran × müşteri tipinin bahşiş çarpanı (yalnızca sabır yeşilken).")]
        [Min(0f)] public float tipPaymentRatio = 0.2f;

        [Tooltip("Doğru teslimden sonra müşterinin yemek yeme süresi (saniye).")]
        [Min(0f)] public float eatDurationSeconds = 3f;

        [Tooltip("Masaya konan tepsinin ölçeği (tepsi masadan büyük olduğu için küçültülür).")]
        [Min(0.1f)] public float trayOnTableScale = 0.6f;

        [Tooltip("Yanlış siparişte müşterinin sallanma süresi (saniye).")]
        [Min(0f)] public float rejectShakeDuration = 0.4f;

        [Tooltip("Sallanmanın yatay genliği (birim).")]
        [Min(0f)] public float rejectShakeAmplitude = 0.12f;

        [Tooltip("Sallanma hızı (radyan/saniye).")]
        [Min(0f)] public float rejectShakeFrequency = 30f;

        [Tooltip("Altın yazısının ekranda kalma süresi (saniye).")]
        [Min(0.1f)] public float popupDuration = 1f;

        [Tooltip("Altın yazısının bu süre boyunca yükseldiği mesafe (birim).")]
        public float popupRiseDistance = 0.8f;

        [Tooltip("Altın yazısının müşteri merkezine göre başlangıç konumu (birim).")]
        public Vector2 popupOffset = new Vector2(0f, 1.9f);

        [Tooltip("Bahşiş yazısının ödeme yazısına göre kayması (birim).")]
        public Vector2 tipPopupOffset = new Vector2(0.9f, -0.35f);

        public Color goldPopupColor = new Color(0.95f, 0.75f, 0.1f, 1f);
        public Color tipPopupColor = new Color(0.35f, 0.8f, 0.4f, 1f);

        [Header("Masa temizliği")]
        [Tooltip("Temizlik parıltısının süresi (saniye); bitince masa boşalır.")]
        [Min(0.05f)] public float cleanSparkleDuration = 0.35f;

        [Tooltip("Parıltının sonunda ulaştığı ölçek (masa boyutuna göre çarpan).")]
        [Min(0.1f)] public float cleanSparkleMaxScale = 1.3f;

        [Tooltip("Parıltı rengi; saydamlığı süre boyunca bu değerden 0'a iner.")]
        public Color cleanSparkleColor = new Color(1f, 0.97f, 0.7f, 0.9f);

        [Header("Masa açılma animasyonu (Ek Masa geliştirmesi)")]
        [Tooltip("Kilitli masa açılınca oynayan animasyonun süresi (saniye). Masa bu sırada müşteri alabilir.")]
        [Min(0.05f)] public float tableUnlockDuration = 0.5f;

        [Tooltip("Masa gövdesinin animasyonun ortasında ulaştığı ölçek (1 = değişmez).")]
        [Min(1f)] public float tableUnlockBodyMaxScale = 1.15f;

        [Tooltip("Açılma parıltısının sonunda ulaştığı ölçek (masa boyutuna göre çarpan).")]
        [Min(0.1f)] public float tableUnlockSparkleMaxScale = 1.6f;

        [Tooltip("Açılma parıltısının rengi; saydamlığı süre boyunca bu değerden 0'a iner.")]
        public Color tableUnlockSparkleColor = new Color(1f, 0.85f, 0.45f, 0.9f);

        [Header("Hazır tepsi istasyonu (geliştirme)")]
        [Tooltip("İki hazır tepsi arası süre geliştirmenin etki değerinden (UpgradeData.levelEffects, saniye) gelir; " +
                 "etki bundan küçükse (veya 0) bu kullanılır.")]
        [Min(0.1f)] public float readyTrayMinIntervalSeconds = 0.5f;

        [Header("Görsel temizleme (yalnızca editör: Cutie Pie → Salon → Beyaz Arka Planı Temizle)")]
        [Tooltip("Arka plan rengine (kenar piksellerinin medyanı) bu uzaklıktan yakın pikseller silinebilir (0-255).")]
        [Range(0f, 255f)] public float cleanupKeyTolerance = 60f;

        [Tooltip("Silme bir pikselden komşusuna yalnızca renk farkı bundan küçükse geçer; kontur çizgileri silmeyi durdurur.")]
        [Range(0f, 255f)] public float cleanupStepTolerance = 10f;

        [Tooltip("Kenar bandında pikselin tam opak sayıldığı, arka plana olan renk farkı.")]
        [Min(1f)] public float cleanupFeatherDistance = 60f;

        [Tooltip("Yumuşatılan kenar bandının genişliği (piksel).")]
        [Range(0, 4)] public int cleanupFeatherRadius = 2;

        [Tooltip("Arka plandan en az bu kadar koyu (parlaklık farkı) silinen alan yarı saydam gölgeye çevrilir. Müşterilerde uygulanmaz.")]
        [Range(0f, 255f)] public float cleanupShadowMinDarkness = 12f;

        [Tooltip("Gölgenin en koyu hâline ulaştığı parlaklık farkı aralığı.")]
        [Min(1f)] public float cleanupShadowDarknessRange = 60f;

        [Tooltip("Gölgenin en yüksek opaklığı (0-1).")]
        [Range(0f, 1f)] public float cleanupShadowMaxAlpha = 0.45f;

        [Tooltip("Varsayılan toleransın uymadığı görseller (ör. lekeli veya gradyanlı arka plan).")]
        public List<ArtCleanupOverride> cleanupOverrides = new List<ArtCleanupOverride>
        {
            new ArtCleanupOverride { fileName = "customer_happy", keyTolerance = 150f, stepTolerance = 8f },
            new ArtCleanupOverride { fileName = "trash_bin", keyTolerance = 70f, stepTolerance = 14f },
        };

        [Header("9-slice (temizleme menüsü border'ı koyar)")]
        [Tooltip("Vitrin dolabının uzamayan kenarları, sprite'a oranla: sol, alt, sağ, üst (0-0.5). Yalnızca yatay uzatıldığı için alt/üst 0.")]
        public Vector4 showcaseCabinetSliceBorder = new Vector4(0.2f, 0f, 0.18f, 0f);

        [Tooltip("İçecek tezgâhının uzamayan kenarları (süs makineleri kenar parçalarında kalır): sol, alt, sağ, üst (0-0.5).")]
        public Vector4 drinkCounterSliceBorder = new Vector4(0.26f, 0f, 0.34f, 0f);

        [Header("Masa renkleri")]
        public Color tableLockedColor = new Color(0.55f, 0.55f, 0.55f, 1f);
        public Color tableEmptyColor = new Color(0.8f, 0.6f, 0.4f, 1f);
        public Color tableOccupiedColor = new Color(0.7f, 0.5f, 0.3f, 1f);
        public Color tableDirtyColor = new Color(0.6f, 0.55f, 0.35f, 1f);

        /// <summary>İkonu olmayan ürünün yer tutucu rengi: önce ürüne özel renk, yoksa kategori rengi.</summary>
        public Color GetProductPlaceholderColor(ProductData product)
        {
            if (product == null)
            {
                return cakePlaceholderColor;
            }

            foreach (ProductPlaceholderColor entry in productPlaceholderColors)
            {
                if (entry.product == product)
                {
                    return entry.color;
                }
            }

            return product.category == ProductCategory.Drink ? drinkPlaceholderColor : cakePlaceholderColor;
        }

        /// <summary>Balon, fiş ve tepsideki ürün görseli; yoksa null (yer tutucu).</summary>
        public Sprite GetProductIcon(ProductData product)
        {
            if (product == null)
            {
                return null;
            }

            ProductArt art = FindProductArt(product);
            return art != null && art.icon != null ? art.icon : product.icon;
        }

        /// <summary>Raftaki ürün görseli; yoksa GetProductIcon.</summary>
        public Sprite GetShelfSprite(ProductData product)
        {
            ProductArt art = FindProductArt(product);
            return art != null && art.shelfSprite != null ? art.shelfSprite : GetProductIcon(product);
        }

        /// <summary>Ürünün masaya servis edilmiş çizimi; yoksa null.</summary>
        public Sprite GetServedSprite(ProductData product) => FindProductArt(product)?.servedSprite;

        /// <summary>Masanın (sırasına göre) açık görseli; görsel atanmamışsa null.</summary>
        public Sprite GetTableSprite(int tableIndex) =>
            tableSprites.Count > 0 ? tableSprites[Mathf.Abs(tableIndex) % tableSprites.Count] : null;

        /// <summary>Rastgele müşteri karakteri; görsel atanmamışsa null.</summary>
        public CustomerLook GetRandomCustomerLook()
        {
            CustomerLook look = customerLooks.Count > 0 ? customerLooks[Random.Range(0, customerLooks.Count)] : null;
            return look != null && look.normal != null ? look : null;
        }

        private ProductArt FindProductArt(ProductData product)
        {
            if (product == null)
            {
                return null;
            }

            foreach (ProductArt art in productArts)
            {
                if (art != null && art.product == product)
                {
                    return art;
                }
            }

            return null;
        }

        /// <summary>Masa durumuna karşılık gelen gövde rengi.</summary>
        public Color GetTableColor(TableState state)
        {
            switch (state)
            {
                case TableState.Empty: return tableEmptyColor;
                case TableState.Occupied: return tableOccupiedColor;
                case TableState.Dirty: return tableDirtyColor;
                default: return tableLockedColor;
            }
        }

        /// <summary>Sabır barı yeşil mi? (Bahşiş yalnızca yeşilde verilir; bar rengiyle aynı kural.)</summary>
        public bool IsPatienceGreen(float ratio) => ratio > patienceYellowThreshold;

        /// <summary>Sabır oranına (0-1) göre bar rengi: yeşil → sarı → kırmızı.</summary>
        public Color GetPatienceColor(float ratio)
        {
            if (ratio <= patienceRedThreshold)
            {
                return patienceRedColor;
            }

            return ratio <= patienceYellowThreshold ? patienceYellowColor : patienceGreenColor;
        }

        private void OnValidate()
        {
            // Kırmızı eşik sarıdan büyük olamaz.
            if (patienceRedThreshold > patienceYellowThreshold)
            {
                patienceRedThreshold = patienceYellowThreshold;
            }
        }
    }
}
