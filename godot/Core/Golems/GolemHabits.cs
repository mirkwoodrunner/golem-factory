using System;
using GolemFactory.Compat;
using GolemFactory.World;

namespace GolemFactory.Golems
{
    /// <summary>
    /// What makes one golem stand unlike another (docs/golem-character-design.md §1): a rhythm of its own to breathe and blink
    /// in, and a small habit that its chassis has while it waits. Looks only: nothing here is state, nothing reads it but the view, and
    /// a golem that has stopped has neither habit nor breath, so red and blue stay dead still.
    /// </summary>
    public static class GolemHabits
    {
        public enum Habit
        {
            None,

            /// <summary>The Scavenger: leans one way, then the other.</summary>
            LookRound,

            /// <summary>The Brass Presser: sinks, with a puff from its chimney.</summary>
            Sigh,

            /// <summary>The Aether-Hauler: back and forth on its treads.</summary>
            Roll,

            /// <summary>The Overclocker: a spring with nothing to drive.</summary>
            Shiver,

            /// <summary>The Zeppelin: off the floor for a moment.</summary>
            Float,
        }

        /// <summary>How long a habit takes, in seconds.</summary>
        public const float Seconds = 1.4f;

        /// <summary>From one to the next. <b>TUNING.</b></summary>
        public const float GapLeast = 8f;
        public const float GapMost = 20f;

        /// <summary>How much faster or slower than the rest a golem breathes and blinks, at most.</summary>
        public const float PaceSpread = 0.1f;

        // Sizes in cells and radians. A golem at the usual zoom is drawn at half its size, so a pixel of movement can't be seen.
        private const float Lean = 0.13f;
        private const float Sink = 0.08f;
        private const float RollReach = 0.10f;
        private const float ShiverReach = 0.035f;
        private const float ShiverSeconds = 0.6f;
        private const float FloatLift = 0.14f;

        // A habit falls somewhere in each slot of this length, so that two in a row are GapLeast to GapMost apart.
        private const float Slot = (GapLeast + GapMost) / 2f;
        private const float Jitter = (GapMost - GapLeast) / 2f;

        /// <summary>How the body is moved for a habit, over its breathing. At rest, all 0.</summary>
        public readonly struct Pose
        {
            public readonly Habit Habit;

            /// <summary>Sideways on the screen, in cells, and the lean, in radians.</summary>
            public readonly float Shift;
            public readonly float Skew;

            /// <summary>Along its facing, in cells.</summary>
            public readonly float Forward;

            public readonly float Lift;

            /// <summary>How much shorter it stands, as a share of its height.</summary>
            public readonly float Sink;

            public Pose(Habit habit, float shift = 0f, float skew = 0f, float forward = 0f, float lift = 0f, float sink = 0f)
            {
                Habit = habit;
                Shift = shift;
                Skew = skew;
                Forward = forward;
                Lift = lift;
                Sink = sink;
            }
        }

        public static Habit HabitOf(string chassisName) => chassisName switch
        {
            "ClockworkScavenger" => Habit.LookRound,
            "BrassPresser" => Habit.Sigh,
            "AetherHauler" => Habit.Roll,
            "MainspringOverclocker" => Habit.Shiver,
            "ZeppelinFreightLoader" => Habit.Float,
            _ => Habit.None,
        };

        /// <summary>Only a golem with nothing to do. One at work moves already, and one that has stopped must stand still.</summary>
        public static bool Has(GolemMood mood) => mood == GolemMood.Waiting || mood == GolemMood.Unprogrammed;

        /// <summary>A number that is always the same for one golem. Not <c>string.GetHashCode</c>, which differs from run to run.</summary>
        public static uint SeedOf(string golemId)
        {
            uint hash = 2166136261;
            foreach (char c in golemId ?? "")
            {
                hash = (hash ^ c) * 16777619;
            }
            return Mix(hash);
        }

        /// <summary>A golem's own time, <paramref name="seconds"/> after its picture was made: its own start, at its own pace.</summary>
        public static float OwnTime(uint seed, float seconds) =>
            Share(seed, 1) * Slot + seconds * (1f + PaceSpread * (2f * Share(seed, 2) - 1f));

        /// <summary>When the habit of slot <paramref name="slot"/> starts, in the golem's own time.</summary>
        public static float StartOf(uint seed, int slot) => slot * Slot + Share(Mix(seed + (uint)slot), 3) * Jitter;

        /// <summary>
        /// The habit at <paramref name="ownTime"/>, for a golem that has had nothing to do for <paramref name="held"/>
        /// seconds. One that was due before then isn't taken up halfway.
        /// </summary>
        public static Pose PoseAt(Habit habit, uint seed, float ownTime, float held)
        {
            float age = ownTime - StartOf(seed, (int)Math.Floor(ownTime / Slot));
            if (habit == Habit.None || age < 0f || age >= Seconds || age > held)
            {
                return default;
            }
            float t = age / Seconds;
            float rise = Mathf.Sin(t * Mathf.PI);      // up, and back
            float sway = Mathf.Sin(t * 2f * Mathf.PI); // one way, then the other
            switch (habit)
            {
                case Habit.LookRound:
                    return new Pose(habit, skew: Lean * sway);
                case Habit.Sigh:
                    return new Pose(habit, sink: Sink * rise);
                case Habit.Roll:
                    return new Pose(habit, forward: RollReach * sway);
                case Habit.Shiver:
                    float left = Mathf.Clamp01(1f - age / ShiverSeconds);
                    return new Pose(habit, shift: ShiverReach * left * ((int)(age * 24f) % 2 == 0 ? 1f : -1f));
                default:
                    return new Pose(habit, lift: FloatLift * rise);
            }
        }

        /// <summary>The Presser's chimney, from the middle of its feet to its top, in art pixels (y up), as its pictures draw it.</summary>
        public static Vector2 Chimney(Facing facing) =>
            new Vector2(facing == Facing.East ? -5f : facing == Facing.West ? 4f : -1f, 67f);

        /// <summary>Where a golem falls between the least and the most of something, 0 to 1: always the same for one golem.</summary>
        public static float ShareOf(string golemId) => Share(SeedOf(golemId), 4);

        private static float Share(uint seed, uint salt) => Mix(seed + salt * 0x9E3779B9u) / 4294967296f;

        private static uint Mix(uint x)
        {
            x ^= x >> 16;
            x *= 0x85EBCA6B;
            x ^= x >> 13;
            x *= 0xC2B2AE35;
            return x ^ (x >> 16);
        }
    }
}
