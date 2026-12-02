using System.Collections.Generic;
using System.Globalization;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Salon;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Salon'un üst barı (G27): duraklat butonu, kalan süre, altın, kalan haklar (kalpler) ve kombo çarpanı.
    /// Oyun kuralı içermez; RoundManager ve GameEvents'ten okur. Kombo yalnızca çarpan 1'den büyükken görünür.
    /// Duraklat kartı: "Devam et" ve "Ayarlar" (SettingsPanel açılınca kart gizlenir, kapanınca geri gelir).
    /// Kart açıkken Time.timeScale = 0 olur ve SalonInput kilitlenir. Round sürmüyorsa ya da girdi başka bir nedenle kilitliyse
    /// (stok uyarısı, round sonu) açılmaz. Zaman ölçeği kart kapanınca, bileşen kapanınca ve sahne değişince MUTLAKA 1'e döner.
    /// </summary>
    public class SalonHud : MonoBehaviour
    {
        // Kart kapanınca geri yüklenen zaman ölçeği (oyunun normal hızı; denge değeri değildir).
        private const float NormalTimeScale = 1f;

        // Çarpan 1 iken kombo yoktur.
        private const float NoComboMultiplier = 1f;
        private const int SecondsPerMinute = 60;

        // Etiket yalnızca değer değişince yenilenir; ilk değerle mutlaka eşleşmesin diye -1.
        private const int NothingShown = -1;

        [Tooltip("Sahnedeki RoundManager (builder bağlar).")]
        [SerializeField] private RoundManager roundManager;

        [Tooltip("Sahnedeki SettingsPanel (builder bağlar); boşsa Ayarlar butonu gizlenir.")]
        [SerializeField] private SettingsPanel settingsPanel;

        [Header("Üst bar")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private GameObject comboRoot;
        [SerializeField] private TMP_Text comboText;

        [Header("Kalpler")]
        [Tooltip("Kalplerin dizildiği kutu.")]
        [SerializeField] private RectTransform heartsRoot;

        [Tooltip("Kalp örneği (kapalı durur); hak sayısı kadar kopyalanır.")]
        [SerializeField] private Image heartTemplate;
        [SerializeField] private Sprite heartFull;
        [SerializeField] private Sprite heartEmpty;

        [Header("Duraklat kartı")]
        [Tooltip("Açılıp kapanan içerik (perde + kart).")]
        [SerializeField] private GameObject pauseContent;

        [Tooltip("Ayarlar açıkken gizlenen kart.")]
        [SerializeField] private GameObject pauseCard;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;

        private readonly List<Image> hearts = new List<Image>();
        private int shownSeconds = NothingShown;
        private float shownMultiplier = NothingShown;
        private bool paused;

        private void Awake()
        {
            if (roundManager == null || pauseButton == null || timeText == null || goldText == null || comboRoot == null ||
                comboText == null || heartsRoot == null || heartTemplate == null || pauseContent == null || pauseCard == null ||
                resumeButton == null || settingsButton == null)
            {
                Debug.LogError("[SalonHud] Referanslar eksik; 'Cutie Pie/UI/Salon Üst Barını Kur' menüsünü çalıştırın.", this);
                enabled = false;
                return;
            }

            pauseButton.onClick.AddListener(Pause);
            resumeButton.onClick.AddListener(Resume);
            settingsButton.onClick.AddListener(OpenSettings);
            settingsButton.gameObject.SetActive(settingsPanel != null);
            heartTemplate.gameObject.SetActive(false);
            comboRoot.SetActive(false);
            pauseContent.SetActive(false);
            timeText.text = string.Empty;
        }

        private void OnEnable()
        {
            GameEvents.CurrencyChanged += HandleCurrencyChanged;
            GameEvents.MissesChanged += ShowHearts;
            GameEvents.RoundStarted += HandleRoundStarted;
            GameEvents.RoundEnded += HandleRoundEnded;
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;

            if (EconomyManager.Instance != null)
            {
                ShowGold(EconomyManager.Instance.Get(CurrencyType.Gold));
            }

            if (roundManager != null && roundManager.CurrentLevel != null)
            {
                ShowHearts(roundManager.Misses, roundManager.MaxMisses);
            }
        }

        private void OnDisable()
        {
            GameEvents.CurrencyChanged -= HandleCurrencyChanged;
            GameEvents.MissesChanged -= ShowHearts;
            GameEvents.RoundStarted -= HandleRoundStarted;
            GameEvents.RoundEnded -= HandleRoundEnded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            Resume();
        }

        private void OnDestroy()
        {
            if (pauseButton != null)
            {
                pauseButton.onClick.RemoveListener(Pause);
            }

            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveListener(Resume);
            }

            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveListener(OpenSettings);
            }
        }

        // Zaman ölçeği 0 iken de çalışır; Ayarlar kapanınca kartı geri getirir.
        private void Update()
        {
            if (paused)
            {
                bool showCard = settingsPanel == null || !settingsPanel.IsOpen;
                if (pauseCard.activeSelf != showCard)
                {
                    pauseCard.SetActive(showCard);
                }
            }

            if (roundManager.CurrentLevel == null)
            {
                return;
            }

            ShowTime(Mathf.CeilToInt(roundManager.RemainingSeconds));
            ShowCombo(roundManager.CurrentMultiplier);
        }

        // ------------------------------------------------------------------ Bar

        private void HandleCurrencyChanged(CurrencyType currency, int amount)
        {
            if (currency == CurrencyType.Gold)
            {
                ShowGold(amount);
            }
        }

        private void ShowGold(int amount)
        {
            if (goldText != null)
            {
                goldText.SetText("{0}", amount);
            }
        }

        private void ShowTime(int seconds)
        {
            if (seconds == shownSeconds)
            {
                return;
            }

            shownSeconds = seconds;
            timeText.SetText("{0}:{1:00}", seconds / SecondsPerMinute, seconds % SecondsPerMinute);
        }

        private void ShowCombo(float multiplier)
        {
            if (Mathf.Approximately(multiplier, shownMultiplier))
            {
                return;
            }

            shownMultiplier = multiplier;
            comboRoot.SetActive(multiplier > NoComboMultiplier);

            // Yalnızca "x" ve sayı basılır (oyuncuya görünen kelime yok → yerelleştirme gerekmez).
            comboText.text = "x" + multiplier.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void ShowHearts(int misses, int maxMisses)
        {
            if (heartTemplate == null || heartsRoot == null)
            {
                return;
            }

            while (hearts.Count < maxMisses)
            {
                hearts.Add(Instantiate(heartTemplate, heartsRoot));
            }

            // Kalpler kutuya sığar ve ortalanır; çok hak varsa küçülür.
            Vector2 area = heartsRoot.rect.size;
            float size = maxMisses > 0 ? Mathf.Min(area.y, area.x / maxMisses) : 0f;
            int left = Mathf.Max(0, maxMisses - misses);
            for (int i = 0; i < hearts.Count; i++)
            {
                Image heart = hearts[i];
                heart.gameObject.SetActive(i < maxMisses);
                heart.sprite = i < left ? heartFull : heartEmpty;
                heart.rectTransform.sizeDelta = new Vector2(size, size);
                heart.rectTransform.anchoredPosition = new Vector2((i - (maxMisses - 1) * 0.5f) * size, 0f);
            }
        }

        // ------------------------------------------------------------------ Duraklat

        private void Pause()
        {
            if (paused || !roundManager.IsRunning || SalonInput.IsLocked)
            {
                return;
            }

            paused = true;
            SalonInput.Lock();
            Time.timeScale = 0f;
            pauseCard.SetActive(true);
            pauseContent.SetActive(true);
        }

        private void Resume()
        {
            if (!ClosePause())
            {
                return;
            }

            // Pause yalnızca girdi açıkken açılır; round hâlâ sürüyorsa kilit bizimdir.
            if (roundManager != null && roundManager.IsRunning)
            {
                SalonInput.Unlock();
            }
        }

        // Girdi kilidine dokunmadan kartı kapatır ve zamanı sürdürür; açık değilse false.
        private bool ClosePause()
        {
            if (!paused)
            {
                return false;
            }

            paused = false;
            Time.timeScale = NormalTimeScale;
            if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.Close();
            }

            if (pauseContent != null)
            {
                pauseContent.SetActive(false);
            }

            return true;
        }

        private void OpenSettings()
        {
            if (!paused || settingsPanel == null)
            {
                return;
            }

            pauseCard.SetActive(false);
            settingsPanel.Open();
        }

        // Round başında / sonunda girdi kilidi SalonRound'undur.
        private void HandleRoundStarted(LevelData level) => ClosePause();

        private void HandleRoundEnded(RoundResult result) => ClosePause();

        private void HandleActiveSceneChanged(Scene previous, Scene next) => Resume();
    }
}
