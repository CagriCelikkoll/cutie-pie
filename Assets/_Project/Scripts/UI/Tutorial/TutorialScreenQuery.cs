using System;
using System.Collections.Generic;
using CutiePie.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Rehberin, sahibi olmadığı ekran parçalarını bulmak için kullandığı salt okuma sorguları (hiçbir şeyi değiştirmez).
    /// </summary>
    public static class TutorialScreenQuery
    {
        /// <summary>
        /// Ekranın üst barındaki öğeler (Geri, başlık, altın, Siparişler...): verilen panelin dışındaki görünür altın
        /// göstergesinin (CurrencyDisplay) bulunduğu güvenli alan kutusunun görünür çocukları. Mutfak üst barı altyapı
        /// sahnesindedir; panel ona referans tutmadığı için böyle bulunur. Bulunamazsa boş dizi.
        /// </summary>
        public static Transform[] FindTopBarItems(Transform excludeRoot)
        {
            foreach (CurrencyDisplay display in UnityEngine.Object.FindObjectsOfType<CurrencyDisplay>())
            {
                if (excludeRoot != null && display.transform.IsChildOf(excludeRoot))
                {
                    continue;
                }

                SafeArea safeArea = display.GetComponentInParent<SafeArea>();
                Transform bar = safeArea != null ? safeArea.transform : display.transform.parent;
                if (bar == null)
                {
                    continue;
                }

                var items = new List<Transform>();
                for (int i = 0; i < bar.childCount; i++)
                {
                    Transform child = bar.GetChild(i);
                    if (child.gameObject.activeInHierarchy && child.GetComponentInChildren<Graphic>() != null)
                    {
                        items.Add(child);
                    }
                }

                return items.ToArray();
            }

            return Array.Empty<Transform>();
        }
    }
}
