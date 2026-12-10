using System.Collections.Generic;
using System.Linq;
using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Core.Shop;
using CutiePie.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CutiePie.Kitchen.Editor.Tests
{
    /// <summary>
    /// Kitchen.unity bağlantıları, Canvas sıraları, üst barın görünürlüğü ve güvenli alanı; Shop rozeti ve süsleme görselleri.
    /// Sahneler tekil açılır, kaydedilmez; Test Runner bitince önceki sahneyi geri açar.
    /// </summary>
    public class KitchenSceneTests
    {
        private const string KitchenPath = "Assets/_Project/Scenes/Kitchen.unity";
        private const string ShopPath = "Assets/_Project/Scenes/Shop.unity";
        private const string PartsFolder = "Assets/_Project/Data/Kitchen/Parts/";
        private const string OvenReadyBadgeGuid = "bdbc69546cefc7c4b82ec0955dae4bca";
        private const string OvenPanelScriptGuid = "80915dfaf7f20cd4dbd83edd626aacda";

        private static readonly string[] ScreenFields =
        {
            "topBar", "backButton", "ordersButton", "cabinet", "counter", "finish", "upgradesPanel", "orderBoard", "ordersBackdrop"
        };

        private static readonly string[] BadgeFields =
        {
            "settings", "pill", "borderImage", "backgroundImage", "layoutGroup", "label", "localizedLabel"
        };

        private Scene _scene;

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid())
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void Kitchen_ReferencesAssigned_NoMissingScripts_NoOvenPanel()
        {
            KitchenScreen screen = OpenKitchen();
            AssertAssigned(screen, ScreenFields);
            AssertAssigned(Find<OrderCountBadge>(), BadgeFields);
            Assert.IsNull(FindAll<OvenPanel>().FirstOrDefault());
            Assert.IsFalse(System.IO.File.ReadAllText(KitchenPath).Contains(OvenPanelScriptGuid));
            foreach (Transform tf in FindAll<Transform>())
            {
                Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tf.gameObject), tf.name);
            }
        }

        [Test]
        public void Kitchen_CanvasOrder()
        {
            KitchenScreen screen = OpenKitchen();
            int cabinet = Order(Find<CakeCabinetPanel>());
            int counter = Order(Find<CounterPanel>());
            int finish = Order(Find<CakeFinishPanel>());
            int backdrop = Order(Ref<GameObject>(screen, "ordersBackdrop").transform);
            int board = Order(Find<OrderBoard>());
            int bar = Order(Ref<GameObject>(screen, "topBar").transform);
            int builder = Order(Find<CakeBuilder>());
            int upgrades = Order(Find<UpgradesPanel>());

            Assert.Less(Order(screen), cabinet);
            Assert.AreEqual(cabinet, counter);
            Assert.Less(counter, finish);
            Assert.Less(finish, backdrop);
            Assert.Less(backdrop, board);
            Assert.Less(board, bar);
            Assert.Less(bar, builder);
            Assert.Less(builder, upgrades);
        }

        [Test]
        public void Kitchen_OnlyCabinetIsFittedUnderTopBar()
        {
            KitchenScreen screen = OpenKitchen();
            var bar = (RectTransform)Ref<GameObject>(screen, "topBar").transform;
            Assert.AreEqual(bar.anchorMin.y, ScreenRect(Find<CakeCabinetPanel>(), "content").anchorMax.y, 0.0001f);
            Assert.AreEqual(1f, ScreenRect(Find<CounterPanel>(), "screen").anchorMax.y, 0.0001f);
            Assert.AreEqual(1f, ScreenRect(Find<CakeFinishPanel>(), "screen").anchorMax.y, 0.0001f);
        }

        // Tezgâh / süsle açıkken bar gizli; ikisi de kapalıyken (dolap) ve pano açıkken görünür.
        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, true)]
        [TestCase(true, false, true, true)]
        public void Kitchen_TopBarVisibility(bool counterOpen, bool finishOpen, bool ordersOpen, bool expected)
        {
            KitchenScreen screen = OpenKitchen();
            ScreenRect(Find<CounterPanel>(), "screen").gameObject.SetActive(counterOpen);
            ScreenRect(Find<CakeFinishPanel>(), "screen").gameObject.SetActive(finishOpen);
            Find<OrderBoard>().gameObject.SetActive(ordersOpen);
            screen.RefreshTopBar();
            Assert.AreEqual(expected, Ref<GameObject>(screen, "topBar").activeSelf);
        }

        // Üst barın zemini tam genişlikte kalır; Geri, altın, Siparişler ve başlık güvenli alana yaslanan SafeArea kutusundadır.
        [Test]
        public void Kitchen_TopBarItems_InsideSafeArea()
        {
            KitchenScreen screen = OpenKitchen();
            var bar = (RectTransform)Ref<GameObject>(screen, "topBar").transform;
            Assert.AreEqual(0f, bar.anchorMin.x, 0.0001f);
            Assert.AreEqual(1f, bar.anchorMax.x, 0.0001f);

            Transform area = bar.Find("SafeArea");
            Assert.IsNotNull(area, "TopBar/SafeArea yok.");
            var safeArea = area.GetComponent<SafeArea>();
            Assert.IsNotNull(safeArea, "SafeArea bileşeni yok.");
            Assert.AreEqual(SafeAreaEdges.Horizontal, safeArea.Edges);
            Assert.AreEqual(1, bar.childCount, "Üst barın tüm öğeleri SafeArea'da olmalı.");

            var rt = (RectTransform)area;
            Assert.AreEqual(Vector2.zero, rt.anchorMin);
            Assert.AreEqual(Vector2.one, rt.anchorMax);
            Assert.AreEqual(Vector2.zero, rt.offsetMin);
            Assert.AreEqual(Vector2.zero, rt.offsetMax);

            Assert.AreEqual(area, Ref<UnityEngine.UI.Button>(screen, "backButton").transform.parent);
            Assert.AreEqual(area, Ref<UnityEngine.UI.Button>(screen, "ordersButton").transform.parent);
            Assert.IsNotNull(area.GetComponentInChildren<CurrencyDisplay>(true), "Altın SafeArea'da değil.");
        }

        [Test]
        public void Kitchen_OrdersSavedClosed_BoardCentered()
        {
            KitchenScreen screen = OpenKitchen();
            Assert.IsFalse(screen.OrdersOpen);
            Assert.IsFalse(Ref<GameObject>(screen, "ordersBackdrop").activeSelf);
            var board = (RectTransform)Find<OrderBoard>().transform.Find("Board");
            Assert.AreEqual(1f, board.anchorMin.x + board.anchorMax.x, 0.0001f);
        }

        [Test]
        public void Shop_OvenReadyBadge_KeepsGuidAndReferences()
        {
            Assert.AreEqual(OvenReadyBadgeGuid, AssetDatabase.AssetPathToGUID("Assets/_Project/Scripts/Core/Shop/OvenReadyBadge.cs"));
            _scene = EditorSceneManager.OpenScene(ShopPath, OpenSceneMode.Single);
            OvenReadyBadge badge = Find<OvenReadyBadge>();
            AssertAssigned(badge, BadgeFields);
            var settings = Ref<OvenReadyBadgeSettings>(badge, "settings");
            Assert.AreEqual("shop.ovens_ready.one", settings.oneKey);
            Assert.AreEqual("shop.ovens_ready.other", settings.otherKey);
        }

        [TestCase("base_chocolate", "kek_ustten_cikolata")]
        [TestCase("base_strawberry", "kek_ustten_cilek")]
        [TestCase("cream_white", "krema_beyaz")]
        [TestCase("cream_pink", "krema_pembe")]
        [TestCase("cream_blue", "krema_mavi")]
        [TestCase("cream_yellow", "krema_sari")]
        [TestCase("deco_cherry", "sus_kiraz")]
        [TestCase("deco_heart", "sus_kalp_seker")]
        [TestCase("deco_candle", "sus_mum")]
        public void CakePart_HasDrawing(string id, string spriteName)
        {
            var part = AssetDatabase.LoadAssetAtPath<CakePartData>($"{PartsFolder}CakePart_{id}.asset");
            Assert.IsNotNull(part);
            Assert.IsNotNull(part.sprite);
            Assert.AreEqual(spriteName, part.sprite.name);
        }

        [Test]
        public void OrderCountBadge_CountsBoard()
        {
            Assert.AreEqual(0, OrderCountBadge.CountOf(null));
            Assert.AreEqual(0, OrderCountBadge.CountOf(new FakeOrders(0)));
            Assert.AreEqual(1, OrderCountBadge.CountOf(new FakeOrders(1)));
            Assert.AreEqual(3, OrderCountBadge.CountOf(new FakeOrders(3)));
        }

        // ------------------------------------------------------------------ Yardımcılar

        private KitchenScreen OpenKitchen()
        {
            _scene = EditorSceneManager.OpenScene(KitchenPath, OpenSceneMode.Single);
            return Find<KitchenScreen>();
        }

        private IEnumerable<T> FindAll<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true));

        private T Find<T>() where T : Component
        {
            T[] found = FindAll<T>().ToArray();
            Assert.AreEqual(1, found.Length, $"{typeof(T).Name} sahnede tam bir kez olmalı.");
            return found[0];
        }

        private static T Ref<T>(Object owner, string field) where T : Object =>
            new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;

        private static RectTransform ScreenRect(Component panel, string field) =>
            (RectTransform)Ref<GameObject>(panel, field).transform;

        // Çizim sırası serileşmiş değerden okunur (kapalı objelerde Canvas.overrideSorting güvenilir değildir).
        private static int Order(Component component)
        {
            Canvas canvas = component.GetComponent<Canvas>();
            Assert.IsNotNull(canvas, $"{component.name}: kendi Canvas'ı olmalı.");
            var so = new SerializedObject(canvas);
            if (component.transform.parent != null)
            {
                Assert.IsTrue(so.FindProperty("m_OverrideSorting").boolValue, $"{component.name}: override sorting kapalı.");
                Assert.IsNotNull(component.GetComponent<UnityEngine.UI.GraphicRaycaster>(), $"{component.name}: raycaster yok.");
            }

            return so.FindProperty("m_SortingOrder").intValue;
        }

        private static void AssertAssigned(Object owner, string[] fields)
        {
            var so = new SerializedObject(owner);
            foreach (string field in fields)
            {
                SerializedProperty property = so.FindProperty(field);
                Assert.IsNotNull(property, $"{owner.name}.{field} alanı yok.");
                Assert.IsNotNull(property.objectReferenceValue, $"{owner.name}.{field} atanmamış.");
            }
        }

        private sealed class FakeOrders : ICustomOrderService
        {
            private readonly List<CustomOrder> _board = new List<CustomOrder>();

            public FakeOrders(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    _board.Add(new CustomOrder());
                }
            }

            public IReadOnlyList<CustomOrder> Board => _board;
            public int PendingRefreshCount => 0;
            public float GetSecondsUntilNextRefresh() => 0f;
            public CustomOrderResult Score(string orderId, CakeBuild build) => null;
            public CustomOrderResult Complete(string orderId, CakeBuild build) => null;
        }
    }
}
