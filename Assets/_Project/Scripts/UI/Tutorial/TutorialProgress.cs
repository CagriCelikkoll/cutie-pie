using System.Collections.Generic;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>Rehberi olan ekranların kimlikleri (PlayerPrefs anahtarının son parçası).</summary>
    public static class TutorialIds
    {
        public const string Shop = "shop";
        public const string Salon = "salon";
        public const string Cabinet = "cabinet";
        public const string Orders = "orders";

        /// <summary>Sıfırlamada temizlenen tüm kimlikler; yeni rehber eklenince buraya da eklenir.</summary>
        public static readonly string[] All = { Shop, Salon, Cabinet, Orders };
    }

    /// <summary>
    /// Hangi ekranın rehberinin gösterildiğini cihazda (PlayerPrefs) tutar. Core'daki SaveData'ya dokunmaz;
    /// bu yüzden "Kaydı sil" menüsü rehberi sıfırlamaz ("Cutie Pie/Rehber/Rehberi Sıfırla" ya da Ayarlar'daki düğme sıfırlar).
    /// </summary>
    public static class TutorialProgress
    {
        private const string KeyPrefix = "cutiepie.tutorial.";
        private const int ShownValue = 1;

#if UNITY_EDITOR
        /// <summary>
        /// Yalnızca editör testleri. null değilken (içi boş olsa bile) okuma ve yazma buraya gider;
        /// PlayerPrefs'e hiç dokunulmaz. Oyun derlemesinde bu alan yoktur. Test bitince null yapılır.
        /// </summary>
        public static Dictionary<string, int> TestStore;
#endif

        public static bool IsShown(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

#if UNITY_EDITOR
            if (TestStore != null)
            {
                return TestStore.TryGetValue(id, out int value) && value == ShownValue;
            }
#endif
            return PlayerPrefs.GetInt(KeyPrefix + id, 0) == ShownValue;
        }

        public static void MarkShown(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

#if UNITY_EDITOR
            if (TestStore != null)
            {
                TestStore[id] = ShownValue;
                return;
            }
#endif
            PlayerPrefs.SetInt(KeyPrefix + id, ShownValue);
            PlayerPrefs.Save();
        }

        /// <summary>Tüm rehberler, ekranları bir sonraki açılışta yeniden gösterilir.</summary>
        public static void ResetAll()
        {
#if UNITY_EDITOR
            if (TestStore != null)
            {
                foreach (string id in TutorialIds.All)
                {
                    TestStore.Remove(id);
                }

                return;
            }
#endif
            foreach (string id in TutorialIds.All)
            {
                PlayerPrefs.DeleteKey(KeyPrefix + id);
            }

            PlayerPrefs.Save();
        }
    }
}
