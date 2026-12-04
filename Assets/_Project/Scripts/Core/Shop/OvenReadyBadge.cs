namespace CutiePie.Core.Shop
{
    /// <summary>
    /// Shop'ta mutfak penceresinin üstündeki "N pasta hazır" rozeti. Değer GameManager.Instance.Ovens.ReadyCount'tan gelir.
    /// Açılışta toplu sorgulanır (OvenReady açılışta Boot'ta yayınlandığı için Shop onu kaçırır); Shop açıkken
    /// GameEvents.OvenReady ve BatchCollected ile yenilenir. Hazır fırın yoksa hap gizlenir. Görünüm: CountBadge.
    /// </summary>
    public class OvenReadyBadge : CountBadge
    {
        protected override int GetCount() =>
            GameManager.Instance != null && GameManager.Instance.Ovens != null ? GameManager.Instance.Ovens.ReadyCount : 0;

        protected override void Subscribe()
        {
            GameEvents.OvenReady += HandleOvenReady;
            GameEvents.BatchCollected += HandleBatchCollected;
        }

        protected override void Unsubscribe()
        {
            GameEvents.OvenReady -= HandleOvenReady;
            GameEvents.BatchCollected -= HandleBatchCollected;
        }

        private void HandleOvenReady(int ovenIndex) => Refresh();

        private void HandleBatchCollected(string productId, int slices) => Refresh();
    }
}
