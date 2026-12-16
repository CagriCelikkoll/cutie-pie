using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CutiePie.Core.Data;
using CutiePie.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor.PlayModeScenarios
{
    /// <summary>Duman testlerinin ortak altyapısı: kayıt yalıtımı, testler arası temizlik, bekleme ve arama yardımcıları.</summary>
    [InitializeOnLoad]
    public static class SmokeTestContext
    {
        private const string BootScene = "Boot";
        private const string SaveFilePattern = "save.json*";
        private const float DefaultTimeout = 20f;

        private static string _directory;
        private static Dictionary<string, string> _realSaveHashes;
        private static int _emptySceneCount;

        private const string RunnerObject = "Code-based tests runner";
        private const string RunInBackgroundField = "settings.runInBackgroundValue";

        // Yönlendirme ancak Play bittikten (OnApplicationQuit kaydından) sonra kalkar.
        static SmokeTestContext()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SaveSystem.TestDirectory = null;
                }
            };
        }

        // ------------------------------------------------------------------ Kayıt yalıtımı

        /// <summary>Gerçek kayıt dosyalarının özetini alır (koşu sonunda karşılaştırılır).</summary>
        public static void RememberRealSave() => _realSaveHashes = HashRealSave();

        /// <summary>Gerçek kayıt dosyaları koşu boyunca değişmemiş olmalıdır.</summary>
        public static void AssertRealSaveUntouched() =>
            CollectionAssert.AreEquivalent(_realSaveHashes, HashRealSave(), "Gerçek kayıt dosyaları testte değişti.");

        /// <summary>Test başına boş bir geçici kayıt klasörü kurar.</summary>
        public static void BeginIsolation()
        {
            _directory = Path.Combine(Application.temporaryCachePath, "SmokeTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            SaveSystem.TestDirectory = _directory;
            GameClock.DebugOffset = TimeSpan.Zero;
            Time.timeScale = 1f;
            UnityEngine.Random.InitState(1);

            // Rehberler açılıp gerçek PlayerPrefs'e yazmasın. Depo nesnesi varken TutorialProgress PlayerPrefs'e gitmez.
            TutorialProgress.TestStore = new Dictionary<string, int>();
            foreach (string id in TutorialIds.All)
            {
                TutorialProgress.MarkShown(id);
            }
        }

        /// <summary>Geçici klasörü siler. TestDirectory bilerek dolu kalır (Play sürüyor). Rehber deposu hata olsa da boşalır.</summary>
        public static void EndIsolation()
        {
            try
            {
                Time.timeScale = 1f;
                GameClock.DebugOffset = TimeSpan.Zero;
                if (!string.IsNullOrEmpty(_directory) && Directory.Exists(_directory))
                {
                    Directory.Delete(_directory, true);
                }
            }
            finally
            {
                TutorialProgress.TestStore = null;
            }
        }

        private static Dictionary<string, string> HashRealSave()
        {
            var hashes = new Dictionary<string, string>();
            using (MD5 md5 = MD5.Create())
            {
                foreach (string path in Directory.GetFiles(Application.persistentDataPath, SaveFilePattern))
                {
                    hashes[path] = BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(path)));
                }
            }

            return hashes;
        }

        // ------------------------------------------------------------------ Proje ayarı

        /// <summary>
        /// Play'den önce, Edit Mode'da çağrılır. Test Framework koşu için "Run In Background"ı açıp ProjectSettings'e yazar;
        /// batchmode Edit Mode'a dönmeden kapandığı için geri almaz. Eski değer diske hemen geri yazılır; ayar yalnızca
        /// editörde, bellekte açık kalır (Play bitince Test Framework kendisi geri alır).
        /// </summary>
        public static void KeepRunInBackgroundOffDisk()
        {
            GameObject runner = GameObject.Find(RunnerObject);
            if (runner == null)
            {
                return;
            }

            foreach (MonoBehaviour component in runner.GetComponents<MonoBehaviour>())
            {
                using (var serialized = new SerializedObject(component))
                {
                    SerializedProperty original = serialized.FindProperty(RunInBackgroundField);
                    if (original != null && !original.boolValue)
                    {
                        PlayerSettings.runInBackground = false;
                        AssetDatabase.SaveAssets();

                        // Batchmode'da odak beklenmez; kapanışta bellekteki değer de diske yazıldığı için kapalı kalır.
                        if (!Application.isBatchMode)
                        {
                            PlayerSettings.runInBackground = true;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Açılış ve temizlik

        /// <summary>Boot'u yükler, Shop açılana kadar bekler. Yalıtım kurulu değilse hiçbir şey yüklemeden düşer.</summary>
        public static IEnumerator Boot()
        {
            Assert.IsFalse(string.IsNullOrEmpty(SaveSystem.TestDirectory), "Kayıt yalıtımı kurulu değil.");
            Assert.AreEqual(_directory, SaveSystem.TestDirectory, "Kayıt yalıtımı başka bir klasörü gösteriyor.");
            Assert.IsTrue(Directory.Exists(_directory), "Geçici kayıt klasörü yok.");

            SceneManager.LoadScene(BootScene);
            yield return WaitForScene("Shop");
        }

        /// <summary>Boş sahneye geçer ve kalıcı yöneticileri yok eder (uygulamanın kapanması; kayıt yazmaz).</summary>
        public static IEnumerator Shutdown()
        {
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene("SmokeEmpty" + ++_emptySceneCount);
            var old = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded)
                {
                    old.Add(scene);
                }
            }

            SceneManager.SetActiveScene(empty);
            foreach (Scene scene in old)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
                yield return Until(() => unload == null || unload.isDone, "Sahne kapanmadı.");
            }

            if (GameManager.Instance != null)
            {
                Object.Destroy(GameManager.Instance.gameObject);
            }

            yield return Until(() => GameManager.Instance == null && SaveSystem.Instance == null && EconomyManager.Instance == null,
                "Kalıcı yöneticiler temizlenmedi.");
        }

        // ------------------------------------------------------------------ Bekleme

        /// <summary>Sahne açılana ve Start'lar çalışana kadar bekler.</summary>
        public static IEnumerator WaitForScene(string sceneName)
        {
            yield return Until(() => SceneManager.GetActiveScene().name == sceneName && SceneManager.GetActiveScene().isLoaded,
                sceneName + " sahnesi açılmadı.");
            yield return null;
            yield return null;
        }

        /// <summary>Koşul sağlanana kadar bekler; gerçek zamanlı süre dolarsa test düşer.</summary>
        public static IEnumerator Until(Func<bool> condition, string message, float timeout = DefaultTimeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                {
                    Assert.Fail($"{timeout} sn içinde olmadı: {message}");
                }

                yield return null;
            }
        }

        /// <summary>
        /// İç içe senaryoları tek enumerator'a açar; böylece içteki Assert hataları Unity coroutine'inde kaybolmaz.
        /// </summary>
        public static IEnumerator Flatten(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            try
            {
                while (stack.Count > 0)
                {
                    IEnumerator top = stack.Peek();
                    if (!top.MoveNext())
                    {
                        stack.Pop();
                        DisposeEnumerator(top);
                    }
                    else if (top.Current is IEnumerator inner)
                    {
                        stack.Push(inner);
                    }
                    else
                    {
                        yield return top.Current;
                    }
                }
            }
            finally
            {
                // Hata yarıda keserse iç enumerator'ların finally'leri (ör. yalıtımın kalkması) yine çalışır.
                while (stack.Count > 0)
                {
                    DisposeEnumerator(stack.Pop());
                }
            }
        }

        private static void DisposeEnumerator(IEnumerator enumerator)
        {
            if (enumerator is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        // ------------------------------------------------------------------ Arama ve girdi

        /// <summary>Açık sahnelerdeki bileşeni (kapalı nesneler dahil) bulur; yoksa test düşer.</summary>
        public static T Find<T>() where T : Component
        {
            T found = Object.FindObjectsOfType<T>(true).FirstOrDefault();
            Assert.IsNotNull(found, $"Sahnede {typeof(T).Name} yok.");
            return found;
        }

        /// <summary>Serileşmiş (private) alandaki referans; boşsa test düşer.</summary>
        public static T Ref<T>(Object owner, string field) where T : Object
        {
            using (var serialized = new SerializedObject(owner))
            {
                SerializedProperty property = serialized.FindProperty(field);
                Assert.IsNotNull(property, $"{owner.GetType().Name}.{field} alanı yok.");
                var value = property.objectReferenceValue as T;
                Assert.IsNotNull(value, $"{owner.GetType().Name}.{field} atanmamış.");
                return value;
            }
        }

        /// <summary>Alandaki butona basar; buton görünür ve basılabilir olmalıdır.</summary>
        public static void Click(Object owner, string field)
        {
            var button = Ref<Button>(owner, field);
            Assert.IsTrue(button.isActiveAndEnabled && button.IsInteractable(), button.name + " basılabilir değil.");
            button.onClick.Invoke();
        }

        /// <summary>Hedefin ortasındaki yapay dokunuş (Overlay Canvas).</summary>
        public static PointerEventData PointerAt(Component target)
        {
            var rect = (RectTransform)target.transform;
            Vector3 world = rect.TransformPoint(rect.rect.center);
            return new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, world) };
        }

        public static RecipeData Recipe(int index) => GameManager.Instance.Config.kitchen.recipes[index];
    }
}
