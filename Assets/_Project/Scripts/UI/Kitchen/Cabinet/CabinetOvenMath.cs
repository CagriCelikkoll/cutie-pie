using CutiePie.Core;
using CutiePie.Core.Data;
using CutiePie.Kitchen;

namespace CutiePie.UI
{
    /// <summary>
    /// Pasta Dolabı'nın fırın hesapları (G24): şerit özeti ve dolap kapasitesi. Yalnızca okur; servisi değiştirmez.
    /// Kapasitenin tek kaynağı Core'dur: StockManager.GetCapacity (KitchenSettings.cabinetCapacityPerProduct).
    /// </summary>
    public static class CabinetOvenMath
    {
        /// <summary>Fırın şeridi için özet.</summary>
        public struct Summary
        {
            /// <summary>Pişen fırın sayısı.</summary>
            public int Baking;

            /// <summary>Hazır (toplanmayı bekleyen) fırın sayısı.</summary>
            public int Ready;

            /// <summary>Pişen fırınlar içinde en yakın bitişe kalan saniye; pişen yoksa 0.</summary>
            public float NearestRemaining;

            /// <summary>En küçük indeksli hazır fırın; yoksa -1.</summary>
            public int FirstReady;

            public bool IsEmpty => Baking == 0 && Ready == 0;
        }

        public static Summary Summarize(IOvenService ovens)
        {
            var summary = new Summary { FirstReady = -1 };
            if (ovens == null)
            {
                return summary;
            }

            float nearest = float.MaxValue;
            for (int i = 0; i < ovens.Count; i++)
            {
                switch (ovens.GetState(i))
                {
                    case OvenState.Ready:
                        summary.Ready++;
                        if (summary.FirstReady < 0)
                        {
                            summary.FirstReady = i;
                        }

                        break;
                    case OvenState.Baking:
                        summary.Baking++;
                        float remaining = ovens.GetRemainingSeconds(i);
                        if (remaining < nearest)
                        {
                            nearest = remaining;
                        }

                        break;
                }
            }

            summary.NearestRemaining = summary.Baking > 0 ? nearest : 0f;
            return summary;
        }

        /// <summary>
        /// Fırınlarda (pişen + hazır) bu ürüne gelecek dilim: her parti için tarifin slicesPerBatch değeri.
        /// Kusursuz süsleme bonusu sayılmaz (taşarsa Core kırpar).
        /// </summary>
        public static int SlicesInOvens(IOvenService ovens, KitchenSettings kitchen, string productId)
        {
            if (ovens == null || kitchen == null || string.IsNullOrEmpty(productId))
            {
                return 0;
            }

            int slices = 0;
            for (int i = 0; i < ovens.Count; i++)
            {
                if (ovens.GetState(i) == OvenState.Empty)
                {
                    continue;
                }

                RecipeData recipe = kitchen.FindRecipe(ovens.GetRecipeId(i));
                if (recipe != null && recipe.product != null && recipe.product.id == productId)
                {
                    slices += recipe.slicesPerBatch;
                }
            }

            return slices;
        }

        /// <summary>
        /// Dolap dolu mu: stoktaki dilim + fırındaki o üründen gelecek dilim ≥ kapasite. Kapasite yoksa (0) hiç dolmaz.
        /// </summary>
        public static bool IsFull(StockManager stock, IOvenService ovens, KitchenSettings kitchen, RecipeData recipe)
        {
            if (stock == null || recipe == null || recipe.product == null)
            {
                return false;
            }

            string productId = recipe.product.id;
            int capacity = stock.GetCapacity(productId);
            return capacity > 0 && stock.Get(productId) + SlicesInOvens(ovens, kitchen, productId) >= capacity;
        }
    }
}
