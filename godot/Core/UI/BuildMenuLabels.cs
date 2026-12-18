using GolemFactory.Settings;
using System.Collections.Generic;
using GolemFactory.Economy;

namespace GolemFactory.UI
{
    /// <summary>
    /// What the compact build menu says (G10, from playtest: "the side bar for building is big.
    /// Could you make it smaller? Maybe have cost appear when hovering over? Also, add numbers as
    /// quick select?"). A tile is its hotkey and a picture (docs/hud-design.md §2.5); the name, the
    /// cost and a line on what the building is for are in a hover card.
    /// </summary>
    public static class BuildMenuLabels
    {
        /// <summary>Hotkeys in row order: 1-9, then 0, then - and =. Demolish has its own.</summary>
        public static readonly string[] RowKeys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };

        public const string DemolishKey = "X";

        /// <summary>The hotkey for the row at <paramref name="index"/>, or "" past the twelfth.</summary>
        public static string KeyFor(int index) => index >= 0 && index < RowKeys.Length ? RowKeys[index] : "";

        // Names the camel-case split gets wrong or long.
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["GolemConstructionStationPrefab"] = "Golem Station",
            ["HandCrankBenchPrefab"] = "Hand-Crank Bench",
            ["StarterConstructionStation"] = "Golem Station", // the workshop's own
            ["StarterHandCrankBench"] = "Hand-Crank Bench",
        };

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            ["DepotPrefab"] = "A crate of 50 of each good: golems beside it push into it and haul out of it, and [[interact]] collects.",
            ["GolemConstructionStationPrefab"] = "Builds golems. Another one lets you build in a second place.",
            ["BeltPrefab"] = "Carries goods a cell at a time. Drag to lay a run. It can go straight over a steam pipe.",
            ["BeltSplitterPrefab"] = "Hands goods out to every belt leading away from it, in turn.",
            ["BoilerPrefab"] = "Burns Coke to power the golems beside it and along its pipes.",
            ["SteamPipePrefab"] = "Carries a boiler's steam to the golems beside it. Drag to lay a run. It can go straight under a belt.",
            ["ClockTowerPrefab"] = "The great work: four stages fed by your whole factory.",
            ["HandCrankBenchPrefab"] = "Crank simple recipes by hand. Hold [[interact]] to crank, [[rotate]] to change recipe.",
            ["FreightMastPrefab"] = "A landing mast for Zeppelin freight between distant sites.",
            ["SlagHeapPrefab"] = "Burns Coke to get rid of Slag.",
            ["ScrapRecyclerPrefab"] = "Burns Coke to turn junk, Slag included, back into Scrap.",
            ["GolemFoundryPrefab"] = "Builds the golems the City Office's order asks for from the goods fed into it, and ships them to the city.",
            ["PneumaticPostPrefab"] = "A Post crate: every one opens onto one shared store, 200 of each good. Your building spends from it once your pack runs short.",
        };

        /// <summary>The row's name: "Golem Station", "Belt Splitter", "Steam Pipe".</summary>
        public static string NameFor(string placeableKey)
        {
            if (string.IsNullOrEmpty(placeableKey))
            {
                return "";
            }
            if (Names.TryGetValue(placeableKey, out string name))
            {
                return name;
            }
            string bare = placeableKey.EndsWith("Prefab") && placeableKey.Length > "Prefab".Length
                ? placeableKey.Substring(0, placeableKey.Length - "Prefab".Length)
                : placeableKey;
            return ItemTiers.DisplayName(bare); // the same camel-case split item names use
        }

        /// <summary>One line on what the building is for, or "" for one this table has not met.</summary>
        public static string DescriptionFor(string placeableKey) =>
            placeableKey != null && Descriptions.TryGetValue(placeableKey, out string text) ? TextTokens.Fill(text) : "";

        /// <summary>
        /// The hover card's cost line: "30 Scrap + 10 Iron Plate", "Free", or, short of it,
        /// "30 Scrap + 10 Iron Plate  ·  short 4 Iron Plate" -- the number the player acts on.
        /// It asks the wallet that building charges, so the Post's goods count and nothing is
        /// short in Creative; the pack alone said "short" for a building that would go up.
        /// </summary>
        public static string CostLine(IReadOnlyList<PunchCards.RecipeIngredient> cost, PlayerWallet wallet, out bool affordable)
        {
            affordable = true;
            if (cost == null || cost.Count == 0)
            {
                return Free;
            }

            string line = ConstructionCostPolicy.FormatCost(cost);
            affordable = wallet != null && wallet.CanAfford(cost);
            if (affordable)
            {
                return line;
            }

            var shortParts = new List<string>();
            foreach (PunchCards.RecipeIngredient c in cost)
            {
                int have = wallet?.Quantity(c.itemType) ?? 0;
                if (have < c.quantity)
                {
                    shortParts.Add((c.quantity - have) + " " + ItemTiers.DisplayName(c.itemType));
                }
            }
            return line + "  ·  short " + string.Join(", ", shortParts);
        }

        /// <summary>The price of what costs nothing to build.</summary>
        public const string Free = "Free";

        public const string CopyName = "Copy a layout";
        public const string CopyDescription =
            "Copies a piece of your factory: buildings, crate labels, and golems with their programs. Drag a box over it, then "
            + "click where you want another. What you can't pay for yet stays as outlines. [[rotate]] turns it, and [[cancel]] puts it away.";
        public const string CopyPrice = "Each piece at its own price";
        public const string CopyHint = "Drag a box over what you want to copy";
        public const string LayoutName = "Layout";
        public const string LayoutHint = "[[rotate]] turns it, [[cancel]] puts it away";
        public const string SaveLayout = "Save layout";
        public const string RenameLayout = "Rename";
        public const string LayoutBuilt = "Already built here";

        public const string DemolishName = "Demolish";
        public const string DemolishPrice = "Full refund";

        public static string DemolishDescription =>
            "Removes a building or golem. You get back everything it cost and everything it held. " + Settings.KeyNames.Undo + " undoes it.";
    }
}
