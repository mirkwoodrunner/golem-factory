using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.ClockTower;
using GolemFactory.Compat;
using GolemFactory.Data;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.Tests.Data;
using GolemFactory.World;
using GolemFactory.AssemblyLine;
using GolemFactory.UI;
using NUnit.Framework;

namespace GolemFactory.Tests.World
{
    /// <summary>
    /// The composed Sandbox (G5): the real setup, the real build menu, wired the way
    /// SandboxBootstrap wired it -- so every placeable is exercised through the same
    /// BuildModeController the player's clicks reach.
    /// </summary>
    public class SandboxWorldTests
    {
        private static SandboxWorld Compose(bool creative = false)
        {
            DefinitionSet definitions = AuthoredData.Load();
            SandboxSetup setup = SandboxSetupTests.LoadReal();
            setup.creativeMode = creative;
            return SandboxWorld.Compose(definitions, setup, PlaceableCatalogTests.LoadReal(definitions));
        }

        private static void Afford(SandboxWorld world, PlaceableBuilding prefab, int times = 1)
        {
            foreach (RecipeIngredient c in prefab.Cost)
            {
                world.Buffers.Deposit(world.StockpileBufferId, c.itemType, c.quantity * times);
            }
        }

        private static Dictionary<string, int> Stock(SandboxWorld world) =>
            new[] { ItemType.Scrap, ItemType.Brass, ItemType.IronPlate, ItemType.Casing, ItemType.Gear, ItemType.Slag }
                .ToDictionary(t => t, t => world.Buffers.GetQuantity(world.StockpileBufferId, t));

        [Test]
        public void TheBuildMenuIsTheCatalog()
        {
            SandboxWorld world = Compose();
            Assert.AreEqual(world.Placeables.Count, world.Build.AvailablePrefabs.Count);
            // Unity's ten plus the belt splitter, the Pneumatic Post and the Golem Foundry, less the
            // Clock Tower: it stands on its own site in the town square now (G10), never placed
            // from the menu.
            Assert.AreEqual(12, world.Build.AvailablePrefabs.Count);
            Assert.IsFalse(world.Placeables.Any(p => p.Key == SandboxWorld.ClockTowerKey));
        }

        [Test]
        public void EveryPlaceable_PlacesChargingItsCost_AndDemolishesWithAFullRefund()
        {
            SandboxWorld world = Compose();
            var cell = new Vector2Int(2, 2);
            // Late prices use the room the pack's rungs give (tuning-data-spec §8.1): the Freight
            // Mast asks 120 Iron Plate, so this pack is a fully upgraded one.
            world.PackUpgrade.Restore(world.PackUpgrade.Rungs.Count);

            foreach (PlaceableEntry entry in world.Placeables)
            {
                Afford(world, entry.Prefab);
                Dictionary<string, int> before = Stock(world);

                world.Build.SetActivePrefab(entry.Prefab);
                world.Build.PlaceOrRemove(cell);
                Assert.IsTrue(world.Grid.IsOccupied(cell), entry.Key + " placed");
                foreach (RecipeIngredient c in entry.Prefab.Cost)
                {
                    Assert.AreEqual(before[c.itemType] - c.quantity, Stock(world)[c.itemType], $"{entry.Key} charged {c.itemType}");
                }

                world.Build.EnterDemolishMode();
                world.Build.PlaceOrRemove(cell);
                Assert.IsFalse(world.Grid.IsOccupied(cell), entry.Key + " demolished");
                CollectionAssert.AreEqual(before, Stock(world), entry.Key + ": the refund is the whole cost");
            }
        }

