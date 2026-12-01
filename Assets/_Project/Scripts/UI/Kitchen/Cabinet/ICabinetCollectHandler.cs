using CutiePie.Core;
using CutiePie.Kitchen;

namespace CutiePie.UI
{
    /// <summary>
    /// Pasta Dolabı'ndaki fırın şeridinde "Çıkar"a basılınca ne olacağı (G24). CakeCabinetPanel.CollectHandler ile değiştirilir.
    /// - DirectOvenCollectHandler (G24, varsayılan): dilimler doğrudan stoğa. Test ve yedek için durur.
    /// - DecorateAndSliceCollectHandler (G25, oyunda kullanılacak olan): süsleme/dilimleme ekranını açar; parti fırında Ready
    ///   kalır, akışın sonunda Ovens.CollectWithDecoration (süslemeden bırakılınca Ovens.Collect) çağrılır.
    /// </summary>
    public interface ICabinetCollectHandler
    {
        /// <summary>Hazır fırındaki partiyi topla. ovenIndex: en küçük indeksli hazır fırın.</summary>
        void Collect(int ovenIndex);
    }

    /// <summary>
    /// Varsayılan toplama: GameManager.Instance.Ovens.Collect (bonussuz). Dilimler stoğa eklenir (dolap kapasitesinde kırpılır),
    /// fırın boşalır, GameEvents.BatchCollected yayınlanır; dolap şeridi ve Shop rozeti bu olaylarla güncellenir.
    /// </summary>
    public sealed class DirectOvenCollectHandler : ICabinetCollectHandler
    {
        public static readonly DirectOvenCollectHandler Instance = new DirectOvenCollectHandler();

        public void Collect(int ovenIndex)
        {
            IOvenService ovens = GameManager.Instance != null ? GameManager.Instance.Ovens : null;
            if (ovens != null && !ovens.Collect(ovenIndex))
            {
                UnityEngine.Debug.LogWarning($"[DirectOvenCollectHandler] Fırın {ovenIndex} toplanamadı (hazır değil).");
            }
        }
    }
}
