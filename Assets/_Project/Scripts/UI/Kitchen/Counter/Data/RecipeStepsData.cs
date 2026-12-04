using System;
using CutiePie.Core.Data;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>
    /// Bir tarifin tezgâhtaki sunumu (G23: malzeme miktarları, aşçının cümleleri ve karıştırma; G25: pişmiş kekin tabanı).
    /// Tarif id'siyle RecipeData'ya (Core) eşleşir. Hangi malzemelerin hangi sırayla görüneceği burada değil,
    /// yalnızca RecipeData.ingredients'tadır; buradaki kayıtlar yalnızca o malzemelerin miktarını ve ipucunu taşır.
    /// Asset'ler: Assets/_Project/Data/Tezgah/Steps_&lt;recipeId&gt;.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "Steps_", menuName = "Cutie Pie/Counter/Recipe Steps")]
    public class RecipeStepsData : ScriptableObject
    {
        [Tooltip("RecipeData.id ile aynı (ör. cake_chocolate).")]
        public string recipeId;

        [Tooltip("RecipeData.ingredients'taki her malzemenin miktarı ve aşçının cümlesi. Sıra önemsizdir; " +
                 "tepsideki sıra RecipeData.ingredients'tan gelir.")]
        public IngredientEntry[] ingredients;

        [Tooltip("Karıştırma için kasede çizilmesi gereken tam tur sayısı (yön serbest).")]
        [Min(1)] public int mixTurns = 3;

        [Tooltip("Karıştırma başlarken hamurun rengi.")]
        public Color batterStartColor = new Color(0.95f, 0.9f, 0.82f, 1f);

        [Tooltip("Karıştırma bitince hamurun rengi (çikolatalı kahve, çilekli pembe).")]
        public Color batterReadyColor = new Color(0.48f, 0.29f, 0.2f, 1f);

        [Tooltip("G25 Süsle/Dilimle: pişmiş kekin görünümü (CakePartData, tür: Base; Data/Kitchen/Parts'tan, salt okunur). " +
                 "Doğru krema ve süs burada değil, RecipeData.perfectFrosting / perfectTopping'tedir (Core).")]
        public CakePartData cakeBase;

        /// <summary>Malzemenin sunum kaydı; yoksa null.</summary>
        public IngredientEntry Find(IngredientData ingredient)
        {
            if (ingredient == null || ingredients == null)
            {
                return null;
            }

            return Array.Find(ingredients, e => e != null && e.ingredient == ingredient);
        }
    }

    /// <summary>Tarifteki bir malzemenin tezgâh sunumu: miktar ve aşçının cümlesi.</summary>
    [Serializable]
    public class IngredientEntry
    {
        [Tooltip("Hangi malzemenin kaydı (Core IngredientData; Data/Kitchen/Ingredients'tan, salt okunur).")]
        public IngredientData ingredient;

        [Tooltip("Yerelleştirme anahtarı: miktar (ör. kitchen.counter.amount.cups_2 → \"2 bardak\").")]
        public string amountKey;

        [Tooltip("Yerelleştirme anahtarı: aşçının bu malzemeyi önerdiği cümle (ör. \"Şimdi kakaoyu kaseye at!\"). " +
                 "Türkçede ek isme göre değiştiği için her malzemenin cümlesi ayrı yazılır.")]
        public string hintKey;
    }
}
