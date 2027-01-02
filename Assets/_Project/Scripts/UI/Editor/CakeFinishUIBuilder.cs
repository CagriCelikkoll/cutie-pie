using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: G25 Süsle / Dilimle ekranını kurar / günceller ("Cutie Pie/UI/Süsle-Dilimle Oluştur").
    /// - Data/Tezgah/CakeFinishSettings.asset (yoksa oluşturulur; varsa dokunulmaz).
    /// - Data/Tezgah/Steps_*.asset: yalnızca boş olan cakeBase alanı Data/Kitchen/Parts/CakePart_base_&lt;tarif&gt;.asset ile doldurulur
    ///   (Core verisi yalnızca okunur). Dolu alanlara dokunulmaz.
    /// - Prefabs/UI/Kitchen/CakeFinishPanel.prefab: kendi Canvas'ı olan ekran. Tezgâhla aynı görünüm (CounterUIBuilder'ın
    ///   üst bar, adım çubuğu, aşçı, tezgâh, balon, ipucu çubuğu ve onay kutusu kurulumları). Content'te arkadan öne:
    ///   üst bar → adım çubuğu → aşçı → tezgâh → balon → kek (CakeView iç içe prefab) → Süsle grubu (krema ve süs
    ///   seçenekleri, "Tarifte:" kartı, Tamam) → Dilimle grubu (4 kesik çizgi, dolap hedefi) → özet → ipucu çubuğu
    ///   → uçan dilim katmanı → onay kutusu.
    /// Prefab silinip yeniden yaratılmaz (UIBuilderKit.UpdatePrefabInPlace): fileID'ler korunur; değişiklik yoksa kaydedilmez
    /// ("zaten güncel"). Var olan Image'ların sprite'ına ve rengine dokunulmaz.
    /// G28 (Süsle ekranı, yandan görünüm): önce CakeView.prefab (CakeViewUIBuilder) ve Data/Tezgah/DecorateArtSettings.asset
    /// yerinde güncellenir. Arka plan Susle/arkaplan_susle'dir (builder'ın eski tezgâh çizimi takılıysa değiştirilir).
    /// Süsle grubu iki sütundur: solda aşçı + balon, iki alet, Kremalar, Geri al / Temizle; sağda Tarifte kartı, Süsler, Tamam
    /// (kontroller DecorateUIBuilder.EnsureDecorator). Ortada stand üstünde pasta. G25'ten kalan nesneler silinmez.
    /// Buradaki sayılar yalnızca yerleşimdir (1920x1080 tasarım alanı, merkez 0,0); renkler CounterSettings / CakeFinishSettings'ten.
    /// </summary>
    public static class CakeFinishUIBuilder
    {
        private const string MenuPath = "Cutie Pie/UI/Süsle-Dilimle Oluştur";
        private const string PanelPrefabPath = UIBuilderKit.KitchenPrefabFolder + "/CakeFinishPanel.prefab";
        private const string SettingsPath = "Assets/_Project/Data/Tezgah/CakeFinishSettings.asset";
        private const string BasePartFolder = "Assets/_Project/Data/Kitchen/Parts";
        private const string KnifeSpritePath = UIBuilderShapes.PlaceholderFolder + "/Knife.png";
        private const string SolidSpritePath = UIBuilderShapes.PlaceholderFolder + "/Solid.png";
        private const string RecipeIdPrefix = "cake_";

        // Tezgâhın yerine açılır; aynı sıralama.
        public const int CanvasSortingOrder = CounterUIBuilder.CanvasSortingOrder;

        private static readonly string[] ContentChildren =
        {
            "TopBar", "StepTracker", "Chef", "Counter", "Bubble", "Cake", "Decorate", "Slice", "Summary", "HintBar", "FlyLayer",
            StepCelebrationUIBuilder.LayerName, "LeaveDialog"
        };

        // ---- Pasta (G28, yandan): stand ortada; tuval 1520x1384 × 0,4 (tasarımdaki stand genişliği).
        private static readonly Vector2 CakePosition = new Vector2(0f, -130f);
        private static readonly Vector2 CakeSize = new Vector2(608f, 554f);

        // ---- Dilimle adımı: çizgiler pastanın üst yüzünde (oyun üst elipse izdüşürür). Yalnızca CakeView'da TopMarks yoksa
        // çizgiler eski yerinde, bu boyda kalır.
        private const float LegacyLinesSize = 420f;

        // ---- Sütunlar: sol x -920..-384, sağ x 384..920; ikisi de y 288'de başlar, -423'te biter.
        private const float LeftColumnX = -652f;
        private const float RightColumnX = 652f;
        private const float ColumnWidth = 536f;
        private const float ColumnGap = 18f;
        private const float HalfButtonWidth = (ColumnWidth - ColumnGap) * 0.5f;
        private const float HalfButtonOffset = (HalfButtonWidth + ColumnGap) * 0.5f;

        // Aşçı (küçük, sol üst) ve balon; balonun üstü Tarifte kartının üstüyle aynı hizada.
        // Yalnızca aşçının kafası görünür (gövde kapatılır); kafa balonun solunda, üst sıranın ortasında durur.
        private static readonly Vector2 ChefPosition = new Vector2(-837f, 208f);
        private const float ChefScale = 0.6f;
        private const float TopRowY = 233f;
        private const float TopRowHeight = 110f;
        private static readonly Vector2 BubblePosition = new Vector2(-568f, TopRowY);
        private static readonly Vector2 BubbleSize = new Vector2(370f, TopRowHeight);

        // Alet düğmeleri ve Süsler kutusu aynı yükseklikte başlar (y 161).
        private const float ToolY = 118f;
        private static readonly Vector2 ToolSize = new Vector2(HalfButtonWidth, 86f);

        // Kremalar ve Süsler aynı yükseklikte biter (y -335).
        private static readonly Vector2 CreamPanelPosition = new Vector2(LeftColumnX, -141.5f);
        private static readonly Vector2 CreamPanelSize = new Vector2(ColumnWidth, 387f);
        private static readonly Vector2 ToppingPanelPosition = new Vector2(RightColumnX, -87.5f);
        private static readonly Vector2 ToppingPanelSize = new Vector2(ColumnWidth, 495f);

        // Alt sıra: Geri al, Temizle, Tamam aynı yükseklikte ve boyda.
        private const float BottomRowY = -390f;
        private const float BottomRowHeight = 66f;
        private const float PanelBorder = 6f;

        // ---- "Tarifte:" kartı: sağ üstte, iki satır (krema + süs; altında "Gerisi senin hayal gücün!").
        private static readonly Vector2 RecipeCardPosition = new Vector2(RightColumnX, TopRowY);
        private static readonly Vector2 RecipeCardSize = new Vector2(ColumnWidth, TopRowHeight);
        private const float RecipeRowY = 20f;
        private static readonly Vector2 RecipeTitlePosition = new Vector2(-202f, RecipeRowY);
        private static readonly Vector2 RecipeTitleSize = new Vector2(96f, 40f);
        private const float RecipeTitleFontSize = 28f;
        private const float RecipeSwatchSize = 40f;
        private const float RecipeCreamSwatchX = -128f;
        private static readonly Vector2 RecipeCreamNamePosition = new Vector2(-18f, RecipeRowY);
        private static readonly Vector2 RecipeCreamNameSize = new Vector2(170f, 44f);
        private const float RecipeToppingSwatchX = 90f;
        private static readonly Vector2 RecipeToppingNamePosition = new Vector2(184f, RecipeRowY);
        private static readonly Vector2 RecipeToppingNameSize = new Vector2(140f, 44f);
        private const float RecipeNameFontSize = 24f;

        // Uzun adlar tek satırda bu puntoya kadar küçülür.
        private const float RecipeNameMinFontSize = 14f;
        private static readonly Vector2 RecipeFreePosition = new Vector2(-20f, -28f);
        private static readonly Vector2 RecipeFreeSize = new Vector2(460f, 36f);
        private const float RecipeFreeFontSize = 24f;

        // ---- Tamam: sağ sütunun altında.
        private static readonly Vector2 DonePosition = new Vector2(RightColumnX, BottomRowY);
        private static readonly Vector2 DoneSize = new Vector2(ColumnWidth, BottomRowHeight);
        private const float DoneBorder = 5f;
        private const float DoneFontSize = 32f;

        // ---- Arka plan: arkaplan_susle'deki mermer üst kenarı (y=695) tasarım merkezine göre.
        private static readonly Vector2 BackgroundFocus = new Vector2(0f, -155f);

        // Parmağı takip eden aletin kayıttaki boyu (oyunda DecorateArtSettings'teki ölçekle değişir).
        private static readonly Vector2 ToolCursorSize = new Vector2(70f, 281f);

        // Sürüklenen süsün kayıttaki boyu (oyunda pastadaki süsün boyuna getirilir).
        private static readonly Vector2 DragGhostSize = new Vector2(100f, 100f);

        // ---- Kesik çizgiler: 4 çizgi → 8 dilim. Buradaki açılar yalnızca editör önizlemesi içindir; oyunda açılar
        // CakeFinishSettings.cutAngles'tan gelir, uzunluk üst elipse göre ayarlanır.
        private static readonly float[] CutAngles = { 0f, 90f, 35f, -35f };

        private const float LineLength = 350f;
        private const float LineHitHeight = 64f;
        private const int DashCount = 9;
        private const float DashFill = 0.6f;

        // Kesik çizgi süslerin üstünde: biraz kalın, beyaz kenarlı (Outline mesafesi).
        private const float DashThickness = 10f;
        private const float DashOutline = 2.5f;
        private const float GuideThickness = 20f;
        private const float CutThickness = 8f;
        private static readonly Vector2 KnifeSize = new Vector2(180f, 60f);
        
        // Kaydırma alanı: kekin biraz dışından başlanabilsin.
        // Üst elipsin (yaklaşık 474x103) çevresini rahatça kaplar; yan sütunlara ve üst sıraya taşmaz.
        private static readonly Vector2 SwipeAreaSize = new Vector2(620f, 300f);

        // ---- Dolap hedefi: sağda, dilimler buraya uçar.
        private static readonly Vector2 TargetPosition = new Vector2(700f, -170f);
        private static readonly Vector2 TargetSize = new Vector2(260f, 200f);
        private const float TargetBorder = 6f;
        private static readonly Vector2 TargetIconPosition = new Vector2(0f, 26f);
        private static readonly Vector2 TargetIconSize = new Vector2(150f, 102f);
        private static readonly Vector2 TargetLabelPosition = new Vector2(0f, -62f);
        private static readonly Vector2 TargetLabelSize = new Vector2(230f, 44f);
        private const float TargetLabelFontSize = 30f;

        // ---- Özet: kekin üstünde.
        private static readonly Vector2 SummaryPosition = new Vector2(0f, 215f);
        private static readonly Vector2 SummarySize = new Vector2(460f, 150f);
        private const float SummaryBorder = 6f;
        private static readonly Vector2 SummarySlicesPosition = new Vector2(0f, 28f);
        private static readonly Vector2 SummarySlicesSize = new Vector2(420f, 64f);
        private const float SummarySlicesFontSize = 52f;
        private static readonly Vector2 BonusPosition = new Vector2(0f, -38f);
        private static readonly Vector2 BonusSize = new Vector2(400f, 56f);
        private static readonly Vector2 BonusStarPosition = new Vector2(-110f, 0f);
        private const float BonusStarSize = 52f;
        private static readonly Vector2 BonusTextPosition = new Vector2(40f, 0f);
        private static readonly Vector2 BonusTextSize = new Vector2(260f, 56f);
        private const float BonusFontSize = 38f;

        private const string KeyRecipeTitle = "kitchen.finish.recipe_title";
        private const string KeyRecipeFree = "kitchen.finish.recipe_free";
        private const string KeyDone = "kitchen.finish.done";
        private const string KeyCabinet = "kitchen.finish.cabinet";
        private const string KeyLeaveQuestion = "kitchen.finish.leave.question";

        [MenuItem(MenuPath)]
        private static void BuildFromMenu()
        {
            GameObject prefab = BuildPrefabs();
            AssetDatabase.SaveAssets();
            if (prefab != null)
            {
                EditorGUIUtility.PingObject(prefab);
            }
        }

        /// <summary>Ayar ve veri alanlarını (eksikse) ve panel prefab'ını yerinde günceller; prefab asset'ini döndürür.</summary>
        public static GameObject BuildPrefabs()
        {
            // G28: CakeView yandan görünümdür; yoksa oluşturulur, varsa yerinde güncellenir.
            CizimArtPostprocessor.EnsureUpToDate();
            GameObject cakeViewPrefab = CakeViewUIBuilder.BuildPrefab();
            if (cakeViewPrefab == null || cakeViewPrefab.GetComponent<CakeView>() == null)
            {
                Debug.LogError($"[CakeFinishUIBuilder] {CakeViewUIBuilder.PrefabPath} kurulamadı.");
                return null;
            }

            DecorateArtSettings art = DecorateUIBuilder.GetOrCreateArtSettings();
            CounterSettings counter = CounterUIBuilder.GetOrCreateSettings();
            RecipeStepsLibrary library = CounterUIBuilder.GetOrCreateLibrary();
            EnsureCakeBases(library);
            CakeFinishSettings settings = GetOrCreateSettings();
            CizimArt.EnsureSliceSprites(settings);
            CakeCabinetSettings cabinet = CakeCabinetUIBuilder.GetOrCreateSettings();
            CizimArt.EnsureCakeSprites(cabinet);
            OvenPanelSettings oven = OvenPanelUIBuilder.GetOrCreateOvenSettings();

            CounterUIBuilder.Sprites sprites = CounterUIBuilder.LoadSprites();
            var extra = new ExtraSprites(UIBuilderKit.GetOrCreateStarSprite(), GetOrCreateKnifeSprite(), GetOrCreateSolidSprite());
            UIBuilderKit.EnsureFolder(UIBuilderKit.KitchenPrefabFolder);

            return UIBuilderKit.UpdatePrefabInPlace(PanelPrefabPath, "CakeFinishPanel",
                root => EnsurePanel(root, counter, settings, cabinet, library, oven, sprites, extra, cakeViewPrefab, art));
        }

        public static CakeFinishSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CakeFinishSettings>(SettingsPath);
            if (settings != null)
            {
                return settings;
            }

            UIBuilderKit.EnsureFolder(System.IO.Path.GetDirectoryName(SettingsPath)?.Replace('\\', '/'));
            settings = ScriptableObject.CreateInstance<CakeFinishSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CakeFinishUIBuilder] '{SettingsPath}' oluşturuldu.");
            return settings;
        }

        private readonly struct ExtraSprites
        {
            public readonly Sprite Star;
            public readonly Sprite Knife;
            public readonly Sprite Solid;

            public ExtraSprites(Sprite star, Sprite knife, Sprite solid)
            {
                Star = star;
                Knife = knife;
                Solid = solid;
            }
        }

        // ------------------------------------------------------------------ Veri

        // Boş cakeBase: tarif id'sinden (cake_chocolate → base_chocolate) Core'daki taban parçası bulunur; yalnızca okunur.
        private static void EnsureCakeBases(RecipeStepsLibrary library)
        {
            if (library == null || library.entries == null)
            {
                return;
            }

            bool changed = false;
            foreach (RecipeStepsData steps in library.entries)
            {
                if (steps == null || steps.cakeBase != null || string.IsNullOrEmpty(steps.recipeId))
                {
                    continue;
                }

                string suffix = steps.recipeId.StartsWith(RecipeIdPrefix) ? steps.recipeId.Substring(RecipeIdPrefix.Length) : steps.recipeId;
                string path = $"{BasePartFolder}/CakePart_base_{suffix}.asset";
                var part = AssetDatabase.LoadAssetAtPath<CakePartData>(path);
                if (part == null || part.type != CakePartType.Base)
                {
                    Debug.LogWarning($"[CakeFinishUIBuilder] '{steps.name}.cakeBase' boş ve '{path}' bulunamadı; elle atayın.", steps);
                    continue;
                }

                steps.cakeBase = part;
                EditorUtility.SetDirty(steps);
                changed = true;
                Debug.Log($"[CakeFinishUIBuilder] '{steps.name}.cakeBase' = {part.id}.");
            }

            if (changed)
            {
                AssetDatabase.SaveAssets();
            }
            else
            {
                Debug.Log("[CakeFinishUIBuilder] Steps_ asset'lerindeki cakeBase alanları zaten güncel.");
            }
        }

        // Yer tutucu bıçak: üstte sap, altta sivri uçlu ağız (uç doku altının ortasında).
        private static Sprite GetOrCreateKnifeSprite() =>
            UIBuilderShapes.GetOrCreateShapeSprite(KnifeSpritePath, (x, y) =>
            {
                bool handle = y >= 80f && y <= 122f && x >= 52f && x <= 76f;
                bool blade = y >= 14f && y < 80f && Mathf.Abs(x - 64f) <= 10f * Mathf.Min(1f, (y - 14f) / 22f);
                return handle || blade;
            });

        // Düz beyaz kare (Filled çizimin sprite'ı olsun diye; sprite'sız Image dolum çizmez).
        private static Sprite GetOrCreateSolidSprite() => UIBuilderShapes.GetOrCreateShapeSprite(SolidSpritePath, (x, y) => true);

        // ------------------------------------------------------------------ Panel

        private static bool EnsurePanel(GameObject root, CounterSettings s, CakeFinishSettings fs, CakeCabinetSettings cabinet,
            RecipeStepsLibrary library, OvenPanelSettings oven, CounterUIBuilder.Sprites sp, ExtraSprites extra, GameObject cakeViewPrefab,
            DecorateArtSettings art)
        {
            bool changed = false;
            if (root.GetComponent<Canvas>() == null)
            {
                UIBuilderKit.SetupCanvas(root, CanvasSortingOrder);
                changed = true;
            }

            CakeFinishPanel panel = UIBuilderKit.EnsureComponent<CakeFinishPanel>(root, ref changed);

            RectTransform screen = UIBuilderKit.EnsureStretchedChild(root.transform, "Screen", ref changed);
            bool artBackground = EnsureBackground(screen, s, art, ref changed);
            RectTransform content = CounterUIBuilder.EnsureDesignArea(screen, ref changed);
            UIBuilderShapes.EnsureSiblingOrder(screen, ref changed, "Background", "Content");

            (Button back, LocalizedText title, Image titleIcon) = CounterUIBuilder.EnsureTopBar(content, s, sp, ref changed);
            StepTracker tracker = CounterUIBuilder.EnsureStepTracker(content, s, sp, ref changed);
            CounterUIBuilder.EnsureChef(content, s, sp, ref changed, ChefPosition, ChefScale);
            EnsureChefHeadOnly(content, ref changed);
            CounterUIBuilder.EnsureCounter(content, s, artBackground, ref changed);
            LocalizedText bubble = CounterUIBuilder.EnsureBubble(content, s, sp, ref changed, BubblePosition, BubbleSize);
            CakeView cake = EnsureCake(content, cakeViewPrefab, ref changed);
            DecorateRefs decorate = EnsureDecorate(content, s, sp, art, cake, ref changed);
            SliceRefs slice = EnsureSlice(content, s, fs, sp, extra, cake, art, ref changed);
            SummaryRefs summary = EnsureSummary(content, s, sp, extra, ref changed);
            CounterUIBuilder.HintBarRefs hint = CounterUIBuilder.EnsureHintBar(content, s, sp, ref changed);
            SliceFlyAnimator fly = EnsureFlyLayer(content, oven, sp, ref changed);
            (GameObject dialog, Button yes, Button no) = CounterUIBuilder.EnsureLeaveDialog(content, s, sp, ref changed, KeyLeaveQuestion);

            StepCelebrationUIBuilder.Ensure(panel, content, s, ref changed);
            UIBuilderShapes.EnsureSiblingOrder(content, ref changed, ContentChildren);

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "settings", fs, ref changed);
            UIBuilderKit.EnsureReference(so, "library", library, ref changed);
            UIBuilderKit.EnsureReference(so, "cabinetSettings", cabinet, ref changed);
            UIBuilderKit.EnsureReference(so, "screen", screen.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "backButton", back, ref changed);
            UIBuilderKit.EnsureReference(so, "titleText", title, ref changed);
            UIBuilderKit.EnsureReference(so, "titleIcon", titleIcon, ref changed);
            UIBuilderKit.EnsureReference(so, "stepTracker", tracker, ref changed);
            UIBuilderKit.EnsureReference(so, "chefBubbleText", bubble, ref changed);
            UIBuilderKit.EnsureReference(so, "cakeView", cake, ref changed);
            UIBuilderKit.EnsureReference(so, "decorateGroup", decorate.Group, ref changed);
            UIBuilderKit.EnsureReference(so, "decorator", decorate.Decorator, ref changed);
            UIBuilderKit.EnsureReference(so, "decorateController", decorate.Controller, ref changed);
            UIBuilderKit.EnsureReference(so, "art", art, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeCard", decorate.RecipeCard, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeCreamSwatch", decorate.CreamSwatch, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeCreamName", decorate.CreamName, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeToppingSwatch", decorate.ToppingSwatch, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeToppingName", decorate.ToppingName, ref changed);
            UIBuilderKit.EnsureReference(so, "doneButton", decorate.Done, ref changed);
            UIBuilderKit.EnsureReference(so, "sliceGroup", slice.Group, ref changed);
            UIBuilderShapes.EnsureReferenceArray(so, "cutLines", slice.Lines, ref changed);
            UIBuilderKit.EnsureReference(so, "cabinetTarget", slice.Target, ref changed);
            UIBuilderKit.EnsureReference(so, "targetIcon", slice.TargetIcon, ref changed);
            UIBuilderKit.EnsureReference(so, "swipeArea", slice.SwipeArea, ref changed);
            UIBuilderKit.EnsureReference(so, "flyAnimator", fly, ref changed);
            UIBuilderKit.EnsureReference(so, "summaryGroup", summary.Group, ref changed);
            UIBuilderKit.EnsureReference(so, "summarySlicesText", summary.Slices, ref changed);
            UIBuilderKit.EnsureReference(so, "bonusGroup", summary.BonusGroup, ref changed);
            UIBuilderKit.EnsureReference(so, "bonusText", summary.BonusText, ref changed);
            UIBuilderKit.EnsureReference(so, "bonusStar", summary.Star, ref changed);
            UIBuilderKit.EnsureReference(so, "hintStepText", hint.Step, ref changed);
            UIBuilderKit.EnsureReference(so, "hintDoText", hint.Do, ref changed);
            UIBuilderKit.EnsureReference(so, "hintNextText", hint.Next, ref changed);
            UIBuilderKit.EnsureReference(so, "hintProgressFill", hint.Fill, ref changed);
            UIBuilderKit.EnsureReference(so, "leaveDialog", dialog, ref changed);
            UIBuilderKit.EnsureReference(so, "leaveYesButton", yes, ref changed);
            UIBuilderKit.EnsureReference(so, "leaveNoButton", no, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Editörde görünsün diye açık kaydedilir; panel Awake'te kapatır, Begin açar.
            UIBuilderKit.EnsureActive(screen.gameObject, true, ref changed);
            UIBuilderKit.EnsureActive(content.gameObject, true, ref changed);
            return changed;
        }

        // Tam ekran zemin: Susle arka planı. Builder'ın eski tezgâh çizimi takılıysa değiştirilir, elle takılmış çizime dokunulmaz.
        // Çizim takılıysa true (tezgâh yer tutucusu kapanır).
        private static bool EnsureBackground(RectTransform screen, CounterSettings s, DecorateArtSettings art, ref bool changed)
        {
            Image background = UIBuilderShapes.EnsureStretchedImage(screen, "Background", 0f, null, s.backgroundColor, false, true,
                ref changed);
            CizimArt.Swap(background, CizimArt.Kitchen("katmanlar/02_tezgah_arkaplan"), art.background, ref changed);
            return CizimArt.EnsureBackground(background, art.background, BackgroundFocus, ref changed);
        }

        // Süsle ekranında aşçının gövdesi düğmelerin arkasında kalır; yalnızca kafası görünür (tezgâhtaki aşçı ayrı nesnedir).
        private static void EnsureChefHeadOnly(RectTransform content, ref bool changed)
        {
            Transform chef = UIBuilderKit.FindChild(content, "Chef");
            Transform body = chef != null ? UIBuilderKit.FindChild(chef, "Body") : null;
            if (body != null)
            {
                UIBuilderKit.EnsureActive(body.gameObject, false, ref changed);
            }
        }

        // CakeView iç içe prefab örneği; yoksa eklenir (adı "Cake"). Yalnızca yeri ve boyu eşitlenir.
        private static CakeView EnsureCake(RectTransform content, GameObject cakeViewPrefab, ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureChild(content, "Cake", () =>
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(cakeViewPrefab, content.gameObject.scene);
                var created = (RectTransform)instance.transform;
                created.SetParent(content, false);
                return created;
            }, ref changed);
            UIBuilderKit.EnsureRect(tf, CakePosition, CakeSize, ref changed);
            return tf.GetComponent<CakeView>();
        }

        // ------------------------------------------------------------------ Adım 4: Süsle

        private readonly struct DecorateRefs
        {
            public readonly GameObject Group;
            public readonly CakeDecorator Decorator;
            public readonly CakeDecorateController Controller;
            public readonly GameObject RecipeCard;
            public readonly Image CreamSwatch;
            public readonly LocalizedText CreamName;
            public readonly Image ToppingSwatch;
            public readonly LocalizedText ToppingName;
            public readonly Button Done;

            public DecorateRefs(GameObject group, CakeDecorator decorator, CakeDecorateController controller, GameObject recipeCard,
                Image creamSwatch, LocalizedText creamName, Image toppingSwatch, LocalizedText toppingName, Button done)
            {
                Group = group;
                Decorator = decorator;
                Controller = controller;
                RecipeCard = recipeCard;
                CreamSwatch = creamSwatch;
                CreamName = creamName;
                ToppingSwatch = toppingSwatch;
                ToppingName = toppingName;
                Done = done;
            }
        }

        // İki sütun: solda aletler, Kremalar, Geri al / Temizle (ortak kurulum); sağda Tarifte kartı, Süsler, Tamam.
        private static DecorateRefs EnsureDecorate(RectTransform content, CounterSettings s, CounterUIBuilder.Sprites sp,
            DecorateArtSettings art, CakeView cake, ref bool changed)
        {
            RectTransform group = UIBuilderKit.EnsureStretchedChild(content, "Decorate", ref changed);

            // Pastanın üstündeki görünmez dokunma alanı (spatula / torba) ve parmağı takip eden alet (en önde, tıklama almaz).
            Image paintImage = UIBuilderShapes.EnsureImage(group, "PaintArea", CakePosition, CakeSize, null, Color.clear, false, true,
                ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, paintImage.raycastTarget, true, v => paintImage.raycastTarget = v);
            CakeTopPaintArea paintArea = UIBuilderKit.EnsureComponent<CakeTopPaintArea>(paintImage.gameObject, ref changed);
            Image cursor = UIBuilderShapes.EnsureImage(group, "ToolCursor", Vector2.zero, ToolCursorSize, art.spatula, Color.white, false,
                false, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, cursor.raycastTarget, false, v => cursor.raycastTarget = v);
            var paintSo = new SerializedObject(paintArea);
            UIBuilderKit.EnsureReference(paintSo, "cursor", cursor, ref changed);
            paintSo.ApplyModifiedPropertiesWithoutUndo();

            var layout = new DecorateUIBuilder.DecoratorLayout
            {
                CoverPosition = new Vector2(LeftColumnX - HalfButtonOffset, ToolY),
                PipePosition = new Vector2(LeftColumnX + HalfButtonOffset, ToolY),
                ToolSize = ToolSize,
                CreamPanelPosition = CreamPanelPosition,
                CreamPanelSize = CreamPanelSize,
                DecorationPanelPosition = ToppingPanelPosition,
                DecorationPanelSize = ToppingPanelSize,
                UndoPosition = new Vector2(LeftColumnX - HalfButtonOffset, BottomRowY),
                ClearPosition = new Vector2(LeftColumnX + HalfButtonOffset, BottomRowY),
                BottomButtonSize = new Vector2(HalfButtonWidth, BottomRowHeight)
            };
            CakeDecorator decorator = DecorateUIBuilder.EnsureDecorator(group, layout, s, sp, art, ref changed);

            // Sürüklenen süs (G28-C): grubun en önünde, tıklama almaz, kapalı kaydedilir; boyu ve görünümü oyunda pastadaki süsten gelir.
            Image dragGhost = UIBuilderShapes.EnsureImage(group, "DragDecoration", Vector2.zero, DragGhostSize, null, Color.white, false,
                false, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, dragGhost.raycastTarget, false, v => dragGhost.raycastTarget = v);
            UIBuilderKit.EnsureActive(dragGhost.gameObject, false, ref changed);

            CakeDecorateController controller = UIBuilderKit.EnsureComponent<CakeDecorateController>(group.gameObject, ref changed);
            var controllerSo = new SerializedObject(controller);
            UIBuilderKit.EnsureReference(controllerSo, "art", art, ref changed);
            UIBuilderKit.EnsureReference(controllerSo, "decorator", decorator, ref changed);
            UIBuilderKit.EnsureReference(controllerSo, "cakeView", cake, ref changed);
            UIBuilderKit.EnsureReference(controllerSo, "paintArea", paintArea, ref changed);
            UIBuilderKit.EnsureReference(controllerSo, "dragGhost", dragGhost, ref changed);
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            RectTransform card = UIBuilderShapes.EnsureBorderedBox(group, "RecipeCard", RecipeCardPosition, RecipeCardSize, PanelBorder,
                sp.Rounded, s.pinkBorderColor, s.trayColor, ref changed);
            TMP_Text cardTitle = UIBuilderKit.EnsureText(card, "Title", KeyRecipeTitle, RecipeTitlePosition, RecipeTitleSize,
                RecipeTitleFontSize, s.pinkBorderColor, TextAlignmentOptions.MidlineLeft, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, cardTitle.alignment, TextAlignmentOptions.MidlineLeft, v => cardTitle.alignment = v);
            CizimArt.EnsureFontSize(cardTitle, RecipeTitleFontSize, ref changed);

            Image creamSwatch = UIBuilderShapes.EnsureImage(card, "CreamSwatch", new Vector2(RecipeCreamSwatchX, RecipeRowY),
                Vector2.one * RecipeSwatchSize, sp.Circle, s.grayColor, false, true, ref changed);
            TMP_Text creamName = UIBuilderKit.EnsureText(card, "CreamName", string.Empty, RecipeCreamNamePosition, RecipeCreamNameSize,
                RecipeNameFontSize, s.textColor, TextAlignmentOptions.MidlineLeft, ref changed);
            DecorateUIBuilder.EnsureFit(creamName, RecipeNameMinFontSize, RecipeNameFontSize, false, ref changed);
            Image toppingSwatch = UIBuilderShapes.EnsureImage(card, "ToppingSwatch", new Vector2(RecipeToppingSwatchX, RecipeRowY),
                Vector2.one * RecipeSwatchSize, sp.Circle, s.grayColor, false, true, ref changed);
            TMP_Text toppingName = UIBuilderKit.EnsureText(card, "ToppingName", string.Empty, RecipeToppingNamePosition,
                RecipeToppingNameSize, RecipeNameFontSize, s.textColor, TextAlignmentOptions.MidlineLeft, ref changed);
            DecorateUIBuilder.EnsureFit(toppingName, RecipeNameMinFontSize, RecipeNameFontSize, false, ref changed);
            UIBuilderKit.EnsureText(card, "Free", KeyRecipeFree, RecipeFreePosition, RecipeFreeSize, RecipeFreeFontSize,
                s.mutedTextColor, TextAlignmentOptions.MidlineLeft, ref changed, bold: false);

            Button done = UIBuilderShapes.EnsureTextButton(group, "DoneButton", KeyDone, DonePosition, DoneSize, DoneBorder, DoneFontSize,
                sp.Rounded, s.pinkBorderColor, s.pinkColor, s.buttonTextColor, ref changed);
            Transform doneLabel = UIBuilderKit.FindChild(UIBuilderKit.FindChild(done.transform, "Inner"), "Label");
            if (doneLabel != null)
            {
                CizimArt.EnsureFontSize(doneLabel.GetComponent<TMP_Text>(), DoneFontSize, ref changed);
            }

            // Kapalıyken Geri al / Temizle gibi soluk beyaz, açıkken canlı pembe.
            DecorateUIBuilder.EnsureStateColors(done, s.pinkBorderColor, s.pinkColor, s.buttonTextColor,
                s.trayBorderColor, s.trayColor, s.textColor, ref changed);

            UIBuilderShapes.EnsureSiblingOrder(group, ref changed, "PaintArea", "CoverButton", "PipeButton", "CreamPanel", "ToppingPanel",
                "RecipeCard", "UndoButton", "ClearButton", "DoneButton", "ToolCursor", "DragDecoration");
            UIBuilderKit.EnsureActive(group.gameObject, true, ref changed);

            return new DecorateRefs(group.gameObject, decorator, controller, card.parent.gameObject, creamSwatch,
                creamName.GetComponent<LocalizedText>(), toppingSwatch, toppingName.GetComponent<LocalizedText>(), done);
        }

        // ------------------------------------------------------------------ Adım 5: Dilimle

        private readonly struct SliceRefs
        {
            public readonly GameObject Group;
            public readonly CutLine[] Lines;
            public readonly RectTransform Target;
            public readonly Image TargetIcon;
            public readonly CakeSwipeArea SwipeArea;

            public SliceRefs(GameObject group, CutLine[] lines, RectTransform target, Image targetIcon, CakeSwipeArea swipeArea)
            {
                TargetIcon = targetIcon;
                SwipeArea = swipeArea;
                Group = group;
                Lines = lines;
                Target = target;
            }
        }

        private static SliceRefs EnsureSlice(RectTransform content, CounterSettings s, CakeFinishSettings fs, CounterUIBuilder.Sprites sp,
            ExtraSprites extra, CakeView cake, DecorateArtSettings art, ref bool changed)
        {
            RectTransform group = UIBuilderKit.EnsureStretchedChild(content, "Slice", ref changed);

            // Çizgiler pastanın üst yüz katmanında (Cake/Art/TopMarks: kremanın üstünde, güllerin ve süslerin altında); kök
            // üst elipsi çevreleyen dikdörtgeni kaplar, oyun çizgileri elipse izdüşürür. Eski (dilim grubundaki) kök silinmeden
            // oraya taşınır. Sonraki çizgi öncekinin üstünde çizilir.
            RectTransform linesRoot = EnsureCutLinesRoot(group, cake, ref changed);

            // Kesilecek yeri gösteren kesik çizgiler süslerin ve güllerin üstünde (Cake/Art/TopOverlay); yoksa çizgilerle aynı kökte.
            RectTransform guidesRoot = EnsureCutGuidesRoot(cake, linesRoot, ref changed);
            var lines = new CutLine[CutAngles.Length];
            var names = new string[CutAngles.Length];
            var guideNames = new string[CutAngles.Length];
            for (int i = 0; i < CutAngles.Length; i++)
            {
                names[i] = $"CutLine_{i + 1}";
                guideNames[i] = $"CutGuide_{i + 1}";
                lines[i] = EnsureCutLine(linesRoot, guidesRoot, names[i], guideNames[i], CutAngles[i], fs, extra, ref changed);
            }

            UIBuilderShapes.EnsureSiblingOrder(linesRoot, ref changed, names);
            if (guidesRoot != linesRoot)
            {
                UIBuilderShapes.EnsureSiblingOrder(guidesRoot, ref changed, guideNames);
            }

            LogCutGuideLayer(cake, lines);
            CakeSwipeArea swipeArea = EnsureSwipeArea(group, fs, extra, TopCenter(art), ref changed);

            RectTransform targetInner = UIBuilderShapes.EnsureBorderedBox(group, "CabinetTarget", TargetPosition, TargetSize, TargetBorder,
                sp.Rounded, s.pinkBorderColor, s.trayColor, ref changed);
            Image targetIcon = UIBuilderShapes.EnsureImage(targetInner, "Icon", TargetIconPosition, TargetIconSize, sp.Rounded,
                s.pinkColor, true, true, ref changed);
            UIBuilderKit.EnsureText(targetInner, "Label", KeyCabinet, TargetLabelPosition, TargetLabelSize, TargetLabelFontSize,
                s.textColor, TextAlignmentOptions.Center, ref changed);

            UIBuilderShapes.EnsureSiblingOrder(group, ref changed, "CutLines", "SwipeArea", "CabinetTarget");
            UIBuilderKit.EnsureActive(group.gameObject, true, ref changed);
            return new SliceRefs(group.gameObject, lines, (RectTransform)targetInner.parent, targetIcon, swipeArea);
        }

        // Çizgilerin kökü: pastanın TopMarks katmanını kaplar (yoksa eski yerinde, dilim grubunda kalır). Kapalı kaydedilir;
        // panel dilimleme adımında açar.
        private static RectTransform EnsureCutLinesRoot(RectTransform group, CakeView cake, ref bool changed)
        {
            RectTransform topMarks = cake != null ? cake.TopMarks : null;
            if (topMarks == null)
            {
                Debug.LogWarning("[CakeFinishUIBuilder] CakeView'da TopMarks yok; çizgiler dilim grubunda kalıyor.");
                return UIBuilderKit.EnsureRectChild(group, "CutLines", Vector2.zero, Vector2.one * LegacyLinesSize, ref changed);
            }

            Transform legacy = UIBuilderKit.FindChild(group, "CutLines");
            if (legacy != null && UIBuilderKit.FindChild(topMarks, "CutLines") == null)
            {
                legacy.SetParent(topMarks, false);
                changed = true;
            }

            return EnsureHiddenStretchedChild(topMarks, "CutLines", ref changed);
        }

        // Kesik çizgilerin kökü: pastanın TopOverlay katmanını kaplar (süslerin üstü). TopOverlay yoksa çizgilerin kökü kullanılır.
        private static RectTransform EnsureCutGuidesRoot(CakeView cake, RectTransform linesRoot, ref bool changed)
        {
            RectTransform overlay = cake != null ? cake.TopOverlay : null;
            if (overlay == null)
            {
                Debug.LogWarning("[CakeFinishUIBuilder] CakeView'da TopOverlay yok; kesik çizgiler süslerin altında kalıyor.");
                return linesRoot;
            }

            return EnsureHiddenStretchedChild(overlay, "CutGuides", ref changed);
        }

        // Kurulumdan sonra doğrulama: her çizginin kesik parçaları TopOverlay içinde ve TopOverlay tuvalin son çocuğu olmalı
        // (uGUI'de sonra gelen kardeş üstte çizilir; güller Roses, süsler Surface altına eklenir).
        private static void LogCutGuideLayer(CakeView cake, CutLine[] lines)
        {
            RectTransform overlay = cake != null ? cake.TopOverlay : null;
            bool overlayLast = overlay != null && overlay.parent != null &&
                               overlay.GetSiblingIndex() == overlay.parent.childCount - 1;
            int above = 0;
            foreach (CutLine line in lines)
            {
                if (overlay != null && line != null && line.Dashes != null && line.Dashes.IsChildOf(overlay))
                {
                    above++;
                }
            }

            if (overlayLast && above == lines.Length)
            {
                Debug.Log($"[CakeFinishUIBuilder] Kesik çizgiler süslerin üstünde: {above}/{lines.Length} çizgi " +
                          $"{overlay.parent.name}/{overlay.name}/CutGuides içinde, TopOverlay son sırada.");
            }
            else
            {
                Debug.LogWarning($"[CakeFinishUIBuilder] Kesik çizgi katmanı hatalı: TopOverlay var mı = {overlay != null}, " +
                                 $"son sırada mı = {overlayLast}, TopOverlay içindeki çizgi = {above}/{lines.Length}.");
            }
        }

        // Üst kutuyu kaplayan, döndürülmemiş, kapalı kaydedilen kök (panel dilimleme adımında açar).
        private static RectTransform EnsureHiddenStretchedChild(RectTransform parent, string name, ref bool changed)
        {
            RectTransform root = UIBuilderKit.EnsureChild(parent, name, () => UIBuilderKit.CreateStretched(parent, name), ref changed);
            UIBuilderKit.EnsureStretchedRect(root, 0f, ref changed);
            if (root.localRotation != Quaternion.identity)
            {
                root.localRotation = Quaternion.identity;
                changed = true;
            }

            UIBuilderKit.EnsureScale(root, Vector3.one, ref changed);
            UIBuilderKit.EnsureActive(root.gameObject, false, ref changed);
            return root;
        }

        // Üst elipsin merkezi, tasarım alanında (pasta çizimi kutusunu tam doldurur: CakeSize, artSize ile aynı oranda).
        private static Vector2 TopCenter(DecorateArtSettings art)
        {
            Vector2 center = (art.topSurfaceMin + art.topSurfaceMax) * 0.5f - new Vector2(0.5f, 0.5f);
            return CakePosition + Vector2.Scale(center, CakeSize);
        }

        // Kök: çizgi yönünde döndürülmüş kutu; çocuğu kesilmiş çizgi (Filled). Kesik çizgi parçaları (Dashes) ayrı kutuda
        // (guide, süslerin üstündeki kökte); eski çizgideki Dashes silinmeden oraya taşınır. Açı ve boyu oyun ayarlar.
        private static CutLine EnsureCutLine(RectTransform parent, RectTransform guidesRoot, string name, string guideName, float angle,
            CakeFinishSettings fs, ExtraSprites extra, ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureRectChild(parent, name, Vector2.zero, new Vector2(LineLength, LineHitHeight),
                ref changed);
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            if (Quaternion.Angle(tf.localRotation, rotation) > 0.01f)
            {
                tf.localRotation = rotation;
                changed = true;
            }

            // Çizgi artık dokunma almaz (G26: sürükle-kes).
            Image hit = tf.GetComponent<Image>();
            if (hit != null)
            {
                UIBuilderKit.SetIfDifferent(ref changed, hit.raycastTarget, false, v => hit.raycastTarget = v);
            }

            CutLine line = UIBuilderKit.EnsureComponent<CutLine>(tf.gameObject, ref changed);

            // Kesik çizginin kutusu: guidesRoot çizgilerin kökü değilse orada, aynı açıda.
            RectTransform guide = guidesRoot != parent
                ? UIBuilderKit.EnsureRectChild(guidesRoot, guideName, Vector2.zero, new Vector2(LineLength, GuideThickness), ref changed)
                : tf;
            if (guide != tf && Quaternion.Angle(guide.localRotation, rotation) > 0.01f)
            {
                guide.localRotation = rotation;
                changed = true;
            }

            Transform legacyDashes = UIBuilderKit.FindChild(tf, "Dashes");
            if (guide != tf && legacyDashes != null && UIBuilderKit.FindChild(guide, "Dashes") == null)
            {
                legacyDashes.SetParent(guide, false);
                changed = true;
            }

            // Kesik çizgi biraz kalın ve beyaz kenarlı: hiçbir süsün üstünde kaybolmasın.
            RectTransform dashes = UIBuilderKit.EnsureRectChild(guide, "Dashes", Vector2.zero, new Vector2(LineLength, DashThickness),
                ref changed);
            float step = LineLength / DashCount;
            for (int d = 0; d < DashCount; d++)
            {
                var position = new Vector2(-LineLength * 0.5f + step * (d + 0.5f), 0f);
                Image dash = UIBuilderShapes.EnsureImage(dashes, $"Dash_{d + 1}", position, new Vector2(step * DashFill, DashThickness),
                    null, fs.dashColor, false, true, ref changed);
                UIBuilderKit.SetIfDifferent(ref changed, dash.raycastTarget, false, v => dash.raycastTarget = v);
                Outline outline = UIBuilderKit.EnsureComponent<Outline>(dash.gameObject, ref changed);
                UIBuilderKit.SetIfDifferent(ref changed, outline.effectColor, Color.white, v => outline.effectColor = v);
                UIBuilderKit.SetIfDifferent(ref changed, outline.effectDistance, Vector2.one * DashOutline,
                    v => outline.effectDistance = v);
                UIBuilderKit.SetIfDifferent(ref changed, outline.useGraphicAlpha, false, v => outline.useGraphicAlpha = v);
            }

            Image cut = UIBuilderShapes.EnsureImage(tf, "Cut", Vector2.zero, new Vector2(LineLength, CutThickness), extra.Solid,
                fs.cutColor, false, false, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, cut.preserveAspect, false, v => cut.preserveAspect = v);
            UIBuilderKit.SetIfDifferent(ref changed, cut.type, Image.Type.Filled, v => cut.type = v);
            UIBuilderKit.SetIfDifferent(ref changed, cut.fillMethod, Image.FillMethod.Horizontal, v => cut.fillMethod = v);
            UIBuilderKit.SetIfDifferent(ref changed, cut.fillOrigin, (int)Image.OriginHorizontal.Left, v => cut.fillOrigin = v);

            // G25'te çizgideki bıçak: silinmez, kapalı kalır (bıçak artık kaydırma alanında).
            Transform legacyKnife = UIBuilderKit.FindChild(tf, "Knife");
            if (legacyKnife != null)
            {
                UIBuilderKit.EnsureActive(legacyKnife.gameObject, false, ref changed);
            }

            UIBuilderShapes.EnsureSiblingOrder(tf, ref changed, "Dashes", "Cut", "Knife");

            var so = new SerializedObject(line);
            UIBuilderKit.EnsureReference(so, "dashes", dashes.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "cut", cut, ref changed);
            UIBuilderKit.EnsureReference(so, "guide", guide != tf ? guide : null, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return line;
        }

        // Üst elipsle aynı merkezde görünmez kaydırma alanı + parmağı izleyen bıçak (kapalı kaydedilir; yerini ve açısını oyun
        // sürer). Panel dilimleme başında alanı elipsin gerçek merkezine yeniden taşır.
        private static CakeSwipeArea EnsureSwipeArea(RectTransform group, CakeFinishSettings fs, ExtraSprites extra, Vector2 center,
            ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureRectChild(group, "SwipeArea", center, SwipeAreaSize, ref changed);
            if (tf.GetComponent<Image>() == null)
            {
                Image hit = tf.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;
                changed = true;
            }

            CakeSwipeArea area = UIBuilderKit.EnsureComponent<CakeSwipeArea>(tf.gameObject, ref changed);
            Image knife = UIBuilderShapes.EnsureImage(tf, "Knife", Vector2.zero, KnifeSize, extra.Knife, fs.knifeColor, false, false,
                ref changed);
            CizimArt.Ensure(knife, CizimArt.Kitchen("susleme/bicak"), ref changed);

            var so = new SerializedObject(area);
            UIBuilderKit.EnsureReference(so, "knife", knife.rectTransform, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return area;
        }

        // ------------------------------------------------------------------ Özet ve uçan dilimler

        private readonly struct SummaryRefs
        {
            public readonly GameObject Group;
            public readonly LocalizedText Slices;
            public readonly GameObject BonusGroup;
            public readonly LocalizedText BonusText;
            public readonly RectTransform Star;

            public SummaryRefs(GameObject group, LocalizedText slices, GameObject bonusGroup, LocalizedText bonusText, RectTransform star)
            {
                Group = group;
                Slices = slices;
                BonusGroup = bonusGroup;
                BonusText = bonusText;
                Star = star;
            }
        }

        // "+8 dilim" ve altında (kusursuzsa) yıldız + "+1 bonus!". Kapalı kaydedilir.
        private static SummaryRefs EnsureSummary(RectTransform content, CounterSettings s, CounterUIBuilder.Sprites sp,
            ExtraSprites extra, ref bool changed)
        {
            RectTransform inner = UIBuilderShapes.EnsureBorderedBox(content, "Summary", SummaryPosition, SummarySize, SummaryBorder,
                sp.Rounded, s.pinkBorderColor, s.backgroundColor, ref changed);
            TMP_Text slices = UIBuilderKit.EnsureText(inner, "Slices", string.Empty, SummarySlicesPosition, SummarySlicesSize,
                SummarySlicesFontSize, s.textColor, TextAlignmentOptions.Center, ref changed);

            RectTransform bonus = UIBuilderKit.EnsureRectChild(inner, "Bonus", BonusPosition, BonusSize, ref changed);
            Image star = UIBuilderShapes.EnsureImage(bonus, "Star", BonusStarPosition, Vector2.one * BonusStarSize, extra.Star,
                s.goldColor, false, true, ref changed);
            CizimArt.Ensure(star, CizimArt.Kitchen("ortak/yildiz"), ref changed);
            TMP_Text bonusText = UIBuilderKit.EnsureText(bonus, "Text", string.Empty, BonusTextPosition, BonusTextSize, BonusFontSize,
                s.pinkBorderColor, TextAlignmentOptions.MidlineLeft, ref changed);

            GameObject group = inner.parent.gameObject;
            UIBuilderKit.EnsureActive(group, false, ref changed);
            return new SummaryRefs(group, slices.GetComponent<LocalizedText>(), bonus.gameObject, bonusText.GetComponent<LocalizedText>(),
                star.rectTransform);
        }

        // Tıklama almayan üst katman; dilimler buradan dolap hedefine uçar (fırın ekranındaki SliceFlyAnimator, aynı ayarlar).
        private static SliceFlyAnimator EnsureFlyLayer(RectTransform content, OvenPanelSettings oven, CounterUIBuilder.Sprites sp,
            ref bool changed)
        {
            RectTransform layer = UIBuilderKit.EnsureStretchedChild(content, "FlyLayer", ref changed);
            SliceFlyAnimator fly = UIBuilderKit.EnsureComponent<SliceFlyAnimator>(layer.gameObject, ref changed);
            Image template = UIBuilderShapes.EnsureImage(layer, "SliceTemplate", Vector2.zero, Vector2.one * oven.flyIconSize, sp.Rounded,
                oven.iconPlaceholderColor, true, false, ref changed);

            var so = new SerializedObject(fly);
            UIBuilderKit.EnsureReference(so, "settings", oven, ref changed);
            UIBuilderKit.EnsureReference(so, "layer", layer, ref changed);
            UIBuilderKit.EnsureReference(so, "iconTemplate", template, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return fly;
        }
    }
}
