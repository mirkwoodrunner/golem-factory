using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Economy;
using GolemFactory.PunchCards;

namespace GolemFactory.Golems
{
    /// <summary>
    /// What a golem's program takes from the tile behind it in one cycle, for the Crate screen's
    /// "Feeds Hauler #1: 2 Scrap + 1 Coke" and its Fill (docs/inventory-screens-design.md §9).
    /// Read from the program alone, never from what the golem holds or why it stalls.
    /// </summary>
    public readonly struct GolemIntake
    {
        /// <summary>Each good it takes and how many a cycle, in the program's order.</summary>
        public readonly IReadOnlyList<RecipeIngredient> Goods;

        /// <summary>Whether it carries on whatever it finds: an untyped take with no recipe to name a good.</summary>
        public readonly bool Anything;

        public bool TakesNothing => !Anything && Goods.Count == 0;

        private GolemIntake(IReadOnlyList<RecipeIngredient> goods, bool anything)
        {
            Goods = goods;
            Anything = anything;
        }

        public static GolemIntake Of(GolemProgram program)
        {
            var goods = new List<RecipeIngredient>();
            bool untyped = false;
            for (int i = 0; program != null && i < program.appendages.Count; i++)
            {
                AppendageActionDefinition card = program.appendages[i];
                if (card == null || (card.actionType != AppendageActionType.Haul && card.actionType != AppendageActionType.ExtractFromNode))
                {
                    continue;
                }
                string good = card.actionType == AppendageActionType.Haul ? program.GetItemTypeAt(i) : "";
                if (string.IsNullOrEmpty(good))
                {
                    untyped = true;
                }
                else
                {
                    Add(goods, good, program.GetQuantityAt(i));
                }
            }
            if (!untyped)
            {
                return new GolemIntake(goods, false);
            }
            // An untyped take is for the recipes' goods, where there are any: every run of every
            // Assemble uses its own, a Repeat's n more runs included, so these do add.
            var used = new List<RecipeIngredient>();
            bool recipe = false;
            for (int i = 0; i < program.appendages.Count; i++)
            {
                AppendageActionDefinition card = program.appendages[i];
                RecipeDefinition runs = card?.actionType == AppendageActionType.Assemble ? card.recipe
                    : card?.actionType == AppendageActionType.Repeat ? RepeatRules.RepeatedRecipe(program.appendages, i)
                    : null;
                if (runs == null)
                {
                    continue;
                }
                recipe = true;
                int times = card.actionType == AppendageActionType.Repeat ? program.GetQuantityAt(i) : 1;
                foreach (RecipeIngredient input in runs.inputs)
                {
                    int had = used.Where(u => u.itemType == input.itemType).Sum(u => u.quantity);
                    used.RemoveAll(u => u.itemType == input.itemType);
                    used.Add(new RecipeIngredient(input.itemType, had + input.quantity * times));
                }
            }
            foreach (RecipeIngredient input in used)
            {
                Add(goods, input.itemType, input.quantity);
            }
            return new GolemIntake(goods, !recipe);
        }

        // Two Hauls of one good don't add: each tops the hold up to its own batch (GolemEntity.BeginCollect).
        private static void Add(List<RecipeIngredient> goods, string good, int quantity)
        {
            int at = goods.FindIndex(g => g.itemType == good);
            if (at < 0)
            {
                goods.Add(new RecipeIngredient(good, quantity));
            }
            else
            {
                goods[at] = new RecipeIngredient(good, Math.Max(goods[at].quantity, quantity));
            }
        }
    }
}
