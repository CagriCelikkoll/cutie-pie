using System;
using CutiePie.Core;
using CutiePie.Core.Editor;
using CutiePie.Core.Shop;
using CutiePie.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CutiePie.Core.Editor.CizimUiKit;
using Object = UnityEngine.Object;

namespace CutiePie.Kitchen.Editor
{
    /// <summary>
    /// Yalnızca editörde: Kitchen.unity'deki üst barı Giriş ekranının çizim diline göre kurar / günceller
    /// ("Cutie Pie/Mutfak/Üst Barı Kur"; batchmode: -executeMethod CutiePie.Kitchen.Editor.KitchenTopBarBuilder.Build).
    /// Değerler Data/Kitchen/KitchenTopBarStyle'dan; ortak görünüm onun referans verdiği ShopScreenStyle'dan, ölçüler Shop'un
    /// yerlesim.json'undan gelir. Tekrar çalıştırılabilir: objeler adla bulunur, yerinde düzenlenir; aynı girdiyle ikinci
    /// çalıştırma sahnede fark üretmez.
    /// Yerleşim (tasarım alanı 1920x1080): solda [yuvarlak Geri (daire_pembe + ikon_geri)] ["Mutfak" etiketi (panel_krem)]
    /// [Altın], sağda [Siparişler (buton_mint) + bekleyen sipariş rozeti (rozet_yesil)]. Altın solda durur: sağda, dolabın
    /// üstündeki aşçı balonuyla (16:9'da tasarımda x≈1080–1520, y≈50–150) çakışıyordu.
    /// TopBar kendi Canvas'ını (sıra 12) korur ve DesignAreaFitter ile Shop'taki gibi tasarım alanına ölçeklenir; öğeler
    /// TopBar/SafeArea'dadır (Left | Right): soldakiler sol üst, sağdakiler sağ üst köşeye bağlıdır.
    /// KitchenScreen'in Geri ve Siparişler butonları, altın (CurrencyDisplay) ve rozet (OrderCountBadge) silinmez, yerinde
    /// düzenlenir; bağlantıları korunur.
    /// Zemin: transparentBar açıksa bar zeminsizdir ve Pasta Dolabı'nın ekranı tam ekrandır (sahnedeki 0.88 değişikliği prefab
    /// değerine döner). Kapalıysa SafeArea'nın başında bir şerit (Strip) durur ve dolap şeridin altına sığdırılır.
    /// </summary>
    public static class KitchenTopBarBuilder
    {
        private const string MenuPath = "Cutie Pie/Mutfak/Üst Barı Kur";
        private const string ScenePath = "Assets/_Project/Scenes/Kitchen.unity";
        private const string StylePath = "Assets/_Project/Data/Kitchen/KitchenTopBarStyle.asset";

        // Shop'un yerlesim.json'undaki öğe adları (ölçülerin kaynağı).
        private const string ShopTitleName = "Oyun adı (sol üst)";
        private const string ShopGoldName = "Altın";
        private const string ShopUpgradesName = "Geliştirmeler butonu";
        private const string ShopSettingsName = "Ayarlar butonu";
        private const string ShopKitchenButtonName = "Mutfak";
        private const string ShopBadgeKey = "shop.kitchen_ready";

        // Oyuncuya görünen yazıların anahtarları (tr/en.altyapi.json).
        private const string TitleKey = "kitchen.title";
        private const string OrdersKey = "kitchen.orders";

        // Sahnedeki adlar.
        private const string SafeAreaName = "SafeArea";
        private const string StripName = "Strip";
        private const string TitlePillName = "TitlePill";
        private const string TitleName = "Title";
        private const string OldCoinIconName = "CoinIcon";

        [MenuItem(MenuPath)]
        private static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
        }

