using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: G6 round sonu ekranını ve G8 geliştirme mağazasını kurar.
    /// "Cutie Pie/UI/Round Sonu Panelini Kur" tekrar çalıştırılabilir: yer tutucu sprite'ları ve RoundEndSettings asset'ini
    /// yoksa üretir, UpgradeCard / UpgradesPanel / RoundEndPanel prefab'larını baştan kurar (UpgradesPanel, RoundEndPanel'in
    /// içine iç içe prefab olarak girer), RoundEndPanel'i Salon sahnesine ekler (yoksa) ve sahnedeki RoundManager'ı bağlar.
    /// Renkler RoundEndSettings'ten okunur; buradaki sayılar yalnızca yerleşimdir (1920x1080 referans).
    /// </summary>
    public static class RoundEndUIBuilder
    {
        private const string MenuPath = "Cutie Pie/UI/Round Sonu Panelini Kur";
        private const string SalonSceneName = "Salon";
        private const string PrefabPath = UIBuilderKit.PrefabFolder + "/RoundEndPanel.prefab";

        // Canvas: TimerCanvas'ın (0) üstünde; geliştirme paneli (20) bunun da üstündedir.
        private const int CanvasSortingOrder = 10;

        // Kart yerleşimi (kart merkezine göre, referans piksel).
        private static readonly Vector2 CardSize = new Vector2(1120f, 920f);
        private const float TitleY = 375f;
        private static readonly Vector2 TitleSize = new Vector2(1000f, 100f);
        private const float TitleFontSize = 76f;
        private const float EarlyEndY = 295f;
        private static readonly Vector2 EarlyEndSize = new Vector2(900f, 60f);
        private const float EarlyEndFontSize = 34f;
        private const float StarsY = 190f;
        private const float StarSize = 130f;
        private const float StarSpacing = 40f;
        private static readonly float[] StatRowY = { 60f, -30f, -120f };
        private static readonly Vector2 StatRowSize = new Vector2(800f, 78f);
        private const float StatPaddingX = 36f;
        private const float StatFontSize = 40f;
        private static readonly float[] ButtonRowY = { -250f, -375f };
        private const float ButtonColumnX = 255f;
        private static readonly Vector2 PrimaryButtonSize = new Vector2(480f, 124f);
        private static readonly Vector2 SecondaryButtonSize = new Vector2(480f, 104f);
        private const float PrimaryButtonFontSize = 48f;
        private const float SecondaryButtonFontSize = 42f;

        private const string KeyGold = "round_end.gold";
        private const string KeyTips = "round_end.tips";
        private const string KeyBestCombo = "round_end.best_combo";
        private const string KeyComboValue = "round_end.combo_value";
        private const string KeyTitle = "round_end.title_completed";
        private const string KeyEarlyReason = "round_end.early_reason";
        private const string KeyWatchAd = "round_end.watch_ad";
        private const string KeyPlayAgain = "round_end.play_again";
        private const string KeyBackToShop = "round_end.back_to_shop";
        private const string KeyUpgrades = "round_end.upgrades";
        private const string KeyGoKitchen = "round_end.go_kitchen";
        private const string KeyLowStockMany = "round_end.low_stock_many";

        // G31 stok uyarısı: yalnızca stok azken görünür; kart LowStockExtraHeight kadar uzar (RoundEndPanel çalışma anında).
        // Satır, en alttaki istatistik satırı ile üst buton satırının arasına ortalanır.
        private const string LowStockMenuPath = "Cutie Pie/UI/Round Sonu Stok Uyarısını Kur";
        private const float LowStockExtraHeight = 80f;
        private static readonly Vector2 LowStockRowSize = new Vector2(1000f, 60f);
        private const float LowStockFontSize = 36f;
        private const float ScreenMargin = 16f;

        // Pastasız giden müşteri satırı (erken bitiş satırıyla aynı yerde, sakin renkte) ve kartın dokunuş kilidi.
        private const string EndInfoMenuPath = "Cutie Pie/UI/Round Sonu Pasta Bilgisini Kur";
        private const string KeyNoCakeMany = "round_end.no_cake_many";
        private const float StackedEarlyEndY = 32f;
        private const float StackedNoCakeY = -20f;
        private const float StackedTitleShift = 30f;

        private static float LowStockY =>
            (StatRowY[StatRowY.Length - 1] - StatRowSize.y * 0.5f + ButtonRowY[0] + PrimaryButtonSize.y * 0.5f) * 0.5f;

        // G35 rekor rozeti: yıldız satırının sağındaki boş yerde, eğik etiket. Kartı uzatmaz; "En iyi" satırı aynı yeri kullanır
        // (ikisi aynı anda görünmez). Yıldızların sağ kenarı x = 235, kartın iç kenarı x = 560.
        private const string RecordMenuPath = "Cutie Pie/UI/Round Sonu Rekor Rozetini Kur";
        private const string KeyNewRecord = "round_end.new_record";
        private const string KeyPreviousRecord = "round_end.previous_record";
        private const string KeyBestScore = "round_end.best_score";
        private static readonly Vector2 RecordSlotPosition = new Vector2(400f, StarsY);
        private static readonly Vector2 RecordBadgeSize = new Vector2(280f, 124f);
        private const float RecordBadgeAngle = -6f;
        private const float RecordBorderWidth = 6f;
        private const float RecordGlowPadding = 14f;
        private static readonly Vector2 RecordTitlePosition = new Vector2(0f, 22f);
        private static readonly Vector2 RecordTitleSize = new Vector2(240f, 56f);
        private const float RecordTitleFontSize = 40f;
        private static readonly Vector2 RecordDetailPosition = new Vector2(0f, -30f);
        private static readonly Vector2 RecordDetailSize = new Vector2(256f, 40f);
        private const float RecordDetailFontSize = 26f;
        private const float RecordSparkleSize = 40f;
        private static readonly Vector2 RecordSparkleOffset = new Vector2(128f, 54f);
        private static readonly Vector2 BestScoreSize = new Vector2(280f, 60f);
        private const float BestScoreFontSize = 30f;

        // Editör testi: oyun modunda round sonu panelini sahte sonuçla açar (RoundEnded yayınlanmaz, kayıt değişmez).
        private const string PreviewMenuRoot = "Cutie Pie/UI/Test/Rekor Önizle/";

        [MenuItem(MenuPath)]
        private static void Build()
        {
            if (EditorSceneManager.GetActiveScene().name != SalonSceneName)
            {
                EditorUtility.DisplayDialog("Round Sonu Paneli", "Önce Salon.unity sahnesini açın.", "Tamam");
                return;
            }

            RoundEndSettings settings = UIBuilderKit.GetOrCreateSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();
            Sprite star = UIBuilderKit.GetOrCreateStarSprite();

            GameObject upgradesPrefab = UpgradesUIBuilder.BuildPrefabs(settings, rounded);
            GameObject prefab = BuildPrefab(settings, rounded, star, upgradesPrefab);
            RoundEndPanel panel = PlaceInScene(prefab);
            EnsureEventSystem();

            EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
            Selection.activeGameObject = panel.gameObject;
            Debug.Log("[RoundEndUIBuilder] Round sonu paneli ve geliştirme mağazası kuruldu. Sahneyi kaydetmeyi unutmayın (Ctrl+S).");
        }

        // ------------------------------------------------------------------ Prefab

        private static GameObject BuildPrefab(RoundEndSettings settings, Sprite rounded, Sprite star, GameObject upgradesPrefab)
        {
            var root = new GameObject("RoundEndPanel", typeof(RectTransform));
            try
            {
                UIBuilderKit.SetupCanvas(root, CanvasSortingOrder);
                RoundEndPanel panel = root.AddComponent<RoundEndPanel>();

                // İçerik: perde + kart.
                RectTransform content = UIBuilderKit.CreateStretched(root.transform, "Content");
                UIBuilderKit.CreateDim(content, settings);
                RectTransform card = UIBuilderKit.CreateCard(content, "Card", CardSize, rounded, settings);

                LocalizedText title = UIBuilderKit.CreateText(card, "Title", KeyTitle, new Vector2(0f, TitleY), TitleSize,
                    TitleFontSize, settings.textColor, TextAlignmentOptions.Center).GetComponent<LocalizedText>();

                RectTransform earlyRow = UIBuilderKit.CreateRect(card, "EarlyEndRow", new Vector2(0f, EarlyEndY), EarlyEndSize);
                LocalizedText earlyText = UIBuilderKit.CreateText(earlyRow, "Text", KeyEarlyReason, Vector2.zero, EarlyEndSize,
                    EarlyEndFontSize, settings.earlyEndColor, TextAlignmentOptions.Center).GetComponent<LocalizedText>();
                earlyRow.gameObject.SetActive(false);

                StarRow starRow = CreateStars(card, star, settings);

                TMP_Text goldValue = CreateStatRow(card, "GoldRow", KeyGold, StatRowY[0], rounded, settings, null);
                TMP_Text tipsValue = CreateStatRow(card, "TipsRow", KeyTips, StatRowY[1], rounded, settings, null);
                TMP_Text comboValue = CreateStatRow(card, "ComboRow", KeyBestCombo, StatRowY[2], rounded, settings, KeyComboValue);

                Button playAgain = UIBuilderKit.CreateButton(card, "PlayAgainButton", KeyPlayAgain,
                    new Vector2(-ButtonColumnX, ButtonRowY[0]), PrimaryButtonSize, PrimaryButtonFontSize,
                    settings.playAgainColor, rounded, settings);
                Button adButton = UIBuilderKit.CreateButton(card, "AdButton", KeyWatchAd,
                    new Vector2(ButtonColumnX, ButtonRowY[0]), PrimaryButtonSize, PrimaryButtonFontSize,
                    settings.adButtonColor, rounded, settings);
                Button shop = UIBuilderKit.CreateButton(card, "ShopButton", KeyBackToShop,
                    new Vector2(-ButtonColumnX, ButtonRowY[1]), SecondaryButtonSize, SecondaryButtonFontSize,
                    settings.shopButtonColor, rounded, settings);
                Button upgrades = UIBuilderKit.CreateButton(card, "UpgradesButton", KeyUpgrades,
                    new Vector2(ButtonColumnX, ButtonRowY[1]), SecondaryButtonSize, SecondaryButtonFontSize,
                    settings.upgradesButtonColor, rounded, settings);

                // Geliştirme mağazası ayrı prefab; burada iç içe örneği durur (alt Canvas olarak ölçeği bu Canvas'tan alır).
                var upgradesInstance = (GameObject)PrefabUtility.InstantiatePrefab(upgradesPrefab, root.transform);
                UIBuilderKit.PrepareNestedCanvas(upgradesInstance, UpgradesUIBuilder.CanvasSortingOrder);
                UpgradesPanel upgradesPanel = upgradesInstance.GetComponent<UpgradesPanel>();

                var so = new SerializedObject(panel);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.FindProperty("content").objectReferenceValue = content.gameObject;
                so.FindProperty("title").objectReferenceValue = title;
                so.FindProperty("earlyEndRow").objectReferenceValue = earlyRow.gameObject;
                so.FindProperty("earlyEndText").objectReferenceValue = earlyText;
                so.FindProperty("goldValue").objectReferenceValue = goldValue;
                so.FindProperty("tipsValue").objectReferenceValue = tipsValue;
                so.FindProperty("comboValue").objectReferenceValue = comboValue.GetComponent<LocalizedText>();
                so.FindProperty("starRow").objectReferenceValue = starRow;
                so.FindProperty("adButton").objectReferenceValue = adButton;
                so.FindProperty("adButtonLabel").objectReferenceValue = adButton.GetComponentInChildren<LocalizedText>(true);
                so.FindProperty("playAgainButton").objectReferenceValue = playAgain;
                so.FindProperty("shopButton").objectReferenceValue = shop;
                so.FindProperty("upgradesButton").objectReferenceValue = upgrades;
                so.FindProperty("upgradesPanel").objectReferenceValue = upgradesPanel;
                so.ApplyModifiedPropertiesWithoutUndo();

                // Baştan kurulumda da stok uyarısı parçaları eklenir (yerinde güncelleme menüsüyle aynı kod).
                EnsureLowStockParts(root, settings, rounded);
                EnsureRecordParts(root, settings, rounded, star);
                EnsureEndInfoParts(root, settings);
                FeedbackUIBuilder.EnsureRoundEndConfetti(root);

                // Prefab içerik kapalı kaydedilir; panel Awake'te de kendini gizler.
                content.gameObject.SetActive(false);

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ Stok uyarısı (yerinde)

        /// <summary>
        /// Var olan RoundEndPanel prefab'ını baştan kurmadan yalnızca stok uyarısı parçalarını ekler/eşitler
        /// ("Mutfağa git" butonu, uyarı satırı, kart referansları). Mevcut nesneler, butonlar ve bağlantıları değişmez;
        /// değişiklik yoksa prefab kaydedilmez. Sahnedeki örnek prefab'dan güncellenir.
        /// </summary>
        [MenuItem(LowStockMenuPath)]
        private static void BuildLowStockInPlace()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                EditorUtility.DisplayDialog("Round Sonu Stok Uyarısı",
                    "RoundEndPanel prefab'ı yok; önce 'Cutie Pie/UI/Round Sonu Panelini Kur' menüsünü çalıştırın.", "Tamam");
                return;
            }

            RoundEndSettings settings = UIBuilderKit.GetOrCreateSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();
            UIBuilderKit.UpdatePrefabInPlace(PrefabPath, "RoundEndPanel", root => EnsureLowStockParts(root, settings, rounded));
        }

        // Prefab kökünde (RoundEndPanel) Content/Card/Inner altına parçaları ekler; değişiklik olduysa true.
        private static bool EnsureLowStockParts(GameObject root, RoundEndSettings settings, Sprite rounded)
        {
            RoundEndPanel panel = root.GetComponent<RoundEndPanel>();
            Transform content = UIBuilderKit.FindChild(root.transform, "Content");
            var card = content != null ? UIBuilderKit.FindChild(content, "Card") as RectTransform : null;
            var inner = card != null ? UIBuilderKit.FindChild(card, "Inner") as RectTransform : null;
            if (panel == null || inner == null)
            {
                Debug.LogError("[RoundEndUIBuilder] RoundEndPanel / Content / Card / Inner bulunamadı; stok uyarısı eklenmedi.", root);
                return false;
            }

            bool changed = false;

            // Mutfağa git: üst satırın sol yerinde doğar; çalışma anında RoundEndPanel satırı yeniden dizer.
            Button kitchen = UIBuilderKit.EnsureButton(inner, "KitchenButton", KeyGoKitchen,
                new Vector2(-ButtonColumnX, ButtonRowY[0]), PrimaryButtonSize, PrimaryButtonFontSize,
                settings.kitchenButtonColor, rounded, settings, ref changed);
            UIBuilderKit.EnsureActive(kitchen.gameObject, false, ref changed);

            RectTransform row = UIBuilderKit.EnsureRectChild(inner, "LowStockRow", new Vector2(0f, LowStockY), LowStockRowSize,
                ref changed);
            TMP_Text text = UIBuilderKit.EnsureText(row, "Text", KeyLowStockMany, Vector2.zero, LowStockRowSize, LowStockFontSize,
                settings.earlyEndColor, TextAlignmentOptions.Center, ref changed);
            UIBuilderKit.EnsureActive(row.gameObject, false, ref changed);

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "kitchenButton", kitchen, ref changed);
            UIBuilderKit.EnsureReference(so, "lowStockRow", row.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "lowStockText", text.GetComponent<LocalizedText>(), ref changed);
            UIBuilderKit.EnsureReference(so, "card", card, ref changed);
            UIBuilderKit.EnsureReference(so, "cardInner", inner, ref changed);
            UIBuilderKit.EnsureFloat(so, "lowStockExtraHeight", LowStockExtraHeight, ref changed);
            UIBuilderKit.EnsureFloat(so, "screenMargin", ScreenMargin, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // ------------------------------------------------------------------ Pasta bilgisi ve dokunuş kilidi (yerinde)

        /// <summary>
        /// Var olan RoundEndPanel prefab'ını baştan kurmadan "n müşteri pasta bulamadı" satırını ve kartın dokunuş kilidini
        /// (CanvasGroup) ekler/eşitler. Mevcut nesneler değişmez; değişiklik yoksa prefab kaydedilmez.
        /// </summary>
        [MenuItem(EndInfoMenuPath)]
        private static void BuildEndInfoInPlace()
        {
            RoundEndSettings settings = UIBuilderKit.GetOrCreateSettings();
            UIBuilderKit.UpdatePrefabInPlace(PrefabPath, "RoundEndPanel", root => EnsureEndInfoParts(root, settings));
        }

        private static bool EnsureEndInfoParts(GameObject root, RoundEndSettings settings)
        {
            RoundEndPanel panel = root.GetComponent<RoundEndPanel>();
            Transform content = UIBuilderKit.FindChild(root.transform, "Content");
            Transform card = content != null ? UIBuilderKit.FindChild(content, "Card") : null;
            Transform inner = card != null ? UIBuilderKit.FindChild(card, "Inner") : null;
            if (panel == null || inner == null)
            {
                Debug.LogError("[RoundEndUIBuilder] RoundEndPanel / Content / Card / Inner bulunamadı; pasta bilgisi eklenmedi.", root);
                return false;
            }

            bool changed = false;
            RectTransform row = UIBuilderKit.EnsureRectChild(inner, "NoCakeRow", new Vector2(0f, EarlyEndY), EarlyEndSize, ref changed);

            // Metnin yeri çalışma anında RoundEndPanel'de değişir (iki satır birlikteyken); prefab'da ortadadır.
            TMP_Text text = UIBuilderKit.EnsureText(row, "Text", KeyNoCakeMany, Vector2.zero, EarlyEndSize, EarlyEndFontSize,
                settings.textColor, TextAlignmentOptions.Center, ref changed);
            UIBuilderKit.EnsureActive(row.gameObject, false, ref changed);
            CanvasGroup cardInput = UIBuilderKit.EnsureComponent<CanvasGroup>(card.gameObject, ref changed);

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "noCakeRow", row.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "noCakeText", text.GetComponent<LocalizedText>(), ref changed);
            UIBuilderKit.EnsureReference(so, "cardInput", cardInput, ref changed);
            UIBuilderKit.EnsureFloat(so, "stackedEarlyEndY", StackedEarlyEndY, ref changed);
            UIBuilderKit.EnsureFloat(so, "stackedNoCakeY", StackedNoCakeY, ref changed);
            UIBuilderKit.EnsureFloat(so, "stackedTitleShift", StackedTitleShift, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // ------------------------------------------------------------------ Rekor rozeti (yerinde)

        /// <summary>
        /// Var olan RoundEndPanel prefab'ını baştan kurmadan yalnızca rekor parçalarını ekler/eşitler ("Yeni rekor!" rozeti,
        /// "En iyi" satırı, referanslar). Mevcut nesneler ve bağlantıları değişmez; değişiklik yoksa prefab kaydedilmez.
        /// </summary>
        [MenuItem(RecordMenuPath)]
        private static void BuildRecordInPlace()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                EditorUtility.DisplayDialog("Round Sonu Rekor Rozeti",
                    "RoundEndPanel prefab'ı yok; önce 'Cutie Pie/UI/Round Sonu Panelini Kur' menüsünü çalıştırın.", "Tamam");
                return;
            }

            RoundEndSettings settings = UIBuilderKit.GetOrCreateSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();
            Sprite star = UIBuilderKit.GetOrCreateStarSprite();
            UIBuilderKit.UpdatePrefabInPlace(PrefabPath, "RoundEndPanel", root => EnsureRecordParts(root, settings, rounded, star));
        }

        // Content/Card/Inner altına rozeti ve "En iyi" satırını ekler (Inner'ın son çocukları: diğer her şeyin üstünde çizilir).
        // Renk ve font yalnızca ilk eklenişte verilir; yerleşim ve referanslar her seferinde eşitlenir.
        private static bool EnsureRecordParts(GameObject root, RoundEndSettings settings, Sprite rounded, Sprite star)
        {
            RoundEndPanel panel = root.GetComponent<RoundEndPanel>();
            Transform content = UIBuilderKit.FindChild(root.transform, "Content");
            var card = content != null ? UIBuilderKit.FindChild(content, "Card") as RectTransform : null;
            var inner = card != null ? UIBuilderKit.FindChild(card, "Inner") as RectTransform : null;
            if (panel == null || inner == null)
            {
                Debug.LogError("[RoundEndUIBuilder] RoundEndPanel / Content / Card / Inner bulunamadı; rekor rozeti eklenmedi.", root);
                return false;
            }

            bool changed = false;

            // Rozet kökünde görsel yok; ölçeği (zıplama/nabız) RoundEndPanel sürer, prefab'da 1'dir.
            RectTransform badge = UIBuilderKit.EnsureRectChild(inner, "RecordBadge", RecordSlotPosition, RecordBadgeSize, ref changed);
            EnsureRotation(badge, RecordBadgeAngle, ref changed);
            UIBuilderKit.EnsureScale(badge, Vector3.one, ref changed);

            Image glow = EnsureStretchedImage(badge, "Glow", -RecordGlowPadding, rounded, settings.recordGlowColor, ref changed);
            EnsureStretchedImage(badge, "Border", 0f, rounded, settings.recordBorderColor, ref changed);
            EnsureStretchedImage(badge, "Fill", RecordBorderWidth, rounded, settings.recordBadgeColor, ref changed);

            UIBuilderKit.EnsureText(badge, "Title", KeyNewRecord, RecordTitlePosition, RecordTitleSize, RecordTitleFontSize,
                settings.recordTitleColor, TextAlignmentOptions.Center, ref changed);
            TMP_Text detail = UIBuilderKit.EnsureText(badge, "Detail", KeyPreviousRecord, RecordDetailPosition, RecordDetailSize,
                RecordDetailFontSize, settings.recordDetailColor, TextAlignmentOptions.Center, ref changed);

            Image sparkleLeft = UIBuilderKit.EnsureIcon(badge, "SparkleLeft",
                new Vector2(-RecordSparkleOffset.x, RecordSparkleOffset.y), RecordSparkleSize, star, settings.recordBorderColor,
                ref changed);
            Image sparkleRight = UIBuilderKit.EnsureIcon(badge, "SparkleRight", RecordSparkleOffset, RecordSparkleSize, star,
                settings.recordBorderColor, ref changed);
            UIBuilderKit.EnsureActive(badge.gameObject, false, ref changed);

            RectTransform bestRow = UIBuilderKit.EnsureRectChild(inner, "BestScoreRow", RecordSlotPosition, BestScoreSize, ref changed);
            TMP_Text bestText = UIBuilderKit.EnsureText(bestRow, "Text", KeyBestScore, Vector2.zero, BestScoreSize, BestScoreFontSize,
                settings.bestScoreTextColor, TextAlignmentOptions.Center, ref changed, false);
            UIBuilderKit.EnsureActive(bestRow.gameObject, false, ref changed);

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "recordBadge", badge, ref changed);
            UIBuilderKit.EnsureReference(so, "recordDetailText", detail.GetComponent<LocalizedText>(), ref changed);
            UIBuilderKit.EnsureReference(so, "recordGlow", glow, ref changed);
            EnsureReferenceArray(so, "recordSparkles", new Object[] { sparkleLeft.rectTransform, sparkleRight.rectTransform },
                ref changed);
            UIBuilderKit.EnsureReference(so, "bestScoreRow", bestRow.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "bestScoreText", bestText.GetComponent<LocalizedText>(), ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        // Üst kutuya yayılan (inset < 0: dışarı taşan), tıklama almayan dilimli görsel.
        private static Image EnsureStretchedImage(Transform parent, string name, float inset, Sprite sprite, Color color,
            ref bool changed)
        {
            // EnsureStretchedChild inset'i 0'a çektiği için kullanılmaz (her çalıştırmada değişiklik sayılırdı).
            RectTransform tf = UIBuilderKit.EnsureChild(parent, name, () => UIBuilderKit.CreateStretched(parent, name), ref changed);
            UIBuilderKit.EnsureStretchedRect(tf, inset, ref changed);
            Image image = tf.GetComponent<Image>();
            if (image == null)
            {
                image = UIBuilderKit.AddSlicedImage(tf.gameObject, sprite, color);
                image.raycastTarget = false;
                changed = true;
            }

            return image;
        }

        private static void EnsureRotation(Transform tf, float angle, ref bool changed)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            if (Quaternion.Angle(tf.localRotation, rotation) > 0.01f)
            {
                tf.localRotation = rotation;
                changed = true;
            }
        }

        private static void EnsureReferenceArray(SerializedObject so, string property, Object[] values, ref bool changed)
        {
            SerializedProperty prop = so.FindProperty(property);
            if (prop == null || !prop.isArray)
            {
                Debug.LogError($"[RoundEndUIBuilder] {so.targetObject.GetType().Name}.{property} dizisi bulunamadı.", so.targetObject);
                return;
            }

            if (prop.arraySize != values.Length)
            {
                prop.arraySize = values.Length;
                changed = true;
            }

            for (int i = 0; i < values.Length; i++)
            {
                SerializedProperty element = prop.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue != values[i])
                {
                    element.objectReferenceValue = values[i];
                    changed = true;
                }
            }
        }

        // ------------------------------------------------------------------ Rekor önizleme (editör testi)
        // Oyun modunda, Salon açıkken panel sahte sonuçla açılır. RoundEnded yayınlanmaz: SaveSystem kaydetmez, ProgressService
        // rekoru değişmez, altın eklenmez; 2x reklam butonu gizlidir. Arkadaki round durmaz; en temizi round bittikten sonra denemek.

        [MenuItem(PreviewMenuRoot + "Skor ve yıldız rekoru")]
        private static void PreviewScoreRecord() => Preview(new RoundResult
        {
            goldEarned = 1250, tipsEarned = 180, highestCombo = 6, stars = 3, completed = true,
            hadPreviousRecord = true, previousBestScore = 840, previousBestStars = 2, isNewBestScore = true, isNewBestStars = true,
        });

        [MenuItem(PreviewMenuRoot + "Sadece yıldız rekoru")]
        private static void PreviewStarRecord() => Preview(new RoundResult
        {
            goldEarned = 900, tipsEarned = 120, highestCombo = 4, stars = 2, completed = true,
            hadPreviousRecord = true, previousBestScore = 1500, previousBestStars = 1, isNewBestStars = true,
        });

        [MenuItem(PreviewMenuRoot + "Erken bitti + skor rekoru")]
        private static void PreviewEarlyScoreRecord() => Preview(new RoundResult
        {
            goldEarned = 99999, tipsEarned = 12345, highestCombo = 12, stars = 1, misses = 3, completed = false,
            hadPreviousRecord = true, previousBestScore = 88888, previousBestStars = 3, isNewBestScore = true,
        });

        [MenuItem(PreviewMenuRoot + "Rekor yok (En iyi satırı)")]
        private static void PreviewNoRecord() => Preview(new RoundResult
        {
            goldEarned = 700, tipsEarned = 90, highestCombo = 3, stars = 2, completed = true,
            hadPreviousRecord = true, previousBestScore = 1500, previousBestStars = 3,
        });

        [MenuItem(PreviewMenuRoot + "İlk oyun (hiçbiri)")]
        private static void PreviewFirstPlay() => Preview(new RoundResult
        {
            goldEarned = 600, tipsEarned = 60, highestCombo = 2, stars = 1, completed = true,
        });

        [MenuItem(PreviewMenuRoot + "Skor ve yıldız rekoru", true)]
        [MenuItem(PreviewMenuRoot + "Sadece yıldız rekoru", true)]
        [MenuItem(PreviewMenuRoot + "Erken bitti + skor rekoru", true)]
        [MenuItem(PreviewMenuRoot + "Rekor yok (En iyi satırı)", true)]
        [MenuItem(PreviewMenuRoot + "İlk oyun (hiçbiri)", true)]
        private static bool CanPreview() => EditorApplication.isPlaying;

        private static void Preview(RoundResult fake)
        {
            RoundEndPanel panel = Object.FindObjectOfType<RoundEndPanel>();
            if (panel == null)
            {
                Debug.LogWarning("[RoundEndUIBuilder] Oyun modunda RoundEndPanel bulunamadı; Salon sahnesinde deneyin.");
                return;
            }

            panel.PreviewResult(fake);
        }

        private static StarRow CreateStars(Transform card, Sprite star, RoundEndSettings settings)
        {
            float width = StarSize * 3f + StarSpacing * 2f;
            RectTransform row = UIBuilderKit.CreateRect(card, "Stars", new Vector2(0f, StarsY), new Vector2(width, StarSize));
            StarRow starRow = row.gameObject.AddComponent<StarRow>();

            var images = new Object[3];
            for (int i = 0; i < images.Length; i++)
            {
                float x = (i - 1) * (StarSize + StarSpacing);
                images[i] = UIBuilderKit.CreateIcon(row, $"Star_{i + 1}", new Vector2(x, 0f), StarSize, star,
                    settings.starEmptyColor);
            }

            var so = new SerializedObject(starRow);
            SerializedProperty list = so.FindProperty("stars");
            list.arraySize = images.Length;
            for (int i = 0; i < images.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = images[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return starRow;
        }

        /// <summary>Solda etiket, sağda değer olan satır. valueKey verilirse değer de yerelleştirilir (ör. "{0} art arda").</summary>
        private static TMP_Text CreateStatRow(Transform card, string name, string labelKey, float y, Sprite rounded,
            RoundEndSettings settings, string valueKey)
        {
            RectTransform row = UIBuilderKit.CreateRect(card, name, new Vector2(0f, y), StatRowSize);
            UIBuilderKit.AddSlicedImage(row.gameObject, rounded, settings.statRowColor).raycastTarget = false;

            var textSize = new Vector2(StatRowSize.x * 0.5f - StatPaddingX, StatRowSize.y);
            float textX = StatRowSize.x * 0.25f - StatPaddingX * 0.5f;
            UIBuilderKit.CreateText(row, "Label", labelKey, new Vector2(-textX, 0f), textSize, StatFontSize, settings.textColor,
                TextAlignmentOptions.MidlineLeft);
            TMP_Text value = UIBuilderKit.CreateText(row, "Value", valueKey, new Vector2(textX, 0f), textSize, StatFontSize,
                settings.textColor, TextAlignmentOptions.MidlineRight);
            if (valueKey == null)
            {
                value.text = "0";
            }

            return value;
        }

        // ------------------------------------------------------------------ Sahne

        private static RoundEndPanel PlaceInScene(GameObject prefab)
        {
            RoundEndPanel panel = Object.FindObjectOfType<RoundEndPanel>(true);
            if (panel == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, EditorSceneManager.GetActiveScene());
                Undo.RegisterCreatedObjectUndo(instance, "Round Sonu Paneli");
                panel = instance.GetComponent<RoundEndPanel>();
            }

            // RoundManager sahnede olduğu için prefab'a değil, sahnedeki örneğe bağlanır.
            RoundManager roundManager = Object.FindObjectOfType<RoundManager>(true);
            if (roundManager == null)
            {
                Debug.LogWarning("[RoundEndUIBuilder] Sahnede RoundManager yok; önce 'Cutie Pie/Salon/7 - Round ve Kirli Masayı Kur' çalıştırın, sonra bu menüyü tekrar.");
            }

            var so = new SerializedObject(panel);
            so.FindProperty("roundManager").objectReferenceValue = roundManager;
            so.ApplyModifiedProperties();
            return panel;
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>(true) != null)
            {
                return;
            }

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Undo.RegisterCreatedObjectUndo(go, "EventSystem");
        }
    }
}
