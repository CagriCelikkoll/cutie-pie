using CutiePie.Ads;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Kitchen;
using CutiePie.Upgrades;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CutiePie.Core
{
    /// <summary>
    /// Oyun akışı ve sahne geçişleri. Boot sahnesinde durur, sahne değişse de yaşar.
    /// Ortak servislerin (ör. reklam) tek erişim noktasıdır.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private GameConfig config;

        public GameConfig Config => config;

        /// <summary>Reklam servisi. Kullanım: GameManager.Instance.Ads.ShowRewarded(...).</summary>
        public IAdsService Ads { get; private set; }

        /// <summary>Yerelleştirme servisi. Kullanım: GameManager.Instance.Localization.Get("anahtar").</summary>
        public LocalizationService Localization { get; private set; }

        /// <summary>Geliştirme servisi. Kullanım: GameManager.Instance.Upgrades.TryPurchase("id").</summary>
        public UpgradeManager Upgrades { get; private set; }

        /// <summary>Ortak pasta stoğu. Kullanım: GameManager.Instance.Stock.TryTake("id", 1).</summary>
        public StockManager Stock { get; private set; }

        /// <summary>Seviye rekorları ve toplam yıldız. Kullanım: GameManager.Instance.Progress.GetBestScore("level_01").</summary>
        public ProgressService Progress { get; private set; }

        /// <summary>
        /// Android geri tuşu (Escape). Ekranlar IBackHandler olarak OnEnable'da Back.Register(this), OnDisable'da
        /// Back.Unregister(this) yapar; en son kaydolan önce sorulur.
        /// </summary>
        public BackService Back { get; private set; }

        /// <summary>Fırın servisi. Kullanım: GameManager.Instance.Ovens.StartBake(0, "recipeId").</summary>
        public IOvenService Ovens { get; private set; }

        /// <summary>Özel sipariş servisi. Kullanım: GameManager.Instance.Orders.Board.</summary>
        public ICustomOrderService Orders { get; private set; }

        // Ovens'ın somut hâli: Initialize/Tick yalnızca buradan çağrılır, dışarıya IOvenService açılır.
        private OvenService _ovenService;

        // Orders'ın somut hâli: Initialize/Tick yalnızca buradan çağrılır, dışarıya ICustomOrderService açılır.
        private CustomOrderService _orderService;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Boot ikinci kez yüklenirse kopya yöneticiler yok edilir.
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Reklam servisi ayara göre seçilir: kapalıysa DisabledAdsService (AdMob seçimi de fabrikadadır).
            Ads = AdsServiceFactory.Create(config.adsEnabled, this, config.fakeAdDurationSeconds);

            // Kayıt henüz yüklenmedi: geçici olarak defaultLanguage; asıl dil Start'ta ApplyStartupLanguage ile seçilir.
            Localization = new LocalizationService(config.languages, config.defaultLanguage);

            Back = new BackService();

            Upgrades = new UpgradeManager(config.upgrades);

            Stock = new StockManager(config.kitchen, Upgrades);

            Progress = new ProgressService(config.levels);

            // Dolap Kapasitesi alınınca açık ekranlar (dolabın "Dolu" etiketi) yeni kapasiteyle yenilensin.
            GameEvents.UpgradePurchased += HandleUpgradePurchased;

            _ovenService = new OvenService(config.kitchen, Stock, Ads, Upgrades);
            Ovens = _ovenService;

            _orderService = new CustomOrderService(config.kitchen);
            Orders = _orderService;
        }

        private void Start()
        {
            // Boot açılınca önce kayıt yüklenir, sonra ilk oyun sahnesine geçilir.
            if (SceneManager.GetActiveScene().buildIndex == 0)
            {
                if (SaveSystem.Instance != null)
                {
                    SaveSystem.Instance.LoadAndApply();

                    // Kayıtlı dil; yoksa cihaz dili kuralı. Cihaza göre seçilen dil kayda yazılmaz.
                    Localization.ApplyStartupLanguage(SaveSystem.Instance.GetLanguageCode(), Application.systemLanguage,
                        config.deviceFallbackLanguage, config.defaultLanguage);

                    // Kayıt yüklendikten sonra: açılışta hazır olan fırınlar için OvenReady burada yayınlanır.
                    _ovenService.Initialize();

                    // Pano: kapalıyken dolan yenilemeler eklenir, boş yerler doldurulur; CustomOrderBoardChanged yayınlanır.
                    _orderService.Initialize();
                }
                else
                {
                    Debug.LogError("[GameManager] SaveSystem bulunamadı; kayıt yüklenmedi.");
                }

                // Editörde Play başka bir sahnede basıldıysa doğrudan o sahne açılır (build'de her zaman null).
                string editorStartScene = EditorPlayStartScene.Consume();
#if UNITY_EDITOR
                // BootInEditorMarker'lı test sahnesi Build Settings dışındadır; adla değil yoluyla yüklenir.
                if (EditorPlayStartScene.IsScenePath(editorStartScene))
                {
                    UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                        editorStartScene, new LoadSceneParameters(LoadSceneMode.Single));
                    return;
                }
#endif
                LoadScene(string.IsNullOrEmpty(editorStartScene) ? config.firstSceneName : editorStartScene);
            }
        }

        // Fırın ve pano süreleri UTC zaman damgasıyla hesaplanır (timeScale'den etkilenmez); burada yalnızca dolma kontrol edilir.
        private void Update()
        {
            Back?.Tick();
            _ovenService?.Tick();
            _orderService?.Tick();
        }

        /// <summary>Açılış ekranına (pastane) döner. Ör. round sonundaki "Pastaneye dön" butonu.</summary>
        public void GoToShop() => LoadScene(config.shopSceneName);

        /// <summary>Salon'a geçer. Ör. açılış ekranındaki Kasa butonu.</summary>
        public void GoToSalon() => LoadScene(config.salonSceneName);

        /// <summary>Mutfak'a geçer. Ör. açılış ekranındaki Mutfak butonu.</summary>
        public void GoToKitchen() => LoadScene(config.kitchenSceneName);

        /// <summary>Adı verilen sahneyi yükler (Build Settings'te olmalı).</summary>
        public void LoadScene(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[GameManager] '{sceneName}' sahnesi Build Settings'te yok.");
                return;
            }

            SceneManager.LoadScene(sceneName);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                GameEvents.UpgradePurchased -= HandleUpgradePurchased;
                Instance = null;
            }
        }

        private void HandleUpgradePurchased(UpgradeData upgrade, int newLevel)
        {
            if (upgrade != null && upgrade.id == UpgradeIds.CabinetCapacity)
            {
                Stock?.NotifyCapacityChanged();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;
    }
}
