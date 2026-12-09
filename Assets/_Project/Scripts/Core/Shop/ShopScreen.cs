using System;
using System.Collections;
using CutiePie.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.Core.Shop
{
    /// <summary>
    /// Açılış ekranı (pastane). Kasa ("Dükkânı aç") Salon'a, Mutfak Kitchen'a geçer; Vitrin şimdilik yalnızca "Yakında" mesajı gösterir.
    /// Geliştirmeler ve Ayarlar butonları sahnede doğrudan UpgradesPanel.Open() / SettingsPanel.Open()'a bağlıdır.
    /// Android geri tuşu (IBackHandler, GameManager.Instance.Back), en üstte açık olan önce: çıkış penceresi ("Hayır") →
    /// Ayarlar → Geliştirmeler → "Yakında" kapanır; hiçbiri açık değilse "Oyundan çıkmak istiyor musun?" penceresi açılır
    /// (Evet → Application.Quit, Hayır → kapanır).
    /// Sahnenin görünümü ShopSceneBuilder ("Cutie Pie/Shop/Giriş Ekranını Kur") ile çizim paketinden kurulur.
    /// </summary>
    public class ShopScreen : MonoBehaviour, IBackHandler
    {
        [SerializeField] private Button cashierButton;
        [SerializeField] private Button showcaseButton;
        [SerializeField] private Button kitchenButton;

        [Tooltip("\"Yakında\" mesaj paneli; metni LocalizedText'ten gelir.")]
        [SerializeField] private GameObject comingSoonPanel;

        [Header("Geri tuşu (ShopSceneBuilder bağlar)")]
        [SerializeField] private UpgradesPanel upgradesPanel;
        [SerializeField] private SettingsPanel settingsPanel;

        [Tooltip("\"Oyundan çıkmak istiyor musun?\" penceresi (tam ekran karartma + panel); kapalı kaydedilir.")]
        [SerializeField] private GameObject quitDialog;

        [SerializeField] private Button quitYesButton;
        [SerializeField] private Button quitNoButton;

        /// <summary>Çıkış penceresinde Evet'e basıldı; hemen ardından Application.Quit çağrılır (editörde etkisizdir).</summary>
        public event Action QuitRequested;

        /// <summary>Çıkış onay penceresi açık mı.</summary>
        public bool QuitDialogOpen => quitDialog != null && quitDialog.activeSelf;

        /// <summary>"Yakında" mesajı görünüyor mu.</summary>
        public bool ComingSoonVisible => comingSoonPanel != null && comingSoonPanel.activeSelf;

        private Coroutine _hideRoutine;

        private void Awake()
        {
            comingSoonPanel.SetActive(false);
            SetQuitDialog(false);
            cashierButton.onClick.AddListener(HandleCashier);
            showcaseButton.onClick.AddListener(ShowComingSoon);
            kitchenButton.onClick.AddListener(HandleKitchen);
            AddListener(quitYesButton, HandleQuitYes);
            AddListener(quitNoButton, HandleQuitNo);
        }

        private void OnDestroy()
        {
            cashierButton.onClick.RemoveListener(HandleCashier);
            showcaseButton.onClick.RemoveListener(ShowComingSoon);
            kitchenButton.onClick.RemoveListener(HandleKitchen);
            RemoveListener(quitYesButton, HandleQuitYes);
            RemoveListener(quitNoButton, HandleQuitNo);
        }

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.Back.Register(this);
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.Back.Unregister(this);
            }
        }

        /// <summary>Android geri tuşu: en üstte açık olan kapanır; hiçbiri açık değilse çıkış penceresi açılır. Her zaman true.</summary>
        public bool HandleBack()
        {
            if (QuitDialogOpen)
            {
                HandleQuitNo();
            }
            else if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.Close();
            }
            else if (upgradesPanel != null && upgradesPanel.IsOpen)
            {
                upgradesPanel.Close();
            }
            else if (ComingSoonVisible)
            {
                HideComingSoon();
            }
            else
            {
                SetQuitDialog(true);
            }

            return true;
        }

        private void HandleCashier()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToSalon();
            }
        }

        private void HandleKitchen()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GoToKitchen();
            }
        }

        private void HandleQuitYes()
        {
            SetQuitDialog(false);
            QuitRequested?.Invoke();
            Application.Quit();
        }

        private void HandleQuitNo() => SetQuitDialog(false);

        private void SetQuitDialog(bool open)
        {
            if (quitDialog != null)
            {
                quitDialog.SetActive(open);
            }
        }

        private void ShowComingSoon()
        {
            // Art arda basılırsa süre baştan başlar.
            if (_hideRoutine != null)
            {
                StopCoroutine(_hideRoutine);
            }

            comingSoonPanel.SetActive(true);
            _hideRoutine = StartCoroutine(HideAfterDelay());
        }

        private void HideComingSoon()
        {
            if (_hideRoutine != null)
            {
                StopCoroutine(_hideRoutine);
                _hideRoutine = null;
            }

            comingSoonPanel.SetActive(false);
        }

        private IEnumerator HideAfterDelay()
        {
            float duration = GameManager.Instance != null ? GameManager.Instance.Config.comingSoonDurationSeconds : 0f;
            yield return new WaitForSecondsRealtime(duration);
            comingSoonPanel.SetActive(false);
            _hideRoutine = null;
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }
    }
}
