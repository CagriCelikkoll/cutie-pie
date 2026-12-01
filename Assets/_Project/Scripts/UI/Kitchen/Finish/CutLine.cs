using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CutiePie.UI
{
    /// <summary>
    /// Dilimle adımında (G25) kekin üstündeki tek kesik çizgi. Kök, çizgi boyunca döndürülmüş geniş ve görünmez bir dokunma
    /// alanıdır (yerel x ekseni çizginin yönü). Dokununca Tapped yayınlanır; kesmeyi CakeFinishPanel başlatır (PlayCut).
    /// Kesme: bıçak çizgi boyunca kayar, arkasında düz "kesik" çizgi dolar; bitince çizgi parçaları gizlenir.
    /// Kesilen çizgi artık dokunma almaz (merkezde üst üste binen çizgileri örtmez).
    /// Kapanırsa (OnDisable) yarıdaki kesme görsel olarak tamamlanır ama bitiş geri çağrısı çalışmaz.
    /// Animasyon gerçek zamanla akar (Time.unscaledDeltaTime).
    /// </summary>
    public class CutLine : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private CakeFinishSettings settings;

        [Tooltip("Kökteki görünmez dokunma alanı.")]
        [SerializeField] private Image hitArea;

        [Tooltip("Kesilmemiş hâldeki çizgi parçalarının kutusu.")]
        [SerializeField] private GameObject dashes;

        [Tooltip("Kesik çizgi (Filled, yatay); kesme ilerledikçe dolar.")]
        [SerializeField] private Image cut;

        [Tooltip("Çizgi boyunca kayan bıçak.")]
        [SerializeField] private RectTransform knife;

        /// <summary>Kesilmemiş çizgiye dokunuldu.</summary>
        public event Action<CutLine> Tapped;

        private Coroutine routine;
        private Action cutDone;

        public bool IsCut { get; private set; }

        public bool IsCutting => routine != null;

        // Kapanırken (sahne değişimi, panel kapanışı) yarıdaki kesme görsel olarak biter ama geri çağrı çalışmaz:
        // kapanan ekran yüzünden parti toplanmaz (parti fırında Ready kalır).
        private void OnDisable()
        {
            if (IsCutting)
            {
                StopRoutine();
                cutDone = null;
                Finish();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsCut && !IsCutting)
            {
                Tapped?.Invoke(this);
            }
        }

        /// <summary>Çizgiyi kesilmemiş hâle döndürür (yeni pasta).</summary>
        public void ResetLine()
        {
            StopRoutine();
            cutDone = null;
            IsCut = false;
            KitchenUIUtil.SetActive(dashes, true);
            KitchenUIUtil.SetActive(knife, false);
            if (cut != null)
            {
                cut.fillAmount = 0f;
                KitchenUIUtil.SetActive(cut, false);
            }

            SetHit(true);
        }

        /// <summary>Bıçak animasyonuyla keser; bitince done çağrılır. Zaten kesik ya da kesiliyorsa bir şey yapmaz.</summary>
        public void PlayCut(Action done)
        {
            if (IsCut || IsCutting)
            {
                return;
            }

            cutDone = done;
            if (!isActiveAndEnabled)
            {
                Finish();
                return;
            }

            SetHit(false);
            routine = StartCoroutine(CutRoutine());
        }

        /// <summary>
        /// Kesilmemiş çizgiyi animasyonsuz keser; done hemen çağrılır (test aracı). Yarıdaki kesme varsa onun geri çağrısının
        /// yerine done geçer.
        /// </summary>
        public void CutNow(Action done)
        {
            if (IsCut)
            {
                return;
            }

            StopRoutine();
            cutDone = done;
            Finish();
        }

        private IEnumerator CutRoutine()
        {
            var lineTf = (RectTransform)transform;
            float half = lineTf.rect.width * 0.5f;
            float duration = settings != null ? settings.knifeDuration : 0.35f;

            if (cut != null)
            {
                cut.fillAmount = 0f;
                KitchenUIUtil.SetActive(cut, true);
            }

            KitchenUIUtil.SetActive(knife, true);
            Vector2 knifeStart = knife != null ? knife.anchoredPosition : Vector2.zero;

            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (cut != null)
                {
                    cut.fillAmount = k;
                }

                if (knife != null)
                {
                    knife.anchoredPosition = new Vector2(Mathf.Lerp(-half, half, k), knifeStart.y);
                }

                yield return null;
            }

            routine = null;
            Finish();
        }

        // Son hâl: çizgi parçaları gizli, kesik çizgi tam, bıçak gizli; geri çağrı bir kez çalışır.
        private void Finish()
        {
            IsCut = true;
            SetHit(false);
            KitchenUIUtil.SetActive(dashes, false);
            KitchenUIUtil.SetActive(knife, false);
            if (cut != null)
            {
                cut.fillAmount = 1f;
                KitchenUIUtil.SetActive(cut, true);
            }

            Action done = cutDone;
            cutDone = null;
            done?.Invoke();
        }

        private void StopRoutine()
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }
        }

        private void SetHit(bool value)
        {
            if (hitArea != null)
            {
                hitArea.raycastTarget = value;
            }
        }
    }
}
