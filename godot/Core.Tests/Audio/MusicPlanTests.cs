using System.Collections.Generic;
using System.Linq;
using GolemFactory.Audio;
using NUnit.Framework;

namespace GolemFactory.Tests.Audio
{
    // docs/music-design.md §2: which piece plays, and when.
    public class MusicPlanTests
    {
        private const float Length = 136f;

        private static MusicPlan Plan(int seed = 1, params string[] pieces) =>
            new MusicPlan(pieces.Length > 0 ? pieces : new[] { "music.workshop" }, _ => Length, seed);

        [Test]
        public void TheFirstPiece_StartsWithinTwoSeconds()
        {
            MusicPlan plan = Plan();
            plan.Advance(0.5f, false);
            Assert.IsNull(plan.Playing);
            Assert.IsFalse(plan.Resting, "the wait before the first piece isn't a rest");
            plan.Advance(1.5f, false);
            Assert.AreEqual("music.workshop", plan.Playing);
            Assert.AreEqual(1, plan.Started);
        }

        [Test]
        public void APiece_PlaysItsLength_ThenTheFactoryRests_ThenItPlaysAgain()
        {
            MusicPlan plan = Plan();
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            Assert.AreEqual("music.workshop", plan.Playing);
            plan.Advance(Length - 0.1f, false);
            Assert.AreEqual("music.workshop", plan.Playing, "it plays to its end");
            plan.Advance(0.2f, false);
            Assert.IsTrue(plan.Resting);
            plan.Advance(plan.Left + 0.01f, false);
            Assert.AreEqual("music.workshop", plan.Playing, "one piece may follow itself, after a rest");
            Assert.AreEqual(2, plan.Started);
        }

        [Test]
        public void ARest_LastsSixtyToAHundredAndFiftySeconds_ADifferentLengthEachTime()
        {
            MusicPlan plan = Plan(seed: 7);
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            var rests = new List<float>();
            for (int i = 0; i < 40; i++)
            {
                plan.Advance(plan.Left, false); // to the end of the piece
                Assert.IsTrue(plan.Resting);
                rests.Add(plan.Left);
                plan.Advance(plan.Left, false); // to the next piece
                Assert.IsNotNull(plan.Playing);
            }
            Assert.That(rests, Has.All.InRange(MusicPlan.ShortestRestSeconds, MusicPlan.LongestRestSeconds));
            Assert.Greater(rests.Distinct().Count(), 30);
            Assert.Less(rests.Min(), 80f);
            Assert.Greater(rests.Max(), 130f);
        }

        [Test]
        public void EveryPiecePlaysOnce_BeforeAnyPlaysAgain_AndNeverTwiceInARow()
        {
            string[] pieces = { "a", "b", "c", "d" };
            for (int seed = 0; seed < 50; seed++)
            {
                MusicPlan plan = Plan(seed, pieces);
                var order = new List<string>();
                plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
                for (int i = 0; i < 4 * 6; i++)
                {
                    order.Add(plan.Playing);
                    plan.Advance(plan.Left, false);
                    plan.Advance(plan.Left, false);
                }
                for (int round = 0; round < 6; round++)
                {
                    CollectionAssert.AreEquivalent(pieces, order.Skip(round * 4).Take(4), $"seed {seed}, round {round}");
                }
                for (int i = 1; i < order.Count; i++)
                {
                    Assert.AreNotEqual(order[i - 1], order[i], $"seed {seed}, piece {i}");
                }
            }
        }

        [Test]
        public void TheOrderAndTheRests_FollowTheSeed()
        {
            string[] pieces = { "a", "b", "c" };
            IEnumerable<string> Run(int seed)
            {
                MusicPlan plan = Plan(seed, pieces);
                plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
                for (int i = 0; i < 9; i++)
                {
                    yield return plan.Playing;
                    plan.Advance(plan.Left, false);
                    yield return plan.Left.ToString("F3");
                    plan.Advance(plan.Left, false);
                }
            }
            CollectionAssert.AreEqual(Run(3).ToList(), Run(3).ToList());
            CollectionAssert.AreNotEqual(Run(3).ToList(), Run(4).ToList());
        }

        [Test]
        public void AHold_StopsThePieceAtOnce_AndARestFollowsIt()
        {
            MusicPlan plan = Plan();
            plan.Advance(MusicPlan.FirstPieceAfterSeconds + 10f, false);
            plan.Advance(0.1f, true);
            Assert.IsNull(plan.Playing);
            Assert.IsFalse(plan.Resting);
            plan.Advance(1000f, true);
            Assert.AreEqual(1, plan.Started, "nothing begins while held");
            plan.Advance(0f, false);
            Assert.IsTrue(plan.Resting);
            Assert.That(plan.Left, Is.InRange(MusicPlan.ShortestRestSeconds, MusicPlan.LongestRestSeconds));
        }

