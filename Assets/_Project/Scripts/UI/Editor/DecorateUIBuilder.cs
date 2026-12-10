using System.Collections.Generic;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: G28 süsleme ekranının ortak kurulumları.
    /// - Data/Tezgah/DecorateArtSettings.asset: yoksa oluşturulur; boş kayıtlar Art/Cizim/Susle çizimleriyle ve aşağıdaki
    ///   tat eşlemesiyle doldurulur (dolu alanlara dokunulmaz). Core'daki CakePartData'lar yalnızca okunur (süse bağlamak için).
    /// - EnsureDecorator: CakeDecorator'ın kontrollerini (iki alet, Kremalar listesi, Süsler ızgarası, Geri al, Temizle) verilen
    ///   gruba yerinde kurar. Süsle/Dilimle ekranı ve (D adımında) özel sipariş ekranı aynı kurulumu kullanır; yerleşimi
    ///   çağıran ekran verir.
    /// Kurallar UIBuilderKit ile aynı: nesneler adlarıyla bulunur, yoksa eklenir, hiçbiri silinmez.
    /// </summary>
    internal static class DecorateUIBuilder
    {
        public const string ArtSettingsPath = "Assets/_Project/Data/Tezgah/DecorateArtSettings.asset";
        private const string PartFolder = "Assets/_Project/Data/Kitchen/Parts";

        // ---- Tat eşlemesi (yalnızca süsleme ekranının kodu; Core'daki id ve anahtarlar değişmez).
        private static readonly (string creamId, string file, string key)[] CreamDefaults =
        {
            ("cream_white", "vanilya", "kitchen.decorate.cream.vanilla"),
            ("cream_pink", "cilek", "kitchen.decorate.cream.strawberry"),
            ("cream_chocolate", "cikolata", "kitchen.decorate.cream.chocolate"),
            ("cream_yellow", "limon", "kitchen.decorate.cream.lemon"),
            ("cream_blue", "yabanmersini", "kitchen.decorate.cream.blueberry")
        };

        private static readonly (string baseId, string file)[] BaseDefaults =
        {
            ("base_vanilla", "vanilya"),
            ("base_chocolate", "cikolata"),
            ("base_strawberry", "cilek")
        };

        // G32: kutu id'si → kutu_<renk>_arka / _on / _ikon.
        private static readonly (string boxId, string color)[] BoxDefaults =
        {
            ("box_pink", "pembe"),
            ("box_blue", "mavi")
        };

        // Süs ızgarası sırası. partId boş olanlar yalnızca görseldir (CakeBuild'e yazılmaz, puana girmez).
        // scale: çizimin pasta tuvalindeki ölçeği; pivotY: yüzeye oturduğu nokta (çizimin altından).
        private static readonly DecorationDefault[] DecorationDefaults =
        {
            new DecorationDefault("visual_sprinkles", null, "kitchen.decorate.deco.sprinkles", "sus_serpinti", "sus_serpinti_pastada",
                0.55f, 0.5f),
            new DecorationDefault("visual_chocolate", null, "kitchen.decorate.deco.chocolate", "sus_cikolata", null, 0.5f, 0.3f),
            new DecorationDefault("visual_strawberry", null, "kitchen.decorate.deco.strawberry", "sus_cilek", null, 0.45f, 0.15f),
            new DecorationDefault("visual_blueberry", null, "kitchen.decorate.deco.blueberry", "sus_yabanmersini", null, 0.4f, 0.35f),
            new DecorationDefault("deco_heart", "deco_heart", "kitchen.decorate.deco.heart", "sus_kalp_seker", null, 0.5f, 0.2f),
            new DecorationDefault("deco_cherry", "deco_cherry", "kitchen.decorate.deco.cherry", "sus_kiraz", null, 0.42f, 0.12f),
            new DecorationDefault("deco_candle", "deco_candle", "kitchen.decorate.deco.candle", "sus_mum", null, 0.6f, 0.05f)
        };

        private readonly struct DecorationDefault
        {
            public readonly string Id;
            public readonly string PartId;
            public readonly string Key;
            public readonly string Icon;
            public readonly string OnCake;
            public readonly float Scale;
            public readonly float PivotY;

            public DecorationDefault(string id, string partId, string key, string icon, string onCake, float scale, float pivotY)
            {
                Id = id;
                PartId = partId;
                Key = key;
                Icon = icon;
                OnCake = onCake;
                Scale = scale;
                PivotY = pivotY;
            }
        }

        // ------------------------------------------------------------------ Ayar asset'i

        /// <summary>DecorateArtSettings asset'i; yoksa oluşturur. Her çağrıda boş kayıtları doldurur.</summary>
        public static DecorateArtSettings GetOrCreateArtSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<DecorateArtSettings>(ArtSettingsPath);
            if (settings == null)
            {
                UIBuilderKit.EnsureFolder(System.IO.Path.GetDirectoryName(ArtSettingsPath)?.Replace('\\', '/'));
                settings = ScriptableObject.CreateInstance<DecorateArtSettings>();
                AssetDatabase.CreateAsset(settings, ArtSettingsPath);
                Debug.Log($"[DecorateUIBuilder] '{ArtSettingsPath}' oluşturuldu.");
            }

            if (FillArtSettings(settings))
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("[DecorateUIBuilder] DecorateArtSettings boş kayıtları dolduruldu.", settings);
            }

            return settings;
        }

        private static bool FillArtSettings(DecorateArtSettings s)
        {
            bool changed = false;
            FillSprite(ref s.stand, "pasta_standi", ref changed);
            FillSprite(ref s.defaultBody, "pasta_yan_vanilya", ref changed);
            FillSprite(ref s.defaultTop, "krema_ust_vanilya", ref changed);
            FillSprite(ref s.coverIcon, "ikon_ustunu_kapla", ref changed);
            FillSprite(ref s.pipeIcon, "ikon_torbayla_sik", ref changed);
            FillSprite(ref s.undoIcon, "ikon_geri_al", ref changed);
            FillSprite(ref s.spatula, "spatula", ref changed);
            FillSprite(ref s.roseGhost, "gul_hayalet", ref changed);
            FillSprite(ref s.background, "arkaplan_susle", ref changed);

            var creams = new List<DecorateArtSettings.CreamArt>(s.creams ?? new DecorateArtSettings.CreamArt[0]);
            foreach ((string creamId, string file, string key) in CreamDefaults)
            {
                DecorateArtSettings.CreamArt entry = creams.Find(e => e != null && e.creamId == creamId);
                if (entry == null)
                {
                    entry = new DecorateArtSettings.CreamArt { creamId = creamId };
                    creams.Add(entry);
                    changed = true;
                }

                FillKey(ref entry.nameKey, key, ref changed);
                FillSprite(ref entry.icon, "krema_ikon_" + file, ref changed);
                FillSprite(ref entry.top, "krema_ust_" + file, ref changed);
                FillSprite(ref entry.rose, "gul_" + file, ref changed);
                FillSprite(ref entry.bag, "torba_" + file, ref changed);
            }

            var bases = new List<DecorateArtSettings.BaseArt>(s.bases ?? new DecorateArtSettings.BaseArt[0]);
            foreach ((string baseId, string file) in BaseDefaults)
            {
                DecorateArtSettings.BaseArt entry = bases.Find(e => e != null && e.baseId == baseId);
                if (entry == null)
                {
                    entry = new DecorateArtSettings.BaseArt { baseId = baseId };
                    bases.Add(entry);
                    changed = true;
                }

                FillSprite(ref entry.body, "pasta_yan_" + file, ref changed);
            }

            var boxes = new List<DecorateArtSettings.BoxArt>(s.boxes ?? new DecorateArtSettings.BoxArt[0]);
            foreach ((string boxId, string color) in BoxDefaults)
            {
                DecorateArtSettings.BoxArt entry = boxes.Find(e => e != null && e.boxId == boxId);
                if (entry == null)
                {
                    entry = new DecorateArtSettings.BoxArt { boxId = boxId };
                    boxes.Add(entry);
                    changed = true;
                }

                FillSprite(ref entry.back, $"kutu_{color}_arka", ref changed);
                FillSprite(ref entry.front, $"kutu_{color}_on", ref changed);
                FillSprite(ref entry.icon, $"kutu_{color}_ikon", ref changed);
            }

            var decorations = new List<DecorateArtSettings.DecorationArt>(s.decorations ?? new DecorateArtSettings.DecorationArt[0]);
            foreach (DecorationDefault d in DecorationDefaults)
            {
                DecorateArtSettings.DecorationArt entry = decorations.Find(e => e != null && (e.id == d.Id || e.DecorationId == d.Id));
                if (entry == null)
                {
                    entry = new DecorateArtSettings.DecorationArt { id = d.Id, scaleOnCake = d.Scale, pivotY = d.PivotY };
                    decorations.Add(entry);
                    changed = true;
                }

                if (entry.part == null && !string.IsNullOrEmpty(d.PartId))
                {
                    var part = AssetDatabase.LoadAssetAtPath<CakePartData>($"{PartFolder}/CakePart_{d.PartId}.asset");
                    if (part != null && part.type == CakePartType.Decoration && part.id == d.PartId)
                    {
                        entry.part = part;
                        changed = true;
                    }
                    else
                    {
                        Debug.LogWarning($"[DecorateUIBuilder] '{d.PartId}' süs parçası bulunamadı; '{d.Id}' şimdilik yalnızca görsel.");
                    }
                }

                FillKey(ref entry.nameKey, d.Key, ref changed);
                FillSprite(ref entry.icon, d.Icon, ref changed);
                if (!string.IsNullOrEmpty(d.OnCake))
                {
                    FillSprite(ref entry.onCake, d.OnCake, ref changed);
                }
            }

            if (changed)
            {
                s.creams = creams.ToArray();
                s.bases = bases.ToArray();
                s.decorations = decorations.ToArray();
                s.boxes = boxes.ToArray();
            }

            return changed;
        }

        private static void FillSprite(ref Sprite field, string file, ref bool changed)
        {
            if (field != null)
            {
                return;
            }

            Sprite sprite = CizimArt.SusleSprite(file);
            if (sprite != null)
            {
                field = sprite;
                changed = true;
            }
        }

        private static void FillKey(ref string field, string key, ref bool changed)
        {
            if (string.IsNullOrEmpty(field))
            {
                field = key;
                changed = true;
            }
        }

        // ------------------------------------------------------------------ Ortak kontroller

        /// <summary>Kontrollerin yerleşimi (tasarım alanı birimi, merkez 0,0). Çağıran ekran verir.</summary>
        public struct DecoratorLayout
        {
            public Vector2 CoverPosition;
            public Vector2 PipePosition;
            public Vector2 ToolSize;
            public Vector2 CreamPanelPosition;
            public Vector2 CreamPanelSize;
            public Vector2 DecorationPanelPosition;
            public Vector2 DecorationPanelSize;
            public Vector2 UndoPosition;
            public Vector2 ClearPosition;
            public Vector2 BottomButtonSize;

            // Süs ızgarasının sütun sayısı (0 = varsayılan 4) ve kart ölçeği (0 = 1). Dar ekranlar küçük kartla tek sıra kullanır.
            public int TileColumns;
            public float TileScale;
        }

        // ---- Ortak ölçüler (yalnızca yerleşim).
        private const float PanelBorder = 6f;
        private const float ToolBorder = 5f;
        private const float ToolIconSize = 52f;
        private const float ToolIconX = -92f;
        private static readonly Vector2 ToolLabelPosition = new Vector2(29f, 0f);
        private static readonly Vector2 ToolLabelSize = new Vector2(178f, 60f);
        private const float ToolFontSize = 30f;

        // Alet yazısı tek satırda bu puntoya kadar küçülür.
        private const float ToolMinFontSize = 16f;

        private const float PanelTitleHeight = 44f;
        private const float PanelTitleMargin = 24f;
        private const float PanelTitleFontSize = 28f;
        private const float PanelPadding = 16f;

        private const float CreamRowHeight = 58f;
        private const float CreamRowSpacing = 8f;
        private const float CreamRowBorder = 4f;
        private const float CreamIconSize = 50f;
        private const float CreamIconMargin = 18f;
        private const float CreamNameMargin = 20f;
        private const float CreamNameFontSize = 30f;

        private static readonly Vector2 TileSize = new Vector2(115f, 190f);
        private static readonly Vector2 TileSpacing = new Vector2(12f, 18f);
        private const int DefaultTileColumns = 4;
        private const float TileBorder = 4f;
        private const float TileIconY = 28f;
        private const float TileIconSize = 86f;
        private const float TileNameY = -58f;
        private static readonly Vector2 TileNameSize = new Vector2(108f, 60f);
        private const float TileNameFontSize = 22f;

        // Süs adı iki satıra kadar sarılır, sığmazsa bu puntoya kadar küçülür.
        private const float TileNameMinFontSize = 14f;

        private const float BottomBorder = 5f;
        private const float BottomFontSize = 28f;
        private const float UndoIconSize = 34f;
        private const float UndoIconX = -80f;

        private const string KeyCover = "kitchen.decorate.tool.cover";
        private const string KeyPipe = "kitchen.decorate.tool.pipe";
        private const string KeyCreamTitle = "kitchen.finish.cream_title";
        private const string KeyDecorationTitle = "kitchen.finish.topping_title";
        private const string KeyUndo = "kitchen.decorate.undo";
        private const string KeyClear = "kitchen.decorate.clear";

        /// <summary>
        /// CakeDecorator'ı ve kontrollerini group'a yerinde kurar. G25'ten kalan "Grid" (krema seçenek ızgarası) silinmez, kapatılır.
        /// </summary>
        public static CakeDecorator EnsureDecorator(RectTransform group, DecoratorLayout layout, CounterSettings s,
            CounterUIBuilder.Sprites sp, DecorateArtSettings art, ref bool changed)
        {
            CakeDecorator decorator = UIBuilderKit.EnsureComponent<CakeDecorator>(group.gameObject, ref changed);

            (Button cover, Image coverFill, Graphic coverLabel) = EnsureToolButton(group, "CoverButton", KeyCover, layout.CoverPosition,
                layout.ToolSize, art.coverIcon, s, sp, ref changed);
            (Button pipe, Image pipeFill, Graphic pipeLabel) = EnsureToolButton(group, "PipeButton", KeyPipe, layout.PipePosition,
                layout.ToolSize, art.pipeIcon, s, sp, ref changed);

            (RectTransform creamList, CreamListItem creamTemplate) = EnsureCreamPanel(group, layout, s, sp, ref changed);
            (RectTransform grid, DecorationTile tileTemplate) = EnsureDecorationPanel(group, layout, s, sp, ref changed);

            Button undo = EnsureBottomButton(group, "UndoButton", KeyUndo, layout.UndoPosition, layout.BottomButtonSize, s, sp,
                ref changed);
            Image undoIcon = UIBuilderShapes.EnsureImage(UIBuilderKit.FindChild(undo.transform, "Inner"), "Icon",
                new Vector2(UndoIconX, 0f), Vector2.one * UndoIconSize, art.undoIcon, Color.white, false, true, ref changed);
            CizimArt.Ensure(undoIcon, art.undoIcon, ref changed);
            Button clear = EnsureBottomButton(group, "ClearButton", KeyClear, layout.ClearPosition, layout.BottomButtonSize, s, sp,
                ref changed);

            var so = new SerializedObject(decorator);
            UIBuilderKit.EnsureReference(so, "art", art, ref changed);
            UIBuilderKit.EnsureReference(so, "coverButton", cover, ref changed);
            UIBuilderKit.EnsureReference(so, "pipeButton", pipe, ref changed);
            UIBuilderKit.EnsureReference(so, "coverFill", coverFill, ref changed);
            UIBuilderKit.EnsureReference(so, "pipeFill", pipeFill, ref changed);
            UIBuilderKit.EnsureReference(so, "coverLabel", coverLabel, ref changed);
            UIBuilderKit.EnsureReference(so, "pipeLabel", pipeLabel, ref changed);
            EnsureColor(so, "toolColor", s.trayColor, ref changed);
            EnsureColor(so, "toolSelectedColor", s.pinkColor, ref changed);
            EnsureColor(so, "toolTextColor", s.textColor, ref changed);
            EnsureColor(so, "toolSelectedTextColor", s.buttonTextColor, ref changed);
            UIBuilderKit.EnsureReference(so, "creamList", creamList, ref changed);
            UIBuilderKit.EnsureReference(so, "creamTemplate", creamTemplate, ref changed);
            UIBuilderKit.EnsureReference(so, "decorationGrid", grid, ref changed);
            UIBuilderKit.EnsureReference(so, "decorationTemplate", tileTemplate, ref changed);
            UIBuilderKit.EnsureReference(so, "undoButton", undo, ref changed);
            UIBuilderKit.EnsureReference(so, "clearButton", clear, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return decorator;
        }

        // Kenarlıklı alet düğmesi: dış görsel (kenar, dokunmayı alır), Inner (dolgu; seçilince CakeDecorator boyar), ikon, yazı.
        private static (Button, Image, Graphic) EnsureToolButton(RectTransform parent, string name, string key, Vector2 position,
            Vector2 size, Sprite icon, CounterSettings s, CounterUIBuilder.Sprites sp, ref bool changed)
        {
            Vector2 innerSize = size - Vector2.one * (ToolBorder * 2f);
            RectTransform tf = UIBuilderKit.EnsureChild(parent, name, () =>
            {
                RectTransform created = UIBuilderKit.CreateRect(parent, name, position, size);
                UIBuilderKit.AddSlicedImage(created.gameObject, sp.Rounded, s.trayBorderColor);
                RectTransform innerTf = UIBuilderKit.CreateRect(created, "Inner", Vector2.zero, innerSize);
                Image innerImage = UIBuilderKit.AddSlicedImage(innerTf.gameObject, sp.Rounded, s.trayColor);
                innerImage.raycastTarget = false;
                UIBuilderKit.AddButton(created.gameObject, innerImage);
                return created;
            }, ref changed);
            UIBuilderKit.EnsureRect(tf, position, size, ref changed);

            Image fill = UIBuilderShapes.EnsureImage(tf, "Inner", Vector2.zero, innerSize, sp.Rounded, s.trayColor, true, true,
                ref changed);
            Image iconImage = UIBuilderShapes.EnsureImage(fill.rectTransform, "Icon", new Vector2(ToolIconX, 0f),
                Vector2.one * ToolIconSize, icon, Color.white, false, true, ref changed);
            CizimArt.Ensure(iconImage, icon, ref changed);
            TMP_Text label = UIBuilderKit.EnsureText(fill.rectTransform, "Label", key, ToolLabelPosition, ToolLabelSize, ToolFontSize,
                s.textColor, TextAlignmentOptions.Center, ref changed);
            EnsureFit(label, ToolMinFontSize, ToolFontSize, false, ref changed);
            return (tf.GetComponent<Button>(), fill, label);
        }

        // Alt sıradaki beyaz düğme (Geri al, Temizle).
        private static Button EnsureBottomButton(RectTransform parent, string name, string key, Vector2 position, Vector2 size,
            CounterSettings s, CounterUIBuilder.Sprites sp, ref bool changed)
        {
            Button button = UIBuilderShapes.EnsureTextButton(parent, name, key, position, size, BottomBorder, BottomFontSize, sp.Rounded,
                s.trayBorderColor, s.trayColor, s.textColor, ref changed);
            Transform label = UIBuilderKit.FindChild(UIBuilderKit.FindChild(button.transform, "Inner"), "Label");
            if (label != null)
            {
                CizimArt.EnsureFontSize(label.GetComponent<TMP_Text>(), BottomFontSize, ref changed);
            }

            return button;
        }

        // "Kremalar" kutusu: başlık + dikey liste (satırlar çalışma zamanında şablondan kopyalanır).
        private static (RectTransform, CreamListItem) EnsureCreamPanel(RectTransform group, DecoratorLayout layout, CounterSettings s,
            CounterUIBuilder.Sprites sp, ref bool changed)
        {
            RectTransform inner = UIBuilderShapes.EnsureBorderedBox(group, "CreamPanel", layout.CreamPanelPosition, layout.CreamPanelSize,
                PanelBorder, sp.Rounded, s.trayBorderColor, s.trayColor, ref changed);
            Vector2 innerSize = inner.sizeDelta;
            EnsurePanelTitle(inner, KeyCreamTitle, innerSize, s, ref changed);

            // G25'teki seçenek ızgarası: silinmez, kapatılır.
            Transform legacyGrid = UIBuilderKit.FindChild(inner, "Grid");
            if (legacyGrid != null)
            {
                UIBuilderKit.EnsureActive(legacyGrid.gameObject, false, ref changed);
            }

            float listTop = innerSize.y * 0.5f - PanelTitleMargin - PanelTitleHeight;
            var listSize = new Vector2(innerSize.x - PanelPadding * 2f, listTop + innerSize.y * 0.5f - PanelPadding);
            var listPosition = new Vector2(0f, listTop - listSize.y * 0.5f);
            RectTransform list = UIBuilderKit.EnsureRectChild(inner, "List", listPosition, listSize, ref changed);
            VerticalLayoutGroup layoutGroup = UIBuilderKit.EnsureComponent<VerticalLayoutGroup>(list.gameObject, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.spacing, CreamRowSpacing, v => layoutGroup.spacing = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.childAlignment, TextAnchor.UpperCenter, v => layoutGroup.childAlignment = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.childControlWidth, true, v => layoutGroup.childControlWidth = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.childControlHeight, false, v => layoutGroup.childControlHeight = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.childForceExpandWidth, true, v => layoutGroup.childForceExpandWidth = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.childForceExpandHeight, false,
                v => layoutGroup.childForceExpandHeight = v);

            CreamListItem template = EnsureCreamTemplate(list, listSize.x, s, sp, ref changed);
            return (list, template);
        }

        // Satır şablonu: çerçeve (dış görsel, dokunmayı alır) > Inner (dolgu) > ikon (solda), tat adı. Kapalı kaydedilir.
        private static CreamListItem EnsureCreamTemplate(RectTransform list, float width, CounterSettings s, CounterUIBuilder.Sprites sp,
            ref bool changed)
        {
            var size = new Vector2(width, CreamRowHeight);
            RectTransform tf = UIBuilderKit.EnsureChild(list, "ItemTemplate", () =>
            {
                RectTransform created = UIBuilderKit.CreateRect(list, "ItemTemplate", Vector2.zero, size);
                created.gameObject.SetActive(false);
                return created;
            }, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, tf.sizeDelta.y, CreamRowHeight, v => tf.sizeDelta = new Vector2(tf.sizeDelta.x, v));

            Image frame = EnsureStretched(tf, sp.Rounded, s.trayColor, ref changed);
            Image fill = UIBuilderShapes.EnsureStretchedImage(tf, "Inner", CreamRowBorder, sp.Rounded, s.cardColor, true, false,
                ref changed);
            Button button = UIBuilderKit.EnsureComponent<Button>(tf.gameObject, ref changed);
            EnsureButtonTarget(button, frame, ref changed);

            var iconPosition = new Vector2(-width * 0.5f + CreamIconMargin + CreamIconSize * 0.5f, 0f);
            Image icon = UIBuilderShapes.EnsureImage(fill.rectTransform, "Icon", iconPosition, Vector2.one * CreamIconSize, sp.Circle,
                s.grayColor, false, true, ref changed);
            float nameLeft = iconPosition.x + CreamIconSize * 0.5f + CreamNameMargin;
            var nameSize = new Vector2(width * 0.5f - nameLeft - CreamNameMargin, CreamRowHeight - CreamRowBorder * 2f);
            TMP_Text name = UIBuilderKit.EnsureText(fill.rectTransform, "Name", string.Empty,
                new Vector2(nameLeft + nameSize.x * 0.5f, 0f), nameSize, CreamNameFontSize, s.textColor,
                TextAlignmentOptions.MidlineLeft, ref changed);

            CreamListItem item = UIBuilderKit.EnsureComponent<CreamListItem>(tf.gameObject, ref changed);
            var so = new SerializedObject(item);
            UIBuilderKit.EnsureReference(so, "button", button, ref changed);
            UIBuilderKit.EnsureReference(so, "frame", frame, ref changed);
            UIBuilderKit.EnsureReference(so, "icon", icon, ref changed);
            UIBuilderKit.EnsureReference(so, "nameText", name.GetComponent<LocalizedText>(), ref changed);
            EnsureColor(so, "frameColor", s.trayColor, ref changed);
            EnsureColor(so, "selectedFrameColor", s.greenColor, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        // "Süsler" kutusu: başlık + ızgara (kartlar çalışma zamanında şablondan kopyalanır). G25 ızgarası yeniden kullanılır.
        private static (RectTransform, DecorationTile) EnsureDecorationPanel(RectTransform group, DecoratorLayout layout,
            CounterSettings s, CounterUIBuilder.Sprites sp, ref bool changed)
        {
            RectTransform inner = UIBuilderShapes.EnsureBorderedBox(group, "ToppingPanel", layout.DecorationPanelPosition,
                layout.DecorationPanelSize, PanelBorder, sp.Rounded, s.trayBorderColor, s.trayColor, ref changed);
            Vector2 innerSize = inner.sizeDelta;
            EnsurePanelTitle(inner, KeyDecorationTitle, innerSize, s, ref changed);

            float gridTop = innerSize.y * 0.5f - PanelTitleMargin - PanelTitleHeight;
            var gridSize = new Vector2(innerSize.x - PanelPadding * 2f, gridTop + innerSize.y * 0.5f - PanelPadding);
            var gridPosition = new Vector2(0f, gridTop - gridSize.y * 0.5f);

            // Ölçekli ızgarada dikdörtgen ölçek oranında büyütülür; görünen alan kutuya sığar.
            float scale = layout.TileScale > 0f ? layout.TileScale : 1f;
            int columns = layout.TileColumns > 0 ? layout.TileColumns : DefaultTileColumns;
            RectTransform grid = UIBuilderKit.EnsureRectChild(inner, "Grid", gridPosition, gridSize / scale, ref changed);
            UIBuilderKit.EnsureScale(grid, Vector3.one * scale, ref changed);

            GridLayoutGroup layoutGroup = UIBuilderKit.EnsureComponent<GridLayoutGroup>(grid.gameObject, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.cellSize, TileSize, v => layoutGroup.cellSize = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.spacing, TileSpacing, v => layoutGroup.spacing = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.constraint, GridLayoutGroup.Constraint.FixedColumnCount,
                v => layoutGroup.constraint = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.constraintCount, columns, v => layoutGroup.constraintCount = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.startAxis, GridLayoutGroup.Axis.Horizontal,
                v => layoutGroup.startAxis = v);
            UIBuilderKit.SetIfDifferent(ref changed, layoutGroup.childAlignment, TextAnchor.UpperCenter,
                v => layoutGroup.childAlignment = v);

            DecorationTile template = EnsureTileTemplate(grid, s, sp, ref changed);
            return (grid, template);
        }

        // Kart şablonu: çerçeve (dokunmayı alır) > Inner (dolgu) > ikon (üstte), ad (altta). Kapalı kaydedilir.
        private static DecorationTile EnsureTileTemplate(RectTransform grid, CounterSettings s, CounterUIBuilder.Sprites sp,
            ref bool changed)
        {
            RectTransform tf = UIBuilderKit.EnsureChild(grid, "TileTemplate", () =>
            {
                RectTransform created = UIBuilderKit.CreateRect(grid, "TileTemplate", Vector2.zero, TileSize);
                created.gameObject.SetActive(false);
                return created;
            }, ref changed);

            Image frame = EnsureStretched(tf, sp.Rounded, s.trayBorderColor, ref changed);
            Image fill = UIBuilderShapes.EnsureStretchedImage(tf, "Inner", TileBorder, sp.Rounded, s.trayColor, true, false, ref changed);
            Button button = UIBuilderKit.EnsureComponent<Button>(tf.gameObject, ref changed);
            EnsureButtonTarget(button, frame, ref changed);

            Image icon = UIBuilderShapes.EnsureImage(fill.rectTransform, "Icon", new Vector2(0f, TileIconY), Vector2.one * TileIconSize,
                sp.Circle, s.grayColor, false, true, ref changed);
            TMP_Text name = UIBuilderKit.EnsureText(fill.rectTransform, "Name", string.Empty, new Vector2(0f, TileNameY), TileNameSize,
                TileNameFontSize, s.textColor, TextAlignmentOptions.Center, ref changed);
            EnsureFit(name, TileNameMinFontSize, TileNameFontSize, true, ref changed);

            DecorationTile tile = UIBuilderKit.EnsureComponent<DecorationTile>(tf.gameObject, ref changed);
            var so = new SerializedObject(tile);
            UIBuilderKit.EnsureReference(so, "button", button, ref changed);
            UIBuilderKit.EnsureReference(so, "frame", frame, ref changed);
            UIBuilderKit.EnsureReference(so, "icon", icon, ref changed);
            UIBuilderKit.EnsureReference(so, "nameText", name.GetComponent<LocalizedText>(), ref changed);
            EnsureColor(so, "frameColor", s.trayBorderColor, ref changed);
            EnsureColor(so, "selectedFrameColor", s.greenColor, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return tile;
        }

        // Sol üstte pembe başlık ("Kremalar", "Süsler").
        private static void EnsurePanelTitle(RectTransform inner, string key, Vector2 innerSize, CounterSettings s, ref bool changed)
        {
            var size = new Vector2(innerSize.x - PanelPadding * 2f, PanelTitleHeight);
            var position = new Vector2(0f, innerSize.y * 0.5f - PanelTitleMargin * 0.5f - PanelTitleHeight * 0.5f);
            TMP_Text title = UIBuilderKit.EnsureText(inner, "Title", key, position, size, PanelTitleFontSize, s.pinkBorderColor,
                TextAlignmentOptions.MidlineLeft, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, title.alignment, TextAlignmentOptions.MidlineLeft, v => title.alignment = v);
            UIBuilderKit.SetIfDifferent(ref changed, title.color, s.pinkBorderColor, v => title.color = v);
            CizimArt.EnsureFontSize(title, PanelTitleFontSize, ref changed);
        }

        // Kökün kendi görseli (çerçeve); yoksa eklenir. Tıklamayı bu alır.
        private static Image EnsureStretched(RectTransform tf, Sprite sprite, Color color, ref bool changed)
        {
            Image image = tf.GetComponent<Image>();
            if (image == null)
            {
                image = UIBuilderKit.AddSlicedImage(tf.gameObject, sprite, color);
                image.raycastTarget = true;
                changed = true;
            }

            return image;
        }

        private static void EnsureButtonTarget(Button button, Graphic target, ref bool changed)
        {
            if (button.targetGraphic == target)
            {
                return;
            }

            button.targetGraphic = target;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            changed = true;
        }

        /// <summary>
        /// Metin kutusuna sığsın: otomatik boyut açık, punto min–max arası. wrap false ise tek satırda küçülür,
        /// true ise önce satır sarılır. Var olan nesneye de uygulanır.
        /// </summary>
        public static void EnsureFit(TMP_Text text, float minSize, float maxSize, bool wrap, ref bool changed)
        {
            if (text == null)
            {
                return;
            }

            UIBuilderKit.SetIfDifferent(ref changed, text.enableAutoSizing, true, v => text.enableAutoSizing = v);
            if (!Mathf.Approximately(text.fontSizeMin, minSize))
            {
                text.fontSizeMin = minSize;
                changed = true;
            }

            if (!Mathf.Approximately(text.fontSizeMax, maxSize))
            {
                text.fontSizeMax = maxSize;
                changed = true;
            }

            UIBuilderKit.SetIfDifferent(ref changed, text.enableWordWrapping, wrap, v => text.enableWordWrapping = v);
            UIBuilderKit.SetIfDifferent(ref changed, text.overflowMode, TextOverflowModes.Overflow, v => text.overflowMode = v);
        }

        /// <summary>
        /// Kenarlıklı metin düğmesine (EnsureTextButton yapısı: kök kenar, Inner dolgu, Inner/Label) açık/kapalı renklerini
        /// süren ButtonStateColors ekler.
        /// </summary>
        public static void EnsureStateColors(Button button, Color border, Color fill, Color label, Color disabledBorder,
            Color disabledFill, Color disabledLabel, ref bool changed)
        {
            if (button == null)
            {
                return;
            }

            Transform inner = UIBuilderKit.FindChild(button.transform, "Inner");
            Transform labelTf = inner != null ? UIBuilderKit.FindChild(inner, "Label") : null;

            ButtonStateColors look = UIBuilderKit.EnsureComponent<ButtonStateColors>(button.gameObject, ref changed);
            var so = new SerializedObject(look);
            UIBuilderKit.EnsureReference(so, "button", button, ref changed);
            UIBuilderKit.EnsureReference(so, "border", button.GetComponent<Image>(), ref changed);
            UIBuilderKit.EnsureReference(so, "fill", inner != null ? inner.GetComponent<Image>() : null, ref changed);
            UIBuilderKit.EnsureReference(so, "label", labelTf != null ? labelTf.GetComponent<Graphic>() : null, ref changed);
            EnsureColor(so, "borderColor", border, ref changed);
            EnsureColor(so, "fillColor", fill, ref changed);
            EnsureColor(so, "labelColor", label, ref changed);
            EnsureColor(so, "disabledBorderColor", disabledBorder, ref changed);
            EnsureColor(so, "disabledFillColor", disabledFill, ref changed);
            EnsureColor(so, "disabledLabelColor", disabledLabel, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureColor(SerializedObject so, string property, Color value, ref bool changed)
        {
            SerializedProperty prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[DecorateUIBuilder] {so.targetObject.GetType().Name}.{property} alanı bulunamadı.", so.targetObject);
                return;
            }

            if (prop.colorValue != value)
            {
                prop.colorValue = value;
                changed = true;
            }
        }
    }
}
