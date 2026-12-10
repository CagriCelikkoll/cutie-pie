using CutiePie.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: Salon'un üst barını (SalonHud, G27) kurar. "Cutie Pie/UI/Salon Üst Barını Kur" yerinde günceller;
    /// değişiklik yoksa prefab kaydedilmez, sahne kirletilmez. Salon sahnesinde ayrıca:
    /// - SettingsPanel örneği yoksa ekler (Ayarlar butonu için) ve referansları bağlar.
    /// - Core'un eski GoldPanel ve TimerCanvas'ını YALNIZCA sahnedeki örneklerinde kapatır (Core prefab'ları değişmez).
    /// Sayılar yalnızca yerleşimdir (1920x1080 tasarım alanı, merkez 0,0); renkler RoundEndSettings'ten gelir.
    /// G31: üst bar öğeleri Bar/SafeArea'ya taşınır (çentik), Mola kartına "Pastaneye dön" ve onay kartı eklenir.
    /// </summary>
    public static class SalonHudUIBuilder
    {
        private const string MenuPath = "Cutie Pie/UI/Salon Üst Barını Kur";
        private const string SalonSceneName = "Salon";
        private const string PrefabPath = UIBuilderKit.PrefabFolder + "/SalonHud.prefab";
        private const string SettingsPrefabPath = UIBuilderKit.PrefabFolder + "/SettingsPanel.prefab";

        // Core'un eski göstergeleri (sahne örneğinde kapatılır).
        private const string OldGoldPanelName = "GoldPanel";
        private const string OldTimerCanvasName = "TimerCanvas";

        // Round sonu (10), ayarlar (20) ve stok uyarısının (30) altında.
        private const int CanvasSortingOrder = 5;

        private static readonly Vector2 DesignSize = new Vector2(1920f, 1080f);

        // Üst bar: sol üstte duraklat; süre, altın, kalpler ve kombo vitrinin sağında (vitrin kapanmaz).
        private static readonly Vector2 PausePosition = new Vector2(-915f, 496f);
        private static readonly Vector2 PauseSize = new Vector2(74f, 80f);
        private static readonly Vector2 PauseBarSize = new Vector2(12f, 36f);
        private const float PauseBarX = 11f;
        private const float BarY = 492f;
        private const float BarHeight = 84f;

        private const float InfoX = 150f;
        private static readonly Vector2 InfoSize = new Vector2(520f, BarHeight);
        private static readonly Vector2 TimePosition = new Vector2(-140f, 0f);
        private static readonly Vector2 TimeSize = new Vector2(180f, 64f);
        private static readonly Vector2 GoldIconPosition = new Vector2(0f, 0f);
        private const float GoldIconSize = 56f;
        private static readonly Vector2 GoldPosition = new Vector2(135f, 0f);
        private static readonly Vector2 GoldSize = new Vector2(200f, 64f);
        private const float BarFontSize = 48f;

        private const float HeartsPanelX = 570f;
        private static readonly Vector2 HeartsPanelSize = new Vector2(260f, BarHeight);
        private static readonly Vector2 HeartsSize = new Vector2(220f, 56f);

        private const float ComboX = 800f;
        private static readonly Vector2 ComboSize = new Vector2(160f, BarHeight);
        private static readonly Vector2 ComboTextSize = new Vector2(120f, 64f);

        // Duraklat kartı (kart merkezine göre).
        private static readonly Vector2 CardSize = new Vector2(720f, 720f);
        private static readonly Vector2 TitlePosition = new Vector2(0f, 250f);
        private static readonly Vector2 TitleSize = new Vector2(600f, 100f);
        private const float TitleFontSize = 64f;
        private static readonly Vector2 ResumePosition = new Vector2(0f, 95f);
        private static readonly Vector2 SettingsPosition = new Vector2(0f, -55f);
        private static readonly Vector2 QuitPosition = new Vector2(0f, -205f);
        private static readonly Vector2 ButtonSize = new Vector2(440f, 124f);
        private const float ButtonFontSize = 46f;

        // "Pastaneye dön" onay kartı (kart merkezine göre).
        private static readonly Vector2 ConfirmCardSize = new Vector2(820f, 480f);
        private static readonly Vector2 ConfirmMessagePosition = new Vector2(0f, 80f);
        private static readonly Vector2 ConfirmMessageSize = new Vector2(700f, 220f);
        private const float ConfirmMessageFontSize = 44f;
        private static readonly Vector2 ConfirmYesPosition = new Vector2(-180f, -140f);
        private static readonly Vector2 ConfirmNoPosition = new Vector2(180f, -140f);
        private static readonly Vector2 ConfirmButtonSize = new Vector2(320f, 116f);

        // Güvenli alan: kenara yakın öğeler bu çocuğa taşınır (zemin yok; bar tam ekran kalır).
        private const string SafeAreaName = "SafeArea";
        private static readonly Vector2 LeftAnchor = new Vector2(0f, 0.5f);
        private static readonly Vector2 CenterAnchor = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 RightAnchor = new Vector2(1f, 0.5f);

        private const string KeyTitle = "salon.pause_title";
        private const string KeyResume = "salon.pause_resume";
        private const string KeySettings = "salon.pause_settings";
        private const string KeyQuit = "salon.pause_quit";
        private const string KeyConfirmMessage = "salon.quit_confirm_message";
        private const string KeyConfirmYes = "salon.quit_confirm_yes";
        private const string KeyConfirmNo = "salon.quit_confirm_no";

        [MenuItem(MenuPath)]
        private static void Build()
        {
            if (EditorSceneManager.GetActiveScene().name != SalonSceneName)
            {
                EditorUtility.DisplayDialog("Salon Üst Barı", "Önce Salon.unity sahnesini açın.", "Tamam");
                return;
            }

            RoundManager roundManager = Object.FindObjectOfType<RoundManager>(true);
            if (roundManager == null)
            {
                EditorUtility.DisplayDialog("Salon Üst Barı", "Sahnede RoundManager yok; önce Cutie Pie/Salon/7 adımını çalıştırın.", "Tamam");
                return;
            }

            CizimArtPostprocessor.EnsureUpToDate();
            GameObject prefab = UIBuilderKit.UpdatePrefabInPlace(PrefabPath, "SalonHud", EnsurePrefab);

            bool changed = false;
            SalonHud hud = PlaceInScene<SalonHud>(prefab, ref changed);
            SettingsPanel settingsPanel = PlaceInScene<SettingsPanel>(
                AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPrefabPath), ref changed);
            if (settingsPanel == null)
            {
                Debug.LogWarning($"[SalonHudUIBuilder] '{SettingsPrefabPath}' bulunamadı; Ayarlar butonu gizli kalacak.");
            }

            var so = new SerializedObject(hud);
            UIBuilderKit.EnsureReference(so, "roundManager", roundManager, ref changed);
            UIBuilderKit.EnsureReference(so, "settingsPanel", settingsPanel, ref changed);
            so.ApplyModifiedProperties();

            DisableInstance(FindOldCurrencyRoot(), OldGoldPanelName, ref changed);
            DisableInstance(roundManager.transform, OldTimerCanvasName, ref changed);

            if (!changed)
            {
                Debug.Log("[SalonHudUIBuilder] Sahne zaten güncel.");
                return;
            }

            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            Selection.activeGameObject = hud.gameObject;
            Debug.Log("[SalonHudUIBuilder] Salon üst barı kuruldu. Sahneyi kaydetmeyi unutmayın (Ctrl+S).");
        }

        // ------------------------------------------------------------------ Sahne

        private static T PlaceInScene<T>(GameObject prefab, ref bool changed) where T : Component
        {
            T existing = Object.FindObjectOfType<T>(true);
            if (existing != null || prefab == null)
            {
                return existing;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(instance, "Salon Üst Barı");
            changed = true;
            return instance.GetComponent<T>();
        }

        // Başka panellerde de (ör. UpgradesPanel) CurrencyDisplay vardır; kökünde GoldPanel olan sahne örneği aranır.
        private static Transform FindOldCurrencyRoot()
        {
            foreach (CurrencyDisplay display in Object.FindObjectsOfType<CurrencyDisplay>(true))
            {
                if (UIBuilderKit.FindChild(display.transform.root, OldGoldPanelName) != null)
                {
                    return display.transform.root;
                }
            }

            return null;
        }

        // Yalnızca sahnedeki örnekte kapatılır (prefab override); prefab asset'i değişmez.
        private static void DisableInstance(Transform owner, string childName, ref bool changed)
        {
            Transform child = owner != null ? UIBuilderKit.FindChild(owner, childName) : null;
            if (child == null)
            {
                Debug.LogWarning($"[SalonHudUIBuilder] Sahnede '{childName}' bulunamadı; kapatılmadı.");
                return;
            }

            if (!child.gameObject.activeSelf)
            {
                return;
            }

            Undo.RecordObject(child.gameObject, "Eski Gösterge");
            child.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
            changed = true;
        }

        // ------------------------------------------------------------------ Prefab

        private static bool EnsurePrefab(GameObject root)
        {
            bool changed = false;
            RoundEndSettings settings = UIBuilderKit.GetOrCreateSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();

            if (root.GetComponent<Canvas>() == null)
            {
                UIBuilderKit.SetupCanvas(root, CanvasSortingOrder);
                changed = true;
            }

            SalonHud hud = UIBuilderKit.EnsureComponent<SalonHud>(root, ref changed);
            var so = new SerializedObject(hud);

            EnsureBar(root.transform, settings, rounded, so, ref changed);
            EnsurePauseCard(root.transform, settings, rounded, so, ref changed);

            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static void EnsureBar(Transform root, RoundEndSettings settings, Sprite rounded, SerializedObject so, ref bool changed)
        {
            // Dar ekranda kameradaki 19.2 x 10.8 alanla birlikte küçülür.
            RectTransform bar = UIBuilderKit.EnsureRectChild(root, "Bar", Vector2.zero, DesignSize, ref changed);
            DesignAreaFitter fitter = UIBuilderKit.EnsureComponent<DesignAreaFitter>(bar.gameObject, ref changed);
            var fitterSo = new SerializedObject(fitter);
            UIBuilderShapes.EnsureVector2(fitterSo, "designSize", DesignSize, ref changed);
            fitterSo.ApplyModifiedPropertiesWithoutUndo();

            // Çentik: öğeler güvenli alana yaslanan çocuğa taşınır (eski prefab'da doğrudan Bar'ın altındaydılar).
            // Duraklat sol kenara, kalpler ve kombo sağ kenara bağlanır; süre/altın paneli ortada kalır. 16:9'da görünüm aynı.
            RectTransform safe = EnsureSafeArea(bar, ref changed);

            UIBuilderKit.EnsureReference(so, "pauseButton", EnsurePauseButton(safe, settings, ref changed), ref changed);

            RectTransform info = EnsurePanel(safe, "InfoPanel", CenterAnchor, InfoX, InfoSize, rounded, settings, ref changed);
            UIBuilderKit.EnsureReference(so, "timeText", UIBuilderKit.EnsureText(info, "Time", null, TimePosition, TimeSize,
                BarFontSize, settings.textColor, TextAlignmentOptions.Center, ref changed), ref changed);
            Sprite gold = CizimArt.UiSprite("ikon_altin");
            UIBuilderKit.EnsureIcon(info, "GoldIcon", GoldIconPosition, GoldIconSize, gold, Color.white, ref changed);
            UIBuilderKit.EnsureReference(so, "goldText", UIBuilderKit.EnsureText(info, "Gold", null, GoldPosition, GoldSize,
                BarFontSize, settings.textColor, TextAlignmentOptions.Left, ref changed), ref changed);

            RectTransform heartsPanel = EnsurePanel(safe, "HeartsPanel", RightAnchor, HeartsPanelX, HeartsPanelSize, rounded,
                settings, ref changed);
            RectTransform hearts = UIBuilderKit.EnsureRectChild(heartsPanel, "Hearts", Vector2.zero, HeartsSize, ref changed);
            Sprite heartFull = CizimArt.UiSprite("ikon_kalp");
            Image heart = UIBuilderKit.EnsureIcon(hearts, "HeartTemplate", Vector2.zero, HeartsSize.y, heartFull, Color.white, ref changed);
            UIBuilderKit.EnsureActive(heart.gameObject, false, ref changed);
            UIBuilderKit.EnsureReference(so, "heartsRoot", hearts, ref changed);
            UIBuilderKit.EnsureReference(so, "heartTemplate", heart, ref changed);

            // Elle takılmış kalp görseli korunur.
            EnsureSpriteIfEmpty(so, "heartFull", heartFull, ref changed);
            EnsureSpriteIfEmpty(so, "heartEmpty", CizimArt.UiSprite("ikon_kalp_bos"), ref changed);

            RectTransform combo = EnsurePanel(safe, "Combo", RightAnchor, ComboX, ComboSize, rounded, settings, ref changed);
            UIBuilderKit.EnsureReference(so, "comboText", UIBuilderKit.EnsureText(combo, "Text", null, Vector2.zero, ComboTextSize,
                BarFontSize, settings.textColor, TextAlignmentOptions.Center, ref changed), ref changed);
            UIBuilderKit.EnsureReference(so, "comboRoot", combo.gameObject, ref changed);
        }

        // Bar'a tam yayılan SafeArea çocuğu (yatay kenarlar); eski yerleşimdeki öğeler ona taşınır.
        private static RectTransform EnsureSafeArea(RectTransform bar, ref bool changed)
        {
            RectTransform safe = UIBuilderKit.EnsureStretchedChild(bar, SafeAreaName, ref changed);
            SafeArea safeArea = UIBuilderKit.EnsureComponent<SafeArea>(safe.gameObject, ref changed);
            var safeSo = new SerializedObject(safeArea);
            SerializedProperty edges = safeSo.FindProperty("edges");
            if (edges.intValue != (int)SafeAreaEdges.Horizontal)
            {
                edges.intValue = (int)SafeAreaEdges.Horizontal;
                changed = true;
            }

            safeSo.ApplyModifiedPropertiesWithoutUndo();

            foreach (string name in new[] { "PauseButton", "InfoPanel", "HeartsPanel", "Combo" })
            {
                Transform child = UIBuilderKit.FindChild(bar, name);
                if (child != null)
                {
                    child.SetParent(safe, false);
                    changed = true;
                }
            }

            return safe;
        }

        // Yerleşim 1920x1080 tasarım alanında merkeze göre verilir; anchor'a (sol / orta / sağ kenar) göre çevrilir.
        private static RectTransform EnsureAnchoredChild(RectTransform parent, string name, Vector2 anchor, Vector2 centerPosition,
            Vector2 size, ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureChild(parent, name,
                () => UIBuilderKit.CreateRect(parent, name, centerPosition, size), ref changed);
            Vector2 position = centerPosition - Vector2.Scale(anchor - CenterAnchor, DesignSize);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchorMin, anchor, v => tf.anchorMin = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchorMax, anchor, v => tf.anchorMax = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.pivot, CenterAnchor, v => tf.pivot = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchoredPosition, position, v => tf.anchoredPosition = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.sizeDelta, size, v => tf.sizeDelta = v);
            return tf;
        }

        private static Button EnsurePauseButton(RectTransform safe, RoundEndSettings settings, ref bool changed)
        {
            RectTransform tf = EnsureAnchoredChild(safe, "PauseButton", LeftAnchor, PausePosition, PauseSize, ref changed);
            Image image = UIBuilderKit.EnsureComponent<Image>(tf.gameObject, ref changed);
            CizimArt.Ensure(image, CizimArt.UiSprite("daire_pembe"), ref changed);

            Button button = tf.GetComponent<Button>();
            if (button == null)
            {
                button = UIBuilderKit.AddButton(tf.gameObject, image);
                changed = true;
            }

            EnsurePauseBar(tf, "BarLeft", -PauseBarX, settings, ref changed);
            EnsurePauseBar(tf, "BarRight", PauseBarX, settings, ref changed);
            return button;
        }

        // Duraklat simgesinin tek çubuğu (çizimi yok; düz kutu).
        private static void EnsurePauseBar(RectTransform parent, string name, float x, RoundEndSettings settings, ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureRectChild(parent, name, new Vector2(x, 0f), PauseBarSize, ref changed);
            if (tf.GetComponent<Image>() != null)
            {
                return;
            }

            Image image = tf.gameObject.AddComponent<Image>();
            image.color = settings.textColor;
            image.raycastTarget = false;
            changed = true;
        }

        // Krem zemin; tıklama yakalamaz (altındaki masa ve müşteriye dokunulabilir).
        private static RectTransform EnsurePanel(RectTransform parent, string name, Vector2 anchor, float x, Vector2 size,
            Sprite rounded, RoundEndSettings settings, ref bool changed)
        {
            RectTransform tf = EnsureAnchoredChild(parent, name, anchor, new Vector2(x, BarY), size, ref changed);
            Image image = tf.GetComponent<Image>();
            if (image == null)
            {
                image = UIBuilderKit.AddSlicedImage(tf.gameObject, rounded, settings.cardColor);
                image.raycastTarget = false;
                changed = true;
            }

            CizimArt.EnsureSliced(image, CizimArt.UiSprite("panel_krem"), size, ref changed);
            return tf;
        }

        private static void EnsurePauseCard(Transform root, RoundEndSettings settings, Sprite rounded, SerializedObject so,
            ref bool changed)
        {
            RectTransform content = UIBuilderKit.EnsureStretchedChild(root, "PauseContent", ref changed);
            UIBuilderKit.EnsureChild(content, "Dim", () =>
            {
                UIBuilderKit.CreateDim(content, settings);
                return (RectTransform)UIBuilderKit.FindChild(content, "Dim");
            }, ref changed);

            RectTransform card = EnsureCard(content, "Card", CardSize, rounded, settings, ref changed);
            Transform inner = UIBuilderKit.FindChild(card, "Inner");

            UIBuilderKit.EnsureText(inner, "Title", KeyTitle, TitlePosition, TitleSize, TitleFontSize, settings.textColor,
                TextAlignmentOptions.Center, ref changed);
            Button resume = UIBuilderKit.EnsureButton(inner, "ResumeButton", KeyResume, ResumePosition, ButtonSize, ButtonFontSize,
                settings.playAgainColor, rounded, settings, ref changed);
            CizimArt.EnsureButton(resume, CizimArt.UiSprite("buton_yesil"), ButtonSize, ref changed);
            Button settingsButton = UIBuilderKit.EnsureButton(inner, "SettingsButton", KeySettings, SettingsPosition, ButtonSize,
                ButtonFontSize, settings.shopButtonColor, rounded, settings, ref changed);
            CizimArt.EnsureButton(settingsButton, CizimArt.UiSprite("buton_pembe"), ButtonSize, ref changed);
            Button quitButton = UIBuilderKit.EnsureButton(inner, "QuitButton", KeyQuit, QuitPosition, ButtonSize,
                ButtonFontSize, settings.closeButtonColor, rounded, settings, ref changed);
            CizimArt.EnsureButton(quitButton, CizimArt.UiSprite("buton_sari"), ButtonSize, ref changed);

            UIBuilderKit.EnsureReference(so, "pauseContent", content.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "pauseCard", card.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "resumeButton", resume, ref changed);
            UIBuilderKit.EnsureReference(so, "settingsButton", settingsButton, ref changed);
            UIBuilderKit.EnsureReference(so, "quitButton", quitButton, ref changed);

            EnsureQuitConfirmCard(content, settings, rounded, so, ref changed);

            // Prefab kart kapalı kaydedilir; SalonHud Awake'te de gizler.
            UIBuilderKit.EnsureActive(content.gameObject, false, ref changed);
        }

        // "Pastaneye dön" onayı: mesaj + Evet / Hayır (Shop'taki çıkış penceresi gibi pembe / mint). Kapalı kaydedilir.
        private static void EnsureQuitConfirmCard(RectTransform content, RoundEndSettings settings, Sprite rounded,
            SerializedObject so, ref bool changed)
        {
            RectTransform card = EnsureCard(content, "QuitConfirmCard", ConfirmCardSize, rounded, settings, ref changed);
            Transform inner = UIBuilderKit.FindChild(card, "Inner");

            UIBuilderKit.EnsureText(inner, "Message", KeyConfirmMessage, ConfirmMessagePosition, ConfirmMessageSize,
                ConfirmMessageFontSize, settings.textColor, TextAlignmentOptions.Center, ref changed);
            Button yes = UIBuilderKit.EnsureButton(inner, "YesButton", KeyConfirmYes, ConfirmYesPosition, ConfirmButtonSize,
                ButtonFontSize, settings.closeButtonColor, rounded, settings, ref changed);
            CizimArt.EnsureButton(yes, CizimArt.UiSprite("buton_pembe"), ConfirmButtonSize, ref changed);
            Button no = UIBuilderKit.EnsureButton(inner, "NoButton", KeyConfirmNo, ConfirmNoPosition, ConfirmButtonSize,
                ButtonFontSize, settings.playAgainColor, rounded, settings, ref changed);
            CizimArt.EnsureButton(no, CizimArt.UiSprite("buton_mint"), ConfirmButtonSize, ref changed);

            UIBuilderKit.EnsureReference(so, "quitConfirmCard", card.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "quitYesButton", yes, ref changed);
            UIBuilderKit.EnsureReference(so, "quitNoButton", no, ref changed);

            UIBuilderKit.EnsureActive(card.gameObject, false, ref changed);
        }

        // Kenarlıklı kart (dış + Inner); var olan kart da istenen boyuta getirilir, krem çizim dışa takılır.
        private static RectTransform EnsureCard(RectTransform content, string name, Vector2 size, Sprite rounded,
            RoundEndSettings settings, ref bool changed)
        {
            RectTransform card = UIBuilderKit.EnsureChild(content, name,
                () => (RectTransform)UIBuilderKit.CreateCard(content, name, size, rounded, settings).parent, ref changed);
            UIBuilderKit.EnsureRect(card, Vector2.zero, size + Vector2.one * (UIBuilderKit.CardBorderWidth * 2f), ref changed);
            Transform inner = UIBuilderKit.FindChild(card, "Inner");
            if (inner != null)
            {
                UIBuilderKit.EnsureRect((RectTransform)inner, Vector2.zero, size, ref changed);
            }

            CizimArt.EnsureBox(card, CizimArt.UiSprite("panel_krem"), true, size, ref changed);
            return card;
        }

        private static void EnsureSpriteIfEmpty(SerializedObject so, string property, Sprite sprite, ref bool changed)
        {
            if (so.FindProperty(property).objectReferenceValue == null)
            {
                UIBuilderKit.EnsureReference(so, property, sprite, ref changed);
            }
        }
    }
}
