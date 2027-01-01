using UnityEngine;
using UnityEngine.Serialization;

namespace CutiePie.UI
{
    /// <summary>
    /// Round sonu ekranının ve geliştirme mağazasının zamanlama ve renk ayarları. Asset: Assets/_Project/Data/Salon/RoundEndSettings.asset
    /// (RoundEndUIBuilder yoksa oluşturur). Süreler gerçek zamanlı saniyedir (Time.timeScale'den etkilenmez).
    /// </summary>
    [CreateAssetMenu(fileName = "RoundEndSettings", menuName = "Cutie Pie/UI/Round End Settings")]
    public class RoundEndSettings : ScriptableObject
    {
        [Header("Değer sayma animasyonu")]
        [Tooltip("Toplam kazanç, bahşiş ve en yüksek kombonun sırayla (biri bitince diğeri) 0'dan sonuca sayarak çıkma " +
                 "süresinin toplamı. Her satıra üçte biri düşer; değeri 0 olan satır beklemeden geçilir. Sayma sona doğru yavaşlar.")]
        [FormerlySerializedAs("countUpDuration")]
        [Min(0f)] public float countUpTotalDuration = 1.2f;

        [Tooltip("2x ödülden sonra altının yeni toplama sayarak çıkma süresi.")]
        [Min(0f)] public float bonusCountUpDuration = 0.6f;

        [Tooltip("Panel açıldıktan sonra bu süre boyunca perdeye/karta dokunuş açılış animasyonunu atlamaz (round biterken " +
                 "ekrana basılı kalan ya da o an gelen dokunuş animasyonu yanlışlıkla geçmesin). Butonlar bundan etkilenmez.")]
        [Min(0f)] public float revealSkipGuardDuration = 0.4f;

        [Header("Yıldızlar")]
        [Tooltip("Sayma bittikten sonra ilk yıldıza kadar bekleme.")]
        [Min(0f)] public float firstStarDelay = 0.2f;

        [Tooltip("İki yıldızın dolmaya başlaması arasındaki süre.")]
        [Min(0f)] public float starInterval = 0.45f;

        [Tooltip("Bir yıldızın dolma (büyüyüp yerine oturma) süresi.")]
        [Min(0.01f)] public float starFillDuration = 0.3f;

        [Tooltip("Dolarken yıldızın ulaştığı en büyük ölçek.")]
        [Min(1f)] public float starPopScale = 1.35f;

        public Color starEmptyColor = new Color(0.86f, 0.82f, 0.84f, 1f);
        public Color starFilledColor = new Color(1f, 0.8f, 0.3f, 1f);

        [Header("Panel renkleri (builder prefab'ı kurarken kullanır)")]
        [Tooltip("Arkadaki salonu soluklaştıran perde.")]
        public Color dimColor = new Color(0.25f, 0.18f, 0.22f, 0.55f);

        public Color cardColor = new Color(1f, 0.96f, 0.93f, 1f);
        public Color cardBorderColor = new Color(0.98f, 0.76f, 0.82f, 1f);
        public Color statRowColor = new Color(1f, 0.89f, 0.91f, 1f);
        public Color textColor = new Color(0.42f, 0.27f, 0.32f, 1f);
        public Color earlyEndColor = new Color(0.9f, 0.42f, 0.45f, 1f);

        [Header("Buton renkleri")]
        public Color playAgainColor = new Color(0.55f, 0.84f, 0.62f, 1f);
        public Color adButtonColor = new Color(1f, 0.82f, 0.38f, 1f);
        public Color shopButtonColor = new Color(0.62f, 0.8f, 0.98f, 1f);
        public Color upgradesButtonColor = new Color(0.82f, 0.7f, 0.96f, 1f);
        public Color closeButtonColor = new Color(0.98f, 0.7f, 0.76f, 1f);
        public Color buttonTextColor = new Color(0.3f, 0.2f, 0.25f, 1f);

        [Header("Stok uyarısı")]
        [Tooltip("Round menüsündeki herhangi bir pastanın dolaptaki dilim sayısı bunun ALTINA düşmüşse round sonunda uyarı satırı " +
                 "görünür ve \"Mutfağa git\" öne çıkar. 0: uyarı kapalı.")]
        [Min(0)] public int lowStockSliceThreshold = 3;

        [Tooltip("\"Mutfağa git\" butonunun rengi.")]
        public Color kitchenButtonColor = new Color(1f, 0.72f, 0.52f, 1f);

        [Tooltip("\"Mutfağa git\" nabız animasyonunda ulaşılan en büyük ölçek (1: animasyon yok).")]
        [Min(1f)] public float kitchenPulseScale = 1.06f;

