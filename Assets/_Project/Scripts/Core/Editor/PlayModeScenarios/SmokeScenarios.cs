using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CutiePie.Ads;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Core.Shop;
using CutiePie.Kitchen;
using CutiePie.Salon;
using CutiePie.UI;
using CutiePie.Upgrades;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor.PlayModeScenarios
{
    /// <summary>
    /// Play Mode duman testlerinin senaryoları (Assembly-CSharp-Editor; build'e girmez). CutiePie.PlayModeTests.SmokeTests
    /// adlarıyla çağırır. Gerçek dokunuşu değil akışı sınar: butonlar onClick ile, sürükleme yapay PointerEventData ile yürür.
    /// </summary>
    public static class SmokeScenarios
    {
        private static Action _cleanup;

        private static GameManager Game => GameManager.Instance;

        // ------------------------------------------------------------------ Sarmalayıcının çağırdıkları

        public static void Prebuild() => SmokeTestContext.KeepRunInBackgroundOffDisk();

        public static void BeginRun() => SmokeTestContext.RememberRealSave();

        public static void EndRun() => SmokeTestContext.AssertRealSaveUntouched();

        public static IEnumerator Run(string scenario)
        {
            MethodInfo method = typeof(SmokeScenarios).GetMethod(scenario, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "Senaryo yok: " + scenario);
            return SmokeTestContext.Flatten((IEnumerator)method.Invoke(null, null));
        }

        private static IEnumerator SetUp()
        {
            SmokeTestContext.BeginIsolation();
            yield return null;
        }

        private static IEnumerator TearDown()
        {
            try
            {
                _cleanup?.Invoke();
                _cleanup = null;
                yield return SmokeTestContext.Shutdown();
            }
            finally
            {
                SmokeTestContext.EndIsolation();
            }
        }

        // ------------------------------------------------------------------ 1–2: açılış ve mutfağa geçiş

        private static IEnumerator BootToShop()
        {
            yield return SmokeTestContext.Boot();

            Assert.IsNotNull(Game);
            Assert.IsNotNull(Game.Ads);
            Assert.IsNotNull(Game.Localization);
            Assert.IsNotNull(Game.Upgrades);
            Assert.IsNotNull(Game.Stock);
            Assert.IsNotNull(Game.Ovens);
            Assert.IsNotNull(Game.Orders);
            Assert.IsNotNull(EconomyManager.Instance);
            Assert.AreEqual(SaveLoadState.NewDefaults, SaveSystem.Instance.LoadState);
            Assert.AreEqual(0, Game.Ovens.ReadyCount);
            Assert.IsFalse(Pill(SmokeTestContext.Find<OvenReadyBadge>()).activeInHierarchy, "Hazır fırın yokken rozet görünüyor.");
            yield return SmokeScreenshots.Capture("shop_rozetsiz");
        }

        private static IEnumerator ShopToKitchen()
        {
            yield return OpenKitchen();

            Assert.IsTrue(SmokeTestContext.Find<CakeCabinetPanel>().IsVisible);
            Assert.IsFalse(SmokeTestContext.Find<CounterPanel>().IsVisible);
            Assert.IsFalse(SmokeTestContext.Find<CakeFinishPanel>().IsVisible);
            Assert.IsTrue(TopBar.activeInHierarchy);
            Assert.IsEmpty(Object.FindObjectsOfType<OvenPanel>(true));
            yield return SmokeScreenshots.Capture("dolap");
        }

        // ------------------------------------------------------------------ 3: mutfak akışı

        private static IEnumerator CounterFlow()
        {
            yield return OpenKitchen();
            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            var counter = SmokeTestContext.Find<CounterPanel>();
            string recipeId = SmokeTestContext.Recipe(0).id;

            var baked = new List<string>();
            Action<int, string> onBake = (oven, id) => baked.Add(id);
            GameEvents.BakeStarted += onBake;
            _cleanup = () => GameEvents.BakeStarted -= onBake;

            SmokeTestContext.Click(Card(recipeId), "button");
            Assert.AreEqual(recipeId, cabinet.SelectedRecipeId);
            SmokeTestContext.Click(cabinet, "makeButton");

            Assert.IsTrue(counter.IsVisible);
            Assert.IsFalse(cabinet.IsVisible);
            Assert.IsFalse(TopBar.activeSelf, "Tezgâh açıkken üst bar görünüyor.");
            yield return SmokeScreenshots.Capture("tezgah_malzemeler");

            counter.AutoCompleteIngredients();
            yield return null;
            counter.AutoCompleteMixing();
            Assert.IsTrue(counter.IsBatterReady);

            // Yerleşim animasyonu sürerken dokunuş yok sayılır; kalıp dolana kadar dokunulur.
            var bowl = SmokeTestContext.Ref<MixingBowl>(counter, "bowl");
            yield return SmokeTestContext.Until(() =>
            {
                if (!counter.IsPanFilled)
                {
                    bowl.OnPointerClick(SmokeTestContext.PointerAt(bowl));
                }

                return counter.IsPanFilled;
            }, "Kalıp dolmadı.");
            yield return SmokeScreenshots.Capture("tezgah_firinlar");

            var pan = SmokeTestContext.Ref<CakePan>(counter, "pan");
            CounterOvenCard oven = Object.FindObjectsOfType<CounterOvenCard>().First(c => c.Index == 0);
            Assert.AreEqual(CounterOvenCard.View.Empty, oven.CurrentView);
            pan.OnBeginDrag(SmokeTestContext.PointerAt(pan));
            pan.OnDrag(SmokeTestContext.PointerAt(oven));
            pan.OnEndDrag(SmokeTestContext.PointerAt(oven));

            CollectionAssert.AreEqual(new[] { recipeId }, baked);
            Assert.AreEqual(OvenState.Baking, Game.Ovens.GetState(0));

            yield return SmokeTestContext.Until(() => !counter.IsVisible, "Tezgâh kapanmadı.");
            Assert.IsTrue(cabinet.IsVisible);
            Assert.IsTrue(TopBar.activeInHierarchy, "Dolaba dönünce üst bar gizli.");
            Assert.IsNull(cabinet.SelectedRecipeId);

            Assert.AreEqual(0, Game.Ovens.ReadyCount);
            yield return FinishBaking(SmokeTestContext.Recipe(0));
            Assert.AreEqual(1, Game.Ovens.ReadyCount);
            yield return SmokeScreenshots.Capture("dolap_hazir_firin");
        }

        private static IEnumerator ReadyBadgeInShop()
        {
            yield return OpenKitchen();
            yield return BakeReady(SmokeTestContext.Recipe(0));

            SmokeTestContext.Click(Screen, "backButton");
            yield return SmokeTestContext.WaitForScene("Shop");
            var badge = SmokeTestContext.Find<OvenReadyBadge>();
            Assert.IsTrue(Pill(badge).activeInHierarchy);
            StringAssert.Contains("1", Label(badge));
            yield return SmokeScreenshots.Capture("shop_rozet");

            Assert.IsTrue(Game.Ovens.Collect(0));
            Assert.IsFalse(Pill(badge).activeInHierarchy, "Toplanınca rozet gizlenmedi.");
        }

        private static IEnumerator CollectPerfectWrongPlain()
        {
            yield return OpenKitchen();
            RecipeData recipe = SmokeTestContext.Recipe(0);
            string product = recipe.product.id;
            CakePartData wrong = Game.Config.kitchen.cakeParts.First(p => p.type == CakePartType.Cream && p != recipe.perfectFrosting);

            SetStock(product, 0);
            yield return BakeReady(recipe);
            BatchCollectResult perfect = Game.Ovens.CollectWithDecoration(0, recipe.perfectFrosting.id, recipe.perfectTopping.id);
            Assert.IsTrue(perfect.perfect);
            Assert.AreEqual(9, Game.Stock.Get(product), "Kusursuz: +9");
            Assert.AreEqual(OvenState.Empty, Game.Ovens.GetState(0));
            Assert.IsNull(Game.Ovens.CollectWithDecoration(0, recipe.perfectFrosting.id, recipe.perfectTopping.id));

            SetStock(product, 0);
            yield return BakeReady(recipe);
            BatchCollectResult imperfect = Game.Ovens.CollectWithDecoration(0, wrong.id, recipe.perfectTopping.id);
            Assert.IsFalse(imperfect.perfect);
            Assert.AreEqual(8, Game.Stock.Get(product), "Yanlış: +8");

            SetStock(product, 0);
            yield return BakeReady(recipe);
            Assert.IsTrue(Game.Ovens.Collect(0));
            Assert.AreEqual(8, Game.Stock.Get(product), "Bonussuz: +8");
            Assert.IsFalse(Game.Ovens.Collect(0));
        }

        private static IEnumerator FinishPanelFlow()
        {
            yield return OpenKitchen();
            RecipeData recipe = SmokeTestContext.Recipe(0);
            SetStock(recipe.product.id, 0);
            yield return BakeReady(recipe);

            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            yield return null;
            SmokeTestContext.Click(SmokeTestContext.Ref<CabinetOvenStrip>(cabinet, "ovenStrip"), "collectButton");

            Assert.IsTrue(finish.IsVisible);
            Assert.IsFalse(cabinet.IsVisible);
            Assert.IsFalse(TopBar.activeSelf, "Süsle/Dilimle açıkken üst bar görünüyor.");
            Assert.AreEqual(OvenState.Ready, Game.Ovens.GetState(0), "Parti süsleme boyunca fırında kalmalı.");

            finish.AutoDecoratePerfect();
            yield return SmokeScreenshots.Capture("susle");
            SmokeTestContext.Click(finish, "doneButton");
            yield return null;
            finish.AutoCompleteCuts();

            Assert.AreEqual(9, Game.Stock.Get(recipe.product.id));
            yield return SmokeTestContext.Until(() => !finish.IsBusy, "Süsle/Dilimle kapanmadı.");
            Assert.IsTrue(cabinet.IsVisible);
            Assert.IsTrue(TopBar.activeInHierarchy);
        }

        // ------------------------------------------------------------------ 4: kapasite

        private static IEnumerator CapacityOverflow()
        {
            yield return OpenKitchen();
            RecipeData recipe = SmokeTestContext.Recipe(0);
            string product = recipe.product.id;
            int capacity = Game.Stock.GetCapacity(product);
            int batch = recipe.slicesPerBatch;
            Assert.AreEqual(18, capacity, "v1 taban dolap kapasitesi 18 (geliştirmesiz).");
            const int expectedLost = 4;

            var lost = new List<int>();
            Action<string, int> onOverflow = (id, amount) => lost.Add(amount);
            GameEvents.StockOverflow += onOverflow;
            _cleanup = () => GameEvents.StockOverflow -= onOverflow;

            SetStock(product, capacity - batch + expectedLost);
            yield return BakeReady(recipe);
            Assert.IsTrue(Game.Ovens.Collect(0));
            Assert.AreEqual(capacity, Game.Stock.Get(product));
            CollectionAssert.AreEqual(new[] { expectedLost }, lost);

            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            yield return null;
            CakeCabinetCard card = Card(recipe.id);
            Assert.IsTrue(card.IsFull, "Dolu dolapta kart 'Dolu' değil.");
            SmokeTestContext.Click(card, "button");
            Assert.IsFalse(SmokeTestContext.Ref<Button>(cabinet, "makeButton").IsInteractable());
            yield return SmokeScreenshots.Capture("dolap_dolu");

            // Dolap tamamen doluyken toplama: hiç dilim girmez, fırın yine boşalır.
            lost.Clear();
            yield return BakeReady(recipe);
            Assert.IsTrue(Game.Ovens.Collect(0));
            Assert.AreEqual(capacity, Game.Stock.Get(product));
            CollectionAssert.AreEqual(new[] { batch }, lost);
            Assert.AreEqual(OvenState.Empty, Game.Ovens.GetState(0));
        }

        // Dolap Kapasitesi: 18 → 27 → 36. Açık dolabın "Dolu" etiketi satın almayla (NotifyCapacityChanged) hemen yenilenir.
        // İçecek Makinesi ve Garson panelde yoktur; kayıttaki seviyeleri korunur. Ek Fırın odaklanması çalışır.
        private static IEnumerator CabinetCapacityUpgrade()
        {
            yield return OpenKitchen();
            RecipeData recipe = SmokeTestContext.Recipe(0);
            string product = recipe.product.id;
            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            var makeButton = SmokeTestContext.Ref<Button>(cabinet, "makeButton");
            SaveSystem.Instance.SetUpgradeLevel(UpgradeIds.Waiter, 2);
            SaveSystem.Instance.SetUpgradeLevel(UpgradeIds.AutoDrink, 1);

            // Panelde yalnızca v1 geliştirmeleri; Mutfak'tan Ek Fırın'a odaklanarak açılış bozulmamış.
            var panel = SmokeTestContext.Ref<UpgradesPanel>(Screen, "upgradesPanel");
            panel.Open(UpgradeIds.ExtraOven);
            yield return null;
            Assert.IsTrue(panel.IsOpen);
            string[] shown = panel.GetComponentsInChildren<UpgradeCard>(true).Select(c => c.Data != null ? c.Data.id : null).ToArray();
            CollectionAssert.AreEquivalent(
                new[] { UpgradeIds.ExtraTable, UpgradeIds.ReadyTray, UpgradeIds.ExtraOven, UpgradeIds.CabinetCapacity }, shown);
            panel.Close();
            yield return null;

            int capacity = Game.Stock.GetCapacity(product);
            Assert.AreEqual(18, capacity);
            SetStock(product, capacity);
            yield return null;
            CakeCabinetCard card = Card(recipe.id);
            SmokeTestContext.Click(card, "button");
            Assert.IsTrue(card.IsFull, "18 dilimde kart 'Dolu' değil.");
            Assert.IsFalse(makeButton.IsInteractable());

            int goldBefore = EconomyManager.Instance.Get(CurrencyType.Gold);
            EconomyManager.Instance.Add(CurrencyType.Gold, 150 + 300);
            Assert.AreEqual(150, Game.Upgrades.GetNextPrice(UpgradeIds.CabinetCapacity));
            Assert.IsTrue(Game.Upgrades.TryPurchase(UpgradeIds.CabinetCapacity));
            Assert.AreEqual(27, Game.Stock.GetCapacity(product));
            Assert.IsFalse(card.IsFull, "Kapasite 27 olunca açık dolapta 'Dolu' kalkmadı.");
            Assert.IsTrue(makeButton.IsInteractable(), "Kapasite artınca Yap butonu açılmadı.");

            SetStock(product, 27);
            Assert.IsTrue(card.IsFull);
            Assert.AreEqual(300, Game.Upgrades.GetNextPrice(UpgradeIds.CabinetCapacity));
            Assert.IsTrue(Game.Upgrades.TryPurchase(UpgradeIds.CabinetCapacity));
            Assert.AreEqual(36, Game.Stock.GetCapacity(product));
            Assert.IsFalse(card.IsFull);
            Assert.AreEqual(UpgradeManager.NoPrice, Game.Upgrades.GetNextPrice(UpgradeIds.CabinetCapacity));
            Assert.AreEqual(goldBefore, EconomyManager.Instance.Get(CurrencyType.Gold), "İki seviye toplam 450 altın tutmalı.");
            yield return SmokeScreenshots.Capture("dolap_kapasite_36");

            // Kapat-aç: alınan seviye ve gizli geliştirmelerin kayıttaki seviyeleri durur.
            Assert.IsTrue(SaveSystem.Instance.Save());
            yield return SmokeTestContext.Shutdown();
            yield return SmokeTestContext.Boot();
            Assert.AreEqual(2, Game.Upgrades.GetLevel(UpgradeIds.CabinetCapacity));
            Assert.AreEqual(36, Game.Stock.GetCapacity(product));
            Assert.AreEqual(2, SaveSystem.Instance.GetUpgradeLevel(UpgradeIds.Waiter));
            Assert.AreEqual(1, SaveSystem.Instance.GetUpgradeLevel(UpgradeIds.AutoDrink));
        }

        // ------------------------------------------------------------------ 5: siparişler

        private static IEnumerator OrdersToggleAndBadge()
        {
            yield return OpenKitchen();
            var badge = SmokeTestContext.Find<OrderCountBadge>();
            int count = Game.Orders.Board.Count;
            Assert.AreEqual(Game.Config.kitchen.boardSize, count);
            Assert.IsTrue(Pill(badge).activeInHierarchy);
            Assert.AreEqual(count.ToString(), Label(badge));

            var backdrop = SmokeTestContext.Ref<GameObject>(Screen, "ordersBackdrop");
            Assert.IsFalse(Screen.OrdersOpen);
            SmokeTestContext.Click(Screen, "ordersButton");
            Assert.IsTrue(Screen.OrdersOpen);
            Assert.IsTrue(backdrop.activeInHierarchy);
            Assert.IsTrue(TopBar.activeInHierarchy);
            yield return null;
            yield return SmokeScreenshots.Capture("siparisler");

            CustomOrder order = Game.Orders.Board[0];
            Assert.IsNotNull(Game.Orders.Complete(order.id, order.target));
            Assert.AreEqual(count - 1, Game.Orders.Board.Count);
            Assert.AreEqual((count - 1).ToString(), Label(badge));

            SmokeTestContext.Click(Screen, "ordersButton");
            Assert.IsFalse(Screen.OrdersOpen);
            Assert.IsFalse(backdrop.activeSelf);
        }

        // ------------------------------------------------------------------ 5b: mutfak içi geri akışı

        // Mutfakta hangi ekrandan geri çıkılırsa çıkılsın dolaba dönülür; Shop'a yalnızca dolaptaki üst bar Geri götürür.
        private static IEnumerator KitchenBackFlow()
        {
            yield return OpenKitchen();
            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            var counter = SmokeTestContext.Find<CounterPanel>();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            RecipeData recipe = SmokeTestContext.Recipe(0);
            string product = recipe.product.id;
            SetStock(product, 0);

            // Tezgâh: Geri → "bırak?" → Evet. Tarif iptal (fırın boş, stok aynı), dolap görünür.
            SmokeTestContext.Click(Card(recipe.id), "button");
            SmokeTestContext.Click(cabinet, "makeButton");
            Assert.IsTrue(counter.IsVisible);
            SmokeTestContext.Click(counter, "backButton");
            Assert.IsTrue(SmokeTestContext.Ref<GameObject>(counter, "leaveDialog").activeSelf, "Tezgâhta bırakma onayı açılmadı.");
            SmokeTestContext.Click(counter, "leaveYesButton");
            yield return null;
            AssertOnCabinet("Tezgâhtan geri");
            Assert.AreEqual(OvenState.Empty, Game.Ovens.GetState(0));
            Assert.AreEqual(0, Game.Stock.Get(product));

            // Süsle/Dilimle: Geri → Evet. Bonussuz toplanır, özetten sonra dolap görünür.
            yield return BakeReady(recipe);
            SmokeTestContext.Click(SmokeTestContext.Ref<CabinetOvenStrip>(cabinet, "ovenStrip"), "collectButton");
            Assert.IsTrue(finish.IsVisible);
            SmokeTestContext.Click(finish, "backButton");
            Assert.IsTrue(SmokeTestContext.Ref<GameObject>(finish, "leaveDialog").activeSelf, "Süslemede bırakma onayı açılmadı.");
            SmokeTestContext.Click(finish, "leaveYesButton");
            yield return SmokeTestContext.Until(() => !finish.IsBusy, "Süsle/Dilimle kapanmadı.");
            yield return null;
            AssertOnCabinet("Süslemeden geri");
            Assert.AreEqual(recipe.slicesPerBatch, Game.Stock.Get(product), "Süslemeden çıkış bonussuz toplamalı.");
            Assert.AreEqual(OvenState.Empty, Game.Ovens.GetState(0));

            // Pano açıkken üst bar Geri: pano kapanır, mutfakta kalınır.
            SmokeTestContext.Click(Screen, "ordersButton");
            Assert.IsTrue(Screen.OrdersOpen);
            SmokeTestContext.Click(Screen, "backButton");
            yield return null;
            Assert.IsFalse(Screen.OrdersOpen, "Pano açıkken Geri panoyu kapatmadı.");
            AssertOnCabinet("Panodan geri");

            // Yalnızca dolaptaki Geri Shop'a götürür.
            SmokeTestContext.Click(Screen, "backButton");
            yield return SmokeTestContext.WaitForScene("Shop");
        }

        // CakeBuilder: taban adımındaki Geri panoya döner; tamamlanan siparişin sonuç ekranındaki "Mutfağa dön" dolaba.
        private static IEnumerator OrderResultBackToKitchen()
        {
            yield return OpenKitchen();
            var builder = SmokeTestContext.Find<CakeBuilder>();
            var resultView = SmokeTestContext.Find<OrderResultView>();
            CustomOrder order = Game.Orders.Board[0];
            CustomOrderResult completed = null;
            Action<CustomOrderResult> onCompleted = r => completed = r;
            GameEvents.CustomOrderCompleted += onCompleted;
            _cleanup = () => GameEvents.CustomOrderCompleted -= onCompleted;

            SmokeTestContext.Click(Screen, "ordersButton");
            yield return null;
            SmokeTestContext.Click(OrderCardFor(order.id), "button");
            Assert.IsTrue(builder.IsOpen);
            Assert.AreEqual(CakeBuilder.Step.Base, builder.CurrentStep);

            SmokeTestContext.Click(builder, "backButton");
            yield return null;
            Assert.IsFalse(builder.IsOpen);
            Assert.IsTrue(Screen.OrdersOpen, "Taban adımındaki Geri panoyu da kapattı.");

            // Fiş baştan sona yapılır (BuildOrderToResult).
            SmokeTestContext.Click(OrderCardFor(order.id), "button");
            yield return null;
            yield return BuildOrderToResult(builder, resultView, order);

            Assert.IsTrue(resultView.IsOpen, "Sonuç ekranı açılmadı.");
            Assert.IsFalse(Game.Orders.Board.Any(o => o.id == order.id), "Sipariş tamamlanmadı.");
            Assert.IsNotNull(completed, "Tamamlanan siparişin sonucu yayınlanmadı.");
            // Taban, krema ve kutu fiştekiyle aynı: benzerlik en az bu üçünün ağırlık payı kadar olmalı.
            KitchenSettings k = Game.Config.kitchen;
            float partsShare = (k.baseWeight + k.creamWeight + k.boxWeight) / (k.baseWeight + k.creamWeight + k.decorationWeight + k.boxWeight);
            Assert.GreaterOrEqual(completed.similarity, partsShare - 0.01f, "Fişe uygun yapılan pastanın benzerliği düşük.");

            SmokeTestContext.Click(resultView, "continueButton");
            yield return null;
            Assert.IsFalse(builder.IsOpen);
            Assert.IsFalse(Screen.OrdersOpen, "\"Mutfağa dön\" panoyu kapatmadı.");
            AssertOnCabinet("Sonuç ekranından");
        }

        // ------------------------------------------------------------------ 5c: Android geri tuşu

        // Mutfakta geri tuşu (GameManager.Back.Handle = Escape): en üstte açık olan önce; dolaptan Shop'a.
        private static IEnumerator KitchenBackKey()
        {
            yield return OpenKitchen();
            Assert.AreEqual(1, Game.Back.Count, "Mutfakta yalnızca KitchenScreen kayıtlı olmalı (Shop'unki kalktı).");
            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            var counter = SmokeTestContext.Find<CounterPanel>();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            var builder = SmokeTestContext.Find<CakeBuilder>();
            var resultView = SmokeTestContext.Find<OrderResultView>();
            var upgrades = SmokeTestContext.Ref<UpgradesPanel>(Screen, "upgradesPanel");
            var counterDialog = SmokeTestContext.Ref<GameObject>(counter, "leaveDialog");
            var finishDialog = SmokeTestContext.Ref<GameObject>(finish, "leaveDialog");
            RecipeData recipe = SmokeTestContext.Recipe(0);
            SetStock(recipe.product.id, 0);

            // Geliştirmeler (dolabın üstünde): kapanır, dolapta kalınır.
            upgrades.Open();
            Assert.IsTrue(Back());
            Assert.IsFalse(upgrades.IsOpen);
            AssertOnCabinet("Geliştirmelerden geri tuşu");

            // Tezgâh: geri → onay; geri → "Hayır" (tezgâhta kalınır); tezgâhtan açılan Geliştirmeler önce kapanır.
            SmokeTestContext.Click(Card(recipe.id), "button");
            SmokeTestContext.Click(cabinet, "makeButton");
            Assert.IsTrue(counter.IsVisible);
            Assert.IsTrue(Back());
            Assert.IsTrue(counterDialog.activeSelf, "Tezgâhta geri tuşu onay penceresini açmadı.");
            Assert.IsTrue(Back());
            Assert.IsFalse(counterDialog.activeSelf, "Onay açıkken geri tuşu 'Hayır' gibi davranmadı.");
            Assert.IsTrue(counter.IsVisible);
            upgrades.Open();
            Assert.IsTrue(Back());
            Assert.IsFalse(upgrades.IsOpen);
            Assert.IsTrue(counter.IsVisible, "Tezgâhtan açılan Geliştirmeler kapanınca tezgâha dönülmedi.");
            Assert.IsFalse(counterDialog.activeSelf);
            Assert.IsTrue(Back());
            SmokeTestContext.Click(counter, "leaveYesButton");
            yield return null;
            AssertOnCabinet("Tezgâhtan geri tuşu");
            Assert.AreEqual(OvenState.Empty, Game.Ovens.GetState(0));

            // Süsle/Dilimle: aynı kural.
            yield return BakeReady(recipe);
            SmokeTestContext.Click(SmokeTestContext.Ref<CabinetOvenStrip>(cabinet, "ovenStrip"), "collectButton");
            Assert.IsTrue(finish.IsVisible);
            Assert.IsTrue(Back());
            Assert.IsTrue(finishDialog.activeSelf, "Süslemede geri tuşu onay penceresini açmadı.");
            Assert.IsTrue(Back());
            Assert.IsFalse(finishDialog.activeSelf);
            Assert.IsTrue(finish.IsVisible);
            Assert.IsTrue(Back());
            SmokeTestContext.Click(finish, "leaveYesButton");
            yield return SmokeTestContext.Until(() => !finish.IsBusy, "Süsle/Dilimle kapanmadı.");
            yield return null;
            AssertOnCabinet("Süslemeden geri tuşu");

            // Pano ve CakeBuilder: Süsle adımından Taban'a, Taban'dan panoya, panodan dolaba.
            CustomOrder order = Game.Orders.Board[0];
            SmokeTestContext.Click(Screen, "ordersButton");
            yield return null;
            SmokeTestContext.Click(OrderCardFor(order.id), "button");
            PartOption baseOption = builder.GetComponentsInChildren<PartOption>().First(o => o.IsAvailable);
            SmokeTestContext.Click(baseOption, "button");
            SmokeTestContext.Click(builder, "nextButton");
            yield return null;
            Assert.AreEqual(CakeBuilder.Step.Decorate, builder.CurrentStep);
            Assert.IsTrue(Back());
            Assert.AreEqual(CakeBuilder.Step.Base, builder.CurrentStep, "Süsle adımında geri tuşu bir önceki adıma dönmedi.");
            Assert.IsTrue(builder.IsOpen);
            Assert.IsTrue(Back());
            yield return null;
            Assert.IsFalse(builder.IsOpen);
            Assert.IsTrue(Screen.OrdersOpen, "Taban adımında geri tuşu panoya dönmedi.");
            Assert.IsTrue(Back());
            yield return null;
            Assert.IsFalse(Screen.OrdersOpen);
            AssertOnCabinet("Panodan geri tuşu");

            // Sonuç kartı açıkken geri tuşu = "Mutfağa dön".
            SmokeTestContext.Click(Screen, "ordersButton");
            yield return null;
            SmokeTestContext.Click(OrderCardFor(order.id), "button");
            yield return null;
            yield return BuildOrderToResult(builder, resultView, order);
            Assert.IsTrue(resultView.IsOpen, "Sonuç ekranı açılmadı.");
            Assert.IsTrue(Back());
            yield return null;
            Assert.IsFalse(builder.IsOpen);
            Assert.IsFalse(Screen.OrdersOpen, "Sonuç kartında geri tuşu panoyu kapatmadı.");
            AssertOnCabinet("Sonuç kartından geri tuşu");

            // Dolap: Shop.
            Assert.IsTrue(Back());
            yield return SmokeTestContext.WaitForScene("Shop");
        }

        // Shop'ta geri tuşu: Ayarlar / Geliştirmeler / "Yakında" kapanır; hiçbiri yoksa çıkış penceresi (Hayır / Evet).
        private static IEnumerator ShopBackKey()
        {
            yield return SmokeTestContext.Boot();
            var screen = SmokeTestContext.Find<ShopScreen>();
            var upgrades = SmokeTestContext.Find<UpgradesPanel>();
            var settings = SmokeTestContext.Find<SettingsPanel>();
            Assert.AreEqual(1, Game.Back.Count, "Shop'ta yalnızca ShopScreen kayıtlı olmalı.");
            Assert.IsFalse(screen.QuitDialogOpen);

            upgrades.Open();
            Assert.IsTrue(Back());
            Assert.IsFalse(upgrades.IsOpen, "Geri tuşu Geliştirmeler'i kapatmadı.");
            Assert.IsFalse(screen.QuitDialogOpen);

            settings.Open();
            Assert.IsTrue(Back());
            Assert.IsFalse(settings.IsOpen, "Geri tuşu Ayarlar'ı kapatmadı.");
            Assert.IsFalse(screen.QuitDialogOpen);

            SmokeTestContext.Click(screen, "showcaseButton");
            Assert.IsTrue(screen.ComingSoonVisible);
            Assert.IsTrue(Back());
            Assert.IsFalse(screen.ComingSoonVisible, "Geri tuşu 'Yakında'yı kapatmadı.");
            Assert.IsFalse(screen.QuitDialogOpen);

            Assert.IsTrue(Back());
            Assert.IsTrue(screen.QuitDialogOpen, "Hiçbir panel açık değilken çıkış penceresi açılmadı.");
            yield return null;
            yield return SmokeScreenshots.Capture("shop_cikis");
            Assert.IsTrue(Back());
            Assert.IsFalse(screen.QuitDialogOpen, "Çıkış penceresinde geri tuşu 'Hayır' gibi davranmadı.");

            Assert.IsTrue(Back());
            SmokeTestContext.Click(screen, "quitNoButton");
            Assert.IsFalse(screen.QuitDialogOpen);

            int quits = 0;
            Action onQuit = () => quits++;
            screen.QuitRequested += onQuit;
            _cleanup = () => screen.QuitRequested -= onQuit;
            Assert.IsTrue(Back());
            SmokeTestContext.Click(screen, "quitYesButton");
            Assert.AreEqual(1, quits, "Evet çıkış istemedi.");
            Assert.IsFalse(screen.QuitDialogOpen);
        }

        // Ayarlar → "Gizlilik Politikası": GameConfig'deki adresi ister (sahte açıcı, tarayıcı açılmaz); adres boşsa düğme gizli.
        private static IEnumerator SettingsPrivacyPolicy()
        {
            const int maxLines = 2;
            const float minFontSize = 34f;

            yield return SmokeTestContext.Boot();
            var settings = SmokeTestContext.Find<SettingsPanel>();
            var button = SmokeTestContext.Ref<Button>(settings, "privacyPolicyButton");
            GameConfig config = Game.Config;
            string url = config.privacyPolicyUrl;
            var opened = new List<string>();
            settings.UrlOpener = opened.Add;
            _cleanup = () => config.privacyPolicyUrl = url;

            foreach (string language in new[] { "tr", "en" })
            {
                Game.Localization.SetLanguage(language);
                settings.Open();
                yield return null;
                var label = button.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                Assert.AreEqual(Game.Localization.Get("settings.privacy_policy"), label.text);
                Assert.LessOrEqual(label.textInfo.lineCount, maxLines, language + ": yazı iki satırı geçiyor.");
                Assert.IsFalse(label.isTextOverflowing, language + ": yazı taşıyor.");
                Assert.GreaterOrEqual(label.fontSize, minFontSize, language + ": yazı çok küçüldü.");
                yield return SmokeScreenshots.Capture("ayarlar_" + language);
                settings.Close();
            }

            settings.Open();
            SmokeTestContext.Click(settings, "privacyPolicyButton");
            CollectionAssert.AreEqual(new[] { url }, opened, "Düğme GameConfig'deki adresi istemedi.");
            settings.Close();

            foreach (string empty in new[] { string.Empty, null, "  " })
            {
                config.privacyPolicyUrl = empty;
                settings.Open();
                Assert.IsFalse(button.gameObject.activeSelf, "Adres boşken düğme görünüyor.");
                settings.Close();
            }

            config.privacyPolicyUrl = url;
            settings.Open();
            Assert.IsTrue(button.gameObject.activeSelf, "Adres varken düğme gizli.");
            Assert.AreEqual(1, opened.Count);
        }

        // Mola → "Çık": servis anında kazanılan altın korunur, kombo farkı eklenmez, RoundEnded yok, timeScale 1, Shop; kayıtta durur.
        private static IEnumerator SalonAbandonRound()
        {
            var changes = new List<Vector2Int>();
            yield return OpenSalon(changes);
            var round = SmokeTestContext.Find<RoundManager>();
            Assert.IsTrue(round.IsRunning);
            string levelId = round.CurrentLevel.id;

            int ended = 0;
            Action<RoundResult> onEnded = r => ended++;
            GameEvents.RoundEnded += onEnded;
            _cleanup += () => GameEvents.RoundEnded -= onEnded;

            int goldBefore = EconomyManager.Instance.Get(CurrencyType.Gold);
            const int payment = 20;
            const int tip = 5;
            const int serves = 6;
            for (int i = 0; i < serves; i++)
            {
                GameEvents.RaiseCustomerServed(new CustomerInfo(2000 + i, null, -1), payment, tip);
            }

            int earned = (payment + tip) * serves;
            Assert.AreEqual(goldBefore + earned, EconomyManager.Instance.Get(CurrencyType.Gold));

            Time.timeScale = 0f;
            Assert.IsTrue(round.AbandonRound());
            Assert.AreEqual(1f, Time.timeScale, "AbandonRound timeScale'i 1'e döndürmedi.");
            Assert.IsFalse(round.IsRunning);
            Assert.IsFalse(round.AbandonRound(), "Round bitmişken ikinci AbandonRound true döndü.");
            yield return SmokeTestContext.WaitForScene("Shop");

            Assert.AreEqual(0, ended, "Yarıda bırakmada RoundEnded yayınlandı.");
            Assert.AreEqual(goldBefore + earned, EconomyManager.Instance.Get(CurrencyType.Gold), "Altın korunmadı ya da kombo farkı eklendi.");

            // Kayıt AbandonRound'da yazıldı: kapat-aç sonrası altın aynı.
            yield return SmokeTestContext.Shutdown();
            yield return SmokeTestContext.Boot();
            Assert.AreEqual(SaveLoadState.LoadedFromFile, SaveSystem.Instance.LoadState);
            Assert.AreEqual(goldBefore + earned, EconomyManager.Instance.Get(CurrencyType.Gold));

            // G33: yarıda bırakılan round rekor yazmaz.
            Assert.IsFalse(Game.Progress.HasRecord(levelId), "Yarıda bırakılan round rekor yazdı.");
            Assert.AreEqual(0, Game.Progress.GetBestScore(levelId));
            Assert.AreEqual(0, Game.Progress.TotalStars);
        }

        // G33: round biter → rekor RoundEnded'da sonuçla gelir ve kayda yazılır; kapat-aç sonrası durur.
        // Daha kötü ikinci round rekoru değiştirmez ve "yeni rekor" işaretlenmez.
        private static IEnumerator SalonRoundEndKeepsRecord()
        {
            var changes = new List<Vector2Int>();
            yield return OpenSalon(changes);
            var round = SmokeTestContext.Find<RoundManager>();
            string levelId = round.CurrentLevel.id;
            Assert.IsFalse(Game.Progress.HasRecord(levelId), "Yeni kayıtta rekor olmamalı.");

            var results = new List<RoundResult>();
            Action<RoundResult> onEnded = r => results.Add(r);
            GameEvents.RoundEnded += onEnded;
            _cleanup += () => GameEvents.RoundEnded -= onEnded;

            // Kazançla, kaçırma sınırıyla erken biter (erken biten round da rekor sayılır).
            for (int i = 0; i < 6; i++)
            {
                GameEvents.RaiseCustomerServed(new CustomerInfo(3000 + i, null, -1), 30, 5);
            }

            for (int i = 0; i < round.MaxMisses; i++)
            {
                GameEvents.RaiseCustomerLeftAngry(new CustomerInfo(3100 + i, null, -1));
            }

            Assert.AreEqual(1, results.Count);
            RoundResult first = results[0];
            Assert.IsFalse(first.completed);
            Assert.AreEqual(levelId, first.levelId);
            Assert.Greater(first.goldEarned, 0);
            Assert.Greater(first.stars, 0, "Test kazancı en az 1 yıldız vermeli (Level eşiklerini kontrol edin).");
            Assert.IsFalse(first.hadPreviousRecord);
            Assert.IsTrue(first.isNewBestScore);
            Assert.IsTrue(first.isNewBestStars);
            Assert.IsTrue(SmokeTestContext.Find<RoundEndPanel>().IsOpen);

            // Kapat-aç: rekor kayıttan geri gelir.
            yield return SmokeTestContext.Shutdown();
            yield return SmokeTestContext.Boot();
            Assert.AreEqual(SaveLoadState.LoadedFromFile, SaveSystem.Instance.LoadState);
            Assert.IsTrue(Game.Progress.HasRecord(levelId));
            Assert.AreEqual(first.goldEarned, Game.Progress.GetBestScore(levelId));
            Assert.AreEqual(first.stars, Game.Progress.GetBestStars(levelId));
            Assert.AreEqual(first.stars, Game.Progress.TotalStars);

            // Daha kötü ikinci round (kazanç 0): rekor değişmez.
            yield return SmokeTestContext.Shutdown();
            changes.Clear();
            yield return OpenSalon(changes);
            round = SmokeTestContext.Find<RoundManager>();
            results.Clear();
            for (int i = 0; i < round.MaxMisses; i++)
            {
                GameEvents.RaiseCustomerLeftAngry(new CustomerInfo(3200 + i, null, -1));
            }

            Assert.AreEqual(1, results.Count);
            RoundResult second = results[0];
            Assert.IsTrue(second.hadPreviousRecord);
            Assert.AreEqual(first.goldEarned, second.previousBestScore);
            Assert.AreEqual(first.stars, second.previousBestStars);
            Assert.IsFalse(second.isNewBestScore);
            Assert.IsFalse(second.isNewBestStars);
            Assert.AreEqual(first.goldEarned, Game.Progress.GetBestScore(levelId));
            Assert.AreEqual(first.stars, Game.Progress.GetBestStars(levelId));
        }

        // G34: salon kimliği depoda yokken ilk müşteri rehberi açar. Geri tuşu kapatır, gösterildi işaretler,
        // timeScale'i 1'e alır. Yazma test deposuna gider; gerçek PlayerPrefs değişmez.
        private static IEnumerator SalonTutorialBackMarksShown()
        {
            Assert.IsNotNull(TutorialProgress.TestStore, "Rehber test deposu kurulu değil.");
            Dictionary<string, int> prefsBefore = ReadTutorialPrefs();
            Assert.IsTrue(TutorialProgress.TestStore.Remove(TutorialIds.Salon));
            Assert.IsFalse(TutorialProgress.IsShown(TutorialIds.Salon));

            var changes = new List<Vector2Int>();
            yield return OpenSalon(changes);

            ScreenTutorial tutorial = SmokeTestContext.Find<SalonTutorial>().GetComponent<ScreenTutorial>();
            if (!tutorial.IsOpen)
            {
                Time.timeScale = 10f;
            }

            yield return SmokeTestContext.Until(() => tutorial.IsOpen, "Salon rehberi açılmadı.", 40f);
            Assert.AreEqual(0f, Time.timeScale, "Rehber açılınca zaman durmadı.");

            Assert.IsTrue(Game.Back.Handle(), "Geri tuşu rehberi kapatmadı.");
            Assert.IsFalse(tutorial.IsOpen, "Geri tuşundan sonra rehber açık kaldı.");
            Assert.IsTrue(TutorialProgress.IsShown(TutorialIds.Salon), "Rehber gösterildi olarak işaretlenmedi.");
            Assert.AreEqual(1f, Time.timeScale, "Rehber kapanınca timeScale 1'e dönmedi.");
            CollectionAssert.AreEquivalent(prefsBefore, ReadTutorialPrefs(), "Rehber gerçek PlayerPrefs'e yazıldı.");
        }

        // ---- G40: eylem bekleyen salon rehberi. Sürüklemeler gerçek raycast'ten geçer (karartma, delik ve collider denetlenir).

        private const string TrayKey = "tutorial.salon.tray";
        private const string PlateKey = "tutorial.salon.plate";
        private const string CakeKey = "tutorial.salon.cake";
        private const string DrinkKey = "tutorial.salon.drink";
        private const string DeliverKey = "tutorial.salon.deliver";
        private const string DoneKey = "tutorial.salon.done";

        // Tepsi, tabak, dilim, içecek; çöpe atınca tabak adımına dönüş, yeniden hazırlama, teslim, son balon.
        private static IEnumerator SalonTutorialFullFlow()
        {
            yield return OpenSalonTutorial(5);
            Customer customer = SeatedCustomers().Single();
            Assert.IsNotNull(customer.Order.Cake);

            // Karartılan yerden sürükleme başlamaz.
            Assert.IsNull(BeginDrag(SmokeTestContext.Find<PlateStack>().transform.position), "Karartılan tabak yığını tutulabildi.");

            yield return PrepareOrder(customer);
            yield return DragTo(Counter.CurrentTray.transform.position, SmokeTestContext.Find<TrashBin>().transform.position);
            yield return UntilStep(PlateKey);
            Assert.IsNull(Counter.CurrentTray.Slice);
            Assert.IsNull(Counter.CurrentTray.Drink);

            yield return PrepareOrder(customer);
            yield return DragTo(Counter.CurrentTray.transform.position, customer.Table.SnapPoint);
            yield return UntilStep(DoneKey);
            Assert.AreEqual(CustomerState.Eating, customer.State);
            Assert.IsFalse(TutorialProgress.IsShown(TutorialIds.Salon));

            yield return SmokeTestContext.Until(() =>
            {
                Tutorial.Overlay.Next();
                return !Tutorial.IsOpen;
            }, "Son balon dokununca kapanmadı.");
            Assert.IsTrue(TutorialProgress.IsShown(TutorialIds.Salon), "Rehber gösterildi olarak işaretlenmedi.");
            AssertTutorialGone();
        }

        // Son dilim eldeyken rehber sürer; çöpe gidince gösterildi sayılmadan kapanır, sonraki uygun müşteride açılır.
        private static IEnumerator SalonTutorialLastSlice()
        {
            yield return OpenSalonTutorial(1);
            Customer first = SeatedCustomers().Single();
            ProductData cake = first.Order.Cake;
            Assert.IsNotNull(cake);
            yield return PrepareTrayAndPlate();

            // Dilim eldeyken stok 0 görünse de rehber kapanmaz.
            PointerEventData drag = BeginDrag(ShelfSlotOf(cake).transform.position);
            Assert.IsNotNull(drag, "Son dilim tutulamadı.");
            SetStock(cake.id, 0);
            yield return Frames(5);
            Assert.IsTrue(Tutorial.IsOpen, "Son dilim eldeyken rehber kapandı.");
            SetStock(cake.id, 1);
            yield return EndDrag(drag, Counter.CurrentTray.SnapPoint);
            yield return UntilStep(DrinkKey);
            Assert.AreEqual(0, Game.Stock.Get(cake.id));
            yield return DragTo(ShelfSlotOf(first.Order.Drink).transform.position, Counter.CurrentTray.SnapPoint);
            yield return UntilStep(DeliverKey);

            // Tepsi çöpün üstünde ama bırakılmadı: sürer. Bırakılınca kapanır.
            drag = BeginDrag(Counter.CurrentTray.transform.position);
            Assert.IsNotNull(drag, "Tepsi tutulamadı.");
            MoveDrag(drag, SmokeTestContext.Find<TrashBin>().transform.position);
            yield return Frames(5);
            Assert.IsTrue(Tutorial.IsOpen, "Dilim çöpe gitmeden rehber kapandı.");
            yield return EndDrag(drag, SmokeTestContext.Find<TrashBin>().transform.position);
            yield return SmokeTestContext.Until(() => !Tutorial.IsOpen, "Dilim kalmayınca rehber kapanmadı.");
            Assert.IsFalse(TutorialProgress.IsShown(TutorialIds.Salon), "Yarım kalan rehber gösterildi sayıldı.");
            AssertTutorialGone();

            float remaining = SmokeTestContext.Find<RoundManager>().RemainingSeconds;
            yield return SmokeTestContext.Until(() => SmokeTestContext.Find<RoundManager>().RemainingSeconds < remaining,
                "Rehber kapanınca round süresi akmadı.");

            // Tepsi çöpten tezgâha dönünce yeniden tutulabilmeli.
            yield return SmokeTestContext.Until(() => CanGrabTray(Counter.CurrentTray), "Rehber kapanınca tepsi tutulamadı.", 2f);

            yield return UntilTutorialOpens();
            Customer next = SeatedCustomers().Last();
            Assert.AreNotSame(first, next);
            Assert.AreNotEqual(cake, next.Order.Cake, "Rehber karşılanamayan siparişte açıldı.");
        }

        // Uygulama arka plana geçip dönünce Mola açılmaz, rehber aynı adımda sürer. Rehber kapalıyken Mola eskisi gibi açılır.
        private static IEnumerator SalonTutorialAppPause()
        {
            yield return OpenSalonTutorial(5);
            var hud = SmokeTestContext.Find<SalonHud>();
            var pauseContent = SmokeTestContext.Ref<GameObject>(hud, "pauseContent");

            // Tepsi eldeyken geçilir: sürükleme iptal olur, tepsi yığına döner.
            Assert.IsNotNull(BeginDrag(SmokeTestContext.Find<TrayStack>().transform.position), "Tepsi tutulamadı.");
            hud.SendMessage("OnApplicationPause", true);
            yield return null;
            hud.SendMessage("OnApplicationPause", false);
            yield return Frames(3);
            Assert.IsFalse(pauseContent.activeInHierarchy, "Rehber açıkken Mola açıldı.");
            Assert.AreEqual(TrayKey, CurrentStepKey);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(SalonInput.IsLocked, "Dönünce girdi kilitli kaldı.");
            Assert.IsFalse(DragItem.IsAnyDragActive);
            Assert.IsNull(Counter.CurrentTray);
            yield return PrepareTrayAndPlate();

            Tutorial.Overlay.Skip();
            AssertTutorialGone();
            hud.SendMessage("OnApplicationPause", true);
            Assert.IsTrue(pauseContent.activeInHierarchy, "Rehber kapalıyken Mola açılmadı.");
            Assert.AreEqual(0f, Time.timeScale);
        }

        // Siparişindeki pasta stokta olmayan müşteride rehber açılmaz; karşılanabilen sonraki müşteride açılır.
        private static IEnumerator SalonTutorialSkipsUnstockedOrder()
        {
            yield return OpenSalonWithStock(5);
            yield return SmokeTestContext.Until(() => Object.FindObjectOfType<Customer>() != null, "Müşteri gelmedi.");
            var first = Object.FindObjectOfType<Customer>();
            ProductData cake = first.Order.Cake;
            Assert.IsNotNull(cake);
            Assert.AreEqual(CustomerState.WalkingIn, first.State);
            SetStock(cake.id, 0);

            yield return SmokeTestContext.Until(() => first.State == CustomerState.Seated, "Müşteri oturmadı.");
            yield return Frames(5);
            Assert.IsFalse(Tutorial.IsOpen, "Rehber stokta olmayan siparişte açıldı.");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(TutorialProgress.IsShown(TutorialIds.Salon));

            yield return UntilTutorialOpens();
            Customer next = SeatedCustomers().Last();
            Assert.AreNotSame(first, next);
            Assert.AreNotEqual(cake, next.Order.Cake);
        }

        // ------------------------------------------------------------------ G41: kapıda bekleme

        // Masalar doluyken iki müşteri bekler, üçüncüsü gelmez. Barlar öndekinin üstüne binmez, 16:9'da ekranda kalır.
        // Kapıdakiler masadaki dokunuşu, temizliği ve teslimi engellemez (3 ve 6 masa).
        private static IEnumerator SalonDoorQueueLimit()
        {
            foreach (int tableCount in new[] { 3, 6 })
            {
                yield return OpenDoorSalon(tableCount);
                yield return FillTablesAndQueue(3);
                List<Customer> door = DoorCustomers();
                Assert.AreEqual(2, door.Count, "Kapıda iki müşteri beklemeli.");
                Assert.AreEqual(tableCount + 2, Object.FindObjectsOfType<Customer>().Length, "Kuyruk doluyken müşteri geldi.");
                Assert.AreEqual(tableCount, SeatedCustomers().Select(c => c.Table).Distinct().Count());

                var settings = SmokeTestContext.Ref<SalonSettings>(Spawner, "settings");
                yield return Frames(2);
                Bounds frontBar = DoorBar(door[0]);
                Bounds backBar = DoorBar(door[1]);
                float frontFeet = door[0].transform.position.y + settings.customerVisualBottomY;
                Assert.LessOrEqual(backBar.max.y, frontFeet, "Arkadakinin sabır barı öndekine biniyor.");
                float right = settings.designViewSize.x * 0.5f;
                Assert.Less(frontBar.max.x, right, "Öndeki bar 16:9'da ekran kenarına değiyor.");
                Assert.Less(backBar.max.x, right, "Arkadaki bar 16:9'da ekran kenarına değiyor.");

                foreach (Table table in SmokeTestContext.Find<TableManager>().Tables.Where(t => t.State == TableState.Occupied).ToList())
                {
                    Customer seated = table.Occupant;
                    SetField(seated, "patienceLeft", 1000f);
                    AssertTopIsNotDoorCustomer(table);

                    // Gerçek sürüklemeyle teslim, sonra gerçek dokunuşla temizlik.
                    SmokeTestContext.Find<TrayStack>().TryPlaceTray(Counter);
                    Tray tray = Counter.CurrentTray;
                    yield return Frames(20);
                    seated.GetType().GetProperty("Order").SetValue(seated, new CustomerOrder(null, seated.Order.Drink));
                    Assert.IsTrue(ShelfSlotOf(seated.Order.Drink).TryPlaceOn(tray));
                    yield return Frames(2);

                    // Fizik adımı henüz çalışmamış olabilir; tepsinin collider'ı yerine otursun.
                    Physics2D.SyncTransforms();
                    yield return DragTo(tray.transform.position, table.SnapPoint);
                    Assert.AreEqual(CustomerState.Eating, seated.State, $"{table.Index} numaralı masaya teslim edilemedi.");
                    SetField(seated, "eatTimeLeft", 0f);
                    yield return SmokeTestContext.Until(() => table.State == TableState.Dirty, "Masa kirlenmedi.");
                    Tap(table.transform.position);
                    Assert.IsTrue(table.IsCleaning, $"{table.Index} numaralı masa dokunuşla temizlenmedi.");

                    // Kapı hep dolu kalsın ki sonraki masa da kuyrukla denensin.
                    yield return SmokeTestContext.Until(() => DoorCustomers().Count == 1, "Kapıdaki masaya geçmedi.");
                    yield return SpawnCustomer();
                    yield return SmokeTestContext.Until(DoorQueueSettled, "Kuyruk yerine oturmadı.");
                    foreach (Customer waiting in DoorCustomers())
                    {
                        SetField(waiting, "patienceLeft", 1000f);
                    }
                }

                yield return SmokeTestContext.Shutdown();
            }
        }

        // Kirli masaya dokununca ilk bekleyen o masaya oturur, ikinci öne geçer; aynı masaya iki kişi gitmez.
        private static IEnumerator SalonDoorSeatsFirstWaiting()
        {
            yield return OpenDoorSalon(3);
            yield return FillTablesAndQueue(2);
            List<Customer> door = DoorCustomers();
            Vector3 frontSpot = door[0].transform.position;
            Customer leaving = SeatedCustomers().First();
            Table table = leaving.Table;
            leaving.StartEating();
            SetField(leaving, "eatTimeLeft", 0f);
            yield return SmokeTestContext.Until(() => table.State == TableState.Dirty, "Masa kirlenmedi.");
            yield return Frames(3);
            Assert.AreEqual(2, DoorCustomers().Count, "Kirli masaya müşteri gitti.");

            Tap(table.transform.position);
            yield return SmokeTestContext.Until(() => door[0].State == CustomerState.Seated, "İlk bekleyen oturmadı.");
            Assert.AreSame(table, door[0].Table);
            Assert.AreSame(door[0], table.Occupant);
            Assert.IsNotNull(door[0].Order);
            CollectionAssert.AreEqual(new[] { door[1] }, DoorCustomers());
            yield return SmokeTestContext.Until(DoorQueueSettled, "İkinci öne geçmedi.");
            Assert.Less((door[1].transform.position - frontSpot).magnitude, 0.1f);
        }

        // Kapıda sabrı biten bir can götürür; son canlar aynı karede giderse round bir kez biter.
        private static IEnumerator SalonDoorMissesEndRoundOnce()
        {
            yield return OpenDoorSalon(3);
            List<RoundResult> results = ListenRoundEnded();
            var round = SmokeTestContext.Find<RoundManager>();
            yield return FillTablesAndQueue(2);
            Customer first = DoorCustomers()[0];
            SetField(first, "patienceLeft", 0f);
            yield return SmokeTestContext.Until(() => first == null, "Kapıdaki kızıp gitmedi.");
            Assert.AreEqual(1, round.Misses);

            yield return SpawnCustomer();
            Assert.AreEqual(2, DoorCustomers().Count);
            foreach (Customer customer in DoorCustomers())
            {
                SetField(customer, "patienceLeft", 0f);
            }

            yield return Frames(10);
            Assert.AreEqual(1, results.Count, "Round bir kez bitmeli.");
            Assert.IsFalse(results[0].completed);
            Assert.AreEqual(round.MaxMisses, results[0].misses);
            Assert.IsFalse(Spawner.IsSpawning);
        }

        // Süre dolunca kapıda bekleyen can götürmez; Tekrar oyna sonrası kapı boştur.
        private static IEnumerator SalonDoorTimeoutAndReplay()
        {
            yield return OpenDoorSalon(3);
            List<RoundResult> results = ListenRoundEnded();
            var round = SmokeTestContext.Find<RoundManager>();
            yield return FillTablesAndQueue(2);
            FinishRoundByTime();
            yield return SmokeTestContext.Until(() => results.Count == 1, "Süre dolunca round bitmedi.");
            foreach (Customer customer in DoorCustomers())
            {
                SetField(customer, "patienceLeft", 0f);
            }

            yield return Frames(10);
            Assert.IsTrue(results[0].completed);
            Assert.AreEqual(0, round.Misses, "Süre dolduktan sonra can gitti.");
            Assert.AreEqual(1, results.Count);

            SmokeTestContext.Click(SmokeTestContext.Find<RoundEndPanel>(), "playAgainButton");
            yield return Frames(3);
            Assert.IsTrue(round.IsRunning);
            Assert.AreEqual(0, Spawner.DoorQueueCount);
            Assert.AreEqual(0, DoorCustomers().Count, "Tekrar oyna sonrası kapıda müşteri kaldı.");
        }

        // Rehber açıkken kapıdakinin sabrı durur, kapanınca akar.
        private static IEnumerator SalonDoorTutorialFreezesPatience()
        {
            yield return OpenSalonWithStock(5);
            yield return SmokeTestContext.Until(() => Object.FindObjectOfType<Customer>() != null, "Müşteri gelmedi.");
            HoldSpawns();
            DisableWaitingLimit();

            // Girdi kilitliyken rehber bekler; açılmadan masalar dolsun. (Stok sıfırlanamaz: pastalar bitince kapı kapanır.)
            SalonInput.Lock();
            while (SmokeTestContext.Find<TableManager>().TryGetRandomFreeTable(out _))
            {
                yield return SpawnCustomer();
            }

            yield return SmokeTestContext.Until(() => SeatedCustomers().Count() == 3, "Müşteriler oturmadı.");
            yield return SpawnCustomer();
            yield return SpawnCustomer();
            Assert.IsFalse(Tutorial.IsOpen);

            // Rehberin beklediği (ilk oturan) müşteri gider; sıradaki aday kapıdan gelendir.
            List<Customer> door = DoorCustomers();
            var tutorial = SmokeTestContext.Find<SalonTutorial>();
            SetField((Customer)Field(tutorial, "waiting").GetValue(tutorial), "patienceLeft", 0f);
            yield return SmokeTestContext.Until(() => door[0].State == CustomerState.WalkingIn, "Kapıdaki masaya geçmedi.");
            SalonInput.Unlock();
            yield return SmokeTestContext.Until(() => Tutorial.IsOpen, "Kapıdan gelen müşteride rehber açılmadı.");
            Assert.AreEqual(CustomerState.Seated, door[0].State);
            Assert.IsTrue(door[1].IsWaitingAtDoor);
            float ratio = door[1].PatienceRatio;
            yield return Frames(30);
            Assert.AreEqual(ratio, door[1].PatienceRatio, "Rehber açıkken kapıdaki sabır aktı.");

            Tutorial.Overlay.Skip();
            AssertTutorialGone();
            yield return SmokeTestContext.Until(() => door[1].PatienceRatio < ratio, "Rehber kapanınca kapıdaki sabır akmadı.");
        }

        // Kapıdan masaya oturanın sabrı tam dolar; ayar kapalıysa kaldığı yerden devam eder.
        private static IEnumerator SalonDoorRefillsPatienceOnSeat()
        {
            foreach (bool refill in new[] { true, false })
            {
                yield return OpenDoorSalon(3);
                var settings = SmokeTestContext.Ref<SalonSettings>(Spawner, "settings");
                Assert.IsTrue(settings.refillPatienceOnSeat, "Ayar varsayılan olarak açık olmalı.");
                settings.refillPatienceOnSeat = refill;
                _cleanup += () => settings.refillPatienceOnSeat = true;

                yield return FillTablesAndQueue(1);
                Customer waiting = DoorCustomers().Single();
                SetField(waiting, "patienceLeft", 5f);
                SetField(SeatedCustomers().First(), "patienceLeft", 0f);
                yield return SmokeTestContext.Until(() => waiting.State == CustomerState.Seated, "Kapıdaki oturmadı.");
                if (refill)
                {
                    Assert.Greater(waiting.PatienceRatio, 0.95f, "Oturunca sabır dolmadı.");
                }
                else
                {
                    Assert.Less(waiting.PatienceRatio, 0.3f, "Ayar kapalıyken sabır doldu.");
                }

                settings.refillPatienceOnSeat = true;
                yield return SmokeTestContext.Shutdown();
            }
        }

        // Sabır, süresi dolarak biten round sayısının basamağından gelir ve round ortasında değişmez; kapıdaki de aynı sabrı alır.
        private static IEnumerator SalonPatienceTierFixedDuringRound()
        {
            yield return SmokeTestContext.Boot();
            AddCompletedRounds(2);
            yield return OpenSalonFromShop();
            Assert.AreEqual(24f, PatienceOf(Object.FindObjectOfType<Customer>()));

            AddCompletedRounds(1);
            yield return FillTablesAndQueue(1);
            Assert.IsTrue(Object.FindObjectsOfType<Customer>().All(c => PatienceOf(c) == 24f), "Sabır round ortasında değişti.");

            // Tekrar oyna: bu round da süre dolarak bitti, sayı 4; sonraki round 22 sn.
            FinishRoundByTime();
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            yield return SmokeTestContext.Until(() => panel.IsOpen, "Round bitmedi.");
            Assert.AreEqual(4, Game.Progress.CompletedRounds);
            SmokeTestContext.Click(panel, "playAgainButton");
            yield return Frames(3);
            HoldSpawns();
            yield return FillTablesAndQueue(1);
            Assert.IsTrue(Object.FindObjectsOfType<Customer>().All(c => PatienceOf(c) == 22f), "Yeni round'da basamak uygulanmadı.");
            Assert.AreEqual(1, DoorCustomers().Count);

            // Bahşiş eşiği (yarı sabır) yeni sabra göre: 22 sn'de 11.
            Customer seated = SeatedCustomers().First();
            SetField(seated, "patienceLeft", 11.5f);
            Assert.IsTrue(seated.IsPatienceGreen);
            SetField(seated, "patienceLeft", 10.5f);
            Assert.IsFalse(seated.IsPatienceGreen);
        }

        // Sayı yalnızca süre dolunca artar; can bitince ve Mola'dan çıkınca artmaz. Kapat-aç sonrası durur.
        private static IEnumerator SalonCompletedRoundsOnlyOnTimeout()
        {
            yield return OpenDoorSalon(3);
            var round = SmokeTestContext.Find<RoundManager>();
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            for (int i = 0; i < round.MaxMisses; i++)
            {
                GameEvents.RaiseCustomerLeftAngry(new CustomerInfo(4000 + i, null, -1));
            }

            Assert.IsFalse(round.IsRunning);
            Assert.AreEqual(0, Game.Progress.CompletedRounds, "Canı biten round sayıldı.");

            SmokeTestContext.Click(panel, "playAgainButton");
            yield return Frames(3);
            FinishRoundByTime();
            yield return SmokeTestContext.Until(() => !round.IsRunning, "Süre dolunca round bitmedi.");
            Assert.AreEqual(1, Game.Progress.CompletedRounds, "Süresi dolan round sayılmadı.");

            SmokeTestContext.Click(panel, "playAgainButton");
            yield return Frames(3);
            Assert.IsTrue(round.AbandonRound());
            yield return SmokeTestContext.WaitForScene("Shop");
            Assert.AreEqual(1, Game.Progress.CompletedRounds, "Yarıda bırakılan round sayıldı.");

            yield return SmokeTestContext.Shutdown();
            yield return SmokeTestContext.Boot();
            Assert.AreEqual(1, Game.Progress.CompletedRounds, "Sayı kayıttan gelmedi.");
        }

        // completedRounds alanı olmayan eski kayıt dosyası bozulmadan açılır; sayı 0'dan başlar, sabır ilk basamaktır.
        private static IEnumerator OldSaveStartsAtZeroCompletedRounds()
        {
            const string oldJson = "{\"saveVersion\":2,\"gold\":345,\"gems\":6,\"shopRating\":7,\"currentLevelId\":\"level_01\"," +
                                   "\"stock\":[{\"productId\":\"cake_chocolate\",\"amount\":4}]," +
                                   "\"levelRecords\":[{\"levelId\":\"level_01\",\"bestStars\":2,\"bestScore\":210}]}";
            string path = SaveSystem.GetPath("save.json");
            StringAssert.StartsWith(SaveSystem.TestDirectory, path);
            File.WriteAllText(path, oldJson);

            yield return SmokeTestContext.Boot();
            Assert.AreEqual(SaveLoadState.LoadedFromFile, SaveSystem.Instance.LoadState);
            Assert.AreEqual(345, EconomyManager.Instance.Get(CurrencyType.Gold));
            Assert.AreEqual(4, Game.Stock.Get("cake_chocolate"));
            Assert.AreEqual(210, Game.Progress.GetBestScore("level_01"));
            Assert.AreEqual(0, Game.Progress.CompletedRounds);
            yield return OpenSalonFromShop();
            Assert.AreEqual(24f, PatienceOf(Object.FindObjectOfType<Customer>()));
        }

        // ------------------------------------------------------------------ Müşteri kuralları: istenen pasta kalmadı, pastalar bitti

        // Pastası biten müşteri üzgün bekleyip gider: can gitmez, kazanç olmaz, kombo sıfırlanır, masa temiz boşalır.
        // Fişi kapanır, sınıra sayılmaz, servis edilemez, tezgâhtaki içecekli tepsi yerinde kalır. Balon iki dilde görünür.
        private static IEnumerator SalonMissingCakeCustomerLeaves()
        {
            List<RoundResult> results = ListenRoundEnded();
            foreach (string language in new[] { "tr", "en" })
            {
                yield return OpenDoorSalon(3);
                Game.Localization.SetLanguage(language);
                var round = SmokeTestContext.Find<RoundManager>();
                var settings = SmokeTestContext.Ref<SalonSettings>(Spawner, "settings");
                yield return SpawnCustomer();
                yield return SmokeTestContext.Until(() => SeatedCustomers().Count() == 2, "Müşteriler oturmadı.");
                Customer sad = SeatedCustomers().First();
                Customer other = SeatedCustomers().Last();
                GiveOrder(sad, SmokeTestContext.Recipe(0).product);
                GiveOrder(other, SmokeTestContext.Recipe(1).product);
                SetField(other, "patienceLeft", 1000f);
                Table table = sad.Table;

                GameEvents.RaiseCustomerServed(new CustomerInfo(4100, null, -1), 10, 0);
                Assert.AreEqual(1, round.CurrentStreak);
                Tap(sad.transform.position);
                var ticket = SmokeTestContext.Find<OrderTicket>();
                Assert.AreEqual(sad, ticket.CurrentCustomer);
                SmokeTestContext.Find<TrayStack>().TryPlaceTray(Counter, out Tray tray);
                Assert.IsTrue(ShelfSlotOf(sad.Order.Drink).TryPlaceOn(tray));
                int gold = EconomyManager.Instance.Get(CurrencyType.Gold);

                // Zaman dururken (Mola, rehber) üzülme başlamaz.
                Time.timeScale = 0f;
                SetStock(sad.Order.Cake.id, 0);
                yield return Frames(3);
                Assert.AreEqual(CustomerState.Seated, sad.State);
                Time.timeScale = 1f;
                yield return SmokeTestContext.Until(() => sad.State == CustomerState.WaitingWithoutCake, "Pastası biten müşteri üzülmedi.");
                Assert.AreEqual(CustomerState.Seated, other.State, "Pastası olan müşteri etkilendi.");
                var look = (CustomerLook)Field(sad, "look").GetValue(sad);
                Assert.IsNotNull(look.sad, "Üzgün oturan çizim atanmamış.");
                Assert.AreEqual(look.sad, sad.Body.sprite, "Üzgün müşteride üzgün çizim yok.");
                Assert.IsNull(ticket.CurrentCustomer, "Üzgün müşterinin fişi açık kaldı.");
                Assert.IsFalse(SmokeTestContext.Ref<PatienceBar>(sad, "patienceBar").gameObject.activeInHierarchy);
                Assert.AreEqual(1, WaitingCustomers().Count);
                TMP_Text label = sad.GetComponentsInChildren<TMP_Text>().Single();
                Assert.AreEqual(Game.Localization.Get("salon.no_cake"), label.text);
                Tap(sad.transform.position);
                Assert.IsNull(ticket.CurrentCustomer, "Üzgün müşterinin fişi yeniden açıldı.");
                Assert.AreNotEqual(DeliveryResult.Correct, SmokeTestContext.Find<OrderDelivery>().Deliver(tray, sad));

                // Bekleyen sınırı 2: üzgün müşteri sayılmadığı için yeni müşteri gelir.
                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count, "Üzgün müşteri bekleyen sınırına sayıldı.");
                yield return SmokeScreenshots.Capture("uzgun_musteri_" + language);

                float left = (float)Field(sad, "noCakeTimeLeft").GetValue(sad);
                Assert.That(left, Is.InRange(settings.noCakeWaitSeconds * 0.5f, settings.noCakeWaitSeconds));
                SetField(sad, "noCakeTimeLeft", 0f);
                yield return SmokeTestContext.Until(() => sad == null || sad.State == CustomerState.LeavingWithoutCake, "Üzgün müşteri gitmedi.");
                Assert.AreEqual(TableState.Empty, table.State, "Masa temiz boşalmadı.");
                Assert.AreEqual(0, round.CurrentStreak, "Kombo sıfırlanmadı.");
                Assert.AreEqual(0, round.Misses, "Can gitti.");
                Assert.AreEqual(gold, EconomyManager.Instance.Get(CurrencyType.Gold));
                Assert.AreEqual(tray, Counter.CurrentTray, "Tezgâhtaki tepsi kayboldu.");
                Assert.IsNotNull(tray.Drink, "Hazır içecek kayboldu.");
                Assert.IsTrue(CanGrabTray(tray), "Tepsi kilitli kaldı.");
                yield return SmokeScreenshots.Capture("uzgun_gidis_" + language);

                results.Clear();
                FinishRoundByTime();
                yield return SmokeTestContext.Until(() => results.Count == 1, "Round bitmedi.");
                Assert.AreEqual(0, results[0].misses, "Pastasız giden, sıkılıp gidenlere sayıldı.");
                Assert.AreEqual(1, results[0].customersWithoutCake);
                Assert.AreEqual(RoundEndReason.TimeUp, results[0].endReason);
                yield return SmokeTestContext.Shutdown();
            }
        }

        // Ayarlar: "can gitsin" açıkken can ve kombo gider ama sıkılıp gidenlere sayılmaz; "kombo sıfırlansın" kapalıyken kombo kalır.
        private static IEnumerator SalonMissingCakePenaltySettings()
        {
            List<RoundResult> results = ListenRoundEnded();
            yield return OpenDoorSalon(3);
            var round = SmokeTestContext.Find<RoundManager>();
            var settings = SmokeTestContext.Ref<SalonSettings>(Spawner, "settings");
            bool combo = settings.noCakeResetsCombo;
            bool life = settings.noCakeCostsLife;
            _cleanup += () =>
            {
                settings.noCakeResetsCombo = combo;
                settings.noCakeCostsLife = life;
            };

            ProductData cake = SmokeTestContext.Recipe(0).product;
            foreach (bool costsLife in new[] { false, true })
            {
                settings.noCakeResetsCombo = false;
                settings.noCakeCostsLife = costsLife;
                GameEvents.RaiseCustomerServed(new CustomerInfo(4200, null, -1), 10, 0);
                SetStock(cake.id, 10);
                if (WaitingCustomers().Count == 0)
                {
                    yield return SpawnCustomer();
                }

                yield return SmokeTestContext.Until(() => SeatedCustomers().Any(), "Müşteri oturmadı.");
                Customer sad = SeatedCustomers().First();
                GiveOrder(sad, cake);
                SetStock(cake.id, 0);
                yield return SmokeTestContext.Until(() => sad.State == CustomerState.WaitingWithoutCake, "Müşteri üzülmedi.");
                SetField(sad, "noCakeTimeLeft", 0f);
                yield return SmokeTestContext.Until(() => sad == null || sad.State == CustomerState.LeavingWithoutCake, "Müşteri gitmedi.");
                Assert.AreEqual(costsLife ? 0 : 1, round.CurrentStreak);
                Assert.AreEqual(costsLife ? 1 : 0, round.Misses);
            }

            FinishRoundByTime();
            yield return SmokeTestContext.Until(() => results.Count == 1, "Round bitmedi.");
            Assert.AreEqual(0, results[0].misses);
            Assert.AreEqual(2, results[0].customersWithoutCake);
        }

        // Eldeki ve tepsideki dilim var sayılır; dilim çöpe gidince müşteri üzülür.
        private static IEnumerator SalonSliceInHandOrTrayCounts()
        {
            yield return OpenDoorSalon(3);
            yield return SmokeTestContext.Until(() => SeatedCustomers().Any(), "Müşteri oturmadı.");
            Customer customer = SeatedCustomers().Single();
            ProductData cake = SmokeTestContext.Recipe(0).product;
            GiveOrder(customer, cake);
            SetField(customer, "patienceLeft", 1000f);
            SetStock(cake.id, 1);
            SmokeTestContext.Find<TrayStack>().TryPlaceTray(Counter, out Tray tray);
            Assert.IsTrue(SmokeTestContext.Find<PlateStack>().TryPlacePlate(tray));
            yield return Frames(20);

            PointerEventData drag = BeginDrag(ShelfSlotOf(cake).transform.position);
            Assert.IsNotNull(drag, "Son dilim tutulamadı.");
            SetStock(cake.id, 0);
            yield return Frames(5);
            Assert.AreEqual(CustomerState.Seated, customer.State, "Dilim eldeyken müşteri üzüldü.");
            SetStock(cake.id, 1);
            yield return EndDrag(drag, Counter.CurrentTray.SnapPoint);
            yield return Frames(5);
            Assert.AreEqual(0, Game.Stock.Get(cake.id));
            Assert.AreEqual(CustomerState.Seated, customer.State, "Dilim tepsideyken müşteri üzüldü.");

            Counter.CurrentTray.Clear();
            yield return SmokeTestContext.Until(() => customer.State == CustomerState.WaitingWithoutCake, "Dilim çöpe gidince müşteri üzülmedi.");
        }

        // Bütün pastalar bitince kapı kapanır, kapıdakiler cezasız gider; tepsideki dilimle karşılanan müşteri beklenir.
        // Sonra round "pastalar bitti" ile kapanır; içeride kalan üzgün müşteri kombo sıfırlamaz. Yıldızsız round sayılmaz.
        private static IEnumerator SalonSoldOutClosesRound()
        {
            List<RoundResult> results = ListenRoundEnded();
            yield return OpenDoorSalon(3);
            var round = SmokeTestContext.Find<RoundManager>();
            yield return FillTablesAndQueue(2);
            foreach (Customer waiting in WaitingCustomers())
            {
                SetField(waiting, "patienceLeft", 1000f);
            }

            ProductData cake = SmokeTestContext.Recipe(0).product;
            ProductData missing = SmokeTestContext.Recipe(1).product;
            List<Customer> seated = SeatedCustomers().ToList();
            Customer lucky = seated[0];
            GiveOrder(lucky, cake);
            GiveOrder(seated[1], missing);
            GiveOrder(seated[2], missing);
            GameEvents.RaiseCustomerServed(new CustomerInfo(4300, null, -1), 100, 0);

            SmokeTestContext.Find<TrayStack>().TryPlaceTray(Counter, out Tray tray);
            Assert.IsTrue(SmokeTestContext.Find<PlateStack>().TryPlacePlate(tray));
            Assert.IsTrue(ShelfSlotOf(cake).TryPlaceOn(tray));
            Assert.IsTrue(ShelfSlotOf(lucky.Order.Drink).TryPlaceOn(tray));
            List<Customer> door = DoorCustomers();
            Assert.AreEqual(2, door.Count);
            SetStock(cake.id, 0);
            SetStock(missing.id, 0);
            yield return SmokeTestContext.Until(() => Spawner.IsClosing, "Kapı kapanmadı.");
            Assert.IsTrue(door.All(c => c.State == CustomerState.LeavingWithoutCake), "Kapıdakiler gitmedi.");
            Assert.AreEqual(CustomerState.Seated, lucky.State);
            Assert.AreEqual(CustomerState.WaitingWithoutCake, seated[1].State);

            // Biri kapı kapandıktan sonra gider: ceza yok. Yeni müşteri gelmez, round açık kalır.
            SetField(seated[1], "noCakeTimeLeft", 0f);
            int count = Object.FindObjectsOfType<Customer>().Length;
            yield return SpawnCustomer();
            Assert.LessOrEqual(Object.FindObjectsOfType<Customer>().Length, count, "Kapı kapalıyken müşteri geldi.");
            Time.timeScale = 4f;
            yield return SmokeTestContext.Until(() => door.All(c => c == null), "Kapıdakiler çıkmadı.");
            Time.timeScale = 1f;
            Assert.IsTrue(round.IsRunning, "Karşılanabilecek sipariş varken round kapandı.");
            Assert.AreEqual(1, round.CurrentStreak, "Kapı kapandıktan sonra kombo sıfırlandı.");
            Assert.AreEqual(0, round.Misses, "Kapıdakiler can götürdü.");

            SetField(seated[2], "noCakeTimeLeft", 1000f);
            Assert.AreEqual(DeliveryResult.Correct, SmokeTestContext.Find<OrderDelivery>().Deliver(tray, lucky));
            yield return SmokeTestContext.Until(() => results.Count == 1, "Round kapanmadı.");
            RoundResult result = results[0];
            Assert.AreEqual(RoundEndReason.SoldOut, result.endReason);
            Assert.IsTrue(result.completed);
            Assert.AreEqual(2, result.highestCombo);
            Assert.AreEqual(0, result.misses);
            Assert.AreEqual(2, result.customersWithoutCake);
            Assert.GreaterOrEqual(result.stars, 1);
            Assert.AreEqual(1, Game.Progress.CompletedRounds, "Yıldızlı kapanan round sayılmadı.");
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(Game.Localization.Get("round_end.title_sold_out"), PanelText(panel, "title"));
            Assert.AreEqual(Game.Localization.Get("round_end.no_cake_many", 2), PanelText(panel, "noCakeText"));
            Assert.IsFalse(SmokeTestContext.Ref<Button>(panel, "playAgainButton").gameObject.activeInHierarchy);

            // Pasta yokken round yine de başlatılırsa müşteri gelmez, mutfağa yönlendirilir.
            round.StartRound();
            yield return Frames(3);
            Assert.IsTrue(SmokeTestContext.Find<NoStockPanel>().IsOpen);
            Assert.AreEqual(1, results.Count);

            // Yıldız alınmadan pastalar biterse round sayılmaz.
            yield return SmokeTestContext.Shutdown();
            yield return OpenDoorSalon(3);
            int completedBefore = Game.Progress.CompletedRounds;
            SetStock(cake.id, 0);
            SetStock(missing.id, 0);
            yield return SmokeTestContext.Until(() => results.Count == 2, "Round kapanmadı.");
            Assert.AreEqual(RoundEndReason.SoldOut, results[1].endReason);
            Assert.AreEqual(0, results[1].stars);
            Assert.AreEqual(1, results[1].customersWithoutCake);
            Assert.AreEqual(completedBefore, Game.Progress.CompletedRounds, "Yıldızsız kapanan round sayıldı.");
        }

        // Hiç pasta yokken round başlamaz: tek seçenek mutfaktır; altını sıfır oyuncu orada pasta pişirebilir.
        private static IEnumerator SalonNoCakeGoesToKitchen()
        {
            yield return SmokeTestContext.Boot();
            foreach (RecipeData recipe in Game.Config.kitchen.recipes)
            {
                SetStock(recipe.product.id, 0);
            }

            EconomyManager.Instance.Set(CurrencyType.Gold, 0);
            SmokeTestContext.Click(SmokeTestContext.Find<ShopScreen>(), "cashierButton");
            yield return SmokeTestContext.WaitForScene("Salon");
            var panel = SmokeTestContext.Find<NoStockPanel>();
            yield return SmokeTestContext.Until(() => panel.IsOpen, "Stok uyarısı açılmadı.");
            yield return Frames(5);
            Assert.IsNull(Object.FindObjectOfType<Customer>(), "Pasta yokken müşteri geldi.");
            Assert.IsTrue(SalonInput.IsLocked);
            Assert.IsFalse(SmokeTestContext.Ref<Button>(panel, "continueButton").gameObject.activeInHierarchy, "Yine de aç görünüyor.");
            var kitchenButton = (RectTransform)SmokeTestContext.Ref<Button>(panel, "goToKitchenButton").transform;
            Assert.AreEqual(0f, kitchenButton.anchoredPosition.x);
            yield return SmokeScreenshots.Capture("pasta_yok");

            SmokeTestContext.Click(panel, "goToKitchenButton");
            yield return SmokeTestContext.WaitForScene("Kitchen");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(Game.Ovens.StartBake(0, SmokeTestContext.Recipe(0).id), "Altını sıfır oyuncu pasta pişiremedi.");
        }

        private static void GiveOrder(Customer customer, ProductData cake) =>
            customer.GetType().GetProperty("Order").SetValue(customer, new CustomerOrder(cake, customer.Order.Drink));

        // ------------------------------------------------------------------ G41: bekleyen müşteri sınırı ve ek masa kazancı

        // Sınır normalde 2, son %20'de 3. Yiyen ve kızıp giden sayılmaz, kapıdaki sayılır. Tekrar oyna'da ilk müşteri hemen gelir.
        private static IEnumerator SalonWaitingLimitStopsArrivals()
        {
            foreach (int tableCount in new[] { 3, 6 })
            {
                yield return OpenDoorSalon(tableCount);
                var round = SmokeTestContext.Find<RoundManager>();
                float duration = SaveSystem.Instance.CurrentLevel.roundDurationSeconds;

                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count, "İkinci müşteri gelmeli.");
                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count, "Sınır dolunca (yürüyenler de sayılır) müşteri geldi.");

                yield return SmokeTestContext.Until(() => SeatedCustomers().Count() == 2, "Müşteriler oturmadı.");
                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count, "Sınır dolunca (oturanlar) müşteri geldi.");

                // Servis edilen yemek yerken sayılmaz.
                Customer eating = SeatedCustomers().First();
                eating.StartEating();
                SetField(eating, "eatTimeLeft", float.MaxValue);
                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count, "Yiyen müşteri sınıra sayıldı.");
                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count);

                // Son bölümün hemen öncesinde sınır 2, içinde 3. Üç masada üçüncü bekleyen kapıdadır.
                SetField(Spawner, "elapsed", duration * 0.79f);
                yield return SpawnCustomer();
                Assert.AreEqual(2, WaitingCustomers().Count, "Son %20'den önce sınır gevşedi.");
                SetField(Spawner, "elapsed", duration * 0.81f);
                yield return SpawnCustomer();
                Assert.AreEqual(3, WaitingCustomers().Count, "Son %20'de üçüncü müşteri gelmedi.");
                Assert.AreEqual(tableCount == 3 ? 1 : 0, DoorCustomers().Count);
                yield return SpawnCustomer();
                Assert.AreEqual(3, WaitingCustomers().Count, "Son %20'de sınır aşıldı.");

                // Sabrı biten hemen sayımdan düşer.
                yield return SmokeTestContext.Until(() => SeatedCustomers().Count() >= 2, "Müşteriler oturmadı.");
                Customer angry = SeatedCustomers().First();
                SetField(angry, "patienceLeft", 0f);
                yield return SmokeTestContext.Until(() => angry.State == CustomerState.LeavingAngry, "Müşteri gitmedi.");
                Assert.AreEqual(2, WaitingCustomers().Count);
                yield return SpawnCustomer();
                Assert.AreEqual(3, WaitingCustomers().Count, "Kızıp giden müşteri sınıra sayıldı.");

                // Eski round'un müşterileri yeni round'un ilk müşterisini engellemez.
                FinishRoundByTime();
                yield return SmokeTestContext.Until(() => !round.IsRunning, "Round bitmedi.");
                List<Customer> old = Object.FindObjectsOfType<Customer>().ToList();
                SmokeTestContext.Click(SmokeTestContext.Find<RoundEndPanel>(), "playAgainButton");
                yield return Frames(3);
                Assert.IsTrue(old.All(c => c == null), "Eski müşteriler silinmedi.");
                Assert.AreEqual(1, WaitingCustomers().Count, "Tekrar oyna'da ilk müşteri hemen gelmedi.");
                yield return SmokeTestContext.Shutdown();
            }
        }

        // Her ek masa satışı menü fiyatının %10'u kadar artırır, kesir yukarı yuvarlanır. Bahşiş menü fiyatından kalır.
        private static IEnumerator SalonExtraTableRaisesSale()
        {
            ProductData chocolate = null;
            ProductData lemonade = null;
            ProductData tea = null;
            var served = new List<Vector2Int>();
            Action<CustomerInfo, int, int> onServed = (_, payment, tip) => served.Add(new Vector2Int(payment, tip));
            GameEvents.CustomerServed += onServed;
            _cleanup += () => GameEvents.CustomerServed -= onServed;

            // x: ödeme, y: bahşiş. Sırayla 12 + 6 = 18 altınlık ve yalnızca içecek, 5 altınlık sipariş.
            var expected = new Dictionary<int, Vector2Int[]>
            {
                { 3, new[] { new Vector2Int(18, 5), new Vector2Int(5, 2) } },
                { 4, new[] { new Vector2Int(20, 5), new Vector2Int(6, 2) } },
                { 5, new[] { new Vector2Int(22, 5), new Vector2Int(6, 2) } },
                { 6, new[] { new Vector2Int(24, 5), new Vector2Int(7, 2) } }
            };
            foreach (int tableCount in expected.Keys)
            {
                yield return OpenDoorSalon(tableCount);
                List<ProductData> menu = SaveSystem.Instance.CurrentLevel.menu;
                chocolate = menu.First(p => p.id == "cake_chocolate");
                lemonade = menu.First(p => p.id == "drink_lemonade");
                tea = menu.First(p => p.id == "drink_tea");
                served.Clear();
                int gold = EconomyManager.Instance.Get(CurrencyType.Gold);
                yield return DeliverOrder(new CustomerOrder(chocolate, lemonade));
                yield return DeliverOrder(new CustomerOrder(null, tea));
                CollectionAssert.AreEqual(expected[tableCount], served, $"{tableCount} masada ödeme yanlış.");
                Assert.AreEqual(gold + served.Sum(s => s.x + s.y), EconomyManager.Instance.Get(CurrencyType.Gold));

                if (tableCount == 3)
                {
                    // Round sonunda alınan masa, Tekrar oyna ile gelen round'da kazancı artırır.
                    SaveSystem.Instance.SetUpgradeLevel(UpgradeIds.ExtraTable, 1);
                    FinishRoundByTime();
                    var panel = SmokeTestContext.Find<RoundEndPanel>();
                    yield return SmokeTestContext.Until(() => panel.IsOpen, "Round bitmedi.");
                    SmokeTestContext.Click(panel, "playAgainButton");
                    yield return Frames(3);
                    HoldSpawns();
                    served.Clear();
                    yield return DeliverOrder(new CustomerOrder(chocolate, lemonade));
                    Assert.AreEqual(expected[4][0], served.Single(), "Yeni masa sonraki round'da kazancı artırmadı.");
                }

                yield return SmokeTestContext.Shutdown();
            }
        }

        // Ek Masa kartındaki yüzde SalonSettings'ten gelir; açıklama iki dilde de kutusuna sığar.
        private static IEnumerator UpgradeCardShowsSalePercent()
        {
            yield return OpenKitchen();
            var panel = SmokeTestContext.Ref<UpgradesPanel>(Screen, "upgradesPanel");
            panel.Open(UpgradeIds.ExtraTable);
            yield return null;
            UpgradeCard table = panel.GetComponentsInChildren<UpgradeCard>(true).Single(c => c.Data.id == UpgradeIds.ExtraTable);
            var settings = SmokeTestContext.Ref<SalonSettings>(table, "salonSettings");
            int original = settings.extraTablePaymentPercent;
            _cleanup += () => settings.extraTablePaymentPercent = original;
            string language = Game.Localization.CurrentLanguage;
            foreach (int percent in new[] { original, 125 })
            {
                settings.extraTablePaymentPercent = percent;
                table.Bind(table.Data);
                foreach (string code in new[] { "tr", "en" })
                {
                    Game.Localization.SetLanguage(code);
                    yield return Frames(2);
                    TMP_Text text = SmokeTestContext.Ref<LocalizedText>(table, "descriptionText").GetComponent<TMP_Text>();
                    text.ForceMeshUpdate();
                    StringAssert.Contains(code == "tr" ? $"%{percent} " : $" {percent}% ", text.text);
                    Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height, $"{code}: açıklama taşıyor: {text.text}");
                    Assert.IsFalse(text.isTextOverflowing, $"{code}: açıklama taşıyor: {text.text}");

                    if (percent == original)
                    {
                        yield return SmokeScreenshots.Capture("ek_masa_karti_" + code);
                    }
                }
            }

            Game.Localization.SetLanguage(language);
        }

        // ------------------------------------------------------------------ Geliştirme kartları ve Pasta Dolabı görünümü

        // Dört kartta simge var, ad ve açıklama iki dilde kutusuna sığar; simgesi olmayan geliştirmede kutu çizilmez.
        private static IEnumerator UpgradeCardsShowIconsAndFit()
        {
            yield return OpenKitchen();
            var panel = SmokeTestContext.Ref<UpgradesPanel>(Screen, "upgradesPanel");
            panel.Open();
            yield return null;
            UpgradeCard[] cards = panel.GetComponentsInChildren<UpgradeCard>(true);
            Assert.AreEqual(4, cards.Length);
            foreach (UpgradeCard card in cards)
            {
                var icon = SmokeTestContext.Ref<Image>(card, "icon");
                Assert.IsNotNull(card.Data.icon, card.Data.id + ": simge atanmamış.");
                Assert.AreSame(card.Data.icon, icon.sprite, card.Data.id);
                Assert.IsTrue(icon.isActiveAndEnabled, card.Data.id + ": simge görünmüyor.");
            }

            string language = Game.Localization.CurrentLanguage;
            foreach (string code in new[] { "tr", "en" })
            {
                Game.Localization.SetLanguage(code);
                yield return Frames(2);
                foreach (UpgradeCard card in cards)
                {
                    foreach (string field in new[] { "nameText", "descriptionText" })
                    {
                        // Uzun ad küçülerek sığar; bu yüzden istenen değil, çizilen boyuta bakılır.
                        TMP_Text text = SmokeTestContext.Ref<LocalizedText>(card, field).GetComponent<TMP_Text>();
                        text.ForceMeshUpdate();
                        Vector2 box = text.rectTransform.rect.size;
                        Vector2 drawn = text.GetRenderedValues(false);
                        Assert.LessOrEqual(drawn.x, box.x + 0.5f, $"{code}: taşıyor: {text.text}");
                        Assert.LessOrEqual(drawn.y, box.y, $"{code}: taşıyor: {text.text}");
                        Assert.IsFalse(text.isTextOverflowing, $"{code}: taşıyor: {text.text}");
                    }

                    TMP_Text description = SmokeTestContext.Ref<LocalizedText>(card, "descriptionText").GetComponent<TMP_Text>();
                    Assert.LessOrEqual(description.preferredHeight, description.rectTransform.rect.height,
                        $"{code}: açıklama taşıyor: {description.text}");
                }

                yield return SmokeScreenshots.Capture("gelistirmeler_" + code);
            }

            Game.Localization.SetLanguage(language);

            // Asset değişmesin diye kopyayla denenir.
            UpgradeCard first = cards[0];
            UpgradeData original = first.Data;
            UpgradeData iconless = Object.Instantiate(original);
            _cleanup += () => Object.Destroy(iconless);
            iconless.icon = null;
            var image = SmokeTestContext.Ref<Image>(first, "icon");
            first.Bind(iconless);
            Assert.IsFalse(image.enabled, "Simgesiz kartta kutu çiziliyor.");
            first.Bind(original);
            Assert.IsTrue(image.enabled);
        }

        // Fırın şeridi üst barın hiçbir öğesine, aşçıya ve kornişe değmez (16:9, 20:9, çentik; tek ve çok fırın; iki dil).
        private static IEnumerator CabinetStripClearOfTopBar()
        {
            yield return OpenKitchen();
            EconomyManager.Instance.Add(CurrencyType.Gold, 98765);
            SaveSystem.Instance.SetUpgradeLevel(UpgradeIds.ExtraOven, 2);
            yield return null;
            Assert.AreEqual(3, Game.Ovens.Count);
            RecipeData recipe = SmokeTestContext.Recipe(0);
            yield return BakeReady(recipe);
            yield return AssertStripClear("1_hazir");

            Assert.IsTrue(Game.Ovens.StartBake(1, recipe.id));
            yield return FinishBaking(recipe);
            Assert.IsTrue(Game.Ovens.StartBake(2, recipe.id));
            yield return null;
            Assert.AreEqual(2, Game.Ovens.ReadyCount);
            yield return AssertStripClear("2_hazir_1_pisiyor");

            // "Çıkar"ın ortasında üstünü örten bir şey yok.
            CabinetOvenStrip strip = SmokeTestContext.Ref<CabinetOvenStrip>(SmokeTestContext.Find<CakeCabinetPanel>(), "ovenStrip");
            var collect = SmokeTestContext.Ref<Button>(strip, "collectButton");
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(SmokeTestContext.PointerAt(collect), hits);
            Assert.IsNotEmpty(hits);
            Assert.AreSame(collect.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject));
        }

        private static IEnumerator AssertStripClear(string state)
        {
            var cabinet = SmokeTestContext.Find<CakeCabinetPanel>();
            CabinetOvenStrip strip = SmokeTestContext.Ref<CabinetOvenStrip>(cabinet, "ovenStrip");
            GameObject box = SmokeTestContext.Ref<GameObject>(strip, "visual");
            Transform content = strip.transform.parent;
            string language = Game.Localization.CurrentLanguage;
            foreach (string code in new[] { "tr", "en" })
            {
                Game.Localization.SetLanguage(code);
                foreach ((int width, float notch) in new[] { (1920, 0f), (2400, 0f), (2400, 100f) })
                {
                    yield return WithScreen(width, 1080, notch, () =>
                    {
                        string where = $"{state} {code} {width} çentik {notch}";
                        Assert.IsTrue(box.activeInHierarchy, where);
                        Rect stripRect = WorldRect(box.transform);
                        Transform[] items = TutorialScreenQuery.FindTopBarItems(cabinet.transform);
                        Assert.GreaterOrEqual(items.Length, 4, where);
                        foreach (Transform item in items.Concat(new[] { content.Find("Chef"), content.Find("Cornice") }))
                        {
                            Assert.IsFalse(stripRect.Overlaps(WorldRect(item)), $"{where}: şerit '{item.name}' ile çakışıyor.");
                        }

                        foreach (TMP_Text text in strip.GetComponentsInChildren<TMP_Text>())
                        {
                            text.ForceMeshUpdate();
                            Assert.LessOrEqual(text.textBounds.size.x, text.rectTransform.rect.width, $"{where}: taşıyor: {text.text}");
                        }
                    });
                }

                yield return SmokeScreenshots.Capture($"dolap_{state}_{code}");
            }

            Game.Localization.SetLanguage(language);
        }

        // Overlay Canvas'ları verilen boyuttaki bir kameraya bağlar, yerleşim oturunca denetler, sonra geri alır.
        private static IEnumerator WithScreen(int width, int height, float leftNotch, Action check)
        {
            var texture = new RenderTexture(width, height, 24);
            var camera = new GameObject("SmokeLayoutCamera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.targetTexture = texture;
            Canvas[] canvases = Object.FindObjectsOfType<Canvas>(true)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            foreach (Canvas canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
            }

            if (leftNotch > 0f)
            {
                SafeArea.SimulateInsets(leftNotch, 0f);
            }

            try
            {
                yield return Frames(4);
                Canvas.ForceUpdateCanvases();
                check();
            }
            finally
            {
                SafeArea.StopSimulating();
                foreach (Canvas canvas in canvases)
                {
                    if (canvas != null)
                    {
                        canvas.worldCamera = null;
                        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    }
                }

                camera.targetTexture = null;
                Object.Destroy(camera.gameObject);
                texture.Release();
                Object.Destroy(texture);
            }

            yield return Frames(3);
        }

        private static Rect WorldRect(Transform target)
        {
            var corners = new Vector3[4];
            ((RectTransform)target).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        // ------------------------------------------------------------------ Round sonu ekranı (G42)

        // Sayma bitince ekrandaki toplam, round boyunca hesaba geçen altındır (başlangıç masaları ve tam geliştirme).
        private static IEnumerator SalonRoundEndTotalMatchesWallet()
        {
            foreach (int tableCount in new[] { 3, 6 })
            {
                yield return OpenDoorSalon(tableCount);
                List<RoundResult> results = ListenRoundEnded();
                int goldBefore = EconomyManager.Instance.Get(CurrencyType.Gold);
                List<ProductData> menu = SaveSystem.Instance.CurrentLevel.menu;
                var order = new CustomerOrder(menu.First(p => p.id == "cake_chocolate"), menu.First(p => p.id == "drink_lemonade"));
                for (int i = 0; i < 3; i++)
                {
                    yield return DeliverOrder(order);
                }

                FinishRoundByTime();
                yield return SmokeTestContext.Until(() => results.Count > 0, "Round bitmedi.");
                var panel = SmokeTestContext.Find<RoundEndPanel>();
                Assert.IsTrue(IsRevealing(panel), "Açılış animasyonu başlamadı.");
                yield return SmokeTestContext.Until(() => !IsRevealing(panel), "Açılış animasyonu bitmedi.");

                int earned = EconomyManager.Instance.Get(CurrencyType.Gold) - goldBefore;
                Assert.Greater(earned, 0);
                Assert.Greater(results[0].comboBonusEarned, 0, "Kombo kazancı da denenmeli.");
                Assert.AreEqual(earned.ToString(), GoldText(panel), $"{tableCount} masa: ekrandaki toplam hesaba geçenle aynı değil.");
                AssertRoundEndFinal(panel, results[0]);
                yield return SmokeTestContext.Shutdown();
            }
        }

        // Perdeye dokununca animasyon biter (açılıştaki dokunuş kilidinden sonra); önce rekor kırılan, sonra kırılmayan round.
        private static IEnumerator SalonRoundEndTapSkipsReveal()
        {
            yield return OpenDoorSalon(3);
            List<RoundResult> results = ListenRoundEnded();
            foreach (int servedCount in new[] { 2, 11, 5 })
            {
                yield return EndRoundWith(servedCount, results);
                yield return null; // ekran bir kez çizilmeden dokunuş hiçbir şeye denk gelmez
                var panel = SmokeTestContext.Find<RoundEndPanel>();
                Assert.IsTrue(IsRevealing(panel));
                Assert.AreNotEqual(results.Last().goldEarned.ToString(), GoldText(panel), "Animasyon başında toplam zaten son hâlinde.");

                Transform dim = SmokeTestContext.Ref<GameObject>(panel, "content").transform.Find("Dim");
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = new Vector2(UnityEngine.Screen.width * 0.02f, UnityEngine.Screen.height * 0.5f)
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Assert.IsNotEmpty(hits);
                Assert.AreSame(dim.gameObject, hits[0].gameObject, "Kartın dışında en üstte perde olmalı.");
                pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = hits[0];
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.IsTrue(IsRevealing(panel), "Açılıştaki dokunuş yok sayılmadı.");

                yield return WaitReal(GuardDuration(panel) + 0.05f);
                Assert.IsTrue(IsRevealing(panel));
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.IsFalse(IsRevealing(panel), "Dokunuş animasyonu atlamadı.");
                AssertRoundEndFinal(panel, results.Last());

                // Yarıda kesilen animasyon sonradan sayıları ya da yıldızları değiştirmez.
                yield return WaitReal(0.6f);
                AssertRoundEndFinal(panel, results.Last());
                yield return ReplayRound(panel);
            }

            Assert.IsFalse(results[0].hadPreviousRecord);
            Assert.IsTrue(results[1].hadPreviousRecord && results[1].isNewBestScore, "İkinci round rekor olmalı.");
            Assert.IsTrue(results[2].hadPreviousRecord && !results[2].isNewBestScore && !results[2].isNewBestStars);
        }

        private static IEnumerator SalonRoundEndReplayDuringReveal()
        {
            yield return OpenDoorSalon(3);
            List<RoundResult> results = ListenRoundEnded();
            yield return EndRoundWith(11, results);
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            int gold = EconomyManager.Instance.Get(CurrencyType.Gold);
            yield return WaitReal(0.5f);
            Assert.IsTrue(IsRevealing(panel));
            yield return ReplayRound(panel);
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(SmokeTestContext.Find<RoundManager>().IsRunning);
            Assert.AreEqual(gold, EconomyManager.Instance.Get(CurrencyType.Gold), "Tekrar oyna altını değiştirdi.");

            yield return EndRoundWith(1, results);
            Assert.AreEqual(2, results.Count);
            Assert.AreEqual("0", GoldText(panel));
            Assert.AreEqual("0", SmokeTestContext.Ref<TMP_Text>(panel, "tipsValue").text);
            Assert.AreEqual(ComboLabel(0), ComboText(panel));
            Assert.AreEqual(0, FilledStars(panel), "Önceki round'un yıldızları kaldı.");
            yield return SmokeTestContext.Until(() => !IsRevealing(panel), "Açılış animasyonu bitmedi.");
            AssertRoundEndFinal(panel, results[1]);
        }

        // Yayında reklamlar kapalıdır; sahte servis yalnızca bu testte takılır (GameManager test sonunda yok edilir).
        private static IEnumerator SalonRoundEndAdBonusDuringReveal()
        {
            yield return OpenDoorSalon(3);
            typeof(GameManager).GetProperty(nameof(GameManager.Ads)).SetValue(Game, new FakeAdsService(Game, 0.2f));
            List<RoundResult> results = ListenRoundEnded();
            int goldBefore = EconomyManager.Instance.Get(CurrencyType.Gold);
            yield return EndRoundWith(11, results);
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            int earned = results[0].goldEarned;
            yield return WaitReal(0.3f);
            Assert.IsTrue(IsRevealing(panel));

            var adButton = SmokeTestContext.Ref<Button>(panel, "adButton");
            SmokeTestContext.Click(panel, "adButton");
            adButton.onClick.Invoke(); // hızlı ikinci basış
            Assert.IsFalse(IsRevealing(panel));
            AssertRoundEndFinal(panel, results[0]);
            Assert.AreEqual(goldBefore + earned, EconomyManager.Instance.Get(CurrencyType.Gold), "Bonus reklam bitmeden eklendi.");
            Assert.IsFalse(SmokeTestContext.Ref<Button>(panel, "playAgainButton").IsInteractable());

            yield return SmokeTestContext.Until(() => GoldText(panel) == (earned * 2).ToString(), "2x toplam görünmedi.");
            Assert.IsFalse(adButton.IsInteractable());
            adButton.onClick.Invoke();
            yield return WaitReal(0.5f);
            Assert.AreEqual(goldBefore + earned * 2, EconomyManager.Instance.Get(CurrencyType.Gold), "Bonus bir kez eklenmeli.");
            Assert.AreEqual((earned * 2).ToString(), GoldText(panel));
            Assert.IsTrue(SmokeTestContext.Ref<Button>(panel, "playAgainButton").IsInteractable());
        }

        // Müşterisiz, yalnızca olaylarla kazanç: her servis 18 ödeme + 5 bahşiş; round süresi dolarak biter.
        private static IEnumerator EndRoundWith(int servedCount, List<RoundResult> results)
        {
            for (int i = 0; i < servedCount; i++)
            {
                GameEvents.RaiseCustomerServed(new CustomerInfo(5000 + i, null, -1), 18, 5);
            }

            int count = results.Count;
            FinishRoundByTime();
            yield return SmokeTestContext.Until(() => results.Count > count, "Round bitmedi.");
        }

        private static IEnumerator ReplayRound(RoundEndPanel panel)
        {
            SmokeTestContext.Click(panel, "playAgainButton");
            yield return Frames(3);
            HoldSpawns();
        }

        private static IEnumerator WaitReal(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private static bool IsRevealing(RoundEndPanel panel) => (bool)Field(panel, "revealing").GetValue(panel);

        private static string GoldText(RoundEndPanel panel) => SmokeTestContext.Ref<TMP_Text>(panel, "goldValue").text;

        private static string ComboText(RoundEndPanel panel) =>
            SmokeTestContext.Ref<LocalizedText>(panel, "comboValue").GetComponent<TMP_Text>().text;

        private static string ComboLabel(int combo) => combo > 0
            ? Game.Localization.Get("round_end.combo_value", combo)
            : Game.Localization.Get("round_end.combo_none");

        private static int FilledStars(RoundEndPanel panel)
        {
            var row = SmokeTestContext.Ref<StarRow>(panel, "starRow");
            Color filled = SmokeTestContext.Ref<RoundEndSettings>(panel, "settings").starFilledColor;
            return ((Image[])Field(row, "stars").GetValue(row)).Count(s => s.color == filled);
        }

        // Animasyon bittikten sonraki hâl: üç sayı, yıldızlar ve rekor rozeti ya da "En iyi" satırı.
        private static void AssertRoundEndFinal(RoundEndPanel panel, RoundResult result)
        {
            Assert.AreEqual(result.goldEarned.ToString(), GoldText(panel));
            Assert.AreEqual(result.tipsEarned.ToString(), SmokeTestContext.Ref<TMP_Text>(panel, "tipsValue").text);
            Assert.AreEqual(ComboLabel(result.highestCombo), ComboText(panel));
            Assert.AreEqual(result.stars, FilledStars(panel));

            bool record = result.hadPreviousRecord && (result.isNewBestScore || result.isNewBestStars);
            Assert.AreEqual(record, SmokeTestContext.Ref<RectTransform>(panel, "recordBadge").gameObject.activeSelf, "Rekor rozeti");
            Assert.AreEqual(result.hadPreviousRecord && !record,
                SmokeTestContext.Ref<GameObject>(panel, "bestScoreRow").activeSelf, "\"En iyi\" satırı");
            if (result.hadPreviousRecord && !record)
            {
                Assert.AreEqual(Game.Localization.Get("round_end.best_score", result.previousBestScore),
                    SmokeTestContext.Ref<LocalizedText>(panel, "bestScoreText").GetComponent<TMP_Text>().text);
            }
        }

        // Bekleyen (yürüyen, oturan, kapıdaki) müşteriler.
        private static List<Customer> WaitingCustomers() =>
            Object.FindObjectsOfType<Customer>().Where(c => c.State == CustomerState.WalkingIn || c.State == CustomerState.Seated ||
                                                            c.State == CustomerState.WaitingAtDoor).ToList();

        // Oturan (yoksa yeni gelen) bir müşteriye verilen siparişi OrderDelivery ile, sabrı yeşilken teslim eder.
        private static IEnumerator DeliverOrder(CustomerOrder order)
        {
            if (WaitingCustomers().Count == 0)
            {
                yield return SpawnCustomer();
            }

            yield return SmokeTestContext.Until(() => SeatedCustomers().Any(), "Müşteri oturmadı.");
            Customer customer = SeatedCustomers().First();
            customer.GetType().GetProperty("Order").SetValue(customer, order);
            SmokeTestContext.Find<TrayStack>().TryPlaceTray(Counter, out Tray tray);
            if (order.Cake != null)
            {
                Assert.IsTrue(SmokeTestContext.Find<PlateStack>().TryPlacePlate(tray));
                Assert.IsTrue(ShelfSlotOf(order.Cake).TryPlaceOn(tray));
            }

            Assert.IsTrue(ShelfSlotOf(order.Drink).TryPlaceOn(tray));
            Assert.IsTrue(customer.IsPatienceGreen);
            Assert.AreEqual(DeliveryResult.Correct, SmokeTestContext.Find<OrderDelivery>().Deliver(tray, customer));
            yield return null;
        }

        private static CustomerSpawner Spawner => SmokeTestContext.Find<CustomerSpawner>();

        private static List<Customer> DoorCustomers() =>
            Object.FindObjectsOfType<Customer>().Where(c => c.IsWaitingAtDoor).OrderBy(c => c.Id).ToList();

        // Salon'u istenen açık masa sayısıyla açar (başlangıç 3, gerisi Ek Masa geliştirmesi).
        private static IEnumerator OpenDoorSalon(int tableCount)
        {
            yield return SmokeTestContext.Boot();
            int extra = tableCount - SaveSystem.Instance.CurrentLevel.openTableCount;
            SaveSystem.Instance.SetUpgradeLevel(UpgradeIds.ExtraTable, extra);
            foreach (RecipeData recipe in Game.Config.kitchen.recipes)
            {
                SetStock(recipe.product.id, 10);
            }

            yield return OpenSalonFromShop();
            Assert.AreEqual(tableCount, SmokeTestContext.Find<TableManager>().Tables.Count(t => t.State != TableState.Locked));
        }

        // İlk müşteri gelir, sonraki müşteriler yalnızca SpawnCustomer ile gelir.
        private static IEnumerator OpenSalonFromShop()
        {
            SmokeTestContext.Click(SmokeTestContext.Find<ShopScreen>(), "cashierButton");
            yield return SmokeTestContext.WaitForScene("Salon");
            yield return SmokeTestContext.Until(() => Object.FindObjectOfType<Customer>() != null, "Müşteri gelmedi.");
            HoldSpawns();
        }

        // Kapı kuyruğunu dolu masalarla kurabilmek için bekleyen müşteri sınırını kapatır; test sonunda geri açar.
        private static void DisableWaitingLimit()
        {
            var settings = SmokeTestContext.Ref<SalonSettings>(Spawner, "settings");
            int limit = settings.waitingCustomerLimit;
            if (limit == 0)
            {
                return;
            }

            settings.waitingCustomerLimit = 0;
            _cleanup += () => settings.waitingCustomerLimit = limit;
        }

        // Bütün masaları doldurur, oturmalarını bekler, sonra kapıya verilen sayıda müşteri gönderir.
        private static IEnumerator FillTablesAndQueue(int waitingAttempts)
        {
            DisableWaitingLimit();
            var tables = SmokeTestContext.Find<TableManager>();
            while (tables.TryGetRandomFreeTable(out _))
            {
                yield return SpawnCustomer();
            }

            int open = tables.Tables.Count(t => t.State != TableState.Locked);
            yield return SmokeTestContext.Until(() => SeatedCustomers().Count() == open, "Müşteriler oturmadı.");
            for (int i = 0; i < waitingAttempts; i++)
            {
                yield return SpawnCustomer();
            }

            yield return SmokeTestContext.Until(DoorQueueSettled, "Kuyruk yerine oturmadı.");
        }

        private static bool DoorQueueSettled()
        {
            List<Customer> door = DoorCustomers();
            return door.All(c => (bool)Field(c, "atQueueSpot").GetValue(c)) && door.Count == Spawner.DoorQueueCount;
        }

        private static IEnumerator SpawnCustomer()
        {
            SetField(Spawner, "timeUntilNext", 0f);
            yield return null;
            HoldSpawns();
        }

        private static void HoldSpawns() => SetField(Spawner, "timeUntilNext", float.MaxValue);

        private static void FinishRoundByTime() =>
            typeof(RoundManager).GetProperty("RemainingSeconds").SetValue(SmokeTestContext.Find<RoundManager>(), 0f);

        private static void AddCompletedRounds(int count)
        {
            for (int i = 0; i < count; i++)
            {
                SaveSystem.Instance.AddCompletedRound();
            }
        }

        private static float PatienceOf(Customer customer) => (float)Field(customer, "patienceMax").GetValue(customer);

        private static Bounds DoorBar(Customer customer)
        {
            var bar = SmokeTestContext.Ref<PatienceBar>(customer, "patienceBar");
            Assert.IsTrue(bar.gameObject.activeInHierarchy, "Kapıda sabır barı görünmüyor.");
            return SmokeTestContext.Ref<SpriteRenderer>(bar, "background").bounds;
        }

        private static List<RoundResult> ListenRoundEnded()
        {
            var results = new List<RoundResult>();
            Action<RoundResult> onEnded = r => results.Add(r);
            GameEvents.RoundEnded += onEnded;
            _cleanup += () => GameEvents.RoundEnded -= onEnded;
            return results;
        }

        private static List<RaycastResult> RaycastAt(Vector3 world, out PointerEventData pointer)
        {
            Physics2D.SyncTransforms();
            pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                pointerId = -1,
                position = Camera.main.WorldToScreenPoint(world)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            return hits;
        }

        // Noktadaki en üst nesneye gerçek dokunuş.
        private static void Tap(Vector3 world)
        {
            List<RaycastResult> hits = RaycastAt(world, out PointerEventData pointer);
            Assert.Greater(hits.Count, 0, "Dokunulan yerde nesne yok.");
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
        }

        // Masanın ve oturan müşterinin dokunma alanı boyunca en üstte kapıdaki müşteri olmamalı.
        private static void AssertTopIsNotDoorCustomer(Table table)
        {
            const int steps = 8;
            foreach (Component owner in new Component[] { table, table.Occupant })
            {
                Bounds area = owner.GetComponentInChildren<Collider2D>().bounds;
                for (int i = 0; i <= steps * steps; i++)
                {
                    var point = new Vector3(
                        Mathf.Lerp(area.min.x, area.max.x, (i % steps + 0.5f) / steps),
                        Mathf.Lerp(area.min.y, area.max.y, (Mathf.Min(i / steps, steps - 1) + 0.5f) / steps));
                    List<RaycastResult> hits = RaycastAt(point, out _);
                    Customer top = hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Customer>() : null;
                    Assert.IsFalse(top != null && top.IsWaitingAtDoor, $"{table.Index} numaralı masanın dokunma alanını kapıdaki kapatıyor.");
                }
            }
        }

        private static FieldInfo Field(object owner, string name)
        {
            FieldInfo field = owner.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"{owner.GetType().Name}.{name} alanı yok.");
            return field;
        }

        private static void SetField(object owner, string name, object value) => Field(owner, name).SetValue(owner, value);

        // ------------------------------------------------------------------ Rehber yardımcıları

        private static ScreenTutorial Tutorial => SmokeTestContext.Find<SalonTutorial>().GetComponent<ScreenTutorial>();

        private static PrepCounter Counter => SmokeTestContext.Find<PrepCounter>();

        private static string CurrentStepKey => Tutorial.IsOpen ? Tutorial.Overlay.CurrentStep.key : null;

        private static IEnumerable<Customer> SeatedCustomers() =>
            Object.FindObjectsOfType<Customer>().Where(c => c.State == CustomerState.Seated).OrderBy(c => c.Id);

        private static IEnumerator OpenSalonWithStock(int slices)
        {
            Assert.IsTrue(TutorialProgress.TestStore.Remove(TutorialIds.Salon));
            yield return SmokeTestContext.Boot();
            foreach (RecipeData recipe in Game.Config.kitchen.recipes)
            {
                SetStock(recipe.product.id, slices);
            }

            SmokeTestContext.Click(SmokeTestContext.Find<ShopScreen>(), "cashierButton");
            yield return SmokeTestContext.WaitForScene("Salon");
        }

        private static IEnumerator OpenSalonTutorial(int slices)
        {
            yield return OpenSalonWithStock(slices);
            yield return UntilTutorialOpens();
            Assert.AreEqual(TrayKey, CurrentStepKey);
        }

        private static IEnumerator UntilTutorialOpens()
        {
            if (!Tutorial.IsOpen)
            {
                Time.timeScale = 4f;
            }

            yield return SmokeTestContext.Until(() => Tutorial.IsOpen, "Salon rehberi açılmadı.", 40f);
            Assert.AreEqual(0f, Time.timeScale, "Rehber açılınca zaman durmadı.");
            yield return Frames(2);
        }

        private static IEnumerator UntilStep(string key)
        {
            yield return SmokeTestContext.Until(() => CurrentStepKey == key, "Rehber adımı gelmedi: " + key);

            // Çöpten dönen tepsi yerine otursun.
            yield return SmokeTestContext.Until(() =>
            {
                Tray tray = Counter.CurrentTray;
                return tray == null || (tray.transform.position - tray.HomeSlot.position).sqrMagnitude <= Mathf.Epsilon;
            }, "Tepsi tezgâhtaki yerine dönmedi.");
            yield return null;
        }

        private static IEnumerator PrepareTrayAndPlate()
        {
            if (Counter.CurrentTray == null)
            {
                yield return DragTo(SmokeTestContext.Find<TrayStack>().transform.position, Counter.SnapPoint);
                yield return UntilStep(PlateKey);
            }

            yield return DragTo(SmokeTestContext.Find<PlateStack>().transform.position, Counter.CurrentTray.SnapPoint);
            yield return UntilStep(CakeKey);
        }

        private static IEnumerator PrepareOrder(Customer customer)
        {
            yield return PrepareTrayAndPlate();
            yield return DragTo(ShelfSlotOf(customer.Order.Cake).transform.position, Counter.CurrentTray.SnapPoint);
            yield return UntilStep(DrinkKey);
            yield return DragTo(ShelfSlotOf(customer.Order.Drink).transform.position, Counter.CurrentTray.SnapPoint);
            yield return UntilStep(DeliverKey);
        }

        private static ShelfSlot ShelfSlotOf(ProductData product)
        {
            ProductShelf shelf = Object.FindObjectsOfType<ProductShelf>().First(s => s.Category == product.category);
            Assert.IsTrue(shelf.TryShowProduct(product, out ShelfSlot slot), product.id + " rafta yok.");
            return slot;
        }

        // Rehberden sonra hiçbir iz kalmaz: zaman, girdi kilidi, karartma.
        private static void AssertTutorialGone()
        {
            Assert.IsFalse(Tutorial.IsOpen);
            Assert.AreEqual(1f, Time.timeScale, "Rehber kapanınca timeScale 1'e dönmedi.");
            Assert.IsFalse(SalonInput.IsLocked, "Rehber kapanınca girdi kilitli kaldı.");
            Assert.IsFalse(SmokeTestContext.Ref<GameObject>(Tutorial.Overlay, "content").activeInHierarchy, "Karartma ekranda kaldı.");
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        // Noktadaki en üst nesneyi sürüklemeye başlar; sürükleme başlamazsa null.
        private static PointerEventData BeginDrag(Vector3 world)
        {
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                pointerId = -1,
                position = Camera.main.WorldToScreenPoint(world)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            if (hits.Count == 0)
            {
                return null;
            }

            pointer.pointerCurrentRaycast = hits[0];
            pointer.pointerPressRaycast = hits[0];
            pointer.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
            if (pointer.pointerDrag == null)
            {
                return null;
            }

            ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.beginDragHandler);
            return DragItem.IsAnyDragActive ? pointer : null;
        }

        private static void MoveDrag(PointerEventData pointer, Vector3 world)
        {
            pointer.position = Camera.main.WorldToScreenPoint(world);
            ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.dragHandler);
        }

        private static IEnumerator EndDrag(PointerEventData pointer, Vector3 world)
        {
            MoveDrag(pointer, world);
            yield return null;
            ExecuteEvents.Execute(pointer.pointerDrag, pointer, ExecuteEvents.endDragHandler);
            yield return null;
        }

        private static IEnumerator DragTo(Vector3 from, Vector3 to)
        {
            PointerEventData pointer = BeginDrag(from);
            Assert.IsNotNull(pointer, $"Sürükleme başlamadı ({CurrentStepKey}).");
            yield return EndDrag(pointer, to);
        }

        private static bool CanGrabTray(Tray tray)
        {
            bool grabbed = BeginDrag(tray.HomeSlot.position) != null;
            DragItem.CancelActiveDrag();
            return grabbed;
        }

        private static Dictionary<string, int> ReadTutorialPrefs()
        {
            var values = new Dictionary<string, int>();
            foreach (string id in TutorialIds.All)
            {
                values[id] = PlayerPrefs.GetInt("cutiepie.tutorial." + id, 0);
            }

            return values;
        }

        // ------------------------------------------------------------------ 6: kapat-aç

        private static IEnumerator RestartKeepsReadyBatch()
        {
            yield return OpenKitchen();
            RecipeData recipe = SmokeTestContext.Recipe(1);
            yield return BakeReady(recipe);
            SetStock(recipe.product.id, 5);
            Assert.IsTrue(SaveSystem.Instance.Save());

            yield return SmokeTestContext.Shutdown();
            yield return SmokeTestContext.Boot();

            Assert.AreEqual(SaveLoadState.LoadedFromFile, SaveSystem.Instance.LoadState);
            Assert.AreEqual(OvenState.Ready, Game.Ovens.GetState(0));
            Assert.AreEqual(recipe.id, Game.Ovens.GetRecipeId(0));
            Assert.AreEqual(1, Game.Ovens.ReadyCount);
            Assert.AreEqual(5, Game.Stock.Get(recipe.product.id));
            Assert.IsTrue(Pill(SmokeTestContext.Find<OvenReadyBadge>()).activeInHierarchy);
        }

        // ------------------------------------------------------------------ 7: salon

        private static IEnumerator SalonRoundAndMisses()
        {
            var changes = new List<Vector2Int>();
            yield return OpenSalon(changes);
            var round = SmokeTestContext.Find<RoundManager>();

            Assert.IsTrue(round.IsRunning);
            Assert.Greater(round.MaxMisses, 0);
            CollectionAssert.AreEqual(new[] { new Vector2Int(0, round.MaxMisses) }, changes);

            // Gerçek müşteri gelir, oturur ve sabrı biter; süre hızlandırılır.
            Time.timeScale = 10f;
            yield return SmokeTestContext.Until(() => round.Misses >= 1, "Müşteri sabrı bitip kaçırma olmadı.", 40f);
            Time.timeScale = 1f;
            Assert.AreEqual(new Vector2Int(1, round.MaxMisses), changes[1]);
            yield return SmokeScreenshots.Capture("salon");
        }

        private static IEnumerator SalonRoundEnd()
        {
            var changes = new List<Vector2Int>();
            yield return OpenSalon(changes);
            var round = SmokeTestContext.Find<RoundManager>();
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            Assert.IsFalse(panel.IsOpen);

            var results = new List<RoundResult>();
            Action<RoundResult> onEnded = r => results.Add(r);
            GameEvents.RoundEnded += onEnded;
            _cleanup += () => GameEvents.RoundEnded -= onEnded;

            int max = round.MaxMisses;
            for (int i = 0; i < max; i++)
            {
                Assert.IsTrue(round.IsRunning);
                GameEvents.RaiseCustomerLeftAngry(new CustomerInfo(1000 + i, null, -1));
            }

            Assert.IsFalse(round.IsRunning);
            Assert.AreEqual(new Vector2Int(max, max), changes.Last());
            Assert.AreEqual(1, results.Count);
            Assert.IsFalse(results[0].completed);
            Assert.AreEqual(max, results[0].misses);
            Assert.IsTrue(panel.IsOpen);
            yield return null;
            yield return SmokeScreenshots.Capture("round_sonu");

            SmokeTestContext.Click(panel, "shopButton");
            yield return SmokeTestContext.WaitForScene("Shop");
        }

        // Reklamlar kapalıyken (ilk sürüm) round sonunda kazanç olsa da 2x reklam butonu görünmez.
        private static IEnumerator SalonRoundEndNoAdButton()
        {
            var changes = new List<Vector2Int>();
            yield return OpenSalon(changes);
            var round = SmokeTestContext.Find<RoundManager>();
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            var adButton = SmokeTestContext.Ref<Button>(panel, "adButton");

            Assert.IsFalse(Game.Config.adsEnabled, "Test, reklamların kapalı olduğu ayarla çalışır.");
            Assert.IsFalse(Game.Ads.IsEnabled);
            Assert.IsFalse(Game.Ads.IsRewardedReady);

            // Round gerçek yoldan biter (kazanç 0).
            for (int i = 0; i < round.MaxMisses; i++)
            {
                GameEvents.RaiseCustomerLeftAngry(new CustomerInfo(2000 + i, null, -1));
            }

            Assert.IsFalse(round.IsRunning);
            Assert.IsTrue(panel.IsOpen);

            // Kazançlı bir sonuç: reklam açık olsaydı buton burada görünürdü; gizliliği yalnızca ayara bağlı kalır.
            GameEvents.RaiseRoundEnded(new RoundResult { goldEarned = 50, completed = true, stars = 2 });
            yield return null;

            Assert.IsTrue(panel.IsOpen);
            Assert.IsFalse(adButton.gameObject.activeSelf, "Reklamlar kapalıyken 2x reklam butonu görünmemeli.");
            Assert.IsTrue(SmokeTestContext.Ref<Button>(panel, "playAgainButton").IsInteractable());
            Assert.IsTrue(SmokeTestContext.Ref<Button>(panel, "shopButton").IsInteractable());
            yield return SmokeScreenshots.Capture("round_sonu_reklamsiz");

            SmokeTestContext.Click(panel, "shopButton");
            yield return SmokeTestContext.WaitForScene("Shop");
        }

        // ------------------------------------------------------------------ Düğme efekti, round sonu kilidi ve pastalar bitti

        // Gerçek girdi modülüne verilen sahte fare: düğmeye ekranın belli bir noktasından basılır.
        private sealed class FakeMouse : BaseInput
        {
            private int frame = -1;
            private bool was;
            private bool down;
            private bool up;

            public Vector2 Position { get; set; }
            public bool Held { get; set; }

            public override bool mousePresent => true;
            public override Vector2 mousePosition => Position;
            public override Vector2 mouseScrollDelta => Vector2.zero;
            public override bool touchSupported => false;
            public override int touchCount => 0;

            public override bool GetMouseButtonDown(int button)
            {
                Tick();
                return button == 0 && down;
            }

            public override bool GetMouseButtonUp(int button)
            {
                Tick();
                return button == 0 && up;
            }

            public override bool GetMouseButton(int button) => button == 0 && Held;
            public override float GetAxisRaw(string axis) => 0f;
            public override bool GetButtonDown(string button) => false;

            private void Tick()
            {
                if (frame == Time.frameCount)
                {
                    return;
                }

                frame = Time.frameCount;
                down = Held && !was;
                up = !Held && was;
                was = Held;
            }
        }

        private static FakeMouse UseFakeMouse()
        {
            const int testFrameRate = 60; // kısa basış birkaç kareye yayılsın
            int frameRate = Application.targetFrameRate;
            if (frameRate != testFrameRate)
            {
                Application.targetFrameRate = testFrameRate;
                _cleanup += () => Application.targetFrameRate = frameRate;
            }

            EventSystem system = EventSystem.current;
            SetField(system, "m_HasFocus", true); // batchmode'da pencere odağı yoktur
            var mouse = system.gameObject.AddComponent<FakeMouse>();
            system.GetComponent<BaseInputModule>().inputOverride = mouse;
            return mouse;
        }

        // Kutunun (0-1, 0-1) noktasının ekrandaki yeri.
        private static Vector2 ScreenPoint(Component target, float x, float y)
        {
            var rect = (RectTransform)target.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(Rect.NormalizedToPoint(rect.rect, new Vector2(x, y))));
        }

        private static IEnumerator PressAt(FakeMouse mouse, Vector2 position, float seconds)
        {
            mouse.Position = position;
            yield return null;
            mouse.Held = true;
            yield return WaitReal(seconds);
            mouse.Held = false;
            yield return Frames(2);
        }

        // Dört kenara kısa basışın hepsi tıklama sayılır; efekt bitince düğme tam boyuna ve yerine döner.
        private static IEnumerator AssertEdgePresses(FakeMouse mouse, Button button)
        {
            Button.ButtonClickedEvent original = button.onClick;
            int clicks = 0;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => clicks++);
            Rect before = WorldRect(button.transform);
            int presses = 0;
            foreach (Vector2 edge in new[] { new Vector2(0.02f, 0.5f), new Vector2(0.98f, 0.5f), new Vector2(0.5f, 0.03f), new Vector2(0.5f, 0.97f) })
            {
                Vector2 point = ScreenPoint(button, edge.x, edge.y);
                yield return PressAt(mouse, point, 0.06f);
                presses++;
                Assert.AreEqual(presses, clicks, $"{button.name}: {edge} kenarına basış tıklama sayılmadı.");
                yield return WaitReal(0.25f);
            }

            button.onClick = original;
            Assert.AreEqual(Vector3.one, button.transform.localScale, button.name);
            Assert.AreEqual(before, WorldRect(button.transform), button.name);
        }

        private static IEnumerator ButtonEdgePressesClick()
        {
            yield return SmokeTestContext.Boot();
            FakeMouse mouse = UseFakeMouse();
            var shop = SmokeTestContext.Find<ShopScreen>();
            List<Button> shopButtons = SceneButtons(shop);
            Assert.AreEqual(7, shopButtons.Count);
            var dialog = SmokeTestContext.Ref<GameObject>(shop, "quitDialog");
            foreach (bool dialogOpen in new[] { false, true })
            {
                dialog.SetActive(dialogOpen);
                yield return Frames(2);
                foreach (Button button in shopButtons.Where(b => b.transform.IsChildOf(dialog.transform) == dialogOpen))
                {
                    yield return AssertEdgePresses(mouse, button);
                }
            }

            yield return SmokeTestContext.Shutdown();
            yield return OpenKitchen();
            mouse = UseFakeMouse();
            List<Button> kitchenButtons = SceneButtons(TopBar.transform);
            Assert.AreEqual(2, kitchenButtons.Count);
            foreach (Button button in kitchenButtons)
            {
                yield return AssertEdgePresses(mouse, button);
            }
        }

        // Sahnenin kendi düğmeleri (prefab panellerinkiler hariç); hepsinde efekt olmalı.
        private static List<Button> SceneButtons(Component root)
        {
            List<Button> buttons = root.GetComponentsInChildren<Button>(true)
                .Where(b => b.GetComponentInParent<UpgradesPanel>(true) == null && b.GetComponentInParent<SettingsPanel>(true) == null &&
                            b.GetComponentInParent<ScreenTutorial>(true) == null)
                .ToList();
            foreach (Button button in buttons)
            {
                Assert.IsNotNull(button.GetComponent<ButtonPressFeedback>(), button.name + ": basma efekti yok.");
            }

            return buttons;
        }

        // Rehberde "Geç"in ve görünmez "dokun, geç" alanının kenarları çalışır; "Geç"e basınca aşçı ve balon oynamaz.
        private static IEnumerator TutorialSkipPressKeepsGuideStill()
        {
            yield return OpenSalonTutorial(5);
            FakeMouse mouse = UseFakeMouse();
            yield return WaitReal(0.8f); // balonun açılış animasyonu
            TutorialOverlay overlay = Tutorial.Overlay;
            var skip = SmokeTestContext.Ref<Button>(overlay, "skipButton");
            yield return AssertEdgePresses(mouse, skip);

            Button.ButtonClickedEvent original = skip.onClick;
            skip.onClick = new Button.ButtonClickedEvent();
            var guide = SmokeTestContext.Ref<RectTransform>(overlay, "guide");
            Vector2 home = guide.anchoredPosition;
            mouse.Position = ScreenPoint(skip, 0.5f, 0.5f);
            yield return null;
            mouse.Held = true;
            float smallest = 1f;
            for (float end = Time.realtimeSinceStartup + 0.15f; Time.realtimeSinceStartup < end;)
            {
                yield return null;
                smallest = Mathf.Min(smallest, skip.transform.localScale.x);
                Assert.AreEqual(home, guide.anchoredPosition, "Geç basılıyken balon oynadı.");
            }

            Assert.Less(smallest, 1f, "Geç basılınca küçülmedi.");
            mouse.Held = false;
            for (float end = Time.realtimeSinceStartup + 0.3f; Time.realtimeSinceStartup < end;)
            {
                yield return null;
                Assert.AreEqual(home, guide.anchoredPosition, "Geç bırakılınca balon oynadı.");
            }

            skip.onClick = original;

            // TapArea yalnızca eylem beklemeyen balonda açıktır (son adım).
            mouse.enabled = false;
            Customer customer = SeatedCustomers().Single();
            yield return PrepareOrder(customer);
            yield return DragTo(Counter.CurrentTray.transform.position, customer.Table.SnapPoint);
            yield return UntilStep(DoneKey);
            mouse.enabled = true;
            yield return WaitReal(0.5f);
            yield return AssertEdgePresses(mouse, SmokeTestContext.Ref<Button>(overlay, "tapArea"));
        }

        // Çok hızlı basışlar ve basılıyken kapanma düğmeyi küçük bırakmaz.
        private static IEnumerator ButtonScaleReturnsToOne()
        {
            yield return OpenDoorSalon(3);
            FakeMouse mouse = UseFakeMouse();
            var hud = SmokeTestContext.Find<SalonHud>();
            SmokeTestContext.Click(hud, "pauseButton"); // zaman dururken de çalışır
            yield return Frames(2);
            var resume = SmokeTestContext.Ref<Button>(hud, "resumeButton");
            Button.ButtonClickedEvent original = resume.onClick;
            int clicks = 0;
            resume.onClick = new Button.ButtonClickedEvent();
            resume.onClick.AddListener(() => clicks++);
            mouse.Position = ScreenPoint(resume, 0.5f, 0.5f);
            yield return null;
            const int presses = 20;
            for (int i = 0; i < presses; i++)
            {
                mouse.Held = true;
                yield return Frames(1 + i % 4);
                mouse.Held = false;
                yield return Frames(1 + i % 3);
            }

            yield return WaitReal(0.3f);
            Assert.AreEqual(presses, clicks);
            Assert.AreEqual(Vector3.one, resume.transform.localScale);

            resume.onClick = original;
            mouse.Held = true;
            yield return WaitReal(0.1f);
            Assert.Less(resume.transform.localScale.x, 1f);
            Assert.IsTrue(Back());
            mouse.Held = false;
            yield return Frames(2);
            Assert.IsFalse(resume.gameObject.activeInHierarchy);
            Assert.AreEqual(Vector3.one, resume.transform.localScale, "Basılıyken kapanan düğme küçük kaldı.");
        }

        // Adet: 3 yıldız ya da rekor 60, ikisi birden 90, hiçbiri 0. Konfeti düğmelerin dokunuşunu kesmez; "Tekrar oyna"dan
        // sonra parça kalmaz, tekrarlanan patlamalarda yeni nesne üretilmez.
        private static IEnumerator SalonRoundEndConfetti()
        {
            yield return OpenDoorSalon(3);
            List<RoundResult> results = ListenRoundEnded();
            yield return EndRoundWith(1, results);
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            var confetti = SmokeTestContext.Ref<ConfettiBurst>(panel, "confetti");
            UIFeedbackSettings feedback = confetti.Settings;
            foreach ((int stars, bool record, int expected) in new[]
                     {
                         (2, false, 0), (3, false, feedback.confettiCount), (1, true, feedback.confettiCount),
                         (3, true, feedback.confettiBigCount)
                     })
            {
                GameEvents.RaiseRoundEnded(new RoundResult
                {
                    goldEarned = 300, stars = stars, completed = true, hadPreviousRecord = true, previousBestScore = 200,
                    previousBestStars = 3, isNewBestScore = record
                });
                Assert.AreEqual(0, confetti.ActiveCount, "Konfeti yıldızlardan önce patladı.");
                yield return WaitReal(GuardDuration(panel) + 0.05f);
                panel.FinishReveal();
                Assert.AreEqual(expected, confetti.ActiveCount, $"{stars} yıldız, rekor {record}");
            }

            yield return null;
            foreach (string field in new[] { "playAgainButton", "shopButton", "upgradesButton" })
            {
                var button = SmokeTestContext.Ref<Button>(panel, field);
                Assert.AreEqual(button.gameObject, ClickTargetAt(ScreenPoint(button, 0.5f, 0.5f)), field + " konfetinin altında kaldı.");
            }

            int pieces = confetti.transform.childCount;
            for (int i = 0; i < 3; i++)
            {
                yield return ReplayRound(panel);
                Assert.AreEqual(0, confetti.ActiveCount, "Tekrar oyna'dan sonra konfeti kaldı.");
                yield return EndRoundWith(40 + 20 * i, results);
                yield return null;
                panel.FinishReveal();
                Assert.Greater(confetti.ActiveCount, 0);
            }

            Assert.AreEqual(pieces, confetti.transform.childCount, "Konfeti parçaları birikti.");
        }

        private static GameObject ClickTargetAt(Vector2 position)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            return hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
        }

        // Açılışın ilk anında düğmelere basış yok sayılır (parmak kilitten sonra kalksa da), düğmeler soluk ya da küçük
        // görünmez; kilit bitince ilk basış çalışır.
        private static IEnumerator SalonRoundEndButtonsIgnoreEarlyTaps()
        {
            yield return OpenDoorSalon(3);
            FakeMouse mouse = UseFakeMouse();
            List<RoundResult> results = ListenRoundEnded();
            var round = SmokeTestContext.Find<RoundManager>();
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            var play = SmokeTestContext.Ref<Button>(panel, "playAgainButton");
            float guard = GuardDuration(panel);
            foreach (float hold in new[] { 0.05f, guard + 0.1f })
            {
                yield return EndRoundWith(11, results);
                mouse.Position = ScreenPoint(play, 0.5f, 0.5f);
                yield return null;
                mouse.Held = true;
                for (float end = Time.realtimeSinceStartup + hold; Time.realtimeSinceStartup < end;)
                {
                    yield return null;
                    Assert.AreEqual(Vector3.one, play.transform.localScale, "Kilitli düğme küçüldü.");
                    Assert.IsTrue(play.IsInteractable(), "Kilitli düğme pasif (soluk) göründü.");
                    Assert.AreEqual(1f, play.GetComponent<CanvasRenderer>().GetColor().a);
                }

                mouse.Held = false;
                yield return Frames(3);
                Assert.IsTrue(panel.IsOpen && !round.IsRunning, "Erken basış round başlattı.");
                Assert.IsTrue(IsRevealing(panel), "Erken basış animasyonu atladı.");

                yield return WaitReal(guard);
                yield return PressAt(mouse, ScreenPoint(play, 0.5f, 0.5f), 0.05f);
                Assert.IsTrue(!panel.IsOpen && round.IsRunning, "Kilitten sonra Tekrar oyna çalışmadı.");
                HoldSpawns();
            }
        }

        // Üç bitiş nedeninin başlığı ve "n müşteri pasta bulamadı" satırı, iki dilde.
        private static IEnumerator SalonRoundEndReasonTexts()
        {
            yield return OpenDoorSalon(3);
            List<RoundResult> results = ListenRoundEnded();
            yield return EndRoundWith(1, results);
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            var earlyRow = SmokeTestContext.Ref<GameObject>(panel, "earlyEndRow");
            var noCakeRow = SmokeTestContext.Ref<GameObject>(panel, "noCakeRow");
            string language = Game.Localization.CurrentLanguage;
            foreach (string code in new[] { "tr", "en" })
            {
                Game.Localization.SetLanguage(code);
                bool tr = code == "tr";
                foreach ((RoundEndReason reason, int noCake, string title, string line) in new[]
                         {
                             (RoundEndReason.TimeUp, 0, tr ? "Süre doldu!" : "Time's up!", null),
                             (RoundEndReason.TimeUp, 1, tr ? "Süre doldu!" : "Time's up!",
                                 tr ? "1 müşteri pasta bulamadı" : "1 customer couldn't get cake"),
                             (RoundEndReason.TooManyMisses, 0, tr ? "Round erken bitti!" : "Round ended early!", null),
                             (RoundEndReason.TooManyMisses, 3, tr ? "Round erken bitti!" : "Round ended early!",
                                 tr ? "3 müşteri pasta bulamadı" : "3 customers couldn't get cake"),
                             (RoundEndReason.SoldOut, 3, tr ? "Pastalar bitti!" : "Sold out!",
                                 tr ? "3 müşteri pasta bulamadı" : "3 customers couldn't get cake")
                         })
                {
                    bool missed = reason == RoundEndReason.TooManyMisses;
                    bool soldOut = reason == RoundEndReason.SoldOut;
                    foreach (ProductData cake in MenuCakes())
                    {
                        SetStock(cake.id, soldOut ? 0 : 10);
                    }

                    GameEvents.RaiseRoundEnded(new RoundResult
                    {
                        goldEarned = 420, tipsEarned = 60, highestCombo = 5, stars = missed ? 1 : 3, completed = !missed,
                        endReason = reason, misses = missed ? 3 : 0, customersWithoutCake = noCake, hadPreviousRecord = true,
                        previousBestScore = soldOut ? 300 : 500, previousBestStars = 3, isNewBestScore = soldOut
                    });
                    yield return null;
                    string where = $"{code} {reason} {noCake}";
                    Assert.AreEqual(title, PanelText(panel, "title"), where);
                    Assert.AreEqual(missed, earlyRow.activeSelf, where);
                    Assert.AreEqual(line != null, noCakeRow.activeSelf, where);
                    if (line != null)
                    {
                        Assert.AreEqual(line, PanelText(panel, "noCakeText"), where);
                    }

                    if (missed && line != null)
                    {
                        TMP_Text early = SmokeTestContext.Ref<LocalizedText>(panel, "earlyEndText").GetComponent<TMP_Text>();
                        TMP_Text missing = SmokeTestContext.Ref<LocalizedText>(panel, "noCakeText").GetComponent<TMP_Text>();
                        TMP_Text heading = SmokeTestContext.Ref<LocalizedText>(panel, "title").GetComponent<TMP_Text>();
                        foreach ((TMP_Text upper, TMP_Text lower) in new[] { (heading, early), (early, missing) })
                        {
                            upper.ForceMeshUpdate();
                            lower.ForceMeshUpdate();
                            Assert.Greater(upper.transform.TransformPoint(upper.textBounds.min).y,
                                lower.transform.TransformPoint(lower.textBounds.max).y, $"{where}: {upper.name} ile {lower.name} üst üste.");
                        }
                    }

                    panel.FinishReveal();
                    Assert.AreEqual(missed ? 1 : 3, FilledStars(panel), where);
                    Assert.AreEqual("420", GoldText(panel), where);
                    Assert.AreEqual(missed, !SmokeTestContext.Ref<ConfettiBurst>(panel, "confetti").IsPlaying, where);
                    if (noCake != 1 && !(missed && line == null))
                    {
                        yield return WaitReal(0.45f); // konfeti açılsın, rozet otursun
                        yield return SmokeScreenshots.Capture($"{reason}_{code}");
                    }
                }
            }

            Game.Localization.SetLanguage(language);
        }

        // Hiç pasta yokken tek mutfak düğmesi: fırın boşsa "Önce pasta yap", pişen ya da hazır pasta varsa "Mutfağa git".
        private static IEnumerator SalonRoundEndOutOfCakeGoesToKitchen()
        {
            yield return OpenDoorSalon(3);
            typeof(GameManager).GetProperty(nameof(GameManager.Ads)).SetValue(Game, new FakeAdsService(Game, 0.2f));
            List<RoundResult> results = ListenRoundEnded();
            yield return EndRoundWith(1, results);
            var panel = SmokeTestContext.Find<RoundEndPanel>();
            var kitchen = SmokeTestContext.Ref<Button>(panel, "kitchenButton");
            var play = SmokeTestContext.Ref<Button>(panel, "playAgainButton");
            var ad = SmokeTestContext.Ref<Button>(panel, "adButton");
            var lowStock = SmokeTestContext.Ref<GameObject>(panel, "lowStockRow");
            var shopRect = (RectTransform)SmokeTestContext.Ref<Button>(panel, "shopButton").transform;
            var upgradesRect = (RectTransform)SmokeTestContext.Ref<Button>(panel, "upgradesButton").transform;
            ProductData[] cakes = MenuCakes();
            TMP_Text label = kitchen.GetComponentInChildren<TMP_Text>(true);

            // Bir pasta azalmış ama bitmemiş: bugünkü gibi iki düğme ve uyarı satırı.
            SetStock(cakes[0].id, 0);
            SetStock(cakes[1].id, 10);
            yield return ShowRoundEnd(0);
            Assert.IsTrue(kitchen.gameObject.activeSelf && play.gameObject.activeSelf && lowStock.activeSelf);
            Assert.AreEqual(Game.Localization.Get("round_end.go_kitchen"), label.text);

            SetStock(cakes[1].id, 0);
            foreach (int gold in new[] { 0, 200 })
            {
                yield return ShowRoundEnd(gold);
                Assert.IsTrue(kitchen.gameObject.activeSelf);
                Assert.IsFalse(play.gameObject.activeSelf, "Pasta yokken Tekrar oyna görünüyor.");
                Assert.IsFalse(lowStock.activeSelf);
                Assert.AreEqual(gold > 0, ad.gameObject.activeSelf);
                Assert.AreEqual(Game.Localization.Get("round_end.bake_first"), label.text);

                // Üst satır alttaki iki düğmenin ortasına göre dengeli: tek düğme ortada, iki düğme alttakilerin üstünde.
                var kitchenRect = (RectTransform)kitchen.transform;
                float center = (shopRect.anchoredPosition.x + upgradesRect.anchoredPosition.x) * 0.5f;
                if (gold > 0)
                {
                    Assert.AreEqual(shopRect.anchoredPosition.x, kitchenRect.anchoredPosition.x, 0.5f);
                    Assert.AreEqual(upgradesRect.anchoredPosition.x, ((RectTransform)ad.transform).anchoredPosition.x, 0.5f);
                }
                else
                {
                    Assert.AreEqual(center, kitchenRect.anchoredPosition.x, 0.5f);
                }

                label.ForceMeshUpdate();
                Assert.Less(label.textBounds.size.x, kitchenRect.rect.width, "Yazı düğmeye sığmıyor.");
            }

            RecipeData recipe = SmokeTestContext.Recipe(0);
            Assert.IsTrue(Game.Ovens.StartBake(0, recipe.id));
            yield return ShowRoundEnd(0);
            Assert.AreEqual(Game.Localization.Get("round_end.go_kitchen"), label.text, "Fırında pasta pişerken yanlış yazı.");
            Assert.IsFalse(play.gameObject.activeSelf);
            yield return FinishBaking(recipe);
            yield return ShowRoundEnd(0);
            Assert.AreEqual(Game.Localization.Get("round_end.go_kitchen"), label.text, "Fırında hazır pasta varken yanlış yazı.");
            panel.FinishReveal();
            yield return SmokeScreenshots.Capture("Firinda_pasta_var");

            SmokeTestContext.Click(panel, "kitchenButton");
            yield return SmokeTestContext.WaitForScene("Kitchen");
        }

        private static IEnumerator ShowRoundEnd(int gold)
        {
            GameEvents.RaiseRoundEnded(new RoundResult { goldEarned = gold, stars = 1, completed = true });
            yield return null;
        }

        private static ProductData[] MenuCakes() =>
            SaveSystem.Instance.CurrentLevel.menu.Where(p => p.category == ProductCategory.Cake).ToArray();

        private static string PanelText(RoundEndPanel panel, string field) =>
            SmokeTestContext.Ref<LocalizedText>(panel, field).GetComponent<TMP_Text>().text;

        private static float GuardDuration(RoundEndPanel panel) =>
            SmokeTestContext.Ref<RoundEndSettings>(panel, "settings").revealSkipGuardDuration;

        // Üzgün çizimi olmayan karakterde sabırsız yüz kullanılır.
        private static IEnumerator SalonSadArtFallsBackToImpatient()
        {
            yield return OpenDoorSalon(3);
            yield return SmokeTestContext.Until(() => SeatedCustomers().Any(), "Müşteri oturmadı.");
            Customer customer = SeatedCustomers().First();
            var look = (CustomerLook)Field(customer, "look").GetValue(customer);
            SetField(customer, "look", new CustomerLook { normal = look.normal, impatient = look.impatient });
            customer.LoseCake();
            Assert.AreEqual(CustomerState.WaitingWithoutCake, customer.State);
            Assert.AreEqual(look.impatient, customer.Body.sprite);
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static KitchenScreen Screen => SmokeTestContext.Find<KitchenScreen>();

        // Android geri tuşu (Escape) basılmış gibi.
        private static bool Back() => Game.Back.Handle();

        private static GameObject TopBar => SmokeTestContext.Ref<GameObject>(Screen, "topBar");

        private static GameObject Pill(CountBadge badge) => SmokeTestContext.Ref<RectTransform>(badge, "pill").gameObject;

        private static string Label(CountBadge badge) => SmokeTestContext.Ref<TMP_Text>(badge, "label").text;

        private static CakeCabinetCard Card(string recipeId)
        {
            CakeCabinetCard card = Object.FindObjectsOfType<CakeCabinetCard>()
                .FirstOrDefault(c => c.Recipe != null && c.Recipe.id == recipeId);
            Assert.IsNotNull(card, "Dolapta kart yok: " + recipeId);
            return card;
        }

        // ------------------------------------------------------------------ Mutfakta "oldu" hissi: ilerleme, kutlama, ipucu

        // Bütün LateUpdate'lerden sonraki ölçek: oyuncunun o karede gördüğü boy.
        [DefaultExecutionOrder(10000)]
        private sealed class ScaleProbe : MonoBehaviour
        {
            public float Scale { get; private set; } = 1f;

            private void LateUpdate() => Scale = transform.localScale.x;
        }

        // Basılı parmak, t (0–1) ilerledikçe path'in verdiği noktalardan geçer. until true olursa erken bırakır.
        private static IEnumerator Stroke(FakeMouse mouse, Func<float, Vector2> path, float seconds, Func<bool> until = null)
        {
            mouse.Position = path(0f);
            yield return null;
            mouse.Held = true;
            yield return Frames(2);
            float start = Time.realtimeSinceStartup;
            for (float t = 0f; t < 1f && (until == null || !until());)
            {
                yield return null;
                t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / seconds);
                mouse.Position = path(t);
            }

            yield return null;
            mouse.Held = false;
            yield return Frames(2);
        }

        // Hedefin üstünde iki nokta arasında gidip gelen parmak.
        private static Func<float, Vector2> BackAndForth(Component target, Vector2 from, Vector2 to, int passes) => t =>
        {
            Vector2 point = Vector2.Lerp(from, to, Mathf.PingPong(t * passes, 1f));
            return ScreenPoint(target, point.x, point.y);
        };

        // Üst elipsin içindeki nokta (merkez 0, kenar 1) → ekran.
        private static Vector2 CakePoint(CakeDecorateController decorate, float x, float y)
        {
            var cake = SmokeTestContext.Ref<CakeView>(decorate, "cakeView");
            return RectTransformUtility.WorldToScreenPoint(null, cake.Surface.TransformPoint(
                Rect.NormalizedToPoint(cake.Surface.rect, new Vector2(0.5f + x * 0.5f, 0.5f + y * 0.5f))));
        }

        private static IEnumerator OpenCounter()
        {
            yield return OpenKitchen();
            SmokeTestContext.Click(Card(SmokeTestContext.Recipe(0).id), "button");
            SmokeTestContext.Click(SmokeTestContext.Find<CakeCabinetPanel>(), "makeButton");
            yield return null;
        }

        private static IEnumerator OpenFinish()
        {
            yield return OpenKitchen();
            yield return BakeReady(SmokeTestContext.Recipe(0));
            SmokeTestContext.Click(SmokeTestContext.Ref<CabinetOvenStrip>(SmokeTestContext.Find<CakeCabinetPanel>(), "ovenStrip"),
                "collectButton");
            yield return Frames(2);
            Assert.IsTrue(SmokeTestContext.Find<CakeFinishPanel>().IsVisible);
        }

        private static void PickFirstCream(Component panel) =>
            SmokeTestContext.Click(panel.GetComponentsInChildren<CreamListItem>().First(), "button");

        // İlk süs kartını pastanın üstündeki noktaya sürükler.
        private static IEnumerator DropDecoration(FakeMouse mouse, CakeDecorateController decorate, float x)
        {
            var decorator = SmokeTestContext.Ref<CakeDecorator>(decorate, "decorator");
            Vector2 from = ScreenPoint(decorator.DecorationTiles[0], 0.5f, 0.5f);

            // Süs parmağın üstünde durur (dragLift); parmak o kadar aşağıda bırakılır.
            var ghost = SmokeTestContext.Ref<Image>(decorate, "dragGhost").rectTransform;
            var art = SmokeTestContext.Ref<DecorateArtSettings>(decorate, "art");
            Vector2 to = CakePoint(decorate, x, 0f) - (Vector2)ghost.parent.TransformVector(new Vector3(0f, art.dragLift));
            yield return Stroke(mouse, t => Vector2.Lerp(from, to, t), 0.3f);
        }

        // Kutlama açıldı, en çok 1 saniye sürdü, zıplayan nesne kendi boyuna döndü ve yeni nesne üretmedi.
        private static IEnumerator AssertCelebration(StepCelebration celebration, Transform bounced, string step)
        {
            Assert.IsTrue(celebration.IsPlaying, step + ": kutlama başlamadı.");
            Assert.IsFalse(celebration.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), step + ": kutlama dokunuşu kesiyor.");
            int objects = celebration.GetComponentsInChildren<Transform>(true).Length;
            float start = Time.realtimeSinceStartup;
            yield return SmokeTestContext.Until(() => !celebration.IsPlaying, step + ": kutlama bitmedi.");
            Assert.LessOrEqual(Time.realtimeSinceStartup - start, 1.05f, step + ": kutlama 1 saniyeyi geçti.");
            Assert.AreEqual(Vector3.one, bounced.localScale, step);
            Assert.AreEqual(objects, celebration.GetComponentsInChildren<Transform>(true).Length, step + ": nesne birikti.");
        }

        private static string TextOf(Object owner, string field) =>
            SmokeTestContext.Ref<CutiePie.Core.Localization.LocalizedText>(owner, field).GetComponent<TMPro.TMP_Text>().text;

        // Titreyen parmak karıştırmaz; kasenin ortasından geçen düz sağa sola hareket karıştırır ve bitince kutlama çıkar.
        private static IEnumerator KitchenMixStraightStrokes()
        {
            yield return OpenCounter();
            FakeMouse mouse = UseFakeMouse();
            var counter = SmokeTestContext.Find<CounterPanel>();
            var bowl = SmokeTestContext.Ref<MixingBowl>(counter, "bowl");
            var celebration = SmokeTestContext.Ref<StepCelebration>(counter, "celebration");
            counter.AutoCompleteIngredients();
            yield return null;
            Assert.IsTrue(bowl.IsMixing);
            yield return AssertCelebration(celebration, bowl.transform, "Malzemeler");

            // 420 birimlik kasede ±10 birim: saniyede 10 titreme, 3 saniye.
            yield return Stroke(mouse, BackAndForth(bowl, new Vector2(0.64f, 0.5f), new Vector2(0.688f, 0.5f), 30), 3f);
            Assert.Less(bowl.MixProgress, 0.05f, "Titreyen parmak karıştırdı.");

            float start = Time.realtimeSinceStartup;
            yield return Stroke(mouse, BackAndForth(bowl, new Vector2(0.15f, 0.5f), new Vector2(0.85f, 0.5f), 20), 8f, () => counter.IsBatterReady);
            Assert.IsTrue(counter.IsBatterReady, "Sağa sola karıştırma bitmedi: " + bowl.MixProgress);
            Assert.Greater(Time.realtimeSinceStartup - start, 1f, "Karıştırma bir anda bitti.");
            Assert.IsTrue(celebration.IsPlaying, "Karıştırma: kutlama başlamadı.");
        }

        // Kaplama: tek dokunuş ve duran parmak bitirmez, aynı yerde sürme en geç 4 saniyede bitirir. Sürerken yüzde ve çubuk
        // ilerler. Tamam aynı karede açılır, nabız atar, basma efektiyle çakışmaz. Geri alınca adım yeniden bitmemiş olur.
        private static IEnumerator FinishCoverFeelsDone()
        {
            yield return OpenFinish();
            FakeMouse mouse = UseFakeMouse();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            var decorate = SmokeTestContext.Ref<CakeDecorateController>(finish, "decorateController");
            var decorator = SmokeTestContext.Ref<CakeDecorator>(decorate, "decorator");
            var celebration = SmokeTestContext.Ref<StepCelebration>(finish, "celebration");
            var cake = SmokeTestContext.Ref<CakeView>(finish, "cakeView");
            var done = SmokeTestContext.Ref<Button>(finish, "doneButton");
            var bar = SmokeTestContext.Ref<RectTransform>(finish, "hintProgressFill");
            PickFirstCream(finish);
            yield return null;

            yield return PressAt(mouse, CakePoint(decorate, 0f, 0f), 1f);
            Assert.IsFalse(decorate.State.IsCovered, "Duran parmak kaplamayı bitirdi.");
            Assert.Less(decorate.CoverProgress, 0.3f);

            // Hep aynı küçük yerde sürme.
            string idleText = TextOf(SmokeTestContext.Ref<StepTracker>(finish, "stepTracker").GetComponentsInChildren<StepNode>()[3], "subText");
            Func<float, Vector2> rub = t => CakePoint(decorate, Mathf.PingPong(t * 30f, 1f) * 0.4f - 0.2f, 0f);
            yield return Stroke(mouse, rub, 10f, () => decorate.CoverProgress > 0.4f);
            Assert.IsFalse(decorate.State.IsCovered);
            Assert.Greater(bar.anchorMax.x, 0.15f, "Sürerken ilerleme çubuğu kıpırdamadı.");
            string rubText = TextOf(SmokeTestContext.Ref<StepTracker>(finish, "stepTracker").GetComponentsInChildren<StepNode>()[3], "subText");
            Assert.AreNotEqual(idleText, rubText);
            StringAssert.Contains("%", rubText);

            // Başka krema: kaplama baştan başlar.
            SmokeTestContext.Click(finish.GetComponentsInChildren<CreamListItem>()[1], "button");
            float start = Time.realtimeSinceStartup;
            yield return Stroke(mouse, rub, 10f, () => decorate.State.IsCovered);
            float seconds = Time.realtimeSinceStartup - start;
            Debug.Log($"[Olcum] aynı yerde kaplama {seconds:0.00} sn");
            Assert.IsTrue(decorate.State.IsCovered);
            Assert.That(seconds, Is.InRange(1f, 4f), "Aynı yerde sürme süresi");
            Assert.IsFalse(done.IsInteractable(), "Süs yokken Tamam açık.");
            yield return AssertCelebration(celebration, cake.transform, "Kaplama");

            // Ortadan tek geçiş de yeter.
            SmokeTestContext.Click(decorator, "undoButton");
            Assert.IsFalse(decorate.State.IsCovered);
            PickFirstCream(finish);
            yield return Stroke(mouse, t => CakePoint(decorate, Mathf.Lerp(-0.95f, 0.95f, t), 0f), 1f);
            Assert.IsTrue(decorate.State.IsCovered, "Ortadan tek geçiş kaplamadı: " + decorate.CoverProgress);

            yield return DropDecoration(mouse, decorate, 0f);
            Assert.IsTrue(decorate.HasDecoration, "Süs konmadı.");
            Assert.IsTrue(done.IsInteractable(), "Tamam hemen açılmadı.");
            Assert.AreSame(done.transform, celebration.PulseTarget);
            Assert.IsTrue(celebration.IsPlaying, "Süsleme bitince kutlama çıkmadı.");

            // Nabız sürerken basış: düğme küçülür, bırakınca nabız boyuna döner (birikmez).
            var probe = done.gameObject.AddComponent<ScaleProbe>();
            mouse.Position = ScreenPoint(done, 0.1f, 0.9f);
            yield return null;
            Button.ButtonClickedEvent original = done.onClick;
            int clicks = 0;
            done.onClick = new Button.ButtonClickedEvent();
            done.onClick.AddListener(() => clicks++);
            mouse.Held = true;
            yield return WaitReal(0.3f);
            Assert.Less(probe.Scale, 1f, "Basılıyken düğme küçülmedi.");
            mouse.Held = false;
            yield return WaitReal(0.5f);
            Assert.AreEqual(1, clicks, "Nabız atan düğmenin köşesine basış tıklama sayılmadı.");
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                Assert.That(probe.Scale, Is.InRange(0.999f, 1.07f), "Nabız boyu kaydı.");
            }

            done.onClick = original;

            SmokeTestContext.Click(decorator, "undoButton");
            Assert.IsFalse(done.IsInteractable(), "Geri alınca Tamam açık kaldı.");
            Assert.IsNull(celebration.PulseTarget);
            Assert.AreEqual(Vector3.one, done.transform.localScale);
            yield return DropDecoration(mouse, decorate, 0.1f);
            Assert.IsTrue(celebration.IsPlaying, "Yeniden bitince kutlama çıkmadı.");
            SmokeTestContext.Click(decorator, "clearButton");
            Assert.IsFalse(done.IsInteractable());
            Assert.IsFalse(celebration.IsPlaying, "Temizlenen adımın kutlaması sürdü.");
            Assert.AreEqual(Vector3.one, cake.transform.localScale);
        }

        // Kesilmemiş çizgiler gerçek kaydırmayla kesilir; son kesimde kutlama çıkar, toplama onu beklemez.
        private static IEnumerator SwipeAllCuts(FakeMouse mouse, CakeFinishPanel finish)
        {
            foreach (CutLine line in finish.GetComponentsInChildren<CutLine>())
            {
                Vector3 half = line.transform.TransformVector(new Vector3(line.Length * 0.5f, 0f));
                Vector2 from = RectTransformUtility.WorldToScreenPoint(null, line.transform.position - half);
                Vector2 to = RectTransformUtility.WorldToScreenPoint(null, line.transform.position + half);
                int cuts = finish.CutCount;
                yield return Stroke(mouse, t => Vector2.Lerp(from, to, t), 0.2f);
                Assert.AreEqual(cuts + 1, finish.CutCount, line.name + " kesilmedi.");
                if (finish.StageName == "Slice" && finish.CutCount < 4)
                {
                    yield return WaitReal(0.5f); // sallanma
                }
            }
        }

        private static IEnumerator LastCutCelebrates()
        {
            yield return OpenFinish();
            RecipeData recipe = SmokeTestContext.Recipe(0);
            SetStock(recipe.product.id, 0);
            FakeMouse mouse = UseFakeMouse();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            var celebration = SmokeTestContext.Ref<StepCelebration>(finish, "celebration");
            finish.AutoDecoratePerfect();
            yield return Frames(2);
            SmokeTestContext.Click(finish, "doneButton");
            yield return Frames(2);
            Assert.IsFalse(celebration.IsPlaying, "Tamam'a basınca kutlama sürdü.");
            Assert.IsNull(celebration.PulseTarget);
            yield return SwipeAllCuts(mouse, finish);
            Assert.IsTrue(celebration.IsPlaying, "Son kesimde kutlama çıkmadı.");
            yield return SmokeTestContext.Until(() => finish.StageName != "Slice", "Toplama başlamadı.", 1f);
            Assert.AreEqual(9, Game.Stock.Get(recipe.product.id), "Tarif bonusu bozuldu.");
            yield return SmokeTestContext.Until(() => !finish.IsBusy, "Süsle/Dilimle kapanmadı.");
            Assert.IsFalse(celebration.IsPlaying);
        }

        // Önce torbayla gül, sonra kaplama: güller durur ve kremanın üstünde çizilir. Güller dolunca aşçı kaplamayı söyler.
        private static IEnumerator RosesSurviveCover()
        {
            yield return OpenFinish();
            FakeMouse mouse = UseFakeMouse();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            var decorate = SmokeTestContext.Ref<CakeDecorateController>(finish, "decorateController");
            var decorator = SmokeTestContext.Ref<CakeDecorator>(decorate, "decorator");
            PickFirstCream(finish);
            SmokeTestContext.Click(decorator, "pipeButton");
            string pipeHint = TextOf(finish, "chefBubbleText");
            // Torba pastanın kenarında üç tur döner.
            yield return Stroke(mouse, t => CakePoint(decorate, Mathf.Cos(t * 19f) * 0.86f, Mathf.Sin(t * 19f) * 0.86f), 4f);

            Assert.IsTrue(decorate.RosesFull, "Güller dolmadı: " + decorate.State.RoseCount);
            Assert.AreNotEqual(pipeHint, TextOf(finish, "chefBubbleText"), "Güller dolunca aşçı kaplamayı söylemedi.");
            string[] roses = decorate.State.roses.ToArray();

            SmokeTestContext.Click(decorator, "coverButton");
            yield return Stroke(mouse, t => CakePoint(decorate, Mathf.Lerp(-0.95f, 0.95f, t), 0f), 1f);
            Assert.IsTrue(decorate.State.IsCovered);
            CollectionAssert.AreEqual(roses, decorate.State.roses, "Kaplama gülleri sildi.");
            Transform cake = SmokeTestContext.Ref<CakeView>(finish, "cakeView").transform;
            Transform roseLayer = cake.GetComponentsInChildren<Transform>().First(t => t.name == "Roses");
            Assert.Greater(roseLayer.GetSiblingIndex(), roseLayer.parent.Find("Cream").GetSiblingIndex(), "Güller kremanın altında.");
            Assert.AreEqual(roses.Count(r => !string.IsNullOrEmpty(r)),
                roseLayer.GetComponentsInChildren<Image>().Count(i => i.enabled && i.color.a > 0.9f), "Güller görünmüyor.");
        }

        // Bir süre ilerleme olmazsa aşçı kısa ipucu verir; ilerleyince asıl sözüne döner.
        private static IEnumerator KitchenIdleHints()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<CounterSettings>("Assets/_Project/Data/Tezgah/CounterSettings.asset");
            float delay = settings.idleHintDelay;
            Assert.That(delay, Is.InRange(3f, 8f));
            settings.idleHintDelay = 0.5f;
            _cleanup += () => settings.idleHintDelay = delay;

            yield return OpenCounter();
            var counter = SmokeTestContext.Find<CounterPanel>();
            string text = TextOf(counter, "chefBubbleText");
            yield return WaitReal(0.8f);
            Assert.AreNotEqual(text, TextOf(counter, "chefBubbleText"), "Malzemede ipucu çıkmadı.");
            counter.AutoCompleteIngredients();
            text = TextOf(counter, "chefBubbleText");
            yield return WaitReal(0.8f);
            Assert.AreNotEqual(text, TextOf(counter, "chefBubbleText"), "Karıştırmada ipucu çıkmadı.");

            yield return SmokeTestContext.Shutdown();
            yield return OpenFinish();
            FakeMouse mouse = UseFakeMouse();
            var finish = SmokeTestContext.Find<CakeFinishPanel>();
            var decorate = SmokeTestContext.Ref<CakeDecorateController>(finish, "decorateController");
            yield return WaitReal(0.8f);
            string pick = TextOf(finish, "chefBubbleText");
            PickFirstCream(finish);
            string cover = TextOf(finish, "chefBubbleText");
            yield return Stroke(mouse, t => CakePoint(decorate, t * 0.4f, 0f), 0.4f);
            Assert.IsFalse(decorate.State.IsCovered);
            yield return WaitReal(0.8f);
            string more = TextOf(finish, "chefBubbleText");
            CollectionAssert.AllItemsAreUnique(new[] { pick, cover, more });
            yield return Stroke(mouse, t => CakePoint(decorate, t * 0.2f, 0f), 0.15f);
            Assert.AreEqual(cover, TextOf(finish, "chefBubbleText"), "İlerleyince ipucu kalkmadı.");
        }

        // Özel sipariş: sürerken sayaçta yüzde, bitince kutlama, İleri aynı karede açılır ve nabız atar; geri alınca kapanır.
        private static IEnumerator OrderDecorateFeelsDone()
        {
            yield return OpenKitchen();
            FakeMouse mouse = UseFakeMouse();
            var builder = SmokeTestContext.Find<CakeBuilder>();
            SmokeTestContext.Click(Screen, "ordersButton");
            yield return null;
            SmokeTestContext.Click(OrderCardFor(Game.Orders.Board[0].id), "button");
            yield return null;
            SmokeTestContext.Click(builder.GetComponentsInChildren<PartOption>().First(o => o.IsAvailable), "button");
            SmokeTestContext.Click(builder, "nextButton");
            yield return Frames(2);
            Assert.AreEqual(CakeBuilder.Step.Decorate, builder.CurrentStep);

            var decorate = SmokeTestContext.Ref<CakeDecorateController>(builder, "decorateController");
            var decorator = SmokeTestContext.Ref<CakeDecorator>(decorate, "decorator");
            var celebration = SmokeTestContext.Ref<StepCelebration>(builder, "celebration");
            var next = SmokeTestContext.Ref<Button>(builder, "nextButton");
            Assert.IsNull(celebration.PulseTarget);
            string counter = TextOf(builder, "stepCounterText");
            PickFirstCream(builder);
            Func<float, Vector2> rub = t => CakePoint(decorate, Mathf.PingPong(t * 30f, 1f) * 0.4f - 0.2f, 0f);
            yield return Stroke(mouse, rub, 10f, () => decorate.CoverProgress > 0.4f);
            StringAssert.Contains("%", TextOf(builder, "stepCounterText"));
            yield return Stroke(mouse, rub, 10f, () => decorate.State.IsCovered);
            Assert.AreEqual(counter, TextOf(builder, "stepCounterText"));
            yield return AssertCelebration(celebration, SmokeTestContext.Ref<CakeView>(builder, "buildCake").transform, "Sipariş kaplama");
            yield return DropDecoration(mouse, decorate, 0f);
            Assert.IsTrue(next.IsInteractable());
            Assert.AreSame(next.transform, celebration.PulseTarget);
            SmokeTestContext.Click(decorator, "undoButton");
            Assert.IsFalse(next.IsInteractable());
            Assert.IsNull(celebration.PulseTarget);
            yield return DropDecoration(mouse, decorate, 0f);
            SmokeTestContext.Click(builder, "nextButton");
            yield return null;
            Assert.AreEqual(CakeBuilder.Step.Box, builder.CurrentStep);
            Assert.IsFalse(celebration.IsPlaying);
        }

        // Fiş baştan sona yapılır: Taban ve Kutu'da fişteki parça seçilir; Süsle'de üstü fişin kremasıyla kaplanıp fişin
        // ilk süsü konur (İleri "üst kaplı + en az bir süs" ister). Son adımda İleri = Onayla → sonuç kartı.
        private static IEnumerator BuildOrderToResult(CakeBuilder builder, OrderResultView resultView, CustomOrder order)
        {
            var decorate = SmokeTestContext.Ref<CakeDecorateController>(builder, "decorateController");
            for (int guard = 0; builder.IsOpen && !resultView.IsOpen && guard < 8; guard++)
            {
                if (builder.CurrentStep == CakeBuilder.Step.Decorate)
                {
                    Assert.IsFalse(SmokeTestContext.Ref<Button>(builder, "nextButton").IsInteractable(),
                        "Süslenmemiş pastada İleri açık.");
                    decorate.ApplyPerfect(Part(order.target.creamId, CakePartType.Cream), TargetTopping(order.target));
                }
                else
                {
                    string wanted = builder.CurrentStep == CakeBuilder.Step.Box ? order.target.boxId : order.target.baseId;
                    PartOption[] available = builder.GetComponentsInChildren<PartOption>().Where(o => o.IsAvailable).ToArray();
                    PartOption option = available.FirstOrDefault(o => o.Part != null && o.Part.id == wanted) ?? available.FirstOrDefault();
                    Assert.IsNotNull(option, "Adımda seçenek yok: " + builder.CurrentStep);
                    SmokeTestContext.Click(option, "button");
                }

                SmokeTestContext.Click(builder, "nextButton");
                yield return null;
            }
        }

        private static CakePartData Part(string id, CakePartType type)
        {
            CakePartData part = Game.Config.kitchen.cakeParts.FirstOrDefault(p => p != null && p.type == type && p.id == id);
            Assert.IsNotNull(part, $"{type} parçası yok: {id}");
            return part;
        }

        // Fişin ilk süsü; fişte süs yoksa (minDecorations 0) ilk süs parçası (İleri için en az bir süs gerekir).
        private static CakePartData TargetTopping(CakeBuild target)
        {
            if (target.decorations != null && target.decorations.Count > 0)
            {
                return Part(target.decorations[0].decorationId, CakePartType.Decoration);
            }

            CakePartData first = Game.Config.kitchen.cakeParts.FirstOrDefault(p => p != null && p.type == CakePartType.Decoration);
            Assert.IsNotNull(first, "Hiç süs parçası yok.");
            return first;
        }

        private static OrderCard OrderCardFor(string orderId)
        {
            OrderCard card = Object.FindObjectsOfType<OrderCard>().FirstOrDefault(c => c.OrderId == orderId);
            Assert.IsNotNull(card, "Panoda fiş kartı yok: " + orderId);
            return card;
        }

        // Mutfak içi çıkışın sonu: sahne Kitchen, dolap görünür, tezgâh ve süsleme kapalı, üst bar açık.
        private static void AssertOnCabinet(string from)
        {
            Assert.AreEqual("Kitchen", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, from + ": sahne değişti.");
            Assert.IsTrue(SmokeTestContext.Find<CakeCabinetPanel>().IsVisible, from + ": dolap görünmüyor.");
            Assert.IsFalse(SmokeTestContext.Find<CounterPanel>().IsVisible, from + ": tezgâh açık kaldı.");
            Assert.IsFalse(SmokeTestContext.Find<CakeFinishPanel>().IsVisible, from + ": Süsle/Dilimle açık kaldı.");
            Assert.IsTrue(TopBar.activeInHierarchy, from + ": üst bar görünmüyor.");
        }

        private static IEnumerator OpenKitchen()
        {
            yield return SmokeTestContext.Boot();
            SmokeTestContext.Click(SmokeTestContext.Find<ShopScreen>(), "kitchenButton");
            yield return SmokeTestContext.WaitForScene("Kitchen");
        }

        // İlk MissesChanged sahne açılışında yayınlandığı için abonelik sahneden önce yapılır.
        private static IEnumerator OpenSalon(List<Vector2Int> missChanges)
        {
            yield return SmokeTestContext.Boot();
            Action<int, int> onMisses = (misses, max) => missChanges.Add(new Vector2Int(misses, max));
            GameEvents.MissesChanged += onMisses;
            _cleanup += () => GameEvents.MissesChanged -= onMisses;
            SmokeTestContext.Click(SmokeTestContext.Find<ShopScreen>(), "cashierButton");
            yield return SmokeTestContext.WaitForScene("Salon");
            yield return SmokeTestContext.Until(() => missChanges.Count > 0, "Round başlamadı.");
        }

        private static IEnumerator BakeReady(RecipeData recipe)
        {
            Assert.IsTrue(Game.Ovens.StartBake(0, recipe.id));
            Assert.AreEqual(OvenState.Baking, Game.Ovens.GetState(0));
            yield return FinishBaking(recipe);
        }

        // Pişme süresi kadar saat ileri alınır (yalnızca editörde derlenen GameClock.DebugOffset).
        private static IEnumerator FinishBaking(RecipeData recipe)
        {
            GameClock.DebugOffset += TimeSpan.FromSeconds(recipe.bakeSeconds);
            yield return SmokeTestContext.Until(() => Game.Ovens.GetState(0) == OvenState.Ready, "Fırın hazır olmadı.");
            yield return null;
        }

        private static void SetStock(string productId, int amount)
        {
            int current = Game.Stock.Get(productId);
            if (current > 0)
            {
                Assert.IsTrue(Game.Stock.TryTake(productId, current));
            }

            if (amount > 0)
            {
                Assert.IsTrue(Game.Stock.Add(productId, amount));
            }

            Assert.AreEqual(amount, Game.Stock.Get(productId));
        }
    }
}
