using System;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Kitchen;
using CutiePie.Upgrades;
using UnityEngine;

namespace CutiePie.UI.Testing
{
    /// <summary>
    /// Yalnızca KitchenFlowTest sahnesi için (Scenes/Test/KitchenFlowTest.unity, Build Settings dışı; Boot atlanır).
    /// Mutfak akışını Kitchen.unity'ye dokunmadan bağlar (Altyapı'nın KitchenScreen'de yapacağı bağlantıların aynısı):
    /// - Pasta Dolabı RecipeChosen → dolap gizlenir, CounterPanel.Begin(id).
    /// - CounterPanel BakingStarted / Cancelled → dolap yeniden açılır.
    /// - CounterPanel UnlockRequested → UpgradesPanel.Open(UpgradeIds.ExtraOven) (sahnede mağaza yoksa yalnızca log).
    /// - G25: Pasta Dolabı "Çıkar" → DecorateAndSliceCollectHandler → CakeFinishPanel (Süsle/Dilimle);
    ///   CakeFinishPanel Opened → dolap gizlenir, Closed → dolap yeniden açılır.
    /// Boot'un yaptığını taklit eder: kaydı yükler ve fırın servisini başlatır. Gerçek kayıt dosyası kullanılır
    /// (sıfırlamak için "Cutie Pie/Kaydı Sil"). Ekrandaki butonlar: pişirmeyi ×10 hızlandır (editörde saat kaydırma),
    /// fırınları sıfırla, hepsini hemen pişir, ek fırın ±1, tarif başına stok ayarla, adım 1–2'yi otomatik bitir,
    /// süslemeyi tarife uygun yap, kesimleri otomatik bitir, "Çıkar" davranışını değiştir (Süsle ↔ G24 doğrudan toplama).
    /// Geliştirici aracıdır; metinleri yerelleştirilmez.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class KitchenFlowTestHarness : MonoBehaviour
    {
        private const float FastMultiplier = 10f;
        private static readonly int[] QuickAmounts = { 0, 8, 16 };

        [SerializeField] private CakeCabinetPanel cabinet;
        [SerializeField] private CounterPanel counter;

        [Tooltip("İsteğe bağlı: kilitli fırına dokununca açılacak geliştirme mağazası.")]
        [SerializeField] private UpgradesPanel upgrades;

        [Tooltip("G25 Süsle/Dilimle ekranı; atanmazsa \"Çıkar\" G24'teki gibi doğrudan toplar.")]
        [SerializeField] private CakeFinishPanel finish;

        private bool fast;
        private bool decorateOnCollect = true;
        private string lastEvent;
        private Vector2 scroll;
        private GUIStyle eventStyle;

        private static GameManager Game => GameManager.Instance;

        private static KitchenSettings Kitchen => Game != null && Game.Config != null ? Game.Config.kitchen : null;

        private void Start()
        {
            SaveSystem save = SaveSystem.Instance;
            if (save == null || Game == null)
            {
                Debug.LogError("[KitchenFlowTest] GameManager/SaveSystem yok; sahneyi 'Cutie Pie/Test/Mutfak Akış Test Sahnesini Kur' ile yeniden kurun.", this);
                return;
            }

            // Boot'tan gelindiyse (kayıt yüklü) hiçbir şey yapılmaz.
            if (!save.IsLoaded)
            {
                save.LoadAndApply();

                // Yalnızca test: Initialize arayüzde yok, somut servis üzerinden çağrılır (OvenPanelTestHarness gibi).
                if (Game.Ovens is OvenService service)
                {
                    service.Initialize();
                }
            }

            if (cabinet != null)
            {
                cabinet.RecipeChosen += HandleRecipeChosen;
            }

            if (counter != null)
            {
                counter.BatterReady += HandleBatterReady;
                counter.BakingStarted += HandleBakingStarted;
                counter.Cancelled += HandleCancelled;
                counter.UnlockRequested += HandleUnlockRequested;
            }

            if (finish != null)
            {
                finish.Opened += HandleFinishOpened;
                finish.Closed += HandleFinishClosed;
            }

            ApplyCollectHandler();
        }

        private void OnDestroy()
        {
            if (cabinet != null)
            {
                cabinet.RecipeChosen -= HandleRecipeChosen;
            }

            if (counter != null)
            {
                counter.BatterReady -= HandleBatterReady;
                counter.BakingStarted -= HandleBakingStarted;
                counter.Cancelled -= HandleCancelled;
                counter.UnlockRequested -= HandleUnlockRequested;
            }

            if (finish != null)
            {
                finish.Opened -= HandleFinishOpened;
                finish.Closed -= HandleFinishClosed;
            }
        }

        // ×10: gerçek saat her karede (çarpan - 1) x dt kadar ileri kaydırılır. Yalnızca editörde (GameClock.DebugOffset).
        private void Update()
        {
#if UNITY_EDITOR
            if (fast)
            {
                GameClock.DebugOffset += TimeSpan.FromSeconds(Time.unscaledDeltaTime * (FastMultiplier - 1f));
            }
#endif
        }

        // ------------------------------------------------------------------ Akış

        private void HandleRecipeChosen(string recipeId)
        {
            Log($"RecipeChosen: {recipeId}");
            if (counter != null && counter.Begin(recipeId))
            {
                cabinet.Hide();
            }
            else
            {
                Log($"Begin başarısız: {recipeId}");
            }
        }

        private void HandleBatterReady(string recipeId) => Log($"BatterReady: {recipeId}");

        private void HandleBakingStarted(string recipeId)
        {
            Log($"BakingStarted: {recipeId}");
            ShowCabinet();
        }

        private void HandleCancelled(string recipeId)
        {
            Log($"Cancelled: {recipeId}");
            ShowCabinet();
        }

        private void HandleUnlockRequested()
        {
            if (upgrades != null)
            {
                Log("UnlockRequested → UpgradesPanel.Open(extra_oven)");
                upgrades.Open(UpgradeIds.ExtraOven);
            }
            else
            {
                Log("UnlockRequested (sahnede UpgradesPanel yok)");
            }
        }

        // Süsle/Dilimle (G25) ya da G24'teki doğrudan toplama (null → DirectOvenCollectHandler).
        private void ApplyCollectHandler()
        {
            if (cabinet != null)
            {
                cabinet.CollectHandler = decorateOnCollect && finish != null ? new DecorateAndSliceCollectHandler(finish) : null;
            }
        }

        private void HandleFinishOpened(int ovenIndex)
        {
            Log($"Süsle açıldı: fırın {ovenIndex + 1}");
            if (cabinet != null)
            {
                cabinet.Hide();
            }
        }

        private void HandleFinishClosed(BatchCollectResult result)
        {
            Log(result == null
                ? "Süsle kapandı: parti toplanamadı"
                : $"Toplandı: {result.productId} +{result.addedSlices} (taban {result.baseSlices}, bonus {result.bonusSlices}, " +
                  $"kusursuz {result.perfect}, kayıp {result.lostSlices})");
            ShowCabinet();
        }

        private void ShowCabinet()
        {
            if (cabinet != null)
            {
                cabinet.ClearSelection();
                cabinet.Show();
            }
        }

        private void Log(string message)
        {
            lastEvent = message;
            Debug.Log($"[KitchenFlowTest] {message}");
        }

        // ------------------------------------------------------------------ Test araçları

        // Kayıtta dolu olan fırınlar boşaltılır (liste uzatılmaz). Olay yayınlanmaz; paneller kare başı kontrolle yakalar.
        private static void ResetOvens()
        {
            SaveSystem save = SaveSystem.Instance;
            KitchenSettings kitchen = Kitchen;
            if (save == null || kitchen == null)
            {
                return;
            }

            int count = Mathf.Max(kitchen.maxOvenCount, Game.Ovens != null ? Game.Ovens.Count : 0);
            for (int i = 0; i < count; i++)
            {
                if (save.TryGetOven(i, out _, out _))
                {
                    save.SetOven(i, null, 0L);
                }
            }

            save.Save();
        }

        private static void FinishAll()
        {
#if UNITY_EDITOR
            if (Game != null && Game.Ovens is OvenService service)
            {
                service.FinishAllForDebug();
            }
#endif
        }

        // Geliştirme asset'i olmadan fırın sayısını denemek için seviye doğrudan kayda yazılır (OvenPanelTestHarness gibi).
        private static void SetExtraOvenLevel(int level)
        {
            SaveSystem.Instance.SetUpgradeLevel(UpgradeIds.ExtraOven, Mathf.Max(0, level));
            SaveSystem.Instance.Save();
        }

        // Hedef değere StockManager.Add/TryTake ile gidilir; ikisi de StockChanged yayınlar (Add kapasitede kırpar).
        private static void SetStock(string productId, int target)
        {
            StockManager stock = Game != null ? Game.Stock : null;
            if (stock == null)
            {
                return;
            }

            int current = stock.Get(productId);
            if (target > current)
            {
                stock.Add(productId, target - current);
            }
            else if (target < current)
            {
                stock.TryTake(productId, current - target);
            }
        }

        private void OnGUI()
        {
            SaveSystem save = SaveSystem.Instance;
            if (save == null || Game == null || Game.Ovens == null)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(10f, Screen.height - 410f, 400f, 400f), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);

            IOvenService ovens = Game.Ovens;
            GUILayout.Label($"Fırın: {ovens.Count} açık, hazır {ovens.ReadyCount}   (extra_oven {save.GetUpgradeLevel(UpgradeIds.ExtraOven)})");
            for (int i = 0; i < ovens.Count; i++)
            {
                GUILayout.Label($"  {i + 1}: {ovens.GetState(i)} {ovens.GetRecipeId(i) ?? ""} {ovens.GetRemainingSeconds(i):0}s");
            }

            if (counter != null)
            {
                GUILayout.Label($"Tezgâh: {counter.RecipeId ?? "-"}  hamur hazır: {counter.IsBatterReady}  kalıp dolu: {counter.IsPanFilled}");
            }

#if UNITY_EDITOR
            if (GUILayout.Button(fast ? "Pişirme ×10: AÇIK (kapat)" : "Pişirmeyi hızlandır (×10)"))
            {
                fast = !fast;
            }
#endif

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fırınları sıfırla"))
            {
                ResetOvens();
            }

            if (GUILayout.Button("Hepsini hemen pişir"))
            {
                FinishAll();
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            int level = save.GetUpgradeLevel(UpgradeIds.ExtraOven);
            if (GUILayout.Button("Ek fırın +1"))
            {
                SetExtraOvenLevel(level + 1);
            }

            if (GUILayout.Button("Ek fırın -1") && level > 0)
            {
                SetExtraOvenLevel(level - 1);
            }

            GUILayout.EndHorizontal();

            if (counter != null && GUILayout.Button("Adım 1–2'yi otomatik bitir"))
            {
                counter.AutoCompleteIngredients();
                counter.AutoCompleteMixing();
            }

            DrawFinishControls();

            DrawStockControls();

            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (!string.IsNullOrEmpty(lastEvent))
            {
                eventStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
                GUI.Box(new Rect(Screen.width - 520f, Screen.height - 70f, 510f, 60f), lastEvent, eventStyle);
            }
        }

        // G25: Süsle/Dilimle durumu ve kısayolları.
        private void DrawFinishControls()
        {
            if (finish == null)
            {
                GUILayout.Label("Süsle: sahnede CakeFinishPanel yok (\"Çıkar\" doğrudan toplar)");
                return;
            }

            GUILayout.Label($"Süsle: {finish.StageName}  fırın {(finish.OvenIndex >= 0 ? (finish.OvenIndex + 1).ToString() : "-")}  " +
                            $"krema {finish.SelectedCreamId ?? "-"}  süs {finish.SelectedToppingId ?? "-"}  kesim {finish.CutCount}");

            if (GUILayout.Button(decorateOnCollect ? "\"Çıkar\": Süsle/Dilimle (G24 doğrudana geç)" : "\"Çıkar\": G24 doğrudan (Süsle'ye geç)"))
            {
                decorateOnCollect = !decorateOnCollect;
                ApplyCollectHandler();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Süslemeyi tarife uygun yap"))
            {
                finish.AutoDecoratePerfect();
            }

            if (GUILayout.Button("Kesimleri otomatik bitir"))
            {
                finish.AutoCompleteCuts();
            }

            GUILayout.EndHorizontal();
        }

        private static void DrawStockControls()
        {
            KitchenSettings kitchen = Kitchen;
            StockManager stock = Game.Stock;
            if (kitchen == null || kitchen.recipes == null || stock == null)
            {
                return;
            }

            foreach (RecipeData recipe in kitchen.recipes)
            {
                if (recipe == null || recipe.product == null)
                {
                    continue;
                }

                string productId = recipe.product.id;
                int amount = stock.Get(productId);
                GUILayout.Label($"{recipe.id}: {amount} / {stock.GetCapacity(productId)} dilim");
                GUILayout.BeginHorizontal();
                foreach (int quick in QuickAmounts)
                {
                    if (GUILayout.Button(quick.ToString()))
                    {
                        SetStock(productId, quick);
                    }
                }

                if (GUILayout.Button("-1"))
                {
                    SetStock(productId, amount - 1);
                }

                if (GUILayout.Button("+1"))
                {
                    SetStock(productId, amount + 1);
                }

                GUILayout.EndHorizontal();
            }
        }
    }
}
