using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.UI.Testing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace CutiePie.UI.Editor
{
    /// <summary>
    /// Yalnızca editörde: mutfak akışını (Pasta Dolabı → Tezgâh adım 1–3 → Dolap → "Çıkar" → Süsle/Dilimle adım 4–5 → Dolap)
    /// Kitchen.unity'ye dokunmadan denemek için Scenes/Test/KitchenFlowTest.unity'yi baştan kurar ("Cutie Pie/Test/Mutfak Akış
    /// Test Sahnesini Kur", tekrar çalıştırılabilir; var olan test sahnesinin üzerine yazar).
    /// Önce Pasta Dolabı, Tezgâh ve Süsle/Dilimle prefab'larını yerinde günceller, sonra sahneye kamera, EventSystem, üç panel,
    /// (varsa) geliştirme mağazası ve Boot'taki yöneticilerin kopyası + KitchenFlowTestHarness'i koyar.
    /// Paneller kendi Canvas'larıyla doğrudan sahne köküne InstantiatePrefab ile konur. Mağaza prefab'ı yeniden kurulmaz,
    /// olduğu gibi kullanılır (yoksa kilitli fırın yalnızca log yazar).
    /// Sahne Build Settings'te değildir; Play'e basınca Boot atlanır, kaydı harness yükler.
    /// </summary>
    public static class KitchenFlowTestSceneBuilder
    {
        private const string MenuPath = "Cutie Pie/Test/Mutfak Akış Test Sahnesini Kur";
        private const string ScenePath = "Assets/_Project/Scenes/Test/KitchenFlowTest.unity";
        private const string GameConfigPath = "Assets/_Project/Data/GameConfig.asset";
        private const string UpgradesPrefabPath = UIBuilderKit.PrefabFolder + "/UpgradesPanel.prefab";
        private const string MainCameraTag = "MainCamera";
        private const string DialogTitle = "Mutfak Akış Test Sahnesi";

        // Kamera yalnızca boş ekranı temizler; ekranı panellerin kendi Canvas'ları çizer.
        private const float CameraSize = 5.4f;
        private const float CameraZ = -10f;

        [MenuItem(MenuPath)]
        private static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(DialogTitle, "Önce Play modundan çıkın.", "Tamam");
                return;
            }

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config == null)
            {
                EditorUtility.DisplayDialog(DialogTitle, $"{GameConfigPath} bulunamadı.", "Tamam");
                return;
            }

            // Açık sahnede kaydedilmemiş değişiklik varsa kullanıcıya sorulur; vazgeçerse hiçbir şey yapılmaz.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            GameObject cabinetPrefab = CakeCabinetUIBuilder.BuildPrefabs();
            GameObject counterPrefab = CounterUIBuilder.BuildPrefabs();
            GameObject finishPrefab = CakeFinishUIBuilder.BuildPrefabs();
            CounterSettings counterSettings = CounterUIBuilder.GetOrCreateSettings();
            var upgradesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UpgradesPrefabPath);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera(counterSettings.backgroundColor);
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var cabinetInstance = (GameObject)PrefabUtility.InstantiatePrefab(cabinetPrefab, scene);
            var counterInstance = (GameObject)PrefabUtility.InstantiatePrefab(counterPrefab, scene);

            CakeFinishPanel finish = null;
            if (finishPrefab != null)
            {
                var finishInstance = (GameObject)PrefabUtility.InstantiatePrefab(finishPrefab, scene);
                finish = finishInstance.GetComponent<CakeFinishPanel>();
            }
            else
            {
                Debug.LogWarning("[KitchenFlowTestSceneBuilder] CakeFinishPanel kurulamadı; \"Çıkar\" doğrudan toplayacak.");
            }

            UpgradesPanel upgrades = null;
            if (upgradesPrefab != null)
            {
                var upgradesInstance = (GameObject)PrefabUtility.InstantiatePrefab(upgradesPrefab, scene);
                upgrades = upgradesInstance.GetComponent<UpgradesPanel>();
            }
            else
            {
                Debug.LogWarning($"[KitchenFlowTestSceneBuilder] {UpgradesPrefabPath} yok; kilitli fırın yalnızca log yazacak.");
            }

            CreateManagers(config, cabinetInstance.GetComponent<CakeCabinetPanel>(), counterInstance.GetComponent<CounterPanel>(),
                finish, upgrades);

            UIBuilderKit.EnsureFolder(System.IO.Path.GetDirectoryName(ScenePath)?.Replace('\\', '/'));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError($"[KitchenFlowTestSceneBuilder] Sahne kaydedilemedi: {ScenePath}");
                return;
            }

            Selection.activeGameObject = counterInstance;
            Debug.Log($"[KitchenFlowTestSceneBuilder] Test sahnesi kuruldu: {ScenePath}. Play'e basın; dolaptan bir pasta seçin.");
        }

        private static void CreateCamera(Color background)
        {
            var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            go.tag = MainCameraTag;
            go.transform.position = new Vector3(0f, 0f, CameraZ);

            Camera camera = go.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = CameraSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
        }

        // Boot'taki Managers objesinin kopyası; üçü de aynı GameConfig'i kullanır.
        private static void CreateManagers(GameConfig config, CakeCabinetPanel cabinet, CounterPanel counter, CakeFinishPanel finish,
            UpgradesPanel upgrades)
        {
            var go = new GameObject("TestManagers");
            SetConfig(go.AddComponent<GameManager>(), config);
            SetConfig(go.AddComponent<SaveSystem>(), config);
            SetConfig(go.AddComponent<EconomyManager>(), config);

            KitchenFlowTestHarness harness = go.AddComponent<KitchenFlowTestHarness>();
            var so = new SerializedObject(harness);
            so.FindProperty("cabinet").objectReferenceValue = cabinet;
            so.FindProperty("counter").objectReferenceValue = counter;
            so.FindProperty("upgrades").objectReferenceValue = upgrades;
            so.FindProperty("finish").objectReferenceValue = finish;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetConfig(Component component, GameConfig config)
        {
            var so = new SerializedObject(component);
            SerializedProperty property = so.FindProperty("config");
            if (property == null)
            {
                Debug.LogError($"[KitchenFlowTestSceneBuilder] {component.GetType().Name} bileşeninde 'config' alanı yok.");
                return;
            }

            property.objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
