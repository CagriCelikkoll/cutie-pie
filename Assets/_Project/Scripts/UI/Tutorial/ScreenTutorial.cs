using System;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Bir ekranın ilk açılış rehberi (G34): kimlik, balonlar ve onları gösterecek TutorialOverlay.
    /// TryShow yalnızca bu rehber daha önce gösterilmediyse (TutorialProgress) ve katman boştaysa açar.
    /// Kim çağırır:
    /// - showOnStart işaretliyse kendi Start'ı (Pastane: ShopTutorial.prefab).
    /// - Ekranın kendisi (CakeCabinetPanel.Show, OrderBoard açılınca) ya da SalonTutorial (ilk müşteri oturunca).
    /// Hedefi çalışma anında belli olan balonlar (ör. panodaki ilk fiş) TryShow'dan önce SetTargets ile verilir.
    /// Eylem bekleyen balonlarda (G40) rehberi açan bileşen ShowStep ile balon seçer.
    /// </summary>
    public class ScreenTutorial : MonoBehaviour
    {
        [Tooltip("TutorialIds'teki kimlik (ör. shop).")]
        [SerializeField] private string tutorialId;

        [SerializeField] private TutorialOverlay overlay;

        [Tooltip("Sahne açılınca (Start) kendiliğinden gösterilsin mi.")]
        [SerializeField] private bool showOnStart;

        [SerializeField] private TutorialStep[] steps = Array.Empty<TutorialStep>();

        // Deliklerin ve okun değmeyeceği öğeler (çalışma anında SetAvoid ile; ör. Mutfak üst barı).
        private Transform[] avoid = Array.Empty<Transform>();

        public string TutorialId => tutorialId;

        public TutorialOverlay Overlay => overlay;

        /// <summary>Bu rehber daha önce gösterildi mi.</summary>
        public bool IsDone => TutorialProgress.IsShown(tutorialId);

        public bool IsOpen => overlay != null && overlay.IsOpen;

        /// <summary>Gösterilen balonun bu rehberdeki sırası; rehber kapalıysa -1.</summary>
        public int CurrentStepIndex => IsOpen && overlay.CurrentStep != null ? Array.IndexOf(steps, overlay.CurrentStep) : -1;

        /// <summary>Gösterilen balon eylem bekliyor mu (TutorialStep.waitForAction)?</summary>
        public bool IsWaitingForAction => IsOpen && overlay.IsWaitingForAction;

        private void Start()
        {
            if (overlay == null)
            {
                Debug.LogError($"[ScreenTutorial] '{tutorialId}' için TutorialOverlay atanmamış.", this);
                return;
            }

            if (showOnStart)
            {
                TryShow();
            }
        }

        /// <summary>Balonun hedeflerini değiştirir (sıra dışıysa yok sayılır).</summary>
        public void SetTargets(int stepIndex, params Transform[] targets)
        {
            if (steps != null && stepIndex >= 0 && stepIndex < steps.Length && steps[stepIndex] != null)
            {
                steps[stepIndex].targets = targets ?? Array.Empty<Transform>();
            }
        }

        /// <summary>
        /// Balonun (aşçı + balon) kapatmaması gereken ek öğeleri verir (sıra dışıysa yok sayılır). Vurgulanmazlar; balon değişmeden
        /// önce verilir (eylem bekleyen balonda yerler balon gösterilirken ölçülür).
        /// </summary>
        public void SetKeepClear(int stepIndex, params Transform[] items)
        {
            if (steps != null && stepIndex >= 0 && stepIndex < steps.Length && steps[stepIndex] != null)
            {
                steps[stepIndex].keepClear = items ?? Array.Empty<Transform>();
            }
        }

        /// <summary>Deliklerin ve okun değmeyeceği öğeleri verir (her TryShow'dan önce yenilenebilir).</summary>
        public void SetAvoid(Transform[] items)
        {
            avoid = items ?? Array.Empty<Transform>();
        }

        /// <summary>Daha önce gösterilmediyse rehberi açar. Açıldıysa true.</summary>
        public bool TryShow()
        {
            if (overlay == null || IsDone || overlay.IsOpen || !isActiveAndEnabled)
            {
                return false;
            }

            return overlay.Show(tutorialId, steps, avoid);
        }

        /// <summary>
        /// Açık rehberde verilen sıradaki balona geçer (ileri ya da geri; eylem bekleyen balonlar için, G40).
        /// Hedefler önceden SetTargets ile verilir; balon zaten gösteriliyorsa değişmez. Rehber kapalıysa ya da sıra dışıysa false.
        /// </summary>
        public bool ShowStep(int stepIndex)
        {
            if (!IsOpen || steps == null || stepIndex < 0 || stepIndex >= steps.Length)
            {
                return false;
            }

            return overlay.ShowStep(steps[stepIndex]);
        }
    }
}