        [Test]
        public void ALoad_EndsARestSoon_AndLetsAPiecePlayOn()
        {
            MusicPlan plan = Plan();
            plan.Advance(MusicPlan.FirstPieceAfterSeconds + 10f, false);
            plan.Loaded();
            Assert.AreEqual(Length - 10f, plan.Left, 0.01f, "the title's piece plays on into the game");

            plan.Advance(plan.Left, false);
            Assert.IsTrue(plan.Resting);
            plan.Loaded();
            Assert.LessOrEqual(plan.Left, MusicPlan.FirstPieceAfterSeconds);
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            Assert.AreEqual(2, plan.Started);
        }

        [Test]
        public void ALoadIntoTheWorld_StartsAPieceWithinTwoSeconds()
        {
            var definitions = AuthoredData.Load();
            var world = GolemFactory.World.SandboxWorld.Compose(definitions, GolemFactory.Tests.World.SandboxSetupTests.LoadReal(),
                GolemFactory.Tests.Data.PlaceableCatalogTests.LoadReal(definitions));
            try
            {
                world.Audio.Update(MusicPlan.FirstPieceAfterSeconds + 0.1f, null, null, 0);
                world.Audio.Update(world.Audio.Music.Left + 0.01f, null, null, 0);
                Assert.IsTrue(world.Audio.Music.Resting);
                string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"music-load-{System.Guid.NewGuid():N}.json");
                try
                {
                    world.SaveTo(path);
                    world.LoadFrom(path);
                }
                finally
                {
                    System.IO.File.Delete(path);
                }
                world.Audio.Update(2f, null, null, 0);
                Assert.AreEqual("music.workshop", world.Audio.Music.Playing);
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void APiece_WaitsForItsStage_AndPlaysBeforeAnyRepeat_WhenItJoins()
        {
            var joinsAt = new Dictionary<string, int> { ["w"] = 0, ["b"] = 1, ["c"] = 2, ["d"] = 3 };
            for (int seed = 0; seed < 20; seed++)
            {
                int stages = 0;
                var plan = new MusicPlan(joinsAt.Keys, _ => Length, seed, piece => joinsAt[piece]) { Stages = () => stages };
                plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
                for (int i = 0; i < 3; i++)
                {
                    Assert.AreEqual("w", plan.Playing, "only the first piece before any stage");
                    plan.Advance(plan.Left, false);
                    plan.Advance(plan.Left, false);
                }
                stages = 1;
                Assert.AreEqual("w", plan.Playing, "a piece playing when a stage is built plays on");
                plan.Advance(plan.Left, false);
                plan.Advance(plan.Left, false);
                Assert.AreEqual("b", plan.Playing, $"seed {seed}: the piece that joined comes next");
                stages = 3;
                plan.Advance(plan.Left, false);
                plan.Advance(plan.Left, false);
                var next = new List<string> { plan.Playing };
                plan.Advance(plan.Left, false);
                plan.Advance(plan.Left, false);
                next.Add(plan.Playing);
                CollectionAssert.AreEquivalent(new[] { "c", "d" }, next, $"seed {seed}: both new pieces before any repeat");
            }
        }

        [Test]
        public void WhileTheLampsAreLit_TheNightPiecePlays_AndAPiecePlayingThenPlaysToItsEnd()
        {
            bool night = false;
            var plan = new MusicPlan(new[] { "w", "b", "n" }, _ => Length, 5, isNight: piece => piece == "n") { Night = () => night };
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            Assert.AreNotEqual("n", plan.Playing, "by day, a day piece");
            string day = plan.Playing;
            night = true;
            plan.Advance(Length - 1f, false);
            Assert.AreEqual(day, plan.Playing, "the lamps coming on don't stop it");
            for (int i = 0; i < 3; i++)
            {
                plan.Advance(plan.Left, false);
                plan.Advance(plan.Left, false);
                Assert.AreEqual("n", plan.Playing, "at night, the night's piece, again after each rest");
            }
            night = false;
            plan.Advance(plan.Left, false);
            plan.Advance(plan.Left, false);
            Assert.AreNotEqual("n", plan.Playing, "by day again, a day piece");
        }

        [Test]
        public void ThePieceThatJoinedWithTheFinale_PlaysFirstAfterIt_EvenAtNight()
        {
            int stages = 3;
            var plan = new MusicPlan(new[] { "w", "n", "t" }, _ => Length, 2, piece => piece == "t" ? 4 : 0, piece => piece == "n")
            {
                Stages = () => stages,
                Night = () => true,
            };
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            Assert.AreEqual("n", plan.Playing);
            stages = 4;
            plan.Advance(1f, true); // the finale has the music
            plan.Advance(0.1f, false);
            Assert.IsTrue(plan.Resting, "a rest follows the finale");
            plan.Advance(plan.Left, false);
            Assert.AreEqual("t", plan.Playing, "the tower's piece, first, though the lamps are lit");
            plan.Advance(plan.Left, false);
            plan.Advance(plan.Left, false);
            Assert.AreEqual("n", plan.Playing, "then the night's again");
        }

        [Test]
        public void Creative_HasEveryPieceFromTheStart()
        {
            var joinsAt = new Dictionary<string, int> { ["w"] = 0, ["b"] = 1, ["c"] = 2, ["d"] = 3 };
            var plan = new MusicPlan(joinsAt.Keys, _ => Length, 3, piece => joinsAt[piece]) { EveryPiece = true };
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            var order = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                order.Add(plan.Playing);
                plan.Advance(plan.Left, false);
                plan.Advance(plan.Left, false);
            }
            CollectionAssert.AreEquivalent(joinsAt.Keys, order);
        }

