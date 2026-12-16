using System.Collections.Generic;
using System.IO;
using System.Linq;
using GolemFactory.AssemblyLine;
using GolemFactory.Buildings;
using GolemFactory.Data;
using GolemFactory.Economy;
using GolemFactory.Events;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.Tests.Data;
using GolemFactory.Tests.World;
using GolemFactory.Tutorial;
using GolemFactory.UI;
using GolemFactory.World;
using NUnit.Framework;
using Vector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Tests.Tutorial
{
    /// <summary>
    /// The step-by-step guide (G10, at the user's call). Walked end to end through a fresh
    /// Sandbox with the game's own verbs, so every step's "done" is a state the real game reaches.
    /// </summary>
    public class TutorialGuideTests
    {
        private static SandboxWorld Compose()
        {
            DefinitionSet definitions = AuthoredData.Load();
            return SandboxWorld.Compose(definitions, SandboxSetupTests.LoadReal(), PlaceableCatalogTests.LoadReal(definitions));
        }

        private static void Give(SandboxWorld world, string item, int quantity) =>
            world.Buffers.Deposit(world.StockpileBufferId, item, quantity);

        private static PlaceableBuilding Place(SandboxWorld world, string key, int x, int y)
        {
            world.Build.SetActivePrefab(world.Placeables.Single(p => p.Key == key).Prefab);
            world.Build.PlaceOrRemove(new Vector2Int(x, y));
            string status = world.Build.LastStatusMessage;
            world.Build.CancelPlacement();
            PlaceableBuilding placed = world.Build.Buildings.SingleOrDefault(b => !b.IsRemoved && b.Cell == new Vector2Int(x, y));
            Assert.IsNotNull(placed, $"{key} placed at ({x}, {y}): {status}");
            return placed;
        }

        /// <summary>A full pack of the goods every build asks for: the pack holds 100 of each.</summary>
        private static void Restock(SandboxWorld world)
        {
            foreach (string good in new[] { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear, ItemType.Coke })
            {
                Give(world, good, 100);
            }
        }

        private static ICrate CrateAt(SandboxWorld world, Vector2Int cell) =>
            world.Build.Buildings.Single(b => !b.IsRemoved && b.Cell == cell).GetPart<ICrate>();

        private static string StepId(SandboxWorld world)
        {
            world.Tutorial.Update();
            return world.Tutorial.Current?.Id ?? "finished";
        }

        [Test]
        public void TheSandboxStartsTheGuide_OnItsFirstStep_PointingAtTheScrapCart()
        {
            SandboxWorld world = Compose();

            Assert.IsNotNull(world.Tutorial, "sandbox.json turns the guide on");
            Assert.IsTrue(world.Tutorial.IsShowing);
            Assert.AreEqual("scrap", StepId(world));
            Assert.AreEqual(Home(world, ItemType.Scrap), world.Tutorial.TargetCell);
            Assert.AreEqual("Scrap 0 of 20", world.Tutorial.Progress.ToString());
        }

        [Test]
        public void TheWholeGuide_FromAColdStartToTheLastChapter()
        {
            SandboxWorld world = Compose();
            DefinitionSet defs = world.Definitions;

            Give(world, ItemType.Scrap, 20);
            Assert.AreEqual("coal", StepId(world));

            Give(world, ItemType.Coal, 5);
            Assert.AreEqual("coke", StepId(world));

            Give(world, ItemType.Coke, 5);
            Assert.AreEqual("iron", StepId(world));

            Give(world, ItemType.IronPlate, 10);
            Assert.AreEqual("boiler", StepId(world));
            Assert.AreEqual("BoilerPrefab", world.Tutorial.Current.MenuKey, "the step lights the build menu's Boiler row");

            Give(world, ItemType.Scrap, 100);
            Give(world, ItemType.IronPlate, 10);
            PlaceableBuilding boiler = Place(world, "BoilerPrefab", world.Tutorial.BoilerSpot.x, world.Tutorial.BoilerSpot.y);
            Assert.AreEqual("fuel", StepId(world));
            Assert.AreEqual(boiler.Cell, world.Tutorial.TargetCell, "points at the boiler it means");

            Assert.IsTrue(world.Interactor.TryRefuelBoiler(boiler.GetPart<PlaceableBoiler>()), "precondition: fuelled");
            Assert.AreEqual("golem", StepId(world));

            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["ClockworkScavenger"], out GolemEntity golem));
            Assert.AreEqual("program", StepId(world));

            golem.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            golem.Program.TryAddAppendage(defs.Appendages["ExtractScrap"]);
            golem.Program.TryAddAppendage(defs.Appendages["PushOutput"]);
            Assert.AreEqual("depot", StepId(world));

            Place(world, "DepotPrefab", -8, -14);
            Assert.AreEqual("work", StepId(world));

            // Scrap stall behind, depot in front, boiler beside: the marked layout.
            golem.SetPlacement(world.Tutorial.GolemSpot, Facing.North);
            world.Clock.Play();
            for (int frame = 0; frame < 600 && StepId(world) == "work"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("collect", StepId(world), "a finished cycle: the crate has Scrap in it");
            Assert.AreEqual(world.Tutorial.DepotSpot, world.Tutorial.TargetCell, "the arrow points at the crate");

            // E at the crate: what fits goes into the pack.
            ICrate firstCrate = CrateAt(world, world.Tutorial.DepotSpot);
            Assert.Greater(firstCrate.Buffer.GetQuantity(ItemType.Scrap), 0, "precondition: the golem pushed into the crate");
            Assert.IsTrue(world.Interactor.TryCollect(firstCrate), world.Interactor.LastStatusMessage);
            Assert.AreEqual("gears", StepId(world), "collecting ends chapter 1");

            // --- Chapter 2: the Brass Presser ---------------------------------------------------
            Give(world, ItemType.Gear, 10);
            Assert.AreEqual("claim", StepId(world));

            // Claim through the real board: other cards first if Scrap Reclamation is not yet
            // offered, exactly as the step tells the player to.
            Give(world, ItemType.Scrap, 400);
            Give(world, ItemType.IronPlate, 100);
            Give(world, ItemType.Gear, 20);
            Give(world, ItemType.Coal, 40);
            Give(world, ItemType.Coke, 100);
            var claimed = new System.Collections.Generic.List<string>();
            for (int attempt = 0; attempt < 30 && StepId(world) == "claim"; attempt++)
            {
                var offered = world.AssemblyLine.Offers.FirstOrDefault(c => c.appendage?.name == "AssembleScrapReclamation");
                claimed.Add(offered?.name);
                Assert.IsTrue(world.AssemblyLineBoard.Claim(offered), world.AssemblyLineBoard.Status + " after " + string.Join(", ", claimed)
                    + " | waiting: " + string.Join(", ", world.AssemblyLine.WaitingCards.Select(c => c.name)));
            }
            Assert.AreEqual(1, claimed.Count, "Scrap Reclamation is on show without claiming anything else: " + string.Join(", ", claimed));
            Assert.AreEqual("presser", StepId(world));

            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity presser));
            Assert.AreEqual("pipe", StepId(world));
            Assert.AreEqual("SteamPipePrefab", world.Tutorial.Current.MenuKey);
            CollectionAssert.AreEqual(world.Tutorial.PipeSpots, world.Tutorial.Current.Spots, "both pipe tiles marked");

            foreach (Vector2Int pipe in world.Tutorial.PipeSpots)
            {
                Place(world, "SteamPipePrefab", pipe.x, pipe.y);
            }
            Assert.AreEqual("depot2", StepId(world));

            Place(world, "DepotPrefab", world.Tutorial.PresserDepotSpot.x, world.Tutorial.PresserDepotSpot.y);
            Assert.AreEqual("program-presser", StepId(world));

            presser.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            Assert.IsTrue(presser.Program.TryAddAppendage(defs.Appendages["HaulScrap"]));
            Assert.IsTrue(presser.Program.TryAddAppendage(defs.Appendages["AssembleScrapReclamation"]));
            Assert.IsTrue(presser.Program.TryAddAppendage(defs.Appendages["PushOutput"]));
            Assert.AreEqual("work-presser", StepId(world));

            // Depot 1 behind (Scrap from the stockpile), depot 2 in front, a pipe beside.
            presser.SetPlacement(world.Tutorial.PresserSpot, Facing.North);
            for (int frame = 0; frame < 1200 && StepId(world) == "work-presser"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("coking-card", StepId(world),
                $"the Presser's first cycle ends chapter 2 (presser {presser.Program.State}, {presser.StallReason} {presser.StallResourceId})");

            // --- Chapter 3: the Coke line -------------------------------------------------------
            var coking = world.AssemblyLine.Offers.FirstOrDefault(c => c.appendage?.name == "AssembleCoking");
            Assert.AreEqual("AssembleCoking", coking?.appendage?.name, "Coking is offered");
            Assert.IsTrue(world.AssemblyLineBoard.Claim(coking), world.AssemblyLineBoard.Status);
            Assert.AreEqual("presser2", StepId(world));

            Give(world, ItemType.Scrap, 200);
            Give(world, ItemType.IronPlate, 60);
            Give(world, ItemType.Gear, 20);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity coker));
            Assert.AreEqual("boiler2", StepId(world));

            Place(world, "BoilerPrefab", world.Tutorial.Boiler2Spot.x, world.Tutorial.Boiler2Spot.y);
            Assert.AreEqual("pipes2", StepId(world));
            CollectionAssert.AreEqual(world.Tutorial.Pipe2Spots, world.Tutorial.Current.Spots);

            foreach (Vector2Int pipe in world.Tutorial.Pipe2Spots)
            {
                Place(world, "SteamPipePrefab", pipe.x, pipe.y);
            }
            Assert.AreEqual("coal-order", StepId(world));

            // The Coal cart's first Rate rung (supply-design §6). This test gave its chapter 1 Coal
            // rather than buying the cart, so the cart comes now; the rung is what finishes the step.
            Vector2Int coalSpot = Home(world, ItemType.Coal);
            Assert.IsTrue(world.GrantCart(coalSpot, ItemType.Coal).Done);
            Assert.AreEqual("coal-order", StepId(world), "a cart alone doesn't do it");
            Assert.IsTrue(world.GrantRateRung(coalSpot).Done);
            Assert.AreEqual("program-coker", StepId(world), "the rung did");

            coker.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            Assert.IsTrue(coker.Program.TryAddAppendage(defs.Appendages["ExtractScrap"]));
            Assert.IsTrue(coker.Program.TryAddAppendage(defs.Appendages["AssembleCoking"]));
            Assert.IsTrue(coker.Program.TryAddAppendage(defs.Appendages["PushOutput"]));
            Assert.AreEqual("work-coker", StepId(world));

            // Coal cart behind, the new boiler in front -- and steam from the FIRST boiler, along
            // the pipes, because the new one starts with no Coke at all.
            PlaceableBoiler boiler2 = world.Build.Buildings.Single(b => !b.IsRemoved && b.Cell == world.Tutorial.Boiler2Spot).GetPart<PlaceableBoiler>();
            Assert.AreEqual(0, boiler2.Boiler.CokeStock, "precondition: the new boiler starts empty");
            coker.SetPlacement(world.Tutorial.CokerSpot, Facing.North);
            for (int frame = 0; frame < 1200 && StepId(world) == "work-coker"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("patent", StepId(world),
                $"the coking Presser's first cycle ends chapter 3 (coker {coker.Program.State}, {coker.StallReason} {coker.StallResourceId})");
            Assert.Greater(boiler2.Boiler.CokeStock, 0, "its Coke went into the new boiler's firebox");

            // --- Chapter 4: a patent, R, and a stall on purpose ------------------------------------
            Assert.IsTrue(world.Patents.TryPatent(new GolemFactory.Blueprints.Blueprint(
                "BP-001", "LocalPlayer", golem.Program.chassis, golem.Program.logicCore, golem.Program.appendages.ToList())));
            Assert.AreEqual("scav2", StepId(world));

            // Built from the patent at the station, it arrives programmed: "stamp" (the bare
            // golem's fallback) passes in the same breath.
            Give(world, ItemType.Scrap, 100);
            Assert.IsTrue(world.StarterStation.TryConstructFromBlueprint(world.Patents.Blueprints["BP-001"], out GolemEntity scav2));
            Assert.AreEqual("depot3", StepId(world));

            Place(world, "DepotPrefab", world.Tutorial.Depot3Spot.x, world.Tutorial.Depot3Spot.y);
            Assert.AreEqual("turn", StepId(world));
            Assert.AreEqual(Facing.East, world.Tutorial.Current.SpotFacing, "the marker shows east");

            scav2.SetPlacement(world.Tutorial.Scav2Spot, Facing.East);
            for (int frame = 0; frame < 900 && StepId(world) == "turn"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("stall", StepId(world), $"facing the depot, it works ({scav2.StallReason} {scav2.StallResourceId})");

            scav2.SetPlacement(world.Tutorial.Scav2Spot, Facing.North);
            for (int frame = 0; frame < 300 && StepId(world) == "stall"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual(Events.StallReason.NoSourceAtTile, scav2.StallReason, "the street behind it: 'nothing behind me'");
            Assert.AreEqual("unstall", StepId(world), $"facing away, it stalls ({scav2.Program.State} {scav2.StallReason} {scav2.StallResourceId} step {scav2.Program.CurrentStepIndex} cell {scav2.Cell} facing {scav2.Facing})");

            scav2.SetPlacement(world.Tutorial.Scav2Spot, Facing.East);
            for (int frame = 0; frame < 900 && StepId(world) == "unstall"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("r4-card", StepId(world), "turned back, it resumes");

            // --- Chapter 5: metal, and its Slag ---------------------------------------------------
            Give(world, ItemType.Scrap, 400);
            Give(world, ItemType.IronPlate, 200);
            Give(world, ItemType.Gear, 60);
            Give(world, ItemType.Coke, 120);
            var r4 = world.AssemblyLine.Offers.FirstOrDefault(c => c.appendage?.name == "AssembleIronSmelting");
            Assert.AreEqual("AssembleIronSmelting", r4?.appendage?.name, "Iron Smelting is offered");
            Assert.IsTrue(world.AssemblyLineBoard.Claim(r4), world.AssemblyLineBoard.Status);
            Assert.AreEqual("hauler", StepId(world));

            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["AetherHauler"], out GolemEntity smelter));
            Assert.AreEqual("smelt-depots", StepId(world));
            Give(world, ItemType.Scrap, 100);
            Give(world, ItemType.IronPlate, 100);
            Place(world, "DepotPrefab", world.Tutorial.SmeltInSpot.x, world.Tutorial.SmeltInSpot.y);
            Place(world, "DepotPrefab", world.Tutorial.SmeltOutSpot.x, world.Tutorial.SmeltOutSpot.y);
            Assert.AreEqual("pipes3", StepId(world));
            foreach (Vector2Int pipe in world.Tutorial.Pipe3Spots)
            {
                Place(world, "SteamPipePrefab", pipe.x, pipe.y);
            }
            Assert.AreEqual("program-smelter", StepId(world));

            // Two Hauls of the one card, set to two goods with the picker.
            smelter.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            smelter.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            smelter.Program.SetQuantityAt(0, 2);
            smelter.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            smelter.Program.SetItemTypeAt(1, ItemType.Coke);
            Assert.IsTrue(smelter.Program.TryAddAppendage(defs.Appendages["AssembleIronSmelting"]));
            Assert.IsTrue(smelter.Program.TryAddAppendage(defs.Appendages["PushOutput"]));
            Assert.AreEqual("smelt-feed", StepId(world));
            Assert.IsTrue(world.Tutorial.Current.Crate, "done on the crate screen");
            Assert.AreEqual(world.Tutorial.SmeltInSpot, world.Tutorial.TargetCell);

            // Its Scrap and Coke by hand, into the crate behind it: a golem reaches only its crates.
            Give(world, ItemType.Scrap, 100);
            Give(world, ItemType.Coke, 100);
            Assert.AreEqual(40, CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.SmeltInSpot), ItemType.Scrap, 40).Moved);
            Assert.AreEqual("smelt-feed", StepId(world), "Scrap alone is not enough");
            Assert.AreEqual(20, CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.SmeltInSpot), ItemType.Coke, 20).Moved);
            Assert.AreEqual("work-smelter", StepId(world));
            smelter.SetPlacement(world.Tutorial.SmelterSpot, Facing.North);
            for (int frame = 0; frame < 900 && StepId(world) == "work-smelter"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("slag-heap", StepId(world), $"the smelter cycles ({smelter.StallReason} {smelter.StallResourceId})");
            Assert.Greater(CrateAt(world, world.Tutorial.SmeltOutSpot).Buffer.GetQuantity(ItemType.Slag), 0, "and makes Slag, into the crate in front");

            Give(world, ItemType.Scrap, 100);
            Give(world, ItemType.IronPlate, 100);
            Give(world, ItemType.Gear, 100);

            Place(world, "SlagHeapPrefab", world.Tutorial.SlagHeapSpot.x, world.Tutorial.SlagHeapSpot.y);
            Assert.AreEqual("carrier", StepId(world));
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity carrier));
            Assert.AreEqual("program-carrier", StepId(world));

            carrier.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            carrier.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            carrier.Program.SetItemTypeAt(0, ItemType.Slag);
            carrier.Program.SetQuantityAt(0, 4);
            carrier.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            carrier.Program.SetItemTypeAt(1, ItemType.Coke);
            carrier.Program.TryAddAppendage(defs.Appendages["PushOutput"]);
            Assert.AreEqual("carrier-feed", StepId(world));
            Assert.IsTrue(world.Tutorial.Current.Crate, "done on the crate screen");

            Give(world, ItemType.Slag, 8);
            Give(world, ItemType.Coke, 4);
            CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.SmeltOutSpot), ItemType.Coke, 4);
            Assert.AreEqual("work-carrier", StepId(world), "Coke in the output crate");
            CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.SmeltOutSpot), ItemType.Slag, 8);
            carrier.SetPlacement(world.Tutorial.CarrierSpot, Facing.North);
            for (int frame = 0; frame < 1200 && StepId(world) == "work-carrier"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("contract", StepId(world), $"the heap burns Slag ({carrier.StallReason} {carrier.StallResourceId})");

            // The City Office has opened with the first smelter (contracts-design §6): taking its
            // contract is the step, not finishing it.
            Assert.AreEqual(TownSquare.OfficeCell, world.Tutorial.TargetCell);
            Assert.AreEqual(GolemFactory.Contracts.ContractState.Posted, world.Contracts.State, "a contract is up");
            world.Advance(1f / 30f);
            Assert.AreEqual("contract", StepId(world), "posted is not taken");
            Assert.IsTrue(world.Contracts.Accept());
            world.Advance(1f / 30f);
            Assert.AreEqual("copper", StepId(world), "taken");

            // --- Chapter 6: belts, and a label ------------------------------------------------------
            // Add a Copper Ore cart on its marked spot, wait for its trickle, take one by hand.
            Vector2Int copperSpot = Home(world, ItemType.CopperOre);
            Assert.AreEqual(copperSpot, world.Tutorial.Current.Spot, "the step marks the spot");
            Assert.IsTrue(world.GrantCart(copperSpot, ItemType.CopperOre).Done);
            Assert.IsNull(world.Tutorial.Current.Spot, "a cart stands: nothing left to mark");
            world.Interactor.Position = new Compat.Vector3(copperSpot.x, copperSpot.y + 1f, 0f);
            for (int frame = 0; frame < 600 && world.Supply.SpotAt(copperSpot).Cart.Stock == 0; frame++)
            {
                world.Advance(1f / 30f);
            }
            world.Interactor.Poll();
            Assert.IsTrue(world.Interactor.Interact(), "harvested one: " + world.Interactor.LastStatusMessage);
            Assert.AreEqual("belts", StepId(world));

            // A dragged run: build mode's own drag, which points the run along itself.
            Restock(world);
            world.Build.SetActivePrefab(world.Placeables.Single(p => p.Key == "BeltPrefab").Prefab);
            Vector2Int[] belts = world.Tutorial.BeltSpots;
            world.Build.Click(belts[0], false);       // press on the first tile...
            foreach (Vector2Int cell in belts.Skip(1))
            {
                world.Build.Hover(cell);              // ...drag along the run...
            }
            world.Build.Release();                    // ...and let go
            world.Build.CancelPlacement();
            Assert.AreEqual("pipes4", StepId(world), "a north run on the marked tiles");

            foreach (Vector2Int pipe in world.Tutorial.Pipe4Spots)
            {
                Place(world, "SteamPipePrefab", pipe.x, pipe.y);
            }
            Assert.AreEqual("scav3", StepId(world));

            Restock(world);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["ClockworkScavenger"], out GolemEntity extractor));
            extractor.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            extractor.Program.TryAddAppendage(defs.Appendages["ExtractScrap"]);
            extractor.Program.TryAddAppendage(defs.Appendages["PushOutput"]);
            Assert.AreEqual("work-extractor", StepId(world));

            extractor.SetPlacement(world.Tutorial.ExtractorSpot, Facing.North);
            for (int frame = 0; frame < 900 && StepId(world) == "work-extractor"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("copper-depot", StepId(world), $"ore rides the belt ({extractor.StallReason} {extractor.StallResourceId})");

            Place(world, "DepotPrefab", world.Tutorial.CopperDepotSpot.x, world.Tutorial.CopperDepotSpot.y);
            PlaceableDepot copperDepot = world.Build.Buildings.Single(b => !b.IsRemoved && b.Cell == world.Tutorial.CopperDepotSpot).GetPart<PlaceableDepot>();
            copperDepot.SetLabels(ItemType.CopperOre); // what the crate screen's label picker calls
            Assert.AreEqual("unloader", StepId(world), "labelled Copper Ore");

            Restock(world);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["ClockworkScavenger"], out GolemEntity unloader));
            unloader.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            unloader.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            unloader.Program.SetItemTypeAt(0, ItemType.CopperOre);
            unloader.Program.TryAddAppendage(defs.Appendages["PushOutput"]);
            Assert.AreEqual("work-unloader", StepId(world));

            unloader.SetPlacement(world.Tutorial.UnloaderSpot, Facing.North);
            for (int frame = 0; frame < 900 && StepId(world) == "work-unloader"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("expand", StepId(world), $"the unloader empties the belt into the labelled depot ({unloader.StallReason} {unloader.StallResourceId})");

            // --- Chapter 7: room to grow, and keeping it -------------------------------------------
            Give(world, ItemType.Scrap, 200);
            Give(world, ItemType.IronPlate, 100);
            Assert.IsTrue(world.AssemblyLineBoard.ExtendFloor(), world.AssemblyLineBoard.Status);
            Assert.AreEqual("pack", StepId(world), "no bay step: the golem cap is fixed");
            Restock(world);
            Give(world, ItemType.IronPlate, 60);
            Give(world, ItemType.Gear, 30);
            Assert.IsTrue(world.AssemblyLineBoard.UpgradePack(), world.AssemblyLineBoard.Status);
            Assert.AreEqual("ledger", StepId(world));
            world.LedgerReadout.Select("r1.coking");
            Assert.AreEqual("save", StepId(world));

            string savePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "golem-factory-guide-" + System.Guid.NewGuid() + ".json");
            try
            {
                world.SaveTo(savePath);
                Assert.AreEqual("load", StepId(world));
                world.LoadFrom(savePath);
                Assert.AreEqual("scrap-rate", StepId(world), "the load lands past the Save step, and completes Load");
            }
            finally
            {
                System.IO.File.Delete(savePath);
            }

            // --- Chapter 8: the Scrap cart's Rate rung, then goal steps ------------------------------
            Assert.AreEqual("scrap-rate", StepId(world));
            Assert.IsTrue(world.GrantRateRung(Home(world, ItemType.Scrap)).Done);
            world.Advance(1f / 30f);
            Assert.AreEqual("fed-coker", StepId(world), "the rung does it");

            // A smelter golems feed (from playtest, 2026-11-22). By default chapter 4's depot,
            // between the Scrap and Coal carts, is the crate: its Scavenger already fills it, and
            // the column runs south off it, across the street.
            Assert.AreEqual(world.Tutorial.Depot3Spot, world.Tutorial.FeedCrateSpot, "chapter 4's depot");
            Assert.AreEqual(world.Tutorial.Scav2Spot, world.Tutorial.FeedScavSpot, "and its Scavenger's tile");
            Assert.AreEqual(Home(world, ItemType.Scrap), world.Tutorial.FeedScrapCartSpot);
            Assert.AreEqual(Facing.South, world.Tutorial.FeedFacing, "north of the crate is chapter 3's pipe");
            Restock(world);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity coker2));
            Assert.AreEqual("fed-coker", StepId(world), "built, not yet programmed");
            Program(world, coker2, "ExtractScrap", "AssembleCoking", "PushOutput");
            Assert.AreEqual("fed-pipes", StepId(world));

            Assert.Greater(world.Tutorial.FeedPipeSpots.Length, 0, "steam doesn't reach the street's far side yet");
            foreach (Vector2Int pipe in world.Tutorial.FeedPipeSpots)
            {
                Place(world, "SteamPipePrefab", pipe.x, pipe.y);
            }
            Assert.AreEqual("fed-coke", StepId(world));
            // Nine golems: the first boiler needs Coke as well as the coal line's.
            foreach (PlaceableBuilding fedBoiler in world.Build.Buildings.Where(b => !b.IsRemoved && b.GetPart<PlaceableBoiler>() != null).ToList())
            {
                world.Interactor.TryRefuelBoiler(fedBoiler.GetPart<PlaceableBoiler>());
            }

            Assert.AreEqual(world.Tutorial.FeedCokerSpot, world.Tutorial.Current.Spot);
            Assert.AreEqual(world.Tutorial.FeedCokerFacing, world.Tutorial.Current.SpotFacing);
            coker2.SetPlacement(world.Tutorial.FeedCokerSpot, world.Tutorial.FeedCokerFacing);
            for (int frame = 0; frame < 1800 && StepId(world) == "fed-coke"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("fed-smelter", StepId(world), $"Coke in the crate, and its Scrap already comes ({coker2.StallReason} {coker2.StallResourceId})");

            Place(world, "DepotPrefab", world.Tutorial.FeedOutSpot.x, world.Tutorial.FeedOutSpot.y);
            smelter.SetPlacement(world.Tutorial.FeedSmelterSpot, world.Tutorial.FeedFacing);
            for (int frame = 0; frame < 1800 && StepId(world) == "fed-smelter"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("fed-slag", StepId(world), $"the smelter runs on what the golems bring ({smelter.StallReason} {smelter.StallResourceId})");

            Restock(world);
            Place(world, "SlagHeapPrefab", world.Tutorial.FeedHeapSpot.x, world.Tutorial.FeedHeapSpot.y);
            carrier.SetPlacement(world.Tutorial.FeedCarrierSpot, world.Tutorial.FeedFacing);
            CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.FeedOutSpot), ItemType.Coke, 4);
            for (int frame = 0; frame < 3600 && StepId(world) == "fed-slag"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("copper-ingot", StepId(world), $"the new heap burns Slag ({carrier.StallReason} {carrier.StallResourceId})");

            // Each asks for a card -- which the line must be showing -- then a good. Made here by
            // depositing it: the lines that make them are chapters 2-6's shapes again.
            (string step, string card, string good)[] goals =
            {
                ("copper-ingot", "AssembleCopperSmelting", ItemType.CopperIngot),
                ("zinc-ingot", "AssembleZincSmelting", ItemType.ZincIngot),
                ("brass", "AssembleBrassAlloying", ItemType.Brass),
                ("casing", "AssembleCasingPress", ItemType.Casing),
                ("glass", "AssembleGlassmaking", ItemType.Glass),
                ("lens", "AssembleLensGrinding", ItemType.Lens),
                ("mainspring", "AssembleMainspringWinding", ItemType.Mainspring),
                ("aether-cell", "AssembleAetherContainment", ItemType.AetherCell),
            };
            Give(world, ItemType.ZincOre, 8);   // bought at the Zinc stall
            Give(world, ItemType.Aether, 4);    // and the Aether stall
            foreach ((string step, string card, string good) in goals)
            {
                world.Advance(1f / 30f);
                if (step == "glass")
                {
                    // crates-design §10: two Post crates, anywhere. Placed on the kit's tiles here,
                    // which the layout keeps clear of every chapter's own.
                    Assert.AreEqual("post", StepId(world), "the Post follows the Casing it costs");
                    Assert.AreEqual(2, world.Tutorial.PostSpots.Length);
                    foreach (Vector2Int cell in world.Tutorial.PostSpots)
                    {
                        Give(world, ItemType.Brass, 10);
                        Give(world, ItemType.Casing, 5);
                        Give(world, ItemType.IronPlate, 40);
                        Place(world, "PneumaticPostPrefab", cell.x, cell.y);
                        world.Advance(1f / 30f);
                    }
                }
                Assert.AreEqual(step, StepId(world));
                var line = world.AssemblyLine;
                var offered = line.Offers.FirstOrDefault(c => c.appendage?.name == card);
                Assert.IsNotNull(offered, $"{step}: {card} is offered");
                Give(world, ItemType.Scrap, 100);
                Give(world, ItemType.IronPlate, 100);
                Give(world, ItemType.Gear, 50);
                foreach (var cost in AssemblyLineState.PriceOf(offered))
                {
                    Give(world, cost.itemType, cost.quantity);
                }
                Assert.IsTrue(world.AssemblyLineBoard.Claim(offered), $"{step}: claimed {card}");
                Give(world, good, 10);
                for (int frame = 0; frame < 60; frame++) // the tech tree polls the stockpile, not every frame
                {
                    world.Advance(1f / 30f);
                }
            }
            Assert.AreEqual("zeppelin-card", StepId(world), "every good the Zeppelin costs has been made");

            // --- Chapter 9: the Zeppelin --------------------------------------------------------------
            var zline = world.AssemblyLine;
            var zcard = zline.Offers.FirstOrDefault(c => c.chassis?.name == "ZeppelinFreightLoader");
            Assert.IsNotNull(zcard, "the Zeppelin's card is offered");
            foreach (var cost in AssemblyLineState.PriceOf(zcard))
            {
                Give(world, cost.itemType, cost.quantity);
            }
            Assert.IsTrue(world.AssemblyLineBoard.Claim(zcard));
            Assert.AreEqual("freight-card", StepId(world));

            // The Workbench offers only owned cards from its roster: Freight Launch must be both,
            // or the Zeppelin can never be programmed by hand (it once was neither).
            Assert.IsFalse(world.Workbench.VaultAppendages.Any(a => a.name == "FreightLaunch"), "precondition: not owned yet");
            var launch = zline.Offers.FirstOrDefault(c => c.appendage?.name == "FreightLaunch");
            Assert.IsNotNull(launch, "Freight Launch is offered");
            Assert.IsTrue(world.AssemblyLineBoard.Claim(launch), world.AssemblyLineBoard.Status);
            Assert.IsTrue(world.Workbench.VaultAppendages.Any(a => a.name == "FreightLaunch"), "claimed, the vault offers it");
            Assert.AreEqual("zeppelin", StepId(world));

            Give(world, ItemType.Mainspring, 6);
            Give(world, ItemType.Lens, 8);
            Give(world, ItemType.AetherCell, 3);
            Give(world, ItemType.Casing, 40);
            Give(world, ItemType.Brass, 60);
            Give(world, ItemType.IronPlate, 150); // chapter 7's pack rung holds it
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["ZeppelinFreightLoader"], out GolemEntity zeppelin));
            Assert.AreEqual("mast", StepId(world));

            Give(world, ItemType.IronPlate, 120);
            Place(world, "FreightMastPrefab", world.Tutorial.MastSpot.x, world.Tutorial.MastSpot.y);
            Assert.AreEqual("zeppelin-pipe", StepId(world));
            Give(world, ItemType.IronPlate, 10);
            Place(world, "SteamPipePrefab", world.Tutorial.ZeppelinPipeSpot.x, world.Tutorial.ZeppelinPipeSpot.y);
            Assert.AreEqual("program-zeppelin", StepId(world));

            zeppelin.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            Assert.IsTrue(zeppelin.Program.TryAddAppendage(defs.Appendages["HaulScrap"]));
            zeppelin.Program.SetItemTypeAt(0, ItemType.CopperOre);
            Assert.IsTrue(zeppelin.Program.TryAddAppendage(defs.Appendages["FreightLaunch"]));
            Assert.AreEqual("launch", StepId(world));

            ICrate mast = CrateAt(world, world.Tutorial.MastSpot);
            zeppelin.SetPlacement(world.Tutorial.ZeppelinSpot, Facing.North);
            for (int frame = 0; frame < 1800 && StepId(world) == "launch"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("mast-collect", StepId(world), $"the Zeppelin flies ({zeppelin.StallReason} {zeppelin.StallResourceId})");
            Assert.AreEqual(world.Tutorial.MastSpot, world.Tutorial.TargetCell, "the arrow points at the mast");
            for (int frame = 0; frame < 300 && mast.Buffer.GetQuantity(ItemType.CopperOre) == 0; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.Greater(mast.Buffer.GetQuantity(ItemType.CopperOre), 0,
                "the ore it flew landed in the mast's own crate");
            Assert.AreEqual("mast-collect", StepId(world), "landing is not collecting");
            Assert.IsTrue(world.Interactor.TryCollect(mast), world.Interactor.LastStatusMessage);
            Assert.AreEqual("docks", StepId(world), "collected from the mast");

            // The Docks opened with the Zeppelin (region-design §3): walking onto them is the step.
            Assert.AreEqual(Docks.StartNorth, world.Bounds.DocksNorth, "open");
            Assert.AreEqual(Docks.GateCell, world.Tutorial.TargetCell, "the arrow points at the gate");
            world.Interactor.Position = new Compat.Vector3(Docks.West + 3, Docks.Bottom + 3, 0f);
            world.Advance(1f / 30f);
            Assert.AreEqual("tower-visit", StepId(world), "walked onto the Docks");
            world.Interactor.Position = new Compat.Vector3(0f, 0f, 0f);

            // --- Chapter 10: the Clock Tower -------------------------------------------------------
            Assert.IsTrue(world.ClockTower.Site.IsOpen, "the Zeppelin took the rope down");
            world.Interactor.Position = new Compat.Vector3(0f, TownSquare.Top - 1, 0f); // walked out to the square
            world.Advance(1f / 30f);
            Assert.AreEqual("frame-section", StepId(world));

            var fline = world.AssemblyLine;
            DraftableCardDefinition fcard = null;
            for (int frame = 0; frame < 60 && fcard == null; frame++)
            {
                world.Advance(1f / 30f);
                fcard = fline.Offers.FirstOrDefault(c => c.appendage?.name == "AssembleFrameSection");
            }
            Assert.IsNotNull(fcard, "the Frame Section card is offered");
            foreach (var cost in AssemblyLineState.PriceOf(fcard))
            {
                Give(world, cost.itemType, cost.quantity);
            }
            Assert.IsTrue(world.AssemblyLineBoard.Claim(fcard));
            Give(world, ItemType.FrameSection, 1);
            for (int frame = 0; frame < 60; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("tower-feed", StepId(world));

            // Six a minute, through the same input a golem's push uses, until the Foundation is laid.
            Assert.IsTrue(world.Endpoints.TryGetEndpoint(TownSquare.TowerOrigin, out IItemEndpoint tower));
            for (int second = 0; second < 900 && StepId(world) != "done"; second++)
            {
                if (second % 10 == 0)
                {
                    // Any source counts (docs/contracts-design.md §11): these come from nowhere
                    // but the test's hand, and still build the Foundation.
                    Assert.IsTrue(tower.TryGive(new Belts.ItemStack { ItemType = ItemType.FrameSection }), $"second {second}: the tower takes it");
                }
                for (int frame = 0; frame < 30; frame++)
                {
                    world.Advance(1f / 30f);
                }
            }
            Assert.AreEqual("done", StepId(world), "the Foundation is laid: " +
                GolemFactory.UI.TowerCard.For(world).Sentence);
            Assert.AreEqual("clock_tower_stage1", GolemFactory.ClockTower.ClockTowerArt.SpriteFor(world.ClockTower.Site));

            world.Tutorial.Finish();
            Assert.IsFalse(world.Tutorial.IsShowing);
        }

        [Test]
        public void StepsAlreadyDone_ArePassedStraightOver_AndTheGuideNeverGoesBack()
        {
            SandboxWorld world = Compose();
            Give(world, ItemType.Scrap, 20);
            Give(world, ItemType.Coal, 5);
            Give(world, ItemType.Coke, 5);

            Assert.AreEqual("iron", StepId(world), "three steps the stockpile already shows");

            world.Buffers.TryWithdraw(world.StockpileBufferId, ItemType.Coke, 5);
            Assert.AreEqual("iron", StepId(world), "spending the Coke does not undo the step");
        }

        [Test]
        public void WhileShortOfScrap_TheArrowPointsBackAtTheScrapStall()
        {
            SandboxWorld world = Compose();
            Give(world, ItemType.Scrap, 20);
            Give(world, ItemType.Coal, 5);
            Give(world, ItemType.Coke, 5);
            Give(world, ItemType.IronPlate, 10);
            Assert.AreEqual("boiler", StepId(world));
            world.Buffers.TryWithdraw(world.StockpileBufferId, ItemType.Scrap, 20);

            Assert.AreEqual(Home(world, ItemType.Scrap), world.Tutorial.TargetCell);
        }

        [Test]
        public void TheFirstGolemsLayout_IsMarkedBesideTheScrapCart()
        {
            SandboxWorld world = Compose();
            Vector2Int s = Home(world, ItemType.Scrap);

            // depot / golem + boiler / cart, the golem facing the depot.
            Assert.AreEqual(s + new Vector2Int(0, 1), world.Tutorial.GolemSpot);
            Assert.AreEqual(s + new Vector2Int(0, 2), world.Tutorial.DepotSpot);
            Assert.AreEqual(s + new Vector2Int(1, 1), world.Tutorial.BoilerSpot);

            TutorialStep boiler = world.Tutorial.Steps.Single(t => t.Id == "boiler");
            TutorialStep depot = world.Tutorial.Steps.Single(t => t.Id == "depot");
            TutorialStep work = world.Tutorial.Steps.Single(t => t.Id == "work");
            Assert.AreEqual(world.Tutorial.BoilerSpot, boiler.Spot);
            Assert.AreEqual(world.Tutorial.DepotSpot, depot.Spot);
            Assert.AreEqual(world.Tutorial.GolemSpot, work.Spot);
            Assert.AreEqual(Facing.North, work.SpotFacing, "facing the depot");
        }

        [Test]
        public void ABoilerOnTheMarkedTile_CompletesTheStep_ButOneFarAwayDoesNot()
        {
            SandboxWorld world = Compose();
            Give(world, ItemType.Scrap, 200);
            Give(world, ItemType.Coal, 5);
            Give(world, ItemType.Coke, 5);
            Give(world, ItemType.IronPlate, 40);
            Assert.AreEqual("boiler", StepId(world));
            Assert.AreEqual(world.Tutorial.BoilerSpot, world.Tutorial.TargetCell, "the arrow points at the marked tile");

            Place(world, "BoilerPrefab", 8, 8);
            Assert.AreEqual("boiler", StepId(world), "a boiler whose steam cannot reach the golem's tile");

            Place(world, "BoilerPrefab", world.Tutorial.BoilerSpot.x, world.Tutorial.BoilerSpot.y);
            Assert.AreEqual("fuel", StepId(world));
            Assert.AreEqual(world.Tutorial.BoilerSpot, world.Tutorial.TargetCell, "fuel the one beside the golem's tile");
        }

        [Test]
        public void ADepotOffTheMarkedTile_DoesNotCompleteTheStep()
        {
            SandboxWorld world = Compose();
            DefinitionSet defs = world.Definitions;
            Give(world, ItemType.Scrap, 300);
            Give(world, ItemType.Coal, 5);
            Give(world, ItemType.Coke, 30); // 20 go into the boiler; the Coke step still sees 10
            Give(world, ItemType.IronPlate, 20);
            PlaceableBuilding boiler = Place(world, "BoilerPrefab", world.Tutorial.BoilerSpot.x, world.Tutorial.BoilerSpot.y);
            world.Interactor.TryRefuelBoiler(boiler.GetPart<PlaceableBoiler>());
            world.StarterStation.TryConstructGolem(defs.Chassis["ClockworkScavenger"], out GolemEntity golem);
            golem.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            golem.Program.TryAddAppendage(defs.Appendages["ExtractScrap"]);
            golem.Program.TryAddAppendage(defs.Appendages["PushOutput"]);
            Assert.AreEqual("depot", StepId(world));

            Place(world, "DepotPrefab", 8, 8);
            Assert.AreEqual("depot", StepId(world));
            Place(world, "DepotPrefab", world.Tutorial.DepotSpot.x, world.Tutorial.DepotSpot.y);
            Assert.AreEqual("work", StepId(world));
            Assert.AreEqual(world.Tutorial.GolemSpot, world.Tutorial.Current.Spot);
        }

        private static void Program(SandboxWorld world, GolemEntity golem, params string[] cards)
        {
            golem.Program.logicCore = world.Definitions.LogicCores["AlwaysOnCore"];
            foreach (string card in cards)
            {
                Assert.IsTrue(golem.Program.TryAddAppendage(world.Definitions.Appendages[card]), card);
            }
        }

        private static void GoTo(SandboxWorld world, string stepId)
        {
            world.Tutorial.Restore(stepId, 0, false);
            Assert.AreEqual(stepId, world.Tutorial.Current?.Id, "precondition: on " + stepId);
        }

        [Test]
        public void ASavedStep_IsRestoredByItsId_NotItsIndex()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-factory-guide-" + System.Guid.NewGuid() + ".json");
            try
            {
                // A finished guide, saved with the index a SHORTER guide had for its end: every
                // chapter added since has inserted steps, and the bare index used to bring the
                // finished guide back mid-chapter.
                SandboxWorld world = Compose();
                world.Tutorial.Finish();
                world.SaveTo(path);
                File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(
                    File.ReadAllText(path), "\"tutorialStep\"\\s*:\\s*\\d+", "\"tutorialStep\": 18"));

                SandboxWorld fresh = Compose();
                fresh.LoadFrom(path);
                Assert.IsTrue(fresh.Tutorial.IsFinished, $"still finished, not on '{fresh.Tutorial.Current?.Id}'");

                // A step in the middle comes back by id the same way.
                world.Tutorial.Restore("coal-order", 0, false);
                world.SaveTo(path);
                File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(
                    File.ReadAllText(path), "\"tutorialStep\"\\s*:\\s*\\d+", "\"tutorialStep\": 3"));
                fresh = Compose();
                fresh.LoadFrom(path);
                Assert.AreEqual("coal-order", fresh.Tutorial.Current?.Id);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ASaveWithNoStepId_FallsBackToItsIndex()
        {
            SandboxWorld world = Compose();
            world.Tutorial.Restore(null, 2, false);
            Assert.AreEqual(2, world.Tutorial.Index, "a save from before ids were saved");
            world.Tutorial.Restore("a-step-this-build-dropped", 3, false);
            Assert.AreEqual(3, world.Tutorial.Index, "an id this build does not have");
        }

        [Test]
        public void TheCoalStep_MarksItsSpot_QuotesTheCartsPrice_AndPointsAtScrapWhileShort()
        {
            // docs/supply-design.md §6: chapter 1 buys a Coal cart on the marked spot.
            SandboxWorld world = Compose();
            Give(world, ItemType.Scrap, 20);
            Assert.AreEqual("coal", StepId(world));
            world.Supply.TryGetLadder(ItemType.Coal, out GolemFactory.Supply.CartLadder coal);
            int price = coal.AddPrice.Single(p => p.itemType == ItemType.Scrap).quantity;

            StringAssert.Contains($"add a Coal cart ({price} Scrap)", world.Tutorial.Current.Body, "the price is the data's");
            Assert.LessOrEqual(world.Tutorial.Current.Body.Length, 240);
            Assert.AreEqual(Home(world, ItemType.Coal), world.Tutorial.Current.Spot, "the spot is marked");
            Assert.AreEqual(Home(world, ItemType.Scrap), world.Tutorial.TargetCell, "short of its Scrap: the Scrap cart first");
            Assert.AreEqual("Add the Coal cart", world.Tutorial.Progress.ToString());

            Give(world, ItemType.Scrap, price);
            world.Tutorial.Update();
            Assert.AreEqual(Home(world, ItemType.Coal), world.Tutorial.TargetCell, "enough Scrap: the spot");

            world.TechTree.Poll(); // the Ledger has seen the Scrap, as it has a moment later in play
            GolemFactory.Supply.SupplyResult added = world.Supply.Add(world.Supply.SpotAt(Home(world, ItemType.Coal)), ItemType.Coal);
            Assert.IsTrue(added.Done, added.Message);
            world.Tutorial.Update();
            Assert.IsNull(world.Tutorial.Current.Spot, "a cart stands: nothing left to mark");
            Assert.AreEqual("Coal 0 of 5", world.Tutorial.Progress.ToString());
            Give(world, ItemType.Coal, 5);
            Assert.AreEqual("coke", StepId(world));
        }

        [Test]
        public void TheCoalStep_MarksTheNearestEmptySpot_WhenAnotherCartStandsOnItsOwn()
        {
            SandboxWorld world = Compose();
            Assert.IsTrue(world.GrantCart(Home(world, ItemType.Coal), ItemType.Scrap).Done, "a Scrap cart on the Coal spot");
            Give(world, ItemType.Scrap, 100);
            Assert.AreEqual("coal", StepId(world));

            Assert.AreEqual(new Vector2Int(0, -16), world.Tutorial.Current.Spot, "the nearest empty spot to x -4");
            Assert.AreEqual(new Vector2Int(0, -16), world.Tutorial.TargetCell);
        }

        [Test]
        public void TheCoalUpgradeStep_IsDoneByTheRateRung_AndQuotesItsPrice()
        {
            SandboxWorld world = Compose();
            GoTo(world, "coal-order");
            world.Supply.TryGetLadder(ItemType.Coal, out GolemFactory.Supply.CartLadder coal);
            string body = world.Tutorial.Current.Body;
            foreach (RecipeIngredient line in coal.RateCosts[0])
            {
                StringAssert.Contains($"{line.quantity} {ItemTiers.DisplayName(line.itemType)}", body);
            }
            StringAssert.Contains($"{coal.Rates[1]} Coal a minute, not {coal.Rates[0]}", body);
            Assert.LessOrEqual(body.Length, 240);

            Assert.IsTrue(world.GrantCart(Home(world, ItemType.Coal), ItemType.Coal).Done);
            Assert.AreEqual("coal-order", StepId(world), "a cart at rung 0 doesn't do it");
            Assert.AreEqual(Home(world, ItemType.Coal), world.Tutorial.TargetCell);
            Assert.IsTrue(world.GrantRateRung(Home(world, ItemType.Coal)).Done);
            Assert.AreEqual("program-coker", StepId(world));
        }

        [Test]
        public void TheScrapUpgradeStep_OpensChapterEight_IsDoneByTheRateRung_AndQuotesItsPrice()
        {
            SandboxWorld world = Compose();
            GoTo(world, "scrap-rate");
            Assert.AreEqual(8, world.Tutorial.ChapterOf(world.Tutorial.Index));
            world.Supply.TryGetLadder(ItemType.Scrap, out GolemFactory.Supply.CartLadder scrap);
            string body = world.Tutorial.Current.Body;
            foreach (RecipeIngredient line in scrap.RateCosts[0])
            {
                StringAssert.Contains($"{line.quantity} {ItemTiers.DisplayName(line.itemType)}", body);
            }
            StringAssert.Contains($"{scrap.Rates[1]} Scrap a minute, not {scrap.Rates[0]}", body);
            Assert.LessOrEqual(body.Length, 240);

            Assert.AreEqual(Home(world, ItemType.Scrap), world.Tutorial.TargetCell, "the starting Scrap cart");
            Assert.IsTrue(world.GrantRateRung(Home(world, ItemType.Scrap)).Done);
            Assert.AreEqual("fed-coker", StepId(world), "then a smelter golems feed");
        }

        [Test]
        public void ClaimCoking_PointsAtTheCoalCart_WhileShortOfItsCoal()
        {
            SandboxWorld world = Compose();
            GoTo(world, "coking-card");

            Assert.AreEqual(Home(world, ItemType.Coal), world.Tutorial.TargetCell, "chapter 1 cranked every Coal into Coke");
            Assert.AreEqual("Coal 0 of 4", world.Tutorial.Progress.ToString(), "the card's claimCost");
            StringAssert.Contains("Coal", world.Tutorial.Current.Body);

            Give(world, ItemType.Coal, 4);
            Assert.IsNull(world.Tutorial.TargetCell, "enough Coal: the claim is in Management");
        }

        // The station charges the pack and the Post (docs/crates-design.md §4.4). The guide counted
        // the pack alone, and read "Lens 0 of 8" for a Zeppelin the station would have built.
        [Test]
        public void APrice_IsCountedFromThePackAndThePost()
        {
            SandboxWorld world = Compose();
            GoTo(world, "zeppelin");
            List<RecipeIngredient> cost = world.Definitions.Chassis["ZeppelinFreightLoader"].cost;
            string Counted(System.Func<RecipeIngredient, int> have) =>
                string.Join(" · ", cost.Select(c => $"{ItemTiers.DisplayName(c.itemType)} {have(c)} of {c.quantity}"));
            Assert.AreEqual(Counted(_ => 0), world.Tutorial.Progress.ToString());

            foreach (RecipeIngredient c in cost)
            {
                Give(world, c.itemType, 1);
                world.Buffers.Deposit(SandboxWorld.PostBufferId, c.itemType, 1);
            }
            Assert.AreEqual(Counted(_ => 2), world.Tutorial.Progress.ToString(), "one in each");

            foreach (RecipeIngredient c in cost)
            {
                world.Buffers.Deposit(SandboxWorld.PostBufferId, c.itemType, c.quantity);
            }
            Assert.AreEqual(Counted(c => c.quantity), world.Tutorial.Progress.ToString(), "enough, and never past the price");
            Assert.IsTrue(world.Wallet.CanAfford(cost), "which is when the station builds it");
        }

        [Test]
        public void ProgramTheCoker_PointsAtTheNewPresser_EvenIfTheFirstWasProgrammedDifferently()
        {
            SandboxWorld world = Compose();
            DefinitionSet defs = world.Definitions;
            Give(world, ItemType.Scrap, 400);
            Give(world, ItemType.IronPlate, 100);
            Give(world, ItemType.Gear, 40);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity first));
            Program(world, first, "HaulScrap", "AssembleGearCutting", "PushOutput"); // not the guide's iron program
            first.SetPlacement(world.Tutorial.PresserSpot, Facing.North);
            Restock(world);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity second));
            Assert.AreNotEqual(first.Cell, second.Cell, "precondition: two tiles to tell apart");

            GoTo(world, "program-coker");
            Assert.AreEqual(second.Cell, world.Tutorial.TargetCell, "the Presser just built, not the working one");
        }

        [Test]
        public void FeedTheBoiler_OnDryBoilers_PointsAtTheNewBoiler_AndRecoversOnceFuelled()
        {
            SandboxWorld world = Compose();
            DefinitionSet defs = world.Definitions;
            TutorialGuide guide = world.Tutorial;
            Give(world, ItemType.Scrap, 400);
            Give(world, ItemType.IronPlate, 100);
            Give(world, ItemType.Gear, 20);
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            PlaceableBoiler boiler2 = Place(world, "BoilerPrefab", guide.Boiler2Spot.x, guide.Boiler2Spot.y).GetPart<PlaceableBoiler>();
            foreach (Vector2Int pipe in guide.Pipe2Spots)
            {
                Place(world, "SteamPipePrefab", pipe.x, pipe.y);
            }
            Assert.IsTrue(world.GrantCart(Home(world, ItemType.Coal), ItemType.Coal).Done);
            world.Supply.SpotAt(Home(world, ItemType.Coal)).Cart.Node.Deliver(40);

            // Chapter 1's few Coke long burned: both boilers dry, and the coker can never make
            // the first Coke that would fuel them.
            Assert.AreEqual(0, world.Steam.TotalCokeStock, "precondition: dry");
            Restock(world);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity coker));
            Program(world, coker, "ExtractScrap", "AssembleCoking", "PushOutput");
            coker.SetPlacement(guide.CokerSpot, Facing.North);
            GoTo(world, "work-coker");

            world.Clock.Play();
            for (int frame = 0; frame < 300; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("work-coker", StepId(world), "no steam, no cycle");
            Assert.AreEqual(guide.Boiler2Spot, guide.TargetCell, "the arrow goes to the boiler in front of the coker");
            StringAssert.StartsWith("Boilers dry", guide.Progress.Words);

            Give(world, ItemType.Coke, 2);
            Assert.IsTrue(world.Interactor.TryRefuelBoiler(boiler2));
            for (int frame = 0; frame < 1200 && StepId(world) == "work-coker"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("patent", StepId(world), $"fuelled, the coker runs ({coker.Program.State}, {coker.StallReason})");
        }

        // --- Pipe steps are done by where the steam goes, not by which tiles hold pipe ---------

        private static SandboxWorld Plenty()
        {
            // Layout tests, not economy ones: the pack is uncapped here so a test can build a whole
            // chapter's buildings from one grant.
            SandboxWorld world = Compose();
            world.Buffers.SetCapacity(world.StockpileBufferId, StorageBuffer.Unlimited);
            Give(world, ItemType.Scrap, 1000);
            Give(world, ItemType.IronPlate, 500);
            return world;
        }

        private static void Pipe(SandboxWorld world, params Vector2Int[] cells)
        {
            foreach (Vector2Int cell in cells)
            {
                Place(world, "SteamPipePrefab", cell.x, cell.y);
            }
        }

        /// <summary>Both boilers and chapter 2's pipes: the ground "Join the boilers" opens on.</summary>
        private static SandboxWorld AtJoinTheBoilers()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Pipe(world, guide.PipeSpots);
            Place(world, "BoilerPrefab", guide.Boiler2Spot.x, guide.Boiler2Spot.y);
            GoTo(world, "pipes2");
            return world;
        }

        [Test]
        public void JoinTheBoilers_IsNotDone_ByTheNewBoilerAloneReachingTheCoker()
        {
            SandboxWorld world = AtJoinTheBoilers();
            Assert.IsTrue(world.Steam.Reaches(world.Tutorial.CokerSpot, world.Clock.CurrentTick),
                "precondition: the new boiler's own neighbour, so ANY-boiler reach is already true");
            Assert.AreEqual("pipes2", StepId(world));
        }

        [Test]
        public void JoinTheBoilers_NeedsAPipeTouchingBothBoilers()
        {
            SandboxWorld world = AtJoinTheBoilers();
            TutorialGuide guide = world.Tutorial;
            // Every marked tile but the one beside the new boiler: the first boiler reaches the
            // coker's tile, but nothing joins them. A golem standing between does not count.
            Pipe(world, guide.Pipe2Spots.Take(guide.Pipe2Spots.Length - 1).ToArray());
            Assert.AreEqual("pipes2", StepId(world), "reaches the coker, not joined");

            Pipe(world, guide.Pipe2Spots.Last());
            Assert.AreNotEqual("pipes2", StepId(world), "joined");
        }

        [Test]
        public void JoinTheBoilers_IsDone_ByAnotherRouteThatDoesBothJobs()
        {
            SandboxWorld world = AtJoinTheBoilers();
            TutorialGuide guide = world.Tutorial;
            // Off chapter 2's pipe, along the new boiler's row, then down beside the coker.
            Vector2Int fromChapter2 = guide.Boiler2Spot + new Vector2Int(-2, 0);
            Assert.IsTrue(guide.PipeSpots.Any(p => GolemFactory.Steam.SteamPipeRules.AreOrthogonallyAdjacent(p, fromChapter2)),
                "precondition: the route leaves chapter 2's run");
            Pipe(world, fromChapter2, guide.Boiler2Spot + new Vector2Int(-1, 0), guide.CokerSpot + new Vector2Int(-1, 0));
            Assert.IsFalse(world.Steam.HasPipe(guide.Pipe2Spots[0]), "precondition: a marked tile left bare");

            Assert.AreNotEqual("pipes2", StepId(world));
        }

        [Test]
        public void JoinTheBoilers_IsDone_ByAnyRouteThatJoinsThem()
        {
            SandboxWorld world = AtJoinTheBoilers();
            TutorialGuide guide = world.Tutorial;
            Pipe(world, guide.Boiler2Spot + new Vector2Int(-2, 0), guide.Boiler2Spot + new Vector2Int(-1, 0));
            Assert.IsTrue(world.Steam.AreJoined(guide.BoilerSpot, guide.Boiler2Spot, world.Clock.CurrentTick), "precondition: joined");

            Assert.AreNotEqual("pipes2", StepId(world),
                "joined boilers share: the first boiler's steam passes through the new one to the coker");
        }

        private static SandboxWorld AtColumnPipes()
        {
            SandboxWorld world = Plenty();
            // The first boiler, then the coal line's: the coal line is a SECOND boiler.
            Place(world, "BoilerPrefab", world.Tutorial.BoilerSpot.x, world.Tutorial.BoilerSpot.y);
            Place(world, "BoilerPrefab", world.Tutorial.Boiler2Spot.x, world.Tutorial.Boiler2Spot.y);
            GoTo(world, "pipes3");
            return world;
        }

        [Test]
        public void SteamForTheColumn_IsDone_ByARouteAroundAMarkedTile()
        {
            SandboxWorld world = AtColumnPipes();
            TutorialGuide guide = world.Tutorial;
            Vector2Int column = guide.SmelterSpot;
            Pipe(world, column + new Vector2Int(-1, 0));
            Assert.AreEqual("pipes3", StepId(world), "the smelter's tile only");

            // Up the boiler's north side instead of the column's middle tile.
            Pipe(world, column + new Vector2Int(-2, 1), column + new Vector2Int(-2, 2), column + new Vector2Int(-1, 2));
            Assert.IsFalse(world.Steam.HasPipe(guide.Pipe3Spots[1]), "precondition: the middle marked tile bare");
            Assert.AreNotEqual("pipes3", StepId(world));
        }

        [Test]
        public void DragAPipeRun_IsDone_ByARunWithADetour()
        {
            SandboxWorld world = AtColumnPipes();
            TutorialGuide guide = world.Tutorial;
            Pipe(world, guide.Pipe3Spots);
            GoTo(world, "pipes4");

            // One tile of the run's westward stretch swapped for a hop over it, to the north.
            Vector2Int[] run = guide.Pipe4Spots;
            Vector2Int skipped = run.First(c => c.y == guide.UnloaderSpot.y + 1
                && run.Contains(c + new Vector2Int(1, 0)) && run.Contains(c + new Vector2Int(-1, 0)));
            Pipe(world, run.Where(c => c != skipped).ToArray());
            Assert.AreEqual("pipes4", StepId(world), "a gap ends the run");

            Pipe(world, skipped + new Vector2Int(1, 1), skipped + new Vector2Int(0, 1), skipped + new Vector2Int(-1, 1));
            Assert.AreNotEqual("pipes4", StepId(world));
        }

        [Test]
        public void SteamForTheZeppelin_IsDone_FromAnotherSide()
        {
            SandboxWorld world = AtColumnPipes();
            TutorialGuide guide = world.Tutorial;
            Pipe(world, guide.Pipe3Spots);
            Pipe(world, guide.Pipe4Spots);
            GoTo(world, "zeppelin-pipe");

            // Off the run's westward stretch and round to the Zeppelin's north side.
            Vector2Int z = guide.ZeppelinSpot;
            Assert.IsTrue(world.Steam.HasPipe(z + new Vector2Int(-2, -1)), "precondition: the route leaves the run");
            Pipe(world, z + new Vector2Int(-2, 0), z + new Vector2Int(-2, 1), z + new Vector2Int(-1, 1), z + new Vector2Int(0, 1));
            Assert.IsFalse(world.Steam.HasPipe(guide.ZeppelinPipeSpot), "precondition: the marked tile bare");

            Assert.AreNotEqual("zeppelin-pipe", StepId(world));
        }

        [Test]
        public void ClearTheSlag_IsDone_ByAHeapOffItsMarkedTile()
        {
            SandboxWorld world = Plenty();
            Vector2Int elsewhere = world.Tutorial.SlagHeapSpot + new Vector2Int(3, 0);
            SlagHeap heap = Place(world, "SlagHeapPrefab", elsewhere.x, elsewhere.y).GetPart<PlaceableSlagHeap>().Heap;
            GoTo(world, "work-carrier");

            heap.AddCoke(1);
            Assert.IsTrue(heap.TryVoid(), "precondition: it burns");
            Assert.AreNotEqual("work-carrier", StepId(world));
        }

        /// <summary>
        /// Chapter 5's two crates the player fills by hand, and a golem with steam on its guide
        /// tile behind each: a boiler with Coke on the tile beside it.
        /// </summary>
        private static SandboxWorld HandFedColumn(out GolemEntity smelter, out GolemEntity carrier)
        {
            SandboxWorld world = Plenty();
            world.Clock.Play();
            Give(world, ItemType.Gear, 100);
            Give(world, ItemType.Coke, 100);
            TutorialGuide guide = world.Tutorial;
            DefinitionSet defs = world.Definitions;
            Place(world, "DepotPrefab", guide.SmeltInSpot.x, guide.SmeltInSpot.y);
            Place(world, "DepotPrefab", guide.SmeltOutSpot.x, guide.SmeltOutSpot.y);
            foreach (Vector2Int tile in new[] { guide.SmelterSpot, guide.CarrierSpot })
            {
                Vector2Int side = tile + (guide.SmelterFacing == Facing.North || guide.SmelterFacing == Facing.South
                    ? new Vector2Int(1, 0) : new Vector2Int(0, 1));
                Place(world, "BoilerPrefab", side.x, side.y).GetPart<PlaceableBoiler>().Boiler.AddCoke(50);
            }

            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["AetherHauler"], out smelter));
            smelter.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            smelter.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            smelter.Program.SetItemTypeAt(0, ItemType.Scrap);
            smelter.Program.SetQuantityAt(0, 2);
            smelter.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            smelter.Program.SetItemTypeAt(1, ItemType.Coke);
            smelter.Program.TryAddAppendage(defs.Appendages["AssembleIronSmelting"]);
            smelter.Program.TryAddAppendage(defs.Appendages["PushOutput"]);

            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out carrier));
            carrier.Program.logicCore = defs.LogicCores["AlwaysOnCore"];
            carrier.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            carrier.Program.SetItemTypeAt(0, ItemType.Slag);
            carrier.Program.SetQuantityAt(0, 4);
            carrier.Program.TryAddAppendage(defs.Appendages["HaulScrap"]);
            carrier.Program.SetItemTypeAt(1, ItemType.Coke);
            carrier.Program.TryAddAppendage(defs.Appendages["PushOutput"]);
            return world;
        }

        private static void RunFrames(SandboxWorld world, int frames)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                world.Advance(1f / 30f);
            }
        }

        [Test]
        public void TheSmelterOutOfAGood_ItsCrateOnlyThePlayerFills_IsNamedUnderTheStep()
        {
            // From playtest (2026-11-22): the smelter stopped on an empty crate in chapter 5, and the
            // guide said nothing; its feed step had said "fill it by hand" once.
            SandboxWorld world = HandFedColumn(out GolemEntity smelter, out _);
            TutorialGuide guide = world.Tutorial;
            ICrate crate = CrateAt(world, guide.SmeltInSpot);
            CrateTransfer.Put(world.Wallet.Pack, crate, ItemType.Scrap, 2);
            smelter.SetPlacement(guide.SmelterSpot, guide.SmelterFacing);
            GoTo(world, "work-carrier");

            RunFrames(world, 90);
            Assert.AreEqual(GolemMood.Stalled, smelter.Mood, $"precondition: red ({smelter.StallReason})");
            StringAssert.StartsWith("The smelter has stopped: its crate is out of Coke", guide.Notice);
            StringAssert.Contains("press " + GolemFactory.Settings.TextTokens.Fill("[[inventory]]"), guide.Notice, "the key is a token");

            CrateTransfer.Put(world.Wallet.Pack, crate, ItemType.Coke, 10);
            Assert.AreEqual("", guide.Notice, "topped up: a red golem with a full crate is not this notice");

            GoTo(world, "smelt-feed");
            CrateTransfer.Take(crate, world.Wallet.Pack, ItemType.Coke, 10);
            RunFrames(world, 30);
            Assert.AreEqual("", guide.Notice, "not before the smelter's own step: the feed step says it");
        }

        [Test]
        public void TheCarrierOutOfCoke_IsNamedUnderTheStep_ButNotOnTheStepThatFeedsIt()
        {
            SandboxWorld world = HandFedColumn(out _, out GolemEntity carrier);
            TutorialGuide guide = world.Tutorial;
            ICrate crate = CrateAt(world, guide.SmeltOutSpot);
            Give(world, ItemType.Slag, 4);
            CrateTransfer.Put(world.Wallet.Pack, crate, ItemType.Slag, 4);
            carrier.SetPlacement(guide.CarrierSpot, guide.CarrierFacing);
            GoTo(world, "contract");

            RunFrames(world, 90);
            Assert.AreEqual(GolemMood.Stalled, carrier.Mood, $"precondition: red ({carrier.StallReason})");
            StringAssert.StartsWith("The carrier has stopped: its crate is out of Coke", guide.Notice);

            GoTo(world, "carrier-feed");
            Assert.AreEqual("", guide.Notice, "the step says it already");

            GoTo(world, "copper");
            Assert.AreEqual("", guide.Notice, "chapter 5's notice ends with the chapter");
        }

        [Test]
        public void ACarrierWaitingOnSlag_IsNotTold_ToFillItsCrate()
        {
            // Slag is the smelter's to bring, not the player's: the notice names only Coke.
            SandboxWorld world = HandFedColumn(out _, out GolemEntity carrier);
            TutorialGuide guide = world.Tutorial;
            carrier.SetPlacement(guide.CarrierSpot, guide.CarrierFacing);
            GoTo(world, "work-carrier");

            RunFrames(world, 90);
            Assert.AreEqual(GolemState.Stalled, carrier.Program.State, "precondition: waiting on Slag");
            Assert.AreEqual("", guide.Notice);
        }

        [Test]
        public void FeedTheTower_TheWayTheStepSays_ADepotAGolemAndABoilerInTheSquare()
        {
            SandboxWorld world = Plenty();
            DefinitionSet defs = world.Definitions;
            world.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis); // the rope is down
            Assert.IsTrue(world.ClockTower.Site.IsOpen, "precondition: open");

            // West of the footprint's bottom-left cell: depot, golem facing the tower, boiler below.
            Vector2Int tower = TownSquare.TowerOrigin;
            Vector2Int golemCell = tower + new Vector2Int(-1, 0);
            Place(world, "DepotPrefab", golemCell.x - 1, golemCell.y);
            PlaceableBoiler boiler = Place(world, "BoilerPrefab", golemCell.x, golemCell.y - 1).GetPart<PlaceableBoiler>();
            Give(world, ItemType.Coke, 10);
            Assert.IsTrue(world.Interactor.TryRefuelBoiler(boiler));

            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["ClockworkScavenger"], out GolemEntity feeder));
            Program(world, feeder, "HaulScrap", "PushOutput");
            feeder.Program.SetItemTypeAt(0, ItemType.FrameSection);
            feeder.SetPlacement(golemCell, Facing.East);
            Give(world, ItemType.FrameSection, 20);
            CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, new Vector2Int(golemCell.x - 1, golemCell.y)), ItemType.FrameSection, 20);

            GoTo(world, "tower-feed");
            world.Clock.Play();
            for (int frame = 0; frame < 900 && StepId(world) == "tower-feed"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreNotEqual("tower-feed", StepId(world),
                $"the tower took a delivery ({feeder.Program.State}, {feeder.StallReason} {feeder.StallResourceId})");
        }

        // --- The golem a step means is the one it built, not the Nth by build order -----------

        private static GolemEntity Scavenger(SandboxWorld world, params string[] cards)
        {
            Assert.IsTrue(world.StarterStation.TryConstructGolem(world.Definitions.Chassis["ClockworkScavenger"], out GolemEntity golem));
            if (cards.Length > 0)
            {
                Program(world, golem, cards);
            }
            return golem;
        }

        [Test]
        public void ASpareScavenger_DoesNotStandInForTheExtractorOrTheUnloader()
        {
            SandboxWorld world = Plenty();
            Scavenger(world, "ExtractScrap", "PushOutput"); // chapter 1's
            Scavenger(world, "ExtractScrap", "PushOutput"); // chapter 4's
            Scavenger(world, "ExtractScrap", "PushOutput"); // a spare, built along the way

            // Build order would call the spare "the third Scavenger" and finish this step at once.
            GoTo(world, "scav3");
            Assert.AreEqual("scav3", StepId(world), "the spare is not the extractor");

            GolemEntity extractor = Scavenger(world, "ExtractScrap", "PushOutput");
            Assert.AreNotEqual("scav3", StepId(world), "the one built for the step is");

            // And "An unloader" waits on the golem built for IT -- the old Skip(3) found the
            // extractor, which has no Haul, and never finished.
            GoTo(world, "unloader");
            GolemEntity unloader = Scavenger(world, "HaulScrap", "PushOutput");
            unloader.Program.SetItemTypeAt(0, ItemType.CopperOre);
            Assert.AreNotEqual("unloader", StepId(world));
            StringAssert.Contains("extractor=" + extractor.GolemId, string.Join(",", world.Tutorial.RoleEntries));
            StringAssert.Contains("unloader=" + unloader.GolemId, string.Join(",", world.Tutorial.RoleEntries));
        }

        [Test]
        public void ADismantledEarlierGolem_DoesNotTakeTheGolemBuiltForThisStep()
        {
            SandboxWorld world = Plenty();
            Scavenger(world, "ExtractScrap", "PushOutput"); // chapter 1's
            GolemEntity chapter4 = Scavenger(world, "ExtractScrap", "PushOutput");
            GoTo(world, "scav3");
            StringAssert.Contains("scav2=" + chapter4.GolemId, string.Join(",", world.Tutorial.RoleEntries));

            // The wrecking bar takes chapter 4's golem; then the player builds the extractor.
            Assert.IsTrue(world.StarterStation.TryDismantleGolem(chapter4, out _, out string refusal), refusal);
            GolemEntity extractor = Scavenger(world, "ExtractScrap", "PushOutput");

            Assert.AreNotEqual("scav3", StepId(world), "the new golem is the extractor, not chapter 4's replacement");
            StringAssert.Contains("extractor=" + extractor.GolemId, string.Join(",", world.Tutorial.RoleEntries));
        }

        [Test]
        public void ALoadOnAndBackToWork_StillFinishesIt()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-factory-guide-" + System.Guid.NewGuid() + ".json");
            try
            {
                SandboxWorld world = Plenty();
                Scavenger(world, "ExtractScrap", "PushOutput");
                GoTo(world, "scav2");
                GolemEntity scav2 = Scavenger(world, "ExtractScrap", "PushOutput");
                GoTo(world, "unstall");
                world.SaveTo(path);

                SandboxWorld fresh = Compose();
                fresh.LoadFrom(path);
                Assert.AreEqual("unstall", fresh.Tutorial.Current?.Id);
                Assert.IsTrue(fresh.Golems.Any(g => g.GolemId == scav2.GolemId), "precondition: it came back");

                // Its next finished cycle ends the step, as it does without the load. The stalled
                // golem's id used to live only in the last session, so this never happened.
                EventBus.Publish(new GolemCompletedEvent(scav2.GolemId));
                Assert.AreEqual("r4-card", StepId(fresh));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TheLedgersClockTower_LightsWhenTheTowerIsFed_NotBecauseItStands()
        {
            SandboxWorld world = Compose();
            for (int frame = 0; frame < 60; frame++)
            {
                world.Advance(1f / 30f); // the tracker polls
            }
            Assert.IsFalse(world.TechTree.Ledger.HasBuilding(GolemFactory.Progression.TechTreeCatalog.BuildingClockTower),
                "the town square's fixture stands from the first frame; that is not building it");

            world.ClockTower.Site.RecordDelivery(ItemType.FrameSection, 1, world.Clock.CurrentTick);
            for (int frame = 0; frame < 60; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.IsTrue(world.TechTree.Ledger.HasBuilding(GolemFactory.Progression.TechTreeCatalog.BuildingClockTower));
        }

        [Test]
        public void ALoad_StartsTheTowersRatesAfresh()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-factory-tower-" + System.Guid.NewGuid() + ".json");
            try
            {
                SandboxWorld world = Compose();
                world.SaveTo(path);
                world.ClockTower.Site.RecordDelivery(ItemType.FrameSection, 6, world.Clock.CurrentTick);
                Assert.Greater(world.ClockTower.Site.DeliveryRatePerMinute(ItemType.FrameSection), 0, "precondition: fed");

                world.LoadFrom(path);
                Assert.AreEqual(0, world.ClockTower.Site.DeliveryRatePerMinute(ItemType.FrameSection),
                    "deliveries from the abandoned session do not carry into the loaded one");
            }
            finally
            {
                File.Delete(path);
            }
        }

        // --- Round 2: the guide says what is in the way of a marked tile ------------------------

        [Test]
        public void ADepotBuiltOffTheMarkedTile_EarnsANote_AndTheStepStillWaits()
        {
            SandboxWorld world = Plenty();
            Place(world, "DepotPrefab", 8, 8); // built before the step: not the step's business
            GoTo(world, "depot");
            Assert.AreEqual("", world.Tutorial.Notice, "a depot from before the step is not a stray");

            Vector2Int off = world.Tutorial.DepotSpot + new Vector2Int(1, 0);
            Place(world, "DepotPrefab", off.x, off.y);
            Assert.AreEqual("depot", StepId(world));
            StringAssert.Contains("That Depot doesn't line up", world.Tutorial.Notice);

            Place(world, "DepotPrefab", world.Tutorial.DepotSpot.x, world.Tutorial.DepotSpot.y);
            Assert.AreEqual("work", StepId(world));
        }

        /// <summary>Lays a pipe on each of these cells that can take one; returns how many it laid.</summary>
        private static int PaveWherePossible(SandboxWorld world, params Vector2Int[] cells)
        {
            world.Build.SetActivePrefab(world.Placeables.Single(p => p.Key == "SteamPipePrefab").Prefab);
            foreach (Vector2Int cell in cells)
            {
                world.Build.PlaceOrRemove(cell);
            }
            world.Build.CancelPlacement();
            return cells.Count(c => world.Steam.HasPipe(c));
        }

        private static readonly Vector2Int[] Sides =
            { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

        [Test]
        public void APavedMarkedTile_MovesTheLayoutToAFreeLine_WithoutANote()
        {
            // Round 3: the marks plan around what is built. A pipe on the coal line's default
            // boiler tile moves the line to another side of the Coal stall.
            SandboxWorld world = Plenty();
            Vector2Int paved = world.Tutorial.Boiler2Spot;
            Place(world, "SteamPipePrefab", paved.x, paved.y);
            GoTo(world, "boiler2");

            Assert.AreNotEqual(paved, world.Tutorial.Boiler2Spot, "the marks moved off the pipe");
            Vector2Int coal = Home(world, ItemType.Coal);
            Vector2Int step = world.Tutorial.CokerSpot - coal;
            Assert.AreEqual(world.Tutorial.CokerSpot + step, world.Tutorial.Boiler2Spot, "a straight line from the stall");
            Assert.AreEqual("", world.Tutorial.Notice);
        }

        [Test]
        public void WhenNoLineIsFree_TheMarkedTileIsNamed()
        {
            SandboxWorld world = Plenty();
            Vector2Int coal = Home(world, ItemType.Coal);
            PaveWherePossible(world, Sides.Select(d => coal + d * 2).ToArray()); // every boiler tile
            GoTo(world, "boiler2");

            StringAssert.StartsWith("A Steam Pipe is on a marked tile", world.Tutorial.Notice);
            StringAssert.Contains("Click it to take it up", world.Tutorial.Notice);
        }

        [Test]
        public void WhenNoGolemTileIsFree_TheBuildingOnItIsNamed()
        {
            SandboxWorld world = Plenty();
            Vector2Int coal = Home(world, ItemType.Coal);
            PaveWherePossible(world, Sides.Select(d => coal + d).ToArray()); // every tile beside the cart
            GoTo(world, "work-coker");

            StringAssert.StartsWith("A Steam Pipe is on the golem's tile", world.Tutorial.Notice);
        }

        // --- Round 3: a chapter built its own way still finishes, and later marks follow it ----

        /// <summary>The spot the guide marks for a good's cart (the starting Scrap cart's, for Scrap).</summary>
        private static Vector2Int Home(SandboxWorld world, string item) => world.Setup.HomeSpot(item).Value;

        [Test]
        public void ChapterOne_OnAnotherSideOfTheStall_ByWhereTheDepotGoes()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Vector2Int scrap = Home(world, ItemType.Scrap);
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            GoTo(world, "depot");

            // East of the stall instead of north: the boiler beside the golem's tile steams it too.
            Place(world, "DepotPrefab", scrap.x + 2, scrap.y);
            Assert.AreEqual("work", StepId(world), "a depot in a working line finishes the step");
            Assert.AreEqual(scrap + new Vector2Int(1, 0), guide.GolemSpot);
            Assert.AreEqual(Facing.East, guide.GolemFacing);
            Assert.AreEqual(Facing.East, guide.Current.SpotFacing, "the marker shows it");

            // Chapter 4's second Scavenger takes a side the first one didn't.
            Assert.AreNotEqual(Facing.East, guide.Scav2Facing);
            Assert.AreNotEqual(guide.GolemSpot, guide.Scav2Spot);
        }

        [Test]
        public void ChapterThree_OnAnotherSideOfTheCoalStall_ItsRouteJoinsBothBoilers()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Vector2Int coal = Home(world, ItemType.Coal);
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            GoTo(world, "boiler2");

            Place(world, "BoilerPrefab", coal.x + 2, coal.y); // east of the stall, along the street
            Assert.AreEqual("pipes2", StepId(world));
            Assert.AreEqual(coal + new Vector2Int(1, 0), guide.CokerSpot);
            Assert.AreEqual(Facing.East, guide.CokerFacing);

            Assert.Greater(guide.Pipe2Spots.Length, 0, "a route to lay");
            Pipe(world, guide.Pipe2Spots);
            Assert.AreNotEqual("pipes2", StepId(world), "the suggested route powers the coker from the first boiler and joins both");
        }

        [Test]
        public void ChapterFive_AnotherPairOfDepots_MovesTheSmelterAndItsPipes()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Place(world, "BoilerPrefab", guide.Boiler2Spot.x, guide.Boiler2Spot.y);
            GoTo(world, "smelt-depots");

            // A pair of the player's own, up in the workshop rather than on the street.
            Vector2Int a = guide.SmelterSpot + new Vector2Int(0, 3);
            Place(world, "DepotPrefab", a.x, a.y);
            Place(world, "DepotPrefab", a.x, a.y + 2);
            Assert.AreEqual("pipes3", StepId(world));
            Assert.AreEqual(a + new Vector2Int(0, 1), guide.SmelterSpot);
            Assert.AreEqual(guide.SmeltOutSpot + (guide.SmeltOutSpot - guide.SmelterSpot), guide.CarrierSpot, "the carrier carries the line on");

            Vector2Int[] route = guide.Pipe3Spots;
            Pipe(world, route);
            Assert.AreNotEqual("pipes3", StepId(world),
                $"the suggested route steams the smelter and the carrier: smelter {guide.SmelterSpot} carrier {guide.CarrierSpot} "
                + $"route {string.Join(" ", route)} boilers {guide.BoilerSpot} {guide.Boiler2Spot} "
                + $"reach {world.Steam.Reaches(guide.SmelterSpot, world.Clock.CurrentTick)} {world.Steam.Reaches(guide.CarrierSpot, world.Clock.CurrentTick)}");
        }

        [Test]
        public void ALaterChaptersDepot_NeverTakesOverAnEarlierChaptersLine()
        {
            // The first depot east of the stall; chapter 4's depot then goes on its own marks.
            // "Any depot two out" used to hand chapter 1 to chapter 4's depot, and chapter 4 then
            // marked the first golem's own tile.
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Vector2Int scrap = Home(world, ItemType.Scrap);
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Place(world, "DepotPrefab", scrap.x + 2, scrap.y);
            Assert.AreEqual(Facing.East, guide.GolemFacing, "precondition: chapter 1 east");
            Vector2Int golem1 = guide.GolemSpot;

            Place(world, "DepotPrefab", guide.Depot3Spot.x, guide.Depot3Spot.y);
            Assert.AreEqual(Facing.East, guide.GolemFacing, "chapter 1 stays where it was built");
            Assert.AreEqual(golem1, guide.GolemSpot);
            Assert.AreNotEqual(guide.GolemSpot, guide.Scav2Spot, "chapter 4 never marks the first golem's tile");
        }

        [Test]
        public void ACoalLineBuiltSideways_KeepsTheSmeltersMarksOffTheStalls()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Vector2Int coal = Home(world, ItemType.Coal);
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Place(world, "BoilerPrefab", coal.x + 2, coal.y);
            Assert.AreEqual(Facing.East, guide.CokerFacing, "precondition: the coal line runs east");

            var stalls = new System.Collections.Generic.HashSet<Vector2Int>(world.Supply.Spots.Select(s => s.Cell));
            foreach (Vector2Int tile in new[] { guide.SmelterSpot, guide.SmeltInSpot, guide.SmeltOutSpot, guide.CarrierSpot, guide.SlagHeapSpot })
            {
                Assert.IsFalse(stalls.Contains(tile), $"chapter 5 marked {tile}, a cart spot");
                Assert.IsFalse(world.Grid.IsOccupied(tile), $"chapter 5 marked {tile}, which is built on");
            }
        }

        [Test]
        public void AFinishedSmelter_StaysPut_WhenALaterPairOfDepotsGoesUp()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Place(world, "BoilerPrefab", guide.Boiler2Spot.x, guide.Boiler2Spot.y);
            Vector2Int defaultSmelter = guide.SmelterSpot;
            Vector2Int a = defaultSmelter + new Vector2Int(0, 3);
            Place(world, "DepotPrefab", a.x, a.y);
            Place(world, "DepotPrefab", a.x, a.y + 2);
            Vector2Int smelter = guide.SmelterSpot;
            Assert.AreEqual(a + new Vector2Int(0, 1), smelter, "precondition: the player's own pair");

            // Later, an ordinary depot pair right on the default column.
            Place(world, "DepotPrefab", defaultSmelter.x, defaultSmelter.y - 1);
            Place(world, "DepotPrefab", defaultSmelter.x, defaultSmelter.y + 1);
            Assert.AreEqual(smelter, guide.SmelterSpot, "the pair finished first keeps the smelter");
        }

        [Test]
        public void TheFirstBoiler_NeverCommitsTheCoalLine()
        {
            // The very first boiler happens to stand two out from the Coal stall: the coal line
            // is a SECOND boiler, and chapter 3's pipes join the two.
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Vector2Int coal = Home(world, ItemType.Coal);
            Place(world, "BoilerPrefab", coal.x, coal.y + 2);
            GoTo(world, "boiler2");

            Assert.AreNotEqual(coal + new Vector2Int(0, 2), guide.Boiler2Spot);
            Assert.AreEqual("boiler2", StepId(world), "no second boiler yet");
        }

        [Test]
        public void AFirstBoilerBuiltElsewhere_GetsAPipeRouteThatReachesThePresser()
        {
            // Its steam still reaches the default golem tile, so chapter 1 stays put -- but the
            // hand-drawn pipe beside the default boiler tile would join nothing.
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Vector2Int scrap = Home(world, ItemType.Scrap);
            Place(world, "BoilerPrefab", scrap.x - 1, scrap.y + 1);
            Place(world, "DepotPrefab", guide.DepotSpot.x, guide.DepotSpot.y);
            Assert.AreEqual(Facing.North, guide.GolemFacing, "precondition: chapter 1 as marked");
            GoTo(world, "pipe");

            Assert.Greater(guide.PipeSpots.Length, 0);
            Pipe(world, guide.PipeSpots);
            Assert.IsTrue(world.Steam.Reaches(guide.PresserSpot, world.Clock.CurrentTick), "the suggested route works");
        }

        [Test]
        public void TheFirstDepotOfAPairOfYourOwn_IsNotCalledAStray()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Place(world, "BoilerPrefab", guide.Boiler2Spot.x, guide.Boiler2Spot.y);
            GoTo(world, "smelt-depots");

            Vector2Int a = guide.SmelterSpot + new Vector2Int(0, 3);
            Place(world, "DepotPrefab", a.x, a.y);
            Assert.AreEqual("", guide.Notice, "half a pair is not a mistake");
        }

        [Test]
        public void AnEmptyPipeRoute_StillHasSomewhereToPoint()
        {
            // No boiler at all: nothing to route from, so the route is empty. The arrow used to
            // index its first tile and throw every frame.
            SandboxWorld world = Plenty();
            GoTo(world, "pipe");
            Assert.AreEqual(0, world.Tutorial.PipeSpots.Length, "precondition: no route");
            Assert.AreEqual(world.Tutorial.PresserSpot, world.Tutorial.TargetCell);
        }

        [Test]
        public void ChapterTwo_ThePresserCanStandOnAnotherSideOfTheFirstDepot()
        {
            SandboxWorld world = Plenty();
            TutorialGuide guide = world.Tutorial;
            Place(world, "BoilerPrefab", guide.BoilerSpot.x, guide.BoilerSpot.y);
            Place(world, "DepotPrefab", guide.DepotSpot.x, guide.DepotSpot.y);
            GoTo(world, "depot2");

            Vector2Int west = guide.DepotSpot + new Vector2Int(-2, 0);
            Place(world, "DepotPrefab", west.x, west.y);
            Assert.AreEqual(guide.DepotSpot + new Vector2Int(-1, 0), guide.PresserSpot);
            Assert.AreEqual(Facing.West, guide.PresserFacing);
            Assert.AreNotEqual("depot2", StepId(world));

            // No pipe reaches the new tile: the step that stands the Presser there says so.
            GoTo(world, "work-presser");
            Assert.AreEqual(guide.PresserSpot, guide.Current.Spot);
            StringAssert.StartsWith("No steam reaches the marked tile", guide.Notice);
        }

        [Test]
        public void ABeltOnTheRunPointingTheWrongWay_IsNamed()
        {
            SandboxWorld world = Plenty();
            GoTo(world, "belts");
            Vector2Int first = world.Tutorial.BeltSpots[0];
            world.Build.SetActivePrefab(world.Placeables.Single(p => p.Key == "BeltPrefab").Prefab);
            world.Build.RotatePlacement(); // east
            world.Build.PlaceOrRemove(first);
            world.Build.CancelPlacement();

            StringAssert.StartsWith("A belt on the run points right", world.Tutorial.Notice);
        }

        [Test]
        public void ACleanStep_HasNoNote_AndAPipeOffTheMarksIsNoStray()
        {
            SandboxWorld world = Plenty();
            Place(world, "BoilerPrefab", world.Tutorial.Boiler2Spot.x, world.Tutorial.Boiler2Spot.y);
            GoTo(world, "pipes3");
            Assert.AreEqual("", world.Tutorial.Notice);

            Pipe(world, world.Tutorial.SmelterSpot + new Vector2Int(-2, 1)); // a route of its own (round 1)
            Assert.AreEqual("", world.Tutorial.Notice, "pipes take any route that works");
        }

        [Test]
        public void SkipAndReopen_AndTheStepIsSaved()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-factory-guide-" + System.Guid.NewGuid() + ".json");
            try
            {
                SandboxWorld world = Compose();
                Give(world, ItemType.Scrap, 20);
                StepId(world);
                world.Tutorial.Dismiss();
                Assert.IsFalse(world.Tutorial.IsShowing);
                world.SaveTo(path);

                SandboxWorld fresh = Compose();
                fresh.LoadFrom(path);
                Assert.AreEqual(1, fresh.Tutorial.Index, "the step it was on");
                Assert.IsFalse(fresh.Tutorial.IsShowing, "still put away");

                fresh.Tutorial.Reopen();
                Assert.IsTrue(fresh.Tutorial.IsShowing);
                Assert.AreEqual("coal", fresh.Tutorial.Current.Id);
            }
            finally
            {
                File.Delete(path);
            }
        }

        // --- Crates (crates-design §8): steps done by what was taken out or put in ---------------

        [Test]
        public void CollectFromTheCrate_IsDoneByTakingFromIt_NotByTheGolemFillingIt()
        {
            SandboxWorld world = Plenty();
            Place(world, "DepotPrefab", world.Tutorial.DepotSpot.x, world.Tutorial.DepotSpot.y);
            GoTo(world, "collect");
            Assert.AreEqual(world.Tutorial.DepotSpot, world.Tutorial.TargetCell);

            ICrate crate = CrateAt(world, world.Tutorial.DepotSpot);
            crate.Buffer.Deposit(ItemType.Scrap, 12); // what the golem pushed
            Assert.AreEqual("collect", StepId(world), "a full crate is not a collected one");
            Assert.AreEqual("Scrap in the crate  12", world.Tutorial.Progress.ToString());

            Assert.IsTrue(world.Interactor.TryCollect(crate));
            Assert.AreNotEqual("collect", StepId(world), "E at the crate");
        }

        [Test]
        public void FeedTheSmelter_WantsTwoScrapAndACokeInTheCrateBehindIt()
        {
            SandboxWorld world = Plenty();
            Give(world, ItemType.Coke, 10);
            Place(world, "DepotPrefab", world.Tutorial.SmeltInSpot.x, world.Tutorial.SmeltInSpot.y);
            Place(world, "DepotPrefab", world.Tutorial.SmeltOutSpot.x, world.Tutorial.SmeltOutSpot.y);
            GoTo(world, "smelt-feed");
            Assert.IsTrue(world.Tutorial.Current.Crate, "the guide stays on show over the crate screen");
            Assert.AreEqual(world.Tutorial.SmeltInSpot, world.Tutorial.TargetCell);

            ICrate input = CrateAt(world, world.Tutorial.SmeltInSpot);
            CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.SmeltOutSpot), ItemType.Scrap, 5);
            CrateTransfer.Put(world.Wallet.Pack, input, ItemType.Scrap, 1);
            CrateTransfer.Put(world.Wallet.Pack, input, ItemType.Coke, 1);
            Assert.AreEqual("smelt-feed", StepId(world), "one Scrap, and the other crate's don't count");
            Assert.AreEqual("Scrap 1 of 2 · Coke 1 of 1", world.Tutorial.Progress.ToString());

            CrateTransfer.Put(world.Wallet.Pack, input, ItemType.Scrap, 1);
            Assert.AreEqual("work-smelter", StepId(world));
        }

        [Test]
        public void CokeForTheCarrier_IsDoneByCokeInTheSmeltersOutputCrate()
        {
            SandboxWorld world = Plenty();
            Give(world, ItemType.Coke, 10);
            Give(world, ItemType.Slag, 10);
            Place(world, "DepotPrefab", world.Tutorial.SmeltInSpot.x, world.Tutorial.SmeltInSpot.y);
            Place(world, "DepotPrefab", world.Tutorial.SmeltOutSpot.x, world.Tutorial.SmeltOutSpot.y);
            GoTo(world, "carrier-feed");
            Assert.IsTrue(world.Tutorial.Current.Crate);

            ICrate output = CrateAt(world, world.Tutorial.SmeltOutSpot);
            CrateTransfer.Put(world.Wallet.Pack, output, ItemType.Slag, 8);
            CrateTransfer.Put(world.Wallet.Pack, CrateAt(world, world.Tutorial.SmeltInSpot), ItemType.Coke, 5);
            Assert.AreEqual("carrier-feed", StepId(world), "Slag alone, and Coke in the wrong crate");

            CrateTransfer.Put(world.Wallet.Pack, output, ItemType.Coke, 1);
            Assert.AreEqual("work-carrier", StepId(world));
        }

        [Test]
        public void UnloadTheMast_IsDoneByTakingCopperOutOfItsCrate()
        {
            SandboxWorld world = Plenty();
            Give(world, ItemType.Brass, 20);
            Give(world, ItemType.Casing, 10);
            world.PackUpgrade.Restore(1); // the Mast's 120 Iron Plate needs rung 1 (tuning-data-spec §8.1)
            Give(world, ItemType.IronPlate, 120);
            Place(world, "FreightMastPrefab", world.Tutorial.MastSpot.x, world.Tutorial.MastSpot.y);
            GoTo(world, "mast-collect");
            Assert.AreEqual(world.Tutorial.MastSpot, world.Tutorial.TargetCell);

            ICrate mast = CrateAt(world, world.Tutorial.MastSpot);
            mast.Buffer.Deposit(ItemType.CopperOre, 6); // a flight landed
            Assert.AreEqual("mast-collect", StepId(world), "landing is not unloading");

            Assert.IsTrue(world.Interactor.TryCollect(mast));
            Assert.AreEqual("docks", StepId(world), "on to the Docks, which the Zeppelin opened");
        }

        [Test]
        public void TheCrateSteps_AreSavedAndLoadedByTheirIds()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-factory-guide-" + System.Guid.NewGuid() + ".json");
            try
            {
                foreach (string id in new[] { "collect", "smelt-feed", "carrier-feed", "mast-collect" })
                {
                    SandboxWorld world = Compose();
                    GoTo(world, id);
                    world.SaveTo(path);

                    SandboxWorld fresh = Compose();
                    fresh.LoadFrom(path);
                    Assert.AreEqual(id, fresh.Tutorial.Current?.Id);
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        // --- Phase 2: the rewritten chapters (docs/guide-chapters-design.md §1, §2, §6) ---------

        private static bool InFont(char c) =>
            (c >= 0x20 && c <= 0x7E) || (c >= 0xA0 && c <= 0xFF) || c == '→' || c == '≥' || c == '█' || c == '░';

        /// <summary>
        /// A chapter 1-4 step's body fits the guide plate beside its counter and progress lines:
        /// 240 characters, within the project font.
        /// </summary>
        [Test]
        public void ChaptersOneToFour_KeepTheirTexts_Within240Characters_AndTheFont()
        {
            SandboxWorld world = Compose();
            TutorialGuide guide = world.Tutorial;
            int checkedSteps = 0;
            for (int i = 0; i < guide.StepCount && guide.ChapterOf(i) <= 4; i++)
            {
                TutorialStep step = guide.Steps[i];
                Assert.LessOrEqual(step.Body.Length, 240, $"{step.Id}: {step.Body.Length} characters");
                foreach (char c in step.Title + step.Body)
                {
                    Assert.IsTrue(InFont(c), $"{step.Id}: '{c}' is outside the font");
                }
                checkedSteps++;
            }
            Assert.AreEqual(32, checkedSteps, "chapters 1-4: 11 + 7 + 7 + 7 steps");
        }

        /// <summary>
        /// "Stall it on purpose" teaches red. Every wrong way chapter 4's Scavenger can face must
        /// read stuck, never grey: no source behind it, a boiler that never gives, or a stall in
        /// front that takes nothing (§2, "stall reads red in every wrong facing").
        /// </summary>
        [Test]
        public void ChapterFoursScavenger_ReadsRed_InEveryWrongFacing()
        {
            SandboxWorld world = Compose();
            world.Clock.Play();
            for (int chapter = 1; chapter <= 3; chapter++)
            {
                RunKit(world);
            }
            Assert.IsTrue(world.Tutorial.StartKit());
            for (int frame = 0; frame < 3600 && world.Tutorial.Current.Id != "stall"; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.AreEqual("stall", world.Tutorial.Current.Id, "precondition: chapter 4 reaches its stall");
            GolemEntity scav2 = world.Golems.Single(g => !g.IsRemoved && g.Cell == world.Tutorial.Scav2Spot);
            Facing right = world.Tutorial.Scav2Facing;

            foreach (Facing wrong in new[] { Facing.North, Facing.East, Facing.South, Facing.West }.Where(f => f != right))
            {
                scav2.SetPlacement(world.Tutorial.Scav2Spot, wrong);
                for (int frame = 0; frame < 900 && scav2.Program.State != GolemState.Stalled; frame++)
                {
                    world.Advance(1f / 30f);
                }
                Assert.AreEqual(GolemState.Stalled, scav2.Program.State, $"facing {wrong}");
                Assert.AreEqual(GolemMood.Stalled, scav2.Mood, $"facing {wrong}: stalled on {scav2.StallReason}, and only the player fixes it");

                scav2.SetPlacement(world.Tutorial.Scav2Spot, right);
                for (int frame = 0; frame < 300; frame++)
                {
                    world.Advance(1f / 30f);
                }
            }
        }

        private static void RunKit(SandboxWorld world)
        {
            Assert.IsTrue(world.Tutorial.StartKit(), "the kit started");
            for (int frame = 0; frame < 3600 && world.Tutorial.KitRunning; frame++)
            {
                world.Advance(1f / 30f);
            }
            Assert.IsFalse(world.Tutorial.KitRunning, $"the kit finished (stuck on '{world.Tutorial.Current?.Title}')");
        }
            // --- Quoted rates and recipes come from the data (tuning-data-spec invariant 12; Phase 3 critique)

        private static string Body(SandboxWorld world, string id) => world.Tutorial.Steps.Single(s => s.Id == id).Body;

        [Test]
        public void TheGuidesRecipesRatesAndRooms_ReadTheData_NotACopyOfIt()
        {
            // Retune every number the guide quotes about a recipe, a crate, the Post or the
            // tower, and the texts must follow: none may be a literal.
            DefinitionSet definitions = AuthoredData.Load();
            definitions.Recipes["R1_Coking"].inputs[0] = new RecipeIngredient(ItemType.Coal, 3);
            definitions.Recipes["R2_ScrapReclamation"].outputQuantity = 2;
            definitions.Recipes["R8_GearCutting"].inputs[0] = new RecipeIngredient(ItemType.IronPlate, 5);
            RecipeDefinition r4 = definitions.Recipes["R4_IronSmelting"];
            r4.inputs[r4.inputs.FindIndex(i => i.itemType == ItemType.Scrap)] = new RecipeIngredient(ItemType.Scrap, 3);
            r4.inputs[r4.inputs.FindIndex(i => i.itemType == ItemType.Coke)] = new RecipeIngredient(ItemType.Coke, 2);
            definitions.ClockTowerStages.Values.Single(s => s.stageNumber == 1).demands[0] = new ClockTower.StageDemand(ItemType.FrameSection, 7);
            SandboxSetup setup = SandboxSetupTests.LoadReal();
            setup.crateCapacityPerType = 45;
            setup.postCapacityPerType = 190;
            SandboxWorld world = SandboxWorld.Compose(definitions, setup, PlaceableCatalogTests.LoadReal(definitions));

            StringAssert.Contains("3 Coal make 1 Coke", Body(world, "coke"));
            StringAssert.Contains("1 Scrap makes 2 Iron Plate", Body(world, "iron"));
            StringAssert.Contains("5 Iron Plate make 1 Gear", Body(world, "gears"));
            StringAssert.Contains("Set the first to 3 and the second to 2: the recipe takes 3 Scrap and 2 Coke", Body(world, "program-smelter"));
            StringAssert.Contains("Each cycle takes 3 Scrap and 2 Coke", Body(world, "smelt-feed"));
            StringAssert.Contains("a crate of 45 of each good", Body(world, "depot"));
            StringAssert.Contains("Its crate holds 45 of each", Body(world, "work-smelter"));
            StringAssert.Contains("45 of each good, not in your pack", Body(world, "mast-collect"));
            StringAssert.Contains("190 of each good", Body(world, "post"));
            StringAssert.Contains("7 a minute, every minute", Body(world, "frame-section"));
            StringAssert.Contains("Short of 7 a minute", Body(world, "stage1"));
            StringAssert.Contains($"1 Coke for every {world.Tutorial.HeapSlagPerCoke} Slag", Body(world, "slag-heap"));
            StringAssert.Contains($"{GolemEntity.FreightLaunchTicks} ticks", Body(world, "launch"));
        }

        [Test]
        public void TheGuidesBuildSteps_CountTheScavengerAndDepotPrices_FromTheData()
        {
            // A Scavenger at 14 Scrap and a Depot at 17: every step that builds one counts toward
            // the new price, never the 12 and 15 the guide once held as literals.
            DefinitionSet definitions = AuthoredData.Load();
            definitions.Chassis["ClockworkScavenger"].cost = new List<RecipeIngredient> { new RecipeIngredient(ItemType.Scrap, 14) };
            string json = File.ReadAllText(Path.Combine(AuthoredData.DataDirectory, PlaceableCatalog.FileName));
            var depotPrice = new System.Text.RegularExpressions.Regex("(\"DepotPrefab\"[^\\]]*?\"quantity\": )15");
            Assert.IsTrue(depotPrice.IsMatch(json), "placeables.json's Depot price");
            json = depotPrice.Replace(json, "${1}17", 1);
            SandboxWorld world = SandboxWorld.Compose(definitions, SandboxSetupTests.LoadReal(), PlaceableCatalog.Load(json, definitions));

            foreach (string id in new[] { "golem", "scav2", "scav3", "unloader" })
            {
                StringAssert.EndsWith("of 14", world.Tutorial.Steps.Single(s => s.Id == id).Progress(world).ToString(), id);
            }
            foreach (string id in new[] { "depot", "depot2", "depot3", "copper-depot" })
            {
                StringAssert.EndsWith("of 17", world.Tutorial.Steps.Single(s => s.Id == id).Progress(world).ToString(), id);
            }
        }

        [Test]
        public void TheGuidesPlans_HaulWhatTheirRecipesAndTheHeapTake_AsTheDataSaysToday()
        {
            SandboxWorld world = ComposeRetuned(null, null);
            AssertHauls(world.Tutorial.SmelterPlan, (ItemType.Scrap, 2), (ItemType.Coke, 1));
            AssertHauls(world.Tutorial.CarrierPlan, (ItemType.Slag, 4), (ItemType.Coke, 1));
            Assert.AreEqual(1, world.Tutorial.IronPresserPlan.Slots[0].Quantity, "R2 takes 1 Scrap");
            Assert.AreEqual(1, world.Tutorial.CokerPlan.Slots[0].Quantity, "R1 takes 1 Coal");
        }

        [Test]
        public void TheGuidesPlans_FollowARetunedRecipeAndHeap_InTheHintTheKitAndTheCheck()
        {
            // R4 at 3 Scrap + 2 Coke and a heap burning 5 Slag a Coke: no batch the guide names
            // may be a literal (CLAUDE.md, "A guide program step names its program once").
            SandboxWorld world = ComposeRetuned(scrap: 3, coke: 2, slagPerCoke: 5);
            DefinitionSet defs = world.Definitions;
            TutorialGuide guide = world.Tutorial;

            // The plans.
            AssertHauls(guide.SmelterPlan, (ItemType.Scrap, 3), (ItemType.Coke, 2));
            AssertHauls(guide.CarrierPlan, (ItemType.Slag, 5), (ItemType.Coke, 1));
            Assert.AreSame(guide.SmelterPlan, guide.Steps.Single(s => s.Id == "program-smelter").Program);
            Assert.AreSame(guide.CarrierPlan, guide.Steps.Single(s => s.Id == "program-carrier").Program);
            Assert.AreEqual(5, guide.HeapSlagPerCoke);

            // The texts that name them.
            StringAssert.Contains("Set the first to 3 and the second to 2: the recipe takes 3 Scrap and 2 Coke", Body(world, "program-smelter"));
            StringAssert.Contains("1 Coke for every 5 Slag", Body(world, "slag-heap"));
            StringAssert.Contains("Haul set to Slag with the dial at 5, Haul set to Coke at 1", Body(world, "program-carrier"));
            StringAssert.Contains("5 Slag and the one Coke", Body(world, "program-carrier"));

            // The Workbench hint walks the new batches: the Scrap dial up to 3, the Coke one to 2.
            var session = new WorkbenchSession(6);
            session.ConfigureRoster(defs.Chassis.Values.ToArray(), defs.LogicCores.Values.ToArray(), defs.Appendages.Values.ToArray());
            var bare = new GolemEntity();
            bare.Configure("PlayerGolem-901", null);
            bare.Program.TryAssignChassis(defs.Chassis["AetherHauler"]);
            session.HintSource = g => guide.SmelterPlan;
            session.RetargetGolem(bare);
            session.Open();
            session.HandleDrop(WorkbenchCardRef.FromVault(defs.Appendages["HaulScrap"]), WorkbenchZone.Socket(0));
            Assert.AreEqual(new WorkbenchHintTarget(WorkbenchHintKind.QuantityDial, null, WorkbenchZone.Socket(0), +1), session.Hint);
            session.AdjustDraftQuantity(0, +1);
            Assert.AreEqual(WorkbenchHintKind.QuantityDial, session.Hint.Kind, "2 is today's batch, not this recipe's");
            session.AdjustDraftQuantity(0, +1);
            Assert.AreEqual(new WorkbenchHintTarget(WorkbenchHintKind.VaultCard, "HaulScrap", WorkbenchZone.Socket(1), 0), session.Hint, "3 Scrap: on to the Coke Haul");
            session.HandleDrop(WorkbenchCardRef.FromVault(defs.Appendages["HaulScrap"]), WorkbenchZone.Socket(1));
            while (session.DraftItemTypeAt(1) != ItemType.Coke)
            {
                session.CycleDraftItemType(1, +1);
            }
            Assert.AreEqual(new WorkbenchHintTarget(WorkbenchHintKind.QuantityDial, null, WorkbenchZone.Socket(1), +1), session.Hint, "Coke at 2");

            // The kit writes the new batches, and the step's check (its plan's Matches) passes.
            Give(world, ItemType.Scrap, 400);
            Give(world, ItemType.IronPlate, 200);
            Give(world, ItemType.Gear, 100);
            Give(world, ItemType.Coke, 100);
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["AetherHauler"], out GolemEntity smelter));
            WriteAsTheKitDoes(defs, smelter, guide.SmelterPlan);
            Assert.AreEqual(3, smelter.Program.GetQuantityAt(0));
            Assert.AreEqual(2, smelter.Program.GetQuantityAt(1));
            Assert.IsTrue(guide.SmelterPlan.Matches(smelter.Program));
            Assert.IsTrue(world.StarterStation.TryConstructGolem(defs.Chassis["BrassPresser"], out GolemEntity carrier));
            WriteAsTheKitDoes(defs, carrier, guide.CarrierPlan);
            Assert.AreEqual(5, carrier.Program.GetQuantityAt(0));
            Assert.IsTrue(guide.CarrierPlan.Matches(carrier.Program));

            // A golem programmed with today's batches (a save from before the retune) still counts.
            smelter.Program.SetQuantityAt(0, 2);
            smelter.Program.SetQuantityAt(1, 1);
            Assert.IsTrue(guide.SmelterPlan.Matches(smelter.Program), "Matches never reads a batch");
            carrier.Program.SetQuantityAt(0, 4);
            Assert.IsTrue(guide.CarrierPlan.Matches(carrier.Program), "Matches never reads a batch");
        }

        /// <summary>The real data, with R4's Scrap and Coke and the heap's ratio retuned where given.</summary>
        private static SandboxWorld ComposeRetuned(int? scrap, int? coke, int? slagPerCoke = null)
        {
            DefinitionSet definitions = AuthoredData.Load();
            RecipeDefinition r4 = definitions.Recipes["R4_IronSmelting"];
            if (scrap.HasValue)
            {
                r4.inputs[r4.inputs.FindIndex(i => i.itemType == ItemType.Scrap)] = new RecipeIngredient(ItemType.Scrap, scrap.Value);
            }
            if (coke.HasValue)
            {
                r4.inputs[r4.inputs.FindIndex(i => i.itemType == ItemType.Coke)] = new RecipeIngredient(ItemType.Coke, coke.Value);
            }
            string json = File.ReadAllText(Path.Combine(AuthoredData.DataDirectory, PlaceableCatalog.FileName));
            if (slagPerCoke.HasValue)
            {
                Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(json, "\"slagPerCoke\": 4").Count, "placeables.json's heap ratio");
                json = json.Replace("\"slagPerCoke\": 4", $"\"slagPerCoke\": {slagPerCoke.Value}");
            }
            return SandboxWorld.Compose(definitions, SandboxSetupTests.LoadReal(), PlaceableCatalog.Load(json, definitions));
        }

        private static void AssertHauls(ProgramPlan plan, params (string good, int quantity)[] hauls) =>
            CollectionAssert.AreEquivalent(hauls, plan.Slots.Where(s => s.Good != null).Select(s => (s.Good, s.Quantity)), plan.ToString());

        private static void WriteAsTheKitDoes(DefinitionSet defs, GolemEntity golem, ProgramPlan plan)
        {
            var resolved = plan.Resolve(defs.LogicCores, defs.Appendages).Value;
            Assert.IsTrue(GolemProgramWriter.TryWrite(golem.Program, null, resolved.core, resolved.cards, resolved.goods, resolved.quantities,
                out string refusal), refusal);
        }
    }
}
