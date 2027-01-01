using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CutiePie.Core.Data;
using CutiePie.Salon;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// Salon denge ayarları (SalonSettings): bekleyen müşteri sınırı, ek masa başına satış artışı ve yuvarlama yönü,
    /// Ek Masa kartının açıklamasında yüzdenin elle yazılmamış olması.
    /// </summary>
    public class SalonBalanceTests
    {
        private const string SettingsPath = "Assets/_Project/Data/Salon/SalonSettings.asset";
        private const string LocalizationFolder = "Assets/_Project/Localization/";

        [Test]
        public void Asset_HasApprovedValues()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SalonSettings>(SettingsPath);
            Assert.AreEqual(2, settings.waitingCustomerLimit);
            Assert.AreEqual(3, settings.busyWaitingCustomerLimit);
            Assert.AreEqual(0.2f, settings.busyFinalFraction);
            Assert.AreEqual(10, settings.extraTablePaymentPercent);
            Assert.AreEqual(3f, settings.stockedCakeWeight);
            Assert.AreEqual(1f, settings.soldOutCakeWeight);
            Assert.AreEqual(8f, settings.noCakeWaitSeconds);
            Assert.AreEqual(2f, settings.soldOutCloseDelaySeconds);
            Assert.IsTrue(settings.noCakeResetsCombo);
            Assert.IsFalse(settings.noCakeCostsLife);
        }

        // Menüdeki her pasta istenebilir (stokta 3, biten 1); içecek seçimi stoktan etkilenmez, menü dışı ürün istenmez.
        [Test]
        public void Order_CakeWeights_DoNotAffectDrinks() => WithSettings(settings =>
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/_Project/Data/Levels/Level_01.asset");
            ProductData soldOut = level.menu.First(p => p.category == ProductCategory.Cake);
            List<ProductData> drinks = level.menu.Where(p => p.category == ProductCategory.Drink).ToList();
            const int count = 20000;
            UnityEngine.Random.State state = UnityEngine.Random.state;
            UnityEngine.Random.InitState(1);
            try
            {
                List<CustomerOrder> orders = Enumerable.Range(0, count)
                    .Select(_ => CustomerOrder.Create(level, cake => settings.GetCakeWeight(cake != soldOut))).ToList();
                Assert.IsTrue(orders.All(o => o.Cake != null && o.Drink != null));
                Assert.IsTrue(orders.All(o => level.menu.Contains(o.Cake)));
                Assert.AreEqual(0.25f, orders.Count(o => o.Cake == soldOut) / (float)count, 0.02f);
                foreach (ProductData drink in drinks)
                {
                    Assert.AreEqual(1f / drinks.Count, orders.Count(o => o.Drink == drink) / (float)count, 0.02f);
                }

                // Hepsi bitmişse (ağırlıklar eşit) ya da ağırlıklar 0 ise de pasta istenir.
                Assert.IsNotNull(CustomerOrder.Create(level, cake => settings.GetCakeWeight(false)).Cake);
                Assert.IsNotNull(CustomerOrder.Create(level, cake => 0f).Cake);
            }
            finally
            {
                UnityEngine.Random.state = state;
            }
        });

        [TestCase(0f, 0.2f, 2)]
        [TestCase(0.79f, 0.2f, 2)]
        [TestCase(0.81f, 0.2f, 3)]
        [TestCase(1f, 0.2f, 3)]
        [TestCase(1f, 0f, 2)]
        [TestCase(0f, 1f, 3)]
        public void WaitingLimit_ChangesInFinalPart(float progress, float finalFraction, int expected) => WithSettings(settings =>
        {
            settings.waitingCustomerLimit = 2;
            settings.busyWaitingCustomerLimit = 3;
            settings.busyFinalFraction = finalFraction;
            Assert.AreEqual(expected, settings.GetWaitingCustomerLimit(progress));
        });

        // Kesir hep yukarı; tam sayı çıkan sonuç (ör. 10 x 1,1 = 11) kayan nokta hatasıyla artmaz.
        [Test]
        public void SalePayment_AlwaysRoundsUp() => WithSettings(settings =>
        {
            for (int percent = 0; percent <= 35; percent++)
            {
                settings.extraTablePaymentPercent = percent;
                for (int price = 0; price <= 60; price++)
                {
                    for (int extra = 0; extra <= 5; extra++)
                    {
                        int expected = (int)Math.Ceiling(price * (100m + percent * extra) / 100m);
                        Assert.AreEqual(expected, settings.GetSalePayment(price, extra), $"{price} altın, {extra} ek masa, %{percent}");
                    }
                }
            }
        });

        [TestCase("tr", "%{0}")]
        [TestCase("en", "{0}%")]
        public void ExtraTableDescription_TakesPercentFromSettings(string language, string placeholder)
        {
            string line = Array.Find(File.ReadAllLines(LocalizationFolder + language + ".oynanis.json"),
                l => l.Contains("\"upgrade.extra_table.desc\""));
            StringAssert.Contains(placeholder, line);
        }

        private static void WithSettings(Action<SalonSettings> test)
        {
            var settings = ScriptableObject.CreateInstance<SalonSettings>();
            try
            {
                test(settings);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
