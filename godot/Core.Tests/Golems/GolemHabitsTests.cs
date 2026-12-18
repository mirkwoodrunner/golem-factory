using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Golems;
using GolemFactory.World;
using NUnit.Framework;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>A golem's own rhythm, and its chassis's habit while it waits (docs/golem-character-design.md §1).</summary>
    public class GolemHabitsTests
    {
        private const float Frame = 1f / 60f;

        private static readonly GolemHabits.Habit[] All =
            Enum.GetValues(typeof(GolemHabits.Habit)).Cast<GolemHabits.Habit>().Where(h => h != GolemHabits.Habit.None).ToArray();

        private static uint Seed(int number) => GolemHabits.SeedOf($"PlayerGolem-{number:000}");

        [Test]
        public void EveryChassis_HasAHabitOfItsOwn()
        {
            var seen = AuthoredData.Load().Chassis.Keys.Select(GolemHabits.HabitOf).ToList();
            CollectionAssert.DoesNotContain(seen, GolemHabits.Habit.None);
            CollectionAssert.AllItemsAreUnique(seen);
            Assert.AreEqual(GolemHabits.Habit.None, GolemHabits.HabitOf(null));
        }

        [Test]
        public void OnlyAGolemWithNothingToDo_HasOne()
        {
            foreach (GolemMood mood in Enum.GetValues(typeof(GolemMood)))
            {
                Assert.AreEqual(mood is GolemMood.Waiting or GolemMood.Unprogrammed, GolemHabits.Has(mood), mood.ToString());
            }
        }

        [Test]
        public void AGolemsRhythm_IsItsOwn_AndAlwaysTheSame()
        {
            Assert.AreEqual(GolemHabits.OwnTime(Seed(4), 10f), GolemHabits.OwnTime(Seed(4), 10f));
            Assert.AreEqual(2231242742u, GolemHabits.SeedOf("PlayerGolem-004"), "the same from run to run");
            var starts = Enumerable.Range(1, 112).Select(n => GolemHabits.OwnTime(Seed(n), 0f)).ToList();
            // Spread over a whole blink, so no tenth of it has more than a fifth of the golems.
            float cycle = GolemFrames.IdleRestSeconds + GolemFrames.IdleLitSeconds;
            Assert.Less(starts.GroupBy(t => (int)(t % cycle / cycle * 10f)).Max(g => g.Count()), 112 / 5);
            foreach (int n in Enumerable.Range(1, 112))
            {
                float pace = (GolemHabits.OwnTime(Seed(n), 100f) - GolemHabits.OwnTime(Seed(n), 0f)) / 100f;
                Assert.That(pace, Is.InRange(1f - GolemHabits.PaceSpread - 0.001f, 1f + GolemHabits.PaceSpread + 0.001f));
            }
        }

        [Test]
        public void TwoHabitsInARow_AreEightToTwentySecondsApart()
        {
            var gaps = new List<float>();
            foreach (int n in Enumerable.Range(1, 30))
            {
                for (int slot = 0; slot < 30; slot++)
                {
                    gaps.Add(GolemHabits.StartOf(Seed(n), slot + 1) - GolemHabits.StartOf(Seed(n), slot));
                }
            }
            Assert.That(gaps.Min(), Is.InRange(GolemHabits.GapLeast, GolemHabits.GapLeast + 2f));
            Assert.That(gaps.Max(), Is.InRange(GolemHabits.GapMost - 2f, GolemHabits.GapMost));
        }

        [Test]
        public void AHabit_PlaysWhenItsDue_AndBeginsAndEndsAtRest([ValueSource(nameof(All))] GolemHabits.Habit habit)
        {
            uint seed = Seed(7);
            float start = GolemHabits.StartOf(seed, 3);
            Assert.AreEqual(GolemHabits.Habit.None, GolemHabits.PoseAt(habit, seed, start - 0.01f, 99f).Habit);
            Assert.AreEqual(GolemHabits.Habit.None, GolemHabits.PoseAt(habit, seed, start + GolemHabits.Seconds + 0.01f, 99f).Habit);
            float most = 0f, before = 0f, jump = 0f;
            for (float t = 0.001f; t < GolemHabits.Seconds; t += Frame)
            {
                GolemHabits.Pose pose = GolemHabits.PoseAt(habit, seed, start + t, 99f);
                Assert.AreEqual(habit, pose.Habit);
                float moved = Moved(pose);
                most = Math.Max(most, Math.Abs(moved));
                jump = Math.Max(jump, Math.Abs(moved - before));
                before = moved;
            }
            Assert.That(most, Is.InRange(0.03f, 0.16f), "enough to see, and no more");
            Assert.Less(Math.Abs(before), 0.02f, "back at rest");
            if (habit != GolemHabits.Habit.Shiver)
            {
                Assert.Less(jump, 0.02f, "with no jump");
            }
        }

        private static float Moved(GolemHabits.Pose p) => p.Shift + p.Skew + p.Forward + p.Lift + p.Sink;

        [Test]
        public void AHabitThatWasDueBeforeItHadNothingToDo_IsntTakenUpHalfway()
        {
            uint seed = Seed(7);
            float middle = GolemHabits.StartOf(seed, 3) + 0.7f;
            Assert.AreEqual(GolemHabits.Habit.None, GolemHabits.PoseAt(GolemHabits.Habit.Float, seed, middle, 0.5f).Habit);
            Assert.AreEqual(GolemHabits.Habit.Float, GolemHabits.PoseAt(GolemHabits.Habit.Float, seed, middle, 0.8f).Habit);
        }

        [Test]
        public void TheChimney_IsOverThePressersFeet_WhicheverWayItFaces()
        {
            foreach (Facing facing in Enum.GetValues(typeof(Facing)))
            {
                Assert.That(Math.Abs(GolemHabits.Chimney(facing).x), Is.LessThanOrEqualTo(5f));
            }
        }
    }
}
