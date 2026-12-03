using CutiePie.Core;
using CutiePie.Core.Shop;

namespace CutiePie.Kitchen
{
    /// <summary>
    /// Mutfak üst barındaki "Siparişler" butonunun bekleyen sipariş rozeti. Değer Orders.Board.Count'tan gelir,
    /// GameEvents.CustomOrderBoardChanged ile yenilenir; fiş yoksa gizlenir. Görünüm: CountBadge.
    /// </summary>
    public class OrderCountBadge : CountBadge
    {
        protected override int GetCount() => CountOf(GameManager.Instance != null ? GameManager.Instance.Orders : null);

        /// <summary>Panodaki fiş sayısı; servis ya da pano yoksa 0.</summary>
        public static int CountOf(ICustomOrderService orders) => orders != null && orders.Board != null ? orders.Board.Count : 0;

        protected override void Subscribe() => GameEvents.CustomOrderBoardChanged += Refresh;

        protected override void Unsubscribe() => GameEvents.CustomOrderBoardChanged -= Refresh;
    }
}
