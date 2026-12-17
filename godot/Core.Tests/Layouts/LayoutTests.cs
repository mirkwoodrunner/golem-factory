using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Belts;
using GolemFactory.Blueprints;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.Settings;
using GolemFactory.Steam;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>Copying a line and stamping it down again (docs/layouts-design.md §2), on the world the game composes.</summary>
    public class LayoutTests
    {
        private const string Belt = "BeltPrefab";
        private const string Pipe = "SteamPipePrefab";
        private const string Splitter = "BeltSplitterPrefab";
        private const string Boiler = "BoilerPrefab";
        private const string Depot = "DepotPrefab";
        private const int Plenty = 5000;

        private static readonly string[] Goods = { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear, ItemType.Brass, ItemType.Coke };
        private static readonly Vector2Int Here = new Vector2Int(-6, 4);

        private SandboxWorld _world;
        private readonly List<string> _said = new List<string>();
        private BuildModeController Build => _world.Build;
        private LayoutTool Tool => _world.Build.Layouts;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Wallet.Pack.SetCapacityPerType(100000);
            foreach (string good in Goods)
            {
                CrateWorld.Give(_world, good, Plenty);
            }
            Patent(_world);
            _said.Clear();
            Build.PopupRaised += p => _said.Add(p.Text);
            Build.History.Clear();
        }

        // --- The rig ------------------------------------------------------------------------------

        private static void Patent(SandboxWorld world) => Assert.IsTrue(world.Patents.TryPatent(new Blueprint(
            "a patent", "LocalPlayer", world.Definitions.Chassis["ClockworkScavenger"], null, new List<AppendageActionDefinition>())));

        private ChassisDefinition Chassis(string name) => _world.Definitions.Chassis[name];
        private int Pack(string good) => CrateWorld.Pack(_world, good);
        private static Vector2Int By(int x, int y) => Here + new Vector2Int(x, y);

        private PlaceableBuilding At(Vector2Int cell, string key) =>
            Build.Buildings.SingleOrDefault(b => !b.IsRemoved && b.Cell == cell && b.PrefabKey == key);

        private GolemEntity GolemAt(Vector2Int cell) => _world.Golems.SingleOrDefault(g => !g.IsRemoved && g.Cell == cell);

        private void Run(string key, Vector2Int from, Vector2Int to, Facing facing = Facing.North)
        {
            Build.SetActivePrefab(_world.AllPlaceables.Single(p => p.Key == key).Prefab);
            while (Build.PlacementFacing != facing)
            {
                Build.RotatePlacement();
            }
            Build.Click(from, false);
            Build.Hover(to);
            Build.Release();
            Build.CancelPlacement();
            Assert.IsNotNull(At(to, key), key + ": " + (_said.Count > 0 ? _said.Last() : ""));
        }

        private void Place(string key, Vector2Int cell, Facing facing = Facing.North) => Run(key, cell, cell, facing);

        private GolemEntity Presser(Vector2Int cell, Facing facing, string hauls = ItemType.Gear)
        {
            Assert.IsTrue(_world.StarterStation.TryConstructGolem(Chassis("BrassPresser"), out GolemEntity golem), _world.StarterStation.LastRefusalReason);
            AppendageActionDefinition haul = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Haul);
            AppendageActionDefinition push = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Push);
            LogicCoreDefinition always = _world.Definitions.LogicCores.Values.First(c => c.triggerType == TriggerType.AlwaysOn);
            Assert.IsTrue(GolemProgramWriter.TryWrite(golem.Program, golem.Program.chassis, always, new[] { haul, push }, new[] { hauls, "" }, new[] { 7, 1 }));
            golem.SetPlacement(cell, facing);
            return golem;
        }

        /// <summary>
        /// A line from Here going north, two wide: a crate, a Presser and a labelled crate, with a boiler
        /// and two pipes beside them. Six pieces.
        /// </summary>
        private void Line()
        {
            Place(Depot, Here);
            Place(Depot, By(0, 2));
            At(By(0, 2), Depot).GetPart<ICrate>().SetLabels(ItemType.Gear);
            Place(Boiler, By(1, 0));
            Run(Pipe, By(1, 1), By(1, 2));
            Presser(By(0, 1), Facing.North);
            Build.History.Clear();
        }

        private void Copy(Vector2Int from, Vector2Int to)
        {
            Build.CancelPlacement();
            Assert.IsTrue(Tool.Take());
            Build.Click(from, false);
            Build.Hover(to);
            Build.Release();
        }

        // Where the pointer is when the layout's south-west corner is on `corner`.
        private Vector2Int PointerFor(Vector2Int corner) => corner - Tool.Held.CornerAt(Vector2Int.zero);

        private void StampAt(Vector2Int corner)
        {
            Vector2Int pointer = PointerFor(corner);
            Build.Hover(pointer);
            Build.Click(pointer, false);
            Build.Release();
        }

        private static string Describe(FactoryLayout layout) => string.Join("\n",
            layout.Buildings.Select(b => $"{b.PrefabKey} {b.Cell.x},{b.Cell.y} {b.Facing} [{string.Join(",", b.Labels)}]")
                .Concat(layout.Golems.Select(g => $"{g.Chassis.name} {g.Cell.x},{g.Cell.y} {g.Facing} {g.LogicCore?.name} "
                    + $"{string.Join(",", g.Cards.Select(c => c.name))} {string.Join(",", g.ItemTypes)} {string.Join(",", g.Quantities)}"))
                .OrderBy(line => line, StringComparer.Ordinal).Prepend(layout.Size.x + " x " + layout.Size.y));

        // --- Copying --------------------------------------------------------------------------------

        [Test]
        public void ABox_TakesWhatItHolds_FromAnyCorner()
        {
            Line();
            Copy(By(3, 4), By(-2, -2)); // the far corner first, and roomier than the line

            Assert.IsFalse(Tool.IsCopying);
            Assert.AreEqual("1 golem, 5 buildings", Tool.Held.Summary);
            Assert.AreEqual(new Vector2Int(2, 3), Tool.Held.Size, "trimmed to what's there");
            CollectionAssert.IsEmpty(Tool.Held.LeftOut);
            CollectionAssert.AreEqual(new[] { ItemType.Gear }, Tool.Held.Buildings.Single(b => b.Cell == new Vector2Int(0, 2)).Labels);
            Assert.AreEqual(7, Tool.Held.Golems.Single().Quantities[0]);
        }

        [Test]
        public void ABox_CountsAsItGrows_AndStopsAtSixteen()
        {
            Line();
            Tool.Take();
            Build.Click(Here, false);
            Assert.AreEqual("1 building", Tool.InBox.Summary);
            Build.Hover(By(0, 2));
            Assert.AreEqual("1 golem, 2 buildings", Tool.InBox.Summary);
            Build.Hover(By(40, -40));
            Assert.AreEqual(LayoutTool.MaxSide, Tool.BoxMax.x - Tool.BoxMin.x + 1);
            Assert.AreEqual(LayoutTool.MaxSide, Tool.BoxMax.y - Tool.BoxMin.y + 1);
            Assert.AreEqual(Here.x, Tool.BoxMin.x, "the corner pressed stays");
            Assert.AreEqual(Here.y, Tool.BoxMax.y);
        }

        [Test]
        public void AnEmptyBox_SaysSo_AndKeepsTheTool()
        {
            Copy(By(0, 0), By(2, 2));
            Assert.IsTrue(Tool.IsCopying);
            Assert.IsFalse(Tool.IsBoxing);
            Assert.IsNull(Tool.Held);
            Assert.AreEqual("nothing to copy", _said.Last());
        }

        [Test]
        public void WhatThePlayerDidntBuild_IsLeftOut_AndNamed()
        {
            Vector2Int station = _world.StarterStation.Cell;
            Place(Belt, station + new Vector2Int(1, 0));
            Copy(station, station + new Vector2Int(1, 0));

            Assert.AreEqual("1 building", Tool.Held.Summary);
            Assert.AreEqual("can't copy Golem Station", _said.Last());
        }

        [Test]
        public void TheClockTower_IsNamedOnce()
        {
            Copy(TownSquare.TowerCells().First(), TownSquare.TowerCells().Last());
            Assert.IsNull(Tool.Held);
            Assert.AreEqual("can't copy Clock Tower", _said.Last());
        }

        [Test]
        public void GoodsDontComeAlong()
        {
            Line();
            At(Here, Depot).GetPart<ICrate>().Buffer.Deposit(ItemType.Gear, 20);
            At(By(1, 0), Boiler).GetPart<PlaceableBoiler>().Boiler.SetCoke(9);
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            Assert.AreEqual(0, At(By(4, 0), Depot).GetPart<ICrate>().Buffer.GetQuantity(ItemType.Gear));
            Assert.AreEqual(0, At(By(5, 0), Boiler).GetPart<PlaceableBoiler>().Boiler.CokeStock);
        }

        [Test]
        public void CopyingOpensWithTheFirstPatent()
        {
            SandboxWorld fresh = CrateWorld.Compose();
            string said = null;
            fresh.Interactor.PopupRaised += p => said = p.Text;
            fresh.ToggleCopyTool();
            Assert.IsFalse(fresh.Build.IsBuildToolActive);
            Assert.AreEqual(LayoutTool.Closed, said);

            Patent(fresh);
            fresh.ToggleCopyTool();
            Assert.IsTrue(fresh.Build.Layouts.IsCopying);
        }

        // --- One cursor, three tools --------------------------------------------------------------

        [Test]
        public void TheToolsPutEachOtherDown()
        {
            Line();
            PlaceableBuilding belt = _world.Placeables.Single(p => p.Key == Belt).Prefab;
            Build.SetActivePrefab(belt);
            Tool.Take();
            Assert.IsNull(Build.ActivePrefab);
            Assert.IsTrue(Build.IsBuildToolActive);
            Build.EnterDemolishMode();
            Assert.IsFalse(Tool.IsActive);
            Tool.Take();
            Assert.IsFalse(Build.IsDemolishActive);
            Copy(Here, By(1, 2));
            Build.SetActivePrefab(belt);
            Assert.IsNull(Tool.Held);

            Copy(Here, By(1, 2));
            Tool.Take();
            Assert.IsTrue(Tool.IsCopying, "with a layout in hand, the key starts a new box");
            Assert.IsNull(Tool.Held);
            Tool.Take();
            Assert.IsFalse(Build.IsBuildToolActive, "and again puts the tool down");

            Copy(Here, By(1, 2));
            Assert.IsTrue(Build.CancelPlacement());
            Assert.IsFalse(Build.IsBuildToolActive);
        }

        [Test]
        public void R_TurnsTheLayout_NotAGolemBesideThePlayer()
        {
            Line();
            Copy(Here, By(1, 2));
            Assert.IsFalse(_world.Interactor.RotateKey(), "the interactor leaves R to the layout");
            Assert.IsTrue(Build.RotateKey());
            Assert.AreEqual(new Vector2Int(3, 2), Tool.Held.Size);
            Build.CancelPlacement();
            Tool.Take();
            Assert.IsFalse(Build.RotateKey(), "there's nothing to turn before a box");
        }

        [Test]
        public void PickingAGolem_HoldsACopyOfIt()
        {
            Line();
            _world.Pick(By(0, 1));
            Assert.AreEqual("1 golem", Tool.Held.Summary);
            StampAt(By(5, 1));
            GolemEntity copy = GolemAt(By(5, 1));
            Assert.IsNotNull(copy);
            Assert.AreEqual(Facing.North, copy.Facing);
            Assert.AreEqual(7, copy.Program.GetQuantityAt(0));
        }

        [Test]
        public void PickingAGolem_BeforeAPatent_SaysWhatOpensIt()
        {
            Line();
            Tool.OpenWhen = () => false;
            _world.Pick(By(0, 1));
            Assert.IsFalse(Build.IsBuildToolActive);
            Assert.AreEqual(LayoutTool.Closed, _said.Last());
        }

        [Test]
        public void ClearingTheWorldForALoad_PutsTheLayoutAway()
        {
            Line();
            Copy(Here, By(1, 2));
            Build.ClearRuntimePlacedBuildings();
            Assert.IsFalse(Build.IsBuildToolActive);
        }

        // --- Turning --------------------------------------------------------------------------------

        [Test]
        public void FourTurns_GiveTheSameLayout()
        {
            Line();
            Run(Belt, By(3, 0), By(3, 2));
            Copy(Here, By(3, 2));
            string before = Describe(Tool.Held);
            var seen = new HashSet<string> { before };
            for (int i = 0; i < 3; i++)
            {
                Build.RotateKey();
                Assert.IsTrue(seen.Add(Describe(Tool.Held)), "each turn is a new layout");
            }
            Build.RotateKey();
            Assert.AreEqual(before, Describe(Tool.Held));
        }

        [Test]
        public void ATurnedGolem_StillJoinsTheSameTwoCrates()
        {
            Line();
            Copy(Here, By(1, 2));
            for (int turn = 0; turn < 4; turn++)
            {
                GolemCopy golem = Tool.Held.Golems.Single();
                BuildingCopy from = Tool.Held.Buildings.Single(b => b.Cell == FacingUtility.SourceCell(golem.Cell, golem.Facing));
                BuildingCopy to = Tool.Held.Buildings.Single(b => b.Cell == FacingUtility.TargetCell(golem.Cell, golem.Facing));
                Assert.AreEqual((Depot, 0), (from.PrefabKey, from.Labels.Count), "turn " + turn);
                Assert.AreEqual((Depot, 1), (to.PrefabKey, to.Labels.Count), "turn " + turn);
                Assert.IsTrue(Tool.Held.Buildings.All(b => b.Cell.x >= 0 && b.Cell.y >= 0 && b.Cell.x < Tool.Held.Size.x && b.Cell.y < Tool.Held.Size.y));
                Build.RotateKey();
            }
        }

        [Test]
        public void ATurnedRun_StillFlows()
        {
            Run(Belt, Here, By(4, 0));
            Run(Belt, By(5, 0), By(5, 3)); // the runs meet: east, then north
            Copy(Here, By(5, 3));
            Assert.AreEqual(BeltShape.CornerLeft, Tool.Held.BeltShapeOf(Tool.Held.Buildings.Single(b => b.Cell == new Vector2Int(5, 0))));
            Build.RotateKey();
            StampAt(By(7, 0)); // south for six, then east
            PlaceableBuilding first = At(By(7, 5), Belt);
            Assert.AreEqual(Facing.South, first.Facing);
            int length = 1;
            for (BeltSegment at = first.GetPart<PlaceableBelt>().Segment; at.Next != null; at = at.Next)
            {
                length++;
            }
            Assert.AreEqual(9, length);
        }

        // --- Stamping -------------------------------------------------------------------------------

        [Test]
        public void AStamp_BuildsTheSameLine_ForItsPrice()
        {
            int[] before = Goods.Select(Pack).ToArray();
            Line();
            int[] price = Goods.Select((g, i) => before[i] - Pack(g)).ToArray();
            Copy(Here, By(1, 2));
            string line = Describe(Tool.Held);
            before = Goods.Select(Pack).ToArray();

            StampAt(By(4, 1));

            CollectionAssert.AreEqual(price, Goods.Select((g, i) => before[i] - Pack(g)).ToArray(), "never cheaper, never dearer");
            Assert.IsNotNull(Tool.Held, "it stays in hand for the next one");
            StringAssert.StartsWith("-", _said.Last());
            StringAssert.DoesNotContain("built", _said.Last());
            GolemEntity original = GolemAt(By(0, 1)), copy = GolemAt(By(4, 2));
            Assert.AreEqual(GolemNames.Number(original.GolemId) + 1, GolemNames.Number(copy.GolemId), "a golem of its own");

            Copy(By(4, 1), By(5, 3));
            Assert.AreEqual(line, Describe(Tool.Held), "a copy of a copy is the same");
        }

        [Test]
        public void AStampedLine_Works()
        {
            Line();
            Copy(Here, By(1, 2));
            Build.RotateKey();
            StampAt(By(4, 0)); // turned: it runs east now, its boiler south of the first crate
            ICrate from = At(By(4, 1), Depot).GetPart<ICrate>(), to = At(By(6, 1), Depot).GetPart<ICrate>();
            from.Buffer.Deposit(ItemType.Gear, 21);
            At(By(4, 0), Boiler).GetPart<PlaceableBoiler>().Boiler.SetCoke(50);
            _world.Clock.Play();
            for (int i = 0; i < 1200; i++)
            {
                _world.Advance(0.1f);
            }
            Assert.AreEqual(21, to.Buffer.GetQuantity(ItemType.Gear), GolemAt(By(5, 1)).Program.State.ToString());
        }

        [Test]
        public void TwoStations_NeverGiveOneNumberTwice()
        {
            Line();
            Place("GolemConstructionStationPrefab", By(8, 3));
            Assert.IsTrue(At(By(8, 3), "GolemConstructionStationPrefab").GetPart<GolemConstructionStation>()
                .TryConstructGolem(Chassis("BrassPresser"), out GolemEntity second));
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            Assert.AreEqual(3, _world.Golems.Select(g => g.GolemId).Distinct().Count(), string.Join(", ", _world.Golems.Select(g => g.GolemId)));
        }

        [Test]
        public void TheWorkbench_KeepsItsGolem()
        {
            Line();
            GolemEntity working = GolemAt(By(0, 1));
            _world.Workbench.RetargetGolem(working);
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            Assert.AreSame(working, _world.Workbench.TargetGolem);
        }

        [Test]
        public void BlockedAnywhere_NothingIsBuilt()
        {
            Line();
            Place(Belt, By(5, 1));
            Copy(Here, By(1, 2));
            int buildings = Build.Buildings.Count, golems = _world.Golems.Count;
            int[] before = Goods.Select(Pack).ToArray();

            StampAt(By(5, 0)); // the belt is where the Presser goes

            Assert.AreEqual(LayoutStamp.TileTaken, _said.Last());
            Assert.AreEqual((buildings, golems), (Build.Buildings.Count, _world.Golems.Count));
            CollectionAssert.AreEqual(before, Goods.Select(Pack).ToArray());
            Assert.AreEqual(1, Tool.Stamp.Count(StampState.Blocked), "only the cell in the way is red");
        }

        [Test]
        public void AGolemInTheWay_Blocks()
        {
            Line();
            Presser(By(4, 2), Facing.North);
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            Assert.AreEqual(LayoutStamp.GolemInTheWay, _said.Last());
            Assert.IsNull(At(By(4, 0), Depot));
        }

        [Test]
        public void OffTheGround_Blocks()
        {
            Place(Depot, Here);
            Copy(Here, Here);
            StampAt(new Vector2Int(500, 500));
            Assert.AreEqual("off the ground", _said.Last());
        }

        [Test]
        public void WhatStandsThereAlready_IsSharedForNothing()
        {
            Line(); // the line ends in a crate labelled for Gears; the next starts from a crate
            Copy(Here, By(0, 2));
            int scrap = Pack(ItemType.Scrap);
            int presser = Chassis("BrassPresser").cost.Where(c => c.itemType == ItemType.Scrap).Sum(c => c.quantity);

            StampAt(By(0, 2));

            Assert.AreEqual(presser + 15, scrap - Pack(ItemType.Scrap), "one crate, not two");
            Assert.AreEqual(Facing.North, GolemAt(By(0, 3)).Facing);
            CollectionAssert.AreEqual(new[] { ItemType.Gear }, At(By(0, 2), Depot).GetPart<ICrate>().Labels.ToArray(), "what stood there is as it was");
        }

        [Test]
        public void AFacingMattersOnlyWhereItDoesSomething()
        {
            Place(Depot, Here, Facing.East);
            Place(Pipe, By(1, 0), Facing.East);
            Place(Splitter, By(2, 0), Facing.East);
            Place(Depot, By(0, 3), Facing.South);
            Place(Pipe, By(1, 3), Facing.North);
            Place(Splitter, By(2, 3), Facing.South);
            Copy(Here, By(2, 0));
            StampAt(By(0, 3));
            Assert.AreEqual("already built here", _said.Last());

            Place(Belt, By(4, 0), Facing.East);
            Place(Belt, By(4, 3), Facing.South);
            Copy(By(4, 0), By(4, 0));
            StampAt(By(4, 3));
            Assert.AreEqual(LayoutStamp.TileTaken, _said.Last(), "a belt the other way isn't the same belt");
        }

        // --- Short of goods -----------------------------------------------------------------------

        private void LeaveOnly(string good, int quantity) =>
            Assert.IsTrue(Pack(good) == quantity || _world.Wallet.Pack.TryWithdraw(good, Pack(good) - quantity));

        [Test]
        public void ShortOfGoods_ItBuildsWhatItCan_BuildingsFirst_AndAgainFinishesIt()
        {
            Line();
            Copy(Here, By(1, 2));
            LeaveOnly(ItemType.Scrap, 60); // two crates and the boiler, and nothing over for the Presser

            StampAt(By(4, 0));

            Assert.IsNull(GolemAt(By(4, 1)));
            Assert.AreEqual(5, new[] { At(By(4, 0), Depot), At(By(4, 2), Depot), At(By(5, 0), Boiler), At(By(5, 1), Pipe), At(By(5, 2), Pipe) }.Count(b => b != null));
            StringAssert.EndsWith("built 5 of 6", _said.Last());
            StringAssert.StartsWith("Need ", Build.LastStatusMessage);
            Assert.AreEqual(1, Tool.Stamp.ToBuild, "the rest, still over the same ground");

            StampAt(By(4, 0));
            StringAssert.StartsWith("Need ", _said.Last(), "nothing more to build with");

            CrateWorld.Give(_world, ItemType.Scrap, 500);
            StampAt(By(4, 0));
            Assert.IsNotNull(GolemAt(By(4, 1)));
            StampAt(By(4, 0));
            Assert.AreEqual("already built here", _said.Last());
        }

        [Test]
        public void AGolemWaits_WhileABuildingOfItsLineIsShort()
        {
            Line();
            Copy(Here, By(1, 2));
            LeaveOnly(ItemType.IronPlate, 5); // the pipes and the Presser, not the boiler

            StampAt(By(4, 0));

            StringAssert.EndsWith("built 4 of 6", _said.Last());
            Assert.IsNull(At(By(5, 0), Boiler));
            Assert.AreEqual(3, Pack(ItemType.IronPlate), "enough for the Presser");
            Assert.IsNull(GolemAt(By(4, 1)), "it would wake up before its line is there");
        }

        [Test]
        public void WhatWasStamped_IsInReach_AtOnce_AndNotAfterUndo()
        {
            Line();
            Copy(Here, By(1, 2));
            StampAt(By(14, 0));
            GolemEntity stamped = GolemAt(By(14, 1));
            Assert.IsNotNull(stamped);

            _world.Interactor.Position = new Vector3(stamped.Cell.x, stamped.Cell.y, 0f);
            Assert.IsTrue(_world.Interactor.TryPickUpNearestGolem(), "[G] finds it");
            Assert.AreSame(stamped, _world.Interactor.CarriedGolem);
            Assert.IsTrue(_world.Interactor.ToggleCarryGolem(), "set down again");

            _world.Undo();
            Assert.IsNull(GolemAt(By(14, 1)));
            Assert.IsFalse(_world.Interactor.TryPickUpNearestGolem(), "nothing left to find");
        }

        [Test]
        public void AFullWorkshop_LeavesTheGolemsOut_AndSaysWhy()
        {
            Line();
            Copy(Here, By(1, 2));
            _world.AssemblyBay.ConfigureCap(1);
            StampAt(By(4, 0));
            Assert.IsNotNull(At(By(4, 0), Depot));
            Assert.IsNull(GolemAt(By(4, 1)));
            StampAt(By(4, 0));
            Assert.AreEqual(LayoutStamp.NoMoreGolems, _said.Last());
            Assert.IsTrue(Tool.Stamp.WorkshopFull);
            StringAssert.Contains("holds no more golems", HeldTool.For(_world).Hint);
        }

        [Test]
        public void InCreative_ItsFree()
        {
            Line();
            Copy(Here, By(1, 2));
            foreach (string good in Goods)
            {
                LeaveOnly(good, 0);
            }
            _world.Buffers.CostsWaived = true;
            int said = _said.Count;
            StampAt(By(4, 0));
            Assert.IsNotNull(GolemAt(By(4, 1)));
            Assert.AreEqual(said, _said.Count, "no price to say");
        }

        // --- The plate ------------------------------------------------------------------------------

        [Test]
        public void ThePlate_SaysWhatToDo_ThenThePriceOfWhatsLeft()
        {
            Line();
            Tool.Take();
            HeldTool held = HeldTool.For(_world);
            Assert.AreEqual((BuildMenuLabels.CopyName, BuildMenuLabels.CopyHint), (held.Name, held.Hint));
            Build.Click(Here, false);
            Build.Hover(By(1, 2));
            Assert.AreEqual("1 golem, 5 buildings", HeldTool.For(_world).Hint);
            Build.Release();

            Build.Hover(By(8, 1));
            held = HeldTool.For(_world);
            Assert.AreEqual(BuildMenuLabels.LayoutName, held.Name);
            Assert.AreEqual("R turns it, Escape puts it away", held.Hint);
            Assert.IsTrue(held.Price.Count > 0 && held.Price.All(p => p.IsMet));

            Build.Hover(PointerFor(Here));
            held = HeldTool.For(_world);
            Assert.AreEqual((0, BuildMenuLabels.LayoutBuilt), (held.Price.Count, held.Note), "over the line it came from");
        }

        [Test]
        public void TheGuide_ByPad_GivesOneButtonForPickAndUndo()
        {
            KeyNames.Pad = true;
            try
            {
                string said = TextTokens.Fill(_world.Tutorial.Steps.Single(s => s.Id == "scav2").Body);
                Assert.AreEqual(2, said.Split(new[] { KeyNames.PadLeft }, StringSplitOptions.None).Length, said);
                StringAssert.EndsWith("takes the tool for what you point at, and with a tool in hand it undoes.", said);
            }
            finally
            {
                KeyNames.Pad = false;
            }
        }

        [Test]
        public void OnThePad_NoTextNamesTheMouse()
        {
            KeyNames.Pad = true;
            try
            {
                foreach (string text in new[] { BuildMenuLabels.CopyDescription, BuildMenuLabels.CopyHint, BuildMenuLabels.LayoutHint })
                {
                    string said = TextTokens.Fill(text);
                    CollectionAssert.IsEmpty(PadPhrasing.Leftover(said), said);
                    StringAssert.DoesNotContain("press A", said, "R2 draws the box and stamps");
                }
            }
            finally
            {
                KeyNames.Pad = false;
            }
        }

        [Test]
        public void ThePack_ShowsTheLayoutsGoods()
        {
            Line();
            Copy(Here, By(1, 2));
            Build.Hover(By(8, 1));
            _world.LookInPack();
            CollectionAssert.IsSubsetOf(Tool.Stamp.Price.Select(p => p.itemType).ToArray(), _world.Glance.Goods.ToArray());
        }

        // --- Undo -----------------------------------------------------------------------------------

        [Test]
        public void AStamp_IsOneStepForUndo()
        {
            Line();
            Copy(Here, By(1, 2));
            int[] before = Goods.Select(Pack).ToArray();
            StampAt(By(4, 0));
            Assert.AreEqual(1, Build.History.Count);

            BuildHistory.Result undo = _world.Undo();

            Assert.IsTrue(undo.Done, undo.Text);
            StringAssert.StartsWith("Took back 1 golem, 5 buildings  ·  +", undo.Text);
            CollectionAssert.AreEqual(before, Goods.Select(Pack).ToArray());
            Assert.AreEqual((5, 1), (Build.Buildings.Count(b => b.IsRuntimePlaced), _world.Golems.Count));
            Assert.AreEqual(0, Build.History.Count);
        }

        [Test]
        public void UndoingAStamp_LeavesAGolemReprogrammedSince()
        {
            Line();
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            GolemEntity copy = GolemAt(By(4, 1));
            GolemCopy was = GolemCopy.Of(copy);
            Assert.IsTrue(GolemProgramWriter.TryWrite(copy.Program, was.Chassis, was.LogicCore, was.Cards, was.ItemTypes, new[] { 3, 1 }));
            StringAssert.StartsWith("Took back 5 buildings", _world.Undo().Text);
            Assert.IsFalse(copy.IsRemoved);
        }

        [Test]
        public void UndoingAStamp_IsWholeOrNothing()
        {
            Line();
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            _world.Wallet.Pack.SetCapacityPerType(Pack(ItemType.Scrap) + 20); // room for a crate's, not a line's
            BuildHistory.Result undo = _world.Undo();
            Assert.AreEqual((false, "Can't undo: pack full of Scrap"), (undo.Done, undo.Text));
            Assert.IsNotNull(At(By(4, 0), Depot));
            Assert.IsNotNull(GolemAt(By(4, 1)));
            _world.Wallet.Pack.SetCapacityPerType(100000);
            Assert.IsTrue(_world.Undo().Done);
        }

        [Test]
        public void UndoingAStamp_WaitsForAGolemInTheHands()
        {
            Line();
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            GolemAt(By(4, 1)).SetHeld(true);
            StringAssert.Contains("down first", _world.Undo().Text);
            Assert.IsNotNull(At(By(4, 0), Depot));
        }

        [Test]
        public void AWreckedPiecePutBack_StillGoesWithItsStamp()
        {
            Line();
            Copy(Here, By(1, 2));
            StampAt(By(4, 0));
            Build.EnterDemolishMode();
            foreach (Vector2Int cell in new[] { By(4, 0), By(4, 1) }) // a crate, then the golem
            {
                Build.Click(cell, false);
                Build.Release();
            }
            Build.CancelPlacement();
            Assert.AreEqual(3, Build.History.Count);
            _world.Undo();
            _world.Undo();
            StringAssert.StartsWith("Took back 1 golem, 5 buildings", _world.Undo().Text);
        }

        // --- Pipes under belts (docs/crossings-design.md) -----------------------------------------

        [Test]
        public void ACrossing_ComesAlong_AndSteamStillCrosses()
        {
            Run(Belt, By(0, 1), By(2, 1));
            Run(Pipe, By(1, 0), By(1, 2));
            Copy(Here, By(2, 2));
            Assert.AreEqual(6, Tool.Held.Count);
            Assert.AreEqual(PipeShape.Crossing, Tool.Held.PipeShapeOf(Tool.Held.Buildings.Single(b => b.PrefabKey == Pipe && b.Cell == new Vector2Int(1, 1)), out Facing axis));
            Assert.AreEqual(Facing.North, axis);

            Build.RotateKey();
            StampAt(By(5, 0));

            Assert.AreEqual(Facing.East, _world.Steam.Crossings[By(6, 1)]);
            Assert.IsNotNull(At(By(6, 1), Belt));
            Assert.AreEqual(PipeShape.Crossing, At(By(6, 1), Pipe).GetPart<PlaceableSteamPipe>().Shape);
        }

        [Test]
        public void ALayout_CanCrossWhatStands()
        {
            Run(Belt, Here, By(2, 0));
            Run(Pipe, By(1, 3), By(1, 5));
            Copy(Here, By(2, 0));
            StampAt(By(0, 4));
            Assert.IsNotNull(At(By(1, 4), Belt), _said.LastOrDefault());
            Assert.IsTrue(_world.Steam.Crossings.ContainsKey(By(1, 4)));

            Copy(By(1, 5), By(1, 5)); // a lone pipe, under a straight belt
            StampAt(By(1, 0));
            Assert.IsTrue(_world.Steam.Crossings.ContainsKey(By(1, 0)), _said.LastOrDefault());
        }

        [Test]
        public void ALayoutsOwnTurn_CantCross()
        {
            Run(Belt, Here, By(2, 0));
            Run(Belt, By(3, 0), By(3, 2)); // the corner is at 3, 0
            Place(Pipe, By(3, 5));
            Copy(Here, By(3, 2));
            StampAt(By(0, 5));
            Assert.AreEqual("can't turn over a pipe", _said.Last());

            Run(Pipe, By(6, 0), By(7, 0)); // two side by side can't go along one belt
            Place(Belt, By(6, 4), Facing.East);
            Copy(By(6, 0), By(7, 0));
            StampAt(By(6, 4));
            Assert.AreEqual("only straight across a belt", _said.Last());
        }

        // --- No goods are made ---------------------------------------------------------------------

        [Test]
        public void ARandomRun_NeverMakesOrLosesAGood()
        {
            Line();
            Run(Belt, By(3, 0), By(3, 2));
            var random = new System.Random(20261217);
            Vector2Int Any() => By(random.Next(-2, 10), random.Next(-1, 7));
            int[] before = Worth();
            int stamps = 0, undone = 0, refused = 0;
            for (int i = 0; i < 1200; i++)
            {
                int what = random.Next(10);
                if (what < 2 || (what < 6 && Tool.Held == null))
                {
                    Copy(Any(), Any());
                }
                else if (what < 6)
                {
                    if (random.Next(3) == 0)
                    {
                        Build.RotateKey();
                    }
                    int standing = Build.Buildings.Count + _world.Golems.Count;
                    StampAt(Any());
                    if (Build.Buildings.Count + _world.Golems.Count > standing)
                    {
                        stamps++;
                    }
                    else
                    {
                        refused++;
                    }
                }
                else if (what < 8)
                {
                    Build.EnterDemolishMode();
                    Build.Click(Any(), false);
                    Build.Hover(Any());
                    Build.Release();
                }
                else if (_world.Undo().Done)
                {
                    undone++;
                }
                CollectionAssert.AreEqual(before, Worth(), "step " + i);
                Assert.AreEqual(_world.Golems.Count, _world.Golems.Select(g => g.Cell).Distinct().Count(), "two golems on a tile, step " + i);
                Assert.AreEqual(_world.Golems.Count, _world.Golems.Select(g => g.GolemId).Distinct().Count(), "two golems of one name, step " + i);
                if (i % 40 == 39)
                {
                    // Between steps the player spends or earns, and the cap moves.
                    _world.AssemblyBay.ConfigureCap(random.Next(3, 20));
                    LeaveOnly(ItemType.Scrap, 0);
                    CrateWorld.Give(_world, ItemType.Scrap, random.Next(0, 900));
                    if (Build.Buildings.Count + _world.Golems.Count < 5)
                    {
                        CrateWorld.Give(_world, ItemType.Scrap, 900);
                        Build.Layouts.Take();
                        Place(Depot, By(0, 0));
                        Place(Depot, By(1, 0));
                        Presser(By(0, 1), Facing.North);
                    }
                    before = Worth();
                }
            }
            Assert.IsTrue(stamps > 60 && undone > 60 && refused > 60, $"{stamps} stamps, {undone} undone, {refused} refused");
        }

        // The pack, and what everything standing would pay back.
        private int[] Worth() => Goods.Select(good => Pack(good)
            + Build.Buildings.Where(b => !b.IsRemoved).SelectMany(BuildModeController.RefundFor).Where(r => r.itemType == good).Sum(r => r.quantity)
            + _world.Golems.Where(g => !g.IsRemoved).SelectMany(g => _world.StarterStation.RefundFor(g)).Where(r => r.itemType == good).Sum(r => r.quantity)).ToArray();
    }
}
