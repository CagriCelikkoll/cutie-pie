using CutiePie.Core.Shop;
using NUnit.Framework;
using UnityEditor;
using CutiePie.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// Shop.unity (ShopSceneBuilder ile kurulur): ShopScreen bağlantıları, Geliştirmeler/Ayarlar butonlarının kalıcı onClick'leri
    /// ve "N pasta hazır" rozetinin mutfak penceresindeki yeri.
    /// </summary>
    public class ShopSceneTests
    {
        private const string ShopPath = "Assets/_Project/Scenes/Shop.unity";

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
