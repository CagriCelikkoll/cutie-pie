using System.Collections.Generic;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// G43 görsel geri bildirim ayarları: düğmeye basma efekti (ButtonPressFeedback) ve konfeti (ConfettiBurst).
    /// Asset: Assets/_Project/Data/Salon/UIFeedbackSettings.asset ("Cutie Pie/UI/Geri Bildirim/..." menüleri yoksa oluşturur).
    /// Süreler gerçek zamanlı saniyedir (Time.timeScale'den etkilenmez); uzunluklar tuval pikselidir (1920x1080 referans).
    /// </summary>
    [CreateAssetMenu(fileName = "UIFeedbackSettings", menuName = "Cutie Pie/UI/UI Feedback Settings")]
    public class UIFeedbackSettings : ScriptableObject
    {
        [Header("Düğmeye basma")]
        [Tooltip("Basılı düğmenin küçüldüğü ölçek (1 = değişmez).")]
        [Range(0.5f, 1f)] public float buttonPressedScale = 0.92f;

        [Tooltip("Basınca küçülme süresi.")]
        [Min(0f)] public float buttonPressDuration = 0.06f;

        [Tooltip("Bırakınca eski boyuna dönme süresi (taşma dahil).")]
        [Min(0f)] public float buttonReleaseDuration = 0.2f;

        [Tooltip("Bırakınca kısa bir an ulaşılan ölçek (1 = taşma yok). Parmak düğmeden kayarsa veya sürükleme başlarsa taşma olmaz.")]
        [Range(1f, 1.3f)] public float buttonReleaseOvershoot = 1.05f;

        [Header("Konfeti: adet")]
        [Tooltip("3 yıldız veya yeni rekorda patlayan parça sayısı.")]
        [Min(0)] public int confettiCount = 60;

        [Tooltip("3 yıldız ve yeni rekor birlikte olunca patlayan parça sayısı (tek, daha büyük patlama).")]
        [Min(0)] public int confettiBigCount = 90;

        [Tooltip("Aynı anda ekranda olabilecek en fazla parça (havuz sınırı); fazlası atlanır.")]
        [Min(1)] public int confettiMaxPieces = 150;

        [Header("Konfeti: görünüm")]
        [Tooltip("Parça renkleri; her parçaya rastgele biri verilir (oyun renkleri: pembe, lila, mint, sarı). " +
                 "Krem kullanılmaz: krem kartın üstünde görünmez.")]
        public List<Color> confettiColors = new List<Color>
        {
            new Color(1f, 0.62f, 0.74f, 1f),
            new Color(0.78f, 0.64f, 0.96f, 1f),
            new Color(0.6f, 0.9f, 0.78f, 1f),
            new Color(1f, 0.84f, 0.32f, 1f),
        };

        [Tooltip("Parça şekilleri; her parçaya rastgele biri verilir. Boşsa konfeti şablonundaki sprite kullanılır.")]
        public List<Sprite> confettiSprites = new List<Sprite>();

        [Tooltip("Parçanın uzun kenarı (piksel): en küçük ve en büyük.")]
        public Vector2 confettiSizeRange = new Vector2(16f, 28f);

        [Tooltip("Kısa kenarın uzun kenara oranı: en küçük ve en büyük (1 = kare/daire, küçük = şerit).")]
        public Vector2 confettiAspectRange = new Vector2(0.45f, 1f);

        [Header("Konfeti: hareket")]
        [Tooltip("Çıkış hızı (piksel/saniye): en küçük ve en büyük.")]
        public Vector2 confettiSpeedRange = new Vector2(900f, 1600f);

        [Tooltip("Çıkış yönünün yukarıdan sağa/sola en fazla sapması (derece).")]
        [Range(0f, 180f)] public float confettiSpreadAngle = 70f;

        [Tooltip("Yerçekimi (piksel/saniye²).")]
        [Min(0f)] public float confettiGravity = 2200f;

        [Tooltip("Hava direnci: hız her saniye bu oranda azalır (0 = direnç yok).")]
        [Min(0f)] public float confettiDrag = 1.6f;

        [Tooltip("Dönme hızı (derece/saniye): en büyük mutlak değer; her parçaya -değer..+değer arası verilir.")]
        [Min(0f)] public float confettiMaxSpin = 540f;

        [Tooltip("Yaprak gibi sallanmanın yatay genliği (piksel/saniye) ve sıklığı (Hz).")]
        public Vector2 confettiSway = new Vector2(120f, 2.5f);

        [Tooltip("Parçanın ömrü (saniye): en küçük ve en büyük.")]
        public Vector2 confettiLifetimeRange = new Vector2(1.6f, 2.4f);

        [Tooltip("Ömrün sonunda solma süresi (saniye).")]
        [Min(0f)] public float confettiFadeDuration = 0.4f;
    }
}
