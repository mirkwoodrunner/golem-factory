using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Data;
using GolemFactory.Economy;
using GolemFactory.Tests.Data;
using GolemFactory.Tests.World;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>
    /// docs/hud-design.md §2.5: the plate over the tool rack. The rack's tiles are pictures, so
    /// this is the held tool's name and price in words.
    /// </summary>
    public class HeldToolTests
    {
        private static PlaceableEntry Boiler => PlaceableCatalogTests.LoadReal().Single(p => p.Key == "BoilerPrefab"); // 30 Scrap, 10 Iron Plate

        private static PlayerWallet Wallet(out StorageBufferRegistry buffers)
        {
            buffers = new StorageBufferRegistry();
            return new PlayerWallet(buffers, "pack", "post");
        }

        private static string[] Price(HeldTool tool) => tool.Price.Select(g => g.Name + " " + g.Price).ToArray();

        [Test]
        public void AGoodThatIsShort_SaysHowMuchThereIs_AndOneThatIsnt_OnlyWhatItCosts()
        {
            PlayerWallet wallet = Wallet(out StorageBufferRegistry buffers);
            buffers.Deposit("pack", ItemType.Scrap, 99);
            buffers.Deposit("pack", ItemType.IronPlate, 4);

            HeldTool tool = HeldTool.For(Boiler, wallet);

            Assert.AreEqual("Boiler", tool.Name);
            Assert.AreEqual("", tool.Note);
            CollectionAssert.AreEqual(new[] { "Scrap 30", "Iron Plate 4 of 10" }, Price(tool));
            CollectionAssert.AreEqual(new[] { true, false }, tool.Price.Select(g => g.IsMet));
        }

        [Test]
        public void ThePostsGoods_Count_AsTheChargeDoes()
        {
            PlayerWallet wallet = Wallet(out StorageBufferRegistry buffers);
            buffers.Deposit("pack", ItemType.Scrap, 30);
            buffers.Deposit("pack", ItemType.IronPlate, 4);
            buffers.Deposit("post", ItemType.IronPlate, 6);

            Assert.That(HeldTool.For(Boiler, wallet).Price.All(g => g.IsMet));
            Assert.IsTrue(wallet.TryCharge(Boiler.Prefab.Cost), "and the charge agrees");
        }

        [Test]
        public void InCreative_NothingIsShort()
        {
            PlayerWallet wallet = Wallet(out StorageBufferRegistry buffers);
            buffers.CostsWaived = true;

            CollectionAssert.AreEqual(new[] { "Scrap 30", "Iron Plate 10" }, Price(HeldTool.For(Boiler, wallet)));
        }

        [Test]
        public void ItFollowsTheHands()
        {
            SandboxWorld world = CreativeTests.Compose(creative: false);
            Assert.IsNull(HeldTool.For(world), "empty hands");

            foreach (PlaceableEntry entry in world.Placeables)
            {
                world.Build.SetActivePrefab(entry.Prefab);
                HeldTool held = HeldTool.For(world);
                Assert.AreEqual(BuildMenuLabels.NameFor(entry.Key), held.Name);
                Assert.AreEqual(entry.Prefab.Cost.Count, held.Price.Count, entry.Key);
                Assert.AreEqual(entry.Prefab.Cost.Count == 0 ? "Free" : "", held.Note, entry.Key);
            }

            world.Build.EnterDemolishMode();
            Assert.AreEqual("Demolish", HeldTool.For(world).Name);
            Assert.AreEqual("Full refund", HeldTool.For(world).Note);

            world.Build.CancelPlacement();
            Assert.IsNull(HeldTool.For(world));
        }

        [Test]
        public void EveryTool_HasItsPicture()
        {
            string hud = Path.Combine(Path.GetDirectoryName(AuthoredData.DataDirectory), "art", "UI", "Hud");
            PlaceableEntry[] tools = PlaceableCatalogTests.LoadReal().Where(p => p.Key != "ClockTowerPrefab").ToArray(); // the town square's, not on the rack
            foreach (PlaceableEntry tool in tools)
            {
                FileAssert.Exists(Path.Combine(hud, tool.ToolPicture + ".png"), tool.Key);
            }
            CollectionAssert.AllItemsAreUnique(tools.Select(t => t.ToolPicture));
        }
    }
}
