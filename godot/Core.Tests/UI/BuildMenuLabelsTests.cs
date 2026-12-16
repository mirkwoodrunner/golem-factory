using System.Collections.Generic;
using System.Linq;
using GolemFactory.Data;
using GolemFactory.Economy;
using GolemFactory.PunchCards;
using GolemFactory.Tests.Data;
using GolemFactory.UI;
using NUnit.Framework;

namespace GolemFactory.Tests.UI
{
    /// <summary>The compact build menu's words and keys (G10, from playtest).</summary>
    public class BuildMenuLabelsTests
    {
        [Test]
        public void EveryPlaceable_HasAReadableName_AHotkey_AndADescription()
        {
            // The menu's rows: the catalog less the Clock Tower, which stands on its own site (G10).
            List<PlaceableEntry> placeables = PlaceableCatalogTests.LoadReal(AuthoredData.Load())
                .Where(p => p.Key != GolemFactory.World.SandboxWorld.ClockTowerKey).ToList();
            Assert.LessOrEqual(placeables.Count, BuildMenuLabels.RowKeys.Length, "every row gets a key");

            for (int i = 0; i < placeables.Count; i++)
            {
                string key = placeables[i].Key;
                string name = BuildMenuLabels.NameFor(key);
                StringAssert.DoesNotContain("Prefab", name, key);
                Assert.IsFalse(name.Contains("  "), key);
                Assert.IsNotEmpty(BuildMenuLabels.DescriptionFor(key), key + " has no description");
                Assert.IsNotEmpty(BuildMenuLabels.KeyFor(i), key);
            }
            CollectionAssert.AllItemsAreUnique(BuildMenuLabels.RowKeys.Append(BuildMenuLabels.DemolishKey));
        }

        [TestCase("GolemConstructionStationPrefab", "Golem Station")]
        [TestCase("BeltSplitterPrefab", "Belt Splitter")]
        [TestCase("SteamPipePrefab", "Steam Pipe")]
        [TestCase("HandCrankBenchPrefab", "Hand-Crank Bench")]
        [TestCase("DepotPrefab", "Depot")]
        public void Names(string key, string expected) => Assert.AreEqual(expected, BuildMenuLabels.NameFor(key));

        [Test]
        public void Keys_RunOneToNineThenZero()
        {
            Assert.AreEqual("1", BuildMenuLabels.KeyFor(0));
            Assert.AreEqual("9", BuildMenuLabels.KeyFor(8));
            Assert.AreEqual("0", BuildMenuLabels.KeyFor(9));
            Assert.AreEqual("-", BuildMenuLabels.KeyFor(10));
            Assert.AreEqual("", BuildMenuLabels.KeyFor(12));
        }

        [Test]
        public void TheCostLine_NamesTheShortfall()
        {
            PlayerWallet wallet = Wallet(out StorageBufferRegistry buffers);
            buffers.Deposit("pack", ItemType.Scrap, 40);
            buffers.Deposit("pack", ItemType.IronPlate, 6);

            string line = BuildMenuLabels.CostLine(Boiler, wallet, out bool affordable);

            Assert.IsFalse(affordable);
            Assert.AreEqual("30 Scrap  +  10 Iron Plate  ·  short 4 Iron Plate", line);

            buffers.Deposit("pack", ItemType.IronPlate, 4);
            Assert.AreEqual("30 Scrap  +  10 Iron Plate", BuildMenuLabels.CostLine(Boiler, wallet, out affordable));
            Assert.IsTrue(affordable);
            Assert.AreEqual("Free", BuildMenuLabels.CostLine(new RecipeIngredient[0], wallet, out _));
        }

        // The card read the pack alone, so it called a building short that then went up, paid from
        // the Post (docs/crates-design.md §4.4).
        [Test]
        public void TheCostLine_CountsThePost_AsTheChargeDoes()
        {
            PlayerWallet wallet = Wallet(out StorageBufferRegistry buffers);
            buffers.Deposit("pack", ItemType.Scrap, 30);
            buffers.Deposit("pack", ItemType.IronPlate, 2);
            buffers.Deposit("post", ItemType.IronPlate, 5);
            Assert.AreEqual("30 Scrap  +  10 Iron Plate  ·  short 3 Iron Plate", BuildMenuLabels.CostLine(Boiler, wallet, out bool affordable));
            Assert.IsFalse(affordable);

            buffers.Deposit("post", ItemType.IronPlate, 3);
            Assert.AreEqual("30 Scrap  +  10 Iron Plate", BuildMenuLabels.CostLine(Boiler, wallet, out affordable));
            Assert.IsTrue(affordable);
            Assert.IsTrue(wallet.TryCharge(Boiler), "and the charge agrees");
        }

        [Test]
        public void TheCostLine_InCreative_CallsNothingShort()
        {
            PlayerWallet wallet = Wallet(out StorageBufferRegistry buffers);
            buffers.CostsWaived = true;

            Assert.AreEqual("30 Scrap  +  10 Iron Plate", BuildMenuLabels.CostLine(Boiler, wallet, out bool affordable));
            Assert.IsTrue(affordable);
        }

        private static readonly RecipeIngredient[] Boiler =
            { new RecipeIngredient(ItemType.Scrap, 30), new RecipeIngredient(ItemType.IronPlate, 10) };

        private static PlayerWallet Wallet(out StorageBufferRegistry buffers)
        {
            buffers = new StorageBufferRegistry();
            return new PlayerWallet(buffers, "pack", "post");
        }
    }
}
