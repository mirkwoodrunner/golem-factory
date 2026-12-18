using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.Tests.Data;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.World
{
    /// <summary>Who says hello, and when (docs/golem-character-design.md §0 and §2).</summary>
    public class GolemGreetingsTests
    {
        private const float Frame = 1f / 60f;
        private static readonly Vector2 Away = new Vector2(50f, 50f);

        private GolemGreetings _greetings;
        private readonly List<GolemEntity> _golems = new List<GolemEntity>();
        private readonly List<(GolemEntity golem, string voice, float at)> _chirps = new List<(GolemEntity, string, float)>();
        private GolemEntity _carried;
        private bool _free;
        private Func<Vector2Int, bool> _hidden;
        private float _now;

        [SetUp]
        public void SetUp()
        {
            _greetings = new GolemGreetings();
            _golems.Clear();
            _chirps.Clear();
            _carried = null;
            _free = true;
            _hidden = null;
            _now = 0f;
            _greetings.Chirped += (golem, voice) => _chirps.Add((golem, voice, _now));
        }

        private GolemEntity Golem(int x, string chassis = "ClockworkScavenger")
        {
            var golem = new GolemEntity();
            golem.Configure("Golem-" + x, null);
            golem.Program.chassis = new ChassisDefinition { name = chassis, maxAppendageSlots = 4 };
            golem.SetPlacement(new Vector2Int(x, 0), Facing.East);
            _golems.Add(golem);
            return golem;
        }

        /// <summary>One that assembles: a stroke from its first tick to its last, then the next.</summary>
        private GolemEntity Worker(int x, int ticks = 400, bool stocked = true)
        {
            GolemEntity golem = Golem(x, "BrassPresser");
            var recipe = new RecipeDefinition { outputItemType = "IronPlate", outputQuantity = 1, durationTicks = ticks };
            recipe.inputs.Add(new RecipeIngredient(ItemType.Scrap, 1));
            golem.Program.logicCore = new LogicCoreDefinition { triggerType = TriggerType.AlwaysOn };
            golem.Program.appendages.Add(new AppendageActionDefinition { actionType = AppendageActionType.Assemble, recipe = recipe });
            if (stocked)
            {
                golem.Inventory.AddInput(ItemType.Scrap, 6);
            }
            golem.Tick(0);
            golem.Tick(1);
            return golem;
        }

        private void Run(float seconds, Vector2 player)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                _now += Frame;
                _greetings.Advance(Frame, player, _golems, _carried, 0f, _free, _hidden);
            }
        }

        private static Vector2 Beside(int x) => new Vector2(x, -1f);

        [Test]
        public void WalkedUpTo_AGolemGreetsOnce_HoweverLongThePlayerStays()
        {
            GolemEntity golem = Golem(0);
            Run(1f, Away);
            Assert.AreEqual(0, _greetings.Begun);
            Run(GolemGreetings.CooldownSeconds * 2f, Beside(0));
            Assert.AreEqual(1, _greetings.Begun);
            Assert.AreEqual((golem, "voice.scavenger"), (_chirps.Single().golem, _chirps.Single().voice));
        }

        [Test]
        public void ItGreetsAgain_OnlyOnAnotherVisit_TwoMinutesLater()
        {
            Golem(0);
            Run(2f, Beside(0));
            Run(5f, Away);
            Run(5f, Beside(0));
            Assert.AreEqual(1, _greetings.Begun, "back at once");
            Run(GolemGreetings.CooldownSeconds, Away);
            Run(2f, Beside(0));
            Assert.AreEqual(2, _greetings.Begun, "back later");
        }

        [Test]
        public void APlayerWhoStepsJustOutOfReachAndBack_HasntLeft()
        {
            Golem(0);
            Run(2f, Beside(0));
            for (float t = 0f; t < GolemGreetings.CooldownSeconds + 10f; t += 1f)
            {
                Run(0.5f, new Vector2(0f, -GolemGreetings.Reach - 0.5f));
                Run(0.5f, Beside(0));
            }
            Assert.AreEqual(1, _greetings.Begun);
        }

        [Test]
        public void OutOfReach_NobodyGreets()
        {
            Golem(0);
            Run(5f, new Vector2(0f, -GolemGreetings.Reach - 0.1f));
            Assert.AreEqual(0, _greetings.Begun);
        }

        [Test]
        public void ThreeInReach_GreetOneAfterAnother()
        {
            Golem(-1);
            Golem(0);
            Golem(1);
            Run(3f, Beside(0));
            Assert.AreEqual(3, _chirps.Select(c => c.golem).Distinct().Count());
            for (int i = 1; i < 3; i++)
            {
                Assert.GreaterOrEqual(_chirps[i].at - _chirps[i - 1].at, GolemGreetings.ApartSeconds - Frame, "chirp " + i);
            }
        }

        [Test]
        public void ARedGolem_NeverGreets()
        {
            GolemEntity golem = Worker(0, stocked: false);
            Assert.AreEqual(GolemMood.Stalled, golem.Mood);
            Run(10f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun);
            Assert.AreEqual(0, _chirps.Count);
        }

        [Test]
        public void OneThatStops_BreaksOffItsHello()
        {
            GolemEntity golem = Golem(0, "BrassPresser");
            Run(0.2f, Beside(0));
            Assert.GreaterOrEqual(_greetings.AgeOf(golem), 0f);
            GolemEntity stuck = Worker(5, stocked: false);
            golem.Program.logicCore = stuck.Program.logicCore;
            golem.Program.appendages.AddRange(stuck.Program.appendages);
            golem.Tick(0);
            golem.Tick(1);
            Assert.AreEqual(GolemMood.Stalled, golem.Mood);
            Run(1f, Beside(0));
            Assert.AreEqual(-1f, _greetings.AgeOf(golem));
            Assert.AreEqual(0, _chirps.Count, "a chirp from a red golem");
        }

        [Test]
        public void AGolemMidStroke_Works_AndGivesUpInTwoSeconds()
        {
            GolemEntity golem = Worker(0);
            Assert.IsTrue(GolemWorkMotion.TryPose(golem, 0f, out _), "the rig's golem is at a stroke");
            Run(GolemGreetings.PatienceSeconds + 1f, Beside(0));
            golem.Program.appendages.Clear(); // a gap, too late
            golem.Program.State = GolemState.Idle;
            Run(3f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun);
        }

        [Test]
        public void AGapWithinTwoSeconds_IsTaken()
        {
            GolemEntity golem = Worker(0);
            Run(1f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun);
            golem.Program.State = GolemState.Idle;
            Run(0.1f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun, "the tick between two steps is no gap");
            Run(0.5f, Beside(0));
            Assert.AreEqual(1, _greetings.Begun);
        }

        [Test]
        public void APlayerWhoHasGone_IsntGreetedBehindTheirBack()
        {
            GolemEntity golem = Worker(0);
            Run(0.5f, Beside(0));
            golem.Program.State = GolemState.Idle;
            Run(3f, Away);
            Assert.AreEqual(0, _greetings.Begun);
        }

        [Test]
        public void AStrokeThatBegins_EndsTheHello()
        {
            GolemEntity golem = Worker(0);
            golem.Program.State = GolemState.Idle;
            Run(GolemGreetings.HopAt + 0.15f, Beside(0));
            Assert.Greater(GolemGreetings.LiftAt(_greetings.AgeOf(golem)), 0f);
            golem.Program.State = GolemState.Running;
            Run(Frame, Beside(0));
            Assert.AreEqual(-1f, _greetings.AgeOf(golem));
        }

        [Test]
        public void BesideThePlayer_ABuiltOrLoadedOrPutDownGolem_WaitsForTheNextVisit()
        {
            GolemEntity built = Golem(0);
            _greetings.Meet(built);
            Run(3f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun, "built beside the player");
            _greetings.Reset(_golems);
            Run(3f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun, "loaded beside the player");
            Run(1f, Away);
            _carried = built;
            Run(1f, Beside(0));
            _carried = null;
            Run(3f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun, "carried there");
            Run(1f, Away);
            Run(3f, Beside(0));
            Assert.AreEqual(1, _greetings.Begun);
        }

        [Test]
        public void PickedUpMidHop_ItStops()
        {
            GolemEntity golem = Golem(0);
            Run(GolemGreetings.HopAt + 0.1f, Beside(0));
            _carried = golem;
            Run(Frame, Beside(0));
            Assert.AreEqual(-1f, _greetings.AgeOf(golem));
        }

        [Test]
        public void ItsFirstProgram_IsGreeted_OnceTheScreenIsClosed()
        {
            GolemEntity golem = Golem(0);
            _greetings.Meet(golem);
            _free = false;
            Run(1f, Beside(0));
            _greetings.ComeAlive(golem);
            Run(10f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun, "behind the Workbench");
            _free = true;
            Run(1.5f, Beside(0));
            Assert.AreEqual(1, _greetings.Begun);
            Assert.AreEqual(1, _chirps.Count);
        }

        [Test]
        public void ItsFirstProgram_TakenUpAtOnce_IsGreetedInItsVoiceAlone()
        {
            GolemEntity golem = Worker(0);
            _greetings.Meet(golem);
            _greetings.ComeAlive(golem);
            Run(GolemGreetings.PatienceSeconds + 1f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun);
            Assert.AreEqual(1, _chirps.Count);
            Assert.Less(_chirps[0].at, 1f, "long after the moment");
            GolemEntity stuck = Worker(5, stocked: false);
            _greetings.ComeAlive(stuck);
            Run(GolemGreetings.PatienceSeconds + 1f, Beside(0));
            Assert.AreEqual(1, _chirps.Count, "a first program that's stuck says nothing");
        }

        [Test]
        public void UnderTheRoof_NobodyGreets_AndWalkingInIsTheVisit()
        {
            Golem(0);
            _hidden = _ => true;
            Run(3f, Beside(0));
            Assert.AreEqual(0, _greetings.Begun);
            _hidden = _ => false;
            Run(3f, Beside(0));
            Assert.AreEqual(1, _greetings.Begun);
        }

        [Test]
        public void TheHop_LeavesTheFloorAndComesBack_AfterTwoBlinks()
        {
            Assert.AreEqual(0f, GolemGreetings.LiftAt(-1f));
            Assert.AreEqual(0f, GolemGreetings.LiftAt(GolemGreetings.Seconds));
            Assert.AreEqual(GolemGreetings.HopLift, GolemGreetings.LiftAt(GolemGreetings.HopAt + GolemGreetings.HopSeconds / 2f), 1e-4f);
            int blinks = 0;
            bool was = false;
            for (float t = 0f; t < GolemGreetings.Seconds; t += Frame)
            {
                bool lit = GolemGreetings.EyesLit(t);
                Assert.IsFalse(lit && GolemGreetings.LiftAt(t) > 0f, "eyes lit in the air");
                blinks += lit && !was ? 1 : 0;
                was = lit;
            }
            Assert.AreEqual(2, blinks);
            Assert.IsFalse(GolemGreetings.EyesLit(-1f));
        }

        [Test]
        public void EveryChassisHasAVoice_InTheData_AndEachGolemItsOwnPitch()
        {
            var definitions = AuthoredData.Load();
            var voices = definitions.Chassis.Keys.Select(GolemGreetings.VoiceOf).ToList();
            Assert.AreEqual(5, voices.Distinct().Count());
            foreach (string voice in voices)
            {
                Assert.IsTrue(definitions.AudioSlots.ContainsKey(voice), voice);
            }
            Assert.IsNull(GolemGreetings.VoiceOf(null));

            var pitches = Enumerable.Range(1, 40).Select(n => GolemGreetings.PitchOf($"PlayerGolem-{n:000}")).ToList();
            float most = (float)Math.Pow(2.0, GolemGreetings.PitchSpread / 12f);
            Assert.That(pitches, Has.All.InRange(1f / most, most));
            Assert.AreEqual(40, pitches.Distinct().Count());
            Assert.Less(pitches.Min(), 0.93f);
            Assert.Greater(pitches.Max(), 1.07f);
        }

        /// <summary>A minute of a small factory, tick by tick: what each golem is at, and what's in the crates.</summary>
        private static (List<string> ticks, int greeted) Minute(bool beside)
        {
            SandboxWorld world = CrateWorld.Compose();
            CrateWorld.Give(world, ItemType.Scrap, 90);
            CrateWorld.Give(world, ItemType.Brass, 20);
            var from = CrateWorld.PlaceDepot(world, new Vector2Int(-1, 2));
            var to = CrateWorld.PlaceDepot(world, new Vector2Int(1, 2));
            ChassisDefinition scavenger = world.Definitions.Chassis["ClockworkScavenger"];
            Assert.IsTrue(world.StarterStation.TryConstructGolem(scavenger, out GolemEntity works), world.StarterStation.ToString());
            works.SetPlacement(new Vector2Int(0, 2), Facing.East);
            works.Program.logicCore = world.Definitions.LogicCores["AlwaysOnCore"];
            works.Program.TryAddAppendage(world.Definitions.Appendages["HaulScrap"]);
            works.Program.TryAddAppendage(world.Definitions.Appendages["PushOutput"]);
            CrateTransfer.Put(world.Wallet.Pack, from, ItemType.Scrap, 20);

            foreach (string good in new[] { ItemType.Scrap, ItemType.Brass, ItemType.IronPlate, ItemType.Coke })
            {
                CrateWorld.Give(world, good, 60);
            }
            var boiler = CrateWorld.Place(world, "BoilerPrefab", new Vector2Int(0, 3)).GetPart<PlaceableBoiler>();
            Assert.IsTrue(world.Interactor.TryRefuelBoiler(boiler), world.Interactor.LastStatusMessage);
            world.Clock.Play();

            var ticks = new List<string>();
            for (int frame = 0; frame < 3600; frame++)
            {
                bool near = beside && frame > 60;
                world.Interactor.Position = near ? new Vector3(0f, 1f, 0f) : new Vector3(-12f, -12f, 0f);
                world.Advance(Frame);
                ticks.Add($"{world.Clock.CurrentTick} {works.Program.State} {works.Program.CurrentStepIndex} {works.Program.StepProgressTicks} " +
                    $"{works.Mood} {works.CompletedCycles} {to.Buffer.GetQuantity(ItemType.Scrap)}");
            }
            return (ticks, world.Greetings.Begun);
        }

        [Test]
        public void TheFactoryRunsTickForTickTheSame_GreetedOrNot()
        {
            var (with, greeted) = Minute(beside: true);
            var (without, none) = Minute(beside: false);
            Assert.GreaterOrEqual(greeted, 1, "nobody greeted, so this proves nothing");
            Assert.AreEqual(0, none);
            CollectionAssert.AreEqual(without, with);
            StringAssert.EndsWith(" 20", with[^1], "the factory did nothing");
        }

        [Test]
        public void AGolemThatLeavesTheWorld_IsForgotten()
        {
            GolemEntity golem = Golem(0);
            Run(0.2f, Beside(0));
            golem.Remove();
            Run(Frame, Beside(0));
            Assert.AreEqual(-1f, _greetings.AgeOf(golem));
        }
    }
}
