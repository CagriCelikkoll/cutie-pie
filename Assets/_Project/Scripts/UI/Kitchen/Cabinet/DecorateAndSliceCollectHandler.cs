using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// G25 toplama: "Çıkar" süsleme/dilimleme ekranını (CakeFinishPanel) açar. Parti ekran boyunca fırında Ready kalır;
    /// Core'u (Ovens.CollectWithDecoration ya da süslemeden bırakılınca Ovens.Collect) yalnızca panel, akışın sonunda çağırır.
    /// Bağlama (KitchenScreen / test sahnesi):
    ///   cabinet.CollectHandler = new DecorateAndSliceCollectHandler(finishPanel);
    ///   finishPanel.Opened → dolabı gizle, finishPanel.Closed → dolabı göster.
    /// Panel zaten bir partiyle meşgulse ikinci "Çıkar" yok sayılır. Panel atanmamışsa (yanlış kurulum) oyuncu takılmasın diye
    /// eski davranışa (DirectOvenCollectHandler, bonussuz) düşer ve uyarı yazar.
    /// </summary>
    public sealed class DecorateAndSliceCollectHandler : ICabinetCollectHandler
    {
        private readonly CakeFinishPanel panel;

        public DecorateAndSliceCollectHandler(CakeFinishPanel panel)
        {
            this.panel = panel;
        }

        public void Collect(int ovenIndex)
        {
            if (panel == null)
            {
                Debug.LogWarning("[DecorateAndSliceCollectHandler] CakeFinishPanel atanmamış; parti süslemeden toplanıyor.");
                DirectOvenCollectHandler.Instance.Collect(ovenIndex);
                return;
            }

            if (panel.IsBusy)
            {
                return;
            }

            if (!panel.Begin(ovenIndex))
            {
                Debug.LogWarning($"[DecorateAndSliceCollectHandler] Fırın {ovenIndex} için süsleme açılamadı.");
            }
        }
    }
}
