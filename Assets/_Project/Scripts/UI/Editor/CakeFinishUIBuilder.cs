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
    /// Önkoşul: CakeView.prefab ve PartOption.prefab ("Cutie Pie/UI/Sipariş Ekranını Kur").
    /// Buradaki sayılar yalnızca yerleşimdir (1920x1080 tasarım alanı, merkez 0,0); renkler CounterSettings / CakeFinishSettings'ten.
    /// </summary>
    public static class CakeFinishUIBuilder
    {
        private const string MenuPath = "Cutie Pie/UI/Süsle-Dilimle Oluştur";
        private const string PanelPrefabPath = UIBuilderKit.KitchenPrefabFolder + "/CakeFinishPanel.prefab";
        private const string CakeViewPath = UIBuilderKit.KitchenPrefabFolder + "/CakeView.prefab";
        private const string PartOptionPath = UIBuilderKit.KitchenPrefabFolder + "/PartOption.prefab";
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
            "LeaveDialog"
        };

        // ---- Kek: ortada, tezgâhın üstünde.
        private static readonly Vector2 CakePosition = new Vector2(0f, -80f);
        private const float CakeSize = 420f;

        // ---- Seçenek kutuları: solda krema, sağda süs. PartOption kartları (220x180) 2 sütunlu ızgarada, küçültülmüş.
        private static readonly Vector2 CreamPanelPosition = new Vector2(-450f, -190f);
        private static readonly Vector2 ToppingPanelPosition = new Vector2(450f, -190f);
        private static readonly Vector2 OptionPanelSize = new Vector2(400f, 380f);
        private const float PanelBorder = 6f;
        private const float PanelTitleY = 160f;
        private static readonly Vector2 PanelTitleSize = new Vector2(360f, 44f);
        private const float PanelTitleFontSize = 30f;
        private static readonly Vector2 OptionGridPosition = new Vector2(0f, -25f);
        private static readonly Vector2 OptionCellSize = new Vector2(220f, 180f);
        private static readonly Vector2 OptionSpacing = new Vector2(20f, 20f);
        private const int OptionColumns = 2;
        private const float OptionScale = 0.75f;

        // ---- "Tarifte:" kartı: sağ üstte.
        private static readonly Vector2 RecipeCardPosition = new Vector2(660f, 170f);
        private static readonly Vector2 RecipeCardSize = new Vector2(400f, 230f);
        private const float RecipeTitleY = 78f;
        private static readonly Vector2 RecipeTitleSize = new Vector2(360f, 44f);
        private const float RecipeTitleFontSize = 30f;
        private const float RecipeCreamRowY = 12f;
        private const float RecipeToppingRowY = -62f;
        private const float RecipeSwatchX = -140f;
        private const float RecipeSwatchSize = 60f;
        private const float RecipeNameX = 40f;
        private static readonly Vector2 RecipeNameSize = new Vector2(260f, 50f);
        private const float RecipeNameFontSize = 28f;

        // ---- Tamam butonu: kekin altında.
        private static readonly Vector2 DonePosition = new Vector2(0f, -375f);
        private static readonly Vector2 DoneSize = new Vector2(300f, 84f);
        private const float DoneBorder = 6f;
        private const float DoneFontSize = 38f;

        // ---- Kesik çizgiler: kekin merkezinden geçen 4 çizgi (0°, 45°, 90°, 135°) → 8 dilim.
        private static readonly float[] CutAngles = { 0f, 45f, 90f, 135f };
        private const float LineLength = 460f;
        private const float LineHitHeight = 64f;
        private const int DashCount = 9;
        private const float DashFill = 0.6f;
        private const float DashThickness = 8f;
        private const float CutThickness = 8f;
        private const float KnifeSize = 90f;
        private const float KnifeOffsetY = 40f;

        // ---- Dolap hedefi: sağda, dilimler buraya uçar.
        private static readonly Vector2 TargetPosition = new Vector2(700f, -170f);
        private static readonly Vector2 TargetSize = new Vector2(260f, 200f);
        private const float TargetBorder = 6f;
        private static readonly Vector2 TargetIconPosition = new Vector2(0f, 22f);
        private static readonly Vector2 TargetIconSize = new Vector2(110f, 90f);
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

        private const string KeyCreamTitle = "kitchen.finish.cream_title";
        private const string KeyToppingTitle = "kitchen.finish.topping_title";
        private const string KeyRecipeTitle = "kitchen.finish.recipe_title";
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
            var cakeViewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CakeViewPath);
            var optionPrefab = AssetDatabase.LoadAssetAtPath<PartOption>(PartOptionPath);
            if (cakeViewPrefab == null || cakeViewPrefab.GetComponent<CakeView>() == null || optionPrefab == null)
            {
                Debug.LogError($"[CakeFinishUIBuilder] {CakeViewPath} veya {PartOptionPath} yok; önce 'Cutie Pie/UI/Sipariş Ekranını Kur' " +
                               "menüsünü çalıştırın.");
                return null;
            }

            CounterSettings counter = CounterUIBuilder.GetOrCreateSettings();
            RecipeStepsLibrary library = CounterUIBuilder.GetOrCreateLibrary();
            EnsureCakeBases(library);
            CakeFinishSettings settings = GetOrCreateSettings();
            OvenPanelSettings oven = OvenPanelUIBuilder.GetOrCreateOvenSettings();

            CounterUIBuilder.Sprites sprites = CounterUIBuilder.LoadSprites();
            var extra = new ExtraSprites(UIBuilderKit.GetOrCreateStarSprite(), GetOrCreateKnifeSprite(), GetOrCreateSolidSprite());
            UIBuilderKit.EnsureFolder(UIBuilderKit.KitchenPrefabFolder);

            return UIBuilderKit.UpdatePrefabInPlace(PanelPrefabPath, "CakeFinishPanel",
                root => EnsurePanel(root, counter, settings, library, oven, sprites, extra, cakeViewPrefab, optionPrefab));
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

        private static bool EnsurePanel(GameObject root, CounterSettings s, CakeFinishSettings fs, RecipeStepsLibrary library,
            OvenPanelSettings oven, CounterUIBuilder.Sprites sp, ExtraSprites extra, GameObject cakeViewPrefab, PartOption optionPrefab)
        {
            bool changed = false;
            if (root.GetComponent<Canvas>() == null)
            {
                UIBuilderKit.SetupCanvas(root, CanvasSortingOrder);
                changed = true;
            }

            CakeFinishPanel panel = UIBuilderKit.EnsureComponent<CakeFinishPanel>(root, ref changed);

            RectTransform screen = UIBuilderKit.EnsureStretchedChild(root.transform, "Screen", ref changed);
            UIBuilderShapes.EnsureStretchedImage(screen, "Background", 0f, null, s.backgroundColor, false, true, ref changed);
            RectTransform content = CounterUIBuilder.EnsureDesignArea(screen, ref changed);
            UIBuilderShapes.EnsureSiblingOrder(screen, ref changed, "Background", "Content");

            (Button back, LocalizedText title, Image titleIcon) = CounterUIBuilder.EnsureTopBar(content, s, sp, ref changed);
            StepTracker tracker = CounterUIBuilder.EnsureStepTracker(content, s, sp, ref changed);
            CounterUIBuilder.EnsureChef(content, s, sp, ref changed);
            CounterUIBuilder.EnsureCounter(content, s, ref changed);
            LocalizedText bubble = CounterUIBuilder.EnsureBubble(content, s, sp, ref changed);
            CakeView cake = EnsureCake(content, cakeViewPrefab, ref changed);
            DecorateRefs decorate = EnsureDecorate(content, s, sp, ref changed);
            SliceRefs slice = EnsureSlice(content, s, fs, sp, extra, ref changed);
            SummaryRefs summary = EnsureSummary(content, s, sp, extra, ref changed);
            CounterUIBuilder.HintBarRefs hint = CounterUIBuilder.EnsureHintBar(content, s, sp, ref changed);
            SliceFlyAnimator fly = EnsureFlyLayer(content, oven, sp, ref changed);
            (GameObject dialog, Button yes, Button no) = CounterUIBuilder.EnsureLeaveDialog(content, s, sp, ref changed, KeyLeaveQuestion);

            UIBuilderShapes.EnsureSiblingOrder(content, ref changed, ContentChildren);

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "settings", fs, ref changed);
            UIBuilderKit.EnsureReference(so, "library", library, ref changed);
            UIBuilderKit.EnsureReference(so, "screen", screen.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "backButton", back, ref changed);
            UIBuilderKit.EnsureReference(so, "titleText", title, ref changed);
            UIBuilderKit.EnsureReference(so, "titleIcon", titleIcon, ref changed);
            UIBuilderKit.EnsureReference(so, "stepTracker", tracker, ref changed);
            UIBuilderKit.EnsureReference(so, "chefBubbleText", bubble, ref changed);
            UIBuilderKit.EnsureReference(so, "cakeView", cake, ref changed);
            UIBuilderKit.EnsureReference(so, "decorateGroup", decorate.Group, ref changed);
            UIBuilderKit.EnsureReference(so, "creamContainer", decorate.CreamGrid, ref changed);
            UIBuilderKit.EnsureReference(so, "toppingContainer", decorate.ToppingGrid, ref changed);
            UIBuilderKit.EnsureReference(so, "optionPrefab", optionPrefab, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeCard", decorate.RecipeCard, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeCreamSwatch", decorate.CreamSwatch, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeCreamName", decorate.CreamName, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeToppingSwatch", decorate.ToppingSwatch, ref changed);
            UIBuilderKit.EnsureReference(so, "recipeToppingName", decorate.ToppingName, ref changed);
            UIBuilderKit.EnsureReference(so, "doneButton", decorate.Done, ref changed);
            UIBuilderKit.EnsureReference(so, "sliceGroup", slice.Group, ref changed);
            UIBuilderShapes.EnsureReferenceArray(so, "cutLines", slice.Lines, ref changed);
            UIBuilderKit.EnsureReference(so, "cabinetTarget", slice.Target, ref changed);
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
            UIBuilderKit.EnsureRect(tf, CakePosition, Vector2.one * CakeSize, ref changed);
            return tf.GetComponent<CakeView>();
        }

        // ------------------------------------------------------------------ Adım 4: Süsle

        private readonly struct DecorateRefs
        {
            public readonly GameObject Group;
            public readonly RectTransform CreamGrid;
            public readonly RectTransform ToppingGrid;
            public readonly GameObject RecipeCard;
            public readonly Image CreamSwatch;
            public readonly LocalizedText CreamName;
            public readonly Image ToppingSwatch;
            public readonly LocalizedText ToppingName;
            public readonly Button Done;

            public DecorateRefs(GameObject group, RectTransform creamGrid, RectTransform toppingGrid, GameObject recipeCard,
                Image creamSwatch, LocalizedText creamName, Image toppingSwatch, LocalizedText toppingName, Button done)
            {
                Group = group;
                CreamGrid = creamGrid;
                ToppingGrid = toppingGrid;
                RecipeCard = recipeCard;
                CreamSwatch = creamSwatch;
                CreamName = creamName;
                ToppingSwatch = toppingSwatch;
                ToppingName = toppingName;
                Done = done;
            }
        }

        private static DecorateRefs EnsureDecorate(RectTransform content, CounterSettings s, CounterUIBuilder.Sprites sp,
            ref bool changed)
        {
            RectTransform group = UIBuilderKit.EnsureStretchedChild(content, "Decorate", ref changed);
            RectTransform creamGrid = EnsureOptionPanel(group, "CreamPanel", CreamPanelPosition, KeyCreamTitle, s, sp, ref changed);
            RectTransform toppingGrid = EnsureOptionPanel(group, "ToppingPanel", ToppingPanelPosition, KeyToppingTitle, s, sp,
                ref changed);

            RectTransform card = UIBuilderShapes.EnsureBorderedBox(group, "RecipeCard", RecipeCardPosition, RecipeCardSize, PanelBorder,
                sp.Rounded, s.pinkBorderColor, s.trayColor, ref changed);
            UIBuilderKit.EnsureText(card, "Title", KeyRecipeTitle, new Vector2(0f, RecipeTitleY), RecipeTitleSize, RecipeTitleFontSize,
                s.pinkBorderColor, TextAlignmentOptions.Center, ref changed);
            Image creamSwatch = UIBuilderShapes.EnsureImage(card, "CreamSwatch", new Vector2(RecipeSwatchX, RecipeCreamRowY),
                Vector2.one * RecipeSwatchSize, sp.Circle, s.grayColor, false, true, ref changed);
            TMP_Text creamName = UIBuilderKit.EnsureText(card, "CreamName", string.Empty, new Vector2(RecipeNameX, RecipeCreamRowY),
                RecipeNameSize, RecipeNameFontSize, s.textColor, TextAlignmentOptions.MidlineLeft, ref changed);
            Image toppingSwatch = UIBuilderShapes.EnsureImage(card, "ToppingSwatch", new Vector2(RecipeSwatchX, RecipeToppingRowY),
                Vector2.one * RecipeSwatchSize, sp.Circle, s.grayColor, false, true, ref changed);
            TMP_Text toppingName = UIBuilderKit.EnsureText(card, "ToppingName", string.Empty,
                new Vector2(RecipeNameX, RecipeToppingRowY), RecipeNameSize, RecipeNameFontSize, s.textColor,
                TextAlignmentOptions.MidlineLeft, ref changed);

            Button done = UIBuilderShapes.EnsureTextButton(group, "DoneButton", KeyDone, DonePosition, DoneSize, DoneBorder, DoneFontSize,
                sp.Rounded, s.pinkBorderColor, s.pinkColor, s.buttonTextColor, ref changed);

            UIBuilderShapes.EnsureSiblingOrder(group, ref changed, "CreamPanel", "ToppingPanel", "RecipeCard", "DoneButton");
            UIBuilderKit.EnsureActive(group.gameObject, true, ref changed);

            return new DecorateRefs(group.gameObject, creamGrid, toppingGrid, card.parent.gameObject, creamSwatch,
                creamName.GetComponent<LocalizedText>(), toppingSwatch, toppingName.GetComponent<LocalizedText>(), done);
        }

        // Başlıklı kutu + seçenek ızgarası (kartlar çalışma zamanında KitchenSettings.GetParts'tan eklenir). Izgara döner.
        private static RectTransform EnsureOptionPanel(RectTransform parent, string name, Vector2 position, string titleKey,
            CounterSettings s, CounterUIBuilder.Sprites sp, ref bool changed)
        {
            RectTransform inner = UIBuilderShapes.EnsureBorderedBox(parent, name, position, OptionPanelSize, PanelBorder, sp.Rounded,
                s.trayBorderColor, s.trayColor, ref changed);
            UIBuilderKit.EnsureText(inner, "Title", titleKey, new Vector2(0f, PanelTitleY), PanelTitleSize, PanelTitleFontSize,
                s.textColor, TextAlignmentOptions.Center, ref changed);

            var gridSize = new Vector2(OptionCellSize.x * OptionColumns + OptionSpacing.x * (OptionColumns - 1),
                OptionCellSize.y * 2f + OptionSpacing.y);
            RectTransform grid = UIBuilderKit.EnsureRectChild(inner, "Grid", OptionGridPosition, gridSize, ref changed);
            UIBuilderKit.EnsureScale(grid, Vector3.one * OptionScale, ref changed);

            GridLayoutGroup layout = UIBuilderKit.EnsureComponent<GridLayoutGroup>(grid.gameObject, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, layout.cellSize, OptionCellSize, v => layout.cellSize = v);
            UIBuilderKit.SetIfDifferent(ref changed, layout.spacing, OptionSpacing, v => layout.spacing = v);
            UIBuilderKit.SetIfDifferent(ref changed, layout.constraint, GridLayoutGroup.Constraint.FixedColumnCount,
                v => layout.constraint = v);
            UIBuilderKit.SetIfDifferent(ref changed, layout.constraintCount, OptionColumns, v => layout.constraintCount = v);
            UIBuilderKit.SetIfDifferent(ref changed, layout.startAxis, GridLayoutGroup.Axis.Horizontal, v => layout.startAxis = v);
            UIBuilderKit.SetIfDifferent(ref changed, layout.childAlignment, TextAnchor.UpperCenter, v => layout.childAlignment = v);
            return grid;
        }

        // ------------------------------------------------------------------ Adım 5: Dilimle

        private readonly struct SliceRefs
        {
            public readonly GameObject Group;
            public readonly CutLine[] Lines;
            public readonly RectTransform Target;

            public SliceRefs(GameObject group, CutLine[] lines, RectTransform target)
            {
                Group = group;
                Lines = lines;
                Target = target;
            }
        }

        private static SliceRefs EnsureSlice(RectTransform content, CounterSettings s, CakeFinishSettings fs, CounterUIBuilder.Sprites sp,
            ExtraSprites extra, ref bool changed)
        {
            RectTransform group = UIBuilderKit.EnsureStretchedChild(content, "Slice", ref changed);

            // Çizgiler kekle aynı merkezde; sonraki çizgi öncekinin üstünde çizilir.
            RectTransform linesRoot = UIBuilderKit.EnsureRectChild(group, "CutLines", CakePosition, Vector2.one * CakeSize, ref changed);
            var lines = new CutLine[CutAngles.Length];
            var names = new string[CutAngles.Length];
            for (int i = 0; i < CutAngles.Length; i++)
            {
                names[i] = $"CutLine_{i + 1}";
                lines[i] = EnsureCutLine(linesRoot, names[i], CutAngles[i], fs, extra, ref changed);
            }

            UIBuilderShapes.EnsureSiblingOrder(linesRoot, ref changed, names);

            RectTransform targetInner = UIBuilderShapes.EnsureBorderedBox(group, "CabinetTarget", TargetPosition, TargetSize, TargetBorder,
                sp.Rounded, s.pinkBorderColor, s.trayColor, ref changed);
            UIBuilderShapes.EnsureImage(targetInner, "Icon", TargetIconPosition, TargetIconSize, sp.Rounded, s.pinkColor, true, true,
                ref changed);
            UIBuilderKit.EnsureText(targetInner, "Label", KeyCabinet, TargetLabelPosition, TargetLabelSize, TargetLabelFontSize,
                s.textColor, TextAlignmentOptions.Center, ref changed);

            UIBuilderShapes.EnsureSiblingOrder(group, ref changed, "CutLines", "CabinetTarget");
            UIBuilderKit.EnsureActive(group.gameObject, true, ref changed);
            return new SliceRefs(group.gameObject, lines, (RectTransform)targetInner.parent);
        }

        // Kök: çizgi yönünde döndürülmüş görünmez dokunma alanı. Çocuklar: çizgi parçaları, kesik çizgi (Filled), bıçak.
        private static CutLine EnsureCutLine(RectTransform parent, string name, float angle, CakeFinishSettings fs, ExtraSprites extra,
            ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureRectChild(parent, name, Vector2.zero, new Vector2(LineLength, LineHitHeight),
                ref changed);
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            if (Quaternion.Angle(tf.localRotation, rotation) > 0.01f)
            {
                tf.localRotation = rotation;
                changed = true;
            }

            Image hit = tf.GetComponent<Image>();
            if (hit == null)
            {
                hit = tf.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;
                changed = true;
            }

            CutLine line = UIBuilderKit.EnsureComponent<CutLine>(tf.gameObject, ref changed);

            RectTransform dashes = UIBuilderKit.EnsureRectChild(tf, "Dashes", Vector2.zero, new Vector2(LineLength, DashThickness),
                ref changed);
            float step = LineLength / DashCount;
            for (int d = 0; d < DashCount; d++)
            {
                var position = new Vector2(-LineLength * 0.5f + step * (d + 0.5f), 0f);
                UIBuilderShapes.EnsureImage(dashes, $"Dash_{d + 1}", position, new Vector2(step * DashFill, DashThickness), null,
                    fs.dashColor, false, true, ref changed);
            }

            Image cut = UIBuilderShapes.EnsureImage(tf, "Cut", Vector2.zero, new Vector2(LineLength, CutThickness), extra.Solid,
                fs.cutColor, false, false, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, cut.preserveAspect, false, v => cut.preserveAspect = v);
            UIBuilderKit.SetIfDifferent(ref changed, cut.type, Image.Type.Filled, v => cut.type = v);
            UIBuilderKit.SetIfDifferent(ref changed, cut.fillMethod, Image.FillMethod.Horizontal, v => cut.fillMethod = v);
            UIBuilderKit.SetIfDifferent(ref changed, cut.fillOrigin, (int)Image.OriginHorizontal.Left, v => cut.fillOrigin = v);

            Image knife = UIBuilderShapes.EnsureImage(tf, "Knife", new Vector2(-LineLength * 0.5f, KnifeOffsetY),
                Vector2.one * KnifeSize, extra.Knife, fs.knifeColor, false, false, ref changed);

            UIBuilderShapes.EnsureSiblingOrder(tf, ref changed, "Dashes", "Cut", "Knife");

            var so = new SerializedObject(line);
            UIBuilderKit.EnsureReference(so, "settings", fs, ref changed);
            UIBuilderKit.EnsureReference(so, "hitArea", hit, ref changed);
            UIBuilderKit.EnsureReference(so, "dashes", dashes.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "cut", cut, ref changed);
            UIBuilderKit.EnsureReference(so, "knife", knife.rectTransform, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return line;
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
