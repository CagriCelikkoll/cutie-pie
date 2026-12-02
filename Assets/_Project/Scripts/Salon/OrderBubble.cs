using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.Salon
{
    /// <summary>
    /// Müşterinin üstündeki sipariş balonu: pasta ve içecek ikonu. Metin yoktur.
    /// Ürünün ikonu yoksa yer tutucu renkli kare gösterilir.
    /// </summary>
    public class OrderBubble : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer cakeIcon;
        [SerializeField] private SpriteRenderer drinkIcon;

        // İkon yokken kullanılacak, prefab'taki yer tutucu sprite'lar.
        private Sprite cakePlaceholder;
        private Sprite drinkPlaceholder;

        private void Awake()
        {
            cakePlaceholder = cakeIcon != null ? cakeIcon.sprite : null;
            drinkPlaceholder = drinkIcon != null ? drinkIcon.sprite : null;
        }

        public void Show(CustomerOrder order, SalonSettings settings)
        {
            gameObject.SetActive(true);
            ProductData cake = order?.Cake;
            ProductData drink = order?.Drink;
            ApplyIcon(cakeIcon, cake, cakePlaceholder, settings);
            ApplyIcon(drinkIcon, drink, drinkPlaceholder, settings);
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
