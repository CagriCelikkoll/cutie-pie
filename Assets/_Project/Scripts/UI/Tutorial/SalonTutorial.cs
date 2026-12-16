using System;
using CutiePie.Core;
using CutiePie.Salon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CutiePie.UI
{
    /// <summary>
    /// Salon'un ilk açılış rehberi (G34). Salon.unity'de SalonTutorial.prefab örneğinin kökündedir; sahne bağlantılarını
    /// "Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle" menüsü yapar.
    /// - İlk müşteri masasına oturunca (GameEvents.CustomerSeated) açılır; rehber gösterildiyse hiç dinlemez.
    ///   Stok uyarısı açıkken müşteri gelmediği için ikisi çakışmaz.
    /// - Balonlar: 1) oturan müşteri (sipariş balonu ve sabır çubuğu dahil), 2) hazırlama alanı (raflar, yığınlar, tezgâh),
    ///   3) müşterinin masası + üst bardaki kalpler.
    /// - Rehber açıkken oyun durur: Time.timeScale = 0 (round süresi, sabır, müşteri üretimi) ve SalonInput kilitlenir.
    ///   Yalnızca kendi yaptığını geri alır (zamanı o durdurduysa 1'e döndürür, girdiyi o kilitlediyse açar). Rehber kapanınca,
    ///   bileşen kapanınca ve aktif sahne değişince MUTLAKA geri alınır. Girdi kilitliyken SalonHud Mola'yı açmaz.
    /// </summary>
    [RequireComponent(typeof(ScreenTutorial))]
    public class SalonTutorial : MonoBehaviour
    {
        // Geri yüklenen zaman ölçeği (oyunun normal hızı; denge değeri değildir).
        private const float NormalTimeScale = 1f;

        private const int StepCustomer = 0;
        private const int StepPrepArea = 1;
        private const int StepDeliver = 2;

        [SerializeField] private ScreenTutorial tutorial;

        [Tooltip("Müşterinin masasını bulmak için.")]
        [SerializeField] private TableManager tableManager;

        [Tooltip("Hazırlama alanı: pasta ve içecek rafları, tepsi/tabak yığınları, hazırlık tezgâhı.")]
        [SerializeField] private Transform[] prepAreaTargets = Array.Empty<Transform>();

        [Tooltip("Üst bar (kalpler vurgulanır).")]
        [SerializeField] private SalonHud hud;

        private bool pausedTime;
        private bool lockedInput;

        private void Awake()
        {
            if (tutorial == null)
            {
                tutorial = GetComponent<ScreenTutorial>();
            }

            if (tableManager == null || hud == null || prepAreaTargets == null || prepAreaTargets.Length == 0)
            {
                Debug.LogWarning("[SalonTutorial] Sahne bağlantıları eksik; 'Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle' " +
                                 "menüsünü çalıştırın. Eksik hedefler vurgulanmaz.", this);
            }
        }

        private void OnEnable()
        {
            if (tutorial != null && tutorial.Overlay != null)
            {
                tutorial.Overlay.Opened += HandleOpened;
                tutorial.Overlay.Closed += HandleClosed;
            }

            if (tutorial != null && !tutorial.IsDone)
            {
                GameEvents.CustomerSeated += HandleCustomerSeated;
            }

            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
        }

        private void OnDisable()
        {
            if (tutorial != null && tutorial.Overlay != null)
            {
                tutorial.Overlay.Opened -= HandleOpened;
                tutorial.Overlay.Closed -= HandleClosed;
            }

            GameEvents.CustomerSeated -= HandleCustomerSeated;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            Restore();
        }

        private void HandleCustomerSeated(CustomerInfo info)
        {
            if (tutorial == null || tutorial.IsDone)
            {
                GameEvents.CustomerSeated -= HandleCustomerSeated;
                return;
            }

            Table table = null;
            if (tableManager != null)
            {
                tableManager.TryGetTable(info.TableIndex, out table);
            }

            Transform customer = table != null && table.Occupant != null ? table.Occupant.transform : null;
            Transform tableTf = table != null ? table.transform : null;
            Transform hearts = hud != null ? hud.HeartsRoot : null;

            tutorial.SetTargets(StepCustomer, customer != null ? customer : tableTf);
            tutorial.SetTargets(StepPrepArea, prepAreaTargets);
            tutorial.SetTargets(StepDeliver, tableTf, hearts);

            if (tutorial.TryShow())
            {
                GameEvents.CustomerSeated -= HandleCustomerSeated;
            }
        }

        // ------------------------------------------------------------------ Duraklatma

        private void HandleOpened()
        {
            if (!pausedTime && Time.timeScale > 0f)
            {
                Time.timeScale = 0f;
                pausedTime = true;
            }

            if (!SalonInput.IsLocked)
            {
                SalonInput.Lock();
                lockedInput = true;
            }
        }

        private void HandleClosed() => Restore();

        private void HandleActiveSceneChanged(Scene previous, Scene next) => Restore();

        private void Restore()
        {
            if (pausedTime)
            {
                pausedTime = false;
                Time.timeScale = NormalTimeScale;
            }

            if (lockedInput)
            {
                lockedInput = false;
                SalonInput.Unlock();
            }
        }
    }
}
