using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>Debug APK'nın ayrı kimliği: build sürerken değişir, sonra (hata olsa da) ProjectSettings eski hâline döner.</summary>
    public class AndroidBuilderTests
    {
        private const string SettingsPath = "ProjectSettings/ProjectSettings.asset";

        private static string AppId => PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);

        private bool runInBackground;

        // Test Framework koşu sürerken "Run In Background"ı bellekte açar; ayarlar kaydedilirken diske yazılmasın.
        [SetUp]
        public void KeepRunInBackgroundOffDisk()
        {
            runInBackground = PlayerSettings.runInBackground;
            PlayerSettings.runInBackground = File.ReadAllText(SettingsPath).Contains("runInBackground: 1");
        }

        [TearDown]
        public void RestoreRunInBackground() => PlayerSettings.runInBackground = runInBackground;

        [Test]
        public void DebugIdentity_ChangesOnlyDuringBuild()
        {
            byte[] before = File.ReadAllBytes(SettingsPath);
            bool ran = false;
            AndroidBuilder.WithDebugIdentity(() =>
            {
                ran = true;
                Assert.AreEqual("com.cutiepiegame.app.dev", AppId);
                Assert.AreEqual("Cutie Pie Dev", PlayerSettings.productName);
                Assert.IsTrue(File.Exists(AndroidBuilder.SettingsBackupPath));

                // Debug kimliğiyle AAB üretilemez.
                Assert.Throws<BuildFailedException>(AndroidBuilder.CheckReleaseIdentity);
            });

            Assert.IsTrue(ran);
            AssertRestored(before);
        }

        [Test]
        public void DebugIdentity_RestoredWhenBuildFails()
        {
            byte[] before = File.ReadAllBytes(SettingsPath);
            Assert.Throws<InvalidOperationException>(() => AndroidBuilder.WithDebugIdentity(() =>
            {
                // Unity build sırasında ayarları diske yazabilir.
                AssetDatabase.SaveAssets();
                throw new InvalidOperationException("build hatası");
            }));
            AssertRestored(before);
        }

        private static void AssertRestored(byte[] before)
        {
            Assert.AreEqual("com.cutiepiegame.app", AppId);
            Assert.AreEqual("Cutie Pie", PlayerSettings.productName);
            Assert.DoesNotThrow(AndroidBuilder.CheckReleaseIdentity);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(SettingsPath), "ProjectSettings.asset değişti.");
            Assert.IsFalse(File.Exists(AndroidBuilder.SettingsBackupPath));
        }
    }
}
