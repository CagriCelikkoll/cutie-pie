using System;
using System.Collections.Generic;
using CutiePie.Ads;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Upgrades;
using UnityEngine;

namespace CutiePie.Kitchen
{
    /// <summary>
    /// Fırın servisi. Erişim: GameManager.Instance.Ovens.
    /// Durumu kendisi tutmaz; tek kaynak SaveSystem'dir (tarif + UTC başlangıç). Süre başlangıç zaman damgasından hesaplanır,
    /// bu yüzden oyun kapalıyken de işler.
    /// Saat kuralı: hesaplarda max(UTC şimdi, son görülen zaman) kullanılır. Cihaz saati geri alınırsa
    /// kapalıyken geçen süre sayılmaz, süre yalnızca oyun açıkken (gerçek süreyle) ilerler; böylece fırın süresiz donmaz.
    /// İleri alınırsa fırın başına tek parti olduğu için en fazla bir parti hazır olur.
    /// GameManager açılışta Initialize, her karede Tick çağırır.
    /// </summary>
    public class OvenService : IOvenService
    {
        private readonly KitchenSettings _settings;
        private readonly StockManager _stock;
        private readonly IAdsService _ads;
        private readonly UpgradeManager _upgrades;

        // OvenReady'nin yayınlandığı fırınlar (fırın başına bir kez; fırın boşalınca/yeniden pişince silinir).
        private readonly HashSet<int> _readyNotified = new HashSet<int>();

        private bool _initialized;

        // Son Tick'in gerçek zamanı; cihaz saati geri alınmışken süre bununla ilerler.
        private double _lastTickRealtime;

        public OvenService(KitchenSettings settings, StockManager stock, IAdsService ads, UpgradeManager upgrades)
        {
            _settings = settings;
            _stock = stock;
            _ads = ads;
            _upgrades = upgrades;

            if (_settings == null)
            {
                Debug.LogWarning("[OvenService] KitchenSettings atanmamış; fırın yok.");
            }
        }

        // ------------------------------------------------------------------ Yaşam döngüsü

        /// <summary>
        /// Kayıt yüklendikten sonra bir kez çağrılır: bilinmeyen tarifli fırınları boşaltır ve
        /// açılışta zaten hazır olan fırınlar için OvenReady yayınlar.
        /// </summary>
        public void Initialize()
        {
            SaveSystem save = SaveSystem.Instance;
            if (_settings == null || save == null || !save.IsLoaded)
            {
                Debug.LogWarning("[OvenService] Kayıt yüklenmeden başlatılamaz.");
                return;
            }

            bool changed = false;
            for (int i = 0; i < Count; i++)
            {
                if (save.TryGetOven(i, out string recipeId, out _) && _settings.FindRecipe(recipeId) == null)
                {
                    Debug.LogWarning($"[OvenService] Fırın {i}: bilinmeyen tarif '{recipeId}', fırın boşaltıldı.");
                    save.SetOven(i, null, 0L);
                    changed = true;
                }
            }

            if (changed)
            {
                save.Save();
            }

            _readyNotified.Clear();
            _initialized = true;
            _lastTickRealtime = GameClock.RealtimeSeconds;
            Tick();
        }

        /// <summary>Her karede çağrılır: son görülen zamanı ilerletir, yeni hazır olan fırınlar için OvenReady yayınlar.</summary>
        public void Tick()
        {
            if (!_initialized || SaveSystem.Instance == null || !SaveSystem.Instance.IsLoaded)
            {
                return;
            }

            AdvanceWhileClockIsBehind();
            long now = NowTicks();
            int count = Count;
            for (int i = 0; i < count; i++)
            {
                if (GetState(i, now) == OvenState.Ready)
                {
                    if (_readyNotified.Add(i))
                    {
                        GameEvents.RaiseOvenReady(i);
                    }
                }
                else
                {
                    _readyNotified.Remove(i);
                }
            }
        }

        // ------------------------------------------------------------------ Sorgular

        /// <summary>
        /// Açık fırın sayısı: startingOvenCount + extra_oven etki değeri (seviyedeki toplam ek fırın), maxOvenCount ile sınırlı.
        /// </summary>
        public int Count
        {
            get
            {
                if (_settings == null)
                {
                    return 0;
                }

                int extraOvens = _upgrades != null && _upgrades.TryGetEffect(UpgradeIds.ExtraOven, out float effect)
                    ? Mathf.RoundToInt(effect)
                    : 0;
                return Mathf.Clamp(_settings.startingOvenCount + extraOvens, 0, _settings.maxOvenCount);
            }
        }

