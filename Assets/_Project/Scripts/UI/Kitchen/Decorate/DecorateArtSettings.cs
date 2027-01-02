using System;
using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsleme ekranının (G28) yandan görünüm çizimleri ve tat eşlemesi. Asset: Data/Tezgah/DecorateArtSettings.asset
    /// ("Cutie Pie/UI/Süsle-Dilimle Oluştur" ve "Cutie Pie/UI/Sipariş Ekranını Kur" yoksa oluşturur, boş kayıtları
    /// Art/Cizim/Susle'deki çizimlerle doldurur; dolu kayıtlara dokunmaz).
    /// Core verisi (CakePartData, çeviri anahtarları) değişmez: krema ve süs id'leri burada tat adına, çizime eşlenir.
    /// - Kremalar: liste KitchenSettings.GetParts(Cream)'den gelir; eşlemesi olmayan krema Core'daki adı ve rengiyle görünür.
    /// - Süsler: ızgara bu listedeki sıradadır. CakePartData'ya bağlı süs (part dolu) CakeBuild'e yazılır ve puana girer;
    ///   bağsız süs yalnızca görseldir. Listede olmayan Decoration parçaları ızgaranın sonuna kendi görseliyle eklenir.
    /// - Pasta çizimleri (stand, gövde, üst krema) aynı boyda (artSize) üst üste konur; konumlar bu tuvale oranlıdır.
    /// </summary>
    [CreateAssetMenu(fileName = "DecorateArtSettings", menuName = "Cutie Pie/Counter/Decorate Art Settings")]
    public class DecorateArtSettings : ScriptableObject
    {
        /// <summary>Bir krema tadının çizimleri.</summary>
        [Serializable]
        public class CreamArt
        {
            [Tooltip("CakePartData.id (tür: Cream), ör. cream_white.")]
            public string creamId;

            [Tooltip("Tat adının yerelleştirme anahtarı (ör. kitchen.decorate.cream.vanilla → \"Vanilyalı krema\").")]
            public string nameKey;

            [Tooltip("Kremalar listesindeki küçük resim (krema_ikon_*).")]
            public Sprite icon;

            [Tooltip("\"Üstünü kapla\" katmanı (krema_ust_*), pasta tuvaliyle aynı boyda.")]
            public Sprite top;

            [Tooltip("\"Torbayla sık\" ile kenara çıkan gül (gul_*).")]
            public Sprite rose;

            [Tooltip("Parmağı takip eden krema torbası (torba_*).")]
            public Sprite bag;
        }

        /// <summary>Kek tabanının yandan gövde çizimi.</summary>
        [Serializable]
        public class BaseArt
        {
            [Tooltip("CakePartData.id (tür: Base), ör. base_chocolate.")]
            public string baseId;

            [Tooltip("Pasta gövdesi (pasta_yan_*), pasta tuvaliyle aynı boyda.")]
            public Sprite body;
        }

        /// <summary>Süsler ızgarasındaki tek süs.</summary>
        [Serializable]
        public class DecorationArt
        {
            [Tooltip("Ekran kimliği. part doluysa kimlik part.id'dir (CakeBuild'e o yazılır); boşsa süs yalnızca görseldir.")]
            public string id;

            [Tooltip("İsteğe bağlı Core parçası (tür: Decoration). Boşsa süs puana girmez ve CakeBuild'e yazılmaz.")]
            public CakePartData part;

            [Tooltip("Süs adının yerelleştirme anahtarı.")]
            public string nameKey;

            [Tooltip("Süsler ızgarasındaki resim (sus_*).")]
            public Sprite icon;

            [Tooltip("Pastanın üstündeki resim; boşsa icon kullanılır (ör. sus_serpinti_pastada).")]
            public Sprite onCake;

            [Tooltip("Pastadaki boyu: çizimin piksel boyu × bu oran, pasta tuvali pikseli cinsinden.")]
            [Min(0.01f)] public float scaleOnCake = 0.45f;

            [Tooltip("Süsün yüzeye oturduğu nokta, çizimin altından yukarı oranı (0 = alt kenar, 0,5 = orta).")]
            [Range(0f, 1f)] public float pivotY = 0.2f;

            /// <summary>CakeBuild'de ve seçimde kullanılan kimlik.</summary>
            public string DecorationId => part != null && !string.IsNullOrEmpty(part.id) ? part.id : id;

            /// <summary>Pastaya konunca puana girer mi (Core parçasına bağlı).</summary>
            public bool IsScored => part != null && !string.IsNullOrEmpty(part.id);

            public Sprite CakeSprite => onCake != null ? onCake : icon;
        }

        /// <summary>Pencereli pasta kutusunun çizimleri (G32).</summary>
        [Serializable]
        public class BoxArt
        {
            [Tooltip("CakePartData.id (tür: Box), ör. box_pink.")]
            public string boxId;

            [Tooltip("Kutunun arkası (kutu_<renk>_arka), en arkada; boyu boxSize.")]
            public Sprite back;

            [Tooltip("Kutunun ön paneli (kutu_<renk>_on): ortası şeffaf pencere, en önde; boyu boxSize.")]
            public Sprite front;

            [Tooltip("Kutu adımındaki seçenek kartının resmi (kutu_<renk>_ikon).")]
            public Sprite icon;

            /// <summary>Pasta kutu içinde çizilebilir mi (arka ve ön çizimi dolu).</summary>
            public bool HasArt => back != null && front != null;
        }

        [Header("Pasta tuvali (yandan görünüm)")]
        [Tooltip("Üst üste konan pasta çizimlerinin piksel boyu (stand, gövde, üst krema aynı boyda).")]
        public Vector2 artSize = new Vector2(1520f, 1384f);

        [Tooltip("Pasta standı (en arkada, gölgesi dahil).")]
        public Sprite stand;

        [Tooltip("Üst yüzeyi (elips) çevreleyen dikdörtgenin sol altı, tuvale oranlı (0–1, y yukarı). " +
                 "CakeBuild süs koordinatı bu dikdörtgene eşlenir.")]
        public Vector2 topSurfaceMin = new Vector2(0.11f, 0.75f);

        [Tooltip("Üst yüzey dikdörtgeninin sağ üstü, tuvale oranlı (0–1, y yukarı).")]
        public Vector2 topSurfaceMax = new Vector2(0.89f, 0.935f);

        [Tooltip("Sipariş ekranı (CakeBuilder): süs bırakılırken elipsin dışına en fazla bu kadar (yarıçap oranı) taşan nokta " +
                 "kabul edilir; daha uzağı pastanın dışıdır. Süsle ekranı decorationSnapDistance'ı kullanır.")]
        [Range(0f, 0.5f)] public float dropMargin = 0.08f;

        [Header("Gövde")]
        public BaseArt[] bases = new BaseArt[0];

        [Tooltip("Taban seçilmemişse ya da eşlemesi yoksa çizilen gövde (rengi verilerek boyanır).")]
        public Sprite defaultBody;

        [Tooltip("Taban henüz seçilmemişken gövdenin rengi: soluk, gri bir siluet (kremalı ya da tatlı bir kek gibi görünmesin).")]
        public Color emptyBodyColor = new Color(0.85f, 0.8f, 0.8f, 0.45f);

        [Tooltip("Eşlemesi olmayan krema için üst katman (parçanın rengiyle boyanır).")]
        public Sprite defaultTop;

        [Header("Kremalar")]
        public CreamArt[] creams = new CreamArt[0];

        [Header("Süsler (ızgara sırası)")]
        public DecorationArt[] decorations = new DecorationArt[0];

        [Header("Kutu (G32)")]
        [Tooltip("Kutu çizimlerinin (arka ve ön) piksel boyu.")]
        public Vector2 boxSize = new Vector2(2000f, 2040f);

        [Tooltip("Pasta tuvalinin (artSize) kutu resmi içindeki sol üst köşesi, piksel (x sağa, y aşağı; aynı ölçek).")]
        public Vector2 boxCakeOffset = new Vector2(240f, 544f);

        [Tooltip("Kutu eşlemesi. Eşlemesi (arka + ön) olmayan kutu, pastanın arkasında renkli yer tutucu olarak çizilir.")]
        public BoxArt[] boxes = new BoxArt[0];

        [Header("Süsleri sürükleme (G28-C)")]
        [Tooltip("Pastaya en fazla bu kadar süs konabilir; dolunca aşçı \"Pasta doldu!\" der.")]
        [Min(1)] public int maxDecorations = 15;

        [Tooltip("Süs üst elipsin dışına bırakılırsa ama kenara bu kadar yakınsa (pasta tuvali pikseli) kenardaki en yakın " +
                 "noktaya oturur; daha uzağa bırakılan yeni süs konmaz, pastadan sürüklenen süs silinir.")]
        [Min(0f)] public float decorationSnapDistance = 60f;

        [Tooltip("Sürüklenen süs parmağın bu kadar üstünde durur (tasarım alanı pikseli), parmak süsü kapatmasın.")]
        [Min(0f)] public float dragLift = 90f;

        [Tooltip("Pastadaki süs tutulunca önce parmağın altında kalır; parmak bu kadar yol alınca (tasarım alanı pikseli) " +
                 "süs yavaşça parmağın üstüne (dragLift) çıkar.")]
        [Min(1f)] public float dragLiftBlend = 40f;

        [Tooltip("Sürüklenen süsün pastadaki boyuna göre büyüklüğü.")]
        [Min(0.1f)] public float dragScale = 1.1f;

        [Tooltip("Pastanın dışına bırakılan süsün küçülüp solarak kaybolma süresi (saniye).")]
        [Min(0f)] public float removeDuration = 0.2f;

        [Header("Aletler ve düğmeler")]
        public Sprite coverIcon;
        public Sprite pipeIcon;
        public Sprite undoIcon;
        public Sprite spatula;

        [Tooltip("Gül konabilecek yeri gösteren kesik çizgili daire.")]
        public Sprite roseGhost;

        [Header("Üstünü kapla")]
        [Tooltip("Kaplanmış sayılmak için üst elipsin bu oranı spatulayla sürülmeli (0–1).")]
        [Range(0.1f, 1f)] public float coverThreshold = 0.6f;

        [Tooltip("Kaplama ızgarası (elipsin içindeki hücreler sayılır): x yatay, y dikey hücre sayısı.")]
        public Vector2Int coverGrid = new Vector2Int(10, 4);

        [Tooltip("Spatulanın sürdüğü yarıçap, elips uzayında (elipsin yarıçapı 1).")]
        [Range(0.05f, 1f)] public float coverBrushRadius = 0.35f;

        [Tooltip("Parmak hep aynı yerde dolansa da krema boş yerlere yayılır ve en geç bu kadar saniyelik sürmeyle biter.")]
        [Min(0.1f)] public float coverSpreadSeconds = 3f;

        [Tooltip("Kaplama en az bu kadar saniyelik sürme ister (tek dokunuş ya da tek hızlı çizik bitirmez).")]
        [Min(0f)] public float coverMinSeconds = 0.6f;

        [Tooltip("Parmak son sayılan yerden bu kadar uzaklaşmadan sürme süresi işlemez (tasarım alanı pikseli).")]
        [Min(1f)] public float coverMoveStep = 24f;

        [Tooltip("İki adım arasında en çok bu kadar saniye sayılır (parmak pastada bekletilirse süre işlemez).")]
        [Min(0.01f)] public float coverMaxStepSeconds = 0.3f;

        [Tooltip("Bitmeden hemen önce kremanın en yüksek belirginliği (0–1); bitince tam görünür.")]
        [Range(0.1f, 1f)] public float coverPaintMaxAlpha = 0.65f;

        [Tooltip("Spatula çiziminin tasarım alanındaki ölçeği (çizim pikseli × bu).")]
        [Min(0.01f)] public float spatulaScale = 0.4f;

        [Tooltip("Spatulada parmağın durduğu nokta (çizime oranlı, 0,0 sol alt).")]
        public Vector2 spatulaPivot = new Vector2(0.5f, 0.82f);

        [Tooltip("Spatulanın eğikliği (derece, + saat yönünün tersi).")]
        public float spatulaAngle = -25f;

        [Header("Torbayla sık")]
        [Tooltip("Gül yuvaları: süs yüzeyine oranlı konumlar (CakeBuild koordinatı, 0,0 sol alt). Elipsin kenarı boyunca dizilir.")]
        public Vector2[] roseSlots =
        {
            new Vector2(0.5f, 0.93f), new Vector2(0.247f, 0.848f), new Vector2(0.091f, 0.633f), new Vector2(0.091f, 0.367f),
            new Vector2(0.247f, 0.152f), new Vector2(0.5f, 0.07f), new Vector2(0.753f, 0.152f), new Vector2(0.909f, 0.367f),
            new Vector2(0.909f, 0.633f), new Vector2(0.753f, 0.848f)
        };

        [Tooltip("Gülün pastadaki tam boyu: çizimin piksel boyu × bu oran, pasta tuvali pikseli cinsinden.")]
        [Min(0.01f)] public float roseScale = 0.7f;

        [Tooltip("Gülde yuvaya (pastanın yüzeyine) oturan nokta, çizime oranlı (0,0 sol alt): katlı kremanın tabanı. " +
                 "Gül bu noktadan büyür.")]
        public Vector2 rosePivot = new Vector2(0.5f, 0.18f);

        [Tooltip("Parmak bir yuvaya bu kadar yakınken (elips uzayında) hareket ettikçe o yuvadaki gül büyür.")]
        [Range(0.05f, 1f)] public float pipeSnapRadius = 0.3f;

        [Tooltip("Gülün 0'dan tam boya gelmesi için parmağın yuvanın yakınında gezinmesi gereken yol (tasarım alanı pikseli). " +
                 "Parmak dururken gül büyümez.")]
        [Min(1f)] public float roseGrowDistance = 80f;

        [Tooltip("Parmak kalkınca bu boyun altında kalan güller silinir (0–1).")]
        [Range(0f, 1f)] public float roseMinSize = 0.25f;

        [Tooltip("Gül büyürken torbanın ezilme miktarı (0 = hiç; 0,15 = boyu %15 kısalır, eni %15 genişler).")]
        [Range(0f, 0.5f)] public float bagSquash = 0.15f;

        [Tooltip("Parmak durunca ezilmiş torbanın gevşeyip normal boyuna dönme süresi (saniye).")]
        [Min(0.01f)] public float bagRelaxDuration = 0.15f;

        [Tooltip("Parmak kalkınca aletin (torba / spatula) solarak kaybolma süresi (saniye).")]
        [Min(0f)] public float cursorFadeDuration = 0.2f;

        [Tooltip("Krema torbası çiziminin tasarım alanındaki ölçeği (çizim pikseli × bu).")]
        [Min(0.01f)] public float bagScale = 0.36f;

        [Tooltip("Torbada parmağın durduğu nokta: torbanın ucu (çizime oranlı, 0,0 sol alt).")]
        public Vector2 bagPivot = new Vector2(0.88f, 0.06f);

        [Tooltip("Arka plan (fayans + mermer tezgâh).")]
        public Sprite background;

        // ------------------------------------------------------------------ Arama

        public CreamArt FindCream(string creamId)
        {
            if (creams == null || string.IsNullOrEmpty(creamId))
            {
                return null;
            }

            foreach (CreamArt entry in creams)
            {
                if (entry != null && entry.creamId == creamId)
                {
                    return entry;
                }
            }

            return null;
        }

        public BaseArt FindBase(string baseId)
        {
            if (bases == null || string.IsNullOrEmpty(baseId))
            {
                return null;
            }

            foreach (BaseArt entry in bases)
            {
                if (entry != null && entry.baseId == baseId)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Kutunun eşlemesi; yoksa null.</summary>
        public BoxArt FindBox(string boxId)
        {
            if (boxes == null || string.IsNullOrEmpty(boxId))
            {
                return null;
            }

            foreach (BoxArt entry in boxes)
            {
                if (entry != null && entry.boxId == boxId)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>
        /// Pasta tuvalinin kutu resmi içindeki yeri, kutuya oranlı (0–1, 0,0 sol alt). Boyu artSize, sol üstü boxCakeOffset.
        /// </summary>
        public Rect CakeRectInBox
        {
            get
            {
                if (boxSize.x <= 0f || boxSize.y <= 0f)
                {
                    return new Rect(0f, 0f, 1f, 1f);
                }

                float xMin = boxCakeOffset.x / boxSize.x;
                float yMax = 1f - boxCakeOffset.y / boxSize.y;
                float width = artSize.x / boxSize.x;
                float height = artSize.y / boxSize.y;
                return new Rect(xMin, yMax - height, width, height);
            }
        }

        /// <summary>Kimliği (bağlıysa parçanın id'si) eşleşen süs; yoksa null.</summary>
        public DecorationArt FindDecoration(string decorationId)
        {
            if (decorations == null || string.IsNullOrEmpty(decorationId))
            {
                return null;
            }

            foreach (DecorationArt entry in decorations)
            {
                if (entry != null && entry.DecorationId == decorationId)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Kremanın tat adı anahtarı; eşleme yoksa Core'daki ad.</summary>
        public string CreamNameKey(CakePartData cream)
        {
            if (cream == null)
            {
                return string.Empty;
            }

            CreamArt entry = FindCream(cream.id);
            return entry != null && !string.IsNullOrEmpty(entry.nameKey) ? entry.nameKey : cream.nameKey;
        }

        /// <summary>Süsün ad anahtarı; eşleme yoksa Core'daki ad.</summary>
        public string DecorationNameKey(CakePartData decoration)
        {
            if (decoration == null)
            {
                return string.Empty;
            }

            DecorationArt entry = FindDecoration(decoration.id);
            return entry != null && !string.IsNullOrEmpty(entry.nameKey) ? entry.nameKey : decoration.nameKey;
        }

        /// <summary>Pastadaki süs resmi; eşleme yoksa parçanın kendi resmi (o da yoksa null).</summary>
        public Sprite DecorationCakeSprite(CakePartData decoration)
        {
            if (decoration == null)
            {
                return null;
            }

            DecorationArt entry = FindDecoration(decoration.id);
            return entry != null && entry.CakeSprite != null ? entry.CakeSprite : decoration.sprite;
        }

        /// <summary>Kremanın gül çizimi; eşleme yoksa null (çizen taraf hayalet daireyi kremanın rengiyle boyar).</summary>
        public Sprite RoseSprite(string creamId)
        {
            CreamArt entry = FindCream(creamId);
            return entry != null ? entry.rose : null;
        }

        /// <summary>Kremanın torba çizimi; eşleme yoksa ilk eşlemenin torbası (o da yoksa null).</summary>
        public Sprite BagSprite(string creamId)
        {
            CreamArt entry = FindCream(creamId);
            if (entry != null && entry.bag != null)
            {
                return entry.bag;
            }

            if (creams != null)
            {
                foreach (CreamArt other in creams)
                {
                    if (other != null && other.bag != null)
                    {
                        return other.bag;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Izgarada gösterilecek süsler: önce bu listedeki sıra, sonra listede olmayan Decoration parçaları
        /// (Core'daki ad ve resimleriyle). kitchen null ise yalnızca liste.
        /// </summary>
        public void CollectDecorations(KitchenSettings kitchen, System.Collections.Generic.List<DecorationArt> result)
        {
            result.Clear();
            if (decorations != null)
            {
                foreach (DecorationArt entry in decorations)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.DecorationId))
                    {
                        result.Add(entry);
                    }
                }
            }

            CakePartData[] parts = kitchen != null ? kitchen.GetParts(CakePartType.Decoration) : null;
            if (parts == null)
            {
                return;
            }

            foreach (CakePartData part in parts)
            {
                if (part != null && !string.IsNullOrEmpty(part.id) && FindDecoration(part.id) == null)
                {
                    result.Add(new DecorationArt { id = part.id, part = part, nameKey = part.nameKey, icon = part.sprite });
                }
            }
        }
    }
}
