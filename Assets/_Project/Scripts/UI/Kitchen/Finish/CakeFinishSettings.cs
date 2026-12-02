using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Süsle / Dilimle ekranının (G25, CakeFinishPanel) süre ve renk ayarları. Asset: Data/Tezgah/CakeFinishSettings.asset.
    /// Genel renkler (zemin, yazı, pembe, yeşil) CounterSettings'ten gelir; uçan dilimler OvenPanelSettings'i kullanır.
    /// </summary>
    [CreateAssetMenu(fileName = "CakeFinishSettings", menuName = "Cutie Pie/Counter/Cake Finish Settings")]
    public class CakeFinishSettings : ScriptableObject
    {
        [Header("Kesik çizgiler")]
        [Tooltip("Kesilmemiş çizginin çizgi parçalarının rengi.")]
        public Color dashColor = new Color(0.36f, 0.23f, 0.18f, 0.7f);

        [Tooltip("Kesilmiş çizginin rengi.")]
        public Color cutColor = new Color(0.36f, 0.23f, 0.18f, 1f);

        [Tooltip("Yer tutucu bıçağın rengi.")]
        public Color knifeColor = new Color(0.62f, 0.66f, 0.72f, 1f);

        [Header("Sürükle-kes (G26)")]
        [Tooltip("Kaydırma en az kek çapının bu kadarı uzunlukta olmalı.")]
        [Range(0.1f, 1f)] public float minSwipeRatio = 0.6f;

        [Tooltip("Kaydırma, kek merkezine en fazla kek yarıçapının bu kadarı uzaktan geçebilir.")]
        [Range(0f, 1f)] public float maxCenterDistanceRatio = 0.5f;

        [Tooltip("Kaydırmanın açısı çizgiden en fazla bu kadar sapabilir (derece, yön fark etmez).")]
        [Range(1f, 45f)] public float maxSwipeAngle = 25f;

        [Tooltip("Kesilince pastanın sallanma süresi (sn) ve en büyük açısı (derece).")]
        [Min(0.01f)] public float shakeDuration = 0.3f;

        [Range(0f, 30f)] public float shakeDegrees = 4f;

        [Header("Uçan dilimler (G26)")]
        [Tooltip("Tarif id'si → dilim görseli. Kaydı olmayan tarifte ürünün simgesi uçar. Builder yalnızca boş kayıtları doldurur.")]
        public RecipeSpriteEntry[] sliceSprites = new RecipeSpriteEntry[0];

        [Header("Dolap hedefi")]
        [Tooltip("Dilim dolaba inince hedefin büyüme oranı.")]
        [Min(1f)] public float targetPopScale = 1.12f;

        [Min(0.01f)] public float targetPopDuration = 0.15f;

        [Header("Özet")]
        [Tooltip("Özet göründükten sonra dolaba dönmeden önce beklenen süre (sn).")]
        [Min(0f)] public float summaryDuration = 1.5f;

        [Tooltip("Kusursuz yıldızının belirirken ulaştığı en büyük ölçek.")]
        [Min(1f)] public float starPopScale = 1.35f;

        [Min(0.01f)] public float starPopDuration = 0.35f;

        [Tooltip("Pasta artık fırında değilse (toplanamadı) dolaba dönmeden önce beklenen süre (sn).")]
        [Min(0f)] public float failCloseDelay = 1.5f;
    }
}