        public OvenState GetState(int ovenIndex) => GetState(ovenIndex, NowTicks());

        public int ReadyCount
        {
            get
            {
                long now = NowTicks();
                return OvenStateMath.CountReady(Count, i => GetState(i, now));
            }
        }

        public string GetRecipeId(int ovenIndex) =>
            TryGetBake(ovenIndex, out RecipeData recipe, out _) ? recipe.id : null;

        public float GetRemainingSeconds(int ovenIndex)
        {
            if (!TryGetBake(ovenIndex, out RecipeData recipe, out long start))
            {
                return 0f;
            }

            long remaining = BakeTicks(recipe) - Elapsed(start, NowTicks());
            return remaining > 0 ? (float)remaining / TimeSpan.TicksPerSecond : 0f;
        }

        // ------------------------------------------------------------------ Komutlar

        public bool StartBake(int ovenIndex, string recipeId)
        {
            SaveSystem save = SaveSystem.Instance;
            if (!CanUse(ovenIndex) || GetState(ovenIndex) != OvenState.Empty)
            {
                return false;
            }

            RecipeData recipe = _settings.FindRecipe(recipeId);
            if (recipe == null || recipe.product == null)
            {
                Debug.LogWarning($"[OvenService] Bilinmeyen ya da ürünü atanmamış tarif: '{recipeId}'.");
                return false;
            }

            if (!save.SetOven(ovenIndex, recipe.id, NowTicks()))
            {
                return false;
            }

            _readyNotified.Remove(ovenIndex);
            save.Save();
            GameEvents.RaiseBakeStarted(ovenIndex, recipe.id);
            return true;
        }

        public bool Collect(int ovenIndex)
        {
            if (!TryGetReadyBatch(ovenIndex, out RecipeData recipe, out long start))
            {
                return false;
            }

            return CollectBatch(ovenIndex, recipe, start, false) != null;
        }

        public BatchCollectResult CollectWithDecoration(int ovenIndex, string frostingId, string toppingId)
        {
            if (!TryGetReadyBatch(ovenIndex, out RecipeData recipe, out long start))
            {
                return null;
            }

            return CollectBatch(ovenIndex, recipe, start, recipe.IsPerfectDecoration(frostingId, toppingId));
        }

        public void SpeedUpWithAd(int ovenIndex, Action<bool> callback)
        {
            // Reklamlar kapalıysa (ilk sürüm) reklam hiç istenmez; parti pişmeye devam eder.
            if (!CanUse(ovenIndex) || GetState(ovenIndex) != OvenState.Baking || _ads == null || !_ads.IsEnabled ||
                !_ads.IsRewardedReady ||
                !TryGetBake(ovenIndex, out RecipeData recipe, out long start))
            {
                callback?.Invoke(false);
                return;
            }

            _ads.ShowRewarded(watched =>
            {
                // Reklam sırasında fırın değişmiş olabilir (toplandı, süre doldu, kayıt silindi): aynı parti hâlâ pişiyor olmalı.
                bool samePartyBaking = watched &&
                                       TryGetBake(ovenIndex, out RecipeData current, out long currentStart) &&
                                       current == recipe && currentStart == start &&
                                       GetState(ovenIndex) == OvenState.Baking;

                if (samePartyBaking)
                {
                    MakeReady(ovenIndex, recipe);
                }

                callback?.Invoke(samePartyBaking);
            });
        }

#if UNITY_EDITOR
        /// <summary>Yalnızca editör (test menüsü): pişen tüm partileri anında hazır yapar.</summary>
        public void FinishAllForDebug()
        {
            for (int i = 0; i < Count; i++)
            {
                if (GetState(i) == OvenState.Baking && TryGetBake(i, out RecipeData recipe, out _))
                {
                    MakeReady(i, recipe);
                }
            }
        }
#endif

        // ------------------------------------------------------------------ Yardımcılar

        // Fırın kullanılabilir, Ready ve içinde bilinen bir tarif varsa true.
        private bool TryGetReadyBatch(int ovenIndex, out RecipeData recipe, out long startUtcTicks)
        {
            recipe = null;
            startUtcTicks = 0L;
            return CanUse(ovenIndex) && GetState(ovenIndex) == OvenState.Ready &&
                   TryGetBake(ovenIndex, out recipe, out startUtcTicks);
        }

