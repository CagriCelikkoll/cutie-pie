using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace CutiePie.PlayModeTests
{
    /// <summary>
    /// Ana akışın Play Mode duman testleri. Asmdef'ler Assembly-CSharp'a referans veremediği için burada yalnızca
    /// sarmalayıcılar vardır; senaryolar Assembly-CSharp-Editor'daki SmokeScenarios sınıfındadır ve adıyla çağrılır.
    /// Testler gerçek kaydı okumaz ve yazmaz (SmokeTestContext). Yalnızca editörde çalışır.
    /// </summary>
    public class SmokeTests : IPrebuildSetup
    {
        private const string ScenariosType =
            "CutiePie.Core.Editor.PlayModeScenarios.SmokeScenarios, Assembly-CSharp-Editor";

        /// <summary>Play'den önce Edit Mode'da çalışır (proje ayarı diskte değişmesin).</summary>
        public void Setup() => Invoke("Prebuild");

        [OneTimeSetUp]
        public void OneTimeSetUp() => Invoke("BeginRun");

        [OneTimeTearDown]
        public void OneTimeTearDown() => Invoke("EndRun");

        [UnitySetUp]
        public IEnumerator SetUp() => Run("SetUp");

        [UnityTearDown]
        public IEnumerator TearDown() => Run("TearDown");

        [UnityTest]
        public IEnumerator BootToShop() => Run(nameof(BootToShop));

        [UnityTest]
        public IEnumerator ShopToKitchen() => Run(nameof(ShopToKitchen));

        [UnityTest]
        public IEnumerator CounterFlow() => Run(nameof(CounterFlow));

        [UnityTest]
        public IEnumerator ReadyBadgeInShop() => Run(nameof(ReadyBadgeInShop));

        [UnityTest]
        public IEnumerator CollectPerfectWrongPlain() => Run(nameof(CollectPerfectWrongPlain));

        [UnityTest]
        public IEnumerator FinishPanelFlow() => Run(nameof(FinishPanelFlow));

        [UnityTest]
        public IEnumerator CapacityOverflow() => Run(nameof(CapacityOverflow));

        [UnityTest]
        public IEnumerator CabinetCapacityUpgrade() => Run(nameof(CabinetCapacityUpgrade));

        [UnityTest]
        public IEnumerator OrdersToggleAndBadge() => Run(nameof(OrdersToggleAndBadge));

        [UnityTest]
        public IEnumerator KitchenBackFlow() => Run(nameof(KitchenBackFlow));

        [UnityTest]
        public IEnumerator OrderResultBackToKitchen() => Run(nameof(OrderResultBackToKitchen));

        [UnityTest]
        public IEnumerator KitchenBackKey() => Run(nameof(KitchenBackKey));

        [UnityTest]
        public IEnumerator ShopBackKey() => Run(nameof(ShopBackKey));

        [UnityTest]
        public IEnumerator SettingsPrivacyPolicy() => Run(nameof(SettingsPrivacyPolicy));

        [UnityTest]
        public IEnumerator SalonAbandonRound() => Run(nameof(SalonAbandonRound));

        [UnityTest]
        public IEnumerator RestartKeepsReadyBatch() => Run(nameof(RestartKeepsReadyBatch));

        [UnityTest]
        public IEnumerator SalonRoundAndMisses() => Run(nameof(SalonRoundAndMisses));

        [UnityTest]
        public IEnumerator SalonRoundEnd() => Run(nameof(SalonRoundEnd));

        [UnityTest]
        public IEnumerator SalonRoundEndNoAdButton() => Run(nameof(SalonRoundEndNoAdButton));

        [UnityTest]
        public IEnumerator SalonRoundEndKeepsRecord() => Run(nameof(SalonRoundEndKeepsRecord));

        [UnityTest]
        public IEnumerator SalonTutorialBackMarksShown() => Run(nameof(SalonTutorialBackMarksShown));

        [UnityTest]
        public IEnumerator SalonTutorialFullFlow() => Run(nameof(SalonTutorialFullFlow));

        [UnityTest]
        public IEnumerator SalonTutorialLastSlice() => Run(nameof(SalonTutorialLastSlice));

        [UnityTest]
        public IEnumerator SalonTutorialAppPause() => Run(nameof(SalonTutorialAppPause));

        [UnityTest]
        public IEnumerator SalonTutorialSkipsUnstockedOrder() => Run(nameof(SalonTutorialSkipsUnstockedOrder));

        [UnityTest]
        public IEnumerator SalonDoorQueueLimit() => Run(nameof(SalonDoorQueueLimit));

        [UnityTest]
        public IEnumerator SalonDoorSeatsFirstWaiting() => Run(nameof(SalonDoorSeatsFirstWaiting));

        [UnityTest]
        public IEnumerator SalonDoorMissesEndRoundOnce() => Run(nameof(SalonDoorMissesEndRoundOnce));

        [UnityTest]
        public IEnumerator SalonDoorTimeoutAndReplay() => Run(nameof(SalonDoorTimeoutAndReplay));

        [UnityTest]
        public IEnumerator SalonDoorTutorialFreezesPatience() => Run(nameof(SalonDoorTutorialFreezesPatience));

        [UnityTest]
        public IEnumerator SalonDoorRefillsPatienceOnSeat() => Run(nameof(SalonDoorRefillsPatienceOnSeat));

        [UnityTest]
        public IEnumerator SalonPatienceTierFixedDuringRound() => Run(nameof(SalonPatienceTierFixedDuringRound));

        [UnityTest]
        public IEnumerator SalonCompletedRoundsOnlyOnTimeout() => Run(nameof(SalonCompletedRoundsOnlyOnTimeout));

        [UnityTest]
        public IEnumerator OldSaveStartsAtZeroCompletedRounds() => Run(nameof(OldSaveStartsAtZeroCompletedRounds));

        [UnityTest]
        public IEnumerator SalonMissingCakeCustomerLeaves() => Run(nameof(SalonMissingCakeCustomerLeaves));

        [UnityTest]
        public IEnumerator SalonMissingCakePenaltySettings() => Run(nameof(SalonMissingCakePenaltySettings));

        [UnityTest]
        public IEnumerator SalonSliceInHandOrTrayCounts() => Run(nameof(SalonSliceInHandOrTrayCounts));

        [UnityTest]
        public IEnumerator SalonSoldOutClosesRound() => Run(nameof(SalonSoldOutClosesRound));

        [UnityTest]
        public IEnumerator SalonNoCakeGoesToKitchen() => Run(nameof(SalonNoCakeGoesToKitchen));

        [UnityTest]
        public IEnumerator SalonWaitingLimitStopsArrivals() => Run(nameof(SalonWaitingLimitStopsArrivals));

        [UnityTest]
        public IEnumerator SalonExtraTableRaisesSale() => Run(nameof(SalonExtraTableRaisesSale));

        [UnityTest]
        public IEnumerator UpgradeCardShowsSalePercent() => Run(nameof(UpgradeCardShowsSalePercent));

        [UnityTest]
        public IEnumerator UpgradeCardsShowIconsAndFit() => Run(nameof(UpgradeCardsShowIconsAndFit));

        [UnityTest]
        public IEnumerator CabinetStripClearOfTopBar() => Run(nameof(CabinetStripClearOfTopBar));

        [UnityTest]
        public IEnumerator SalonRoundEndTotalMatchesWallet() => Run(nameof(SalonRoundEndTotalMatchesWallet));

        [UnityTest]
        public IEnumerator SalonRoundEndTapSkipsReveal() => Run(nameof(SalonRoundEndTapSkipsReveal));

        [UnityTest]
        public IEnumerator SalonRoundEndReplayDuringReveal() => Run(nameof(SalonRoundEndReplayDuringReveal));

        [UnityTest]
        public IEnumerator SalonRoundEndAdBonusDuringReveal() => Run(nameof(SalonRoundEndAdBonusDuringReveal));

        [UnityTest]
        public IEnumerator ButtonEdgePressesClick() => Run(nameof(ButtonEdgePressesClick));

        [UnityTest]
        public IEnumerator TutorialSkipPressKeepsGuideStill() => Run(nameof(TutorialSkipPressKeepsGuideStill));

        [UnityTest]
        public IEnumerator ButtonScaleReturnsToOne() => Run(nameof(ButtonScaleReturnsToOne));

        [UnityTest]
        public IEnumerator SalonRoundEndConfetti() => Run(nameof(SalonRoundEndConfetti));

        [UnityTest]
        public IEnumerator SalonRoundEndButtonsIgnoreEarlyTaps() => Run(nameof(SalonRoundEndButtonsIgnoreEarlyTaps));

        [UnityTest]
        public IEnumerator SalonRoundEndReasonTexts() => Run(nameof(SalonRoundEndReasonTexts));

        [UnityTest]
        public IEnumerator SalonRoundEndOutOfCakeGoesToKitchen() => Run(nameof(SalonRoundEndOutOfCakeGoesToKitchen));

        [UnityTest]
        public IEnumerator SalonSadArtFallsBackToImpatient() => Run(nameof(SalonSadArtFallsBackToImpatient));

        [UnityTest]
        public IEnumerator KitchenMixStraightStrokes() => Run(nameof(KitchenMixStraightStrokes));

        [UnityTest]
        public IEnumerator FinishCoverFeelsDone() => Run(nameof(FinishCoverFeelsDone));

        [UnityTest]
        public IEnumerator LastCutCelebrates() => Run(nameof(LastCutCelebrates));

        [UnityTest]
        public IEnumerator RosesSurviveCover() => Run(nameof(RosesSurviveCover));

        [UnityTest]
        public IEnumerator KitchenIdleHints() => Run(nameof(KitchenIdleHints));

        [UnityTest]
        public IEnumerator OrderDecorateFeelsDone() => Run(nameof(OrderDecorateFeelsDone));

        private static IEnumerator Run(string scenario) => (IEnumerator)Invoke("Run", scenario);

        // Yansımanın tek noktası. İstisna sarmalanmadan dışarı verilir (Assert hataları okunur kalsın).
        private static object Invoke(string method, params object[] args)
        {
            Type type = Type.GetType(ScenariosType);
            Assert.IsNotNull(type, $"Senaryo sınıfı bulunamadı: {ScenariosType}");
            MethodInfo info = type.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(info, $"Metot bulunamadı: {method}");
            return info.Invoke(null, BindingFlags.DoNotWrapExceptions, null, args, null);
        }
    }
}
