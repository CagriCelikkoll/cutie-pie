using System;
using System.IO;
using CutiePie.Core.Data;
using CutiePie.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>Gizlilik politikası: GameConfig'deki adres, iki dildeki metin ve Ayarlar prefab'ındaki düğme.</summary>
    public class PrivacyPolicyTests
    {
        private const string ConfigPath = "Assets/_Project/Data/GameConfig.asset";
        private const string PanelPath = "Assets/_Project/Prefabs/UI/SettingsPanel.prefab";
        private const string LocalizationFolder = "Assets/_Project/Localization/";
        private const string ExpectedUrl = "https://celikkolyazilim.com/cutie-pie/gizlilik";

        // Kapat ile arada yanlış dokunmayı önleyen en az boşluk (referans birim).
        private const float MinGap = 40f;

        [Test]
        public void Config_HasPublishedAddress() =>
            Assert.AreEqual(ExpectedUrl, AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath).privacyPolicyUrl);

        [TestCase("tr.altyapi.json", "Gizlilik Politikası")]
        [TestCase("en.altyapi.json", "Privacy Policy")]
        public void Text_ExistsInBothLanguages(string file, string text) =>
            StringAssert.Contains($"\"key\": \"settings.privacy_policy\", \"value\": \"{text}\"",
                File.ReadAllText(LocalizationFolder + file));

        [Test]
        public void Button_IsInsideCard_AndAwayFromOtherButtons()
        {
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath).GetComponent<SettingsPanel>();
            var so = new SerializedObject(panel);
            Rect privacy = RectOf(so, "privacyPolicyButton", out RectTransform card);
            Rect close = RectOf(so, "closeButton", out _);
            Rect replay = RectOf(so, "replayTutorialButton", out _);

            Assert.GreaterOrEqual(close.xMin - privacy.xMax, MinGap, "Kapat'a çok yakın.");
            Assert.GreaterOrEqual(replay.yMin - privacy.yMax, MinGap, "Rehber düğmesine çok yakın.");
            Assert.IsTrue(card.rect.Contains(privacy.min) && card.rect.Contains(privacy.max), "Kartın dışına taşıyor.");
            Assert.AreEqual((Action<string>)Application.OpenURL, panel.UrlOpener, "Varsayılan açıcı Application.OpenURL olmalı.");
        }

        private static Rect RectOf(SerializedObject so, string field, out RectTransform card)
        {
            var button = (Button)so.FindProperty(field).objectReferenceValue;
            Assert.IsNotNull(button, field + " atanmamış.");
            var tf = (RectTransform)button.transform;
            card = (RectTransform)tf.parent;
            return new Rect(tf.anchoredPosition - tf.sizeDelta / 2f, tf.sizeDelta);
        }
    }
}