        // Ortak toplama yolu (Collect ve CollectWithDecoration). Çift toplama güvenliği: fırın, stok eklenmeden ÖNCE ve aynı
        // çağrı içinde boşaltılır; bu yüzden aynı partiye gelen ikinci çağrı fırını Empty bulur ve hiçbir şey eklemez.
        // Stok eklenemezse (kayıt yok, geçersiz ürün) fırın eski hâline döner ve null döner. Dolap doluysa fırın yine boşalır.
        private BatchCollectResult CollectBatch(int ovenIndex, RecipeData recipe, long start, bool perfect)
        {
            SaveSystem save = SaveSystem.Instance;
            string productId = recipe.product.id;
            int bonus = KitchenBatchMath.BonusSlices(perfect, _settings.perfectDecorationBonusSlices);
            int total = KitchenBatchMath.TotalSlices(recipe.slicesPerBatch, perfect, _settings.perfectDecorationBonusSlices);

            save.SetOven(ovenIndex, null, 0L);
            if (_stock == null || !_stock.Add(productId, total, out int added))
            {
                save.SetOven(ovenIndex, recipe.id, start);
                return null;
            }

            // Add yalnızca dilim eklendiyse kaydeder; dolap doluyken boşalan fırın da diske yazılsın.
            if (added == 0)
            {
                save.Save();
            }

            _readyNotified.Remove(ovenIndex);
            GameEvents.RaiseBatchCollected(productId, added);

            return new BatchCollectResult
            {
                productId = productId,
                baseSlices = recipe.slicesPerBatch,
                bonusSlices = bonus,
                perfect = perfect,
                addedSlices = added,
                lostSlices = total - added
            };
        }

        // Partiyi hemen hazır yapar: başlangıç, pişme süresi kadar geriye çekilir. Kaydeder ve OvenReady yayınlar.
        private void MakeReady(int ovenIndex, RecipeData recipe)
        {
            SaveSystem save = SaveSystem.Instance;
            save.SetOven(ovenIndex, recipe.id, NowTicks() - BakeTicks(recipe));
            save.Save();

            if (_readyNotified.Add(ovenIndex))
            {
                GameEvents.RaiseOvenReady(ovenIndex);
            }
        }

        private OvenState GetState(int ovenIndex, long nowTicks)
        {
            bool hasBake = TryGetBake(ovenIndex, out RecipeData recipe, out long start);
            return OvenStateMath.StateAt(hasBake, start, hasBake ? BakeTicks(recipe) : 0L, nowTicks);
        }

        // Fırın geçerli ve içinde bilinen bir tarif varsa true.
        private bool TryGetBake(int ovenIndex, out RecipeData recipe, out long startUtcTicks)
        {
            recipe = null;
            startUtcTicks = 0L;
            SaveSystem save = SaveSystem.Instance;
            if (_settings == null || save == null || ovenIndex < 0 || ovenIndex >= Count ||
                !save.TryGetOven(ovenIndex, out string recipeId, out startUtcTicks))
            {
                return false;
            }

            recipe = _settings.FindRecipe(recipeId);
            return recipe != null && recipe.product != null;
        }

        private bool CanUse(int ovenIndex)
        {
            SaveSystem save = SaveSystem.Instance;
            return _settings != null && save != null && save.IsLoaded && ovenIndex >= 0 && ovenIndex < Count;
        }

        // Cihaz saati son görülen zamanın gerisindeyse (geri alınmış) son görülen zaman, oyun açıkken geçen gerçek süre kadar
        // ilerletilir. Saat normalse son görülen zaman yalnızca saatten gelir.
        private void AdvanceWhileClockIsBehind()
        {
            double realtime = GameClock.RealtimeSeconds;
            long elapsed = (long)((realtime - _lastTickRealtime) * TimeSpan.TicksPerSecond);
            _lastTickRealtime = realtime;

            SaveSystem save = SaveSystem.Instance;
            save.AdvanceLastSeen(OvenStateMath.AdvanceLastSeen(save.LastSeenUtcTicks, GameClock.UtcNow.Ticks, elapsed));
        }

        // Saat kuralı: şimdiki zaman son görülen zamanın gerisine düşmez.
        private static long NowTicks()
        {
            long now = GameClock.UtcNow.Ticks;
            SaveSystem save = SaveSystem.Instance;
            if (save == null)
            {
                return now;
            }

            save.AdvanceLastSeen(now);
            return Math.Max(now, save.LastSeenUtcTicks);
        }

        // Başlangıç ileride görünse de (bozuk kayıt) geçen süre negatif olmaz.
        private static long Elapsed(long startTicks, long nowTicks) => OvenStateMath.Elapsed(startTicks, nowTicks);

        private static long BakeTicks(RecipeData recipe) => recipe.bakeSeconds * TimeSpan.TicksPerSecond;
    }
}
