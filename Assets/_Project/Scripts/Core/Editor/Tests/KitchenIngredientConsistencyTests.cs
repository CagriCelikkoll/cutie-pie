using System.Collections.Generic;
using CutiePie.Core.Data;
using CutiePie.UI;
using NUnit.Framework;
using UnityEditor;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// Malzeme verisinin tek kaynağı RecipeData.ingredients'tır (Core); tezgâhın RecipeStepsData'sı yalnızca miktar ve ipucu taşır.
    /// Bu test iki tarafın ayrışmadığını denetler: tarifteki her malzemenin tezgâh kaydı vardır, tezgâhta tarifte olmayan kayıt yoktur.
    /// </summary>
    public class KitchenIngredientConsistencyTests
    {
        private const string GameConfigPath = "Assets/_Project/Data/GameConfig.asset";
        private const string LibraryPath = "Assets/_Project/Data/Tezgah/RecipeStepsLibrary.asset";

        [Test]
        public void EveryRecipeIngredient_HasMatchingCounterEntry_AndViceVersa()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var library = AssetDatabase.LoadAssetAtPath<RecipeStepsLibrary>(LibraryPath);
            Assert.IsNotNull(config, GameConfigPath);
            Assert.IsNotNull(config.kitchen, "GameConfig.kitchen");
            Assert.IsNotNull(library, LibraryPath);
            Assert.IsNotEmpty(config.kitchen.recipes, "GameConfig.kitchen.recipes");

            var problems = new List<string>();
            foreach (RecipeData recipe in config.kitchen.recipes)
            {
                if (recipe == null)
                {
                    problems.Add("GameConfig.kitchen.recipes içinde boş kayıt");
                    continue;
                }

                RecipeStepsData steps = library.Find(recipe.id);
                if (steps == null)
                {
                    problems.Add($"{recipe.id}: RecipeStepsLibrary'de tezgâh adımları yok");
                    continue;
                }

                if (recipe.ingredients == null || recipe.ingredients.Length == 0)
                {
                    problems.Add($"{recipe.id}: RecipeData.ingredients boş");
                    continue;
                }

                var seen = new HashSet<IngredientData>();
                foreach (IngredientData ingredient in recipe.ingredients)
                {
                    if (ingredient == null)
                    {
                        problems.Add($"{recipe.id}: RecipeData.ingredients içinde boş kayıt");
                    }
                    else if (!seen.Add(ingredient))
                    {
                        problems.Add($"{recipe.id}: '{ingredient.id}' tarifte iki kez var");
                    }
                    else if (steps.Find(ingredient) == null)
                    {
                        problems.Add($"{recipe.id}: '{ingredient.id}' için {steps.name} kaydı yok");
                    }
                }

                foreach (IngredientEntry entry in steps.ingredients ?? new IngredientEntry[0])
                {
                    if (entry == null || entry.ingredient == null)
                    {
                        problems.Add($"{steps.name}: malzemesi boş kayıt");
                    }
                    else if (!seen.Contains(entry.ingredient))
                    {
                        problems.Add($"{steps.name}: '{entry.ingredient.id}' {recipe.id} tarifinde yok");
                    }
                }
            }

            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