        [Test]
        public void APlacedStation_IsWiredByTheWorld_AndBuildsGolems()
        {
            // The station case the late-wiring seam existed for: a station the player PAYS for
            // must build something, not stand there as a decorative box.
            SandboxWorld world = Compose();
            PlaceableEntry entry = world.Placeables.Single(p => p.Key == "GolemConstructionStationPrefab");
            Afford(world, entry.Prefab);
            world.Build.SetActivePrefab(entry.Prefab);
            var cell = new Vector2Int(-4, 0);
            world.Build.PlaceOrRemove(cell);

            var station = world.Build.Buildings.Single(b => b.Cell == cell).GetPart<GolemConstructionStation>();
            Assert.IsTrue(station.HasBuildRoster, "the template's roster was copied in");

            var spawned = new List<GolemEntity>();
            world.GolemSpawned += spawned.Add;
            ChassisDefinition scavenger = world.Definitions.Chassis["ClockworkScavenger"];
            foreach (RecipeIngredient c in scavenger.cost)
            {
                world.Buffers.Deposit(world.StockpileBufferId, c.itemType, c.quantity);
            }
            Assert.IsTrue(station.TryConstructGolem(scavenger, out GolemEntity golem));
            CollectionAssert.AreEqual(new[] { golem }, spawned);
            CollectionAssert.Contains(world.Golems, golem);
        }

        [Test]
        public void TheStarterStationBuildsEveryChassis()
        {
            SandboxWorld world = Compose();
            Assert.AreEqual(world.Definitions.Chassis.Count, world.StarterStation.ChassisRoster.Length);
            Assert.IsTrue(world.StarterStation.HasBuildRoster);
        }

        [Test]
        public void ABoilerAndPipesJoinTheSteamNetwork()
        {
            SandboxWorld world = Compose();
            PlaceableEntry boiler = world.Placeables.Single(p => p.Key == "BoilerPrefab");
            PlaceableEntry pipe = world.Placeables.Single(p => p.Key == "SteamPipePrefab");
            Afford(world, boiler.Prefab);
            Afford(world, pipe.Prefab, 3);

            world.Build.SetActivePrefab(boiler.Prefab);
            world.Build.PlaceOrRemove(new Vector2Int(0, 4));
            world.Build.SetActivePrefab(pipe.Prefab);
            world.Build.Click(new Vector2Int(1, 4), pointerOverUi: false);
            world.Build.Hover(new Vector2Int(3, 4));
            world.Build.Release();

            Assert.IsTrue(world.Steam.HasBoilerAt(new Vector2Int(0, 4)));
            for (int x = 1; x <= 3; x++)
            {
                Assert.IsTrue(world.Steam.HasPipe(new Vector2Int(x, 4)), $"pipe at x={x}");
            }
        }

        [Test]
        public void ADraggedBeltRun_PointsAlongItself()
        {
            SandboxWorld world = Compose();
            PlaceableEntry belt = world.Placeables.Single(p => p.Key == "BeltPrefab");
            Afford(world, belt.Prefab, 4);
            world.Build.SetActivePrefab(belt.Prefab);

            // The player's gesture: press (lays the anchor), move, release.
            world.Build.Click(new Vector2Int(0, -2), pointerOverUi: false);
            world.Build.Hover(new Vector2Int(3, -2));
            world.Build.Release();

            IEnumerable<PlaceableBuilding> run = world.Build.Buildings.Where(b => b.GetPart<PlaceableBelt>() != null);
            Assert.AreEqual(4, run.Count());
            Assert.That(run.Where(b => b.Cell.x < 3).All(b => b.GetPart<PlaceableBelt>().Facing == Facing.East));
        }

        [Test]
        public void BuildBoundsGrowWithTheFloor()
        {
            SandboxWorld world = Compose();
            var beyond = new Vector2Int(0, world.Bounds.NorthExtent + 1);
            Assert.IsFalse(world.Build.IsCellBuildable(beyond));

            world.Buffers.Deposit(world.StockpileBufferId, ItemType.Scrap, 1000);
            world.Buffers.Deposit(world.StockpileBufferId, ItemType.IronPlate, 1000);
            Assert.IsTrue(world.FloorExpansion.TryPurchaseExpansion(), world.FloorExpansion.LastStatusMessage);

            Assert.IsTrue(world.Build.IsCellBuildable(beyond), "the new rows are buildable as soon as they are bought");
        }

