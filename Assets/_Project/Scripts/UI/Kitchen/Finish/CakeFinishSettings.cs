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

        [Tooltip("Bıçağın bir çizgiyi baştan sona kesme süresi (sn).")]
        [Min(0.01f)] public float knifeDuration = 0.35f;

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
