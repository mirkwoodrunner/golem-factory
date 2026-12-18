using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using NUnit.Framework;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.Tests.EditMode;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.Golems
{
    /// <summary>What a golem has done (docs/golem-character-design.md §3), on the world the game composes.</summary>
    public class GolemRecordTests
    {
        private const float Frame = 1f / 60f;
        private static readonly Vector2Int HaulerCell = new Vector2Int(0, 2), MakerCell = new Vector2Int(0, 4);

        private SandboxWorld _world;
        private GolemEntity _hauler, _maker;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Wallet.Pack.SetCapacityPerType(100000);
            foreach (string good in new[] { ItemType.Scrap, ItemType.Brass, ItemType.IronPlate, ItemType.Coke, ItemType.Coal, ItemType.Gear })
            {
                CrateWorld.Give(_world, good, 1000);
            }
            _path = Path.Combine(Path.GetTempPath(), "golem-record-" + Guid.NewGuid() + ".json");
        }

        [TearDown]
        public void TearDown() => File.Delete(_path);

        /// <summary>A boiler, one that hauls Scrap from crate to crate, and one that makes Coke of the Coal in its hold.</summary>
        private void Factory()
        {
            ICrate from = CrateWorld.PlaceDepot(_world, new Vector2Int(-1, 2));
            CrateWorld.PlaceDepot(_world, new Vector2Int(1, 2));
            CrateWorld.PlaceDepot(_world, new Vector2Int(1, 4));
            CrateTransfer.Put(_world.Wallet.Pack, from, ItemType.Scrap, 20);
            var boiler = CrateWorld.Place(_world, "BoilerPrefab", new Vector2Int(0, 3)).GetPart<PlaceableBoiler>();
            Assert.IsTrue(_world.Interactor.TryRefuelBoiler(boiler), _world.Interactor.LastStatusMessage);
            _hauler = Golem(HaulerCell, "HaulScrap", "PushOutput");
            _maker = Golem(MakerCell, "AssembleCoking", "PushOutput");
            _maker.Inventory.AddInput(ItemType.Coal, 12);
            _world.Clock.Play();
        }

        private GolemEntity Golem(Vector2Int cell, params string[] cards)
        {
            Assert.IsTrue(_world.StarterStation.TryConstructGolem(_world.Definitions.Chassis["ClockworkScavenger"], out GolemEntity golem), _world.StarterStation.LastRefusalReason);
            golem.SetPlacement(cell, Facing.East);
            golem.Program.logicCore = _world.Definitions.LogicCores["AlwaysOnCore"];
            foreach (string card in cards)
            {
                Assert.IsTrue(golem.Program.TryAddAppendage(_world.Definitions.Appendages[card]), card);
            }
            return golem;
        }

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                _world.Advance(Frame);
            }
        }

        private int In(int x, int y, string good) =>
            _world.Build.Buildings.Single(b => !b.IsRemoved && b.Cell == new Vector2Int(x, y)).GetPart<ICrate>().Buffer.GetQuantity(good);

        private GolemEntity At(SandboxWorld world, Vector2Int cell) => world.Golems.Single(g => !g.IsRemoved && g.Cell == cell);

        // --- Counting ---------------------------------------------------------------------------

        [Test]
        public void AFactoryAtWork_CountsWhatWasMadeAndMoved()
        {
            Factory();
            Run(60f);
            int moved = In(1, 2, ItemType.Scrap);
            Assert.AreEqual(20, moved);
            Assert.AreEqual(20, _hauler.Record.Moved);
            Assert.AreEqual(0, _hauler.Record.Goods.Count);
            Assert.AreEqual("20 goods moved", GolemRecordText.Work(_hauler.Record));

            string good = _maker.Record.TopGood;
            Assert.AreEqual(ItemType.Coke, good);
            Assert.AreEqual(In(1, 4, good) + _maker.Inventory.GetOutput(good), _maker.Record.TopMade);
            Assert.Greater(_maker.Record.TopMade, 1);
            Assert.AreEqual(0, _maker.Record.Moved, "what it pushed, it had made");
        }

        [Test]
        public void AByproductCounts_AndTheLineNamesTheGoodMadeMost()
        {
            var recipe = new RecipeDefinition
            {
                outputItemType = ItemType.Brass, outputQuantity = 1, byproductItemType = ItemType.Slag, byproductQuantity = 2, durationTicks = 2,
            };
            recipe.inputs.Add(new RecipeIngredient(ItemType.Scrap, 1));
            var golem = new GolemEntity();
            golem.Configure("PlayerGolem-004", null);
            golem.Program.logicCore = new LogicCoreDefinition { triggerType = TriggerType.AlwaysOn };
            golem.Program.appendages.Add(new AppendageActionDefinition { actionType = AppendageActionType.Assemble, recipe = recipe });
            golem.Inventory.AddInput(ItemType.Scrap, 3);
            for (int tick = 0; tick < 40; tick++)
            {
                golem.Tick(tick);
            }
            CollectionAssert.AreEqual(new[] { ItemType.Brass, ItemType.Slag }, golem.Record.Goods);
            CollectionAssert.AreEqual(new[] { 3L, 6L }, golem.Record.Made);
            Assert.AreEqual(9, golem.Record.Total);
            Assert.AreEqual("6 Slag made", GolemRecordText.Work(golem.Record));
        }

        [Test]
        public void TheFactoryRunsTickForTickTheSame_WhateverTheRecordsSay()
        {
            List<string> Minute(bool famous)
            {
                SetUp();
                Factory();
                if (famous)
                {
                    _hauler.Record.Restore(1, new[] { ItemType.Gear }, new[] { 900000L }, 900000);
                    _maker.Record.Restore(1, new[] { ItemType.Coke }, new[] { 900000L }, 900000, "Cogsworth");
                    _hauler.Record.Rename("Rusty");
                }
                var ticks = new List<string>();
                for (int frame = 0; frame < 3600; frame++)
                {
                    _world.Advance(Frame);
                    ticks.Add(string.Join(" ", new[] { _hauler, _maker }.Select(g => $"{g.Program.State} {g.Program.CurrentStepIndex} {g.Program.StepProgressTicks} {g.Mood} {g.CompletedCycles}"))
                        + $" {In(1, 2, ItemType.Scrap)} {In(1, 4, ItemType.Coke)}");
                }
                return ticks;
            }
            List<string> plain = Minute(false);
            CollectionAssert.AreEqual(plain, Minute(true));
            Assert.AreNotEqual(plain[0], plain[^1]);
        }

        // --- The words --------------------------------------------------------------------------

        [Test]
        public void TheLine_SaysSinceWhenAndWhat()
        {
            var record = new GolemRecord();
            Assert.AreEqual("", GolemRecordText.Line(record, 1), "not in service yet");
            record.EnterService(3);
            Assert.AreEqual("In service since today", GolemRecordText.Line(record, 3));
            Assert.AreEqual("In service since day 3", GolemRecordText.Line(record, 4));
            record.EnterService(9);
            Assert.AreEqual(3, record.SinceDay, "it's built once");
            record.NoteMoved(1);
            Assert.AreEqual("In service since day 3 · 1 good moved", GolemRecordText.Line(record, 4));
            record.NoteMade(ItemType.IronPlate, 4212);
            Assert.AreEqual("In service since day 3 · 4,212 Iron Plate made", GolemRecordText.Line(record, 4));
            record.NoteMoved(9309);
            Assert.AreEqual("In service since day 3 · 9,310 goods moved", GolemRecordText.Line(record, 4), "a Hauler now, whatever it made once");
        }

        [Test]
        public void TheCard_HasTheLine_UnlessTheGolemHasStopped()
        {
            Factory();
            Run(30f);
            foreach (GolemMood mood in Enum.GetValues(typeof(GolemMood)))
            {
                HoverCard card = _world.HoverCard(_hauler, mood);
                string record = GolemMoodRules.IsStopped(mood) ? "" : GolemRecordText.Line(_hauler.Record, _world.Today);
                Assert.AreEqual(record, card.Record, mood.ToString());
                Assert.AreEqual(record != "", card.Text.Contains("In service since today · "), mood.ToString());
                Assert.IsFalse(card.Facts.Contains("In service"));
            }
        }

        [Test]
        public void TheHardestWorker_HasDoneTheMost()
        {
            Factory();
            Assert.IsNull(_world.HardestWorker);
            Assert.AreEqual("", GolemRecordText.HardestLine(_world.HardestWorker));
            _maker.Record.NoteMade(ItemType.Coke, 5);
            _hauler.Record.NoteMoved(5);
            Assert.AreSame(_hauler, _world.HardestWorker, "the longest standing of equals");
            _maker.Record.NoteMoved(1200);
            Assert.AreSame(_maker, _world.HardestWorker);
            Assert.AreEqual($"Hardest worker: {GolemNames.Short(_maker)} · 1,205 goods", GolemRecordText.HardestLine(_maker));
            _maker.Remove();
            Assert.AreSame(_hauler, _world.HardestWorker);
        }

        // --- The name (§4) -----------------------------------------------------------------------

        [Test]
        public void ANamedGolem_IsCalledByItEverywhere_WithItsNumber()
        {
            Factory();
            int number = GolemNames.Number(_hauler.GolemId);
            _hauler.Record.Rename("  Rusty   the  Second ");
            Assert.AreEqual("Rusty the Se", _hauler.Record.Name, "12 letters at most, one space at a time");
            _hauler.Record.Rename("Rusty");
            Assert.AreEqual($"Rusty #{number}", GolemNames.Short(_hauler));
            Assert.AreEqual($"Rusty #{number} · Clockwork Scavenger", GolemNames.Full(_hauler));
            StringAssert.StartsWith($"Rusty #{number} · Clockwork Scavenger\n", _world.HoverCard(_hauler, GolemMood.Working).Text);
            _hauler.Record.NoteMoved(3);
            Assert.AreEqual($"Hardest worker: Rusty #{number} · 3 goods", GolemRecordText.HardestLine(_world.HardestWorker));
            _hauler.Record.Rename("   ");
            Assert.AreEqual($"Scavenger #{number}", GolemNames.Short(_hauler), "clearing it gives the chassis's name back");
        }

        [Test]
        public void TheNames_AreDrawableShortAndEachOnce()
        {
            Assert.GreaterOrEqual(GolemNaming.Names.Count, 60);
            CollectionAssert.AllItemsAreUnique(GolemNaming.Names);
            foreach (string name in GolemNaming.Names)
            {
                Assert.AreEqual(name, GolemNaming.Clean(name), name);
                Assert.LessOrEqual(name.Length, GolemNaming.Length, name);
            }
            Assert.AreEqual("Pip 2", GolemNaming.Clean("Pip #2"), "the number after '#' is the golem's");
            Assert.AreEqual("Zoë", GolemNaming.Clean("Zoë\t\u0007"));
            var random = new Random(7);
            string name2 = "Rusty";
            for (int i = 0; i < 500; i++)
            {
                string next = GolemNaming.Roll(name2, random);
                Assert.AreNotEqual(name2, next);
                CollectionAssert.Contains(GolemNaming.Names, next);
                name2 = next;
            }
        }

        [Test]
        public void TheWorkbench_NamesItsGolemAtOnce_AndTheDieNeverRepeats()
        {
            Factory();
            WorkbenchSession bench = _world.Workbench;
            bench.RetargetGolem(_hauler);
            bench.Open();
            int version = bench.Version;
            bench.NameTarget("Bramble");
            Assert.AreEqual("Bramble", _hauler.Record.Name);
            Assert.Greater(bench.Version, version);
            StringAssert.EndsWith(" #" + GolemNames.Number(_hauler.GolemId), bench.ChassisNameLine);
            StringAssert.Contains("Bramble #", bench.TargetHeader);
            bench.RollTargetName(new Random(1));
            Assert.AreNotEqual("Bramble", _hauler.Record.Name);
            CollectionAssert.Contains(GolemNaming.Names, _hauler.Record.Name);
        }

        [Test]
        public void ASale_SaysTheName()
        {
            var order = new GolemFactory.Contracts.GolemOrder { Requester = "Tramway Company", Count = 3 };
            Assert.AreEqual("Rusty #4 now works for the Tramway Company · 2 of 3", GolemFactory.Contracts.GolemOrderText.Sold("Rusty #4", order, 2, named: true));
            Assert.AreEqual("Sold Presser #4 to the Tramway Company · 2 of 3", GolemFactory.Contracts.GolemOrderText.Sold("Presser #4", order, 2));
            Assert.AreEqual("Rusty #4 now works for the Tramway Company · order done", GolemFactory.Contracts.GolemOrderText.SoldLast("Rusty #4", "Tramway Company", true));
        }

        // --- Whose it is ------------------------------------------------------------------------

        [Test]
        public void AGolemBuiltToday_IsInServiceSinceToday()
        {
            _world.Sky.Restore(DayCycle.TicksPerHour * DayCycle.HoursPerDay * 4L, _world.Clock.CurrentTick);
            Factory();
            Assert.AreEqual(5, _hauler.Record.SinceDay);
            Assert.AreEqual("In service since today", GolemRecordText.Service(_hauler.Record, _world.Today));
        }

        [Test]
        public void ItSurvivesASaveAndALoad_IntoTheSameWorldOrAnother()
        {
            Factory();
            Run(60f);
            _maker.Record.NoteMade(ItemType.Slag, 2);
            _hauler.Record.Rename("Pip");
            string hauler = GolemRecordText.Line(_hauler.Record, 2);
            string maker = string.Join(",", _maker.Record.Goods) + string.Join(",", _maker.Record.Made);
            _world.SaveTo(_path);
            _hauler.Record.NoteMoved(500);
            _world.LoadFrom(_path);
            SandboxWorld another = CrateWorld.Compose();
            another.LoadFrom(_path);
            foreach (SandboxWorld world in new[] { _world, another })
            {
                Assert.AreEqual(hauler, GolemRecordText.Line(At(world, HaulerCell).Record, 2));
                Assert.AreEqual("Pip", At(world, HaulerCell).Record.Name);
                Assert.AreEqual("", At(world, MakerCell).Record.Name);
                GolemRecord made = At(world, MakerCell).Record;
                Assert.AreEqual(maker, string.Join(",", made.Goods) + string.Join(",", made.Made));
                Assert.AreEqual(_maker.Record.Total, made.Total);
            }
            another.Dispose();
        }

        [Test]
        public void AnOlderSave_StartsItsGolemsRecordsTheDayItsLoaded()
        {
            Factory();
            Run(30f);
            _world.Sky.Restore(DayCycle.TicksPerHour * DayCycle.HoursPerDay * 6L, _world.Clock.CurrentTick);
            _world.SaveTo(_path);
            JsonNode save = JsonNode.Parse(File.ReadAllText(_path));
            foreach (JsonNode golem in save["golems"].AsArray())
            {
                foreach (string field in new[] { "serviceSinceDay", "madeTypes", "madeQuantities", "goodsMoved", "name" })
                {
                    Assert.IsTrue(golem.AsObject().Remove(field), field);
                }
            }
            File.WriteAllText(_path, save.ToJsonString());
            _world.LoadFrom(_path);
            GolemRecord record = At(_world, HaulerCell).Record;
            Assert.AreEqual(7, record.SinceDay);
            Assert.AreEqual("", record.Name);
            Assert.AreEqual(0, record.Total);
        }

        [Test]
        public void TheWreckingBarsUndo_GivesTheRecordBack()
        {
            Factory();
            Run(60f);
            _world.Clock.Pause();
            _hauler.Record.Rename("Thimble");
            string before = GolemRecordText.Line(_hauler.Record, 2);
            _world.Build.EnterDemolishMode();
            _world.Build.Click(HaulerCell, false);
            _world.Build.Release();
            Assert.IsTrue(_hauler.IsRemoved);
            _world.Sky.Restore(DayCycle.TicksPerHour * DayCycle.HoursPerDay, _world.Clock.CurrentTick); // the next day
            Assert.IsTrue(_world.Undo().Done);
            GolemEntity again = At(_world, HaulerCell);
            Assert.AreNotSame(_hauler, again);
            Assert.AreEqual(before, GolemRecordText.Line(again.Record, 2));
            Assert.AreEqual("Thimble", again.Record.Name);
        }

        [Test]
        public void AStampedCopy_StartsFresh()
        {
            Factory();
            Run(60f);
            _hauler.Record.Rename("Rusty");
            Layouts.GolemCopy copy = Layouts.GolemCopy.Of(_hauler);
            Assert.IsTrue(((IGolemRebuilder)_world.StarterStation).TryStampGolem(copy.At(new Vector2Int(5, 5), Facing.East), out GolemEntity stamped, out string refusal), refusal);
            Assert.AreEqual(0, stamped.Record.Total);
            Assert.AreEqual("", stamped.Record.Name);
            Assert.AreEqual(_world.Today, stamped.Record.SinceDay);
            Assert.AreEqual(20, _hauler.Record.Moved);
        }

        [Test]
        public void CarriedAndReprogrammed_ItKeepsItsRecord()
        {
            Factory();
            Run(60f);
            _hauler.SetHeld(true);
            _hauler.SetPlacement(new Vector2Int(4, 4), Facing.North);
            _hauler.SetHeld(false);
            Assert.IsTrue(GolemProgramWriter.TryWrite(_hauler.Program, _world.Definitions.Chassis["BrassPresser"], _hauler.Program.logicCore,
                new[] { _world.Definitions.Appendages["PushOutput"] }, new[] { "" }, new[] { 1 }));
            Assert.AreEqual(20, _hauler.Record.Moved);
            Assert.AreEqual("", _hauler.Record.Name);
            _hauler.Record.Rename("Ember");
            _hauler.SetHeld(true);
            _hauler.SetHeld(false);
            Assert.AreEqual("Ember", _hauler.Record.Name);
        }
    }
}