        [Test]
        public void TheWorldTicksTheCartsTheBenchAndTheSteam()
        {
            SandboxWorld world = Compose();
            Assert.IsNotNull(world.Supply);
            Assert.IsNotNull(world.StarterBench);
            GolemFactory.Supply.SupplyCart scrap = world.Supply.Carts.Single();
            Assert.IsTrue(world.Nodes.TryExtract(scrap.Node.NodeId, out _));
            world.Clock.Play();
            world.Advance(1f);
            Assert.That(world.Clock.CurrentTick, Is.GreaterThan(0));
            Assert.AreEqual(scrap.Capacity, scrap.Stock, "the Scrap cart trickled back to full");
        }

        [Test]
        public void TheWorkbenchIsGated_OfferingTheOpeningHandUntilCardsAreClaimed()
        {
            // Sandbox.unity's gateWorkbenchRoster: 1 -- the vault offers only cards claimed on
            // the Assembly Line. The opening hand is three verbs; the five chassis cards are
            // claimed from the line like any other, so the rack starts empty (a golem keeps the
            // chassis its station built it with -- the rack is for switching).
            SandboxWorld world = Compose();
            Assert.AreEqual(SandboxWorld.WorkbenchSockets, world.Workbench.SocketCount);
            Assert.IsTrue(world.Workbench.IsRosterGated);
            CollectionAssert.AreEquivalent(new[] { "ExtractScrap", "HaulScrap", "PushOutput" },
                world.Workbench.VaultAppendages.Select(a => a.name));
            Assert.AreEqual(0, world.Workbench.RackChassis.Count());
            Assert.AreEqual("AlwaysOnCore", world.Workbench.DefaultCore?.name, "no trigger to pick: every program runs Always On");
        }

        [Test]
        public void ClaimingAChassisCard_PutsItOnTheRack()
        {
            SandboxWorld world = Compose();
            DraftableCardDefinition scavenger = world.Definitions.Cards["Card_ClockworkScavenger"];

            world.AssemblyLine.GrantClaim("LocalPlayer", scavenger);

            CollectionAssert.AreEqual(new[] { "ClockworkScavenger" }, world.Workbench.RackChassis.Select(c => c.name));
        }

        [Test]
        public void TheAssemblyLineStartsLocked_AndTheLedgerOpensIt()
        {
            // §8.3: no card whose prerequisite the factory has never produced sits in a slot.
            SandboxWorld world = Compose();
            Assert.That(world.AssemblyLine.WaitingCards.Count, Is.GreaterThan(0), "cards wait on prerequisites");
            foreach (DraftableCardDefinition card in world.AssemblyLine.Offers)
            {
                StringAssert.DoesNotContain("Coking", card.DisplayName, "R1 Coking on offer before the factory has seen coal");
            }

            int waiting = world.AssemblyLine.WaitingCards.Count;
            world.Buffers.Deposit(world.StockpileBufferId, ItemType.Coal, 1);
            world.TechTree.Poll();

            Assert.That(world.AssemblyLine.WaitingCards.Count, Is.LessThan(waiting), "holding coal unlocked something");
        }

        [Test]
        public void TheClockTower_StandsOnItsSite_RopedOffUntilAZeppelin()
        {
            // G10, the user's call: the tower is the final project, so it has one site in the
            // town square and waits for the end game.
            SandboxWorld world = Compose();
            PlaceableBuilding tower = world.ClockTowerBuilding;
            Assert.IsNotNull(tower, "the tower stands from the start");
            Assert.AreEqual(TownSquare.TowerCentre, tower.Cell);
            CollectionAssert.DoesNotContain(world.Build.Buildings, tower, "the town's, not the factory's");

            foreach (Vector2Int cell in TownSquare.TowerCells())
            {
                Assert.IsTrue(world.Grid.IsOccupied(cell), $"{cell}: the footprint is taken");
                Assert.IsFalse(world.Build.HasRemovableBuilding(cell), $"{cell}: the wrecking bar cannot take it");
                Assert.IsTrue(world.Endpoints.TryGetEndpoint(cell, out var endpoint) && !endpoint.CanGive(ItemType.FrameSection),
                    $"{cell}: a footprint cell is an input, refusing while roped off");
            }

            world.Build.EnterDemolishMode();
            world.Build.PlaceOrRemove(TownSquare.TowerCentre);
            Assert.IsTrue(world.Grid.IsOccupied(TownSquare.TowerCentre), "a demolition click is refused");
            StringAssert.Contains("stays", world.Build.LastStatusMessage);

            ClockTowerReading closed = world.ClockTower.Site.BuildReading();
            Assert.IsFalse(closed.HasActiveStage, "nothing demanded, nothing starved, while roped off");
            StringAssert.Contains("Zeppelin", closed.ClosedReason);

            world.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
            Assert.IsTrue(world.ClockTower.Site.BuildReading().HasActiveStage, "the rope comes down: stage 1 is open");
            Assert.IsTrue(world.Endpoints.TryGetEndpoint(TownSquare.TowerOrigin, out var corner) && corner.CanGive(ItemType.FrameSection),
                "and any footprint cell takes Frame Sections");
        }

