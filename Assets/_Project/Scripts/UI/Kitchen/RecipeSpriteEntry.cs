using System;
using UnityEngine;

namespace CutiePie.UI
{
    /// <summary>Tarif id'si → görsel eşlemesi (G26). Core'daki RecipeData'ya dokunmadan ekranların görselini seçer.</summary>
    [Serializable]
    public class RecipeSpriteEntry
    {
        [Tooltip("RecipeData.id ile aynı (ör. cake_chocolate).")]
        public string recipeId;

        public Sprite sprite;

        /// <summary>Tarifin eşlemedeki görseli; yoksa null.</summary>
        public static Sprite Find(RecipeSpriteEntry[] entries, string recipeId)
        {
            if (entries == null || string.IsNullOrEmpty(recipeId))
            {
                return null;
            }

            foreach (RecipeSpriteEntry entry in entries)
            {
                if (entry != null && entry.recipeId == recipeId && entry.sprite != null)
                {
                    return entry.sprite;
                }
            }

            return null;
        }
    }
}
