using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: G28-D özel sipariş pasta yapım ekranını (Prefabs/UI/Kitchen/CakeBuilder.prefab) yerinde günceller
    /// ("Cutie Pie/UI/Sipariş Pasta Yapımını Güncelle", tekrar çalıştırılabilir).
    /// Adımlar Taban → Süsle → Kutu. Süsle adımı Süsle ekranındaki kontrollerin aynısıdır (DecorateUIBuilder.EnsureDecorator +
    /// CakeDecorateController): solda fiş, ortada oyuncunun pastası, sağda iki alet + Kremalar + Geri al / Temizle,
    /// pastanın altında tek sıra Süsler.
    /// Prefab silinip yeniden yaratılmaz (UIBuilderKit.UpdatePrefabInPlace): fileID'ler korunur, OrderBoard.prefab içindeki
    /// iç içe örnek kopmaz. Eski G20 nesneleri silinmez: DecorationInfo kapatılır, DragLayer kullanılmaz.
    /// Önce CakeView.prefab (CakeViewUIBuilder) ve DecorateArtSettings yerinde güncellenir. Hiçbir sahneye dokunmaz.
    /// Buradaki sayılar yalnızca yerleşimdir (1920x1080 tasarım alanı, merkez 0,0); renkler CounterSettings'ten.
    /// </summary>
    public static class CakeBuilderUIBuilder
    {
        private const string MenuPath = "Cutie Pie/UI/Sipariş Pasta Yapımını Güncelle";
        public const string PrefabPath = UIBuilderKit.KitchenPrefabFolder + "/CakeBuilder.prefab";

        // ---- Sol: fiş (kenarlıklı kök "Ticket"). Başlıkla Süsler kutusunun arasına sığar.
        private static readonly Vector2 TicketPosition = new Vector2(-620f, 55f);

        // ---- Orta: oyuncunun pastası (CakeView kare) ve üstündeki görünmez boyama alanı.
        private static readonly Vector2 BuildCakePosition = new Vector2(-55f, 60f);
        private const float BuildCakeSize = 560f;

        // ---- Sağ sütun: aletler, Kremalar, Geri al / Temizle.
        private const float RightColumnX = 581f;
        private const float HalfButtonOffset = 129.5f;
        private const float HalfButtonWidth = 241f;
        private const float ToolY = 305f;
        private const float ToolHeight = 80f;
        private static readonly Vector2 CreamPanelPosition = new Vector2(RightColumnX, 42f);
        private static readonly Vector2 CreamPanelSize = new Vector2(500f, 426f);
        private const float BottomRowY = -214f;
        private const float BottomRowHeight = 66f;

        // ---- Alt: Süsler kutusu, Geri ile İleri düğmelerinin arasında; 7 süs tek sırada, küçültülmüş kartla.
        private static readonly Vector2 ToppingPanelPosition = new Vector2(-110f, -359f);
        private static readonly Vector2 ToppingPanelSize = new Vector2(746f, 248f);
        private const int ToppingColumns = 7;
        private const float ToppingTileScale = 0.8f;

        // ---- Sonuç kartı (G32): kart genişler, solda kutulu pasta, mevcut yazılar / yıldızlar / satırlar sağ sütuna kayar.
        private static readonly Vector2 ResultCardSize = new Vector2(1400f, 760f);
        private const float ResultInfoX = 250f;
        private static readonly Vector2 ResultCakePosition = new Vector2(-445f, 0f);
        private const float ResultCakeSize = 480f;
        private const string ResultCakeName = "Cake";

        // Parmağı takip eden aletin ve sürüklenen süsün kayıttaki boyu (oyunda ayarlardaki ölçeğe / pastadaki süse göre değişir).
        private static readonly Vector2 ToolCursorSize = new Vector2(70f, 281f);
        private static readonly Vector2 DragGhostSize = new Vector2(100f, 100f);

        [MenuItem(MenuPath)]
        private static void BuildFromMenu()
        {
            GameObject prefab = BuildPrefab();
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        /// <summary>CakeView'ı ve CakeBuilder.prefab'ı yerinde günceller; prefab asset'ini döndürür (prefab yoksa null).</summary>
        public static GameObject BuildPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Debug.LogError($"[CakeBuilderUIBuilder] {PrefabPath} bulunamadı. Önce 'Cutie Pie/UI/Sipariş Ekranını Kur' çalıştırın.");
                return null;
            }

            CizimArtPostprocessor.EnsureUpToDate();
            GameObject cakeViewPrefab = CakeViewUIBuilder.BuildPrefab();
            if (cakeViewPrefab == null || cakeViewPrefab.GetComponent<CakeView>() == null)
            {
                Debug.LogError($"[CakeBuilderUIBuilder] {CakeViewUIBuilder.PrefabPath} kurulamadı.");
                return null;
            }

            DecorateArtSettings art = DecorateUIBuilder.GetOrCreateArtSettings();
            CounterSettings counter = CounterUIBuilder.GetOrCreateSettings();
            CounterUIBuilder.Sprites sprites = CounterUIBuilder.LoadSprites();
            return UIBuilderKit.UpdatePrefabInPlace(PrefabPath, "CakeBuilder",
                root => Ensure(root, counter, sprites, art, cakeViewPrefab));
        }

        private static bool Ensure(GameObject root, CounterSettings s, CounterUIBuilder.Sprites sp, DecorateArtSettings art,
            GameObject cakeViewPrefab)
        {
            bool changed = false;
            var builder = root.GetComponent<CakeBuilder>();
            Transform contentTf = UIBuilderKit.FindChild(root.transform, "Content");
            if (builder == null || contentTf == null)
            {
                Debug.LogError("[CakeBuilderUIBuilder] CakeBuilder bileşeni ya da Content bulunamadı; prefab G20 düzeninde değil. " +
                    "'Cutie Pie/UI/Sipariş Ekranını Kur' ile yeniden kurun.", root);
                return false;
            }

            var content = (RectTransform)contentTf;

            // Fiş solda, pasta ortada (G20'deki nesneler yeniden kullanılır).
            Transform ticket = UIBuilderKit.FindChild(content, "Ticket");
            if (ticket != null)
            {
                var ticketTf = (RectTransform)ticket;
                UIBuilderKit.SetIfDifferent(ref changed, ticketTf.anchoredPosition, TicketPosition, v => ticketTf.anchoredPosition = v);
            }

            var builderSo = new SerializedObject(builder);
            var buildCake = builderSo.FindProperty("buildCake").objectReferenceValue as CakeView;
            if (buildCake == null)
            {
                Debug.LogError("[CakeBuilderUIBuilder] CakeBuilder.buildCake atanmamış.", root);
                return false;
            }

            UIBuilderKit.EnsureRect((RectTransform)buildCake.transform, BuildCakePosition, Vector2.one * BuildCakeSize, ref changed);

            // G20'nin süs sayacı artık kullanılmıyor: silinmez, kapatılır.
            Transform decorationInfo = UIBuilderKit.FindChild(content, "DecorationInfo");
            if (decorationInfo != null)
            {
                UIBuilderKit.EnsureActive(decorationInfo.gameObject, false, ref changed);
            }

            Transform optionBar = UIBuilderKit.FindChild(content, "OptionBar");
            if (optionBar == null)
            {
                Debug.LogError("[CakeBuilderUIBuilder] Content/OptionBar bulunamadı.", root);
                return false;
            }

            (GameObject group, CakeDecorator decorator, CakeDecorateController controller) =
                EnsureDecorate(content, s, sp, art, buildCake, ref changed);

            UIBuilderKit.EnsureReference(builderSo, "decorateGroup", group, ref changed);
            UIBuilderKit.EnsureReference(builderSo, "decorator", decorator, ref changed);
            UIBuilderKit.EnsureReference(builderSo, "decorateController", controller, ref changed);
            UIBuilderKit.EnsureReference(builderSo, "art", art, ref changed);
            UIBuilderKit.EnsureReference(builderSo, "optionBar", optionBar.gameObject, ref changed);
            builderSo.ApplyModifiedPropertiesWithoutUndo();

            var resultView = builderSo.FindProperty("resultView").objectReferenceValue as OrderResultView;
            EnsureResultCard(resultView, cakeViewPrefab, ref changed);

            StepCelebrationUIBuilder.Ensure(builder, content, s, ref changed);

            // Arkadan öne: başlık, fiş, pasta, seçenek şeridi, Süsle grubu, Geri / İleri, (eski sürükleme katmanı), sonuç.
            UIBuilderShapes.EnsureSiblingOrder(content, ref changed, "StepCounter", "StepTitle", "Ticket", "BuildCake", "DecorationInfo",
                "OptionBar", "Decorate", "BackButton", "NextButton", "DragLayer", StepCelebrationUIBuilder.LayerName, "Result");
            return changed;
        }

        // G32: sonuç kartı (Result/Content/Card/Inner) genişler; solda oyuncunun pastası (CakeView iç içe prefab'ı), kartın diğer
        // çocukları (başlık, yüzde, yıldızlar, altın / bahşiş satırları, Panoya dön) yükseklikleri korunarak sağ sütuna kayar.
        private static void EnsureResultCard(OrderResultView view, GameObject cakeViewPrefab, ref bool changed)
        {
            Transform resultContent = view != null ? UIBuilderKit.FindChild(view.transform, "Content") : null;
            Transform card = resultContent != null ? UIBuilderKit.FindChild(resultContent, "Card") : null;
            Transform inner = card != null ? UIBuilderKit.FindChild(card, "Inner") : null;
            if (inner == null)
            {
                Debug.LogError("[CakeBuilderUIBuilder] Sonuç kartı (Result/Content/Card/Inner) bulunamadı; pasta eklenmedi.", view);
                return;
            }

            var cardTf = (RectTransform)card;
            var innerTf = (RectTransform)inner;
            UIBuilderKit.EnsureRect(cardTf, cardTf.anchoredPosition,
                ResultCardSize + Vector2.one * (UIBuilderKit.CardBorderWidth * 2f), ref changed);
            UIBuilderKit.EnsureRect(innerTf, Vector2.zero, ResultCardSize, ref changed);

            for (int i = 0; i < innerTf.childCount; i++)
            {
                var child = innerTf.GetChild(i) as RectTransform;
                if (child != null && child.name != ResultCakeName)
                {
                    var position = new Vector2(ResultInfoX, child.anchoredPosition.y);
                    UIBuilderKit.SetIfDifferent(ref changed, child.anchoredPosition, position, v => child.anchoredPosition = v);
                }
            }

            RectTransform cakeTf = UIBuilderKit.EnsureChild(innerTf, ResultCakeName, () =>
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(cakeViewPrefab, innerTf);
                return (RectTransform)instance.transform;
            }, ref changed);
            UIBuilderKit.EnsureRect(cakeTf, ResultCakePosition, Vector2.one * ResultCakeSize, ref changed);
            UIBuilderShapes.EnsureSiblingOrder(innerTf, ref changed, ResultCakeName);

            var viewSo = new SerializedObject(view);
            UIBuilderKit.EnsureReference(viewSo, "cakeView", cakeTf.GetComponent<CakeView>(), ref changed);
            viewSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // Süsle grubu: boyama alanı + ortak kontroller + parmağı takip eden alet + sürüklenen süs. Kayıtta kapalı; CakeBuilder açar.
        private static (GameObject, CakeDecorator, CakeDecorateController) EnsureDecorate(RectTransform content, CounterSettings s,
            CounterUIBuilder.Sprites sp, DecorateArtSettings art, CakeView cake, ref bool changed)
        {
            RectTransform group = UIBuilderKit.EnsureStretchedChild(content, "Decorate", ref changed);

            Image paintImage = UIBuilderShapes.EnsureImage(group, "PaintArea", BuildCakePosition, Vector2.one * BuildCakeSize, null,
                Color.clear, false, true, ref changed);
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
                CoverPosition = new Vector2(RightColumnX - HalfButtonOffset, ToolY),
                PipePosition = new Vector2(RightColumnX + HalfButtonOffset, ToolY),
                ToolSize = new Vector2(HalfButtonWidth, ToolHeight),
                CreamPanelPosition = CreamPanelPosition,
                CreamPanelSize = CreamPanelSize,
                DecorationPanelPosition = ToppingPanelPosition,
                DecorationPanelSize = ToppingPanelSize,
                UndoPosition = new Vector2(RightColumnX - HalfButtonOffset, BottomRowY),
                ClearPosition = new Vector2(RightColumnX + HalfButtonOffset, BottomRowY),
                BottomButtonSize = new Vector2(HalfButtonWidth, BottomRowHeight),
                TileColumns = ToppingColumns,
                TileScale = ToppingTileScale
            };
            CakeDecorator decorator = DecorateUIBuilder.EnsureDecorator(group, layout, s, sp, art, ref changed);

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

            UIBuilderShapes.EnsureSiblingOrder(group, ref changed, "PaintArea", "CoverButton", "PipeButton", "CreamPanel", "ToppingPanel",
                "UndoButton", "ClearButton", "ToolCursor", "DragDecoration");
            UIBuilderKit.EnsureActive(group.gameObject, false, ref changed);
            return (group.gameObject, decorator, controller);
        }
    }
}
