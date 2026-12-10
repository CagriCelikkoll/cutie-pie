using CutiePie.Core.Shop;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using CutiePie.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// Shop.unity (ShopSceneBuilder ile kurulur): ShopScreen bağlantıları, Geliştirmeler/Ayarlar butonlarının kalıcı onClick'leri
    /// ve "N pasta hazır" rozetinin mutfak penceresindeki yeri; üst barın güvenli alana yaslanması ve yazı hizaları.
    /// </summary>
    public class ShopSceneTests
    {
        private const string ShopPath = "Assets/_Project/Scenes/Shop.unity";
        private const float DesignWidth = 1920f;

        // yerlesim.json'daki sol üst x konumları (16:9'da üst bar bugünküyle aynı yerde kalmalı).
        private const float TitleX = 42f;
        private const float UpgradesX = 1704f;
        private const float SettingsX = 1800f;
        private const float GoldRight = 1305f + 381f; // altın, Pastane puanı kutusunun sağına yaslı

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void Shop_ButtonsBadgeAndPanels_KeepWiring()
        {
            EditorSceneManager.OpenScene(ShopPath, OpenSceneMode.Single);
            var screen = Object.FindObjectOfType<ShopScreen>(true);
            Assert.IsNotNull(screen, "ShopScreen yok.");

            var so = new SerializedObject(screen);
            foreach (string field in new[] { "cashierButton", "showcaseButton", "kitchenButton", "comingSoonPanel" })
            {
                Assert.IsNotNull(so.FindProperty(field).objectReferenceValue, $"ShopScreen.{field} bağlı değil.");
            }

            AssertOpens(screen.transform, "Content/TopBar/UpgradesButton", nameof(UpgradesPanel));
            AssertOpens(screen.transform, "Content/TopBar/SettingsButton", nameof(SettingsPanel));

            var badge = Object.FindObjectOfType<OvenReadyBadge>(true);
            Assert.IsNotNull(badge, "OvenReadyBadge yok.");
            Assert.AreEqual(screen.transform.Find("Content"), badge.transform.parent, "Rozet tasarım alanında (mutfak penceresi) değil.");
            var settings = (OvenReadyBadgeSettings)new SerializedObject(badge).FindProperty("settings").objectReferenceValue;
            Assert.AreEqual(0.5f, settings.horizontalAnchor, "Rozet pencere kutusunda ortalanmıyor.");
        }

        // Geri tuşu: ShopScreen panelleri tanır; çıkış penceresi kapalı kaydedilir, Evet/Hayır onun içindedir ve en öndedir.
        [Test]
        public void Shop_BackKeyPanelsAndQuitDialog_AreWired()
        {
            EditorSceneManager.OpenScene(ShopPath, OpenSceneMode.Single);
            var screen = Object.FindObjectOfType<ShopScreen>(true);
            var so = new SerializedObject(screen);

            Assert.AreEqual(Object.FindObjectOfType<UpgradesPanel>(true), so.FindProperty("upgradesPanel").objectReferenceValue);
            Assert.AreEqual(Object.FindObjectOfType<SettingsPanel>(true), so.FindProperty("settingsPanel").objectReferenceValue);

            var dialog = (GameObject)so.FindProperty("quitDialog").objectReferenceValue;
            Assert.IsNotNull(dialog, "quitDialog bağlı değil.");
            Assert.IsFalse(dialog.activeSelf, "Çıkış penceresi açık kaydedilmiş.");
            Assert.AreEqual(screen.transform, dialog.transform.parent);
            Assert.AreEqual(screen.transform.childCount - 1, dialog.transform.GetSiblingIndex(), "Çıkış penceresi en önde değil.");
            Assert.IsTrue(dialog.GetComponent<Image>().raycastTarget, "Karartma tıklamayı kesmiyor.");

            foreach (string field in new[] { "quitYesButton", "quitNoButton" })
            {
                var button = (Button)so.FindProperty(field).objectReferenceValue;
                Assert.IsNotNull(button, $"ShopScreen.{field} bağlı değil.");
                Assert.IsTrue(button.transform.IsChildOf(dialog.transform), field + " pencerenin içinde değil.");
            }
        }

        // Üst bar SafeArea (Left | Right) taşır ve stretch kaydedilir; oyun adı sol kenara, diğerleri sağ kenara bağlıdır.
        [Test]
        public void Shop_TopBar_AnchorsToSafeAreaEdges()
        {
            EditorSceneManager.OpenScene(ShopPath, OpenSceneMode.Single);
            var screen = Object.FindObjectOfType<ShopScreen>(true);
            var bar = (RectTransform)screen.transform.Find("Content/TopBar");
            Assert.IsNotNull(bar, "Content/TopBar yok.");

            var safeArea = bar.GetComponent<SafeArea>();
            Assert.IsNotNull(safeArea, "TopBar'da SafeArea yok.");
            Assert.AreEqual(SafeAreaEdges.Horizontal, safeArea.Edges);
            Assert.AreEqual(Vector2.zero, bar.anchorMin);
            Assert.AreEqual(Vector2.one, bar.anchorMax);
            Assert.AreEqual(Vector2.zero, bar.offsetMin);
            Assert.AreEqual(Vector2.zero, bar.offsetMax);

            var title = (RectTransform)bar.Find("TitleLabel");
            Assert.AreEqual(new Vector2(0f, 1f), title.anchorMin);
            Assert.AreEqual(TitleX, title.anchoredPosition.x, 0.01f);

            AssertRight(bar, "UpgradesButton", UpgradesX);
            AssertRight(bar, "SettingsButton", SettingsX);
            var gold = (RectTransform)bar.Find("Gold");
            Assert.AreEqual(Vector2.one, gold.anchorMin, "Gold sağ kenara bağlı değil.");
            Assert.AreEqual(GoldRight - DesignWidth, gold.anchoredPosition.x + gold.sizeDelta.x, 0.01f);
        }

        // Kaldırımdaki üç buton ve çıkış penceresinin Evet/Hayır'ı Capline hizalı; rozet yazısı gölgenin üstünde ortalı.
        [Test]
        public void Shop_ButtonLabels_Capline_BadgeLabelAboveShadow()
        {
            EditorSceneManager.OpenScene(ShopPath, OpenSceneMode.Single);
            var screen = Object.FindObjectOfType<ShopScreen>(true);
            var so = new SerializedObject(screen);
            foreach (string field in new[] { "cashierButton", "kitchenButton", "showcaseButton", "quitYesButton", "quitNoButton" })
            {
                var button = (Button)so.FindProperty(field).objectReferenceValue;
                var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
                Assert.IsNotNull(label, field + " yazısı yok.");
                Assert.AreEqual(VerticalAlignmentOptions.Capline, label.verticalAlignment, field + " dikey hizası.");
                if (field != "showcaseButton")
                {
                    Assert.Less(label.rectTransform.offsetMax.y, 0f, field + ": yazı kutusu üst dış çizginin altından başlamıyor.");
                }
            }

            var badge = Object.FindObjectOfType<OvenReadyBadge>(true);
            var settings = (OvenReadyBadgeSettings)new SerializedObject(badge).FindProperty("settings").objectReferenceValue;
            Assert.AreEqual(12f, settings.labelBottomPadding, 0.5f, "Rozet yazısı gölge payı kadar yukarı alınmamış.");
        }

        private static void AssertRight(Transform bar, string name, float designX)
        {
            var rt = (RectTransform)bar.Find(name);
            Assert.IsNotNull(rt, name + " yok.");
            Assert.AreEqual(Vector2.one, rt.anchorMin, name + " sağ kenara bağlı değil.");
            Assert.AreEqual(Vector2.one, rt.anchorMax, name + " sağ kenara bağlı değil.");
            Assert.AreEqual(designX - DesignWidth, rt.anchoredPosition.x, 0.01f, name + " konumu.");
        }

        private static void AssertOpens(Transform canvas, string path, string panelType)
        {
            Transform found = canvas.Find(path);
            Assert.IsNotNull(found, path + " yok.");
            Button button = found.GetComponent<Button>();
            Assert.IsNotNull(button, path + " Button değil.");
            Assert.AreEqual(1, button.onClick.GetPersistentEventCount(), path + " kalıcı onClick sayısı.");
            Object target = button.onClick.GetPersistentTarget(0);
            Assert.IsNotNull(target, path + " onClick hedefi kopuk.");
            Assert.AreEqual(panelType, target.GetType().Name, path + " onClick hedefi.");
            Assert.AreEqual("Open", button.onClick.GetPersistentMethodName(0), path + " onClick metodu.");
        }
    }
}
