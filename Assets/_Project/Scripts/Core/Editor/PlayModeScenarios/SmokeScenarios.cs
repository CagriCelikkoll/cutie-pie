using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CutiePie.Core.Data;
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
