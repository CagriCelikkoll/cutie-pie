using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Müşterinin üstündeki sipariş balonu: pasta ve içecek ikonu. İstenen pasta kalmadıysa (ShowNoCake) onun yerine
    /// üstü çarpılı pasta ve "Kalmamış!" yazısı görünür.
    /// Ürünün ikonu yoksa yer tutucu renkli kare gösterilir.
    /// Siparişte tek ürün varsa (yalnızca içecek ya da yalnızca pasta) o ikon balonun ortasına alınır (G46).
    /// Balonun ölçeği SalonSettings.orderBubbleScale'den gelir; Customer uygular.
    /// </summary>
    public class OrderBubble : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer cakeIcon;
        [SerializeField] private SpriteRenderer drinkIcon;

        [Header("Pasta kalmadı")]
        [Tooltip("Her zamanki balon kutusu; pasta kalmadı balonu açılınca gizlenir.")]
        [SerializeField] private SpriteRenderer panel;

        [Tooltip("Pasta kalmadı balonunun tamamı (kutu, pasta, çarpı, yazı); başta kapalı.")]
        [SerializeField] private GameObject noCakeRoot;

        [Tooltip("Çarpının altındaki pasta görseli.")]
        [SerializeField] private SpriteRenderer noCakeIcon;

        // İkon yokken kullanılacak, prefab'taki yer tutucu sprite'lar.
        private Sprite cakePlaceholder;
        private Sprite drinkPlaceholder;

        // İkonların prefab'taki yerleri; tek ürünlü siparişte ikon ortalanır, iki ürünlüde buraya döner.
        private Vector3 cakeHome;
        private Vector3 drinkHome;

        private void Awake()
        {
            cakePlaceholder = cakeIcon != null ? cakeIcon.sprite : null;
            drinkPlaceholder = drinkIcon != null ? drinkIcon.sprite : null;
            cakeHome = cakeIcon != null ? cakeIcon.transform.localPosition : Vector3.zero;
            drinkHome = drinkIcon != null ? drinkIcon.transform.localPosition : Vector3.zero;
        }

        public void Show(CustomerOrder order, SalonSettings settings)
        {
            gameObject.SetActive(true);
            ProductData cake = order?.Cake;
            ProductData drink = order?.Drink;
            SetNoCake(false);

            bool single = (cake == null) != (drink == null);
            PlaceIcon(cakeIcon, cakeHome, single);
            PlaceIcon(drinkIcon, drinkHome, single);
            ApplyIcon(cakeIcon, cake, cakePlaceholder, settings);
            ApplyIcon(drinkIcon, drink, drinkPlaceholder, settings);
        }

        // Tek ürünlü siparişte ikon yatayda ortalanır (gizli olan ikonun yeri önemsizdir).
        // İkon fitter'ı KeepPosition hizalamasındadır; konumu burada verilen yer belirler.
        private static void PlaceIcon(SpriteRenderer icon, Vector3 home, bool centered)
        {
            if (icon != null)
            {
                icon.transform.localPosition = centered ? new Vector3(0f, home.y, home.z) : home;
            }
        }

        /// <summary>İstenen pasta kalmadı: balonda üstü çarpılı pasta ve yazı görünür.</summary>
        public void ShowNoCake(CustomerOrder order, SalonSettings settings)
        {
            gameObject.SetActive(true);
            if (noCakeRoot == null || noCakeIcon == null)
            {
                Debug.LogWarning("[OrderBubble] Pasta kalmadı balonu yok; 'Çizim Görsellerini Uygula' menüsünü çalıştırın.", this);
                return;
            }

            SetNoCake(true);
            ApplyIcon(noCakeIcon, order?.Cake, cakePlaceholder, settings);

            // Pasta biraz soluk çizilir; "yok" anlamını üstündeki çarpı taşır (G46). ApplyIcon rengi her seferinde yeniden verir.
            if (settings != null)
            {
                Color color = noCakeIcon.color;
                color.a = settings.noCakeIconAlpha;
                noCakeIcon.color = color;
            }
        }

        private void SetNoCake(bool active)
        {
            if (noCakeRoot == null)
            {
                return;
            }

            noCakeRoot.SetActive(active);
            if (panel != null)
            {
                panel.enabled = !active;
            }

            if (active)
            {
                cakeIcon.enabled = false;
                drinkIcon.enabled = false;
            }
        }

        public void Hide() => gameObject.SetActive(false);

        private static void ApplyIcon(SpriteRenderer target, ProductData product, Sprite placeholder, SalonSettings settings)
        {
            if (target == null)
            {
                return;
            }

            target.enabled = product != null;
            if (product == null)
            {
                return;
            }

            // Gerçek görsel ikon kutusuna oranı korunarak sığar; yer tutucu kutuyu doldurur.
            Sprite art = settings != null ? settings.GetProductIcon(product) : product.icon;
            if (art != null)
            {
                SpriteFitter.Apply(target, art, Color.white, true);
            }
            else
            {
                Color placeholderColor = settings != null ? settings.GetProductPlaceholderColor(product) : Color.white;
                SpriteFitter.Apply(target, placeholder, placeholderColor, false);
            }
        }
    }
}
