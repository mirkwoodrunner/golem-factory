using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Data;
using GolemFactory.Economy;
using GolemFactory.Layouts;
using GolemFactory.PunchCards;
using GolemFactory.Settings;
using GolemFactory.World;

namespace GolemFactory.UI
{
    /// <summary>
    /// What the plate over the tool rack says of the tool in the player's hand (docs/hud-design.md
    /// §2.5): its name, and each good of its price. The rack shows a picture, so this is where the
    /// name is while the pointer is out on the floor.
    /// </summary>
    public sealed class HeldTool
    {
        private HeldTool(string name, IReadOnlyList<GoodCount> price, string note, string hint = "", string action = "")
        {
            Name = name;
            Price = price;
            Note = note;
            Hint = hint;
            Action = action;
        }

        public string Name { get; }

        /// <summary>Each good it costs, and how much of that the player has. Empty when it costs none.</summary>
        public IReadOnlyList<GoodCount> Price { get; }

        /// <summary>What stands where the price would: "Free", or Demolish's "Full refund". "" with a price.</summary>
        public string Note { get; }

        /// <summary>A line under the name, or "": what to do with the copy tool, which has no building to say it.</summary>
        public string Hint { get; }

        /// <summary>What the plate's button does, or "" without one: a layout in hand can be kept, and then named.</summary>
        public string Action { get; }

        /// <summary>The tool in hand, or null with empty hands.</summary>
        public static HeldTool For(SandboxWorld world)
        {
            if (world.Build.IsDemolishActive)
            {
                return new HeldTool(BuildMenuLabels.DemolishName, Array.Empty<GoodCount>(), BuildMenuLabels.DemolishPrice);
            }
            if (world.Build.Layouts.IsActive)
            {
                return For(world.Build.Layouts, world.Wallet, world.SavedLayouts, world.Interactor.CarriedGolem != null);
            }
            PlaceableEntry held = world.Build.ActivePrefab == null ? null : world.Placeables.FirstOrDefault(p => p.Prefab == world.Build.ActivePrefab);
            return held == null ? null : For(held, world.Wallet);
        }

        /// <summary><paramref name="tool"/> in hand, paid for from <paramref name="wallet"/>: the pack and the Post, as building charges.</summary>
        public static HeldTool For(PlaceableEntry tool, PlayerWallet wallet)
        {
            GoodCount[] price = PriceFrom(tool.Prefab.Cost, wallet);
            return new HeldTool(BuildMenuLabels.NameFor(tool.Key), price, price.Length == 0 ? BuildMenuLabels.Free : "");
        }

        // The copy tool waiting for its box, or a layout over the floor. Its price is for what isn't
        // standing there yet, so over a half-built line it says what the rest needs.
        private static HeldTool For(LayoutTool tool, PlayerWallet wallet, SavedLayouts saved, bool carrying)
        {
            LayoutStamp stamp = tool.Stamp;
            if (stamp == null)
            {
                return new HeldTool(BuildMenuLabels.CopyName, Array.Empty<GoodCount>(), "",
                    tool.InBox != null ? tool.InBox.Summary : TextTokens.Fill(BuildMenuLabels.CopyHint));
            }
            GoodCount[] price = PriceFrom(stamp.Price, wallet);
            string hint = stamp.WorkshopFull ? LayoutStamp.NoMoreGolems : TextTokens.Fill(BuildMenuLabels.LayoutHint);
            SavedLayout kept = saved.Find(tool.Held);
            string action = kept == null ? BuildMenuLabels.SaveLayout : BuildMenuLabels.RenameLayout;
            return new HeldTool(kept?.Name ?? BuildMenuLabels.LayoutName, price,
                stamp.ToBuild == 0 ? BuildMenuLabels.LayoutBuilt : price.Length == 0 ? BuildMenuLabels.Free : "",
                char.ToUpperInvariant(hint[0]) + hint.Substring(1),
                carrying ? action : $"[{KeyNames.Carry}] {action}"); // the key sets a carried golem down
        }

        // Creative charges nothing, so nothing is short there.
        private static GoodCount[] PriceFrom(IReadOnlyList<RecipeIngredient> cost, PlayerWallet wallet) =>
            cost.Select(c => new GoodCount(c.itemType, wallet.CostsWaived ? c.quantity : wallet.Quantity(c.itemType), c.quantity)).ToArray();
    }
}
