using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Upgrades;
using NUnit.Framework;
using W = CutiePie.Kitchen.Editor.Tests.KitchenTestWorld;

namespace CutiePie.Kitchen.Editor.Tests
{
    /// <summary>
    /// Dolap Kapasitesi geliştirmesi (cabinet_capacity) için servis seviyesinde Edit Mode testleri: StockManager.GetCapacity
    /// taban kapasiteye seviyedeki ek dilimi ekler; kırpma ve doluluk yeni sınırla çalışır; NotifyCapacityChanged stok
    /// olayını yayınlar. Kayıt bellektedir (KitchenTestWorld); değerler asset'ten bağımsızdır.
    /// </summary>
    public class CabinetCapacityUpgradeTests
    {
        private const int ExtraLevel1 = 9;
        private const int ExtraLevel2 = 18;

        private W _world;

        [SetUp]
        public void SetUp()
        {
            _world = new W();
            var upgrade = _world.CreateAsset<UpgradeData>();
            upgrade.id = UpgradeIds.CabinetCapacity;
            upgrade.levelPrices = new[] { 150, 300 };
            upgrade.levelEffects = new float[] { ExtraLevel1, ExtraLevel2 };
            _world.SetUpgrades(upgrade);
        }

        [TearDown]
        public void TearDown() => _world.Dispose();

        [TestCase(0, 0)]
        [TestCase(1, ExtraLevel1)]
        [TestCase(2, ExtraLevel2)]
        public void GetCapacity_AddsLevelEffectToBase(int level, int extra)
        {
            _world.LoadWith(0);
            _world.Save.SetUpgradeLevel(UpgradeIds.CabinetCapacity, level);

            Assert.AreEqual(W.Capacity + extra, _world.Stock.GetCapacity(W.ProductId));
        }

        [Test]
        public void GetCapacity_WithoutUpgradeManager_UsesBaseOnly()
        {
            var world = new W();
            try
            {
                world.LoadWith(0);
                world.Save.SetUpgradeLevel(UpgradeIds.CabinetCapacity, 2);
                Assert.AreEqual(W.Capacity, world.Stock.GetCapacity(W.ProductId));
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void Upgrade_FullCabinetGetsRoom_AndClipsAtNewCapacity()
        {
            _world.LoadWith(W.Capacity);
            Assert.IsTrue(_world.Stock.IsFull(W.ProductId));

            _world.Save.SetUpgradeLevel(UpgradeIds.CabinetCapacity, 1);
            Assert.IsFalse(_world.Stock.IsFull(W.ProductId));
            Assert.AreEqual(ExtraLevel1, _world.Stock.GetFreeSpace(W.ProductId));

            // 16 + 12 → 25 sınırında kırpılır, 3 dilim kaybolur.
            Assert.IsTrue(_world.Stock.Add(W.ProductId, 12, out int added));
            Assert.AreEqual(ExtraLevel1, added);
            Assert.AreEqual(W.Capacity + ExtraLevel1, _world.StockAmount);
            CollectionAssert.AreEqual(new[] { (W.ProductId, 12 - ExtraLevel1) }, _world.Overflows);
            Assert.IsTrue(_world.Stock.IsFull(W.ProductId));
        }

        [Test]
        public void Upgrade_OvenCollect_UsesNewCapacity()
        {
            _world.LoadWith(W.Capacity, W.ReadyStart);
            _world.Save.SetUpgradeLevel(UpgradeIds.CabinetCapacity, 1);

            Assert.IsTrue(_world.Ovens.Collect(0));

            Assert.AreEqual(W.Capacity + W.SlicesPerBatch, _world.StockAmount);
            Assert.IsEmpty(_world.Overflows);
        }

        [Test]
        public void NotifyCapacityChanged_RaisesStockChangedWithCurrentStock()
        {
            _world.LoadWith(5);
            var changes = new List<(string, int)>();
            System.Action<string, int> onChanged = (id, amount) => changes.Add((id, amount));
            GameEvents.StockChanged += onChanged;
            try
            {
                _world.Stock.NotifyCapacityChanged();
            }
            finally
            {
                GameEvents.StockChanged -= onChanged;
            }

            CollectionAssert.AreEqual(new[] { (W.ProductId, 5) }, changes);
            Assert.AreEqual(5, _world.StockAmount, "Bildirim stoğu değiştirmemeli.");
        }
    }
}
