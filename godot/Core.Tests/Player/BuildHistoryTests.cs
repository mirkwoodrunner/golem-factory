using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>Undo and the pick key (docs/layouts-design.md §4), on the world the game composes.</summary>
    public class BuildHistoryTests
    {
        private const string Depot = "DepotPrefab";
        private const string Belt = "BeltPrefab";
        private static readonly Vector2Int Here = new Vector2Int(-4, 4);

        private SandboxWorld _world;
        private BuildModeController Build => _world.Build;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Wallet.Pack.SetCapacityPerType(100000);
            foreach (string good in new[] { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear, ItemType.Brass })
            {
                CrateWorld.Give(_world, good, 1000);
            }
            Build.History.Clear();
        }

        private int Scrap => CrateWorld.Pack(_world, ItemType.Scrap);

        private PlaceableBuilding At(Vector2Int cell) => Build.Buildings.SingleOrDefault(b => !b.IsRemoved && b.Cell == cell);

        private void Hold(string key) => Build.SetActivePrefab(_world.Placeables.Single(p => p.Key == key).Prefab);

        private void Sweep(Vector2Int from, Vector2Int to)
        {
            Build.Click(from, false);
            Build.Hover(to);
            Build.Release();
        }

        private void Demolish(Vector2Int cell)
        {
            Build.EnterDemolishMode();
            Sweep(cell, cell);
        }

        private GolemEntity Golem(string chassis, Vector2Int cell)
        {
            Assert.IsTrue(_world.StarterStation.TryConstructGolem(_world.Definitions.Chassis[chassis], out GolemEntity golem), _world.StarterStation.LastRefusalReason);
            golem.SetPlacement(cell, Facing.East);
            return golem;
        }

        private void Program(GolemEntity golem)
        {
            AppendageActionDefinition haul = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Haul);
            AppendageActionDefinition push = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Push);
            Assert.IsTrue(GolemProgramWriter.TryWrite(golem.Program, golem.Program.chassis, golem.Program.logicCore,
                new[] { haul, push }, new[] { ItemType.Gear, "" }, new[] { 7, 1 }));
        }

        [Test]
        public void NothingBuilt_SaysSo()
        {
            BuildHistory.Result result = _world.Undo();
            Assert.IsFalse(result.Done);
            Assert.AreEqual(BuildHistory.Nothing, result.Text);
        }

        [Test]
        public void ABuilding_IsTakenBackForItsPrice()
        {
            int before = Scrap;
            CrateWorld.Place(_world, Depot, Here);
            Assert.AreEqual(before - 15, Scrap);

            BuildHistory.Result result = _world.Undo();

            Assert.IsTrue(result.Done);
            Assert.AreEqual("Took back Depot  ·  +15 Scrap", result.Text);
            Assert.IsNull(At(Here));
            Assert.AreEqual(before, Scrap);
            Assert.IsFalse(_world.Undo().Done, "one build is one step");
        }

        [Test]
        public void ADraggedRun_IsOneStep()
        {
            int before = Scrap;
            Hold(Belt);
            Sweep(Here, Here + new Vector2Int(4, 0));
            Assert.AreEqual(before - 5, Scrap);

            StringAssert.StartsWith("Took back 5 Belts", _world.Undo().Text);

            Assert.AreEqual(before, Scrap);
            Assert.AreEqual(0, Build.History.Count);
        }

        [Test]
        public void TwoClicks_AreTwoSteps()
        {
            Hold(Belt);
            Sweep(Here, Here);
            Sweep(Here + new Vector2Int(2, 0), Here + new Vector2Int(2, 0));
            _world.Undo();
            Assert.IsNotNull(At(Here));
            Assert.IsNull(At(Here + new Vector2Int(2, 0)));
        }

        [Test]
        public void UndoMidDrag_TakesTheRunBackAndEndsIt()
        {
            Hold(Belt);
            Build.Click(Here, false);
            Build.Hover(Here + new Vector2Int(2, 0));
            StringAssert.StartsWith("Took back 3 Belts", _world.Undo().Text);
            Assert.IsFalse(Build.IsDragging);
        }

        [Test]
        public void ADemolishedCrate_ComesBackFacingTheSameWay_WithItsLabels_AndEmpty()
        {
            Hold(Depot);
            Build.RotatePlacement();
            Build.PlaceOrRemove(Here);
            ICrate crate = At(Here).GetPart<ICrate>();
            crate.SetLabels(ItemType.Gear, ItemType.Brass);
            crate.Buffer.Deposit(ItemType.Gear, 9);
            int before = Scrap, gears = CrateWorld.Pack(_world, ItemType.Gear);
            Demolish(Here);

            StringAssert.StartsWith("Put back Depot", _world.Undo().Text);

            PlaceableBuilding again = At(Here);
            Assert.AreEqual(Facing.East, again.Facing);
            CollectionAssert.AreEquivalent(new[] { ItemType.Gear, ItemType.Brass }, again.GetPart<ICrate>().Labels);
            Assert.AreEqual(0, again.GetPart<ICrate>().Buffer.GetQuantity(ItemType.Gear), "what was in it stays in the pack");
            Assert.AreEqual(gears + 9, CrateWorld.Pack(_world, ItemType.Gear));
            Assert.AreEqual(before, Scrap, "the refund paid for it");
        }

        [Test]
        public void BuiltThenDemolished_UndoesBothWays()
        {
            int before = Scrap;
            CrateWorld.Place(_world, Depot, Here);
            Demolish(Here);
            _world.Undo();
            Assert.IsNotNull(At(Here));
            StringAssert.StartsWith("Took back Depot", _world.Undo().Text, "the one put back is the one that was built");
            Assert.IsNull(At(Here));
            Assert.AreEqual(before, Scrap);
        }

        [Test]
        public void ASweepOfDifferentBuildings_ComesBackWhole()
        {
            CrateWorld.Place(_world, Depot, Here);
            CrateWorld.Place(_world, Belt, Here + new Vector2Int(1, 0));
            Build.EnterDemolishMode();
            Sweep(Here, Here + new Vector2Int(3, 0));
            StringAssert.StartsWith("Put back 2 buildings", _world.Undo().Text);
            Assert.IsNotNull(At(Here));
            Assert.IsNotNull(At(Here + new Vector2Int(1, 0)));
        }

        [Test]
        public void ARebuiltBelt_CarriesOnItsLane()
        {
            Hold(Belt);
            Sweep(Here, Here + new Vector2Int(2, 0));
            Demolish(Here + new Vector2Int(1, 0));
            _world.Undo();
            Assert.IsTrue(_world.Belts.TryGetBelt(Here, out var first));
            Assert.IsTrue(_world.Belts.TryGetBelt(Here + new Vector2Int(1, 0), out var middle));
            Assert.AreSame(middle.Segment, first.Segment.Next);
        }

        [Test]
        public void ATakenTile_RefusesAndKeepsTheStep()
        {
            CrateWorld.Place(_world, Depot, Here);
            Demolish(Here);
            Build.History.Suspended = () => true; // something else put there, not by the player
            CrateWorld.Place(_world, Belt, Here);
            Build.History.Suspended = null;
            int before = Scrap;

            BuildHistory.Result result = _world.Undo();

            Assert.IsFalse(result.Done);
            StringAssert.Contains("tile is taken", result.Text);
            Assert.AreEqual(before, Scrap);
            Assert.AreEqual(2, Build.History.Count, "kept, to try again");
        }

        [Test]
        public void ShortOfThePrice_RefusesWhole_NamesIt_AndWorksOncePaidFor()
        {
            CrateWorld.Place(_world, Depot, Here);
            CrateWorld.Place(_world, Depot, Here + new Vector2Int(1, 0));
            Build.EnterDemolishMode();
            Sweep(Here, Here + new Vector2Int(1, 0));
            _world.Buffers.TryWithdraw(_world.StockpileBufferId, ItemType.Scrap, Scrap - 20); // enough for one of the two

            BuildHistory.Result result = _world.Undo();

            Assert.IsFalse(result.Done);
            StringAssert.Contains("Need 10 more Scrap", result.Text);
            Assert.IsNull(At(Here));
            Assert.AreEqual(20, Scrap);

            CrateWorld.Give(_world, ItemType.Scrap, 10);
            Assert.IsTrue(_world.Undo().Done);
            Assert.AreEqual(0, Scrap);
        }

        [Test]
        public void AFullPack_RefusesWhole()
        {
            Hold(Depot);
            Build.PlaceOrRemove(Here);
            _world.Wallet.Pack.SetCapacityPerType(Scrap + 5);
            BuildHistory.Result result = _world.Undo();
            Assert.IsFalse(result.Done);
            Assert.AreEqual("Can't undo: pack full of Scrap", result.Text);
            Assert.IsNotNull(At(Here));
        }

        [Test]
        public void ADismantledGolem_ComesBackWithItsNameItsPlaceAndItsProgram()
        {
            GolemEntity golem = Golem("BrassPresser", Here);
            Program(golem);
            string id = golem.GolemId;
            int before = Scrap, count = _world.Golems.Count;
            Demolish(Here);
            Assert.IsTrue(golem.IsRemoved);

            BuildHistory.Result result = _world.Undo();

            Assert.IsTrue(result.Done, result.Text);
            StringAssert.StartsWith("Put back Presser #", result.Text);
            Assert.IsTrue(Build.TryFindGolemAt(Here, out GolemEntity again));
            Assert.AreEqual(id, again.GolemId);
            Assert.AreEqual(Facing.East, again.Facing);
            Assert.AreEqual(2, again.Program.appendages.Count);
            Assert.AreEqual(ItemType.Gear, again.Program.GetItemTypeAt(0));
            Assert.AreEqual(7, again.Program.GetQuantityAt(0));
            Assert.AreEqual(before, Scrap, "the refund paid for it");
            Assert.AreEqual(count, _world.Golems.Count);
        }

        [Test]
        public void AGolemPutBack_IsChargedForOrRefused()
        {
            Golem("BrassPresser", Here);
            Demolish(Here);
            _world.Buffers.TryWithdraw(_world.StockpileBufferId, ItemType.Scrap, Scrap);
            BuildHistory.Result result = _world.Undo();
            Assert.IsFalse(result.Done);
            StringAssert.Contains("more Scrap", result.Text);
            Assert.IsFalse(Build.TryFindGolemAt(Here, out _));
        }

        [Test]
        public void AGolemJustBuilt_IsTakenBack_ButNotOnceProgrammed()
        {
            int before = Scrap;
            Golem("BrassPresser", Here);
            StringAssert.StartsWith("Took back Presser #", _world.Undo().Text);
            Assert.AreEqual(before, Scrap);

            CrateWorld.Place(_world, Depot, Here + new Vector2Int(3, 0));
            GolemEntity worker = Golem("BrassPresser", Here);
            Program(worker);
            StringAssert.StartsWith("Took back Depot", _world.Undo().Text, "the programmed golem is passed over");
            Assert.IsFalse(worker.IsRemoved);
        }

        [Test]
        public void AGolemWhoseCoreAloneChanged_IsPassedOver()
        {
            GolemEntity golem = Golem("BrassPresser", Here);
            golem.Program.logicCore = _world.Definitions.LogicCores.Values.First(c => c != golem.Program.logicCore);
            Assert.AreEqual(BuildHistory.Nothing, _world.Undo().Text);
            Assert.IsFalse(golem.IsRemoved);
        }

        [Test]
        public void ASweepStartingOnAGolem_KeepsTheGolemItsOwnStep()
        {
            Golem("BrassPresser", Here);
            CrateWorld.Place(_world, Depot, Here + new Vector2Int(1, 0));
            Build.EnterDemolishMode();
            Sweep(Here, Here + new Vector2Int(1, 0));
            StringAssert.StartsWith("Put back Depot", _world.Undo().Text);
            StringAssert.StartsWith("Put back Presser #", _world.Undo().Text);
        }

        [Test]
        public void TwentyStepsBack_AndNoFurther()
        {
            for (int i = 0; i < BuildHistory.Depth + 3; i++)
            {
                CrateWorld.Place(_world, Belt, new Vector2Int(-8 + i % 8, 2 + i / 8));
            }
            int undone = 0;
            while (_world.Undo().Done)
            {
                undone++;
            }
            Assert.AreEqual(BuildHistory.Depth, undone);
        }

        [Test]
        public void ALoad_ForgetsWhatWasBuiltBeforeIt()
        {
            var gone = new Vector2Int(Here.x + 2, Here.y);
            CrateWorld.Place(_world, Depot, Here);
            CrateWorld.Place(_world, Depot, gone);
            Demolish(gone);
            string path = Path.Combine(Path.GetTempPath(), "golem-undo-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                _world.SaveTo(path);
                _world.LoadFrom(path);
            }
            finally
            {
                File.Delete(path);
            }
            Assert.IsNotNull(At(Here));
            Assert.IsFalse(_world.Undo().Done);
            Assert.IsNotNull(At(Here));
            Assert.IsNull(At(gone), "a crate wrecked in the world before the load");
        }

        // Every good there is: the pack's, what stands in crates, and what everything standing would refund.
        private Dictionary<string, int> Worth()
        {
            var sum = new Dictionary<string, int>();
            void Add(string good, int n) => sum[good] = (sum.TryGetValue(good, out int had) ? had : 0) + n;
            foreach (KeyValuePair<string, int> q in _world.Wallet.Pack.Quantities)
            {
                Add(q.Key, q.Value);
            }
            foreach (RecipeIngredient r in Build.Buildings.SelectMany(BuildModeController.RefundFor))
            {
                Add(r.itemType, r.quantity);
            }
            foreach (RecipeIngredient r in _world.Golems.Where(g => g.IsRuntimeSpawned).SelectMany(g => g.Program.chassis.cost))
            {
                Add(r.itemType, r.quantity);
            }
            return sum;
        }

        [Test]
        public void BuildingWreckingAndUndoing_InAnyOrder_NeverMakesOrLosesAGood()
        {
            Dictionary<string, int> start = Worth();
            var random = new System.Random(20261216);
            string[] keys = { Depot, Belt, "SteamPipePrefab", "BoilerPrefab", "SlagHeapPrefab", "BeltSplitterPrefab" };
            int undone = 0, golems = 0;
            for (int i = 0; i < 1500; i++)
            {
                var a = new Vector2Int(random.Next(-6, 2), random.Next(2, 8));
                var b = a + new Vector2Int(random.Next(-3, 4), 0);
                int roll = random.Next(10);
                if (roll < 4)
                {
                    Hold(keys[random.Next(keys.Length)]);
                    Sweep(a, b);
                }
                else if (roll < 6)
                {
                    Build.EnterDemolishMode();
                    Sweep(a, b);
                }
                else if (roll == 6 && !_world.Grid.IsOccupied(a) && !Build.TryFindGolemAt(a, out _))
                {
                    Golem("ClockworkScavenger", a);
                    golems++;
                }
                else if (_world.Undo().Done)
                {
                    undone++;
                }
                Dictionary<string, int> now = Worth();
                foreach (string good in start.Keys.Union(now.Keys))
                {
                    Assert.AreEqual(start.TryGetValue(good, out int s) ? s : 0, now.TryGetValue(good, out int n) ? n : 0, $"{good} after step {i}");
                }
            }
            Assert.Greater(undone, 200);
            Assert.Greater(golems, 50);
        }

        // --- The pick key ---------------------------------------------------------------------

        [Test]
        public void Pick_TakesTheToolFacingTheSameWay()
        {
            Hold(Belt);
            Sweep(Here, Here + new Vector2Int(0, -2)); // runs south
            Build.CancelPlacement();
            _world.Pick(Here);
            Assert.AreEqual(Belt, Build.ActivePrefab.name);
            Assert.AreEqual(Facing.South, Build.PlacementFacing);
        }

        [Test]
        public void Pick_SwapsTheWreckingBarForTheTool_AndBareGroundPutsItDown()
        {
            CrateWorld.Place(_world, Depot, Here);
            Build.EnterDemolishMode();
            _world.Pick(Here);
            Assert.IsFalse(Build.IsDemolishActive);
            Assert.AreEqual(Depot, Build.ActivePrefab.name);
            _world.Pick(Here + new Vector2Int(2, 0));
            Assert.IsFalse(Build.IsBuildToolActive);
        }

        [Test]
        public void Pick_OnAGolemOrTheTower_LeavesTheHandsAlone()
        {
            Golem("ClockworkScavenger", Here);
            Hold(Depot);
            _world.Pick(Here);
            Assert.AreEqual(Depot, Build.ActivePrefab.name);
            _world.Pick(TownSquare.TowerCells().First());
            Assert.AreEqual(Depot, Build.ActivePrefab.name);
        }
    }
}
