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

        [Tooltip("Süs bırakılırken elipsin dışına en fazla bu kadar (yarıçap oranı) taşan nokta kabul edilir; daha uzağı pastanın dışıdır.")]
        [Range(0f, 0.5f)] public float dropMargin = 0.08f;

        [Header("Gövde")]
        public BaseArt[] bases = new BaseArt[0];

        [Tooltip("Taban seçilmemişse ya da eşlemesi yoksa çizilen gövde (rengi verilerek boyanır).")]
        public Sprite defaultBody;

        [Tooltip("Eşlemesi olmayan krema için üst katman (parçanın rengiyle boyanır).")]
        public Sprite defaultTop;

        [Header("Kremalar")]
        public CreamArt[] creams = new CreamArt[0];

        [Header("Süsler (ızgara sırası)")]
        public DecorationArt[] decorations = new DecorationArt[0];

        [Header("Aletler ve düğmeler")]
        public Sprite coverIcon;
        public Sprite pipeIcon;
        public Sprite undoIcon;
        public Sprite spatula;

        [Tooltip("Gül konabilecek yeri gösteren kesik çizgili daire.")]
        public Sprite roseGhost;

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
