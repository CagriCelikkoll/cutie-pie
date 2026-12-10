using TMPro;
using UnityEngine;

namespace CutiePie.Core.Shop
{
    /// <summary>
    /// Giriş (Shop) ekranının stil değerleri. Konum, boyut, yazı boyutu ve renkler çizim paketinin yerlesim.json'undan
    /// (Art/Cizim/Giris) okunur; burada yalnızca json'da olmayanlar durur. Yalnızca ShopSceneBuilder (editör) kullanır:
    /// değerler sahneye yazılır, çalışma anında okunmaz. Uzunluklar 1920x1080 tasarım alanı birimidir.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopScreenStyle", menuName = "Cutie Pie/Shop/Shop Screen Style")]
    public class ShopScreenStyle : ScriptableObject
    {
        [Header("Kaynak")]
        [Tooltip("Çizim paketinin yerleşim dosyası (Art/Cizim/Giris/yerlesim.json). Görseller bu dosyanın klasörüne göre bulunur.")]
        public TextAsset layout;

        [Header("Yazı")]
        [Tooltip("Tüm yazıların fontu (tasarımdaki Nunito Black yerine Nunito-Bold).")]
        public TMP_FontAsset font;

        [Tooltip("TMP Bold stili (Nunito Black'e en yakın görünüm).")]
        public bool bold;

        [Tooltip("TMP harf aralığı (em/100). Bold stili harf aralığını açar; tasarımdaki sıkı görünüm için eksi değer.")]
        public float characterSpacing;

        [Tooltip("Otomatik boyutlanan yazılarda en küçük boyutun json boyutuna oranı (uzun çevirilerde taşmayı önler).")]
        [Range(0.1f, 1f)] public float autoSizeMinRatio;

        [Header("Çizimler")]
        [Tooltip("ui/ parçaları 1920 referansının katı çizildi; Image.pixelsPerUnitMultiplier (yerlesim.json ui_9slice notu: 2.67). " +
                 "İkon boyutları da çizimin piksel boyutu / bu değer ile bulunur.")]
        [Min(0.01f)] public float artPixelsPerUnitMultiplier;

        [Header("Butonlar")]
        [Tooltip("Buton yazılarının dikey hizası (kaldırımdaki üç buton ve çıkış penceresinin Evet/Hayır'ı). Capline: büyük harf " +
                 "yüksekliği butonun yüzünde ortalanır; şapkalı harfler (â) ve fontun üst boşluğu yazıyı yukarı itmez.")]
        public VerticalAlignmentOptions buttonLabelVerticalAlignment = VerticalAlignmentOptions.Capline;

        [Tooltip("Buton çiziminin üst kenarındaki dış çizgi + saydam pay (tasarım birimi). Yazı kutusu bu kadar aşağıdan başlar; " +
                 "alttaki gölge payı çizimin kenarlarından ayrıca hesaplanır. Böylece yazı açık renkli yüzün ortasında durur.")]
        [Min(0f)] public float buttonFaceTopInset;

        [Tooltip("Vitrin butonundaki kilit ikonu ile yazı arasındaki boşluk.")]
        [Min(0f)] public float iconLabelSpacing;

        [Header("Altın göstergesi")]
        [Tooltip("Panelin iç kenar boşluğu (sol ve sağ).")]
        [Min(0f)] public float goldPadding;

        [Tooltip("İkon ile sayı arasındaki boşluk.")]
        [Min(0f)] public float goldSpacing;

        [Tooltip("Sayının rengi (kakao).")]
        public Color goldTextColor;

        [Min(1f)] public float goldFontSize;

        [Header("\"Yakında\" paneli")]
        [Tooltip("Panelin ortası (tasarım alanında, sol üstten).")]
        public Vector2 comingSoonCenter;

        public Vector2 comingSoonSize;

        [Tooltip("Yazı rengi (kakao).")]
        public Color comingSoonTextColor;

        [Min(1f)] public float comingSoonFontSize;

        [Tooltip("Panel zemini; yerlesim.json klasörüne göre yol (ör. ui/panel_krem.png).")]
        public string comingSoonBackground;

        [Header("Çıkış penceresi (geri tuşu)")]
        [Tooltip("Tam ekran karartma rengi (tıklamayı keser).")]
        public Color quitBackdropColor;

        [Tooltip("Panelin ortası (tasarım alanında, sol üstten).")]
        public Vector2 quitPanelCenter;

        public Vector2 quitPanelSize;

        [Tooltip("Panel zemini; yerlesim.json klasörüne göre yol (ör. ui/panel_krem.png).")]
        public string quitPanelBackground;

        [Tooltip("Panelin iç kenar boşluğu (soru yazısı ve butonlar bunun içinde kalır).")]
        [Min(0f)] public float quitPanelPadding;

        [Tooltip("Soru yazısının rengi (kakao).")]
        public Color quitTextColor;

        [Min(1f)] public float quitFontSize;

        public Vector2 quitButtonSize;

        [Tooltip("İki buton arasındaki boşluk.")]
        [Min(0f)] public float quitButtonSpacing;

        [Min(1f)] public float quitButtonFontSize;

        [Tooltip("Evet butonu zemini (ör. ui/buton_pembe.png) ve yazı rengi.")]
        public string quitYesBackground;

        public Color quitYesTextColor;

        [Tooltip("Hayır butonu zemini (ör. ui/buton_mint.png) ve yazı rengi.")]
        public string quitNoBackground;

        public Color quitNoTextColor;
    }
}