        [Test]
        public void NoPieceJoinedYet_IsSilence_UntilOneJoins()
        {
            int stages = 0;
            var plan = new MusicPlan(new[] { "b" }, _ => Length, 1, _ => 1) { Stages = () => stages };
            plan.Advance(1000f, false);
            Assert.IsNull(plan.Playing);
            Assert.AreEqual(0, plan.Started);
            stages = 1;
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            Assert.AreEqual("b", plan.Playing, "within a second of joining");
        }

        [Test]
        public void TheWorld_JoinsADayPiece_WithEachOfTheTowersFirstThreeStages()
        {
            var definitions = AuthoredData.Load();
            var world = GolemFactory.World.SandboxWorld.Compose(definitions, GolemFactory.Tests.World.SandboxSetupTests.LoadReal(),
                GolemFactory.Tests.Data.PlaceableCatalogTests.LoadReal(definitions));
            try
            {
                MusicPlan music = world.Audio.Music;
                Assert.AreEqual(4, world.ClockTower.Site.StageCount);
                CollectionAssert.AreEquivalent(new[] { "music.workshop", "music.night" }, music.Pieces.Where(music.HasJoined));
                string[] joined = { "music.belts", "music.waltz", "music.lamps" };
                for (int stage = 1; stage <= 3; stage++)
                {
                    world.ClockTower.Site.RestoreProgress(stage, 0L, false);
                    Assert.IsTrue(music.HasJoined(joined[stage - 1]), $"stage {stage}");
                    Assert.AreEqual(stage + 2, music.Pieces.Count(music.HasJoined), $"stage {stage}, with the night's piece");
                }
                Assert.IsFalse(music.HasJoined("music.tower"), "not before the tower is finished");
                world.ClockTower.Site.RestoreProgress(3, 0L, true);
                world.Finale.TowerFinished();
                Assert.IsFalse(music.HasJoined("music.tower"), "nor while its finale waits to play");
                world.Finale.Restore(false, 0L);
                Assert.IsTrue(music.Pieces.All(music.HasJoined), "the tower's piece joins once the finale has played");
                CollectionAssert.AreEqual(new[] { "music.night" }, world.Audio.Slots.Values.Where(s => s.night).Select(s => s.name));
                Assert.AreEqual(world.Sky.LampsLit, music.Night(), "the night is the lamps'");
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void ACreativeWorld_HasEveryPiece()
        {
            var definitions = AuthoredData.Load();
            var setup = GolemFactory.Tests.World.SandboxSetupTests.LoadReal();
            setup.creativeMode = true;
            var world = GolemFactory.World.SandboxWorld.Compose(definitions, setup,
                GolemFactory.Tests.Data.PlaceableCatalogTests.LoadReal(definitions));
            try
            {
                Assert.IsTrue(world.Audio.Music.Pieces.All(world.Audio.Music.HasJoined));
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void APieceWithNoLengthYet_LastsTheDefault()
        {
            var plan = new MusicPlan(new[] { "music.workshop" }, _ => 0f, 1);
            plan.Advance(MusicPlan.FirstPieceAfterSeconds, false);
            Assert.AreEqual(MusicPlan.DefaultPieceSeconds, plan.Left, 0.001f);
        }

        [Test]
        public void NoPieces_IsSilence()
        {
            var plan = new MusicPlan(new string[0], _ => Length, 1);
            plan.Advance(1000f, false);
            Assert.IsNull(plan.Playing);
            Assert.AreEqual(0, plan.Started);
        }

        [Test]
        public void ALongFrame_StillGoesThroughEachPieceAndRest()
        {
            MusicPlan plan = Plan();
            plan.Advance(MusicPlan.FirstPieceAfterSeconds + Length + MusicPlan.LongestRestSeconds + 1f, false);
            Assert.AreEqual(2, plan.Started);
            Assert.AreEqual("music.workshop", plan.Playing);
        }
    }
}
