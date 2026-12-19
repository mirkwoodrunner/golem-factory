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