        [Tooltip("Nabız animasyonunun saniyedeki atım sayısı (gerçek zamanlı).")]
        [Min(0f)] public float kitchenPulseFrequency = 1.2f;

        [Header("Rekor rozeti")]
        [Tooltip("Rozetin pembe zemini (builder prefab'ı kurarken kullanır).")]
        public Color recordBadgeColor = new Color(1f, 0.62f, 0.74f, 1f);

        [Tooltip("Rozetin altın kenarı ve köşe yıldızları (builder prefab'ı kurarken kullanır).")]
        public Color recordBorderColor = new Color(1f, 0.8f, 0.3f, 1f);

        [Tooltip("\"Yeni rekor!\" yazısının rengi.")]
        public Color recordTitleColor = Color.white;

        [Tooltip("Rozetin alt satırının (önceki rekor / yıldız rekoru) rengi.")]
        public Color recordDetailColor = new Color(0.5f, 0.2f, 0.3f, 1f);

        [Tooltip("Rozetin arkasındaki parlamanın rengi; saydamlığı aşağıdaki aralıkta dalgalanır.")]
        public Color recordGlowColor = new Color(1f, 0.86f, 0.4f, 1f);

        [Tooltip("Parlamanın en düşük saydamlığı.")]
        [Range(0f, 1f)] public float recordGlowAlphaMin = 0.2f;

        [Tooltip("Parlamanın en yüksek saydamlığı.")]
        [Range(0f, 1f)] public float recordGlowAlphaMax = 0.65f;

        [Tooltip("Yıldızlar dolduktan sonra rozetin zıplayarak çıkma süresi.")]
        [Min(0.01f)] public float recordPopDuration = 0.45f;

        [Tooltip("Zıplama boyunca rozet ölçeği (yatay: 0-1 arası ilerleme). 0'dan başlayıp 1'de bitmeli.")]
        public AnimationCurve recordPopCurve = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.6f, 1.15f), new Keyframe(1f, 1f));

        [Tooltip("Zıplamadan sonra rozetin hafif büyüyüp küçülmesinde ulaşılan en büyük ölçek (1: animasyon yok).")]
        [Min(1f)] public float recordPulseScale = 1.05f;

        [Tooltip("Rozet nabzının ve parlamanın saniyedeki atım sayısı (gerçek zamanlı).")]
        [Min(0f)] public float recordPulseFrequency = 0.9f;

        [Tooltip("Köşe yıldızlarının dönme hızı (derece/saniye).")]
        public float recordSparkleSpinSpeed = 90f;

        [Tooltip("Köşe yıldızlarının pırıltıda küçüldüğü ölçek (1: pırıltı yok).")]
        [Range(0f, 1f)] public float recordSparkleMinScale = 0.7f;

        [Tooltip("Rekor kırılmadığında görünen \"En iyi\" satırının rengi.")]
        public Color bestScoreTextColor = new Color(0.42f, 0.27f, 0.32f, 0.75f);

        [Header("Geliştirme mağazası")]
        [Tooltip("Her geliştirme kartının zemini.")]
        public Color upgradeCardColor = new Color(1f, 0.91f, 0.86f, 1f);

        [Tooltip("Geliştirmenin simgesi yoksa görünen yer tutucu kutunun rengi.")]
        public Color upgradeIconColor = new Color(0.82f, 0.7f, 0.96f, 1f);

        [Tooltip("Satın alınabilir geliştirmenin buton rengi. Altın yetmezse buton soluk görünür.")]
        public Color buyButtonColor = new Color(0.55f, 0.84f, 0.62f, 1f);

        [Tooltip("En üst seviyedeki geliştirmenin \"Tam\" buton rengi (soluklaşmaz).")]
        public Color maxedButtonColor = new Color(1f, 0.82f, 0.38f, 1f);

        [Tooltip("Altın simgesi (fiyat ve mevcut altın).")]
        public Color goldIconColor = new Color(1f, 0.76f, 0.2f, 1f);

        [Header("Ayarlar")]
        [Tooltip("Etkin dilin buton rengi (SettingsPanel çalışma zamanında uygular).")]
        public Color languageSelectedColor = new Color(0.55f, 0.84f, 0.62f, 1f);

        [Tooltip("Seçili olmayan dilin buton rengi.")]
        public Color languageIdleColor = new Color(1f, 0.91f, 0.86f, 1f);

        [Tooltip("Ayarlar panelinin köşesindeki sürüm yazısı.")]
        public Color versionTextColor = new Color(0.42f, 0.27f, 0.32f, 0.6f);
    }
}
