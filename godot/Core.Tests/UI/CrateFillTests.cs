using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.UI;
using GolemFactory.World;
using NUnit.Framework;
using static GolemFactory.Tests.EditMode.CrateWorld;
using Vector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>
    /// What a crate feeds, and the Crate screen's Fill (docs/inventory-screens-design.md §9),
    /// through the real Sandbox.
    /// </summary>
    public class CrateFillTests
    {
        private static readonly Vector2Int Cell = new Vector2Int(4, 4);

        private static AppendageActionDefinition Card(AppendageActionType type) =>
            new AppendageActionDefinition { actionType = type, durationTicks = 1 };

        private static AppendageActionDefinition Smelt()
        {
            var recipe = new RecipeDefinition { outputItemType = ItemType.IronPlate, outputQuantity = 1, durationTicks = 2 };
            recipe.inputs.Add(new RecipeIngredient(ItemType.Scrap, 2));
            recipe.inputs.Add(new RecipeIngredient(ItemType.Coke, 1));
            return new AppendageActionDefinition { actionType = AppendageActionType.Assemble, recipe = recipe };
        }

        /// <summary>A golem north of <paramref name="crate"/>, taking from it, with Hauls of the goods named.</summary>
        private static GolemEntity Taker(SandboxWorld world, Vector2Int crate, int number, string chassis, params (string good, int batch)[] hauls)
        {
            var golem = new GolemEntity();
            golem.Configure(GolemNames.IdPrefix + number.ToString("000"), null);
            golem.Program.chassis = new ChassisDefinition { name = chassis, maxAppendageSlots = 6 };
            golem.Program.logicCore = new LogicCoreDefinition { triggerType = TriggerType.AlwaysOn };
            foreach ((string good, int batch) in hauls)
            {
                golem.Program.appendages.Add(Card(AppendageActionType.Haul));
                golem.Program.SetItemTypeAt(golem.Program.appendages.Count - 1, good);
                golem.Program.SetQuantityAt(golem.Program.appendages.Count - 1, batch);
            }
            golem.ConfigureSpatial(world.Endpoints, new Vector2Int(crate.x, crate.y + 1), Facing.North);
            world.AdoptGolem(golem);
            return golem;
        }

        private static int All(SandboxWorld world, ICrate crate) =>
            world.Wallet.Pack.Quantities.Values.Sum() + crate.Buffer.Quantities.Values.Sum();

        private static string[] Needed(SandboxWorld world, ICrate crate) =>
            world.Inventory.PackRows(crate).Where(r => r.Needed).Select(r => r.ItemType).ToArray();

        [Test]
        public void ACrateSaysWhomItFeeds_AndMarksWhatTheyTakeInThePack()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            world.Wallet.Pack.ClearContents();
            Give(world, ItemType.Scrap, 30);
            Give(world, ItemType.Coke, 10);
            Give(world, ItemType.IronPlate, 5);
            Assert.AreEqual("No golem takes from it", world.Inventory.FeedsLine(crate));
            Assert.IsEmpty(Needed(world, crate));

            GolemEntity golem = Taker(world, Cell, 1, "AetherHauler", (ItemType.Scrap, 2), (ItemType.Coke, 1));
            Assert.AreEqual("Feeds Hauler #1: 2 Scrap + 1 Coke", world.Inventory.FeedsLine(crate));
            CollectionAssert.AreEqual(new[] { ItemType.Scrap, ItemType.Coke }, Needed(world, crate));
            Assert.IsFalse(world.Inventory.PackRows(null).Any(r => r.Needed), "no crate open, nothing needed");
            Assert.IsFalse(world.Inventory.CrateRows(crate).Any(r => r.Needed));

            golem.SetHeld(true);
            Assert.AreEqual("No golem takes from it", world.Inventory.FeedsLine(crate), "carried off");
        }

        [Test]
        public void AnUntypedHaul_TakesItsRecipesGoods_AndWithoutARecipeAnything()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            GolemEntity golem = Taker(world, Cell, 3, "ClockworkScavenger", ("", 2));
            golem.Program.appendages.Add(Card(AppendageActionType.Push));
            Assert.AreEqual("Feeds Scavenger #3: any goods", world.Inventory.FeedsLine(crate));
            Assert.IsEmpty(Needed(world, crate));
            Assert.AreEqual(CrateScreenReadout.FillAnything, world.Inventory.Fill(crate), "not that nobody takes from it");

            golem.Program.appendages.Insert(1, Smelt());
            Assert.AreEqual("Feeds Scavenger #3: 2 Scrap + 1 Coke", world.Inventory.FeedsLine(crate));

            // Repeat 2 runs the recipe three times a cycle; a second Assemble once more.
            golem.Program.appendages.Insert(2, Card(AppendageActionType.Repeat));
            golem.Program.SetQuantityAt(2, 2);
            Assert.AreEqual("Feeds Scavenger #3: 6 Scrap + 3 Coke", world.Inventory.FeedsLine(crate));
            golem.Program.appendages.Insert(3, Smelt());
            Assert.AreEqual("Feeds Scavenger #3: 8 Scrap + 4 Coke", world.Inventory.FeedsLine(crate));
        }

        [Test]
        public void ATypedAndAnUntypedHaul_SayTheGoodAndAnyGoods()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            Taker(world, Cell, 1, "AetherHauler", (ItemType.Scrap, 2), ("", 2));
            Assert.AreEqual("Feeds Hauler #1: Scrap, any goods", world.Inventory.FeedsLine(crate));
        }

        [Test]
        public void SeveralGolems_ListTheirGoodsOnce_AndAPusherIsNotOne()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            Taker(world, Cell, 12, "BrassPresser", (ItemType.Scrap, 6));
            Taker(world, Cell, 2, "AetherHauler", (ItemType.Scrap, 2), (ItemType.Coke, 1));
            Assert.AreEqual("Feeds Hauler #2 and Presser #12: Scrap, Coke", world.Inventory.FeedsLine(crate));
            Taker(world, Cell, 5, "BrassPresser", (ItemType.IronPlate, 2));
            Assert.AreEqual("Feeds 3 golems: Scrap, Coke, Iron Plate", world.Inventory.FeedsLine(crate));

            GolemEntity pusher = Taker(world, Cell, 6, "BrassPresser");
            pusher.Program.appendages.Add(Card(AppendageActionType.Push));
            Assert.AreEqual("Feeds 3 golems: Scrap, Coke, Iron Plate", world.Inventory.FeedsLine(crate), "it takes nothing from the crate behind it");
        }

        [Test]
        public void Fill_PutsInWhatTheGolemsTake_AndNothingElse()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            Taker(world, Cell, 1, "AetherHauler", (ItemType.Scrap, 2), (ItemType.Coke, 1));
            world.Wallet.Pack.ClearContents();
            Give(world, ItemType.Scrap, 80);
            Give(world, ItemType.Coke, 10);
            Give(world, ItemType.IronPlate, 5);
            int all = All(world, crate);

            Assert.AreEqual("Moved 50 Scrap, 10 Coke into the crate", world.Inventory.Fill(crate));
            Assert.AreEqual(30, Pack(world, ItemType.Scrap), "the crate's 50 and no more");
            Assert.AreEqual(5, Pack(world, ItemType.IronPlate), "not what nobody takes");
            Assert.AreEqual(all, All(world, crate), "nothing lost, nothing made");

            crate.Buffer.ClearContents();
            Assert.AreEqual("Moved 30 Scrap into the crate · No Coke in your pack", world.Inventory.Fill(crate));
            Assert.AreEqual("No Coke in your pack", world.Inventory.Fill(crate));
            crate.Buffer.RestoreQuantity(ItemType.Scrap, 50);
            Give(world, ItemType.Scrap, 5);
            Assert.AreEqual("Crate full of Scrap · No Coke in your pack", world.Inventory.Fill(crate));
        }

        [Test]
        public void Fill_HonoursALabel_OverWhatAGolemWants()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            Taker(world, Cell, 1, "AetherHauler", (ItemType.Scrap, 2));
            world.Inventory.ToggleLabel(crate, ItemType.Coke);
            world.Wallet.Pack.ClearContents();
            Give(world, ItemType.Scrap, 20);
            Give(world, ItemType.Coke, 20);
            Assert.IsEmpty(Needed(world, crate), "the label keeps Scrap out, so it isn't marked");
            Assert.AreEqual("Moved 20 Coke into the crate", world.Inventory.Fill(crate));
            Assert.AreEqual(20, Pack(world, ItemType.Scrap));
        }

        [Test]
        public void FeedsLine_SaysWhatTheLabelKeepsFromAGolem()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            Taker(world, Cell, 1, "AetherHauler", (ItemType.Scrap, 2), (ItemType.Coke, 1));
            crate.SetLabels(ItemType.Scrap);
            Assert.AreEqual("Hauler #1 needs Coke: not on the label", world.Inventory.FeedsLine(crate));
            crate.SetLabels(ItemType.CopperOre);
            Assert.AreEqual("Hauler #1 needs Scrap, Coke: not on the label", world.Inventory.FeedsLine(crate));
            Taker(world, Cell, 2, "BrassPresser", (ItemType.Scrap, 6));
            Assert.AreEqual("2 golems need Scrap, Coke: not on the label", world.Inventory.FeedsLine(crate));
            crate.SetLabels(ItemType.Scrap, ItemType.Coke);
            Assert.AreEqual("Feeds Hauler #1 and Presser #2: Scrap, Coke", world.Inventory.FeedsLine(crate));
        }

        [Test]
        public void FeedsLine_AtALabelledPostCrate_KeepsToItsLabel()
        {
            SandboxWorld world = Compose();
            ICrate near = PlacePost(world, Cell), far = PlacePost(world, new Vector2Int(7, 7));
            Taker(world, Cell, 1, "AetherHauler", (ItemType.Scrap, 2), (ItemType.Coke, 1));
            far.SetLabels(ItemType.Scrap);
            Assert.AreEqual("Feeds Hauler #1: 2 Scrap", world.Inventory.FeedsLine(far));
            far.SetLabels(ItemType.CopperOre);
            Assert.AreEqual("No golem takes what its label allows", world.Inventory.FeedsLine(far));
            Assert.AreEqual("Feeds Hauler #1: 2 Scrap + 1 Coke", world.Inventory.FeedsLine(near));
        }

        [Test]
        public void ACrateLabelledForSeveralGoods_TakesAndFillsThemAll()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            world.Inventory.ToggleLabel(crate, ItemType.Coke);
            Assert.AreEqual("Label: Scrap, Coke", world.Inventory.ToggleLabel(crate, ItemType.Scrap));
            Assert.IsTrue(CrateScreenReadout.IsLabelled(crate, ItemType.Scrap));
            Assert.IsFalse(CrateScreenReadout.IsLabelled(crate, null));

            Give(world, ItemType.Scrap, 20);
            Give(world, ItemType.Slag, 5);
            Assert.AreEqual("This crate is for Scrap, Coke", world.Inventory.Put(crate, ItemType.Slag, MoveAmount.One));
            Assert.AreEqual("Moved 20 Scrap into the crate · No Coke in your pack", world.Inventory.Fill(crate));

            Assert.AreEqual("Label: Coke", world.Inventory.ToggleLabel(crate, ItemType.Scrap), "a second press unticks");
            Assert.AreEqual(20, crate.Buffer.GetQuantity(ItemType.Scrap), "what is inside stays");
            Assert.AreEqual("Label: any goods", world.Inventory.ToggleLabel(crate, ItemType.Coke), "the last tick off");
            world.Inventory.ToggleLabel(crate, ItemType.Coke);
            world.Inventory.ToggleLabel(crate, ItemType.Scrap);
            Assert.AreEqual("Label: any goods", world.Inventory.ToggleLabel(crate, null), "Any takes them all off");
        }

        [Test]
        public void Fill_WithNoGolem_TopsUpWhatIsInside_AndAnEmptyCrateAsks()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            world.Wallet.Pack.ClearContents();
            Give(world, ItemType.Scrap, 20);
            Give(world, ItemType.Coke, 20);
            Assert.AreEqual(CrateScreenReadout.FillNothingKnown, world.Inventory.Fill(crate));
            Assert.AreEqual(0, crate.Buffer.Quantities.Values.Sum());

            crate.Buffer.Deposit(ItemType.Coke, 3);
            Assert.AreEqual("Moved 20 Coke into the crate", world.Inventory.Fill(crate));
            Assert.AreEqual(20, Pack(world, ItemType.Scrap));
        }

        private sealed class OnlyCoke : IIntakeCrate
        {
            public string CrateId => "Intake";
            public StorageBuffer Buffer { get; } = new StorageBuffer("Intake", 12);
            public bool OwnsBuffer => true;
            public System.Collections.Generic.IReadOnlyList<string> Labels => System.Array.Empty<string>();
            public bool CanLabel => false;
            public void SetLabels(params string[] goods) { }
            public string Title => "Intake";
            public string CapLine => "Takes Coke";
            public string RefusalFor(string itemType) =>
                itemType != ItemType.Coke ? "Takes only Coke" : Buffer.RoomFor(itemType) <= 0 ? "It has all the Coke it wants" : null;
        }

        [Test]
        public void Fill_AtAnIntakeCrate_PutsInWhatItTakes()
        {
            SandboxWorld world = Compose();
            var intake = new OnlyCoke();
            world.Wallet.Pack.ClearContents();
            Assert.AreEqual("Nothing in your pack it takes", world.Inventory.Fill(intake));
            Give(world, ItemType.Scrap, 20);
            Give(world, ItemType.IronPlate, 1);
            Assert.AreEqual("", world.Inventory.FeedsLine(intake), "its cap line says what it takes");
            Assert.AreEqual("Takes only Coke", world.Inventory.Fill(intake), "what a row's click would say");
            Give(world, ItemType.Coke, 20);
            Assert.AreEqual("Moved 12 Coke into the crate", world.Inventory.Fill(intake));
            Assert.AreEqual("It has all the Coke it wants", world.Inventory.Fill(intake));
            Assert.AreEqual(20, Pack(world, ItemType.Scrap));
        }

        [Test]
        public void TwoPostCrates_FeedTheSameGolems()
        {
            SandboxWorld world = Compose();
            ICrate near = PlacePost(world, Cell), far = PlacePost(world, new Vector2Int(7, 7));
            Taker(world, Cell, 1, "BrassPresser", (ItemType.IronPlate, 2));
            Assert.AreEqual("Feeds Presser #1: 2 Iron Plate", world.Inventory.FeedsLine(near));
            Assert.AreEqual("Feeds Presser #1: 2 Iron Plate", world.Inventory.FeedsLine(far), "one store");
        }

        private static ICrate PlacePost(SandboxWorld world, Vector2Int cell)
        {
            PlaceableBuilding prefab = world.Placeables.Single(p => p.Key == "PneumaticPostPrefab").Prefab;
            foreach (RecipeIngredient c in prefab.Cost)
            {
                Give(world, c.itemType, c.quantity);
            }
            return Place(world, "PneumaticPostPrefab", cell).GetPart<ICrate>();
        }

        [Test]
        public void ARightClick_MovesTen_OrWhatIsThere()
        {
            SandboxWorld world = Compose();
            ICrate crate = PlaceDepot(world, Cell);
            world.Wallet.Pack.ClearContents();
            Give(world, ItemType.Coke, 14);
            Assert.AreEqual("Moved 10 Coke into the crate", world.Inventory.Put(crate, ItemType.Coke, MoveAmount.Ten));
            Assert.AreEqual("Moved 4 Coke into the crate", world.Inventory.Put(crate, ItemType.Coke, MoveAmount.Ten));
            Assert.AreEqual("Moved 10 Coke to your pack", world.Inventory.Take(crate, ItemType.Coke, MoveAmount.Ten));
            Assert.AreEqual("Threw away 10 Coke", world.Inventory.Discard(ItemType.Coke, MoveAmount.Ten));
        }
    }
}
