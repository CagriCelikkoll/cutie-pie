using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CutiePie.Core.Data;
using CutiePie.Core.Shop;
using CutiePie.Kitchen;
using CutiePie.UI;
using CutiePie.Upgrades;
using NUnit.Framework;
using TMPro;
using UnityEngine;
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
            _cleanup?.Invoke();
            _cleanup = null;
            yield return SmokeTestContext.Shutdown();
            SmokeTestContext.EndIsolation();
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

            // Fiş baştan sona yapılır: Taban ve Kutu'da fişteki parça seçilir; Süsle'de üstü fişin kremasıyla kaplanıp fişin
            // ilk süsü konur (İleri "üst kaplı + en az bir süs" ister). Son adımda İleri = Onayla.
            SmokeTestContext.Click(OrderCardFor(order.id), "button");
            yield return null;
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
