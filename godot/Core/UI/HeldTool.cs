using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Data;
using GolemFactory.Economy;
using GolemFactory.PunchCards;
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
        private HeldTool(string name, IReadOnlyList<GoodCount> price, string note)
        {
            Name = name;
            Price = price;
            Note = note;
        }

        public string Name { get; }

        /// <summary>Each good it costs, and how much of that the player has. Empty when it costs none.</summary>
        public IReadOnlyList<GoodCount> Price { get; }

        /// <summary>What stands where the price would: "Free", or Demolish's "Full refund". "" with a price.</summary>
        public string Note { get; }

        /// <summary>The tool in hand, or null with empty hands.</summary>
        public static HeldTool For(SandboxWorld world)
        {
            if (world.Build.IsDemolishActive)
            {
                return new HeldTool(BuildMenuLabels.DemolishName, Array.Empty<GoodCount>(), BuildMenuLabels.DemolishPrice);
            }
            PlaceableEntry held = world.Build.ActivePrefab == null ? null : world.Placeables.FirstOrDefault(p => p.Prefab == world.Build.ActivePrefab);
            return held == null ? null : For(held, world.Wallet);
        }

        /// <summary><paramref name="tool"/> in hand, paid for from <paramref name="wallet"/>: the pack and the Post, as building charges.</summary>
        public static HeldTool For(PlaceableEntry tool, PlayerWallet wallet)
        {
            // Creative charges nothing, so nothing is short there.
            GoodCount[] price = tool.Prefab.Cost
                .Select(c => new GoodCount(c.itemType, wallet.CostsWaived ? c.quantity : wallet.Quantity(c.itemType), c.quantity)).ToArray();
            return new HeldTool(BuildMenuLabels.NameFor(tool.Key), price, price.Length == 0 ? BuildMenuLabels.Free : "");
        }
    }
}
