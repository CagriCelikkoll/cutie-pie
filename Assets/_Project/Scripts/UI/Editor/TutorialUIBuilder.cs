using System;
using System.Collections.Generic;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.Salon;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: G34 ilk açılış rehberinin prefab'larını kurar / günceller. Tekrar çalıştırılabilir; prefab'lar
    /// yerinde güncellenir (UIBuilderKit.UpdatePrefabInPlace: fileID'ler korunur, değişiklik yoksa kaydedilmez).
    /// "Cutie Pie/UI/Rehber Prefab'larını Kur":
    /// - Prefabs/UI/TutorialOverlay.prefab: karartma, çerçeve, ok, aşçı + balon, "Atla" (kendi Canvas'ı, sıralama 50).
    /// - Prefabs/UI/ShopTutorial.prefab: Pastane rehberi (ScreenTutorial + katman). Shop.unity'ye bu menü eklemez;
    ///   ShopSceneBuilder EnsureShopTutorial(cashier, kitchen) çağırarak ekler ve düğmeleri bağlar.
    /// - Prefabs/UI/SalonTutorial.prefab: Salon rehberi (ScreenTutorial + SalonTutorial + katman).
    /// - CakeCabinetPanel.prefab ve OrderBoard.prefab: içlerine "Tutorial" (ScreenTutorial + iç içe katman) eklenir ve panele
    ///   bağlanır. OrderUIBuilder panoyu baştan kurduğunda rehberi yeniden ekler (PatchOrderBoard).
    /// - SettingsPanel.prefab: "Rehberi yeniden göster" butonu (SettingsUIBuilder da baştan kurarken ekler).
    /// "Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle": Salon.unity'ye SalonTutorial örneğini koyar, sahne bağlantılarını yapar
    /// (G40: masa yöneticisi, tepsi/tabak yığını, tezgâh, vitrin, içecek rafı, çöp kutusu).
    /// "Cutie Pie/Rehber/Rehberi Sıfırla": tüm rehberleri yeniden gösterilecek hâle getirir (PlayerPrefs).
    /// Renkler RoundEndSettings'ten okunur; buradaki sayılar yalnızca yerleşimdir (1920x1080 referans).
    /// </summary>
    public static class TutorialUIBuilder
    {
        private const string PrefabsMenu = "Cutie Pie/UI/Rehber Prefab'larını Kur";
        private const string SalonMenu = "Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle";
        private const string ResetMenu = "Cutie Pie/Rehber/Rehberi Sıfırla";

        private const string OverlayPath = UIBuilderKit.PrefabFolder + "/TutorialOverlay.prefab";
        private const string ShopTutorialPath = UIBuilderKit.PrefabFolder + "/ShopTutorial.prefab";
        private const string SalonTutorialPath = UIBuilderKit.PrefabFolder + "/SalonTutorial.prefab";
        private const string SettingsPanelPath = UIBuilderKit.PrefabFolder + "/SettingsPanel.prefab";
        private const string CabinetPanelPath = UIBuilderKit.KitchenPrefabFolder + "/CakeCabinetPanel.prefab";
        private const string OrderBoardPath = UIBuilderKit.KitchenPrefabFolder + "/OrderBoard.prefab";
        private const string SalonScenePath = "Assets/_Project/Scenes/Salon.unity";

        // Mutfakta en üstteki katman mağazadır (20); rehber hepsinin üstünde.
        private const int OverlaySortingOrder = 50;

        private const string OverlayChildName = "TutorialOverlay";
        private const string HolderChildName = "Tutorial";

        // ---- Yerleşim (referans piksel)
        private static readonly Vector2 ArrowSize = new Vector2(96f, 96f);

        // Vurgu halkası ve deliğin köşeleri: 128x128 şekil dokusu (UIBuilderShapes), 9-slice; 1 doku pikseli = 1 referans piksel.
        private const string RingSpritePath = UIBuilderShapes.PlaceholderFolder + "/TutorialRing.png";
        private const string HoleCornersSpritePath = UIBuilderShapes.PlaceholderFolder + "/TutorialHoleCorners.png";
        private const float ShapeTextureSize = 128f;
        private const float CornerRadius = 32f;
        private const float RingThickness = 8f;
        private const float CornerSliceBorder = CornerRadius + 2f;

        private static readonly Vector2 GuideSize = new Vector2(860f, 340f);
        private static readonly Vector2 ChefPosition = new Vector2(-330f, 20f);
        private static readonly Vector2 ChefSize = new Vector2(240f, 320f);
        private const float ChefScale = 0.8f;

        // Tezgâhtaki aşçıyla aynı birleşim (CounterUIBuilder): el sallayan gövde + kafa.
        private static readonly Vector2 ChefBodyPosition = new Vector2(4f, -109.5f);
        private static readonly Vector2 ChefBodySize = new Vector2(324f, 231f);
        private static readonly Vector2 ChefHeadPosition = new Vector2(-5f, 41.5f);
        private static readonly Vector2 ChefHeadSize = new Vector2(234f, 199f);

        private static readonly Vector2 BubblePosition = new Vector2(110f, 20f);
        private static readonly Vector2 BubbleSize = new Vector2(620f, 230f);
        private const float BubbleBorder = 10f;
        private static readonly Vector2 TailPosition = new Vector2(-200f, 0f);
        private static readonly Vector2 TailSize = new Vector2(46f, 46f);
        private const float TailAngle = 45f;
        private static readonly Vector2 TextPosition = new Vector2(0f, 18f);
        private static readonly Vector2 TextSize = new Vector2(560f, 150f);
        private const float TextFontSize = 40f;
        private static readonly Vector2 HintPosition = new Vector2(0f, -82f);
        private static readonly Vector2 HintSize = new Vector2(560f, 40f);
        private const float HintFontSize = 26f;

        // "Atla": sağ alt köşe (güvenli alanın içinde).
        private static readonly Vector2 SkipAnchor = new Vector2(1f, 0f);
        private static readonly Vector2 SkipOffset = new Vector2(-28f, 24f);
        private static readonly Vector2 SkipSize = new Vector2(220f, 84f);

        // Basma efekti düğmeyi ortasından küçültür; köşe pivotunda dokunma alanı kayardı.
        private static readonly Vector2 SkipPivot = new Vector2(0.5f, 0.5f);
        private const float SkipFontSize = 38f;

        // Ayarlar kartında dil butonları ile Kapat arasındaki boşluk.
        private static readonly Vector2 ReplayButtonPosition = new Vector2(0f, -140f);
        private static readonly Vector2 ReplayButtonSize = new Vector2(620f, 96f);
        private const float ReplayFontSize = 38f;

        // ---- Yerelleştirme anahtarları (tr/en.oynanis.json)
        private const string KeySkip = "tutorial.skip";
        private const string KeyTapHint = "tutorial.tap_hint";
        private const string KeyReplay = "settings.replay_tutorial";

        /// <summary>Tek balonun kurulum tanımı.</summary>
        private readonly struct StepDef
        {
            public readonly string Key;
            public readonly Object[] Targets;
            public readonly bool Optional;
            public readonly string EmptyKey;
            public readonly bool Group;
            public readonly TutorialArrowSide Arrow;
            public readonly bool WaitForAction;

            public StepDef(string key, Object[] targets = null, bool optional = false, string emptyKey = null, bool group = false,
                TutorialArrowSide arrow = TutorialArrowSide.Auto, bool waitForAction = false)
            {
                Key = key;
                Targets = targets ?? Array.Empty<Object>();
                Optional = optional;
                EmptyKey = emptyKey ?? string.Empty;
                Group = group;
                Arrow = arrow;
                WaitForAction = waitForAction;
            }
        }

        // ------------------------------------------------------------------ Menüler

        [MenuItem(PrefabsMenu)]
        private static void BuildPrefabsFromMenu()
        {
            BuildPrefabs();
            Debug.Log("[TutorialUIBuilder] Rehber prefab'ları kuruldu. Sıradaki: 'Cutie Pie/Salon/Rehberi Salon Sahnesine Ekle'. " +
                      "Pastane için ShopSceneBuilder'a EnsureShopTutorial satırı eklenmeli.");
        }

        [MenuItem(ResetMenu)]
        private static void ResetFromMenu()
        {
            TutorialProgress.ResetAll();
            Debug.Log("[TutorialUIBuilder] Tüm rehberler sıfırlandı; ekranlar bir sonraki açılışta rehberi gösterecek.");
        }

        /// <summary>Tüm rehber prefab'larını kurar ve panellere bağlar.</summary>
        public static void BuildPrefabs()
        {
            UIBuilderKit.EnsureFolder(UIBuilderKit.PrefabFolder);
            GameObject overlay = BuildOverlayPrefab();

            UIBuilderKit.UpdatePrefabInPlace(ShopTutorialPath, "ShopTutorial", root =>
            {
                bool changed = false;
                EnsureTutorial(root, overlay, TutorialIds.Shop, true, ShopSteps(null, null), false, ref changed);
                return changed;
            });

            UIBuilderKit.UpdatePrefabInPlace(SalonTutorialPath, "SalonTutorial", root =>
            {
                bool changed = false;
                ScreenTutorial tutorial = EnsureTutorial(root, overlay, TutorialIds.Salon, false, SalonSteps(), false, ref changed);
                SalonTutorial salon = UIBuilderKit.EnsureComponent<SalonTutorial>(root, ref changed);
                var so = new SerializedObject(salon);
                UIBuilderKit.EnsureReference(so, "tutorial", tutorial, ref changed);
                so.ApplyModifiedPropertiesWithoutUndo();
                return changed;
            });

            PatchCabinetPanel();
            PatchOrderBoard();
            PatchSettingsPanel();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Balonlar

        private static StepDef[] ShopSteps(Object cashier, Object kitchen) => new[]
        {
            new StepDef("tutorial.shop.1"),
            new StepDef("tutorial.shop.2", Targets(cashier)),
            new StepDef("tutorial.shop.3", Targets(kitchen)),
        };

        // G40: hedefler çalışma anında SalonTutorial'dan gelir; sıra SalonTutorial.Step* sabitleriyle aynıdır.
        // İlk altı balon eylem bekler (oyuncu doğru yeri sürükleyince geçilir), sonuncusu dokunmayla kapanır.
        private static StepDef[] SalonSteps() => new[]
        {
            new StepDef("tutorial.salon.tray", waitForAction: true),
            new StepDef("tutorial.salon.plate", waitForAction: true),
            new StepDef("tutorial.salon.cake", waitForAction: true),
            new StepDef("tutorial.salon.drink", waitForAction: true),
            new StepDef("tutorial.salon.deliver", waitForAction: true),
            new StepDef("tutorial.salon.wrong", waitForAction: true),
            new StepDef("tutorial.salon.done"),
        };

        // Fırın şeridinin hedefi şeridin görünen kutusudur (fırın boşken kapalı): o zaman son balon vurgusuz, boş-şerit
        // metniyle gösterilir.
        // G37: seçim yokken "Pastayı yap" butonu gizlidir; 2. balon önce kartlara bakar (ok ilk görünen hedefe), buton
        // görünürse o da ayrı delik alır. Katman gizli hedefleri zaten atlar.
        private static StepDef[] CabinetSteps(Object cards, Object makeButton, Object ovenStripBox) => new[]
        {
            new StepDef("tutorial.cabinet.1", Targets(cards)),
            new StepDef("tutorial.cabinet.2", Targets(cards, makeButton)),
            new StepDef("tutorial.cabinet.3", Targets(ovenStripBox), emptyKey: "tutorial.cabinet.3_empty"),
        };

        // Hedefler çalışma anında OrderBoard'dan gelir (ilk fiş, geri sayım kartı). Kartlar alt alta dizildiği için ok sağda.
        private static StepDef[] OrderSteps() => new[]
        {
            new StepDef("tutorial.orders.1", arrow: TutorialArrowSide.Right),
            new StepDef("tutorial.orders.2", arrow: TutorialArrowSide.Right),
            new StepDef("tutorial.orders.3", optional: true, arrow: TutorialArrowSide.Right),
        };

        private static Object[] Targets(Object target) =>
            target != null ? new[] { (Object)ToTransform(target) } : Array.Empty<Object>();

        // Birden çok hedef (sıra önemli: ok ilk görünen hedefe bakar); boş olanlar atlanır.
        private static Object[] Targets(Object first, Object second)
        {
            var list = new List<Object>(2);
            foreach (Object target in new[] { first, second })
            {
                Transform tf = target != null ? ToTransform(target) : null;
                if (tf != null)
                {
                    list.Add(tf);
                }
            }

            return list.ToArray();
        }

        private static Transform ToTransform(Object target) =>
            target is Component component ? component.transform : target is GameObject go ? go.transform : null;

        // ------------------------------------------------------------------ Katman prefab'ı

        private static GameObject BuildOverlayPrefab() =>
            UIBuilderKit.UpdatePrefabInPlace(OverlayPath, "TutorialOverlay", root =>
            {
                bool changed = false;
                EnsureOverlay(root, ref changed);
                return changed;
            });

        private static void EnsureOverlay(GameObject root, ref bool changed)
        {
            RoundEndSettings ui = UIBuilderKit.GetOrCreateSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();
            Sprite circle = UIBuilderKit.GetOrCreateCircleSprite();
            Sprite arrowSprite = UIBuilderKit.GetOrCreateArrowSprite();

            Canvas canvas = root.GetComponent<Canvas>();
            if (canvas == null)
            {
                UIBuilderKit.SetupCanvas(root, OverlaySortingOrder);
                changed = true;
            }
            else
            {
                UIBuilderKit.SetIfDifferent(ref changed, canvas.sortingOrder, OverlaySortingOrder, v => canvas.sortingOrder = v);
            }

            TutorialOverlay overlay = UIBuilderKit.EnsureComponent<TutorialOverlay>(root, ref changed);
            RectTransform content = UIBuilderKit.EnsureStretchedChild(root.transform, "Content", ref changed);

            // Karartma kutuları: yerleşimi çalışma anında TutorialOverlay verir.
            RectTransform dimTop = EnsureDim(content, "DimTop", ui, ref changed);
            RectTransform dimBottom = EnsureDim(content, "DimBottom", ui, ref changed);
            RectTransform dimLeft = EnsureDim(content, "DimLeft", ui, ref changed);
            RectTransform dimRight = EnsureDim(content, "DimRight", ui, ref changed);

            // Deliğin köşelerini yuvarlatan karartma (yalnızca köşe yaylarının dışı dolu).
            Image holeCorners = UIBuilderShapes.EnsureImage(content, "HoleCorners", Vector2.zero, Vector2.zero, null, ui.dimColor,
                true, true, ref changed);
            EnsureSliced(holeCorners, GetOrCreateHoleCornersSprite(), ref changed);

            // Görünmez, tam ekran dokunma alanı: alttaki ekrana dokunulmaz, dokununca sonraki balon.
            Image tapImage = UIBuilderShapes.EnsureStretchedImage(content, "TapArea", 0f, null, Color.clear, false, true, ref changed);
            Button tapArea = tapImage.GetComponent<Button>();
            if (tapArea == null)
            {
                tapArea = tapImage.gameObject.AddComponent<Button>();
                tapArea.transition = Selectable.Transition.None;
                Navigation navigation = tapArea.navigation;
                navigation.mode = Navigation.Mode.None;
                tapArea.navigation = navigation;
                changed = true;
            }

            // Yuvarlak köşeli halka (köşe yarıçapı deliğinkiyle aynı).
            Image frame = UIBuilderShapes.EnsureImage(content, "Frame", Vector2.zero, Vector2.zero, null, ui.starFilledColor, true,
                true, ref changed);
            EnsureSliced(frame, GetOrCreateRingSprite(), ref changed);

            Image arrow = UIBuilderShapes.EnsureImage(content, "Arrow", Vector2.zero, ArrowSize, arrowSprite, ui.starFilledColor,
                false, true, ref changed);

            RectTransform guide = EnsureGuide(content, ui, rounded, circle, out TMP_Text bubbleText, out TMP_Text tapHint,
                ref changed);
            Button skip = EnsureSkipButton(content, ui, rounded, ref changed);

            UIBuilderShapes.EnsureSiblingOrder(content, ref changed, "DimTop", "DimBottom", "DimLeft", "DimRight", "HoleCorners",
                "TapArea", "Frame", "Arrow", "Guide", "SafeFrame");

            // İçerik kapalı kaydedilir; katman Awake'te de kapatır.
            UIBuilderKit.EnsureActive(content.gameObject, false, ref changed);

            var so = new SerializedObject(overlay);
            UIBuilderKit.EnsureReference(so, "content", content.gameObject, ref changed);
            UIBuilderKit.EnsureReference(so, "area", content, ref changed);
            UIBuilderKit.EnsureReference(so, "dimTop", dimTop, ref changed);
            UIBuilderKit.EnsureReference(so, "dimBottom", dimBottom, ref changed);
            UIBuilderKit.EnsureReference(so, "dimLeft", dimLeft, ref changed);
            UIBuilderKit.EnsureReference(so, "dimRight", dimRight, ref changed);
            UIBuilderKit.EnsureReference(so, "holeCorners", holeCorners.rectTransform, ref changed);
            UIBuilderKit.EnsureReference(so, "frame", frame, ref changed);
            UIBuilderKit.EnsureReference(so, "arrow", arrow.rectTransform, ref changed);
            UIBuilderKit.EnsureReference(so, "guide", guide, ref changed);
            UIBuilderKit.EnsureReference(so, "guideChef", UIBuilderKit.FindChild(guide, "Chef"), ref changed);
            UIBuilderKit.EnsureReference(so, "guideBubble", UIBuilderKit.FindChild(guide, "Bubble"), ref changed);
            UIBuilderKit.EnsureReference(so, "guideTail", UIBuilderKit.FindChild(guide, "BubbleTail"), ref changed);
            UIBuilderKit.EnsureReference(so, "bubbleText", bubbleText.GetComponent<LocalizedText>(), ref changed);
            UIBuilderKit.EnsureReference(so, "tapHint", tapHint != null ? tapHint.gameObject : null, ref changed);
            UIBuilderKit.EnsureReference(so, "tapArea", tapArea, ref changed);
            UIBuilderKit.EnsureReference(so, "skipButton", skip, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Yuvarlak köşe çizimleri

        // Halka: dış yuvarlak kutunun içi, iç (RingThickness kadar küçük, eş merkezli) yuvarlak kutunun dışı.
        private static Sprite GetOrCreateRingSprite() =>
            WithCornerBorder(UIBuilderShapes.GetOrCreateShapeSprite(RingSpritePath,
                (x, y) => InsideRounded(x, y, 0f, CornerRadius) && !InsideRounded(x, y, RingThickness, CornerRadius - RingThickness)));

        // Delik köşeleri: yalnızca köşe yaylarının dışı dolu; kenarlar ve orta saydam.
        private static Sprite GetOrCreateHoleCornersSprite() =>
            WithCornerBorder(UIBuilderShapes.GetOrCreateShapeSprite(HoleCornersSpritePath,
                (x, y) => !InsideRounded(x, y, inset: 0f, radius: CornerRadius)));

        // Dokunun kenarından inset kadar içerideki, köşe yarıçapı radius olan yuvarlak kutunun içinde mi.
        private static bool InsideRounded(float x, float y, float inset, float radius)
        {
            float low = inset + radius;
            float high = ShapeTextureSize - inset - radius;
            float dx = Mathf.Max(0f, Mathf.Max(low - x, x - high));
            float dy = Mathf.Max(0f, Mathf.Max(low - y, y - high));
            return dx * dx + dy * dy <= radius * radius;
        }

        // Şekil dokusu 9-slice kenarsız üretilir; köşe yayını kapsayan kenar burada verilir.
        private static Sprite WithCornerBorder(Sprite sprite)
        {
            if (sprite == null)
            {
                return null;
            }

            string path = AssetDatabase.GetAssetPath(sprite);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Vector4 border = Vector4.one * CornerSliceBorder;
            if (importer == null || importer.spriteBorder == border)
            {
                return sprite;
            }

            importer.spriteBorder = border;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void EnsureSliced(Image image, Sprite sprite, ref bool changed)
        {
            UIBuilderKit.SetIfDifferent(ref changed, image.sprite, sprite, v => image.sprite = v);
            UIBuilderKit.SetIfDifferent(ref changed, image.type, Image.Type.Sliced, v => image.type = v);
            UIBuilderKit.SetIfDifferent(ref changed, image.fillCenter, true, v => image.fillCenter = v);
            UIBuilderKit.SetIfDifferent(ref changed, image.pixelsPerUnitMultiplier, 1f, v => image.pixelsPerUnitMultiplier = v);
            UIBuilderKit.SetIfDifferent(ref changed, image.raycastTarget, false, v => image.raycastTarget = v);
        }

        private static RectTransform EnsureDim(RectTransform content, string name, RoundEndSettings ui, ref bool changed) =>
            UIBuilderShapes.EnsureImage(content, name, Vector2.zero, Vector2.zero, null, ui.dimColor, false, true, ref changed)
                .rectTransform;

        // Aşçı (solda) + konuşma balonu (sağda, sivri ucu aşçıya bakar).
        private static RectTransform EnsureGuide(RectTransform content, RoundEndSettings ui, Sprite rounded, Sprite circle,
            out TMP_Text bubbleText, out TMP_Text tapHint, ref bool changed)
        {
            RectTransform guide = UIBuilderKit.EnsureRectChild(content, "Guide", Vector2.zero, GuideSize, ref changed);

            RectTransform chef = UIBuilderKit.EnsureRectChild(guide, "Chef", ChefPosition, ChefSize, ref changed);
            UIBuilderKit.EnsureScale(chef, Vector3.one * ChefScale, ref changed);
            Image body = UIBuilderShapes.EnsureImage(chef, "Body", ChefBodyPosition, ChefBodySize, rounded, ui.cardColor, true, true,
                ref changed);
            Image head = UIBuilderShapes.EnsureImage(chef, "Head", ChefHeadPosition, ChefHeadSize, circle, ui.cardBorderColor, false,
                true, ref changed);
            CizimArt.Ensure(body, CizimArt.Kitchen("asci/asci_govde_el_sallar"), ref changed);
            CizimArt.Ensure(head, CizimArt.Kitchen("asci/asci_kafa"), ref changed);
            UIBuilderShapes.EnsureSiblingOrder(chef, ref changed, "Body", "Head");

            Image tail = UIBuilderShapes.EnsureImage(guide, "BubbleTail", TailPosition, TailSize, rounded, ui.cardBorderColor, true,
                true, ref changed);
            Quaternion tailRotation = Quaternion.Euler(0f, 0f, TailAngle);
            UIBuilderKit.SetIfDifferent(ref changed, tail.rectTransform.localRotation, tailRotation,
                v => tail.rectTransform.localRotation = v);

            RectTransform bubble = UIBuilderShapes.EnsureBorderedBox(guide, "Bubble", BubblePosition, BubbleSize, BubbleBorder,
                rounded, ui.cardBorderColor, ui.cardColor, ref changed);

            // Anahtarı her balonda TutorialOverlay verir (SetKey).
            bubbleText = UIBuilderKit.EnsureText(bubble, "Text", string.Empty, TextPosition, TextSize, TextFontSize, ui.textColor,
                TextAlignmentOptions.MidlineLeft, ref changed);
            // Eylem bekleyen balonda TutorialOverlay gizler.
            tapHint = UIBuilderKit.EnsureText(bubble, "TapHint", KeyTapHint, HintPosition, HintSize, HintFontSize, ui.versionTextColor,
                TextAlignmentOptions.BottomRight, ref changed, false);

            UIBuilderShapes.EnsureSiblingOrder(guide, ref changed, "Chef", "BubbleTail", "Bubble");
            return guide;
        }

        // "Atla": sağ üst köşede, güvenli alanın içinde (çentik altında kalmaz).
        private static Button EnsureSkipButton(RectTransform content, RoundEndSettings ui, Sprite rounded, ref bool changed)
        {
            RectTransform safeFrame = UIBuilderKit.EnsureStretchedChild(content, "SafeFrame", ref changed);
            UIBuilderKit.EnsureComponent<SafeArea>(safeFrame.gameObject, ref changed);

            RectTransform tf = UIBuilderKit.EnsureChild(safeFrame, "SkipButton",
                () => (RectTransform)UIBuilderKit.CreateButton(safeFrame, "SkipButton", KeySkip, Vector2.zero, SkipSize, SkipFontSize,
                    ui.closeButtonColor, rounded, ui).transform, ref changed);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchorMin, SkipAnchor, v => tf.anchorMin = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchorMax, SkipAnchor, v => tf.anchorMax = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.pivot, SkipPivot, v => tf.pivot = v);
            Vector2 position = SkipOffset + Vector2.Scale(SkipPivot - SkipAnchor, SkipSize);
            UIBuilderKit.SetIfDifferent(ref changed, tf.anchoredPosition, position, v => tf.anchoredPosition = v);
            UIBuilderKit.SetIfDifferent(ref changed, tf.sizeDelta, SkipSize, v => tf.sizeDelta = v);
            return tf.GetComponent<Button>();
        }

        // ------------------------------------------------------------------ Rehber tutucu

        /// <summary>
        /// holder'a ScreenTutorial, altına katmanın iç içe örneğini ekler ve balonları yazar.
        /// nestedCanvas: tutucu başka bir Canvas'ın içindeyse (dolap, pano) katman alt Canvas olarak hazırlanır.
        /// </summary>
        private static ScreenTutorial EnsureTutorial(GameObject holder, GameObject overlayAsset, string id, bool showOnStart,
            StepDef[] steps, bool nestedCanvas, ref bool changed)
        {
            TutorialOverlay overlay = EnsureOverlayInstance(holder.transform, overlayAsset, nestedCanvas, ref changed);
            ScreenTutorial tutorial = UIBuilderKit.EnsureComponent<ScreenTutorial>(holder, ref changed);

            var so = new SerializedObject(tutorial);
            EnsureString(so.FindProperty("tutorialId"), id, ref changed);
            EnsureBool(so.FindProperty("showOnStart"), showOnStart, ref changed);
            UIBuilderKit.EnsureReference(so, "overlay", overlay, ref changed);
            EnsureSteps(so.FindProperty("steps"), steps, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return tutorial;
        }

        private static TutorialOverlay EnsureOverlayInstance(Transform parent, GameObject overlayAsset, bool nestedCanvas,
            ref bool changed)
        {
            Transform existing = UIBuilderKit.FindChild(parent, OverlayChildName);
            GameObject instance;
            if (existing != null)
            {
                instance = existing.gameObject;
            }
            else
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(overlayAsset, parent);
                instance.name = OverlayChildName;
                if (nestedCanvas)
                {
                    UIBuilderKit.PrepareNestedCanvas(instance, OverlaySortingOrder);
                }

                changed = true;
            }

            Canvas canvas = instance.GetComponent<Canvas>();
            if (nestedCanvas && canvas != null)
            {
                UIBuilderKit.SetIfDifferent(ref changed, canvas.overrideSorting, true, v => canvas.overrideSorting = v);
                UIBuilderKit.SetIfDifferent(ref changed, canvas.sortingOrder, OverlaySortingOrder, v => canvas.sortingOrder = v);
            }

            return instance.GetComponent<TutorialOverlay>();
        }

        private static void EnsureSteps(SerializedProperty array, StepDef[] steps, ref bool changed)
        {
            if (array.arraySize != steps.Length)
            {
                array.arraySize = steps.Length;
                changed = true;
            }

            for (int i = 0; i < steps.Length; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                EnsureString(element.FindPropertyRelative("key"), steps[i].Key, ref changed);
                EnsureString(element.FindPropertyRelative("emptyKey"), steps[i].EmptyKey, ref changed);
                EnsureBool(element.FindPropertyRelative("optional"), steps[i].Optional, ref changed);
                EnsureBool(element.FindPropertyRelative("groupTargets"), steps[i].Group, ref changed);
                EnsureBool(element.FindPropertyRelative("waitForAction"), steps[i].WaitForAction, ref changed);
                SerializedProperty arrowSide = element.FindPropertyRelative("arrowSide");
                if (arrowSide.intValue != (int)steps[i].Arrow)
                {
                    arrowSide.intValue = (int)steps[i].Arrow;
                    changed = true;
                }

                EnsureObjectArray(element.FindPropertyRelative("targets"), steps[i].Targets, ref changed);
            }
        }

        private static void EnsureObjectArray(SerializedProperty array, Object[] values, ref bool changed)
        {
            if (array.arraySize != values.Length)
            {
                array.arraySize = values.Length;
                changed = true;
            }

            for (int i = 0; i < values.Length; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue != values[i])
                {
                    element.objectReferenceValue = values[i];
                    changed = true;
                }
            }
        }

        private static void EnsureString(SerializedProperty prop, string value, ref bool changed)
        {
            if (prop.stringValue != value)
            {
                prop.stringValue = value;
                changed = true;
            }
        }

        private static void EnsureBool(SerializedProperty prop, bool value, ref bool changed)
        {
            if (prop.boolValue != value)
            {
                prop.boolValue = value;
                changed = true;
            }
        }

        // ------------------------------------------------------------------ Panellere ekleme

        private static void PatchCabinetPanel()
        {
            if (!PrefabExists(CabinetPanelPath, "Pasta Dolabı Oluştur"))
            {
                return;
            }

            GameObject overlay = AssetDatabase.LoadAssetAtPath<GameObject>(OverlayPath);
            UIBuilderKit.UpdatePrefabInPlace(CabinetPanelPath, "CakeCabinetPanel", root =>
            {
                bool changed = false;
                var panel = root.GetComponent<CakeCabinetPanel>();
                if (panel == null)
                {
                    Debug.LogError($"[TutorialUIBuilder] '{CabinetPanelPath}' kökünde CakeCabinetPanel yok; rehber eklenmedi.");
                    return false;
                }

                var so = new SerializedObject(panel);

                // Şeridin kendisi hep açıktır; vurgu, fırın doluyken görünen kutusuna (CabinetOvenStrip.visual) bakar.
                var ovenStrip = so.FindProperty("ovenStrip").objectReferenceValue as CabinetOvenStrip;
                Object stripBox = ovenStrip != null
                    ? new SerializedObject(ovenStrip).FindProperty("visual").objectReferenceValue
                    : null;
                StepDef[] steps = CabinetSteps(so.FindProperty("scrollRect").objectReferenceValue,
                    so.FindProperty("makeButton").objectReferenceValue, stripBox != null ? stripBox : ovenStrip);

                // Dolabın aşçısının balonu: Screen/Content/Bubble (CakeCabinetUIBuilder).
                Transform screen = UIBuilderKit.FindChild(root.transform, "Screen");
                Transform design = screen != null ? UIBuilderKit.FindChild(screen, "Content") : null;
                Transform chefBubble = design != null ? UIBuilderKit.FindChild(design, "Bubble") : null;
                if (chefBubble == null)
                {
                    Debug.LogWarning("[TutorialUIBuilder] Dolapta Screen/Content/Bubble bulunamadı; rehber açıkken aşçı balonu gizlenmez.");
                }

                UIBuilderKit.EnsureReference(so, "chefBubble", chefBubble != null ? chefBubble.gameObject : null, ref changed);

                RectTransform holder = UIBuilderKit.EnsureStretchedChild(root.transform, HolderChildName, ref changed);
                ScreenTutorial tutorial = EnsureTutorial(holder.gameObject, overlay, TutorialIds.Cabinet, false, steps, true,
                    ref changed);
                UIBuilderShapes.EnsureLast(root.transform, HolderChildName, ref changed);

                UIBuilderKit.EnsureReference(so, "tutorial", tutorial, ref changed);
                so.ApplyModifiedPropertiesWithoutUndo();
                return changed;
            });
        }

        /// <summary>Sipariş panosuna rehberi ekler (OrderUIBuilder panoyu baştan kurduktan sonra da çağırır).</summary>
        public static void PatchOrderBoard()
        {
            if (!PrefabExists(OrderBoardPath, "Sipariş Ekranını Kur"))
            {
                return;
            }

            GameObject overlay = AssetDatabase.LoadAssetAtPath<GameObject>(OverlayPath);
            if (overlay == null)
            {
                overlay = BuildOverlayPrefab();
            }

            UIBuilderKit.UpdatePrefabInPlace(OrderBoardPath, "OrderBoard", root =>
            {
                bool changed = false;
                var board = root.GetComponent<OrderBoard>();
                if (board == null)
                {
                    Debug.LogError($"[TutorialUIBuilder] '{OrderBoardPath}' kökünde OrderBoard yok; rehber eklenmedi.");
                    return false;
                }

                RectTransform holder = UIBuilderKit.EnsureStretchedChild(root.transform, HolderChildName, ref changed);
                ScreenTutorial tutorial = EnsureTutorial(holder.gameObject, overlay, TutorialIds.Orders, false, OrderSteps(), true,
                    ref changed);
                UIBuilderShapes.EnsureLast(root.transform, HolderChildName, ref changed);

                var so = new SerializedObject(board);
                UIBuilderKit.EnsureReference(so, "tutorial", tutorial, ref changed);
                so.ApplyModifiedPropertiesWithoutUndo();
                return changed;
            });
        }

        private static void PatchSettingsPanel()
        {
            if (!PrefabExists(SettingsPanelPath, "Ayarlar Panelini Kur"))
            {
                return;
            }

            UIBuilderKit.UpdatePrefabInPlace(SettingsPanelPath, "SettingsPanel", root =>
            {
                bool changed = false;
                EnsureSettingsReplayButton(root, ref changed);
                return changed;
            });
        }

        /// <summary>Ayarlar kartına "Rehberi yeniden göster" butonunu ekler ve panele bağlar (SettingsUIBuilder da çağırır).</summary>
        internal static void EnsureSettingsReplayButton(GameObject root, ref bool changed)
        {
            var panel = root.GetComponent<SettingsPanel>();
            Transform content = UIBuilderKit.FindChild(root.transform, "Content");
            Transform card = content != null ? UIBuilderKit.FindChild(content, "Card") : null;
            Transform inner = card != null ? UIBuilderKit.FindChild(card, "Inner") : null;
            if (panel == null || inner == null)
            {
                Debug.LogError("[TutorialUIBuilder] SettingsPanel ya da Content/Card/Inner bulunamadı; rehber butonu eklenmedi.");
                return;
            }

            RoundEndSettings ui = UIBuilderKit.GetOrCreateSettings();
            Sprite rounded = UIBuilderKit.GetOrCreateRoundedSprite();
            Button button = UIBuilderKit.EnsureButton(inner, "ReplayTutorialButton", KeyReplay, ReplayButtonPosition,
                ReplayButtonSize, ReplayFontSize, ui.languageIdleColor, rounded, ui, ref changed);
            Transform label = UIBuilderKit.FindChild(button.transform, "Label");

            var so = new SerializedObject(panel);
            UIBuilderKit.EnsureReference(so, "replayTutorialButton", button, ref changed);
            UIBuilderKit.EnsureReference(so, "replayTutorialLabel", label != null ? label.GetComponent<LocalizedText>() : null,
                ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool PrefabExists(string path, string builderMenu)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                return true;
            }

            Debug.LogWarning($"[TutorialUIBuilder] '{path}' yok; önce 'Cutie Pie/UI/{builderMenu}' menüsünü çalıştırın. Rehber eklenmedi.");
            return false;
        }

        // ------------------------------------------------------------------ Salon sahnesi

        [MenuItem(SalonMenu)]
        private static void AddToSalonScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SalonTutorialPath);
            if (prefab == null)
            {
                BuildPrefabs();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SalonTutorialPath);
            }

            Scene scene = EditorSceneManager.OpenScene(SalonScenePath, OpenSceneMode.Single);
            var salon = Object.FindObjectOfType<SalonTutorial>(true);
            if (salon == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                salon = instance.GetComponent<SalonTutorial>();
            }

            // G40: her balonun yeri (tepsi ve tabak yığını, tezgâh, vitrin, içecek makineleri, çöp kutusu).
            ProductShelf cakeShelf = null;
            ProductShelf drinkShelf = null;
            foreach (ProductShelf shelf in Object.FindObjectsOfType<ProductShelf>(true))
            {
                if (shelf.Category == ProductCategory.Cake && cakeShelf == null)
                {
                    cakeShelf = shelf;
                }
                else if (shelf.Category == ProductCategory.Drink && drinkShelf == null)
                {
                    drinkShelf = shelf;
                }
            }

            var refs = new (string Property, Object Value)[]
            {
                ("tableManager", Object.FindObjectOfType<TableManager>(true)),
                ("trayStack", Object.FindObjectOfType<TrayStack>(true)),
                ("plateStack", Object.FindObjectOfType<PlateStack>(true)),
                ("prepCounter", Object.FindObjectOfType<PrepCounter>(true)),
                ("cakeShelf", cakeShelf),
                ("drinkShelf", drinkShelf),
                ("trashBin", Object.FindObjectOfType<TrashBin>(true)),
            };

            bool changed = false;
            var so = new SerializedObject(salon);
            foreach ((string property, Object value) in refs)
            {
                if (value == null)
                {
                    Debug.LogWarning($"[TutorialUIBuilder] Salon.unity'de '{property}' için nesne bulunamadı; o balonda vurgu olmaz.");
                }

                UIBuilderKit.EnsureReference(so, property, value, ref changed);
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = salon.gameObject;
            Debug.Log("[TutorialUIBuilder] Salon.unity'ye rehber eklendi ve bağlandı.", salon);
        }

        // ------------------------------------------------------------------ Pastane (altyapı builder'ı çağırır)

        /// <summary>
        /// Açık sahneye (Shop.unity) ShopTutorial.prefab örneğini koyar (zaten varsa yeniden kullanır) ve 2. ile 3. balonun
        /// hedeflerini "Dükkânı aç" ve "Mutfak" butonlarına bağlar. Sahneyi kirli işaretler; kaydetmek çağıranın işidir.
        /// ShopSceneBuilder.BuildCanvas'tan çağrılmak içindir. Prefab yoksa önce rehber prefab'larını kurar.
        /// </summary>
        public static void EnsureShopTutorial(Button cashierButton, Button kitchenButton)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopTutorialPath);
            if (prefab == null)
            {
                BuildPrefabs();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopTutorialPath);
            }

            if (prefab == null)
            {
                Debug.LogError("[TutorialUIBuilder] ShopTutorial.prefab kurulamadı; Pastane rehberi eklenmedi.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            ScreenTutorial tutorial = null;
            foreach (ScreenTutorial candidate in Object.FindObjectsOfType<ScreenTutorial>(true))
            {
                if (candidate.TutorialId == TutorialIds.Shop)
                {
                    tutorial = candidate;
                    break;
                }
            }

            if (tutorial == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                tutorial = instance.GetComponent<ScreenTutorial>();
            }

            bool changed = false;
            var so = new SerializedObject(tutorial);
            EnsureSteps(so.FindProperty("steps"), ShopSteps(cashierButton, kitchenButton), ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
