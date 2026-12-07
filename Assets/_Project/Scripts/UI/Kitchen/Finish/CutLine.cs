using System;
using UnityEngine;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Dilimle adımında (G25) kekin üstündeki tek kesik çizgi; yerel x ekseni çizginin yönüdür. Yalnızca görünümdür ve dokunma
    /// almaz: kaydırmayı CakeSwipeArea ölçer, eşleşen çizgiyi CakeFinishPanel keser (CutNow). Kesilince çizgi parçaları gizlenir,
    /// yerine düz koyu çizgi görünür.
    /// G28: çizgi pastanın üst yüzündedir. Kesilmiş düz çizgi (bu nesne) süslerin altındaki katmanda (CakeView.TopMarks),
    /// kesilecek yeri gösteren kesik çizgi (guide) süslerin ve güllerin üstündeki katmanda (CakeView.TopOverlay) durur; iki
    /// kök aynı dikdörtgeni (üst elipsi çevreleyen) kaplar. Layout ikisini aynı açıya ve boya getirir: merkez elipsin merkezi,
    /// uçlar elipsin kenarında; açı ekranda görünen açıdır (CakeFinishSettings.cutAngles).
    /// </summary>
    public class CutLine : MonoBehaviour
    {
        [Tooltip("Kesilmemiş hâldeki çizgi parçalarının kutusu (guide'ın içinde).")]
        [SerializeField] private GameObject dashes;

        [Tooltip("Kesilmiş çizgi (Filled, yatay).")]
        [SerializeField] private Image cut;

        [Tooltip("Kesik çizginin kutusu: süslerin üstündeki katmanda, bu çizgiyle aynı açı ve boyda tutulur.")]
        [SerializeField] private RectTransform guide;

        // Çizgi parçasının, parça aralığına oranı (ilk yerleşimde builder'ın boyundan okunur).
        private float dashFill = -1f;

        public bool IsCut { get; private set; }

        /// <summary>Çizginin ekrandaki açısı (derece, yönsüz).</summary>
        public float Angle => transform.localEulerAngles.z;

        /// <summary>Çizginin ekrandaki uzunluğu (uçları üst elipsin kenarında).</summary>
        public float Length => ((RectTransform)transform).rect.width;

        /// <summary>Kesik çizginin kutusu (süslerin üstündeki katmanda); yoksa null.</summary>
        public RectTransform Guide => guide;

        /// <summary>Kesik çizgi parçalarının kutusu (katman doğrulaması için); yoksa null.</summary>
        public Transform Dashes => dashes != null ? dashes.transform : null;

        /// <summary>
        /// Çizgiyi yarıçapları radii (x yatay, y dikey; üst kutunun biriminde) olan elipsin merkezine, ekranda angle derece
        /// açıyla yerleştirir; uçları elipsin kenarındadır. Çizgi parçaları yeni boya dağıtılır.
        /// </summary>
        public void Layout(Vector2 radii, float angle)
        {
            float radians = angle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            float a = Mathf.Max(radii.x, 0.0001f);
            float b = Mathf.Max(radii.y, 0.0001f);

            // Merkezden bu yönde elipsin kenarına uzaklık.
            float half = 1f / Mathf.Sqrt(cos * cos / (a * a) + sin * sin / (b * b));
            float length = half * 2f;

            Place((RectTransform)transform, angle, length);
            if (guide != null)
            {
                Place(guide, angle, length);
            }

            if (dashes != null)
            {
                var dashesTf = (RectTransform)dashes.transform;
                int count = dashesTf.childCount;
                if (count > 0)
                {
                    float oldStep = dashesTf.sizeDelta.x / count;
                    if (dashFill < 0f)
                    {
                        dashFill = oldStep > 0f ? ((RectTransform)dashesTf.GetChild(0)).sizeDelta.x / oldStep : 0.5f;
                    }

                    float step = length / count;
                    for (int i = 0; i < count; i++)
                    {
                        var dash = (RectTransform)dashesTf.GetChild(i);
                        dash.anchoredPosition = new Vector2(-length * 0.5f + step * (i + 0.5f), dash.anchoredPosition.y);
                        dash.sizeDelta = new Vector2(step * dashFill, dash.sizeDelta.y);
                    }
                }

                dashesTf.sizeDelta = new Vector2(length, dashesTf.sizeDelta.y);
            }

            if (cut != null)
            {
                RectTransform cutTf = cut.rectTransform;
                cutTf.sizeDelta = new Vector2(length, cutTf.sizeDelta.y);
            }
        }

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

        private static void Place(RectTransform tf, float angle, float length)
        {
            tf.anchoredPosition = Vector2.zero;
            tf.localRotation = Quaternion.Euler(0f, 0f, angle);
            tf.sizeDelta = new Vector2(length, tf.sizeDelta.y);
        }
    }
}
