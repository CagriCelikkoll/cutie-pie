using System;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Dilimle adımında (G25) kekin üstündeki tek kesik çizgi; yerel x ekseni çizginin yönüdür. Yalnızca görünümdür ve dokunma
    /// almaz: kaydırmayı CakeSwipeArea ölçer, eşleşen çizgiyi CakeFinishPanel keser (CutNow). Kesilince çizgi parçaları gizlenir,
    /// yerine düz koyu çizgi görünür.
    /// </summary>
    public class CutLine : MonoBehaviour
    {
        [Tooltip("Kesilmemiş hâldeki çizgi parçalarının kutusu.")]
        [SerializeField] private GameObject dashes;

        [Tooltip("Kesilmiş çizgi (Filled, yatay).")]
        [SerializeField] private Image cut;

        public bool IsCut { get; private set; }

        /// <summary>Çizginin açısı (derece, yönsüz).</summary>
        public float Angle => transform.localEulerAngles.z;

        /// <summary>Çizginin uzunluğu (kek çapı).</summary>
        public float Length => ((RectTransform)transform).rect.width;

        /// <summary>Çizgiyi kesilmemiş hâle döndürür (yeni pasta).</summary>
        public void ResetLine()
        {
            IsCut = false;
            KitchenUIUtil.SetActive(dashes, true);
            KitchenUIUtil.SetActive(cut, false);
        }

        /// <summary>Kesilmemiş çizgiyi keser; done hemen çağrılır. Zaten kesikse bir şey yapmaz.</summary>
        public void CutNow(Action done)
        {
            if (IsCut)
            {
                return;
            }

            IsCut = true;
            KitchenUIUtil.SetActive(dashes, false);
            if (cut != null)
            {
                cut.fillAmount = 1f;
                KitchenUIUtil.SetActive(cut, true);
            }

            done?.Invoke();
        }
    }
}
