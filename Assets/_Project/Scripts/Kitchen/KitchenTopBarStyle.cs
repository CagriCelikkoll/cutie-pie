using CutiePie.Core.Shop;
using UnityEngine;

namespace CutiePie.Kitchen
{
    /// <summary>
    /// Mutfak üst barının (geri, "Mutfak" etiketi, altın, Siparişler + rozet) stil değerleri. Ortak görünüm (font, bold,
    /// harf aralığı, çizim çarpanı, buton yazı hizası, altın göstergesi) shopStyle'dan (ShopScreenStyle) gelir; boyut ve
    /// konumlar Shop'un yerlesim.json'undaki eşdeğer öğelerden (yuvarlak butonlar, Altın paneli, Mutfak butonu, rozet)
    /// okunur. Burada yalnızca mutfağa özgü değerler durur. Yalnızca KitchenTopBarBuilder (editör) kullanır: değerler sahneye
    /// yazılır, çalışma anında okunmaz. Uzunluklar 1920x1080 tasarım alanı birimidir.
    /// </summary>
    [CreateAssetMenu(fileName = "KitchenTopBarStyle", menuName = "Cutie Pie/Kitchen/Kitchen Top Bar Style")]
    public class KitchenTopBarStyle : ScriptableObject
    {
        [Header("Ortak stil")]
        [Tooltip("Giriş ekranının stili: font, renkler, çizim çarpanı ve yerlesim.json buradan okunur.")]
        public ShopScreenStyle shopStyle;

        [Header("Zemin")]
        [Tooltip("Açık: bar zeminsizdir, Pasta Dolabı tam ekrandır (arkadaki flamalar ve duvar barın arkasında görünür). " +
                 "Kapalı: barın arkasında stripColor şerit durur ve dolap şeridin altına sığdırılır.")]
        public bool transparentBar = true;

        [Tooltip("Şerit rengi (yalnızca transparentBar kapalıyken).")]
        public Color stripColor;

        [Tooltip("Şerit yüksekliği (yalnızca transparentBar kapalıyken; dolap bunun altına sığdırılır).")]
        [Min(0f)] public float stripHeight;

        [Header("Geri butonu (yuvarlak; boyut ve konum Shop'un yuvarlak butonlarından)")]
        [Tooltip("Daire çizimi; yerlesim.json klasörüne göre yol.")]
        public string backBackground;

        public string backIcon;

        [Header("\"Mutfak\" etiketi (yükseklik ve dikey konum Shop'un Altın panelinden)")]
        public string titleBackground;

        [Tooltip("Sabit genişlik: altın göstergesi etiketin hemen sağında durduğu için dile göre kaymaz; uzun çeviride yazı " +
                 "ShopScreenStyle.autoSizeMinRatio'ya kadar küçülür.")]
        [Min(1f)] public float titleWidth;

        [Tooltip("Yazının iki yanındaki boşluk.")]
        [Min(0f)] public float titlePadding;

        [Min(1f)] public float titleFontSize;

        [Tooltip("Yazı rengi (kakao).")]
        public Color titleTextColor;

        [Header("Siparişler butonu (çizim ve yazı rengi Shop'un Mutfak butonundan; yükseklik yuvarlak butonlardan)")]
        [Min(1f)] public float ordersWidth;

        [Tooltip("Yazı boyutu (uzun çevirilerde autoSizeMinRatio'ya kadar küçülür).")]
        [Min(1f)] public float ordersFontSize;

        [Header("Bekleyen sipariş rozeti (çizim ve yazı rengi Shop'un rozetinden; OrderCountBadgeSettings'e yazılır)")]
        [Min(1f)] public float badgeHeight;

        [Min(1f)] public float badgeFontSize;

        [Tooltip("Rozetin butonun sağ kenarından içeri kayması.")]
        [Min(0f)] public float badgeInsetFromRight;

        [Tooltip("Rozet ortasının butonun üst kenarına göre dikey kayması (+ yukarı, − aşağı).")]
        public float badgeOffsetFromTop;
    }
}
