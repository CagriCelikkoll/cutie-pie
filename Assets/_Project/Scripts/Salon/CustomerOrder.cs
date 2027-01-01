using System;
using System.Collections.Generic;
using CutiePie.Core.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CutiePie.Salon
{
    /// <summary>
    /// Bir müşterinin siparişi: 1 pasta dilimi + 1 içecek. Teslim kontrolü (OrderDelivery) Matches'i kullanır.
    /// Pasta stokta olmasa da istenebilir (CustomerSpawner o müşteriyi üzgün bekletir). Menüde hiç pasta yoksa Cake null olur
    /// ve sipariş yalnızca içecektir; balon ve fiş boş pasta satırını gizler, teslimde tepside dilim olmamalıdır.
    /// </summary>
    public class CustomerOrder
    {
        // Rastgele seçimde her seferinde yeni liste oluşturmamak için tekrar kullanılır.
        private static readonly List<ProductData> CandidateBuffer = new List<ProductData>();

        public ProductData Cake { get; }
        public ProductData Drink { get; }

        public CustomerOrder(ProductData cake, ProductData drink)
        {
            Cake = cake;
            Drink = drink;
        }

        /// <summary>Ürünlerin menü fiyatları toplamı (ek masa artışı hariç).</summary>
        public int TotalPrice => (Cake != null ? Cake.price : 0) + (Drink != null ? Drink.price : 0);

        /// <summary>Tepsideki dilim ve içecek bu siparişle birebir aynı mı? Eksik veya fazla parça yanlış sayılır.</summary>
        public bool Matches(ProductData slice, ProductData drink) => slice == Cake && drink == Drink;

        /// <summary>
        /// Seviyenin menüsünden rastgele 1 pasta + 1 içecek seçer. Menüdeki her pasta adaydır; seçilme şansı cakeWeight'in verdiği
        /// ağırlıkla orantılıdır (null verilirse ya da ağırlıkların toplamı 0 ise hepsi eşit). İçecekler stoklu değildir, eşit seçilir.
        /// </summary>
        public static CustomerOrder Create(LevelData level, Func<ProductData, float> cakeWeight)
        {
            if (level == null)
            {
                Debug.LogError("[CustomerOrder] LevelData yok; sipariş oluşturulamadı.");
                return new CustomerOrder(null, null);
            }

            ProductData cake = PickRandom(level.menu, ProductCategory.Cake, cakeWeight);
            ProductData drink = PickRandom(level.menu, ProductCategory.Drink, null);

            if (drink == null)
            {
                Debug.LogWarning($"[CustomerOrder] '{level.id}' menüsünde içecek yok.");
            }

            return new CustomerOrder(cake, drink);
        }

        private static ProductData PickRandom(List<ProductData> menu, ProductCategory category, Func<ProductData, float> weightOf)
        {
            CandidateBuffer.Clear();
            float total = 0f;
            if (menu != null)
            {
                foreach (ProductData product in menu)
                {
                    if (product != null && product.category == category)
                    {
                        CandidateBuffer.Add(product);
                        total += WeightOf(product, weightOf);
                    }
                }
            }

            if (CandidateBuffer.Count == 0)
            {
                return null;
            }

            if (total > 0f)
            {
                float roll = Random.value * total;
                foreach (ProductData product in CandidateBuffer)
                {
                    float weight = WeightOf(product, weightOf);
                    if (weight > 0f && roll < weight)
                    {
                        return product;
                    }

                    roll -= weight;
                }
            }

            // Ağırlıkların hepsi 0 ya da zar tam üst sınıra denk geldi.
            return CandidateBuffer[Random.Range(0, CandidateBuffer.Count)];
        }

        private static float WeightOf(ProductData product, Func<ProductData, float> weightOf) =>
            weightOf == null ? 1f : Mathf.Max(0f, weightOf(product));
    }
}
