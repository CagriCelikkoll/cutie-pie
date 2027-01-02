using System.Collections.Generic;
using CutiePie.Core.Data;
using CutiePie.Core.Localization;
using CutiePie.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CutiePie.Salon.Editor
{
    /// <summary>
    /// Yalnızca editörde: Salon çizim paketini (Art/Cizim/Salon, G27) yerinde takar. Nesne silmez, fileID'ler korunur.
    /// Kural: yalnızca boş, yer tutucu (Placeholders) ya da eski Salon çizimi (SalonArt adları) değiştirilir; elle takılmış
    /// sprite'a dokunulmaz. Boyut ayarları yalnızca eski varsayılandaysa güncellenir. Değişiklik yoksa hiçbir şey kaydedilmez.
    /// </summary>
    public static partial class SalonSceneBuilder
    {
        private const string CizimSalon = "Assets/_Project/Art/Cizim/Salon/";
        private const string CizimSlices = "Assets/_Project/Art/Cizim/Mutfak/pastalar/";
        private const string CizimUi = "Assets/_Project/Art/Cizim/Giris/ui/";
        private const string PrepFrameName = "PrepCounterFrame";

        // Müşteri çizimi tuvalin yaklaşık yarısıdır; fişteki işaret kutusu buna göre büyütülür.
        private const float TicketMarkerArtSize = 1.1f;
        private const float PopupIconArtSize = 0.42f;

        // "Pasta kalmadı" balonu: her zamanki balondan biraz yüksek; üstte çarpılı pasta, altta yazı.
        // Balon kökü SalonSettings.orderBubbleScale (1.3) ile büyür; buradaki ölçüler ölçeksiz (yerel) değerlerdir.
        // Kutu ve yazı genişliği G46'da daraltıldı: 1.3 ölçekte sağ sütundaki balon kapıda bekleyen müşteriye binmesin
        // (dünyada 1.755 genişlik; kapı figürüyle ≈ 0.1 pay, yan yana iki çarpılı balon arası ≈ 0.58).
        private const string NoCakeName = "NoCake";
        private const string NoCakeKey = "salon.no_cake";
        private const float NoCakeIconSize = 0.6f;
        private const float NoCakeFontSize = 4f;
        private static readonly Vector3 NoCakeOffset = new Vector3(0f, 0.2f, 0f);
        private static readonly Vector2 NoCakeBoxSize = new Vector2(1.35f, 1.1f);
        private static readonly Vector3 NoCakeIconOffset = new Vector3(0f, 0.18f, 0f);
        // Çarpı çubuğu (G46): eskisinin (0.08) ≈ %65'i kalınlıkta, uçları yuvarlak (kapsül çizimi); renk SalonSettings.warningAccentColor.
        private static readonly Vector2 NoCakeCrossSize = new Vector2(0.65f, 0.052f);
        private static readonly Vector3 NoCakeLabelOffset = new Vector3(0f, -0.27f, 0f);
        private static readonly Vector2 NoCakeLabelSize = new Vector2(1.2f, 0.36f);

        // Vitrin sayı rozeti; eski değerler elle ayarlanmış yazıyı ayırt etmek içindir.
        // G46: yuvalar 1.3 aralıklı; 1.2 genişlikte yan rozetle arada 0.1 kalır.
        private const string CountBadgeName = "CountBadge";
        private static readonly Vector2 CountBadgeSize = new Vector2(1.2f, 0.5f);
        private const float OldShelfCountOffsetY = -0.65f;
        private const float OldShelfCountFontSize = 4.5f;

        // Vitrin ve içecek tezgâhının eski yükseklikleri (duraklat butonuna yer açmak için aşağı alındı).
        private const float OldShowcaseY = 3.6f;
        private const float OldDrinksY = 0.7f;

        // Masa sıralarının eski yükseklikleri (TableRowY ile aynı sıra).
        private static readonly float[] OldTableRowY = { 1.2f, -2.6f };

        // Bu görevden önceki giriş noktası; elle taşınmışsa dokunulmaz.
        private static readonly Vector3 OldEntrancePosition = new Vector3(8.8f, 4.4f, 0f);

        // 9-slice kenarları (Sol, Alt, Sağ, Üst; piksel). Fişin mandalı sol parçada kalır ki uzamasın.
        private static readonly (string path, Vector4 border)[] SliceBorders =
        {
            (CizimSalon + "paneller/icecek_tezgahi.png", new Vector4(50f, 50f, 50f, 50f)),
            (CizimSalon + "paneller/hazirlik_tezgahi.png", new Vector4(60f, 60f, 60f, 100f)),
            (CizimSalon + "hazirlik/siparis_fisi.png", new Vector4(205f, 40f, 40f, 50f)),
        };

        // Eski (Higgsfield) Salon görsellerinin son eksiz adları; bunların yerine çizim takılabilir.
        private static readonly HashSet<string> OldArtNames = new HashSet<string>
        {
            "salon_background", "customer_angry", "customer_happy", "customer_impatient", "cake_chocolate", "cake_strawberry",
            "drink_counter", "drink_lemonade", "drink_tea", "plate", "showcase_cabinet", "table_clean", "table_dirty",
            "trash_bin", "tray"
        };

        private readonly struct ProductArtFiles
        {
            public readonly string Id;
            public readonly string Icon;
            public readonly string Shelf;
            public readonly string Served;

            public ProductArtFiles(string id, string icon, string shelf, string served)
            {
                Id = id;
                Icon = icon;
                Shelf = shelf;
                Served = served;
            }
        }

        private static readonly ProductArtFiles[] ProductFiles =
        {
            new ProductArtFiles("cake_chocolate", CizimSlices + "dilim_cikolata.png", null, CizimSalon + "servis/tabak_dilim_cikolata.png"),
            new ProductArtFiles("cake_strawberry", CizimSlices + "dilim_cilek.png", null, CizimSalon + "servis/tabak_dilim_cilek.png"),
            new ProductArtFiles("drink_tea", CizimSalon + "servis/cay.png", CizimSalon + "hazirlik/cay_bardagi.png", CizimSalon + "servis/cay.png"),
            new ProductArtFiles("drink_lemonade", CizimSalon + "servis/limonata.png", CizimSalon + "hazirlik/limonata_surahisi.png", CizimSalon + "servis/limonata.png"),
        };

        [MenuItem(MenuRoot + "8 - Çizim Görsellerini Uygula")]
        private static void ApplyCizimFromMenu()
        {
            if (!IsSalonSceneOpen())
            {
                return;
            }

            Transform root = FindSalonRoot();
            if (root == null || root.Find("PrepArea") == null)
            {
                EditorUtility.DisplayDialog("Çizim Görselleri", "SalonRoot/PrepArea bulunamadı; önce 1–4. menü adımlarını çalıştırın.", "Tamam");
                return;
            }

            bool assets = ApplyCizimAssets();
            bool scene = ApplyCizimScene(root);
            if (scene)
            {
                EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            }

            Debug.Log(!assets && !scene
                ? "[SalonSceneBuilder] Çizim görselleri zaten güncel."
                : "[SalonSceneBuilder] Çizim görselleri uygulandı." + (scene ? " Sahneyi kaydetmeyi unutmayın (Ctrl+S)." : ""));
        }

        private static Transform FindSalonRoot()
        {
            foreach (GameObject go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == "SalonRoot")
                {
                    return go.transform;
                }
            }

            return null;
        }

        // ------------------------------------------------------------------ Varlıklar

        /// <summary>İçe aktarma ayarları, SalonSettings ve prefab'lar. Bir şey değiştiyse true.</summary>
        private static bool ApplyCizimAssets()
        {
            bool changed = CizimArtPostprocessor.EnsureUpToDate() > 0;
            foreach ((string path, Vector4 border) in SliceBorders)
            {
                changed |= EnsureBorder(path, border);
            }

            changed |= EnsureCizimSettings(GetOrCreateSettings());
            changed |= EditPrefab(TablePrefabPath, EnsureTableParts);
            changed |= EditPrefab(CustomerPrefabPath, EnsureCustomerBubble);
            changed |= EditPrefab(CustomerPrefabPath, EnsureNoCakeBubble);
            changed |= EditPrefab(OrderTicketPrefabPath, EnsureTicketArt);
            changed |= EditPrefab(GoldPopupPrefabPath, EnsurePopupIcon);
            changed |= EditPrefab(ShowcaseSlotPrefabPath, EnsureCountBadge);
            return changed;
        }

        private static bool EnsureBorder(string path, Vector4 border)
        {
            // Elle ayarlanmış kenar korunur.
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || importer.spriteBorder != Vector4.zero)
            {
                return false;
            }

            importer.spriteBorder = border;
            importer.SaveAndReimport();
            return true;
        }

        private static bool EnsureCizimSettings(SalonSettings s)
        {
            bool changed = false;
            EnsureSprite(ref s.backgroundSprite, CizimSalon + "katmanlar/01_salon_arkaplan.png", ref changed);
            EnsureSprite(ref s.showcaseCabinetSprite, CizimSalon + "paneller/vitrin_cercevesi.png", ref changed);
            EnsureSprite(ref s.drinkCounterSprite, CizimSalon + "paneller/icecek_tezgahi.png", ref changed);
            EnsureSprite(ref s.trashBinSprite, CizimSalon + "hazirlik/cop_kutusu.png", ref changed);
            EnsureSprite(ref s.traySprite, CizimSalon + "hazirlik/tepsi.png", ref changed);
            EnsureSprite(ref s.plateSprite, CizimSalon + "hazirlik/tabak.png", ref changed);
            EnsureSprite(ref s.trayStackSprite, CizimSalon + "hazirlik/tepsi_yigini.png", ref changed);
            EnsureSprite(ref s.plateStackSprite, CizimSalon + "hazirlik/tabak_yigini.png", ref changed);
            EnsureSprite(ref s.tableLockedSprite, CizimSalon + "masa/masa_kilitli.png", ref changed);
            EnsureSprite(ref s.chairSprite, CizimSalon + "masa/sandalye.png", ref changed);
            EnsureSprite(ref s.tableVaseSprite, CizimSalon + "servis/vazo.png", ref changed);
            EnsureSprite(ref s.tableDirtyOverlaySprite, CizimSalon + "servis/kirli_masa.png", ref changed);

            EnsureTableSprites(s, ref changed);
            EnsureCustomerLook(s, 0, "musteri_kiz", ref changed);
            EnsureCustomerLook(s, 1, "musteri_cocuk", ref changed);
            foreach (ProductArtFiles files in ProductFiles)
            {
                EnsureProductArt(s, files, ref changed);
            }

            // Eski görsellere göre verilmiş boyutlar; elle değiştirilmişse dokunulmaz.
            var defaults = ScriptableObject.CreateInstance<SalonSettings>();
            ReplaceOld(ref s.tableVisualSize, new Vector2(1.8f, 1.5f), defaults.tableVisualSize, ref changed);
            ReplaceOld(ref s.tableVisualBottomY, -0.55f, defaults.tableVisualBottomY, ref changed);
            ReplaceOld(ref s.customerVisualSize, new Vector2(1.8f, 1.9f), defaults.customerVisualSize, ref changed);
            ReplaceOld(ref s.customerVisualBottomY, -0.9f, defaults.customerVisualBottomY, ref changed);
            ReplaceOld(ref s.customerPatienceBarOffsetY, 1.2f, defaults.customerPatienceBarOffsetY, ref changed);
            ReplaceOld(ref s.customerBubbleOffsetY, 1.7f, defaults.customerBubbleOffsetY, ref changed);

            // G27 ilk kurulumundaki yükseklikler.
            ReplaceOld(ref s.customerPatienceBarOffsetY, 0.75f, defaults.customerPatienceBarOffsetY, ref changed);
            ReplaceOld(ref s.customerBubbleOffsetY, 1.25f, defaults.customerBubbleOffsetY, ref changed);
            Object.DestroyImmediate(defaults);

            if (changed)
            {
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssetIfDirty(s);
                Debug.Log("[SalonSceneBuilder] SalonSettings çizimleri güncellendi.", s);
            }

            return changed;
        }

        private static void EnsureTableSprites(SalonSettings s, ref bool changed)
        {
            string[] names = { "masa_pembe", "masa_mint", "masa_sari" };

            // Elle kısaltılmış/uzatılmış listeye eleman eklenmez; yalnızca boş liste kurulur.
            if (s.tableSprites.Count == 0)
            {
                foreach (string name in names)
                {
                    Sprite sprite = LoadCizim(CizimSalon + "masa/" + name + ".png");
                    if (sprite != null)
                    {
                        s.tableSprites.Add(sprite);
                        changed = true;
                    }
                }
            }
        }

        private static void EnsureCustomerLook(SalonSettings s, int index, string name, ref bool changed)
        {
            string path = CizimSalon + "musteri/" + name;
            Sprite normal = LoadCizim(path + ".png");
            if (normal == null)
            {
                return;
            }

            CustomerLook look = s.customerLooks.Find(l => l != null && l.normal == normal);
            if (look == null)
            {
                // Bu karakter elle listeden çıkarıldıysa (liste dolu) geri eklenmez.
                if (s.customerLooks.Count > index)
                {
                    return;
                }

                look = new CustomerLook { normal = normal };
                s.customerLooks.Add(look);
                changed = true;
            }

            EnsureSprite(ref look.happy, path + "_mutlu.png", ref changed);
            EnsureSprite(ref look.impatient, path + "_sabirsiz.png", ref changed);
            EnsureSprite(ref look.angry, path + "_kizgin.png", ref changed);
            EnsureSprite(ref look.sad, path + "_uzgun.png", ref changed);

            // musteri_kiz → yuru_kiz_1 / yuru_kiz_2
            string walk = CizimSalon + "musteri/" + name.Replace("musteri_", "yuru_");
            EnsureSprite(ref look.walk1, walk + "_1.png", ref changed);
            EnsureSprite(ref look.walk2, walk + "_2.png", ref changed);

            // Sabrı bitip giderken: yuru_kiz_uzgun_1 / yuru_kiz_uzgun_2
            EnsureSprite(ref look.sadWalk1, walk + "_uzgun_1.png", ref changed);
            EnsureSprite(ref look.sadWalk2, walk + "_uzgun_2.png", ref changed);
        }

        private static void EnsureProductArt(SalonSettings s, ProductArtFiles files, ref bool changed)
        {
            var product = AssetDatabase.LoadAssetAtPath<ProductData>($"{ProductDataFolder}/Product_{files.Id}.asset");
            if (product == null)
            {
                Debug.LogWarning($"[SalonSceneBuilder] '{files.Id}' ürünü bulunamadı; çizimi atanmadı.");
                return;
            }

            ProductArt art = s.productArts.Find(a => a != null && a.product == product);
            if (art == null)
            {
                art = new ProductArt { product = product };
                s.productArts.Add(art);
                changed = true;
            }

            EnsureSprite(ref art.icon, files.Icon, ref changed);
            EnsureSprite(ref art.servedSprite, files.Served, ref changed);
            if (files.Shelf != null)
            {
                EnsureSprite(ref art.shelfSprite, files.Shelf, ref changed);
            }
        }

        private static void EnsureSprite(ref Sprite field, string path, ref bool changed)
        {
            Sprite art = LoadCizim(path);
            if (art != null && field != art && IsReplaceable(field))
            {
                field = art;
                changed = true;
            }
        }

        private static void ReplaceOld(ref Vector2 field, Vector2 oldValue, Vector2 newValue, ref bool changed)
        {
            if (field == oldValue && field != newValue)
            {
                field = newValue;
                changed = true;
            }
        }

        private static void ReplaceOld(ref float field, float oldValue, float newValue, ref bool changed)
        {
            if (Mathf.Approximately(field, oldValue) && !Mathf.Approximately(field, newValue))
            {
                field = newValue;
                changed = true;
            }
        }

        private static Sprite LoadCizim(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"[SalonSceneBuilder] '{path}' bulunamadı; görsel değiştirilmedi.");
            }

            return sprite;
        }

        /// <summary>Boş, yer tutucu ya da eski Salon görseli mi? (Elle takılmış başka görseller korunur.)</summary>
        private static bool IsReplaceable(Sprite sprite)
        {
            if (sprite == null)
            {
                return true;
            }

            string path = AssetDatabase.GetAssetPath(sprite);
            return path.StartsWith(PlaceholderFolder + "/") ||
                   (path.StartsWith(ArtFolder + "/") && OldArtNames.Contains(SalonArtPostprocessor.GetBaseName(path)));
        }

        // ------------------------------------------------------------------ Prefab'lar

        private static bool EditPrefab(string path, System.Func<GameObject, bool> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                return false;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!edit(contents))
                {
                    return false;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, path);
                Debug.Log($"[SalonSceneBuilder] {path} güncellendi.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>Masa başı parçaları: sandalye ve masa üstü çizimleri (başta kapalı, görselleri Table çalışma anında verir).</summary>
        private static bool EnsureTableParts(GameObject table)
        {
            var so = new SerializedObject(table.GetComponent<Table>());
            bool changed = false;
            EnsureTablePart(table.transform, so, "Chair", "chair", SalonSortOrder.Chair, ref changed);
            EnsureTablePart(table.transform, so, "Vase", "vase", SalonSortOrder.TableItem, ref changed);
            EnsureTablePart(table.transform, so, "DirtyOverlay", "dirtyOverlay", SalonSortOrder.TableItem, ref changed);
            EnsureTablePart(table.transform, so, "ServedPlate", "servedPlate", SalonSortOrder.TableItem, ref changed);
            EnsureTablePart(table.transform, so, "ServedDrink", "servedDrink", SalonSortOrder.TableItemFront, ref changed);
            so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static void EnsureTablePart(Transform table, SerializedObject so, string name, string field, int order, ref bool changed)
        {
            Transform tf = table.Find(name);
            SpriteRenderer part = tf != null ? tf.GetComponent<SpriteRenderer>() : null;
            if (tf == null)
            {
                part = CreateSpriteChild(table, name, null, Vector2.one, Color.white, order);
                part.enabled = false;
                changed = true;
            }
            else if (part == null)
            {
                part = tf.gameObject.AddComponent<SpriteRenderer>();
                part.enabled = false;
                changed = true;
            }

            if (part.sortingOrder != order)
            {
                part.sortingOrder = order;
                changed = true;
            }

            SerializedProperty property = so.FindProperty(field);
            if (property.objectReferenceValue != part)
            {
                property.objectReferenceValue = part;
                changed = true;
            }
        }

        private static bool EnsureCustomerBubble(GameObject customer) =>
            PlaceSliced(FindRenderer(customer.transform, "OrderBubble/Bubble"), CizimUi + "panel_krem.png", BubbleSize, Vector2.zero);

        /// <summary>
        /// "Pasta kalmadı" balonu (OrderBubble/NoCake): kutu, pasta, üstünde çarpı ve "Kalmamış!" yazısı. Başta kapalıdır,
        /// OrderBubble.ShowNoCake açar. Zaten varsa dokunulmaz (elle yapılan ayar korunur).
        /// </summary>
        private static bool EnsureNoCakeBubble(GameObject customer)
        {
            OrderBubble bubble = customer.GetComponentInChildren<OrderBubble>(true);
            if (bubble == null || bubble.transform.Find(NoCakeName) != null)
            {
                return false;
            }

            Sprite square = GetOrCreatePlaceholderSprite(SquareSpritePath, false);
            Color accent = GetOrCreateSettings().warningAccentColor;
            Transform root = new GameObject(NoCakeName).transform;
            root.SetParent(bubble.transform, false);
            root.localPosition = NoCakeOffset;

            SpriteRenderer box = CreateSpriteChild(root, "Box", square, NoCakeBoxSize, BubbleColor, OrderOverlay);
            PlaceSliced(box, CizimUi + "panel_krem.png", NoCakeBoxSize, Vector2.zero);

            var iconSize = new Vector2(NoCakeIconSize, NoCakeIconSize);
            SpriteRenderer icon = CreateSpriteChild(root, "CakeIcon", square, iconSize, Color.white, OrderOverlayContent);
            icon.transform.localPosition = NoCakeIconOffset;
            AddFitter(icon, iconSize);

            foreach (float angle in new[] { 45f, -45f })
            {
                SpriteRenderer bar = CreateSpriteChild(root, angle > 0f ? "CrossA" : "CrossB", square, Vector2.one, accent,
                    OrderOverlayContent + 1);
                bar.transform.localPosition = NoCakeIconOffset;
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                ApplyCapsuleBar(bar, NoCakeCrossSize);
            }

            GameObject label = BuildSoldOutLabel(root, accent);
            label.name = "Label";
            label.transform.localPosition = NoCakeLabelOffset;
            label.SetActive(true);
            TextMeshPro text = label.GetComponent<TextMeshPro>();
            text.text = NoCakeKey;
            text.fontSizeMax = NoCakeFontSize;
            text.rectTransform.sizeDelta = NoCakeLabelSize;
            text.sortingOrder = OrderOverlayContent + 1;
            var labelSo = new SerializedObject(label.GetComponent<LocalizedText>());
            labelSo.FindProperty("key").stringValue = NoCakeKey;
            labelSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(bubble);
            so.FindProperty("panel").objectReferenceValue = FindRenderer(bubble.transform, "Bubble");
            so.FindProperty("noCakeRoot").objectReferenceValue = root.gameObject;
            so.FindProperty("noCakeIcon").objectReferenceValue = icon;
            so.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.SetActive(false);
            return true;
        }

        private static bool EnsureTicketArt(GameObject ticket)
        {
            bool changed = PlaceSliced(FindRenderer(ticket.transform, "Content/Paper"), CizimSalon + "hazirlik/siparis_fisi.png",
                TicketSize, Vector2.zero);

            // İşaretin kutusu yalnızca bir kez (fitter yokken) kurulur; görseli OrderTicket çalışma anında verir.
            SpriteRenderer marker = FindRenderer(ticket.transform, "Content/CustomerMarker");
            if (marker != null && marker.GetComponent<SpriteFitter>() == null)
            {
                AddFitter(marker, new Vector2(TicketMarkerArtSize, TicketMarkerArtSize));
                changed = true;
            }

            return changed;
        }

        private static bool EnsurePopupIcon(GameObject popup) =>
            PlaceFitted(FindRenderer(popup.transform, "Icon"), CizimUi + "ikon_altin.png",
                new Vector2(PopupIconArtSize, PopupIconArtSize));

        /// <summary>Vitrin yuvasında dilimin altındaki küçük sayı rozeti; sayı ve "Tükendi" rozetin içine iner.</summary>
        private static bool EnsureCountBadge(GameObject slot)
        {
            ShowcaseSlot component = slot.GetComponent<ShowcaseSlot>();
            if (component == null || LoadCizim(CizimUi + "panel_krem.png") == null)
            {
                return false;
            }

            bool changed = false;
            Transform badgeTf = slot.transform.Find(CountBadgeName);
            SpriteRenderer badge = badgeTf != null ? badgeTf.GetComponent<SpriteRenderer>() : null;
            if (badgeTf == null)
            {
                badge = CreateSpriteChild(slot.transform, CountBadgeName, null, Vector2.one, Color.white, SalonSortOrder.PrepFixture);
                changed = true;
            }

            changed |= PlaceSliced(badge, CizimUi + "panel_krem.png", CountBadgeSize, new Vector2(0f, ShelfCountOffsetY));

            var so = new SerializedObject(component);
            SerializedProperty property = so.FindProperty("countBadge");
            if (property.objectReferenceValue != badge)
            {
                property.objectReferenceValue = badge;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            changed |= MoveCountLabel(slot.transform.Find("Count"));
            changed |= MoveCountLabel(slot.transform.Find("SoldOut"));
            return changed;
        }

        // Yalnızca eski varsayılan konumdaki (ve puntodaki) yazı değişir; elle ayarlanmışsa dokunulmaz.
        private static bool MoveCountLabel(Transform label)
        {
            if (label == null || !label.TryGetComponent(out TMP_Text text))
            {
                return false;
            }

            bool changed = false;
            Vector2 position = text.rectTransform.anchoredPosition;
            ReplaceOld(ref position.y, OldShelfCountOffsetY, ShelfCountTextOffsetY, ref changed);
            text.rectTransform.anchoredPosition = position;
            if (!text.enableAutoSizing && Mathf.Approximately(text.fontSize, OldShelfCountFontSize))
            {
                text.fontSize = ShelfCountFontSize;
                changed = true;
            }

            return changed;
        }

        // ------------------------------------------------------------------ Sahne

        /// <summary>Salon sahnesindeki sabit görseller. Bir şey değiştiyse true (sahneyi kirletmek çağırana kalır).</summary>
        private static bool ApplyCizimScene(Transform root)
        {
            SalonSettings settings = GetOrCreateSettings();
            bool changed = false;

            Transform prepArea = root.Find("PrepArea");
            if (prepArea != null)
            {
                changed |= EnsureShelfPosition(prepArea, BoxCakeShowcase, OldShowcaseY);
                changed |= EnsureShelfPosition(prepArea, BoxDrinks, OldDrinksY);
                changed |= EnsurePrepFrame(prepArea);
                changed |= PlaceSliced(FindRenderer(prepArea, BoxCakeShowcase + "/" + PrepVisualName),
                    CizimSalon + "paneller/vitrin_cercevesi.png", FindPrepBox(BoxCakeShowcase).Size, Vector2.zero);
                changed |= PlaceSliced(FindRenderer(prepArea, BoxDrinks + "/" + PrepVisualName),
                    CizimSalon + "paneller/icecek_tezgahi.png", FindPrepBox(BoxDrinks).Size, Vector2.zero);
                changed |= PlaceFitted(FindRenderer(prepArea, BoxTrashBin + "/" + PrepVisualName),
                    CizimSalon + "hazirlik/cop_kutusu.png", FindPrepBox(BoxTrashBin).Size);

                foreach (string shelf in new[] { BoxCakeShowcase, BoxDrinks })
                {
                    changed |= EnsureArrow(FindRenderer(prepArea, shelf + "/PrevArrow/" + PrepVisualName), false);
                    changed |= EnsureArrow(FindRenderer(prepArea, shelf + "/NextArrow/" + PrepVisualName), true);
                }
            }

            changed |= EnsureTableRows(root.Find("Tables"));
            changed |= EnsureSalonRoundReferences(root, prepArea);
            changed |= EnsureEntrance(root.Find("Entrance"));
            changed |= EnsureCameraFitter(settings);
            changed |= EnsureBackground(root.Find(BackgroundObjectName), settings);
            return changed;
        }

        /// <summary>Yığınlar, tezgâh ve çöpün arkasındaki tek çerçeve; tezgâhın eski renkli kutusu gizlenir.</summary>
        private static bool EnsurePrepFrame(Transform prepArea)
        {
            string path = CizimSalon + "paneller/hazirlik_tezgahi.png";
            if (LoadCizim(path) == null)
            {
                return false;
            }

            bool changed = false;
            Transform frameTf = prepArea.Find(PrepFrameName);
            SpriteRenderer frame = frameTf != null ? frameTf.GetComponent<SpriteRenderer>() : null;
            if (frameTf == null)
            {
                frame = CreateSpriteChild(prepArea, PrepFrameName, null, Vector2.one, Color.white, SalonSortOrder.PrepFrame);
                Undo.RegisterCreatedObjectUndo(frame.gameObject, "Hazırlık Çerçevesi");
                changed = true;
            }

            // Çerçeve alttaki dört kutunun tamamını kaplar (kutuların yeri ve boyu değişmez).
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            foreach (string name in new[] { BoxTrayStack, BoxPlateStack, BoxPrepCounter, BoxTrashBin })
            {
                PrepBox box = FindPrepBox(name);
                min = Vector2.Min(min, box.Position - box.Size * 0.5f);
                max = Vector2.Max(max, box.Position + box.Size * 0.5f);
            }

            changed |= PlaceSliced(frame, path, max - min, (min + max) * 0.5f);
            changed |= HidePlaceholder(FindRenderer(prepArea, BoxPrepCounter + "/" + PrepVisualName));
            return changed;
        }

        // ikon_geri sola bakar; sonraki sayfa oku aynalanır.
        private static bool EnsureArrow(SpriteRenderer arrow, bool mirrored)
        {
            if (!PlaceFitted(arrow, CizimUi + "ikon_geri.png", ArrowVisualSize))
            {
                return false;
            }

            arrow.flipX = mirrored;
            return true;
        }

        /// <summary>Rafı (yuvaları ve oklarıyla) yeni yüksekliğine alır; yalnızca eski yükseklikteyse (elle taşınmışa dokunulmaz).</summary>
        private static bool EnsureShelfPosition(Transform prepArea, string boxName, float oldY)
        {
            Transform tf = prepArea.Find(boxName);
            if (tf == null || !Mathf.Approximately(tf.localPosition.y, oldY))
            {
                return false;
            }

            Undo.RecordObject(tf, "Raf Konumu");
            Vector3 position = tf.localPosition;
            position.y = FindPrepBox(boxName).Position.y;
            tf.localPosition = position;
            EditorUtility.SetDirty(tf);
            return true;
        }

        /// <summary>Masa sıralarını aşağı alır; yalnızca eski yükseklikteki masa taşınır (elle taşınmışa dokunulmaz).</summary>
        private static bool EnsureTableRows(Transform tables)
        {
            if (tables == null)
            {
                return false;
            }

            bool changed = false;
            foreach (Table table in tables.GetComponentsInChildren<Table>(true))
            {
                Transform tf = table.transform;
                for (int row = 0; row < OldTableRowY.Length; row++)
                {
                    if (!Mathf.Approximately(tf.localPosition.y, OldTableRowY[row]))
                    {
                        continue;
                    }

                    Undo.RecordObject(tf, "Masa Sırası");
                    Vector3 position = tf.localPosition;
                    position.y = TableRowY[row];
                    tf.localPosition = position;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tf);
                    changed = true;
                    break;
                }
            }

            return changed;
        }

        /// <summary>SalonRound'un boş kalan referansları sahnedeki nesnelere bağlanır; dolu alana dokunulmaz.</summary>
        private static bool EnsureSalonRoundReferences(Transform root, Transform prepArea)
        {
            Transform roundTf = root.Find(SalonRoundName);
            SalonRound round = roundTf != null ? roundTf.GetComponent<SalonRound>() : null;
            if (round == null || prepArea == null)
            {
                return false;
            }

            var so = new SerializedObject(round);
            bool changed = false;
            Transform tables = root.Find("Tables");
            Transform spawner = root.Find("CustomerSpawner");
            FillReference(so, "tableManager", tables != null ? tables.GetComponent<TableManager>() : null, ref changed);
            FillReference(so, "customerSpawner", spawner != null ? spawner.GetComponent<CustomerSpawner>() : null, ref changed);
            FillReference(so, "showcaseStock", prepArea.GetComponent<SharedShowcaseStock>(), ref changed);
            FillReference(so, "cakeShelf", FindShelf(prepArea, BoxCakeShowcase), ref changed);
            FillReference(so, "drinkShelf", FindShelf(prepArea, BoxDrinks), ref changed);
            FillReference(so, "prepCounter", FindPrepComponent<PrepCounter>(prepArea, BoxPrepCounter), ref changed);
            FillReference(so, "orderTicket", FindPrepComponent<OrderTicket>(prepArea, OrderTicketName), ref changed);
            FillReference(so, "readyTrayStation", FindPrepComponent<ReadyTrayStation>(prepArea, ReadyTrayStationName), ref changed);
            if (changed)
            {
                so.ApplyModifiedProperties();
            }

            return changed;
        }

        private static void FillReference(SerializedObject so, string property, Object value, ref bool changed)
        {
            SerializedProperty field = so.FindProperty(property);
            if (field.objectReferenceValue == null && value != null)
            {
                field.objectReferenceValue = value;
                changed = true;
            }
        }

        private static bool EnsureEntrance(Transform entrance)
        {
            if (entrance == null)
            {
                return false;
            }

            bool changed = HidePlaceholder(FindRenderer(entrance, "Door"));
            if (entrance.localPosition == OldEntrancePosition)
            {
                Undo.RecordObject(entrance, "Giriş");
                entrance.localPosition = EntrancePosition;
                changed = true;
            }

            return changed;
        }

        private static bool EnsureCameraFitter(SalonSettings settings)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[SalonSceneBuilder] MainCamera etiketli kamera bulunamadı; SalonCameraFitter eklenmedi.");
                return false;
            }

            SalonCameraFitter fitter = GetOrAddComponent<SalonCameraFitter>(cam.gameObject);
            var so = new SerializedObject(fitter);
            SerializedProperty property = so.FindProperty("settings");
            if (property.objectReferenceValue == settings)
            {
                return false;
            }

            property.objectReferenceValue = settings;
            so.ApplyModifiedProperties();
            return true;
        }

        private static bool EnsureBackground(Transform background, SalonSettings settings)
        {
            BackgroundFitter fitter = background != null ? background.GetComponent<BackgroundFitter>() : null;
            SpriteRenderer renderer = background != null ? background.GetComponent<SpriteRenderer>() : null;
            if (fitter == null || renderer == null || renderer.sprite == settings.backgroundSprite)
            {
                return false;
            }

            Undo.RecordObjects(new Object[] { background, renderer }, "Arka Plan");
            fitter.Fit();
            EditorUtility.SetDirty(renderer);
            return true;
        }

        // ------------------------------------------------------------------ SpriteRenderer

        private static SpriteRenderer FindRenderer(Transform root, string path)
        {
            Transform tf = root.Find(path);
            return tf != null ? tf.GetComponent<SpriteRenderer>() : null;
        }

        /// <summary>Çizimi 9-slice olarak kutuya takar. Zaten takılıysa veya elle başka görsel takılmışsa false.</summary>
        private static bool PlaceSliced(SpriteRenderer renderer, string path, Vector2 box, Vector2 center)
        {
            if (!CanPlace(renderer, path, out Sprite art))
            {
                return false;
            }

            PrepareFitter(renderer, box, center).SetSliced(art, Color.white);
            FinishPlace(renderer);
            return true;
        }

        /// <summary>Çizimi oranını koruyarak kutuya sığdırır (mevcut merkezinde). Zaten takılıysa veya elle başka görsel takılmışsa false.</summary>
        private static bool PlaceFitted(SpriteRenderer renderer, string path, Vector2 box)
        {
            if (!CanPlace(renderer, path, out Sprite art))
            {
                return false;
            }

            PrepareFitter(renderer, box, renderer.transform.localPosition).Set(art, Color.white, true);
            FinishPlace(renderer);
            return true;
        }

        private static bool CanPlace(SpriteRenderer renderer, string path, out Sprite art)
        {
            art = renderer != null ? LoadCizim(path) : null;
            return art != null && renderer.sprite != art && IsReplaceable(renderer.sprite);
        }

        private static SpriteFitter PrepareFitter(SpriteRenderer renderer, Vector2 box, Vector2 center)
        {
            Undo.RecordObjects(new Object[] { renderer, renderer.transform }, "Çizim Görseli");
            SpriteFitter fitter = SpriteFitter.GetOrAdd(renderer);
            fitter.Configure(box, center, FitAlignment.Center);
            return fitter;
        }

        private static void FinishPlace(SpriteRenderer renderer)
        {
            renderer.enabled = true;
            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(renderer.transform);
            EditorUtility.SetDirty(renderer.GetComponent<SpriteFitter>());
        }

        /// <summary>Yer tutucu görseli kapatır; elle takılmış sprite varsa dokunmaz.</summary>
        private static bool HidePlaceholder(SpriteRenderer renderer)
        {
            if (renderer == null || !renderer.enabled || !IsReplaceable(renderer.sprite))
            {
                return false;
            }

            Undo.RecordObject(renderer, "Yer Tutucu");
            renderer.enabled = false;
            EditorUtility.SetDirty(renderer);
            return true;
        }
    }
}
