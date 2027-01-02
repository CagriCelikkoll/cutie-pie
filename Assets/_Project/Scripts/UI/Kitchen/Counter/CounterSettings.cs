using System;
using System.Collections.Generic;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>Kaseye düşen malzemenin kasenin içinde görünen katmanı (G30): malzeme id'si → kase_ici_* çizimi.</summary>
    [Serializable]
    public class BowlLayerEntry
    {
        [Tooltip("Malzemenin id'si (IngredientData.id; ör. milk, flour).")]
        public string ingredientId;

        [Tooltip("Kasenin içinde görünen çizim (kase_arka ile aynı boyut ve konumda).")]
        public Sprite sprite;
    }

    /// <summary>
    /// Tezgâh ekranının (G23) renk, animasyon ve karıştırma hassasiyeti ayarları.
    /// Asset: Assets/_Project/Data/Tezgah/CounterSettings.asset ("Cutie Pie/UI/Tezgâh Oluştur" yoksa oluşturur).
    /// Uzunluklar 1920x1080 tasarım pikselidir (DesignAreaFitter ölçeğinden bağımsız); süreler gerçek zamanlı saniyedir.
    /// </summary>
    [CreateAssetMenu(fileName = "CounterSettings", menuName = "Cutie Pie/UI/Counter Settings")]
    public class CounterSettings : ScriptableObject
    {
        [Header("Ortak palet")]
        public Color backgroundColor = Hex(0xFF, 0xF4, 0xEA);
        public Color textColor = Hex(0x5B, 0x3A, 0x2E);
        public Color mutedTextColor = Hex(0xB2, 0x9C, 0x92);
        public Color pinkColor = Hex(0xF4, 0x8F, 0xA6);
        public Color pinkBorderColor = Hex(0xB4, 0x53, 0x6A);
        public Color goldColor = Hex(0xF6, 0xC6, 0x4E);
        public Color greenColor = Hex(0x7E, 0xD3, 0xA6);
        public Color grayColor = Hex(0xE7, 0xDC, 0xD6);
        public Color buttonTextColor = Color.white;

        [Tooltip("Bırakma onayının arkasındaki perde.")]
        public Color dimColor = new Color(0.36f, 0.23f, 0.18f, 0.45f);

        [Header("Üst bar ve ipucu çubuğu")]
        public Color barColor = Hex(0xFF, 0xE6, 0xEC);
        public Color progressBackColor = Hex(0xF3, 0xE3, 0xDC);
        public Color progressFillColor = Hex(0xF4, 0x8F, 0xA6);

        [Header("Tezgâh ve aşçı (yer tutucu)")]
        public Color counterColor = Hex(0xEC, 0xCB, 0xA8);
        public Color counterEdgeColor = Hex(0xC9, 0x9A, 0x72);
        public Color chefSkinColor = Hex(0xFC, 0xD9, 0xC0);
        public Color chefHatColor = Color.white;
        public Color chefCheekColor = Hex(0xF7, 0xA8, 0xB8);
        public Color bubbleColor = Color.white;

        [Header("Tepsi ve malzeme kartı")]
        public Color trayColor = Hex(0xFF, 0xFB, 0xF7);
        public Color trayBorderColor = Hex(0xF2, 0xC4, 0xCF);
        public Color cardColor = Hex(0xFF, 0xF4, 0xEA);

        [Tooltip("Kaseye eklenmiş kartın zemini.")]
        public Color cardAddedColor = Hex(0xF1, 0xEB, 0xE7);

        [Tooltip("Eklenmiş kartta görselin ve yazıların saydamlığı (soluk görünüm).")]
        [Range(0f, 1f)] public float addedAlpha = 0.45f;

        [Tooltip("Sürüklenirken kartta kalan görselin saydamlığı.")]
        [Range(0f, 1f)] public float draggingAlpha = 0.3f;

        [Tooltip("Sıradaki malzeme kartının yukarı kalkma miktarı.")]
        public float suggestedLift = 14f;

        [Tooltip("Sıradaki kartın parlamasının saniyedeki nabız sayısı.")]
        [Min(0.01f)] public float suggestedPulsesPerSecond = 1.4f;

        [Range(0f, 1f)] public float glowMinAlpha = 0.35f;
        [Range(0f, 1f)] public float glowMaxAlpha = 1f;

        [Tooltip("Kartın yükselip inme hızı (saniyede yaklaşma oranı).")]
        [Min(0.01f)] public float liftSpeed = 10f;

        [Tooltip("Kartın yüksekliği hedefe bu kadar (piksel) yaklaşınca doğrudan hedefe oturur; titremeyi önler.")]
        [Min(0f)] public float liftSnapThreshold = 0.05f;

        [Tooltip("Kase dışında bırakılan malzemenin karta geri dönüş süresi.")]
        [Min(0.01f)] public float returnDuration = 0.25f;

        [Tooltip("Sürüklenen malzeme görselinin boyutu.")]
        [Min(1f)] public float dragIconSize = 110f;

        [Header("Kase")]
        public Color bowlColor = Hex(0xDD, 0xEE, 0xF4);
        public Color bowlRimColor = Hex(0xB9, 0xD9, 0xE6);

        [Tooltip("Malzeme sürüklenip kasenin üstüne gelince görünen parıltı.")]
        public Color bowlHoverColor = new Color(0.96f, 0.78f, 0.31f, 0.55f);

        public Color ringTrackColor = Hex(0xF0, 0xE4, 0xDE);
        public Color ringFillColor = Hex(0x7E, 0xD3, 0xA6);

        [Tooltip("Hamur seviyesi: ilk malzemede ve son malzemede hamurun ölçeği.")]
        [Range(0.1f, 1f)] public float batterMinScale = 0.55f;

        [Range(0.1f, 1f)] public float batterMaxScale = 0.92f;

        [Tooltip("Malzeme düşünce hamurun malzeme rengine kayıp geri dönme süresi.")]
        [Min(0.01f)] public float dropFlashDuration = 0.45f;

        [Tooltip("Malzeme düşünce hamur rengi malzeme rengine ne kadar kayar (0–1).")]
        [Range(0f, 1f)] public float dropFlashStrength = 0.6f;

        [Tooltip("Malzeme düşünce kasenin zıplama ölçeği ve süresi.")]
        [Min(1f)] public float dropPopScale = 1.07f;

        [Min(0.01f)] public float dropPopDuration = 0.2f;

        [Header("Karıştırma hassasiyeti")]
        [Tooltip("Kase merkezine bundan yakın hareketler sayılmaz (açı ölçülemez, titreme olur).")]
        [Min(0f)] public float minMixRadius = 40f;

        [Tooltip("Tek sürükleme olayında bundan büyük açı değişimi 'sıçrama' sayılır ve eklenmez.")]
        [Range(1f, 180f)] public float maxMixStepDegrees = 60f;

        [Tooltip("Parmak son sayılan yerden bu kadar uzaklaşmadan hareket sayılmaz (piksel): titreyen parmak karıştırmaz.")]
        [Min(1f)] public float minMixStep = 30f;

        [Tooltip("Düz (sağa sola) karıştırma: alınan yol, bu yarıçaptaki dairenin yayı gibi açıya çevrilir (piksel).")]
        [Min(1f)] public float mixLinearRadius = 200f;

        [Tooltip("Tek sürükleme olayında bundan uzun yol 'sıçrama' sayılır ve eklenmez (piksel).")]
        [Min(1f)] public float maxMixStepDistance = 200f;

        [Tooltip("Kaşığı süren parmak uzaklığı en fazla bu kadar sayılır.")]
        [Min(0f)] public float spoonMaxRadius = 140f;

        [Tooltip("Kaşığın kase ağzındaki orta noktası (kase merkezine göre).")]
        public Vector2 spoonCenter = new Vector2(0f, 60f);

        [Tooltip("Parmak hareketinin kaşığa yansıma oranı (kase yandan göründüğü için y küçüktür).")]
        public Vector2 spoonMotionScale = new Vector2(0.75f, 0.1f);

        [Tooltip("Kasedeki malzeme simgelerinin yer çarpanı (y küçük: simgeler hamur yüzeyinde kalır, kenarı aşmaz).")]
        public Vector2 slotPositionScale = new Vector2(1.2f, 0.06f);

        [Header("Kase içi katmanları (G30)")]
        [Tooltip("Malzeme → kasenin içindeki çizim. Listedeki sıra çizim sırasıdır (üstteki en altta çizilir). " +
                 "Listede olmayan malzeme kasenin kenarında simge olarak görünür.")]
        public List<BowlLayerEntry> bowlLayers = new List<BowlLayerEntry>();

        [Tooltip("Katmanın kaseye düşerken başladığı yükseklik (kasenin içine göre).")]
        public float layerDropHeight = 40f;

        [Tooltip("Katmanın düşmeye başlarken ölçeği (1'e büyür).")]
        [Range(0.1f, 1f)] public float layerStartScale = 0.8f;

        [Tooltip("Katmanın düşme/büyüme animasyonunun süresi.")]
        [Min(0.01f)] public float layerDropDuration = 0.25f;

        [Tooltip("Karıştırmanın ilk kaç turunda katmanlar solarak hamura dönüşür (tarifin tur sayısından fazlası sayılmaz).")]
        [Min(0.01f)] public float layerFadeTurns = 2f;

        [Header("Adım bitince kutlama (StepCelebration)")]
        [Tooltip("Kutlamanın toplam süresi (saniye); oyuncu bu sırada beklemez.")]
        [Range(0.1f, 1f)] public float celebrationDuration = 0.9f;

        [Tooltip("\"Oldu!\" yazısının belirme süresi, taşma ölçeği ve sondaki solma süresi.")]
        [Min(0.01f)] public float celebrationPopDuration = 0.12f;

        [Min(1f)] public float celebrationPopScale = 1.15f;

        [Min(0.01f)] public float celebrationFadeDuration = 0.25f;

        [Tooltip("Pastanın / kasenin zıplama ölçeği ve süresi.")]
        [Min(1f)] public float celebrationBounceScale = 1.05f;

        [Min(0.01f)] public float celebrationBounceDuration = 0.3f;

        [Tooltip("Parıltı sayısı (StepSparkleSettings havuzunu aşmamalı).")]
        [Min(0)] public int celebrationSparkles = 16;

        [Tooltip("Hazır olan İleri / Tamam düğmesinin nabzı: en büyük ölçek ve saniyedeki atış.")]
        [Range(1f, 1.3f)] public float nextPulseScale = 1.06f;

        [Min(0f)] public float nextPulsesPerSecond = 1.2f;

        [Tooltip("Adımda bu kadar saniye ilerleme olmazsa kısa ipucu çıkar (0 = ipucu yok).")]
        [Min(0f)] public float idleHintDelay = 5f;

        [Header("Adım 3: kalıp ve fırın (G24)")]
        [Tooltip("Hamur hazır olunca kasenin kayacağı yer (tasarım alanında, Content merkezine göre). Tepsi gizlenir.")]
        public Vector2 bakeBowlPosition = new Vector2(-50f, -60f);

        [Tooltip("Kasenin yeni yerine kayma süresi.")]
        [Min(0.01f)] public float bowlMoveDuration = 0.4f;

        [Tooltip("Kalıbın belirme (büyüyerek) süresi.")]
        [Min(0.01f)] public float panAppearDuration = 0.25f;

        [Tooltip("Hamurun kalıba dökülme animasyonunun süresi.")]
        [Min(0.01f)] public float pourDuration = 0.7f;

        [Tooltip("Dökerken kasenin en fazla eğilme açısı (derece).")]
        [Range(0f, 90f)] public float pourTiltDegrees = 35f;

        [Tooltip("Kalıp fırına girdikten sonra panelin kapanmasına kadar geçen süre (aşçı mesajı okunsun diye).")]
        [Min(0f)] public float bakeCloseDelay = 1.5f;

        [Tooltip("Sürüklenen kase/kalıp kopyasının ölçeği.")]
        [Min(0.1f)] public float ghostCopyScale = 0.7f;

        public Color panColor = Hex(0xC9, 0xCF, 0xD6);
        public Color panRimColor = Hex(0x9A, 0xA3, 0xAD);

        [Tooltip("Kalıp veya kase sürüklenirken bırakılabilecek yerin parıltısı.")]
        public Color dropHoverColor = new Color(0.96f, 0.78f, 0.31f, 0.55f);

        [Header("Fırın kartları (tezgâh)")]
        public Color ovenEmptyColor = Hex(0xFF, 0xFB, 0xF7);
        public Color ovenBakingColor = Hex(0xFF, 0xE0, 0xB8);
        public Color ovenReadyColor = Hex(0xD8, 0xF3, 0xE4);
        public Color ovenLockedColor = Hex(0xE7, 0xDC, 0xD6);
        public Color ovenBorderColor = Hex(0xC9, 0x9A, 0x72);

        [Tooltip("Kilitli fırın kartının yazı rengi (gri).")]
        public Color ovenLockedTextColor = Hex(0x7D, 0x7D, 0x7D);

        private static Color Hex(byte r, byte g, byte b) => new Color32(r, g, b, 0xFF);
    }
}
