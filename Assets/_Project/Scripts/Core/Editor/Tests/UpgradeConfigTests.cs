using System.IO;
using System.Linq;
using CutiePie.Core.Data;
using CutiePie.Upgrades;
using NUnit.Framework;
using UnityEditor;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// v1 geliştirme ayarları (GameConfig.asset, KitchenSettings.asset, Data/Upgrades): görünen geliştirmeler ve sırası,
    /// ilk sürümde gizlenen İçecek Makinesi / Garson (asset'leri durur, listede yoktur), Dolap Kapasitesi değerleri,
    /// taban dolap kapasitesi ve listedeki her geliştirmenin ad/açıklama anahtarları.
    /// </summary>
    public class UpgradeConfigTests
    {
        private const string ConfigPath = "Assets/_Project/Data/GameConfig.asset";
        private const string UpgradesFolder = "Assets/_Project/Data/Upgrades/";
        private const string LocalizationFolder = "Assets/_Project/Localization/";

        private static GameConfig Config
        {
            get
            {
                var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
                Assert.IsNotNull(config, "GameConfig yok: " + ConfigPath);
                return config;
            }
        }

        [Test]
        public void VisibleUpgrades_AreV1ListInOrder()
        {
            string[] ids = Config.upgrades.Select(u => u != null ? u.id : null).ToArray();
            CollectionAssert.AreEqual(
                new[] { UpgradeIds.ExtraTable, UpgradeIds.ReadyTray, UpgradeIds.ExtraOven, UpgradeIds.CabinetCapacity }, ids);
        }

        // Gizleme listeden çıkarmaktır: veri silinmez, kayıttaki seviyeler (id'ye göre) yerinde kalır.
        [TestCase(UpgradeIds.AutoDrink)]
        [TestCase(UpgradeIds.Waiter)]
        public void HiddenUpgrade_AssetKept_NotListed(string id)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UpgradeData>(UpgradesFolder + "Upgrade_" + id + ".asset");
            Assert.IsNotNull(asset, id + " asset'i silinmiş.");
            Assert.AreEqual(id, asset.id);
            Assert.IsFalse(Config.upgrades.Contains(asset), id + " GameConfig.upgrades listesinde; ilk sürümde gizli olmalı.");
        }

        [Test]
        public void CabinetCapacity_PricesAndExtraSlices()
        {
            UpgradeData upgrade = Config.upgrades.First(u => u != null && u.id == UpgradeIds.CabinetCapacity);
            CollectionAssert.AreEqual(new[] { 150, 300 }, upgrade.levelPrices);
            CollectionAssert.AreEqual(new[] { 9f, 18f }, upgrade.levelEffects);
            Assert.AreEqual("upgrade.cabinet_capacity.name", upgrade.nameKey);
        }

        [Test]
        public void Kitchen_BaseCabinetCapacity_Is18()
        {
            Assert.AreEqual(18, Config.kitchen.cabinetCapacityPerProduct);
        }

        // UpgradeCard: ad nameKey'den, açıklama "upgrade.<id>.desc" kuralından gelir. Bir dilin dosyaları birlikte okunur.
        [TestCase("tr")]
        [TestCase("en")]
        public void ListedUpgrades_HaveNameAndDescription(string language)
        {
            string text = File.ReadAllText(LocalizationFolder + language + ".altyapi.json") +
                          File.ReadAllText(LocalizationFolder + language + ".oynanis.json");
            foreach (UpgradeData upgrade in Config.upgrades)
            {
                StringAssert.Contains($"\"{upgrade.nameKey}\"", text, $"{language}: ad anahtarı yok ({upgrade.id}).");
                StringAssert.Contains($"\"upgrade.{upgrade.id}.desc\"", text, $"{language}: açıklama anahtarı yok ({upgrade.id}).");
            }
        }
    }
}
