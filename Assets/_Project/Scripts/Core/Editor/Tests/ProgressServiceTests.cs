using System.Collections.Generic;
using CutiePie.Core.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// Seviye rekorları (G33): en iyi yıldız/skor yalnızca daha iyi sonuçta güncellenir, seviye başına ayrı tutulur,
    /// toplam yıldız oyundaki seviyelerden sayılır, eski v2 kayıtları sorunsuz açılır. Kayıt bellek içidir
    /// (SaveSystem.CreateForTests); gerçek save.json'a dokunulmaz.
    /// </summary>
    public class ProgressServiceTests
    {
        private const string LevelA = "level_a";
        private const string LevelB = "level_b";
        private const string RemovedLevel = "level_removed";

        private readonly List<Object> _created = new List<Object>();
        private GameConfig _config;
        private GameObject _host;
        private SaveSystem _save;
        private ProgressService _progress;

        [SetUp]
        public void SetUp()
        {
            LevelData a = CreateLevel(LevelA);
            LevelData b = CreateLevel(LevelB);

            _config = Create<GameConfig>();
            _config.saveVersion = 2;
            _config.startingLevel = a;
            _config.levels = new[] { a, b };

            _progress = new ProgressService(_config.levels);
        }

        [TearDown]
        public void TearDown()
        {
            ReleaseSave();
            foreach (Object obj in _created)
            {
                Object.DestroyImmediate(obj);
            }

            _created.Clear();
        }

        // ------------------------------------------------------------------ İlk bitirme

        [Test]
        public void FirstRound_CreatesRecord_AndMarksNewBest()
        {
            LoadV2(null);

            RoundResult result = Round(LevelA, 2, 150);
            Assert.IsTrue(_progress.RecordRound(result));

            Assert.IsFalse(result.hadPreviousRecord);
            Assert.AreEqual(0, result.previousBestStars);
            Assert.AreEqual(0, result.previousBestScore);
            Assert.IsTrue(result.isNewBestStars);
            Assert.IsTrue(result.isNewBestScore);

            Assert.IsTrue(_progress.HasRecord(LevelA));
            Assert.AreEqual(2, _progress.GetBestStars(LevelA));
            Assert.AreEqual(150, _progress.GetBestScore(LevelA));
        }

        [Test]
        public void FirstRound_ZeroResult_RecordedButNotNewBest()
        {
            LoadV2(null);

            RoundResult result = Round(LevelA, 0, 0);
            Assert.IsTrue(_progress.RecordRound(result));

            Assert.IsFalse(result.isNewBestStars);
            Assert.IsFalse(result.isNewBestScore);
            Assert.IsTrue(_progress.HasRecord(LevelA), "İlk bitirme 0 sonuçla da kayıt oluşturmalı.");

            RoundResult second = Round(LevelA, 0, 0);
            _progress.RecordRound(second);
            Assert.IsTrue(second.hadPreviousRecord);
        }

        // ------------------------------------------------------------------ Yalnızca daha iyi sonuç

        [TestCase(200, true, 200)]
        [TestCase(150, false, 150)]
        [TestCase(100, false, 150)]
        public void Score_UpdatesOnlyWhenBetter(int newScore, bool expectedNew, int expectedBest)
        {
            LoadV2(null);
            _progress.RecordRound(Round(LevelA, 1, 150));

            RoundResult result = Round(LevelA, 1, newScore);
            _progress.RecordRound(result);

            Assert.IsTrue(result.hadPreviousRecord);
            Assert.AreEqual(150, result.previousBestScore);
            Assert.AreEqual(expectedNew, result.isNewBestScore);
            Assert.AreEqual(expectedBest, _progress.GetBestScore(LevelA));
        }

        [TestCase(3, true, 3)]
        [TestCase(2, false, 2)]
        [TestCase(0, false, 2)]
        public void Stars_UpdateOnlyWhenBetter(int newStars, bool expectedNew, int expectedBest)
        {
            LoadV2(null);
            _progress.RecordRound(Round(LevelA, 2, 150));

            RoundResult result = Round(LevelA, newStars, 150);
            _progress.RecordRound(result);

            Assert.AreEqual(2, result.previousBestStars);
            Assert.AreEqual(expectedNew, result.isNewBestStars);
            Assert.AreEqual(expectedBest, _progress.GetBestStars(LevelA));
        }

        [Test]
        public void StarsAndScore_AreTrackedIndependently()
        {
            LoadV2(null);
            _progress.RecordRound(Round(LevelA, 3, 100));

            // Daha çok altın ama daha az yıldız (ör. eşikler değişti): skor güncellenir, yıldız korunur.
            RoundResult result = Round(LevelA, 1, 120);
            _progress.RecordRound(result);

            Assert.IsTrue(result.isNewBestScore);
            Assert.IsFalse(result.isNewBestStars);
            Assert.AreEqual(3, _progress.GetBestStars(LevelA));
            Assert.AreEqual(120, _progress.GetBestScore(LevelA));
        }

        [Test]
        public void Records_AreKeptPerLevel()
        {
            LoadV2(null);
            _progress.RecordRound(Round(LevelA, 3, 300));

            RoundResult b = Round(LevelB, 1, 50);
            _progress.RecordRound(b);

            Assert.IsFalse(b.hadPreviousRecord, "Başka seviyenin rekoru bu seviyeye sayılmamalı.");
            Assert.IsTrue(b.isNewBestScore);
            Assert.AreEqual(3, _progress.GetBestStars(LevelA));
            Assert.AreEqual(300, _progress.GetBestScore(LevelA));
            Assert.AreEqual(1, _progress.GetBestStars(LevelB));
            Assert.AreEqual(50, _progress.GetBestScore(LevelB));
        }

        // ------------------------------------------------------------------ Toplam yıldız

        [Test]
        public void TotalStars_SumsBestStarsOfConfiguredLevels()
        {
            LoadV2(null);
            Assert.AreEqual(0, _progress.TotalStars);

            _progress.RecordRound(Round(LevelA, 2, 100));
            _progress.RecordRound(Round(LevelA, 1, 50));
            _progress.RecordRound(Round(LevelB, 3, 400));
            _progress.RecordRound(Round(RemovedLevel, 3, 999));

            Assert.AreEqual(5, _progress.TotalStars, "Oyunda olmayan seviyenin yıldızı sayılmamalı.");
        }

        // ------------------------------------------------------------------ Yazmama durumları

        [Test]
        public void RecordRound_WithoutLevelId_WritesNothing()
        {
            LoadV2(null);

            var result = new RoundResult { stars = 3, goldEarned = 500 };
            Assert.IsFalse(_progress.RecordRound(result));
            Assert.IsFalse(result.isNewBestScore);
            Assert.AreEqual(0, _save.LevelRecords.Count);
        }

        [Test]
        public void RecordRound_WithoutSave_WritesNothing()
        {
            Assume.That(SaveSystem.Instance == null, "Önceki testten kalan SaveSystem var.");

            RoundResult result = Round(LevelA, 3, 500);
            Assert.IsFalse(_progress.RecordRound(result));
            Assert.IsFalse(result.isNewBestScore);
            Assert.AreEqual(0, _progress.TotalStars);
            Assert.AreEqual(0, _progress.GetBestScore(LevelA));
        }

        // ------------------------------------------------------------------ Kayıt uyumluluğu

        [Test]
        public void OldV2Save_WithoutRecords_LoadsWithEmptyRecords()
        {
            // G33 öncesi bir v2 kaydı: levelRecords alanı yok.
            string json = "{\"saveVersion\":2,\"gold\":120,\"gems\":3,\"shopRating\":0,\"currentLevelId\":\"" + LevelA + "\"," +
                          "\"upgrades\":[],\"stock\":[],\"ovens\":[],\"lastSeenUtcTicks\":0," +
                          "\"boardOrders\":[],\"pendingOrderRefreshUtcTicks\":[],\"languageCode\":\"tr\"}";
            Load(json);

            Assert.AreEqual(SaveLoadState.LoadedFromFile, _save.LoadState);
            Assert.AreEqual(0, _save.LevelRecords.Count);
            Assert.IsFalse(_progress.HasRecord(LevelA));
            Assert.AreEqual(0, _progress.TotalStars);

            Assert.IsTrue(_progress.RecordRound(Round(LevelA, 1, 80)));
            Assert.AreEqual(1, _progress.TotalStars);
        }

        [Test]
        public void V1Save_LoadsWithEmptyRecords()
        {
            Load("{\"saveVersion\":1,\"gold\":50,\"gems\":0,\"shopRating\":0,\"currentLevelId\":\"" + LevelA + "\",\"upgrades\":[]}");

            Assert.AreEqual(0, _save.LevelRecords.Count);
            Assert.AreEqual(0, _progress.TotalStars);
        }

        [Test]
        public void SavedRecords_LoadBack()
        {
            LoadV2(new List<LevelRecordEntry>
            {
                new LevelRecordEntry { levelId = LevelA, bestStars = 2, bestScore = 210 },
                new LevelRecordEntry { levelId = LevelB, bestStars = 1, bestScore = 60 }
            });

            Assert.AreEqual(2, _progress.GetBestStars(LevelA));
            Assert.AreEqual(210, _progress.GetBestScore(LevelA));
            Assert.AreEqual(3, _progress.TotalStars);

            RoundResult result = Round(LevelA, 2, 200);
            _progress.RecordRound(result);
            Assert.IsTrue(result.hadPreviousRecord);
            Assert.AreEqual(210, result.previousBestScore);
            Assert.IsFalse(result.isNewBestScore);
        }

        [Test]
        public void BrokenRecordRows_AreSanitized_NotWholeSave()
        {
            LoadV2(new List<LevelRecordEntry>
            {
                new LevelRecordEntry { levelId = "", bestStars = 3, bestScore = 999 },
                new LevelRecordEntry { levelId = LevelA, bestStars = -1, bestScore = -5 },
                new LevelRecordEntry { levelId = LevelB, bestStars = 1, bestScore = 300 },
                new LevelRecordEntry { levelId = LevelB, bestStars = 2, bestScore = 100 }
            });

            Assert.AreEqual(SaveLoadState.LoadedFromFile, _save.LoadState);
            Assert.AreEqual(2, _save.LevelRecords.Count, "Boş id atılmalı, aynı seviye birleşmeli.");
            Assert.AreEqual(0, _progress.GetBestStars(LevelA));
            Assert.AreEqual(0, _progress.GetBestScore(LevelA));
            Assert.AreEqual(2, _progress.GetBestStars(LevelB));
            Assert.AreEqual(300, _progress.GetBestScore(LevelB));
        }

        // ------------------------------------------------------------------ Bitirilen round sayısı ve sabır basamakları

        [Test]
        public void CompletedRounds_IncreaseWhenTimeRunsOut_OrSoldOutWithStar()
        {
            LoadV2(null);
            _progress.RecordRound(Round(LevelA, 1, 100));
            _progress.RecordRound(new RoundResult { levelId = LevelA, goldEarned = 500, completed = false });
            _progress.RecordRound(Round(LevelB, 0, 0));
            Assert.AreEqual(2, _progress.CompletedRounds);

            // Pastalar bitti: yalnızca en az 1 yıldızla sayılır.
            RoundResult soldOut = Round(LevelA, 0, 40);
            soldOut.endReason = RoundEndReason.SoldOut;
            _progress.RecordRound(soldOut);
            Assert.AreEqual(2, _progress.CompletedRounds);
            soldOut = Round(LevelA, 1, 120);
            soldOut.endReason = RoundEndReason.SoldOut;
            _progress.RecordRound(soldOut);
            Assert.AreEqual(3, _progress.CompletedRounds);
        }

        [TestCase("", 0)]
        [TestCase(",\"completedRounds\":9", 9)]
        [TestCase(",\"completedRounds\":-4", 0)]
        public void CompletedRounds_FromSave(string field, int expected)
        {
            Load("{\"saveVersion\":2,\"gold\":50,\"currentLevelId\":\"level_a\"" + field + "}");
            Assert.AreEqual(SaveLoadState.LoadedFromFile, _save.LoadState);
            Assert.AreEqual(expected, _progress.CompletedRounds);
        }

        [TestCase(0, 24f)]
        [TestCase(2, 24f)]
        [TestCase(3, 22f)]
        [TestCase(6, 22f)]
        [TestCase(7, 20f)]
        [TestCase(11, 20f)]
        [TestCase(12, 18f)]
        [TestCase(500, 18f)]
        public void DefaultCustomer_PatienceTiers(int completedRounds, float expected)
        {
            var type = AssetDatabase.LoadAssetAtPath<CustomerTypeData>("Assets/_Project/Data/Customers/CustomerType_Default.asset");
            Assert.AreEqual(expected, type.GetPatienceSeconds(completedRounds));
        }

        [Test]
        public void PatienceTiers_EmptyUsesBase_OrderDoesNotMatter()
        {
            var type = Create<CustomerTypeData>();
            type.patienceSeconds = 15f;
            Assert.AreEqual(15f, type.GetPatienceSeconds(5));

            type.patienceTiers.Add(new PatienceTier { minCompletedRounds = 4, patienceSeconds = 10f });
            type.patienceTiers.Add(new PatienceTier { minCompletedRounds = 1, patienceSeconds = 12f });
            Assert.AreEqual(15f, type.GetPatienceSeconds(0));
            Assert.AreEqual(12f, type.GetPatienceSeconds(3));
            Assert.AreEqual(10f, type.GetPatienceSeconds(5));
        }

        // ------------------------------------------------------------------ Yardımcılar

        private static RoundResult Round(string levelId, int stars, int gold) =>
            new RoundResult { levelId = levelId, stars = stars, goldEarned = gold, completed = true };

        private void LoadV2(List<LevelRecordEntry> records)
        {
            var data = new SaveData { saveVersion = 2, currentLevelId = LevelA };
            if (records != null)
            {
                data.levelRecords = records;
            }

            Load(JsonUtility.ToJson(data));
        }

        private void Load(string json)
        {
            ReleaseSave();
            _host = new GameObject("ProgressServiceTests") { hideFlags = HideFlags.HideAndDontSave };
            _save = SaveSystem.CreateForTests(_host, _config, json);
            Assert.IsNotNull(_save, "Test kaydı yüklenemedi.");
        }

        private void ReleaseSave()
        {
            if (_save != null)
            {
                _save.ReleaseForTests();
                _save = null;
            }

            if (_host != null)
            {
                Object.DestroyImmediate(_host);
                _host = null;
            }
        }

        private LevelData CreateLevel(string id)
        {
            var level = Create<LevelData>();
            level.id = id;
            level.maxMisses = 3;
            level.targetGold = 50;
            level.starGoldThresholds = new[] { 50, 100, 200 };
            return level;
        }

        private T Create<T>() where T : ScriptableObject
        {
            var obj = ScriptableObject.CreateInstance<T>();
            obj.hideFlags = HideFlags.HideAndDontSave;
            _created.Add(obj);
            return obj;
        }
    }
}
