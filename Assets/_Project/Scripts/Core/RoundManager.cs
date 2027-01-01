using System;
using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.Core
{
    /// <summary>
    /// Round süresini, kaçırmaları, komboyu ve round toplamlarını yönetir; RoundStarted, MissesChanged ve RoundEnded yayınlar.
    /// Ödeme ve bahşişi EconomyManager ekler; burada yalnızca round sonunda kombo farkı eklenir.
    /// Singleton değildir: Salon sahnesindeki prefab'a Inspector referansıyla erişilir.
    /// </summary>
    public class RoundManager : MonoBehaviour
    {
        [SerializeField] private ComboSettings comboSettings;

        [Tooltip("Açıksa sahne başında SaveSystem'deki mevcut seviyeyle round başlar.")]
        [SerializeField] private bool autoStart = true;

        private int _paymentTotal;
        private int _tipsTotal;
        private int _comboBonusTotal;
        private int _highestStreak;
        private int _misses;
        private int _customersWithoutCake;

        // Pastası olmadığı için gidenlerin götürdüğü can (ayarı kapalıyken 0); sonuçtaki kaçırma sayısına girmez.
        private int _missesWithoutCake;

        /// <summary>Round sürüyor mu.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Son başlatılan round'un seviyesi; henüz round başlamadıysa null.</summary>
        public LevelData CurrentLevel { get; private set; }

        /// <summary>Kalan süre (saniye).</summary>
        public float RemainingSeconds { get; private set; }

        /// <summary>Şu anki art arda başarılı teslim sayısı.</summary>
        public int CurrentStreak { get; private set; }

        /// <summary>Bu round'daki kaçırma sayısı. Değişince GameEvents.MissesChanged yayınlanır.</summary>
        public int Misses => _misses;

        /// <summary>Round'u bitiren kaçırma sınırı (CurrentLevel.maxMisses); henüz round başlamadıysa 0.</summary>
        public int MaxMisses => CurrentLevel != null ? CurrentLevel.maxMisses : 0;

        /// <summary>Şu anki seriye karşılık gelen kombo çarpanı.</summary>
        public float CurrentMultiplier => comboSettings.GetMultiplier(CurrentStreak);

        private void OnEnable()
        {
            GameEvents.CustomerServed += HandleCustomerServed;
            GameEvents.CustomerLeftAngry += HandleCustomerLeftAngry;
            GameEvents.WrongOrderDelivered += HandleWrongOrderDelivered;
            GameEvents.CustomerLeftWithoutCake += HandleCustomerLeftWithoutCake;
            GameEvents.SalonSoldOut += HandleSalonSoldOut;
        }

        private void OnDisable()
        {
            GameEvents.CustomerServed -= HandleCustomerServed;
            GameEvents.CustomerLeftAngry -= HandleCustomerLeftAngry;
            GameEvents.WrongOrderDelivered -= HandleWrongOrderDelivered;
            GameEvents.CustomerLeftWithoutCake -= HandleCustomerLeftWithoutCake;
            GameEvents.SalonSoldOut -= HandleSalonSoldOut;
        }

        // OnEnable yerine Start: sahnedeki dinleyiciler RoundStarted'ı kaçırmasın.
        private void Start()
        {
            if (autoStart)
            {
                StartRound();
            }
        }

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }

            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
            if (RemainingSeconds <= 0f)
            {
                EndRound(RoundEndReason.TimeUp);
            }
        }

        /// <summary>SaveSystem'deki mevcut seviyeyle round başlatır ("Tekrar oyna" bunu kullanır).</summary>
        public void StartRound()
        {
            if (SaveSystem.Instance == null)
            {
                Debug.LogError("[RoundManager] SaveSystem yok, mevcut seviye alınamadı.");
                return;
            }

            StartRound(SaveSystem.Instance.CurrentLevel);
        }

        /// <summary>Belirli bir seviyeyle round başlatır.</summary>
        public void StartRound(LevelData level)
        {
            if (level == null)
            {
                Debug.LogError("[RoundManager] Seviye verisi boş, round başlatılamadı.");
                return;
            }

            if (IsRunning)
            {
                Debug.LogWarning("[RoundManager] Round zaten sürüyor, yeni başlatma yok sayıldı.");
                return;
            }

            CurrentLevel = level;
            RemainingSeconds = level.roundDurationSeconds;
            CurrentStreak = 0;
            _paymentTotal = 0;
            _tipsTotal = 0;
            _comboBonusTotal = 0;
            _highestStreak = 0;
            _misses = 0;
            _customersWithoutCake = 0;
            _missesWithoutCake = 0;
            IsRunning = true;

            GameEvents.RaiseRoundStarted(level);

            // Kaçırma göstergesi ilk değeri sahne açılışında sorgulamadan alsın.
            GameEvents.RaiseMissesChanged(_misses, MaxMisses);
        }

        /// <summary>
        /// Round'u yarıda bırakır (Salon'daki Mola kartının "Çık" düğmesi bunu çağırır) ve Shop'a gider.
        /// - Altın: yalnızca servis anında eklenen ödeme ve bahşiş korunur (EconomyManager onları zaten eklemiştir).
        ///   Kombo farkı round sonunda eklendiği için yarıda bırakmada EKLENMEZ.
        /// - Yıldız hesaplanmaz, seviye rekoru (ProgressService) yazılmaz; RoundEnded yayınlanmaz, round sonu ekranı açılmaz;
        ///   yeni GameEvents olayı yoktur.
        /// - Time.timeScale 1'e döner (Mola kartı onu 0 yapmış olabilir); kayıt hemen yazılır (altın ve round içinde düşen stok).
        /// Round sürmüyorsa hiçbir şey yapmaz ve false döner.
        /// </summary>
        public bool AbandonRound()
        {
            if (!IsRunning)
            {
                return false;
            }

            IsRunning = false;
            CurrentStreak = 0;
            Time.timeScale = 1f;

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.Save();
            }
            else
            {
                Debug.LogError("[RoundManager] SaveSystem yok; yarıda bırakılan round kaydedilemedi.");
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToShop();
            }

            return true;
        }

        private void HandleCustomerServed(CustomerInfo customer, int payment, int tip)
        {
            if (!IsRunning)
            {
                return;
            }

            CurrentStreak++;
            _highestStreak = Mathf.Max(_highestStreak, CurrentStreak);
            _paymentTotal += payment;
            _tipsTotal += tip;
            _comboBonusTotal += CalculateComboBonus(payment, CurrentMultiplier);
        }

        private void HandleCustomerLeftAngry(CustomerInfo customer)
        {
            if (!IsRunning)
            {
                return;
            }

            LoseLife();
        }

        // Kaçırma: kombo sıfırlanır, bir can gider; sınıra ulaşıldıysa round biter.
        private void LoseLife()
        {
            CurrentStreak = 0;
            _misses++;

            // Önce gösterge güncellenir; round bu kaçırmayla bitiyorsa RoundEnded bundan sonra gelir.
            GameEvents.RaiseMissesChanged(_misses, MaxMisses);
            if (_misses >= CurrentLevel.maxMisses)
            {
                EndRound(RoundEndReason.TooManyMisses);
            }
        }

        private void HandleCustomerLeftWithoutCake(CustomerInfo customer, bool resetCombo, bool costsLife)
        {
            if (!IsRunning)
            {
                return;
            }

            _customersWithoutCake++;
            if (costsLife)
            {
                _missesWithoutCake++;
                LoseLife();
            }
            else if (resetCombo)
            {
                CurrentStreak = 0;
            }
        }

        private void HandleSalonSoldOut()
        {
            if (IsRunning)
            {
                EndRound(RoundEndReason.SoldOut);
            }
        }

        private void HandleWrongOrderDelivered(CustomerInfo customer)
        {
            if (IsRunning)
            {
                CurrentStreak = 0;
            }
        }

        private void EndRound(RoundEndReason reason)
        {
            IsRunning = false;

            // RoundEnded'da SaveSystem kayıt yapar; kaydın kombo farkını içermesi için önce eklenir.
            AddComboBonusToEconomy();

            int goldEarned = _paymentTotal + _tipsTotal + _comboBonusTotal;
            var result = new RoundResult
            {
                goldEarned = goldEarned,
                tipsEarned = _tipsTotal,
                comboBonusEarned = _comboBonusTotal,
                highestCombo = _highestStreak,
                stars = CalculateStars(CurrentLevel, goldEarned),
                misses = _misses - _missesWithoutCake,
                customersWithoutCake = _customersWithoutCake,
                completed = reason != RoundEndReason.TooManyMisses,
                endReason = reason,
                levelId = CurrentLevel.id
            };

            // Rekor olay yayınlanmadan yazılır: round sonu ekranı rekor alanlarını hazır bulur,
            // SaveSystem de RoundEnded'daki kayıtta rekoru diske yazar (dinleyici sırasına bağlı kalınmaz).
            RecordProgress(result);
            GameEvents.RaiseRoundEnded(result);
        }

        private static void RecordProgress(RoundResult result)
        {
            ProgressService progress = GameManager.Instance != null ? GameManager.Instance.Progress : null;
            if (progress == null)
            {
                Debug.LogWarning("[RoundManager] ProgressService yok; round rekoru yazılmadı.");
                return;
            }

            progress.RecordRound(result);
        }

        private void AddComboBonusToEconomy()
        {
            if (EconomyManager.Instance == null)
            {
                Debug.LogError("[RoundManager] EconomyManager yok, kombo farkı eklenemedi.");
                return;
            }

            EconomyManager.Instance.Add(CurrencyType.Gold, _comboBonusTotal);
        }

        // Yarım değerler yukarı yuvarlanır; Mathf.RoundToInt 2,5'i 2'ye, 3,5'i 4'e yuvarlardı.
        private static int CalculateComboBonus(int payment, float multiplier) =>
            (int)Math.Round(payment * (multiplier - 1f), MidpointRounding.AwayFromZero);

        private static int CalculateStars(LevelData level, int goldEarned)
        {
            int stars = 0;
            foreach (int threshold in level.starGoldThresholds)
            {
                if (goldEarned < threshold)
                {
                    break;
                }

                stars++;
            }

            return stars;
        }
    }
}
