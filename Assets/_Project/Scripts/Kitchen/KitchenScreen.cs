using CutiePie.Core;
using CutiePie.UI;
using CutiePie.Upgrades;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.Kitchen
{
    /// <summary>
    /// Mutfak sahnesinin akışı. Paneller kendi Canvas'ı olan prefab örnekleridir; birbirlerini bilmezler, buradan bağlanırlar:
    /// - Pasta Dolabı RecipeChosen → CounterPanel.Begin; başarılıysa dolap gizlenir.
    /// - Tezgâh BakingStarted / Cancelled → dolap gösterilir. UnlockRequested → geliştirme mağazası (Ek Fırın kartı).
    /// - Dolap "Çıkar" → DecorateAndSliceCollectHandler → CakeFinishPanel; Opened → dolap gizlenir, Closed → gösterilir.
    /// - "Siparişler" butonu sipariş panosunu (ve arkasındaki tıklama kesen zemini) açıp kapatır.
    /// Üst bar (geri, altın, Siparişler) dolapta ve pano açıkken görünür; tezgâh ya da Süsle/Dilimle açıkken gizlenir
    /// (o ekranların kendi üst barı vardır).
    /// Çıkış kuralı: mutfakta hangi ekrandan, hangi yoldan (geri, tamamlama, iptal, kapatma) çıkılırsa çıkılsın Pasta Dolabı'na
    /// dönülür; Shop'a yalnızca dolap açıkken üst barın Geri butonu götürür.
    /// - Tezgâh Cancelled / BakingStarted ve Süsle/Dilimle Closed → dolap.
    /// - Pano açıkken üst bar Geri → pano (ve içindeki CakeBuilder) kapanır, dolap.
    /// - Özel sipariş sonuç ekranındaki "Mutfağa dön" (OrderResultView.ContinueClicked) → CakeBuilder ve pano kapanır, dolap.
    ///   CakeBuilder'ın taban adımındaki Geri ise panoya döner (yalnızca CakeBuilder.Closed; pano açık kalır).
    /// - İstisna: tezgâhta kilitli fırından açılan Geliştirmeler mağazası kapanınca tezgâha dönülür (yarım tarif korunur).
    /// Android geri tuşu (IBackHandler, GameManager.Instance.Back) aynı kurallarla, en üstte açık olan önce:
    /// Geliştirmeler kapanır → CakeBuilder (sonuç kartı açıksa "Mutfağa dön", değilse builder'ın Geri'si) → pano kapanır →
    /// tezgâh / Süsle-Dilimle (onay açıksa "Hayır", değilse kendi Geri'si = onay penceresi) → dolaptan Shop.
    /// Canvas sırası sahnededir: zemin 0, dolap/tezgâh 5, süsle 6, pano zemini 10, pano 11, üst bar 12, CakeBuilder 13, mağaza 20.
    /// </summary>
    public class KitchenScreen : MonoBehaviour, IBackHandler
    {
        [Header("Üst bar")]
        [Tooltip("Kendi iç Canvas'ı olan üst bar; tezgâh ve Süsle/Dilimle açıkken gizlenir.")]
        [SerializeField] private GameObject topBar;

        [SerializeField] private Button backButton;

        [Tooltip("Sipariş panosunu açıp kapatır.")]
        [SerializeField] private Button ordersButton;

        [Header("Akış (sahnedeki prefab örnekleri)")]
        [SerializeField] private CakeCabinetPanel cabinet;
        [SerializeField] private CounterPanel counter;
        [SerializeField] private CakeFinishPanel finish;

        [Tooltip("Kilitli fırına dokununca açılır.")]
        [SerializeField] private UpgradesPanel upgradesPanel;

        [Header("Siparişler")]
        [Tooltip("Kapalı kaydedilir.")]
        [SerializeField] private OrderBoard orderBoard;

        [Tooltip("Panonun arkasındaki tam ekran zemin (tıklamayı keser); kapalı kaydedilir.")]
        [SerializeField] private GameObject ordersBackdrop;

        /// <summary>Sipariş panosu açık mı.</summary>
        public bool OrdersOpen => orderBoard != null && orderBoard.gameObject.activeSelf;

        // Panonun içindeki CakeBuilder'ın sonuç kartı (oynanış prefab'ı; sahneye ayrı alan eklememek için Awake'te bulunur).
        private OrderResultView orderResult;

        // Panonun içindeki özel sipariş yapım ekranı (oynanış prefab'ı; Awake'te bulunur).
        private CakeBuilder orderBuilder;

        // ------------------------------------------------------------------ Yaşam döngüsü

        private void Awake()
        {
            LogIfMissing(topBar, nameof(topBar));
            LogIfMissing(backButton, nameof(backButton));
            LogIfMissing(ordersButton, nameof(ordersButton));
            LogIfMissing(cabinet, nameof(cabinet));
            LogIfMissing(counter, nameof(counter));
            LogIfMissing(finish, nameof(finish));
            LogIfMissing(upgradesPanel, nameof(upgradesPanel));
            LogIfMissing(orderBoard, nameof(orderBoard));
            LogIfMissing(ordersBackdrop, nameof(ordersBackdrop));

            if (orderBoard != null)
            {
                orderResult = orderBoard.GetComponentInChildren<OrderResultView>(true);
                LogIfMissing(orderResult, nameof(OrderResultView));
                orderBuilder = orderBoard.GetComponentInChildren<CakeBuilder>(true);
                LogIfMissing(orderBuilder, nameof(CakeBuilder));
            }
        }

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.Back.Register(this);
            }

            if (backButton != null)
            {
                backButton.onClick.AddListener(HandleBackClicked);
            }

            if (ordersButton != null)
            {
                ordersButton.onClick.AddListener(ToggleOrders);
            }

            if (cabinet != null)
            {
                cabinet.RecipeChosen += HandleRecipeChosen;
            }

            if (counter != null)
            {
                counter.BakingStarted += HandleCounterClosed;
                counter.Cancelled += HandleCounterClosed;
                counter.UnlockRequested += HandleUnlockRequested;
            }

            if (orderResult != null)
            {
                orderResult.ContinueClicked += HandleOrderResultContinue;
            }

            if (finish != null)
            {
                finish.Opened += HandleFinishOpened;
                finish.Closed += HandleFinishClosed;
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.Back.Unregister(this);
            }

            if (backButton != null)
            {
                backButton.onClick.RemoveListener(HandleBackClicked);
            }

            if (ordersButton != null)
            {
                ordersButton.onClick.RemoveListener(ToggleOrders);
            }

            if (cabinet != null)
            {
                cabinet.RecipeChosen -= HandleRecipeChosen;
            }

            if (counter != null)
            {
                counter.BakingStarted -= HandleCounterClosed;
                counter.Cancelled -= HandleCounterClosed;
                counter.UnlockRequested -= HandleUnlockRequested;
            }

            if (orderResult != null)
            {
                orderResult.ContinueClicked -= HandleOrderResultContinue;
            }

            if (finish != null)
            {
                finish.Opened -= HandleFinishOpened;
                finish.Closed -= HandleFinishClosed;
            }
        }

        // Panellerin Awake'i (tezgâh ve süsle ekranını kapatır) bundan önce çalışmıştır.
        private void Start()
        {
            AssignCollectHandler();
            SetOrdersOpen(false);
            RefreshTopBar();
        }

        // ------------------------------------------------------------------ Dolap → Tezgâh → Dolap

        // Begin önceki tarifi Cancelled yayınlamadan bıraktığı için tezgâhta tarif varken yeni tarif başlatılmaz.
        private void HandleRecipeChosen(string recipeId)
        {
            if (counter == null || counter.IsVisible || (finish != null && finish.IsBusy))
            {
                return;
            }

            if (!counter.Begin(recipeId))
            {
                Debug.LogWarning($"[KitchenScreen] '{recipeId}' tezgâhta başlatılamadı; dolapta kalınıyor.", this);
                return;
            }

            HideCabinet();
        }

        private void HandleCounterClosed(string recipeId) => ShowCabinet();

        private void HandleUnlockRequested()
        {
            if (upgradesPanel != null)
            {
                // Mağaza Ek Fırın kartına kaydırılıp vurgulanarak açılır.
                upgradesPanel.Open(UpgradeIds.ExtraOven);
            }
        }

        // ------------------------------------------------------------------ "Çıkar" → Süsle/Dilimle → Dolap

        // Atanmazsa dolap sessizce bonussuz toplamaya düşer; bu yüzden eksiklik hata olarak yazılır.
        private void AssignCollectHandler()
        {
            if (cabinet == null)
            {
                return;
            }

            if (finish == null)
            {
                Debug.LogError("[KitchenScreen] CakeFinishPanel atanmamış; \"Çıkar\" süslemeden, bonussuz toplayacak.", this);
                return;
            }

            cabinet.CollectHandler = new DecorateAndSliceCollectHandler(finish);
        }

        private void HandleFinishOpened(int ovenIndex) => HideCabinet();

        private void HandleFinishClosed(BatchCollectResult result) => ShowCabinet();

        // ------------------------------------------------------------------ Dolap ve üst bar

        private void ShowCabinet()
        {
            if (cabinet != null)
            {
                cabinet.ClearSelection();
                cabinet.Show();
            }

            RefreshTopBar();
        }

        private void HideCabinet()
        {
            if (cabinet != null)
            {
                cabinet.Hide();
            }

            RefreshTopBar();
        }

        /// <summary>Üst barı ekranların güncel durumuna göre gösterir / gizler.</summary>
        public void RefreshTopBar()
        {
            if (topBar != null)
            {
                bool ownBarVisible = (counter != null && counter.IsVisible) || (finish != null && finish.IsVisible);
                topBar.SetActive(OrdersOpen || !ownBarVisible);
            }
        }

        // ------------------------------------------------------------------ Siparişler

        private void ToggleOrders() => SetOrdersOpen(!OrdersOpen);

        // Tamamlanan siparişin sonuç ekranından "Mutfağa dön": CakeBuilder da kendi Close'unu çağırır (ikinci çağrı etkisizdir);
        // pano kapanır ve dolap görünür kalır. Taban adımındaki Geri bu olayı yayınlamaz, panoya döner.
        private void HandleOrderResultContinue() => SetOrdersOpen(false);

        /// <summary>Sipariş panosunu açar / kapatır. Kapanırken yapım ekranı da kapanır (taslak korunur).</summary>
        public void SetOrdersOpen(bool open)
        {
            if (orderBoard == null)
            {
                return;
            }

            if (!open && OrdersOpen)
            {
                CakeBuilder builder = orderBoard.GetComponentInChildren<CakeBuilder>(true);
                if (builder != null)
                {
                    builder.Close();
                }
            }

            if (ordersBackdrop != null)
            {
                ordersBackdrop.SetActive(open);
            }

            orderBoard.gameObject.SetActive(open);
            RefreshTopBar();
        }

        // ------------------------------------------------------------------ Geri

        // Shop'a yalnızca dolaptan çıkılır; pano açıksa önce pano kapanır (dolapta kalınır).
        private void HandleBackClicked()
        {
            if (OrdersOpen)
            {
                SetOrdersOpen(false);
                return;
            }

            // Üst bar tezgâh ve Süsle/Dilimle açıkken gizlidir; yine de bir yolla basılırsa mutfaktan çıkılmaz.
            if ((counter != null && counter.IsVisible) || (finish != null && finish.IsVisible))
            {
                return;
            }

            // GameManager Boot'ta yaşar; sahnede doğrudan bağlanamadığı için buradan çağrılır.
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToShop();
            }
        }

        /// <summary>
        /// Android geri tuşu: en üstte açık olan önce. Mutfakta her zaman tüketilir (true); dolaptaysa Shop'a gidilir.
        /// </summary>
        public bool HandleBack()
        {
            // Mağaza (Canvas 20) en üsttedir; tezgâhtan açıldıysa kapanınca tezgâh görünür kalır.
            if (upgradesPanel != null && upgradesPanel.IsOpen)
            {
                upgradesPanel.Close();
                return true;
            }

            // Sonuç kartı açıkken geri = "Mutfağa dön": pano (ve CakeBuilder) kapanır, dolap.
            if (orderResult != null && orderResult.IsOpen)
            {
                SetOrdersOpen(false);
                return true;
            }

            if (orderBuilder != null && orderBuilder.HandleBack())
            {
                return true;
            }

            if (OrdersOpen)
            {
                SetOrdersOpen(false);
                return true;
            }

            if ((counter != null && counter.HandleBack()) || (finish != null && finish.HandleBack()))
            {
                return true;
            }

            HandleBackClicked();
            return true;
        }

        private void LogIfMissing(Object reference, string fieldName)
        {
            if (reference == null)
            {
                Debug.LogError($"[KitchenScreen] '{fieldName}' atanmamış; mutfak akışının bu kısmı çalışmaz.", this);
            }
        }
    }
}
