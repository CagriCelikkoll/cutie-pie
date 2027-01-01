using System;
using System.Collections;
using System.Collections.Generic;
using CutiePie.Ads;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Kitchen;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Round sonu ekranı. GameEvents.RoundEnded gelince salonun üstünde açılır, RoundStarted gelince kapanır.
    /// G42 açılış animasyonu (gerçek zamanlı): Toplam kazanç → Bahşiş → En yüksek kombo sırayla 0'dan sayar
    /// (toplam RoundEndSettings.countUpTotalDuration, sona doğru yavaşlar; kombo yoksa "0"), sonra yıldızlar StarRow ile
    /// tek tek dolar, en son rekor rozeti ya da "En iyi" satırı çıkar. Perdeye/karta dokununca animasyon atlanır ve her şey
    /// son hâline gelir; butonlar animasyon sırasında da basılabilir, basılınca önce animasyon biter.
    /// Round 3 kaçırmayla erken bittiyse uyarı satırı görünür (animasyondan bağımsız, hemen).
    /// Butonlar: Reklam izle 2x (bir kez; kazanç 0 ise veya reklamlar kapalıysa gizli), Tekrar oyna, Pastaneye dön, Geliştirmeler.
    /// Reklam oynarken tüm butonlar kapalıdır.
    /// G31 stok uyarısı: round menüsündeki herhangi bir pastanın dolaptaki dilimi RoundEndSettings.lowStockSliceThreshold'un
    /// altındaysa kart uzar, istatistiklerle butonlar arasında uyarı satırı görünür (tek pasta azaldıysa adıyla) ve üst satırın
    /// başına nabız atan "Mutfağa git" gelir. Üst satır: [Mutfağa git?] [Tekrar oyna] [2x?]; genişlikler prefab'daki
    /// Tekrar oyna / 2x yerlerinden hesaplanır. Stok yeterliyse kart ve yerleşim prefab'daki gibidir.
    /// G35 rekor: seviyenin önceki rekoru varken skor veya yıldız rekoru kırıldıysa yıldızların sağında eğik "Yeni rekor!" rozeti
    /// yıldızlar dolduktan sonra zıplayarak çıkar, sonra hafifçe nabız atıp parlar (gerçek zamanlı). Alt satırı: skor rekoru
    /// kırıldıysa önceki skor, yalnızca yıldız rekoru kırıldıysa "Yıldız rekoru!". Rekor kırılmadıysa aynı yerde sade
    /// "En iyi: {0}" satırı yıldızlardan sonra görünür. İlk oyunda ikisi de görünmez. Kartı uzatmaz.
    /// G43 konfeti: tüm yıldızlar dolduysa veya yeni rekor varsa (rozetle aynı kural) yıldızlar dolunca yıldız satırından
    /// konfeti patlar (ikisi birden: tek, daha büyük patlama); dokununca atlamada da patlar, panel kapanınca temizlenir.
    /// Pastalar bittiği için kapanan round'da başlık "Pastalar bitti!" olur. Pastasız giden müşteri varsa başlığın altında yazar.
    /// Hiç pasta kalmadıysa "Tekrar oyna" yerine mutfak butonu gelir: "Önce pasta yap"; fırında pişen ya da hazır pasta varsa
    /// "Mutfağa git". Açılıştan sonraki ilk RoundEndSettings.revealSkipGuardDuration saniyede kart dokunuş almaz.
    /// </summary>
    public class RoundEndPanel : MonoBehaviour, IPointerDownHandler
    {
        // Sırayla sayan istatistik satırları (Toplam kazanç, Bahşiş, En yüksek kombo); toplam sayma süresi bunlara eşit bölünür.
        private const int CountUpRowCount = 3;

        // Yerelleştirme anahtarları; metinler Localization/<dil>.oynanis.json ve <dil>.altyapi.json'dadır.
        private const string KeyTitleCompleted = "round_end.title_completed";
        private const string KeyTitleEarly = "round_end.title_early";
        private const string KeyTitleSoldOut = "round_end.title_sold_out";
        private const string KeyEarlyReason = "round_end.early_reason";
        private const string KeyNoCakeOne = "round_end.no_cake_one";
        private const string KeyNoCakeMany = "round_end.no_cake_many";
        private const string KeyGoKitchen = "round_end.go_kitchen";
        private const string KeyBakeFirst = "round_end.bake_first";
        private const string KeyComboValue = "round_end.combo_value";
        private const string KeyComboNone = "round_end.combo_none";
        private const string KeyWatchAd = "round_end.watch_ad";
        private const string KeyAdPlaying = "round_end.ad_playing";
        private const string KeyAdClaimed = "round_end.ad_claimed";
        private const string KeyLowStockOne = "round_end.low_stock_one";
        private const string KeyLowStockMany = "round_end.low_stock_many";
        private const string KeyPreviousRecord = "round_end.previous_record";
        private const string KeyStarRecord = "round_end.star_record";
        private const string KeyBestScore = "round_end.best_score";

        [SerializeField] private RoundEndSettings settings;

        [Tooltip("Salon sahnesindeki RoundManager (Core prefab'ı); Tekrar oyna bunu kullanır.")]
        [SerializeField] private RoundManager roundManager;

        [Header("Görünüm")]
        [Tooltip("Açılıp kapanan içerik (perde + kart). Bu bileşen her zaman açık olan kök nesnede durur.")]
        [SerializeField] private GameObject content;

        [SerializeField] private LocalizedText title;

        [Tooltip("Round erken bittiyse görünen satır.")]
        [SerializeField] private GameObject earlyEndRow;

        [SerializeField] private LocalizedText earlyEndText;

        [Tooltip("Pastası kalmadığı için giden müşteri varsa görünen satır (kapalı durur).")]
        [SerializeField] private GameObject noCakeRow;

        [SerializeField] private LocalizedText noCakeText;

        [Tooltip("Erken bitiş ve pastasız satırları birlikte görünürken metinlerin dikey yeri (yerleşim; builder yazar).")]
        [SerializeField] private float stackedEarlyEndY;
        [SerializeField] private float stackedNoCakeY;

        [Tooltip("İki satır birlikte görünürken başlığın yukarı kayması (yerleşim; builder yazar).")]
        [SerializeField] private float stackedTitleShift;

        [Tooltip("Kartın dokunuş kilidi: açılışın ilk anında butonlar dokunuş almaz, görünümleri değişmez.")]
        [SerializeField] private CanvasGroup cardInput;

        [SerializeField] private TMP_Text goldValue;
        [SerializeField] private TMP_Text tipsValue;
        [SerializeField] private LocalizedText comboValue;
        [SerializeField] private StarRow starRow;

        [Header("Butonlar")]
        [SerializeField] private Button adButton;
        [SerializeField] private LocalizedText adButtonLabel;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button upgradesButton;
        [SerializeField] private UpgradesPanel upgradesPanel;

        [Header("Stok uyarısı")]
        [Tooltip("Stok azken üst satırın başına gelen buton (kapalı durur).")]
        [SerializeField] private Button kitchenButton;

        [Tooltip("Stok azken istatistiklerle butonlar arasında görünen satır (kapalı durur).")]
        [SerializeField] private GameObject lowStockRow;

        [SerializeField] private LocalizedText lowStockText;

        [Tooltip("Kenarlıklı kartın dış kutusu; stok azken uzar.")]
        [SerializeField] private RectTransform card;

        [Tooltip("Kartın iç kutusu; çocukları stok azken uyarı satırının üstünde/altında kayar.")]
        [SerializeField] private RectTransform cardInner;

        [Tooltip("Stok azken kartın uzadığı yükseklik (yerleşim; builder yazar).")]
        [SerializeField] private float lowStockExtraHeight;

        [Tooltip("Uzayan kart ekrana sığmazsa küçültülürken ekranın üst/alt kenarında bırakılan pay (yerleşim; builder yazar).")]
        [SerializeField] private float screenMargin;

        [Header("Rekor")]
        [Tooltip("Yıldızların sağındaki eğik \"Yeni rekor!\" rozeti (kapalı durur); ölçeği zıplama/nabız için kodla sürülür.")]
        [SerializeField] private RectTransform recordBadge;

        [Tooltip("Rozetin alt satırı: önceki rekor ya da yıldız rekoru.")]
        [SerializeField] private LocalizedText recordDetailText;

        [Tooltip("Rozetin arkasındaki parlama; saydamlığı dalgalanır.")]
        [SerializeField] private Image recordGlow;

        [Tooltip("Rozetin köşelerindeki pırıldayan yıldızlar.")]
        [SerializeField] private RectTransform[] recordSparkles;

        [Tooltip("Rekor kırılmadığında rozetin yerinde görünen sade \"En iyi\" satırı (kapalı durur).")]
        [SerializeField] private GameObject bestScoreRow;

        [SerializeField] private LocalizedText bestScoreText;

        [Header("Konfeti")]
        [Tooltip("İçeriğin üstündeki tam ekran konfeti katmanı; boşsa konfeti patlamaz. " +
                 "'Cutie Pie/UI/Geri Bildirim/Round Sonu Konfetisini Kur' bağlar.")]
        [SerializeField] private ConfettiBurst confetti;

        private RoundResult result;
        private int shownGold;
        private bool adPlaying;
        private bool bonusClaimed;

        // Her açılış/kapanışta artar; önceki açılıştan gelen geç reklam dönüşleri yok sayılır.
        private int showVersion;

        private Coroutine revealRoutine;
        private Coroutine goldRoutine;

        // Açılış animasyonu (sayma → yıldızlar → rozet) sürüyor mu; dokunuş veya buton FinishReveal ile bitirir.
        private bool revealing;

        // Kombo satırında yazan değer; yazı yalnızca değer değişince yenilenir (-1: henüz yazılmadı).
        private int shownCombo = -1;

        // Sayma coroutine'ine verilen yazma metotları (her açılışta yeni delegate üretilmesin diye Awake'te bir kez).
        private Action<int> setGoldAction;
        private Action<int> setTipsAction;
        private Action<int> setComboAction;

        // Prefab'daki yeri; reklam butonu gizliyken Tekrar oyna aynı satırda ortaya alınır.
        private RectTransform playAgainRect;
        private Vector2 playAgainHomePosition;

        // Üst satırın prefab'daki geometrisi (Tekrar oyna solda, 2x sağda).
        private RectTransform adRect;
        private RectTransform kitchenRect;
        private Vector2 adHomePosition;
        private float primaryHomeWidth;
        private readonly List<RectTransform> primaryRow = new List<RectTransform>(3);

        // Kartın prefab'daki yerleşimi; stok azken buna göre uzatılır, değilse aynen geri yüklenir.
        private readonly List<RectTransform> cardChildren = new List<RectTransform>();
        private readonly List<Vector2> cardChildHomes = new List<Vector2>();
        private Vector2 cardHomeSize;
        private Vector2 innerHomeSize;
        private float lowStockHomeY;
        private bool cardLayoutCached;

        private readonly List<ProductData> lowStockProducts = new List<ProductData>();
        private bool lowStockShown;

        // Menüdeki pastaların hepsi bitti: Tekrar oyna yerine mutfak butonu görünür.
        private bool outOfCake;

        private LocalizedText kitchenButtonLabel;

        // Rekor rozeti açık mı; zıplamanın başladığı gerçek zaman (yıldızlar dolmadan önce < 0, rozet görünmez).
        private bool recordShown;
        private float recordRevealTime = -1f;

        // "En iyi" satırı bu round'da gösterilecek mi; yıldızlar dolana (veya atlanana) kadar kapalı bekler.
        private bool bestScorePending;

        // Yıldızlar dolunca (veya atlanınca) patlayacak konfeti adedi; 0: patlama yok ya da patladı.
        private int pendingConfetti;

        // Panelin açıldığı gerçek zaman; açılıştan sonraki ilk RoundEndSettings.revealSkipGuardDuration saniyede dokunuş atlamaz.
        private float openedAt;

        // Editör önizlemesi: sahte sonuçla açıldıysa 2x reklam butonu gizlenir (gerçek altın verilmesin).
        private bool previewing;

        public bool IsOpen => content != null && content.activeSelf;

        private void Awake()
        {
            if (settings == null || content == null || starRow == null || adButton == null ||
                playAgainButton == null || shopButton == null || upgradesButton == null)
            {
                Debug.LogError("[RoundEndPanel] Referanslar eksik; 'Cutie Pie/UI/Round Sonu Panelini Kur' menüsünü çalıştırın.", this);
            }

            if (kitchenButton == null || lowStockRow == null || lowStockText == null || card == null || cardInner == null)
            {
                Debug.LogWarning("[RoundEndPanel] Stok uyarısı parçaları eksik; uyarı gösterilmez. " +
                                 "'Cutie Pie/UI/Round Sonu Stok Uyarısını Kur' menüsünü çalıştırın.", this);
            }

            if (recordBadge == null || recordDetailText == null || bestScoreRow == null || bestScoreText == null)
            {
                Debug.LogWarning("[RoundEndPanel] Rekor rozeti parçaları eksik; rekor gösterilmez. " +
                                 "'Cutie Pie/UI/Round Sonu Rekor Rozetini Kur' menüsünü çalıştırın.", this);
            }

            if (playAgainButton != null)
            {
                playAgainRect = (RectTransform)playAgainButton.transform;
                playAgainHomePosition = playAgainRect.anchoredPosition;
                primaryHomeWidth = playAgainRect.sizeDelta.x;
            }

            if (adButton != null)
            {
                adRect = (RectTransform)adButton.transform;
                adHomePosition = adRect.anchoredPosition;
            }

            if (kitchenButton != null)
            {
                kitchenRect = (RectTransform)kitchenButton.transform;
                kitchenButtonLabel = kitchenButton.GetComponentInChildren<LocalizedText>(true);
            }

            CacheCardLayout();

            setGoldAction = SetGold;
            setTipsAction = SetTips;
            setComboAction = SetCombo;

            AddListener(adButton, HandleAdClicked);
            AddListener(playAgainButton, HandlePlayAgainClicked);
            AddListener(shopButton, HandleShopClicked);
            AddListener(upgradesButton, HandleUpgradesClicked);
            AddListener(kitchenButton, HandleKitchenClicked);

            Hide();
        }

        private void OnDestroy()
        {
            RemoveListener(adButton, HandleAdClicked);
            RemoveListener(playAgainButton, HandlePlayAgainClicked);
            RemoveListener(shopButton, HandleShopClicked);
            RemoveListener(upgradesButton, HandleUpgradesClicked);
            RemoveListener(kitchenButton, HandleKitchenClicked);
        }

        private void OnEnable()
        {
            GameEvents.RoundEnded += Show;
            GameEvents.RoundStarted += HandleRoundStarted;
        }

        private void OnDisable()
        {
            GameEvents.RoundEnded -= Show;
            GameEvents.RoundStarted -= HandleRoundStarted;
        }

        private void Update()
        {
            // Reklamın hazır olma durumu değişebilir (ör. önceki reklam bitti); buton görünümü güncel tutulur.
            if (IsOpen)
            {
                UpdateInputGuard();
                RefreshAdButton();
                PulseKitchenButton();
                AnimateRecordBadge();
            }
        }

        // ------------------------------------------------------------------ Açma / kapama

        private void Show(RoundResult roundResult) => Open(roundResult, false);

#if UNITY_EDITOR
        /// <summary>
        /// Yalnızca editör testi: paneli sahte bir sonuçla açar. RoundEnded yayınlanmaz (kayıt, rekor, altın değişmez);
        /// 2x reklam butonu gizlenir. "Cutie Pie/UI/Test/Rekor Önizle" menüleri kullanır.
        /// </summary>
        public void PreviewResult(RoundResult fakeResult) => Open(fakeResult, true);
#endif

        private void Open(RoundResult roundResult, bool preview)
        {
            if (roundResult == null || settings == null || content == null || starRow == null || adButton == null)
            {
                return;
            }

            showVersion++;
            openedAt = Time.unscaledTime;
            previewing = preview;
            result = roundResult;
            adPlaying = false;
            bonusClaimed = false;
            StopRoutines();

            content.SetActive(true);
            UpdateInputGuard();
            if (upgradesPanel != null)
            {
                upgradesPanel.Close();
            }

            SetKey(title, GetTitleKey());
            if (earlyEndRow != null)
            {
                earlyEndRow.SetActive(!result.completed);
            }

            if (!result.completed)
            {
                SetKey(earlyEndText, KeyEarlyReason, result.misses);
            }

            // Üç satır da 0'dan başlar; Reveal sırayla sayar.
            shownCombo = -1;
            SetGold(0);
            SetTips(0);
            SetCombo(0);
            starRow.ResetStars(settings);

            // Kazanç yoksa ikiye katlanacak bir şey de yok: buton gizlenir.
            bool hasAd = !previewing && result.goldEarned > 0 && GameManager.Instance != null && GameManager.Instance.Ads != null &&
                         GameManager.Instance.Ads.IsEnabled;
            adButton.gameObject.SetActive(hasAd);

            // Stok azsa kart uzar ve "Mutfağa git" üst satırın başına gelir; satır görünen butonlara göre dizilir
            // (2x gizliyse Tekrar oyna eskisi gibi ortaya alınır). Hiç pasta kalmadıysa Tekrar oyna'nın yerini mutfak butonu alır.
            outOfCake = kitchenButton != null && IsOutOfCake();
            ShowLowStock(!outOfCake && FindLowStockProducts());
            LayoutPrimaryRow(hasAd);
            ShowCustomersWithoutCake();
            ShowRecord();
            PrepareConfetti();
            SetKey(adButtonLabel, KeyWatchAd);
            SetMainButtonsInteractable(true);
            RefreshAdButton();

            revealing = true;
            revealRoutine = StartCoroutine(Reveal());
        }

        private string GetTitleKey()
        {
            if (!result.completed)
            {
                return KeyTitleEarly;
            }

            return result.endReason == RoundEndReason.SoldOut ? KeyTitleSoldOut : KeyTitleCompleted;
        }

        // Pastası kalmadığı için giden müşteri sayısı. Erken bitiş satırıyla birlikteyse ikisi alt alta sığar, başlık biraz yukarı
        // kayar (başlığın yerini her açılışta önce ApplyCardLayout kurar).
        private void ShowCustomersWithoutCake()
        {
            int count = result.customersWithoutCake;
            bool shown = count > 0 && noCakeRow != null;
            if (noCakeRow != null)
            {
                noCakeRow.SetActive(shown);
            }

            if (shown)
            {
                SetKey(noCakeText, count == 1 ? KeyNoCakeOne : KeyNoCakeMany, count);
            }

            bool stacked = shown && !result.completed;
            SetTextY(earlyEndText, stacked ? stackedEarlyEndY : 0f);
            SetTextY(noCakeText, stacked ? stackedNoCakeY : 0f);
            if (stacked && cardLayoutCached && title != null)
            {
                ((RectTransform)title.transform).anchoredPosition += new Vector2(0f, stackedTitleShift);
            }
        }

        private static void SetTextY(LocalizedText text, float y)
        {
            if (text != null)
            {
                ((RectTransform)text.transform).anchoredPosition = new Vector2(0f, y);
            }
        }

        // Round biterken gelen dokunuş sonucu kapatmasın: açılışın ilk anında karttaki butonlar dokunuş almaz (arkadaki perde
        // alır, OnPointerDown da yok sayar). Butonlar pasif yapılmaz, bu yüzden soluk görünmez.
        private bool IsInputGuarded => settings != null && Time.unscaledTime - openedAt < settings.revealSkipGuardDuration;

        private void UpdateInputGuard()
        {
            if (cardInput != null)
            {
                cardInput.blocksRaycasts = !IsInputGuarded;
            }
        }

        private void HandleRoundStarted(LevelData level) => Hide();

        private void Hide()
        {
            showVersion++;
            adPlaying = false;
            previewing = false;
            StopRoutines();
            ResetKitchenPulse();
            recordShown = false;
            recordRevealTime = -1f;
            bestScorePending = false;
            pendingConfetti = 0;
            if (confetti != null)
            {
                confetti.Clear();
            }

            if (upgradesPanel != null)
            {
                upgradesPanel.Close();
            }

            if (content != null)
            {
                content.SetActive(false);
            }
        }

        // Toplam kazanç → Bahşiş → En yüksek kombo sırayla sayar, sonra yıldızlar tek tek dolar, en son rekor rozeti /
        // "En iyi" satırı çıkar. Hepsi gerçek zamanlıdır. Yarıda kesilirse FinishReveal son hâli kurar.
        private IEnumerator Reveal()
        {
            float rowDuration = settings.countUpTotalDuration / CountUpRowCount;
            yield return CountUp(0, result.goldEarned, rowDuration, setGoldAction);
            yield return CountUp(0, result.tipsEarned, rowDuration, setTipsAction);
            yield return CountUp(0, result.highestCombo, rowDuration, setComboAction);

            // StarRow.Fill bu coroutine'in içinde çalışır; FinishReveal coroutine'i durdurunca o da durur.
            yield return starRow.Fill(result.stars, settings);

            revealRoutine = null;
            revealing = false;
            ShowRecordAfterStars(false);
        }

        // from'dan to'ya sona doğru yavaşlayarak (ease-out) sayar. Hedef başlangıca eşitse veya süre 0 ise beklemeden yazar.
        private static IEnumerator CountUp(int from, int to, float duration, Action<int> write)
        {
            if (to == from || duration <= 0f)
            {
                write(to);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = EaseOut(Mathf.Clamp01(elapsed / duration));
                write(Mathf.RoundToInt(Mathf.Lerp(from, to, t)));
                yield return null;
            }

            write(to);
        }

        // Kübik ease-out: hızlı başlar, sona doğru yavaşlar.
        private static float EaseOut(float t)
        {
            float inverse = 1f - t;
            return 1f - inverse * inverse * inverse;
        }

        private IEnumerator CountGold(int from, int to, float duration)
        {
            yield return CountUp(from, to, duration, setGoldAction);
            goldRoutine = null;
        }

        /// <summary>
        /// Açılış animasyonu sürüyorsa keser ve her şeyi son hâline getirir: üç sayı, yıldızlar, rekor rozeti (zıplaması
        /// bitmiş, nabız sürer) ya da "En iyi" satırı. Animasyon bittiyse hiçbir şey yapmaz.
        /// </summary>
        public void FinishReveal()
        {
            if (!revealing || result == null || settings == null)
            {
                return;
            }

            revealing = false;
            if (revealRoutine != null)
            {
                StopCoroutine(revealRoutine);
                revealRoutine = null;
            }

            // 2x sayımı (goldRoutine) yalnızca animasyon bittikten sonra başlar; yine de sürüyorsa altına dokunulmaz.
            if (goldRoutine == null)
            {
                SetGold(bonusClaimed ? result.goldEarned * 2 : result.goldEarned);
            }

            SetTips(result.tipsEarned);
            SetCombo(result.highestCombo);
            starRow.Complete(result.stars, settings);
            ShowRecordAfterStars(true);
        }

        // Perdeye veya karta dokunuş (Button olmayan her yer) buraya kadar çıkar: animasyon atlanır. Panel açıldıktan sonraki
        // ilk revealSkipGuardDuration saniyedeki dokunuşlar yok sayılır (round biterken gelen dokunuş animasyonu geçmesin).
        // Butonlar dokunuşu kendileri alır; onların işleyicileri FinishReveal'i ayrıca çağırır (kilit sürerken kart dokunuş almaz).
        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsInputGuarded)
            {
                return;
            }

            FinishReveal();
        }

        private void StopRoutines()
        {
            revealing = false;
            if (revealRoutine != null)
            {
                StopCoroutine(revealRoutine);
                revealRoutine = null;
            }

            if (goldRoutine != null)
            {
                StopCoroutine(goldRoutine);
                goldRoutine = null;
            }
        }

        // ------------------------------------------------------------------ Butonlar

        // Her buton önce açılış animasyonunu bitirir (sayılar, yıldızlar ve rozet son hâline gelir), sonra kendi işini yapar.
        private void HandleAdClicked()
        {
            FinishReveal();
            IAdsService ads = GameManager.Instance != null ? GameManager.Instance.Ads : null;
            if (adPlaying || bonusClaimed || result == null || ads == null || !ads.IsRewardedReady)
            {
                return;
            }

            adPlaying = true;
            SetMainButtonsInteractable(false);
            SetKey(adButtonLabel, KeyAdPlaying);
            RefreshAdButton();

            int version = showVersion;
            ads.ShowRewarded(success => HandleAdFinished(version, success));
        }

        private void HandleAdFinished(int version, bool success)
        {
            // Reklam bitene kadar sahne değiştiyse panel yok edilmiştir; yeni round açıldıysa sürüm değişmiştir.
            if (this == null || version != showVersion || !adPlaying)
            {
                return;
            }

            adPlaying = false;
            if (success && !bonusClaimed)
            {
                GrantBonus();
            }
            else
            {
                SetKey(adButtonLabel, KeyWatchAd);
            }

            SetMainButtonsInteractable(true);
            RefreshAdButton();
        }

        // Round kazancının tamamı bir kez daha eklenir ve hemen kaydedilir
        // (SaveSystem RoundEnded'da, bonustan önce kaydetmiştir).
        private void GrantBonus()
        {
            EconomyManager economy = EconomyManager.Instance;
            if (economy == null)
            {
                Debug.LogError("[RoundEndPanel] EconomyManager yok, 2x ödül verilemedi.", this);
                SetKey(adButtonLabel, KeyWatchAd);
                return;
            }

            bonusClaimed = true;
            economy.Add(CurrencyType.Gold, result.goldEarned);

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.Save();
            }
            else
            {
                Debug.LogWarning("[RoundEndPanel] SaveSystem yok; 2x ödül bir sonraki kayda kadar diske yazılmadı.", this);
            }

            SetKey(adButtonLabel, KeyAdClaimed);

            if (goldRoutine != null)
            {
                StopCoroutine(goldRoutine);
            }

            goldRoutine = StartCoroutine(CountGold(shownGold, result.goldEarned * 2, settings.bonusCountUpDuration));
        }

        private void HandlePlayAgainClicked()
        {
            FinishReveal();
            if (adPlaying)
            {
                return;
            }

            if (roundManager == null)
            {
                Debug.LogError("[RoundEndPanel] RoundManager atanmamış; yeni round başlatılamadı.", this);
                return;
            }

            // RoundStarted gelince panel kendini kapatır; tezgâh, fiş, masalar ve müşteriler SalonRound'da sıfırlanır.
            roundManager.StartRound();
        }

        private void HandleShopClicked()
        {
            FinishReveal();
            if (adPlaying)
            {
                return;
            }

            if (GameManager.Instance == null)
            {
                Debug.LogError("[RoundEndPanel] GameManager yok; pastaneye dönülemedi.", this);
                return;
            }

            GameManager.Instance.GoToShop();
        }

        private void HandleUpgradesClicked()
        {
            FinishReveal();
            if (!adPlaying && upgradesPanel != null)
            {
                upgradesPanel.Open();
            }
        }

        private void HandleKitchenClicked()
        {
            FinishReveal();
            if (adPlaying)
            {
                return;
            }

            if (GameManager.Instance == null)
            {
                Debug.LogError("[RoundEndPanel] GameManager yok; mutfağa gidilemedi.", this);
                return;
            }

            GameManager.Instance.GoToKitchen();
        }

        // ------------------------------------------------------------------ Stok uyarısı

        // Round menüsündeki pastalardan dolaptaki dilimi eşiğin altında olanları toplar; en az biri varsa true.
        private bool FindLowStockProducts()
        {
            lowStockProducts.Clear();

            int threshold = settings != null ? settings.lowStockSliceThreshold : 0;
            LevelData level = roundManager != null ? roundManager.CurrentLevel : null;
            StockManager stock = GameManager.Instance != null ? GameManager.Instance.Stock : null;
            if (threshold <= 0 || level == null || level.menu == null || stock == null)
            {
                return false;
            }

            foreach (ProductData product in level.menu)
            {
                if (product == null || product.category != ProductCategory.Cake || string.IsNullOrEmpty(product.id) ||
                    lowStockProducts.Contains(product))
                {
                    continue;
                }

                if (stock.Get(product.id) < threshold)
                {
                    lowStockProducts.Add(product);
                }
            }

            return lowStockProducts.Count > 0;
        }

        // Round menüsündeki pastaların hepsi dolapta bitti mi? (Bu durumda yeni round başlamaz.)
        private bool IsOutOfCake()
        {
            LevelData level = roundManager != null ? roundManager.CurrentLevel : null;
            StockManager stock = GameManager.Instance != null ? GameManager.Instance.Stock : null;
            if (level == null || level.menu == null || stock == null)
            {
                return false;
            }

            bool hasCakeOnMenu = false;
            foreach (ProductData product in level.menu)
            {
                if (product == null || product.category != ProductCategory.Cake || string.IsNullOrEmpty(product.id))
                {
                    continue;
                }

                hasCakeOnMenu = true;
                if (stock.Get(product.id) > 0)
                {
                    return false;
                }
            }

            return hasCakeOnMenu;
        }

        // Fırında pişen ya da toplanmayı bekleyen pasta var mı?
        private static bool HasCakeInOven()
        {
            IOvenService ovens = GameManager.Instance != null ? GameManager.Instance.Ovens : null;
            for (int i = 0; ovens != null && i < ovens.Count; i++)
            {
                if (ovens.GetState(i) != OvenState.Empty)
                {
                    return true;
                }
            }

            return false;
        }

        // Uyarı satırını ve "Mutfağa git"i açar/kapatır, kartı buna göre uzatır ya da prefab boyuna döndürür.
        // Hiç pasta kalmadıysa satır çıkmaz; mutfak butonu Tekrar oyna'nın yerine geçer.
        private void ShowLowStock(bool lowStock)
        {
            lowStockShown = lowStock && kitchenButton != null && lowStockRow != null && cardLayoutCached;

            if (lowStockRow != null)
            {
                lowStockRow.SetActive(lowStockShown);
            }

            if (kitchenButton != null)
            {
                kitchenButton.gameObject.SetActive(lowStockShown || outOfCake);
                SetKey(kitchenButtonLabel, outOfCake && !HasCakeInOven() ? KeyBakeFirst : KeyGoKitchen);
            }

            if (playAgainButton != null)
            {
                playAgainButton.gameObject.SetActive(!outOfCake);
            }

            ResetKitchenPulse();

            if (lowStockShown)
            {
                // Tek pasta azaldıysa adıyla ("Çikolatalı Pasta azaldı..."), birden fazlaysa genel metin.
                string productName = lowStockProducts.Count == 1 ? GetProductName(lowStockProducts[0]) : null;
                if (string.IsNullOrEmpty(productName))
                {
                    SetKey(lowStockText, KeyLowStockMany);
                }
                else
                {
                    SetKey(lowStockText, KeyLowStockOne, productName);
                }
            }

            ApplyCardLayout(lowStockShown);
        }

        // Ad, panel açılırken bir kez çözülür (round sonunda dil değiştirilemez: Ayarlar yalnızca Mola'dan açılır).
        private static string GetProductName(ProductData product)
        {
            LocalizationService localization = GameManager.Instance != null ? GameManager.Instance.Localization : null;
            if (localization == null || string.IsNullOrEmpty(product.nameKey))
            {
                return null;
            }

            string name = localization.Get(product.nameKey);

            // Anahtar dosyada yoksa Get anahtarın kendisini döndürür; o zaman genel metin kullanılır.
            return name == product.nameKey ? null : name;
        }

        // Prefab'daki kart yerleşimini bir kez kaydeder (Awake'te, henüz hiçbir şey kaydırılmadan).
        private void CacheCardLayout()
        {
            if (card == null || cardInner == null || lowStockRow == null)
            {
                return;
            }

            var lowStockRect = (RectTransform)lowStockRow.transform;
            lowStockHomeY = lowStockRect.anchoredPosition.y;
            foreach (Transform child in cardInner)
            {
                if (child is RectTransform rect && rect != lowStockRect)
                {
                    cardChildren.Add(rect);
                    cardChildHomes.Add(rect.anchoredPosition);
                }
            }

            cardHomeSize = card.sizeDelta;
            innerHomeSize = cardInner.sizeDelta;
            cardLayoutCached = true;
        }

        // Stok azken kart lowStockExtraHeight kadar uzar: uyarı satırının üstündekiler yarısı kadar yukarı, altındakiler
        // yarısı kadar aşağı kayar. Uzayan kart ekrana sığmazsa (geniş ekranda tuval daha alçaktır) orantılı küçültülür.
        // Stok yeterliyken her şey prefab'daki yerine ve boyuna döner.
        private void ApplyCardLayout(bool lowStock)
        {
            if (!cardLayoutCached)
            {
                return;
            }

            float extra = lowStock ? lowStockExtraHeight : 0f;
            float shift = extra * 0.5f;
            for (int i = 0; i < cardChildren.Count; i++)
            {
                Vector2 home = cardChildHomes[i];
                cardChildren[i].anchoredPosition = new Vector2(home.x, home.y + (home.y > lowStockHomeY ? shift : -shift));
            }

            card.sizeDelta = cardHomeSize + new Vector2(0f, extra);
            cardInner.sizeDelta = innerHomeSize + new Vector2(0f, extra);
            card.localScale = Vector3.one * GetCardFitScale(card.sizeDelta.y);
        }

        // Kart ekranın yüksekliğine (paylar hariç) sığmıyorsa küçültme oranı. Prefab boyundaki kart hiçbir zaman küçültülmez.
        private float GetCardFitScale(float height)
        {
            var area = content != null ? content.transform as RectTransform : null;
            float available = area != null ? area.rect.height - screenMargin * 2f : 0f;
            float limit = Mathf.Max(available, cardHomeSize.y);
            return height > limit && height > 0f ? limit / height : 1f;
        }

        // Üst satır: [Mutfağa git?] [Tekrar oyna?] [2x?]. Satırın genişliği ve aralık prefab'daki Tekrar oyna (sol) ve 2x (sağ)
        // yerlerinden gelir; tek buton ortada ve prefab genişliğinde, iki buton prefab'daki yerlerinde, üç buton daralarak sığar.
        private void LayoutPrimaryRow(bool hasAd)
        {
            if (playAgainRect == null)
            {
                return;
            }

            primaryRow.Clear();
            if ((lowStockShown || outOfCake) && kitchenRect != null)
            {
                primaryRow.Add(kitchenRect);
            }

            if (!outOfCake)
            {
                primaryRow.Add(playAgainRect);
            }

            if (hasAd && adRect != null)
            {
                primaryRow.Add(adRect);
            }

            float width = primaryHomeWidth;
            float columnDistance = adRect != null ? adHomePosition.x - playAgainHomePosition.x : width;
            float gap = Mathf.Max(0f, columnDistance - width);
            float rowWidth = columnDistance + width;
            float centerX = adRect != null ? (playAgainHomePosition.x + adHomePosition.x) * 0.5f : 0f;

            int count = primaryRow.Count;
            float buttonWidth = count <= 1 ? width : Mathf.Min(width, (rowWidth - gap * (count - 1)) / count);
            float total = buttonWidth * count + gap * (count - 1);
            float x = centerX - total * 0.5f + buttonWidth * 0.5f;
            foreach (RectTransform button in primaryRow)
            {
                button.anchoredPosition = new Vector2(x, button.anchoredPosition.y);
                SetButtonWidth(button, buttonWidth);
                x += buttonWidth + gap;
            }
        }

        private static void SetButtonWidth(RectTransform button, float width)
        {
            button.sizeDelta = new Vector2(width, button.sizeDelta.y);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null && label.rectTransform != button)
            {
                label.rectTransform.sizeDelta = new Vector2(width, label.rectTransform.sizeDelta.y);
            }
        }

        // Gerçek zamanlı hafif büyüyüp küçülme; reklam oynarken (buton pasifken) durur.
        private void PulseKitchenButton()
        {
            if ((!lowStockShown && !outOfCake) || kitchenRect == null || settings == null)
            {
                return;
            }

            float scale = 1f;
            if (kitchenButton.interactable && settings.kitchenPulseFrequency > 0f)
            {
                float wave = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * settings.kitchenPulseFrequency * 2f * Mathf.PI);
                scale = Mathf.Lerp(1f, settings.kitchenPulseScale, wave);
            }

            kitchenRect.localScale = Vector3.one * scale;
        }

        private void ResetKitchenPulse()
        {
            if (kitchenRect != null)
            {
                kitchenRect.localScale = Vector3.one;
            }
        }

        // ------------------------------------------------------------------ Rekor

        // Önceki rekor varken skor veya yıldız rekoru kırıldıysa rozet, kırılmadıysa "En iyi" satırı; ilk oyunda hiçbiri.
        // Skor 2x reklam bonusunu içermez; bonus alınsa da rozet ve önceki rekor değişmez.
        private void ShowRecord()
        {
            bool hadRecord = result.hadPreviousRecord;
            bool newRecord = hadRecord && (result.isNewBestScore || result.isNewBestStars);

            recordShown = newRecord && recordBadge != null;
            recordRevealTime = -1f;

            if (recordBadge != null)
            {
                recordBadge.gameObject.SetActive(recordShown);

                // Yıldızlar dolana kadar görünmez; zıplama 0 ölçekten başlar.
                recordBadge.localScale = Vector3.zero;
            }

            if (recordShown)
            {
                // Skor rekoru varsa önceki skor yazılır (yıldız rekoru da kırılmış olabilir, yıldızlar kartta görünür).
                if (result.isNewBestScore)
                {
                    SetKey(recordDetailText, KeyPreviousRecord, result.previousBestScore);
                }
                else
                {
                    SetKey(recordDetailText, KeyStarRecord);
                }
            }

            // "En iyi" satırı da yıldızlardan sonra çıkar (ShowRecordAfterStars); o zamana kadar kapalı bekler.
            bestScorePending = hadRecord && !newRecord && bestScoreRow != null;
            if (bestScoreRow != null)
            {
                bestScoreRow.SetActive(false);
            }

            if (bestScorePending)
            {
                SetKey(bestScoreText, KeyBestScore, result.previousBestScore);
            }
        }

        // Yıldızlar dolunca (instant: dokununca atlamada) rozet ya da "En iyi" satırı görünür. Atlamada rozet zıplamayı
        // geçer: ölçeği hemen 1'dir, nabız ve parlama oradan sürer.
        private void ShowRecordAfterStars(bool instant)
        {
            if (recordShown && recordRevealTime < 0f)
            {
                recordRevealTime = Time.unscaledTime - (instant && settings != null ? settings.recordPopDuration : 0f);
                AnimateRecordBadge();
            }

            if (bestScorePending && bestScoreRow != null)
            {
                bestScorePending = false;
                bestScoreRow.SetActive(true);
            }

            PlayPendingConfetti();
        }

        // ------------------------------------------------------------------ Konfeti

        // Açılışta bu round'un konfeti adedi hesaplanır (tüm yıldızlar / yeni rekor); önceki açılıştan kalan parçalar toplanır.
        private void PrepareConfetti()
        {
            pendingConfetti = 0;
            if (confetti == null)
            {
                return;
            }

            confetti.Clear();
            UIFeedbackSettings feedback = confetti.Settings;
            if (feedback == null)
            {
                return;
            }

            bool newRecord = FeedbackMath.IsNewRecord(result.hadPreviousRecord, result.isNewBestScore, result.isNewBestStars);
            pendingConfetti = FeedbackMath.RoundEndConfettiCount(result.stars, starRow.Count, newRecord,
                feedback.confettiCount, feedback.confettiBigCount);

            // Parçalar şimdi (panel açılırken) üretilir; patlama anında Instantiate olmaz, eski telefonda ilk patlama takılmaz.
            if (pendingConfetti > 0)
            {
                confetti.Prewarm(pendingConfetti);
            }
        }

        // Yıldızlar dolunca (veya atlanınca) bir kez, yıldız satırının ortasından patlar.
        private void PlayPendingConfetti()
        {
            if (pendingConfetti <= 0 || confetti == null)
            {
                return;
            }

            int count = pendingConfetti;
            pendingConfetti = 0;
            confetti.Play((RectTransform)starRow.transform, count);
        }

        // Zıplama (recordPopCurve), sonra hafif nabız + parlama + köşe yıldızlarının pırıltısı. Gerçek zamanlıdır.
        private void AnimateRecordBadge()
        {
            if (!recordShown || recordBadge == null || settings == null || recordRevealTime < 0f)
            {
                return;
            }

            float elapsed = Time.unscaledTime - recordRevealTime;
            float popDuration = settings.recordPopDuration;

            // Nabız dalgası (0..1), zıplama bittiği anda 0'dan başlar; zıplama sırasında 0'da kalır.
            float pulseTime = Mathf.Max(0f, elapsed - popDuration);
            float wave = settings.recordPulseFrequency > 0f
                ? 0.5f - 0.5f * Mathf.Cos(pulseTime * settings.recordPulseFrequency * 2f * Mathf.PI)
                : 0f;

            float scale = elapsed < popDuration
                ? settings.recordPopCurve.Evaluate(elapsed / popDuration)
                : Mathf.Lerp(1f, settings.recordPulseScale, wave);
            recordBadge.localScale = Vector3.one * scale;

            if (recordGlow != null)
            {
                Color glow = settings.recordGlowColor;
                glow.a = Mathf.Lerp(settings.recordGlowAlphaMin, settings.recordGlowAlphaMax, wave);
                recordGlow.color = glow;
            }

            if (recordSparkles != null)
            {
                // Yıldızlar rozet büyürken küçülür (ters fazda pırıltı) ve döner.
                float sparkleScale = Mathf.Lerp(1f, settings.recordSparkleMinScale, wave);
                Quaternion spin = Quaternion.Euler(0f, 0f, -elapsed * settings.recordSparkleSpinSpeed);
                foreach (RectTransform sparkle in recordSparkles)
                {
                    if (sparkle != null)
                    {
                        sparkle.localScale = Vector3.one * sparkleScale;
                        sparkle.localRotation = spin;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Yardımcılar

        private void SetMainButtonsInteractable(bool interactable)
        {
            SetInteractable(playAgainButton, interactable);
            SetInteractable(shopButton, interactable);
            SetInteractable(upgradesButton, interactable);
            SetInteractable(kitchenButton, interactable);
        }

        // Ödül alındıysa, reklam oynuyorsa veya reklam hazır değilse buton pasif görünür.
        private void RefreshAdButton()
        {
            if (adButton == null || !adButton.gameObject.activeSelf)
            {
                return;
            }

            IAdsService ads = GameManager.Instance != null ? GameManager.Instance.Ads : null;
            bool ready = ads != null && ads.IsRewardedReady;
            SetInteractable(adButton, ready && !adPlaying && !bonusClaimed);
        }

        private void SetGold(int value)
        {
            shownGold = value;
            if (goldValue != null)
            {
                goldValue.SetText("{0}", value);
            }
        }

        private void SetTips(int value)
        {
            if (tipsValue != null)
            {
                tipsValue.SetText("{0}", value);
            }
        }

        // Kombo 0 ise "0" (round_end.combo_none), değilse "{0} art arda". Değer değişmediyse yazı yenilenmez.
        private void SetCombo(int value)
        {
            if (value == shownCombo)
            {
                return;
            }

            shownCombo = value;
            if (value > 0)
            {
                SetKey(comboValue, KeyComboValue, value);
            }
            else
            {
                SetKey(comboValue, KeyComboNone);
            }
        }

        private static void SetKey(LocalizedText text, string key, params object[] args)
        {
            if (text != null)
            {
                text.SetKey(key, args);
            }
        }

        private static void SetInteractable(Button button, bool interactable)
        {
            if (button != null && button.interactable != interactable)
            {
                button.interactable = interactable;
            }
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