        /// <summary>Kitchen.unity'yi açar, üst barı kurar ve kaydeder.</summary>
        public static void Build()
        {
            var style = AssetDatabase.LoadAssetAtPath<KitchenTopBarStyle>(StylePath);
            if (style == null)
            {
                throw new InvalidOperationException($"[KitchenTopBarBuilder] {StylePath} yok.");
            }

            var ctx = new Context(nameof(KitchenTopBarBuilder), style.shopStyle);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var screen = Object.FindObjectOfType<KitchenScreen>(true);
            if (screen == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] Kitchen.unity'de KitchenScreen yok.");
            }

            var so = new SerializedObject(screen);
            var topBar = (GameObject)so.FindProperty("topBar").objectReferenceValue;
            var back = (Button)so.FindProperty("backButton").objectReferenceValue;
            var orders = (Button)so.FindProperty("ordersButton").objectReferenceValue;
            var cabinet = (CakeCabinetPanel)so.FindProperty("cabinet").objectReferenceValue;
            if (topBar == null || back == null || orders == null || cabinet == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] KitchenScreen bağlantıları (topBar, backButton, " +
                                                    "ordersButton, cabinet) eksik.");
            }

            BuildTopBar(ctx, style, topBar, back, orders);
            CizimUiKit.AddPressFeedback(back);
            CizimUiKit.AddPressFeedback(orders);
            FitCabinet(ctx, style, cabinet);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[KitchenTopBarBuilder] Kitchen.unity üst barı kuruldu.");
        }

        // ------------------------------------------------------------------ Üst bar

        private static void BuildTopBar(Context ctx, KitchenTopBarStyle style, GameObject topBar, Button back, Button orders)
        {
            // Eski düz pembe zemin kalkar (şerit seçilirse SafeArea'daki Strip çizer). Canvas ve GraphicRaycaster kalır.
            Image oldBackground = topBar.GetComponent<Image>();
            if (oldBackground != null)
            {
                Object.DestroyImmediate(oldBackground);
            }

            CanvasRenderer oldRenderer = topBar.GetComponent<CanvasRenderer>();
            if (oldRenderer != null)
            {
                Object.DestroyImmediate(oldRenderer);
            }

            // Shop'taki gibi tasarım alanına ölçeklenir; SafeArea güvenli alanın kenarlarına açılır (20:9'da tasarım alanından taşar).
            var fitter = topBar.GetOrAdd<DesignAreaFitter>();
            var fitterSo = new SerializedObject(fitter);
            fitterSo.FindProperty("designSize").vector2Value = ctx.DesignSize;
            fitterSo.ApplyModifiedPropertiesWithoutUndo();

            Transform areaTransform = topBar.transform.Find(SafeAreaName);
            if (areaTransform == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] TopBar/SafeArea yok.");
            }

            RectTransform area = Stretch(areaTransform.gameObject);
            var safeArea = area.gameObject.GetOrAdd<SafeArea>();
            var safeSo = new SerializedObject(safeArea);
            safeSo.FindProperty("edges").intValue = (int)SafeAreaEdges.Horizontal;
            safeSo.ApplyModifiedPropertiesWithoutUndo();

            // Ölçüler Shop'tan: kenar boşluğu oyun adının x'i, aralık iki yuvarlak buton arası, yükseklikler buton ve paneller.
            Box round = ctx.Ui(ShopSettingsName);
            Box upgrades = ctx.Ui(ShopUpgradesName);
            Box gold = ctx.Ui(ShopGoldName);
            Box shopKitchen = ctx.Ui(ShopKitchenButtonName);
            float margin = ctx.Ui(ShopTitleName).x;
            float spacing = round.x - (upgrades.x + upgrades.w);

            BuildStrip(ctx, style, area);

            // Sol: [Geri] ["Mutfak"] [Altın].
            var backBox = new Box { x = margin, y = round.y, w = round.w, h = round.h };
            BuildRoundButton(ctx, area, back, backBox, style.backBackground, style.backIcon);
            var titleBox = new Box { x = backBox.x + backBox.w + spacing, y = gold.y, w = style.titleWidth, h = gold.h };
            GameObject titlePill = BuildTitle(ctx, style, area, titleBox);

            // Sağ: [Siparişler].
            float ordersX = ctx.DesignSize.x - margin - style.ordersWidth;
            var ordersBox = new Box
            {
                x = ordersX, y = round.y, w = style.ordersWidth, h = round.h, arkaplan = shopKitchen.arkaplan,
                renk = shopKitchen.renk, boyut = style.ordersFontSize
            };
            TextMeshProUGUI ordersLabel = BuildTextButton(ctx, area, orders, ordersBox, OrdersKey);
            ordersLabel.transform.SetAsFirstSibling(); // rozet yazının üstünde çizilir
            AnchorRight(ctx, (RectTransform)orders.transform);

            CurrencyDisplay goldDisplay = area.GetComponentInChildren<CurrencyDisplay>(true);
            if (goldDisplay == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] TopBar/SafeArea'da altın (CurrencyDisplay) yok.");
            }

            Transform oldCoin = goldDisplay.transform.Find(OldCoinIconName);
            if (oldCoin != null)
            {
                Object.DestroyImmediate(oldCoin.gameObject);
            }

            goldDisplay.transform.SetParent(area, false);
            var goldBox = new Box { x = titleBox.x + titleBox.w + spacing, y = gold.y, w = gold.w, h = gold.h };
            BuildGold(ctx, goldDisplay.gameObject, goldBox, gold.arkaplan, gold.ikon);
            goldDisplay.transform.Find("Icon").SetSiblingIndex(0);
            goldDisplay.transform.Find("Amount").SetSiblingIndex(1);

            BuildBadge(ctx, style, orders);

            // Arkadan öne sıra.
            Transform strip = area.Find(StripName);
            Transform[] order = { strip, back.transform, titlePill.transform, goldDisplay.transform, orders.transform };
            int index = 0;
            foreach (Transform child in order)
            {
                if (child != null)
                {
                    child.SetSiblingIndex(index++);
                }
            }
        }

        // ---- İsteğe bağlı şerit (transparentBar kapalıyken): SafeArea'nın üstünde, tam genişlikte; tıklamayı keser.
        private static void BuildStrip(Context ctx, KitchenTopBarStyle style, RectTransform area)
        {
            Transform existing = area.Find(StripName);
            if (style.transparentBar)
            {
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                return;
            }

            Image strip = EnsureChild(area, StripName).GetOrAdd<Image>();
            strip.sprite = null;
            strip.type = Image.Type.Simple;
            strip.color = style.stripColor;
            strip.raycastTarget = true;
            RectTransform rt = strip.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, style.stripHeight);
            rt.localScale = Vector3.one;
        }

        // ---- "Mutfak" etiketi: sabit genişlikte panel_krem; yazı yüzün ortasında (alt gölge payının üstünde), sığmazsa küçülür.
        private static GameObject BuildTitle(Context ctx, KitchenTopBarStyle style, RectTransform area, Box box)
        {
            GameObject pill = EnsureChild(area, TitlePillName);
            Image panel = pill.GetOrAdd<Image>();
            SetSliced(ctx, panel, ctx.Sprite(style.titleBackground), new Vector2(box.w, box.h));
            panel.raycastTarget = false;
            Place(panel.rectTransform, box);

            // Eski başlık (LocalizedText'iyle) hapın içine taşınır.
            Transform titleTransform = area.Find(TitleName) ?? pill.transform.Find(TitleName);
            GameObject title = titleTransform != null ? titleTransform.gameObject : EnsureChild(pill.transform, TitleName);
            title.transform.SetParent(pill.transform, false);
            TextMeshProUGUI label = title.GetOrAdd<TextMeshProUGUI>();
            RectTransform rt = label.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(style.titlePadding, ShadowHeight(panel));
            rt.offsetMax = new Vector2(-style.titlePadding, 0f);
            rt.localScale = Vector3.one;
            StyleText(ctx, label, style.titleFontSize, style.titleTextColor, TextAlignmentOptions.Center, true);
            SetKey(label, TitleKey);
            return pill;
        }

        // ---- Bekleyen sipariş rozeti: Shop'taki rozetin çizimi (rozet_yesil), Siparişler butonunun sağ üst köşesinde.
        private static void BuildBadge(Context ctx, KitchenTopBarStyle style, Button orders)
        {
            var badge = orders.GetComponentInChildren<OrderCountBadge>(true);
            if (badge == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] Siparişler butonunda OrderCountBadge yok.");
            }

            Box shopBadge = ctx.Text(ShopBadgeKey);
            var so = new SerializedObject(badge);
            var border = (Image)so.FindProperty("borderImage").objectReferenceValue;
            var background = (Image)so.FindProperty("backgroundImage").objectReferenceValue;
            var settings = (OvenReadyBadgeSettings)so.FindProperty("settings").objectReferenceValue;
            if (border == null || background == null || settings == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] Rozetin borderImage / backgroundImage / settings " +
                                                    "bağlantısı eksik.");
            }

            // Çizim layout dışı iç zemine (Inner) konur: hapın Image'ındaki geniş çizim (496 px) yerleşime en az genişlik olarak
            // katılır ve yalnızca sayı gösteren hapı gereksiz genişletirdi. Hap çizimsiz ve saydamdır; genişliği yazıdan gelir.
            border.sprite = null;
            border.type = Image.Type.Simple;
            EditorUtility.SetDirty(border);
            background.sprite = ctx.Sprite(shopBadge.arkaplan);
            background.type = Image.Type.Sliced;
            EditorUtility.SetDirty(background);

            // Rozet çiziminin kendi zemini ve kenarı var: kenar görünmez, iç zemin beyaz (çizim boyanmaz).
            float height = style.badgeHeight;
            settings.backgroundColor = Color.white;
            settings.borderColor = Color.clear;
            settings.borderWidth = 0f;
            settings.height = height;
            settings.horizontalPadding = height * 0.5f; // yuvarlak uçların yarıçapı kadar
            settings.labelBottomPadding = CountBadge.FaceShadowHeight(background.sprite.border, height);
            settings.fontSize = style.badgeFontSize;
            settings.textColor = ctx.ParseColor(shopBadge.renk);
            settings.font = ctx.Style.font;
            settings.bold = ctx.Style.bold;
            settings.horizontalAnchor = 1f;
            settings.insetFromButtonRight = style.badgeInsetFromRight;
            settings.offsetFromButtonTop = style.badgeOffsetFromTop;
            EditorUtility.SetDirty(settings);
        }

        // ------------------------------------------------------------------ Pasta Dolabı

        // Şeffaf barda dolap tam ekrandır (prefab değeri; sahnedeki değişiklik geri alınır). Şeritte şeridin altına sığdırılır.
        private static void FitCabinet(Context ctx, KitchenTopBarStyle style, CakeCabinetPanel cabinet)
        {
            var content = (GameObject)new SerializedObject(cabinet).FindProperty("content").objectReferenceValue;
            if (content == null)
            {
                throw new InvalidOperationException("[KitchenTopBarBuilder] Pasta Dolabı'nın 'content' alanı atanmamış.");
            }

            var rt = (RectTransform)content.transform;
            float top = style.transparentBar ? 1f : 1f - style.stripHeight / ctx.DesignSize.y;

            if (PrefabUtility.IsPartOfPrefabInstance(rt))
            {
                var rtSo = new SerializedObject(rt);
                PrefabUtility.RevertPropertyOverride(rtSo.FindProperty("m_AnchorMax"), InteractionMode.AutomatedAction);
            }

            if (!Mathf.Approximately(rt.anchorMax.y, top))
            {
                rt.anchorMax = new Vector2(rt.anchorMax.x, top);
                EditorUtility.SetDirty(rt);
            }
        }
    }
}
