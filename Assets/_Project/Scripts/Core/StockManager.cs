using CutiePie.Core.Data;
using CutiePie.Upgrades;
using UnityEngine;

namespace CutiePie.Core
{
    /// <summary>
    /// Salon ile Mutfak'ın ortak pasta stoğu (dilim). Erişim: GameManager.Instance.Stock.
    /// Stoğu kendisi tutmaz; tek kaynak SaveSystem'dir. Her değişimde GameEvents.StockChanged yayınlanır.
    /// İçecekler stoklu değildir; stokta olmayan ürün için Get 0 döner.
    /// Pasta dolabının ürün başına kapasitesi vardır (KitchenSettings.cabinetCapacityPerProduct + cabinet_capacity geliştirmesi):
    /// Add kapasitede kırpar, taşan dilimler kaybolur ve GameEvents.StockOverflow ile bildirilir. Kapasiteyi aşmış eski stok budanmaz.
    /// </summary>
    public class StockManager
    {
        private readonly KitchenSettings _settings;
        private readonly UpgradeManager _upgrades;

        /// <param name="settings">Kapasite buradan okunur; null ise (veya değer 0 ise) kapasite sınırı yoktur.</param>
        /// <param name="upgrades">Dolap Kapasitesi geliştirmesi buradan okunur; null ise yalnızca taban kapasite kullanılır.</param>
        public StockManager(KitchenSettings settings, UpgradeManager upgrades = null)
        {
            _settings = settings;
            _upgrades = upgrades;
        }

        /// <summary>Ürünün mevcut dilim sayısı; bilinmeyen ürün veya kayıt yüklenmemişse 0.</summary>
        public int Get(string productId)
        {
            SaveSystem save = SaveSystem.Instance;
            return save != null ? save.GetStock(productId) : 0;
        }

        /// <summary>
        /// Ürünün dolap kapasitesi (dilim). v1'de tüm pastalar için aynı: KitchenSettings.cabinetCapacityPerProduct +
        /// cabinet_capacity etki değeri (seviyedeki toplam ek dilim; alınmamışsa 0). 0: sınır yok (ayar atanmamış).
        /// </summary>
        public int GetCapacity(string productId)
        {
            if (_settings == null || _settings.cabinetCapacityPerProduct <= 0)
            {
                return 0;
            }

            int extra = _upgrades != null && _upgrades.TryGetEffect(UpgradeIds.CabinetCapacity, out float effect)
                ? Mathf.Max(0, Mathf.RoundToInt(effect))
                : 0;
            return _settings.cabinetCapacityPerProduct + extra;
        }

        /// <summary>
        /// Kapasite değişti (Dolap Kapasitesi alındı): tariflerdeki her pasta için mevcut stokla GameEvents.StockChanged
        /// yayınlanır. Stok aynıdır; dinleyenler (ör. dolabın "Dolu" etiketi) kapasiteyi yeniden hesaplar. Yeni olay gerekmez.
        /// </summary>
        public void NotifyCapacityChanged()
        {
            if (_settings == null || _settings.recipes == null || SaveSystem.Instance == null)
            {
                return;
            }

            var notified = new System.Collections.Generic.HashSet<string>();
            foreach (RecipeData recipe in _settings.recipes)
            {
                string productId = recipe != null && recipe.product != null ? recipe.product.id : null;
                if (!string.IsNullOrEmpty(productId) && notified.Add(productId))
                {
                    GameEvents.RaiseStockChanged(productId, Get(productId));
                }
            }
        }

        /// <summary>Stok kapasiteye ulaştı mı (ya da aştı mı). Kapasite sınırı yoksa her zaman false.</summary>
        public bool IsFull(string productId)
        {
            int capacity = GetCapacity(productId);
            return capacity > 0 && Get(productId) >= capacity;
        }

        /// <summary>Kapasiteye kadar eklenebilecek dilim (en az 0). Kapasite sınırı yoksa int.MaxValue - stok.</summary>
        public int GetFreeSpace(string productId)
        {
            KitchenBatchMath.ClampToCapacity(Get(productId), int.MaxValue, GetCapacity(productId), out int added, out _);
            return added;
        }

        /// <summary>
        /// Stoktan amount dilim düşer. Stok yetmezse, amount 0 veya negatifse ya da kayıt yoksa hiçbir şey değişmez ve false döner.
        /// Diske hemen yazmaz; round sonu, duraklatma ve çıkıştaki kayıtlarla yazılır.
        /// </summary>
        public bool TryTake(string productId, int amount)
        {
            SaveSystem save = SaveSystem.Instance;
            if (save == null || string.IsNullOrEmpty(productId) || amount <= 0)
            {
                return false;
            }

            int current = save.GetStock(productId);
            if (current < amount)
            {
                return false;
            }

            int newAmount = current - amount;
            if (!save.SetStock(productId, newAmount))
            {
                return false;
            }

            GameEvents.RaiseStockChanged(productId, newAmount);
            return true;
        }

        /// <summary>
        /// Stoğa amount dilim eklemeyi dener (kapasitede kırpılır). Ayrıntı için out'lu sürüme bakın.
        /// Dönüş "istek geçerli" demektir, "dilim eklendi" demek değildir: dolu dolapta da true döner (0 eklenir).
        /// </summary>
        public bool Add(string productId, int amount) => Add(productId, amount, out _);

        /// <summary>
        /// Stoğa amount dilim ekler; kapasiteyi aşan kısım kırpılır. added: stoğa gerçekten giren dilim (0 olabilir).
        /// amount 0 veya negatifse, ürün id'si boşsa ya da kayıt yoksa hiçbir şey değişmez, added 0 ve false döner.
        /// Aksi halde true döner (dolap doluyken de). added &gt; 0 ise hemen kaydeder ve StockChanged yayınlar;
        /// taşan dilim varsa StockOverflow(productId, taşan) yayınlanır.
        /// Disk yazımı başarısız olsa da ekleme geçerlidir; değer sonraki kayıtta yazılır.
        /// </summary>
        public bool Add(string productId, int amount, out int added)
        {
            added = 0;
            SaveSystem save = SaveSystem.Instance;
            if (save == null || string.IsNullOrEmpty(productId) || amount <= 0)
            {
                return false;
            }

            int current = save.GetStock(productId);
            KitchenBatchMath.ClampToCapacity(current, amount, GetCapacity(productId), out int toAdd, out int lost);

            if (toAdd > 0)
            {
                if (!save.SetStock(productId, current + toAdd))
                {
                    return false;
                }

                added = toAdd;
                save.Save();
                GameEvents.RaiseStockChanged(productId, current + toAdd);
            }

            if (lost > 0)
            {
                GameEvents.RaiseStockOverflow(productId, lost);
            }

            return true;
        }
    }
}
