using System;
using System.IO;
using CutiePie.Core.Localization;
using CutiePie.Core.Shop;
using CutiePie.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor
{
    /// <summary>
    /// Yalnızca editörde: Giriş (Shop) ekranını çizim paketine göre kurar / günceller ("Cutie Pie/Shop/Giriş Ekranını Kur").
    /// Konum, boyut, yazı boyutu ve renkler Art/Cizim/Giris/yerlesim.json'dan (1920x1080, sol üstten), json'da olmayanlar
    /// Data/Shop/ShopScreenStyle'dan okunur. Tekrar çalıştırılabilir: objeler adla bulunur, yoksa oluşturulur; aynı girdiyle
    /// ikinci çalıştırma sahnede fark üretmez.
    /// ShopScreen'in butonları, "Yakında" paneli, Geliştirmeler/Ayarlar butonları (kalıcı onClick) ve rozet (OvenReadyBadge)
    /// silinmez, yerinde düzenlenir; bağlantıları korunur.
    /// Geri tuşu için: ShopScreen'e sahnedeki UpgradesPanel / SettingsPanel bağlanır ve "Oyundan çıkmak istiyor musun?" penceresi
    /// (QuitDialog: tam ekran karartma + panel_krem panel + Evet/Hayır) kurulur; kapalı kaydedilir. Ölçüler ShopScreenStyle'dadır.
    /// Katmanlar: Sky (gökyüzü + bulutlar, ekranı kaplar) → Ground (kaldırım, üst çizgisi dükkânın tabanıyla hizalı, ekranı
    /// kaplar) → Content (DesignAreaFitter: dükkân, yazılar, butonlar, üst bar; her ekranda bütünüyle görünür).
    /// Üst bar (Content/TopBar) SafeArea (Left | Right) taşır: çalışma anında güvenli alanın sol ve sağ kenarına açılır
    /// (20:9'da tasarım alanından taşar, çentikte içeri çekilir). Oyun adı sol üst köşeye, altın / Geliştirmeler / Ayarlar
    /// sağ üst köşeye bağlıdır; 16:9'da (çentiksiz) konumlar json'dakiyle aynıdır.
    /// Buton yazılarının dikey hizası ShopScreenStyle.buttonLabelVerticalAlignment'tan gelir; rozet yazısının alt boşluğu
    /// (OvenReadyBadgeSettings.labelBottomPadding) rozet çiziminin gölge payından hesaplanır.
    /// </summary>
    public static class ShopSceneBuilder
    {
        private const string MenuPath = "Cutie Pie/Shop/Giriş Ekranını Kur";
        private const string ScenePath = "Assets/_Project/Scenes/Shop.unity";
        private const string StylePath = "Assets/_Project/Data/Shop/ShopScreenStyle.asset";
        private const int UiLayer = 5;

        // yerlesim.json'daki öğe adları ve anahtarları (dosyanın kendi kimlikleri).
        private const string SkyFile = "katmanlar/01_gokyuzu.png";
        private const string SidewalkFile = "katmanlar/02_kaldirim.png";
        private const string ShopfrontFile = "katmanlar/03_dukkan.png";
        private const string SignKey = "shop.sign";
        private const string DoorKey = "shop.door_open";
        private const string BadgeKey = "shop.kitchen_ready";
        private const string TitleName = "Oyun adı (sol üst)";
        private const string GoldName = "Altın";
        private const string ScoreName = "Pastane puanı";
        private const string UpgradesName = "Geliştirmeler butonu";
        private const string SettingsName = "Ayarlar butonu";
        private const string ShowcaseName = "Vitrin · Yakında (kilitli)";
        private const string CashierName = "Dükkânı aç";
        private const string KitchenName = "Mutfak";

        // Oyuncuya görünen yazıların anahtarları (tr/en.altyapi.json).
        private const string TitleTextKey = "shop.title";
        private const string ShowcaseTextKey = "shop.showcase_locked";
        private const string CashierTextKey = "shop.open_shop";
        private const string KitchenTextKey = "shop.kitchen";
        private const string QuitQuestionKey = "shop.quit.question";
        private const string QuitYesKey = "shop.quit.yes";
        private const string QuitNoKey = "shop.quit.no";
        private const string QuitDialogName = "QuitDialog";

        // Eski yer tutucu sahne parçaları.
        private static readonly string[] Placeholders = { "Background", "Floor", "ShowcaseArea", "CashierArea", "KitchenArea" };

        // ------------------------------------------------------------------ yerlesim.json

        [Serializable]
        private class Layout
        {
            public float[] referans;
            public Box[] katmanlar;
            public Box[] bulutlar;
            public Box[] metin_alanlari;
            public Box[] ui_yerlesim;
        }

        [Serializable]
        private class Box
        {
            public string ad;
            public string dosya;
            public string anahtar;
            public string arkaplan;
            public string ikon;
            public string renk;
            public float x;
            public float y;
            public float w;
            public float h;
            public float boyut;
        }

        // ------------------------------------------------------------------ Giriş

        [MenuItem(MenuPath)]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
        }

        /// <summary>Shop.unity'yi açar, kurar ve kaydeder (batchmode: -executeMethod CutiePie.Core.Editor.ShopSceneBuilder.Build).</summary>
        public static void Build()
        {
            var style = AssetDatabase.LoadAssetAtPath<ShopScreenStyle>(StylePath);
            if (style == null || style.layout == null || style.font == null)
            {
                throw new InvalidOperationException($"[ShopSceneBuilder] {StylePath} yok ya da layout/font atanmamış.");
            }

            Layout layout = JsonUtility.FromJson<Layout>(style.layout.text);
            string artFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(style.layout))?.Replace('\\', '/');
            var ctx = new Context(style, layout, artFolder);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var screen = Object.FindObjectOfType<ShopScreen>(true);
            if (screen == null)
            {
                throw new InvalidOperationException("[ShopSceneBuilder] Shop.unity'de ShopScreen yok.");
            }

            BuildCanvas(ctx, screen);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[ShopSceneBuilder] Shop.unity kuruldu.");
        }

        private sealed class Context
        {
            public readonly ShopScreenStyle Style;
            public readonly Layout Layout;
            public readonly string ArtFolder;
            public readonly Vector2 DesignSize;

            public Context(ShopScreenStyle style, Layout layout, string artFolder)
            {
                Style = style;
                Layout = layout;
                ArtFolder = artFolder;
                DesignSize = new Vector2(layout.referans[0], layout.referans[1]);
            }

            public Sprite Sprite(string file)
            {
                string path = $"{ArtFolder}/{file}";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                {
                    throw new InvalidOperationException($"[ShopSceneBuilder] '{path}' bulunamadı.");
                }

                return sprite;
            }

            public Box Layer(string file) => Find(Layout.katmanlar, b => b.dosya == file, file);
            public Box Text(string key) => Find(Layout.metin_alanlari, b => b.anahtar == key, key);
            public Box Ui(string name) => Find(Layout.ui_yerlesim, b => b.ad == name, name);

            private static Box Find(Box[] boxes, Predicate<Box> match, string what) =>
                (boxes != null ? Array.Find(boxes, match) : null) ??
                throw new InvalidOperationException($"[ShopSceneBuilder] yerlesim.json'da '{what}' yok.");
        }

        // ------------------------------------------------------------------ Kurulum

        private static void BuildCanvas(Context ctx, ShopScreen screen)
        {
            Transform canvas = screen.transform;
            var serializedScreen = new SerializedObject(screen);
            var showcase = (Button)serializedScreen.FindProperty("showcaseButton").objectReferenceValue;
            var cashier = (Button)serializedScreen.FindProperty("cashierButton").objectReferenceValue;
            var kitchen = (Button)serializedScreen.FindProperty("kitchenButton").objectReferenceValue;
            var comingSoon = (GameObject)serializedScreen.FindProperty("comingSoonPanel").objectReferenceValue;
            Button upgrades = FindButton(canvas, "UpgradesButton");
            Button settings = FindButton(canvas, "SettingsButton");
            var badge = canvas.GetComponentInChildren<OvenReadyBadge>(true);
            if (showcase == null || cashier == null || kitchen == null || comingSoon == null || badge == null)
            {
                throw new InvalidOperationException("[ShopSceneBuilder] ShopScreen bağlantıları ya da OvenReadyBadge eksik.");
            }

            foreach (string name in Placeholders)
            {
                Transform old = canvas.Find(name);
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }
            }

            RemoveCurrencyDisplayPrefab();

            BuildSky(ctx, canvas);
            BuildGround(ctx, canvas);
            RectTransform content = BuildContent(ctx, canvas);

            Box shopfront = ctx.Layer(ShopfrontFile);
            Image front = EnsureChild(content, "Shopfront").GetOrAdd<Image>();
            SetSimple(front, ctx.Sprite(shopfront.dosya), false);
            Place(front.rectTransform, shopfront);

            BuildLabel(ctx, content, "SignLabel", ctx.Text(SignKey), SignKey, TextAlignmentOptions.Center);
            BuildLabel(ctx, content, "DoorLabel", ctx.Text(DoorKey), DoorKey, TextAlignmentOptions.Center);
            BuildBadge(ctx, content, badge);

            RectTransform topBar = Stretch(EnsureChild(content, "TopBar"));
            BuildLabel(ctx, topBar, "TitleLabel", ctx.Ui(TitleName), TitleTextKey, TextAlignmentOptions.Left);
            BuildGold(ctx, topBar);
            BuildRoundButton(ctx, topBar, upgrades, ctx.Ui(UpgradesName));
            BuildRoundButton(ctx, topBar, settings, ctx.Ui(SettingsName));
            BuildTopBarSafeArea(ctx, topBar, upgrades, settings);

            BuildShowcaseButton(ctx, content, showcase, ctx.Ui(ShowcaseName));
            BuildTextButton(ctx, content, cashier, ctx.Ui(CashierName), CashierTextKey);
            BuildTextButton(ctx, content, kitchen, ctx.Ui(KitchenName), KitchenTextKey);
            BuildComingSoon(ctx, content, comingSoon);
            BuildQuitDialog(ctx, canvas, serializedScreen);
            BindBackPanels(serializedScreen);

            // Arkadan öne sıra.
            string[] order =
            {
                "Shopfront", "SignLabel", "DoorLabel", badge.name, "TopBar", showcase.name, cashier.name, kitchen.name,
                comingSoon.name
            };
            for (int i = 0; i < order.Length; i++)
            {
                content.Find(order[i]).SetSiblingIndex(i);
            }

            canvas.Find("Sky").SetSiblingIndex(0);
            canvas.Find("Ground").SetSiblingIndex(1);
            content.SetSiblingIndex(2);
            canvas.Find(QuitDialogName).SetAsLastSibling();
        }

        // ---- Üst bar güvenli alana yaslanır: oyun adı sol kenara, altın ve yuvarlak butonlar sağ kenara bağlanır.
        private static void BuildTopBarSafeArea(Context ctx, RectTransform topBar, Button upgrades, Button settings)
        {
            var safeArea = topBar.gameObject.GetOrAdd<SafeArea>();
            var so = new SerializedObject(safeArea);
            so.FindProperty("edges").intValue = (int)SafeAreaEdges.Horizontal;
            so.ApplyModifiedPropertiesWithoutUndo();

            AnchorRight(ctx, (RectTransform)topBar.Find("Gold"));
            AnchorRight(ctx, (RectTransform)upgrades.transform);
            AnchorRight(ctx, (RectTransform)settings.transform);
        }

        // Place ile sol üste bağlı kutuyu, tasarım alanında aynı yerde kalacak şekilde sağ üst köşeye bağlar.
        private static void AnchorRight(Context ctx, RectTransform rt)
        {
            Vector2 position = rt.anchoredPosition;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(position.x - ctx.DesignSize.x, position.y);
        }

        // ---- Geri tuşu: sahnedeki Geliştirmeler ve Ayarlar panelleri (prefab örnekleri) ShopScreen'e bağlanır.
        private static void BindBackPanels(SerializedObject serializedScreen)
        {
            var upgradesPanel = Object.FindObjectOfType<UpgradesPanel>(true);
            var settingsPanel = Object.FindObjectOfType<SettingsPanel>(true);
            if (upgradesPanel == null || settingsPanel == null)
            {
                throw new InvalidOperationException("[ShopSceneBuilder] Shop.unity'de UpgradesPanel ya da SettingsPanel yok.");
            }

            serializedScreen.Update();
            serializedScreen.FindProperty("upgradesPanel").objectReferenceValue = upgradesPanel;
            serializedScreen.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
            serializedScreen.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- "Oyundan çıkmak istiyor musun?": tam ekran karartma (tıklamayı keser) → tasarım alanı → panel (soru + Evet/Hayır).
        private static void BuildQuitDialog(Context ctx, Transform canvas, SerializedObject serializedScreen)
        {
            ShopScreenStyle style = ctx.Style;
            GameObject dialog = EnsureChild(canvas, QuitDialogName);
            Stretch(dialog);
            Image backdrop = dialog.GetOrAdd<Image>();
            backdrop.sprite = null;
            backdrop.type = Image.Type.Simple;
            backdrop.color = style.quitBackdropColor;
            backdrop.raycastTarget = true;

            RectTransform area = Stretch(EnsureChild(dialog.transform, "Area"));
            var fitter = area.gameObject.GetOrAdd<DesignAreaFitter>();
            var fitterSo = new SerializedObject(fitter);
            fitterSo.FindProperty("designSize").vector2Value = ctx.DesignSize;
            fitterSo.ApplyModifiedPropertiesWithoutUndo();

            Vector2 size = style.quitPanelSize;
            Image panel = EnsureChild(area, "Panel").GetOrAdd<Image>();
            SetSliced(ctx, panel, ctx.Sprite(style.quitPanelBackground), size);
            panel.raycastTarget = true;
            Place(panel.rectTransform, new Box
            {
                x = style.quitPanelCenter.x - size.x * 0.5f,
                y = style.quitPanelCenter.y - size.y * 0.5f,
                w = size.x,
                h = size.y
            });

            float pad = style.quitPanelPadding;
            Vector2 buttonSize = style.quitButtonSize;
            BuildLabel(ctx, panel.transform, "Question", new Box
            {
                x = pad,
                y = pad,
                w = size.x - pad * 2f,
                h = Mathf.Max(1f, size.y - pad * 3f - buttonSize.y),
                boyut = style.quitFontSize,
                renk = Html(style.quitTextColor)
            }, QuitQuestionKey, TextAlignmentOptions.Center);

            float rowWidth = buttonSize.x * 2f + style.quitButtonSpacing;
            float rowX = (size.x - rowWidth) * 0.5f;
            float rowY = size.y - pad - buttonSize.y;
            Button yes = EnsureChild(panel.transform, "YesButton").GetOrAdd<Image>().gameObject.GetOrAdd<Button>();
            Button no = EnsureChild(panel.transform, "NoButton").GetOrAdd<Image>().gameObject.GetOrAdd<Button>();
            BuildTextButton(ctx, (RectTransform)panel.transform, yes, new Box
            {
                x = rowX, y = rowY, w = buttonSize.x, h = buttonSize.y, arkaplan = style.quitYesBackground,
                boyut = style.quitButtonFontSize, renk = Html(style.quitYesTextColor)
            }, QuitYesKey);
            BuildTextButton(ctx, (RectTransform)panel.transform, no, new Box
            {
                x = rowX + buttonSize.x + style.quitButtonSpacing, y = rowY, w = buttonSize.x, h = buttonSize.y,
                arkaplan = style.quitNoBackground, boyut = style.quitButtonFontSize, renk = Html(style.quitNoTextColor)
            }, QuitNoKey);

            serializedScreen.Update();
            serializedScreen.FindProperty("quitDialog").objectReferenceValue = dialog;
            serializedScreen.FindProperty("quitYesButton").objectReferenceValue = yes;
            serializedScreen.FindProperty("quitNoButton").objectReferenceValue = no;
            serializedScreen.ApplyModifiedPropertiesWithoutUndo();
            dialog.SetActive(false);
        }

        private static string Html(Color color) => "#" + ColorUtility.ToHtmlStringRGBA(color);

        private static Button FindButton(Transform canvas, string name)
        {
            Transform found = canvas.Find(name) ?? canvas.Find($"Content/TopBar/{name}");
            Button button = found != null ? found.GetComponent<Button>() : null;
            if (button == null)
            {
                throw new InvalidOperationException($"[ShopSceneBuilder] '{name}' bulunamadı.");
            }

            return button;
        }

        // Altın Shop'ta ShopCanvas'ın içinde kurulur (Gold); paylaşılan CurrencyDisplay prefab'ı (Salon da kullanır) değişmez.
        private static void RemoveCurrencyDisplayPrefab()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.GetComponent<CurrencyDisplay>() != null && PrefabUtility.IsAnyPrefabInstanceRoot(root))
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        // ---- Gökyüzü ve bulutlar: ekranı kaplar (oran korunur).
        private static void BuildSky(Context ctx, Transform canvas)
        {
            GameObject sky = EnsureChild(canvas, "Sky");
            ConfigureCover(sky, ctx.DesignSize, Vector2.zero);
            SetSimple(sky.GetOrAdd<Image>(), ctx.Sprite(SkyFile), false);

            RectTransform clouds = Stretch(EnsureChild(sky.transform, "Clouds"));
            for (int i = 0; i < ctx.Layout.bulutlar.Length; i++)
            {
                Box box = ctx.Layout.bulutlar[i];
                Image cloud = EnsureChild(clouds, $"Cloud_{i + 1}").GetOrAdd<Image>();
                SetSimple(cloud, ctx.Sprite(box.dosya), true);
                Place(cloud.rectTransform, box);
            }
        }

        // ---- Kaldırım: üst çizgisi tasarım alanıyla (dükkânın tabanı) hizalı kalarak ekranı kaplar; oran bozulmaz.
        private static void BuildGround(Context ctx, Transform canvas)
        {
            Box sidewalk = ctx.Layer(SidewalkFile);
            GameObject ground = EnsureChild(canvas, "Ground");
            var focus = new Vector2(0f, ctx.DesignSize.y * 0.5f - sidewalk.y);
            ConfigureCover(ground, ctx.DesignSize, focus);

            Image image = EnsureChild(ground.transform, "Sidewalk").GetOrAdd<Image>();
            SetSimple(image, ctx.Sprite(sidewalk.dosya), false);
            Place(image.rectTransform, sidewalk);
        }

        private static RectTransform BuildContent(Context ctx, Transform canvas)
        {
            GameObject content = EnsureChild(canvas, "Content");
            var fitter = content.GetOrAdd<DesignAreaFitter>();
            var so = new SerializedObject(fitter);
            so.FindProperty("designSize").vector2Value = ctx.DesignSize;
            so.ApplyModifiedPropertiesWithoutUndo();
            return (RectTransform)content.transform;
        }

        private static void ConfigureCover(GameObject go, Vector2 designSize, Vector2 focus)
        {
            var fitter = go.GetOrAdd<BackgroundCoverFitter>();
            var so = new SerializedObject(fitter);
            so.FindProperty("designSize").vector2Value = designSize;
            so.FindProperty("focus").vector2Value = focus;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- "N pasta hazır": mutfak penceresinin üstünde, kutunun ortasında (OvenReadyBadgeSettings.horizontalAnchor).
        private static void BuildBadge(Context ctx, RectTransform content, OvenReadyBadge badge)
        {
            Box box = ctx.Text(BadgeKey);
            badge.transform.SetParent(content, false);
            Place((RectTransform)badge.transform, box);

            var so = new SerializedObject(badge);
            var border = (Image)so.FindProperty("borderImage").objectReferenceValue;
            var settings = (OvenReadyBadgeSettings)so.FindProperty("settings").objectReferenceValue;
            border.sprite = ctx.Sprite(box.arkaplan);
            border.type = Image.Type.Sliced;
            EditorUtility.SetDirty(border);

            // Rozet çiziminin kendi zemini ve kenarı var: iç zemin görünmez, kenar beyaz (çizim boyanmaz).
            settings.backgroundColor = Color.clear;
            settings.borderColor = Color.white;
            settings.borderWidth = 0f;
            settings.height = box.h;
            settings.horizontalPadding = box.h * 0.5f; // yuvarlak uçların yarıçapı kadar
            settings.labelBottomPadding = CountBadge.FaceShadowHeight(border.sprite.border, box.h); // yazı yüzde ortalı
            settings.fontSize = box.boyut;
            settings.textColor = ParseColor(box.renk);
            settings.font = ctx.Style.font;
            settings.bold = ctx.Style.bold;
            settings.horizontalAnchor = 0.5f;
            settings.insetFromButtonRight = 0f;
            settings.offsetFromButtonTop = -box.h * 0.5f;
            EditorUtility.SetDirty(settings);
        }

        // ---- Altın (paylaşılan prefab yerine Shop'a özel): panel + ikon + sayı.
        private static void BuildGold(Context ctx, RectTransform topBar)
        {
            Box box = ctx.Ui(GoldName);

            // Faz 1–2: Pastane puanı yok; altın puanın yerinin sağına yaslanır ve butonlara bitişik durur.
            // Faz 3'te Pastane puanı gelince altın json konumuna (box.x) döner, puan kendi kutusuna yerleşir.
            Box score = ctx.Ui(ScoreName);
            var rect = new Box { x = score.x + score.w - box.w, y = box.y, w = box.w, h = box.h };

            GameObject gold = EnsureChild(topBar, "Gold");
            Image panel = gold.GetOrAdd<Image>();
            Sprite background = ctx.Sprite(box.arkaplan);
            SetSliced(ctx, panel, background, new Vector2(rect.w, rect.h));
            panel.raycastTarget = false;
            Place(panel.rectTransform, rect);

            var group = gold.GetOrAdd<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(ctx.Style.goldPadding);
            group.padding = new RectOffset(padding, padding, 0, Mathf.RoundToInt(ShadowHeight(ctx, panel)));
            group.spacing = ctx.Style.goldSpacing;
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;

            Image icon = EnsureChild(gold.transform, "Icon").GetOrAdd<Image>();
            SetSimple(icon, ctx.Sprite(box.ikon), true);
            SetPreferredSize(icon.gameObject, NativeSize(ctx, icon.sprite));

            TextMeshProUGUI amount = EnsureChild(gold.transform, "Amount").GetOrAdd<TextMeshProUGUI>();
            StyleText(ctx, amount, ctx.Style.goldFontSize, ctx.Style.goldTextColor, TextAlignmentOptions.Left, false);
            amount.text = "0";

            var display = gold.GetOrAdd<CurrencyDisplay>();
            var so = new SerializedObject(display);
            so.FindProperty("amountLabel").objectReferenceValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Yuvarlak üst bar butonu: daire çizimi + ortada ikon (yazısız). Kalıcı onClick korunur.
        private static void BuildRoundButton(Context ctx, RectTransform topBar, Button button, Box box)
        {
            button.transform.SetParent(topBar, false);
            Transform oldLabel = button.transform.Find("Label");
            if (oldLabel != null)
            {
                Object.DestroyImmediate(oldLabel.gameObject);
            }

            var image = button.GetComponent<Image>();
            SetSimple(image, ctx.Sprite(box.arkaplan), true);
            image.raycastTarget = true;
            Place(image.rectTransform, box);

            // Daire çiziminin altındaki gölge payı: ikon dairenin yüzünün ortasına oturur.
            Rect spriteRect = image.sprite.rect;
            float drawScale = Mathf.Min(box.w / spriteRect.width, box.h / spriteRect.height);
            float shadow = (spriteRect.height - spriteRect.width) * drawScale;

            Image icon = EnsureChild(button.transform, "Icon").GetOrAdd<Image>();
            SetSimple(icon, ctx.Sprite(box.ikon), true);
            var rt = icon.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, shadow * 0.5f);
            rt.sizeDelta = NativeSize(ctx, icon.sprite);
        }

        // ---- 9-slice buton + yazı (yazı çizimin gölgesinin üstündeki yüzde, ShopScreenStyle'daki dikey hizayla ortalanır).
        private static void BuildTextButton(Context ctx, RectTransform content, Button button, Box box, string key)
        {
            button.transform.SetParent(content, false);
            Image image = PrepareSlicedButton(ctx, button, box);
            TextMeshProUGUI label = EnsureChild(button.transform, "Label").GetOrAdd<TextMeshProUGUI>();
            FitToFace(ctx, label.rectTransform, image, ctx.Style.buttonFaceTopInset);
            StyleText(ctx, label, box.boyut, ParseColor(box.renk), ButtonAlignment(ctx, HorizontalAlignmentOptions.Center), true);
            SetKey(label, key);
        }

        // ---- Vitrin (kilitli görünüm): kilit ikonu + yazı ortada yan yana. ShowcaseButton "Yakında" mesajını göstermeye devam eder.
        private static void BuildShowcaseButton(Context ctx, RectTransform content, Button button, Box box)
        {
            button.transform.SetParent(content, false);
            Image image = PrepareSlicedButton(ctx, button, box);

            RectTransform row = EnsureChild(button.transform, "Row").GetComponent<RectTransform>();
            FitToFace(ctx, row, image, ctx.Style.buttonFaceTopInset);
            var group = row.gameObject.GetOrAdd<HorizontalLayoutGroup>();
            group.padding = new RectOffset();
            group.spacing = ctx.Style.iconLabelSpacing;
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;

            Image icon = EnsureChild(row, "Icon").GetOrAdd<Image>();
            SetSimple(icon, ctx.Sprite(box.ikon), true);
            SetPreferredSize(icon.gameObject, NativeSize(ctx, icon.sprite));

            // Eski Label (LocalizedText'iyle) Row'a taşınır.
            Transform labelTransform = button.transform.Find("Label") ?? row.Find("Label");
            GameObject labelObject = labelTransform != null ? labelTransform.gameObject : EnsureChild(row, "Label");
            labelObject.transform.SetParent(row, false);
            labelObject.transform.SetSiblingIndex(1);
            TextMeshProUGUI label = labelObject.GetOrAdd<TextMeshProUGUI>();
            StyleText(ctx, label, box.boyut, ParseColor(box.renk), ButtonAlignment(ctx, HorizontalAlignmentOptions.Left), false);
            SetKey(label, ShowcaseTextKey);
        }

        private static Image PrepareSlicedButton(Context ctx, Button button, Box box)
        {
            var image = button.GetComponent<Image>();
            SetSliced(ctx, image, ctx.Sprite(box.arkaplan), new Vector2(box.w, box.h));
            image.raycastTarget = true;
            Place(image.rectTransform, box);
            return image;
        }

        // Buton yazısı: yatay hiza + ShopScreenStyle'daki dikey hiza (Capline: büyük harf yüksekliği yüzde ortalanır).
        private static TextAlignmentOptions ButtonAlignment(Context ctx, HorizontalAlignmentOptions horizontal) =>
            (TextAlignmentOptions)((int)horizontal | (int)ctx.Style.buttonLabelVerticalAlignment);

        private static void BuildComingSoon(Context ctx, RectTransform content, GameObject panelObject)
        {
            ShopScreenStyle style = ctx.Style;
            panelObject.transform.SetParent(content, false);
            Image panel = panelObject.GetOrAdd<Image>();
            SetSliced(ctx, panel, ctx.Sprite(style.comingSoonBackground), style.comingSoonSize);
            var rect = new Box
            {
                x = style.comingSoonCenter.x - style.comingSoonSize.x * 0.5f,
                y = style.comingSoonCenter.y - style.comingSoonSize.y * 0.5f,
                w = style.comingSoonSize.x,
                h = style.comingSoonSize.y
            };
            Place(panel.rectTransform, rect);

            TextMeshProUGUI label = EnsureChild(panelObject.transform, "Label").GetOrAdd<TextMeshProUGUI>();
            FitToFace(ctx, label.rectTransform, panel);
            StyleText(ctx, label, style.comingSoonFontSize, style.comingSoonTextColor, TextAlignmentOptions.Center, true);
        }

        private static void BuildLabel(Context ctx, Transform parent, string name, Box box, string key, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = EnsureChild(parent, name).GetOrAdd<TextMeshProUGUI>();
            Place(label.rectTransform, box);
            StyleText(ctx, label, box.boyut, ParseColor(box.renk), align, true);
            SetKey(label, key);
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static GameObject EnsureChild(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null)
            {
                return found.gameObject;
            }

            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            go.transform.SetParent(parent, false);
            return go;
        }

        private static T GetOrAdd<T>(this GameObject go) where T : Component =>
            go.GetComponent<T>() != null ? go.GetComponent<T>() : go.AddComponent<T>();

        // json kutusu (sol üstten, y aşağı) → üst kutunun sol üst köşesine bağlı RectTransform.
        private static void Place(RectTransform rt, Box box)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(box.x, -box.y);
            rt.sizeDelta = new Vector2(box.w, box.h);
            rt.localScale = Vector3.one;
        }

        private static RectTransform Stretch(GameObject go)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static void SetSimple(Image image, Sprite sprite, bool preserveAspect)
        {
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = preserveAspect;
            image.color = Color.white;
            image.raycastTarget = false;
        }

        // ui/ kitindeki 9-slice çizim: kutu kenarların toplamından küçükse çarpan büyütülür (köşeler orantılı küçülür).
        private static void SetSliced(Context ctx, Image image, Sprite sprite, Vector2 size)
        {
            Vector4 border = sprite.border;
            float multiplier = Mathf.Max(ctx.Style.artPixelsPerUnitMultiplier,
                (border.x + border.z) / Mathf.Max(size.x, 1f), (border.y + border.w) / Mathf.Max(size.y, 1f));
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = multiplier;
            image.preserveAspect = false;
            image.color = Color.white;
        }

        // Çizimin altındaki gölge payı (alt kenar − üst kenar), tasarım birimi.
        private static float ShadowHeight(Context ctx, Image image)
        {
            Vector4 border = image.sprite.border; // x: sol, y: alt, z: sağ, w: üst
            return Mathf.Max(0f, border.y - border.w) / image.pixelsPerUnitMultiplier;
        }

        // Yazı/satır, 9-slice çizimin yüzüne (yuvarlak kenarlar ve alttaki gölge hariç) yayılır. topInset: çizimin üst kenarındaki
        // dış çizgi + saydam pay (butonlarda ShopScreenStyle.buttonFaceTopInset); yazı açık renkli yüzün ortasına oturur.
        private static void FitToFace(Context ctx, RectTransform rt, Image image, float topInset = 0f)
        {
            Vector4 border = image.sprite.border;
            float side = border.x / image.pixelsPerUnitMultiplier;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(side, ShadowHeight(ctx, image));
            rt.offsetMax = new Vector2(-side, -topInset);
            rt.localScale = Vector3.one;
        }

        private static Vector2 NativeSize(Context ctx, Sprite sprite) => sprite.rect.size / ctx.Style.artPixelsPerUnitMultiplier;

        private static void SetPreferredSize(GameObject go, Vector2 size)
        {
            var element = go.GetOrAdd<LayoutElement>();
            element.minWidth = element.preferredWidth = size.x;
            element.minHeight = element.preferredHeight = size.y;
        }

        private static void StyleText(Context ctx, TextMeshProUGUI text, float size, Color color, TextAlignmentOptions align,
            bool autoSize)
        {
            text.font = ctx.Style.font;
            text.fontStyle = ctx.Style.bold ? FontStyles.Bold : FontStyles.Normal;
            text.characterSpacing = ctx.Style.characterSpacing;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.enableAutoSizing = autoSize;
            text.fontSize = size;
            text.fontSizeMax = size;
            text.fontSizeMin = size * ctx.Style.autoSizeMinRatio;
        }

        private static void SetKey(TMP_Text text, string key)
        {
            var localized = text.gameObject.GetOrAdd<LocalizedText>();
            var so = new SerializedObject(localized);
            so.FindProperty("key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            text.text = string.Empty;
        }

        private static Color ParseColor(string html) =>
            ColorUtility.TryParseHtmlString(html, out Color color)
                ? color
                : throw new InvalidOperationException($"[ShopSceneBuilder] Geçersiz renk: '{html}'.");
    }
}
