using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>Play Mode testlerinin kayıt yönlendirmesi (SaveSystem.TestDirectory) için Edit Mode testleri.</summary>
    public class SaveIsolationTests
    {
        private string _previous;

        [SetUp]
        public void SetUp() => _previous = SaveSystem.TestDirectory;

        [TearDown]
        public void TearDown() => SaveSystem.TestDirectory = _previous;

        [Test]
        public void GetPath_WithTestDirectory_UsesIt()
        {
            string directory = Path.Combine("test", "klasor");
            SaveSystem.TestDirectory = directory;
            Assert.AreEqual(Path.Combine(directory, "save.json"), SaveSystem.GetPath("save.json"));
        }

        [TestCase(null)]
        [TestCase("")]
        public void GetPath_WithoutTestDirectory_UsesPersistentDataPath(string directory)
        {
            SaveSystem.TestDirectory = directory;
            Assert.AreEqual(Path.Combine(Application.persistentDataPath, "save.json"), SaveSystem.GetPath("save.json"));
        }
    }
}
