using System;
using System.Collections.Generic;
using System.IO;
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
using GolemFactory.Save;
using GolemFactory.Steam;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>What a stamp can't pay for stays as outlines (docs/layouts-design.md §3), on the world the game composes.</summary>
    public class LayoutOutlineTests
    {
        private const string Belt = "BeltPrefab";
        private const string Pipe = "SteamPipePrefab";
        private const string Boiler = "BoilerPrefab";
        private const string Depot = "DepotPrefab";

        private static readonly string[] Goods = { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear, ItemType.Brass, ItemType.Coke };
        private static readonly Vector2Int Here = new Vector2Int(-6, 4);
        private static readonly Vector2Int There = new Vector2Int(6, 4);

        private SandboxWorld _world;
        private readonly List<string> _said = new List<string>();
        private BuildModeController Build => _world.Build;
        private LayoutTool Tool => _world.Build.Layouts;
        private LayoutOutlines Outlines => _world.Build.Outlines;
        private PlayerInteractor Hands => _world.Interactor;

        [SetUp]
        public void SetUp() => Compose();

        private void Compose()
        {
            _world = CrateWorld.Compose();
            _world.Wallet.Pack.SetCapacityPerType(100000);
            foreach (string good in Goods)
            {
                CrateWorld.Give(_world, good, 5000);
            }
            Assert.IsTrue(_world.Patents.TryPatent(new Blueprint("a patent", "LocalPlayer", _world.Definitions.Chassis["ClockworkScavenger"], null,
                new List<AppendageActionDefinition>())));
            _said.Clear();
            Build.PopupRaised += p => _said.Add(p.Text);
        }

        // --- The rig ------------------------------------------------------------------------------

        private int Pack(string good) => CrateWorld.Pack(_world, good);
        private static Vector2Int By(int x, int y) => Here + new Vector2Int(x, y);
        private static Vector2Int At(int x, int y) => There + new Vector2Int(x, y);

        private PlaceableBuilding Standing(Vector2Int cell, string key) =>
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
            Assert.IsNotNull(Standing(to, key), key + ": " + (_said.Count > 0 ? _said.Last() : ""));
        }

        private void Place(string key, Vector2Int cell, Facing facing = Facing.North) => Run(key, cell, cell, facing);

        private GolemEntity Presser(Vector2Int cell, Facing facing, int batch = 7)
        {
            Assert.IsTrue(_world.StarterStation.TryConstructGolem(_world.Definitions.Chassis["BrassPresser"], out GolemEntity golem), _world.StarterStation.LastRefusalReason);
            AppendageActionDefinition haul = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Haul);
            AppendageActionDefinition push = _world.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Push);
            LogicCoreDefinition always = _world.Definitions.LogicCores.Values.First(c => c.triggerType == TriggerType.AlwaysOn);
            Assert.IsTrue(GolemProgramWriter.TryWrite(golem.Program, golem.Program.chassis, always, new[] { haul, push }, new[] { ItemType.Gear, "" }, new[] { batch, 1 }));
            golem.SetPlacement(cell, facing);
            return golem;
        }

        /// <summary>LayoutTests' line: a crate, a Presser and a labelled crate going north, a boiler and two pipes beside them. Six pieces.</summary>
        private void Line()
        {
            Place(Depot, Here);
            Place(Depot, By(0, 2));
            Standing(By(0, 2), Depot).GetPart<ICrate>().SetLabels(ItemType.Gear);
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

        private void StampAt(Vector2Int corner)
        {
            Vector2Int pointer = corner - Tool.Held.CornerAt(Vector2Int.zero);
            Build.Hover(pointer);
            Build.Click(pointer, false);
            Build.Release();
        }

        private void Leave(string good, int quantity) =>
            Assert.IsTrue(Pack(good) == quantity || _world.Wallet.Pack.TryWithdraw(good, Pack(good) - quantity));

        // The line copied and stamped There with this much Scrap: 60 builds all but the Presser, 0 nothing.
        private void StampShort(int scrap)
        {
            Line();
            Copy(Here, By(1, 2));
            if (scrap == 0)
            {
                StampBroke(There);
            }
            else
            {
                Leave(ItemType.Scrap, scrap);
                StampAt(There);
            }
            Build.CancelPlacement();
        }

        // Stamped with an empty pack, so all of it is outlined. Then the goods are back, but for Scrap.
        private void StampBroke(Vector2Int corner)
        {
            foreach (string good in Goods)
            {
                Leave(good, 0);
            }
            StampAt(corner);
            foreach (string good in Goods.Where(g => g != ItemType.Scrap))
            {
                CrateWorld.Give(_world, good, 5000);
            }
        }

        private void StandAt(Vector2Int cell, float east = 0f, float north = 0f)
        {
            Hands.Position = new Vector3(cell.x + east, cell.y + north, 0f);
            _world.Advance(0.3f);
            Hands.Poll();
        }

        private void Wreck(Vector2Int from, Vector2Int to)
        {
            Build.EnterDemolishMode();
            Build.Click(from, false);
            Build.Hover(to);
            Build.Release();
            Build.CancelPlacement();
        }

        private string Drawn() => string.Join("\n", Outlines.All.Select(o => o.Building != null
                ? $"{o.Building.PrefabKey} {o.Cell.x},{o.Cell.y} {o.Building.Facing} [{string.Join(",", o.Building.Labels)}]"
                : $"{o.Golem.Chassis.name} {o.Cell.x},{o.Cell.y} {o.Golem.Facing} {o.Golem.LogicCore?.name} {string.Join(",", o.Golem.Cards.Select(c => c.name))} "
                    + $"{string.Join(",", o.Golem.ItemTypes)} {string.Join(",", o.Golem.Quantities)}")
            .OrderBy(line => line, StringComparer.Ordinal));

        // --- What a stamp leaves --------------------------------------------------------------------

        [Test]
        public void WhatAStampCantPayFor_StaysAsOutlines()
        {
            StampShort(60);
            Outline left = Outlines.All.Single();
            Assert.AreEqual(At(0, 1), left.Cell);
            Assert.AreEqual(7, left.Golem.Quantities[0], "with its program");
            StringAssert.EndsWith("built 5 of 6", _said.Last());
        }

        [Test]
        public void WithNothingToPay_TheWholeLineIsOutlined()
        {
            Line();
            Copy(Here, By(1, 2));
            foreach (string good in Goods)
            {
                Leave(good, 0);
            }
            StampAt(There);
            Assert.AreEqual(6, Outlines.All.Count);
            StringAssert.StartsWith("outlined  ·  Need ", _said.Last());
            CollectionAssert.AreEqual(new[] { ItemType.Gear }, Outlines.All.Single(o => o.Cell == At(0, 2)).Building.Labels);

            int version = Outlines.Version, steps = Build.History.Count;
            StampAt(There);
            StringAssert.StartsWith("Need ", _said.Last(), "the same again changes nothing");
            Assert.AreEqual((version, steps, 6), (Outlines.Version, Build.History.Count, Outlines.All.Count));
        }

        [Test]
        public void BlockedAnywhere_NothingIsOutlined()
        {
            Line();
            Place(Belt, At(0, 1), Facing.East);
            Copy(Here, By(1, 2));
            Leave(ItemType.Scrap, 0);
            StampAt(There);
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void AnOutline_IsOnlyADrawing()
        {
            StampShort(0);
            Assert.AreEqual(6, Outlines.All.Count);
            foreach (Outline outline in Outlines.All)
            {
                Assert.IsFalse(_world.Grid.IsOccupied(outline.Cell));
                Assert.IsTrue(Build.IsCellBuildable(outline.Cell));
            }
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            int scrap = Pack(ItemType.Scrap);
            StandAt(At(0, 1));
            for (int i = 0; i < 40; i++)
            {
                _world.Advance(0.25f);
            }
            Assert.AreEqual((6, scrap), (Outlines.All.Count, Pack(ItemType.Scrap)), "it never builds itself");
        }

        [Test]
        public void TheSameLayoutAgain_FinishesWhatWasOutlined()
        {
            StampShort(60);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            Copy(Here, By(1, 2));
            StampAt(There);
            Assert.IsNotNull(GolemAt(At(0, 1)));
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void AnotherLayoutOnTop_TakesOnlyTheTilesItNeeds()
        {
            StampShort(0);
            CrateWorld.Give(_world, ItemType.Scrap, 15);
            Place(Depot, By(0, 6));
            Copy(By(0, 6), By(0, 6));
            StampAt(At(1, 2)); // over the second pipe
            Assert.AreEqual(6, Outlines.All.Count);
            Assert.AreEqual(Depot, Outlines.All.Single(o => o.Cell == At(1, 2)).Building.PrefabKey);
        }

        // --- E ------------------------------------------------------------------------------------------

        [Test]
        public void E_BuildsTheRest_AsTheGoodsAllow_BuildingsFirst()
        {
            StampShort(0);
            CrateWorld.Give(_world, ItemType.Scrap, 60);
            StandAt(At(0, 1));
            StringAssert.StartsWith("[E]  Build the rest  -  needs ", Hands.CurrentPrompt);
            StringAssert.Contains(" Scrap", Hands.CurrentPrompt);

            Assert.IsTrue(Hands.Interact());
            Assert.IsNotNull(Standing(At(0, 2), Depot));
            CollectionAssert.AreEqual(new[] { ItemType.Gear }, Standing(At(0, 2), Depot).GetPart<ICrate>().Labels.ToArray());
            Assert.IsNull(GolemAt(At(0, 1)));
            Assert.AreEqual(1, Outlines.All.Count);
            StringAssert.EndsWith("built 5 of 6", _said.Last());

            CrateWorld.Give(_world, ItemType.Scrap, 500);
            StandAt(At(0, 1));
            Assert.IsTrue(Hands.Interact());
            GolemEntity golem = GolemAt(At(0, 1));
            Assert.AreEqual((Facing.North, 7), (golem.Facing, golem.Program.GetQuantityAt(0)));
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void E_BuildsOneStampsOutlines_NotAnothers()
        {
            StampShort(0);
            Copy(Here, By(1, 2));
            StampBroke(At(3, 0));
            Assert.AreEqual(12, Outlines.All.Count);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            StandAt(There);
            Hands.Interact();
            Assert.AreEqual(6, Outlines.All.Count);
            Assert.IsTrue(Outlines.All.All(o => o.Cell.x >= At(3, 0).x));
        }

        [Test]
        public void WithoutTheGoods_ThePromptIsGrey_AndEIsLeftToWhatStands()
        {
            StampShort(60); // only the Presser is missing, between two crates
            StandAt(At(0, 1));
            StringAssert.StartsWith("Outlines  -  needs ", Hands.CurrentPrompt, "the crates beside it are empty");
            Standing(At(0, 2), Depot).GetPart<ICrate>().Buffer.Deposit(ItemType.Gear, 5);
            Standing(There, Depot).GetPart<ICrate>().Buffer.Deposit(ItemType.Gear, 5);
            StandAt(At(0, 1));
            Assert.AreEqual(InteractionKind.Sort, Hands.CurrentPick.Kind, "a crate with goods in it");

            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            StandAt(At(0, 1));
            Assert.AreEqual(InteractionKind.Outline, Hands.CurrentPick.Kind, "once it can be built");
            StandAt(At(0, 2));
            Assert.AreEqual(InteractionKind.Sort, Hands.CurrentPick.Kind, "a nearer crate still wins");
        }

        [Test]
        public void I_StillTakesABoilersCoke_WithAnOutlineNearer()
        {
            StampShort(60);
            Standing(At(1, 0), Boiler).GetPart<PlaceableBoiler>().Boiler.SetCoke(9);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            StandAt(At(0, 1), 0.6f, -0.3f); // between the two, nearer the outline
            Assert.AreEqual(InteractionKind.Outline, Hands.CurrentPick.Kind);
            Leave(ItemType.Coke, 0);
            Assert.IsTrue(Hands.OpenInventory());
            Assert.AreEqual(9, Pack(ItemType.Coke));
        }

        [Test]
        public void AwayFromEverything_AnOutlineSaysWhatItNeeds()
        {
            Line();
            Copy(By(0, 1), By(0, 1));
            Leave(ItemType.Scrap, 0);
            StampAt(There);
            Build.CancelPlacement();
            StandAt(There);
            Assert.AreEqual(InteractionAffordance.Unavailable, Hands.CurrentAffordance);
            StringAssert.StartsWith("Outlines  -  needs ", Hands.CurrentPrompt);
            Assert.IsFalse(Hands.Interact());
            StringAssert.StartsWith("Need ", Hands.LastStatusMessage);
            StandAt(There, 2.5f);
            StringAssert.StartsWith("Move closer to build the rest  -  needs ", Hands.CurrentPrompt);

            _world.LookInPack();
            Assert.IsNull(Hands.OutlinesInReach, "out of reach");
            StandAt(There);
            _world.LookInPack();
            CollectionAssert.IsSubsetOf(Outlines.PlanFor(Outlines.All[0]).Price.Select(p => p.itemType).ToArray(), _world.Glance.Goods.ToArray());
        }

        [Test]
        public void WhatsShort_IsNamedFirst_AndALongListIsCut()
        {
            StampShort(0);
            string[] price = Outlines.PlanFor(Outlines.All[0]).Price.Select(p => p.itemType).ToArray();
            StringAssert.StartsWith("needs " + Outlines.PlanFor(Outlines.All[0]).Price.Single(p => p.itemType == ItemType.Scrap).quantity + " Scrap", Outlines.Needs(Outlines.PlanFor(Outlines.All[0])));
            Leave(ItemType.Gear, 0);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            StringAssert.IsMatch(@"^needs \d+ Gear, ", Outlines.Needs(Outlines.PlanFor(Outlines.All[0], fresh: true)));
            Assert.IsTrue(price.Length <= 4, "or the next line tests nothing new");

            var big = new[] { "ClockworkScavenger", "BrassPresser", "SteamHauler", "Zeppelin" }.Where(_world.Definitions.Chassis.ContainsKey).ToList();
            foreach (string chassis in _world.Definitions.Chassis.Keys)
            {
                foreach (RecipeIngredient c in _world.Definitions.Chassis[chassis].cost)
                {
                    CrateWorld.Give(_world, c.itemType, 500);
                }
            }
            int x = 0;
            foreach (ChassisDefinition chassis in _world.Definitions.Chassis.Values)
            {
                if (_world.StarterStation.TryConstructGolem(chassis, out GolemEntity golem))
                {
                    golem.SetPlacement(By(x++, -3), Facing.North);
                }
            }
            Copy(By(0, -3), By(x, -3));
            foreach (string good in Tool.Held.Golems.SelectMany(g => g.Chassis.cost).Select(c => c.itemType).Distinct())
            {
                Leave(good, 0);
            }
            StampAt(At(0, -4));
            string needs = Outlines.Needs(Outlines.PlanFor(Outlines.All.Last(), fresh: true));
            StringAssert.IsMatch(@"^needs \d+ [^,]+, \d+ [^,]+, \d+ [^,]+, \d+ [^,]+ and \d+ more goods$", needs);
        }

        [Test]
        public void AFullWorkshop_SaysSo_AndTheGolemsWait()
        {
            StampShort(60);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            _world.AssemblyBay.ConfigureCap(1);
            Assert.AreEqual(LayoutStamp.NoMoreGolems, Outlines.Needs(Outlines.PlanFor(Outlines.All[0], fresh: true)));
            Assert.IsFalse(Build.BuildOutlines(Outlines.All[0]));
            Assert.AreEqual(LayoutStamp.NoMoreGolems, _said.Last());
            Assert.AreEqual(1, Outlines.All.Count);
        }

        [Test]
        public void SomethingInTheWay_IsPassedOver_AndTheGolemWaitsForIt()
        {
            StampShort(0);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            GolemEntity stray = Presser(There, Facing.East, batch: 2); // set down on the first crate's outline
            Assert.IsTrue(Build.BuildOutlines(Outlines.All[0]));
            CollectionAssert.AreEquivalent(new[] { There, At(0, 1) }, Outlines.All.Select(o => o.Cell).ToArray());
            Assert.IsFalse(Build.BuildOutlines(Outlines.All[0]));
            Assert.AreEqual(LayoutStamp.GolemInTheWay, _said.Last());
            Assert.AreEqual(LayoutStamp.GolemInTheWay, Outlines.Needs(Outlines.PlanFor(Outlines.All[0], fresh: true)));

            stray.SetPlacement(At(-3, 0), Facing.East);
            Assert.IsTrue(Build.BuildOutlines(Outlines.All[0]));
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void InCreative_ThePromptCountsThePieces()
        {
            StampShort(0);
            _world.Buffers.CostsWaived = true;
            Assert.AreEqual("1 golem, 5 buildings", Outlines.Needs(Outlines.PlanFor(Outlines.All[0], fresh: true)));
            Assert.IsTrue(Build.BuildOutlines(Outlines.All[0]));
            CollectionAssert.IsEmpty(Outlines.All);
        }

        // --- What takes an outline away -----------------------------------------------------------

        [Test]
        public void TheWreckingBar_ClearsThemForNothing_ByClickAndByDrag()
        {
            StampShort(0);
            int[] before = Goods.Select(Pack).ToArray();
            Build.EnterDemolishMode();
            Assert.AreEqual(BuildGhostState.Removable, Build.GhostStateFor(There));
            Assert.AreEqual(BuildGhostState.NothingToRemove, Build.GhostStateFor(At(-2, 0)));
            Wreck(There, There);
            Assert.AreEqual("outline cleared", _said.Last());
            Assert.AreEqual(5, Outlines.All.Count);
            Wreck(At(1, 0), At(1, 2));
            CollectionAssert.AreEquivalent(new[] { At(0, 1), At(0, 2) }, Outlines.All.Select(o => o.Cell).ToArray());
            CollectionAssert.AreEqual(before, Goods.Select(Pack).ToArray());

            _world.Undo();
            Assert.AreEqual(5, Outlines.All.Count, "a sweep comes back in one step");
            Assert.AreEqual("Put back 1 outline", _world.Undo().Text);
            Assert.AreEqual(6, Outlines.All.Count);
        }

        [Test]
        public void BuildingOnItsTile_ReplacesIt_AndUndoBringsItBack()
        {
            StampShort(0);
            CrateWorld.Give(_world, ItemType.Scrap, 100);
            Place(Belt, There);
            Assert.AreEqual(5, Outlines.All.Count);
            Assert.IsTrue(_world.Undo().Done);
            Assert.IsNull(Standing(There, Belt));
            Assert.AreEqual(6, Outlines.All.Count);
        }

        [Test]
        public void AGolemSetDownAsOutlined_TakesItsPlace()
        {
            StampShort(60);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            GolemEntity other = Presser(At(0, 1), Facing.North, batch: 2);
            _world.Advance(0.3f);
            Assert.AreEqual(1, Outlines.All.Count, "another program isn't the one outlined");
            Assert.IsTrue(GolemProgramWriter.TryWrite(other.Program, Outlines.All[0].Golem.Chassis, Outlines.All[0].Golem.LogicCore,
                Outlines.All[0].Golem.Cards, Outlines.All[0].Golem.ItemTypes, Outlines.All[0].Golem.Quantities));
            _world.Advance(0.3f);
            CollectionAssert.IsEmpty(Outlines.All);
        }

        // --- Undo -------------------------------------------------------------------------------------

        [Test]
        public void UndoingAStamp_TakesItsOutlinesToo()
        {
            StampShort(60);
            Assert.AreEqual(1, Build.History.Count);
            Assert.IsTrue(_world.Undo().Done);
            CollectionAssert.IsEmpty(Outlines.All);
            Assert.IsNull(Standing(There, Depot));

            Copy(Here, By(1, 2));
            StampBroke(There);
            Assert.AreEqual("Took back 6 outlines", _world.Undo().Text);
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void UndoingE_PutsTheOutlinesBack()
        {
            StampShort(0);
            string before = Drawn();
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            int scrap = Pack(ItemType.Scrap);
            Build.BuildOutlines(Outlines.All[0]);
            CollectionAssert.IsEmpty(Outlines.All);

            StringAssert.StartsWith("Took back 1 golem, 5 buildings", _world.Undo().Text);
            Assert.AreEqual(before, Drawn());
            Assert.AreEqual(scrap, Pack(ItemType.Scrap));
            Assert.IsTrue(Build.BuildOutlines(Outlines.All[0]), "still one site");
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void UndoingE_LeavesNoOutlineUnderAGolemThatStays()
        {
            StampShort(60);
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            Build.BuildOutlines(Outlines.All[0]);
            GolemEntity golem = GolemAt(At(0, 1));
            GolemCopy was = GolemCopy.Of(golem);
            Assert.IsTrue(GolemProgramWriter.TryWrite(golem.Program, was.Chassis, was.LogicCore, was.Cards, was.ItemTypes, new[] { 3, 1 }));
            StringAssert.StartsWith("Took back 5 buildings", _world.Undo().Text, "E's step has nothing left to undo, so the stamp's goes");
            Assert.IsFalse(golem.IsRemoved);
            CollectionAssert.IsEmpty(Outlines.All);
        }

        // --- Belts and pipes ------------------------------------------------------------------------

        [Test]
        public void AnOutlinedBelt_IsDrawnAsItWillRun_FromWhatStandsBesideIt()
        {
            Run(Belt, Here, By(2, 0));
            Run(Belt, By(3, 0), By(3, 2)); // the corner is at 3, 0
            Copy(Here, By(3, 2));
            Leave(ItemType.Scrap, 3);
            StampAt(There);
            Assert.AreEqual(3, Outlines.All.Count, "three belts built");
            Outline corner = Outlines.All.Single(o => o.Cell == At(3, 0));
            Assert.AreNotEqual(BeltShape.Straight, Outlines.Picture.BeltShapeOf(corner.Building));
            Build.CancelPlacement();
            Wreck(At(2, 0), At(2, 0));
            Assert.AreEqual(BeltShape.Straight, Outlines.Picture.BeltShapeOf(corner.Building), "nothing feeds it from the side now");
        }

        [Test]
        public void ACrossing_CanBeHalfBuilt_AndHalfOutlined()
        {
            Run(Belt, By(0, 1), By(2, 1));
            Run(Pipe, By(1, 0), By(1, 2));
            Copy(Here, By(2, 2));
            Leave(ItemType.IronPlate, 0); // the belts, not the pipes
            Leave(ItemType.Scrap, 3);
            StampAt(There);
            Assert.IsNotNull(Standing(At(1, 1), Belt), _said.Last());
            Assert.AreEqual(3, Outlines.All.Count);
            Outline under = Outlines.All.Single(o => o.Cell == At(1, 1));
            Assert.AreEqual(PipeShape.Crossing, Outlines.Picture.PipeShapeOf(under.Building, out _));

            CrateWorld.Give(_world, ItemType.IronPlate, 50);
            CrateWorld.Give(_world, ItemType.Scrap, 50);
            Assert.IsTrue(Build.BuildOutlines(under));
            CollectionAssert.IsEmpty(Outlines.All);
            Assert.IsTrue(_world.Steam.Crossings.ContainsKey(At(1, 1)));
        }

        [Test]
        public void ABeltLaidByHand_LeavesThePipeOutlinedUnderIt()
        {
            Run(Belt, By(0, 1), By(2, 1));
            Run(Pipe, By(1, 0), By(1, 2));
            Copy(Here, By(2, 2));
            StampBroke(There);
            Assert.AreEqual(6, Outlines.All.Count);
            CrateWorld.Give(_world, ItemType.Scrap, 5);
            Place(Belt, At(1, 1), Facing.East);
            Assert.AreEqual(5, Outlines.All.Count);
            Assert.AreEqual(Pipe, Outlines.All.Single(o => o.Cell == At(1, 1)).Building.PrefabKey);
            CrateWorld.Give(_world, ItemType.Scrap, 50);
            Assert.IsTrue(Build.BuildOutlines(Outlines.All[0]));
            CollectionAssert.IsEmpty(Outlines.All);
            Assert.IsTrue(_world.Steam.Crossings.ContainsKey(At(1, 1)));
        }

        // --- The save ---------------------------------------------------------------------------------

        private string Saved(Action<SaveData> change = null)
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-outlines-" + Guid.NewGuid().ToString("N") + ".json");
            _world.SaveTo(path);
            if (change != null)
            {
                SaveData data = SaveFileIO.ReadFromFile(path);
                change(data);
                SaveFileIO.WriteToFile(data, path);
            }
            return path;
        }

        private void Load(string path)
        {
            try
            {
                _world.LoadFrom(path);
                _world.Wallet.Pack.SetCapacityPerType(100000); // the load put its own cap back
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ASave_KeepsTheOutlines_AndWhichBelongTogether()
        {
            StampShort(0);
            Copy(Here, By(1, 2));
            Build.RotateKey();
            StampBroke(At(3, 0));
            string before = Drawn();
            string path = Saved();
            Compose();
            Load(path);
            Assert.AreEqual(before, Drawn());
            CrateWorld.Give(_world, ItemType.Scrap, 5000);
            Assert.IsTrue(Build.BuildOutlines(Outlines.All.First(o => o.Cell == There)));
            Assert.AreEqual(6, Outlines.All.Count, "the other stamp's stay");
            Assert.AreEqual(7, GolemAt(At(0, 1)).Program.GetQuantityAt(0));
        }

        [Test]
        public void ALoad_ReplacesTheOutlines_AndAnOlderSaveHasNone()
        {
            StampShort(0);
            string older = Saved(d => d.outlines = null);
            Load(older);
            CollectionAssert.IsEmpty(Outlines.All);
        }

        [Test]
        public void WhatThisBuildCantName_IsLeftOut()
        {
            StampShort(0);
            string path = Saved(d =>
            {
                d.outlines[0].buildings[0].prefabKey = "GonePrefab";
                d.outlines[0].golems[0].appendageNames[0] = "GoneCard";
                d.outlines[0].golems.Add(new GolemEntry { chassisName = "GoneChassis" });
            });
            Load(path);
            Assert.AreEqual(5, Outlines.All.Count);
            GolemCopy golem = Outlines.All.Single(o => o.Golem != null).Golem;
            Assert.AreEqual((1, 1), (golem.Cards.Count, golem.Quantities[0]), "the card left keeps its own batch");
        }

        // --- No goods are made ----------------------------------------------------------------------

        [Test]
        public void ARandomRun_NeverMakesOrLosesAGood_AndNoOutlineLiesUnderAThing()
        {
            Line();
            Run(Belt, By(3, 0), By(3, 2));
            var random = new System.Random(20261217);
            Vector2Int Any() => By(random.Next(-2, 10), random.Next(-1, 7));
            int[] before = Worth();
            int outlined = 0, built = 0, undone = 0, cleared = 0, loads = 0;
            for (int i = 0; i < 1500; i++)
            {
                int what = random.Next(12), drawn = Outlines.All.Count;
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
                    StampAt(Any());
                    outlined += Outlines.All.Count > drawn ? 1 : 0;
                }
                else if (what < 8)
                {
                    Wreck(Any(), Any());
                    cleared += Outlines.All.Count < drawn ? 1 : 0;
                }
                else if (what < 10)
                {
                    if (drawn > 0)
                    {
                        Build.BuildOutlines(Outlines.All[random.Next(drawn)]);
                        built += Outlines.All.Count < drawn ? 1 : 0;
                    }
                }
                else if (_world.Undo().Done)
                {
                    undone++;
                }
                if (i % 211 == 210)
                {
                    string was = Drawn();
                    Load(Saved());
                    Assert.AreEqual(was, Drawn(), "over a load, step " + i);
                    loads++;
                }
                CollectionAssert.AreEqual(before, Worth(), "step " + i);
                foreach (IGrouping<Vector2Int, Outline> tile in Outlines.All.GroupBy(o => o.Cell))
                {
                    Assert.IsTrue(tile.Count() + (_world.Grid.IsOccupied(tile.Key) ? 1 : 0) == 1 || tile.All(o => o.Building?.PrefabKey == Belt || o.Building?.PrefabKey == Pipe),
                        $"step {i}: {tile.Count()} outlines at {tile.Key.x},{tile.Key.y}, taken {_world.Grid.IsOccupied(tile.Key)}");
                }
                if (i % 25 == 24)
                {
                    _world.AssemblyBay.ConfigureCap(random.Next(3, 20));
                    Leave(ItemType.Scrap, 0);
                    CrateWorld.Give(_world, ItemType.Scrap, random.Next(0, 160));
                    if (Build.Buildings.Count + _world.Golems.Count < 5)
                    {
                        CrateWorld.Give(_world, ItemType.Scrap, 900);
                        Build.CancelPlacement();
                        Wreck(By(0, 0), By(1, 1));
                        Place(Depot, By(0, 0));
                        Place(Depot, By(1, 0));
                    }
                    before = Worth();
                }
            }
            Assert.IsTrue(outlined > 40 && built > 40 && undone > 40 && cleared > 20 && loads > 5, $"{outlined} outlined, {built} built, {undone} undone, {cleared} cleared, {loads} loads");
        }

        // The pack, and what everything standing would pay back. Outlines are worth nothing.
        private int[] Worth() => Goods.Select(good => Pack(good)
            + Build.Buildings.Where(b => !b.IsRemoved).SelectMany(BuildModeController.RefundFor).Where(r => r.itemType == good).Sum(r => r.quantity)
            + _world.Golems.Where(g => !g.IsRemoved).SelectMany(g => _world.StarterStation.RefundFor(g)).Where(r => r.itemType == good).Sum(r => r.quantity)).ToArray();
    }
}
