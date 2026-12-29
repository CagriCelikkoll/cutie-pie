using System;
using System.IO;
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
        }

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