        [Test]
        public void AnOpenedTower_WaitsQuietly_UntilItsFirstDelivery()
        {
            // G10, seen in a playtest-kit frame: the instant the rope came down the HUD raised
            // "starved of FrameSection - progress frozen" over a site nobody had fed yet.
            SandboxWorld world = Compose();
            world.Clock.Play();
            world.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
            for (int frame = 0; frame < 300; frame++)
            {
                world.Advance(1f / 30f);
            }
            ClockTowerReading waiting = world.ClockTower.Site.BuildReading();
            Assert.IsTrue(waiting.HasActiveStage, "open, and showing what it needs");
            Assert.IsFalse(waiting.IsStarved, "but not alarmed before anyone could feed it");

            Assert.IsTrue(world.Endpoints.TryGetEndpoint(TownSquare.TowerCentre, out IItemEndpoint tower));
            Assert.IsTrue(tower.TryGive(new Belts.ItemStack { ItemType = ItemType.FrameSection }));
            for (int frame = 0; frame < 30 * 120; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.IsTrue(world.ClockTower.Site.BuildReading().IsStarved, "once started and left to run dry, it says so");
        }

        [Test]
        public void ATowerFedJustBeforeASave_LoadsWithItsMeters_AndNoAlarm()
        {
            // 2026-11-26: the meters weren't saved, so a part-built stage loaded starved and
            // raised its alarm until the next delivery landed, a working line or not.
            SandboxWorld world = Compose();
            world.Clock.Play();
            world.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
            Assert.IsTrue(world.Endpoints.TryGetEndpoint(TownSquare.TowerCentre, out IItemEndpoint tower));
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(tower.TryGive(new Belts.ItemStack { ItemType = ItemType.FrameSection }));
            }
            for (int frame = 0; frame < 60; frame++)
            {
                world.Advance(1f / 30f);
            }
            world.ClockTower.Site.RestoreProgress(0, 1000, false);
            int meter = world.ClockTower.Site.MeterUnits(ItemType.FrameSection);
            Assert.Greater(meter, 0, "precondition: fed");
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "golem-factory-meters-" + System.Guid.NewGuid() + ".json");
            try
            {
                world.SaveTo(path);
                SandboxWorld fresh = Compose();
                fresh.LoadFrom(path);
                fresh.Clock.Play();
                fresh.Advance(1f / 30f);

                Assert.AreEqual(meter, fresh.ClockTower.Site.MeterUnits(ItemType.FrameSection), "the meter came back");
                Assert.IsFalse(fresh.ClockTower.Site.BuildReading().IsStarved, "so no alarm right after the load");

                for (int frame = 0; frame < 30 * 600; frame++)
                {
                    fresh.Advance(1f / 30f);
                }
                Assert.IsTrue(fresh.ClockTower.Site.BuildReading().IsStarved, "left unfed, it still drains and says so");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void AfterALoad_TheHudsPackGlance_ShowsTheSavesGoodsAlone()
        {
            SandboxWorld world = Compose();
            world.Wallet.Pack.Deposit(ItemType.Glass, 7);
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "golem-factory-glance-" + System.Guid.NewGuid() + ".json");
            try
            {
                world.SaveTo(path);
                world.Wallet.Pack.TryWithdraw(ItemType.Glass, 7);
                world.Wallet.Pack.Deposit(ItemType.Gear, 3);
                world.LookInPack();
                Assert.AreEqual(ItemType.Gear, world.Glance.Goods[0], "precondition: the other pack was on show");

                world.LoadFrom(path);
                world.LookInPack();

                Assert.AreEqual(ItemType.Glass, world.Glance.Goods[0]);
                Assert.AreEqual(7, world.Glance.CountAt(0));
                Assert.IsNull(world.Glance.Goods[1], "the Gears were the other factory's");
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void TheClockTowersProgress_SurvivesASaveAndLoad()
        {
            // G10: the tower is a fixture now, never in the save's building list, so its
            // progress rides in the progress entry. Without that a load reset the endgame.
            SandboxWorld world = Compose();
            world.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
            world.ClockTower.Site.RestoreProgress(1, 4321, false);
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "golem-factory-tower-" + System.Guid.NewGuid() + ".json");
            try
            {
                world.SaveTo(path);

                SandboxWorld fresh = Compose();
                Assert.IsFalse(fresh.ClockTower.Site.IsOpen, "precondition: a new world's site is roped off");
                fresh.LoadFrom(path);

                Assert.AreEqual(1, fresh.ClockTower.Site.StageIndex, "the Foundation stays built");
                Assert.AreEqual(4321, fresh.ClockTower.Site.ProgressUnits, "and stage 2 keeps its progress");
                Assert.IsTrue(fresh.ClockTower.Site.IsOpen, "the Zeppelin in the ledger keeps the rope down");
                Assert.AreEqual("clock_tower_stage1", ClockTowerArt.SpriteFor(fresh.ClockTower.Site));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Test]
        public void TheAssemblyLineOpens_OnCardsThePlayerDoesNotOwn()
        {
            // The opening hand is owned from the start, so it is never offered.
            SandboxWorld world = Compose();
            var owned = world.AssemblyLine.GetClaimedCards("LocalPlayer");
            Assert.AreEqual(3, owned.Count, "precondition: the opening hand is owned");

            foreach (DraftableCardDefinition card in world.AssemblyLine.Offers)
            {
                CollectionAssert.DoesNotContain(owned, card, "an owned card is offered");
            }
        }

        [Test]
        public void TheBoardChargesTheStockpile()
        {
            SandboxWorld world = Compose();
            int held = world.Buffers.GetQuantity(world.StockpileBufferId, ItemType.Scrap);
            world.Buffers.Deposit(world.StockpileBufferId, ItemType.Scrap, 37);
            AssemblyLineRow wallet = world.AssemblyLineBoard.Rows()[0];
            // Unity's ScrapBuffer wallet was a stale M9 setting; claims pay from the stockpile,
            // which the player calls the pack. The header names it, never its buffer id.
            Assert.AreEqual("Pack: " + (held + 37) + " Scrap", wallet.Text);
            StringAssert.DoesNotContain(world.StockpileBufferId, wallet.Text);
        }

        [Test]
        public void AFreshlyBuiltGolem_BecomesTheWorkbenchsTarget()
        {
            // Unity's station retargeted the WorkbenchController on spawn; the session is the
            // target the world hands every station.
            SandboxWorld world = Compose();
            ChassisDefinition scavenger = world.Definitions.Chassis["ClockworkScavenger"];
            foreach (RecipeIngredient c in scavenger.cost)
            {
                world.Buffers.Deposit(world.StockpileBufferId, c.itemType, c.quantity);
            }

            Assert.IsTrue(world.StarterStation.TryConstructGolem(scavenger, out GolemEntity golem));

            Assert.AreSame(golem, world.Workbench.TargetGolem);
            Assert.AreEqual(scavenger, world.Workbench.DraftChassis, "the draft was re-read from the new golem");
        }
    }
}
