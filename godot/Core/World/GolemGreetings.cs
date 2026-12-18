using System;
using System.Collections.Generic;
using GolemFactory.Compat;
using GolemFactory.Golems;

namespace GolemFactory.World
{
    /// <summary>
    /// Who says hello (docs/golem-character-design.md §2): a golem that the player walks up to blinks twice, hops and chirps, once
    /// a visit. Looks and sound only: it reads the factory and changes nothing in it, so a golem never waits to finish a hop.
    /// One that has stopped (red or blue) never greets, and work comes first: a greeting waits for a gap between strokes, and
    /// ends the moment a stroke begins.
    /// </summary>
    public sealed class GolemGreetings
    {
        // --- TUNING -------------------------------------------------------------------------

        /// <summary>How near the player comes, in cells, and how far they go before it's another visit.</summary>
        public const float Reach = 1.5f;
        public const float LeaveReach = 3f;

        /// <summary>The least time between two greetings by one golem, in seconds.</summary>
        public const float CooldownSeconds = 120f;

        /// <summary>From one golem's hello to the next one's, so that a line greets one after another.</summary>
        public const float ApartSeconds = 0.2f;

        /// <summary>How long a golem at work looks for a gap before it gives up.</summary>
        public const float PatienceSeconds = 2f;

        /// <summary>The same for its first program's hello, which then comes as a chirp alone: it belongs to the moment.</summary>
        public const float FirstPatienceSeconds = 0.5f;

        /// <summary>How long it must have had no stroke to make: the one tick between two steps is no gap.</summary>
        public const float GapSeconds = 0.25f;

        // Two blinks, then the hop, with the chirp as it leaves the floor.
        public const float BlinkSeconds = 0.13f;
        public const float SecondBlinkAt = 0.24f;
        public const float HopAt = 0.4f;
        public const float HopSeconds = 0.35f;
        public const float Seconds = HopAt + HopSeconds;

        /// <summary>The hop's height, in cells.</summary>
        public const float HopLift = 0.2f;

        /// <summary>How far above or below its chassis's voice one golem's is, at most, in semitones.</summary>
        public const float PitchSpread = 2.5f;

        // --- The look -----------------------------------------------------------------------

        /// <summary>Whether the eyes are lit, this far into a greeting.</summary>
        public static bool EyesLit(float age) =>
            (age >= 0f && age < BlinkSeconds) || (age >= SecondBlinkAt && age < SecondBlinkAt + BlinkSeconds);

        /// <summary>How far off the floor it is, in cells.</summary>
        public static float LiftAt(float age)
        {
            float t = (age - HopAt) / HopSeconds;
            return t <= 0f || t >= 1f ? 0f : HopLift * 4f * t * (1f - t);
        }

        /// <summary>A golem's own pitch, as a factor: always the same for one golem.</summary>
        public static float PitchOf(string golemId) =>
            (float)Math.Pow(2.0, (GolemHabits.ShareOf(golemId) * 2f - 1f) * PitchSpread / 12f);

        /// <summary>Each chassis's voice, as an audio slot, or null for none.</summary>
        public static string VoiceOf(string chassisName) => chassisName switch
        {
            "ClockworkScavenger" => "voice.scavenger",
            "BrassPresser" => "voice.presser",
            "AetherHauler" => "voice.hauler",
            "MainspringOverclocker" => "voice.overclocker",
            "ZeppelinFreightLoader" => "voice.zeppelin",
            _ => null,
        };

        // --- Who, and when --------------------------------------------------------------------

        private sealed class Visit
        {
            public bool Near;

            /// <summary>It means to greet, has meant to for this long, and has had no stroke to make for this long.</summary>
            public bool Wants;
            public float Waited;
            public float Quiet;

            /// <summary>For its first program, which isn't a visit: the cooldown doesn't hold it, and it speaks even from its work.</summary>
            public bool First;

            /// <summary>When it last greeted, and how long the one it's in has run, or -1.</summary>
            public float Last = float.NegativeInfinity;
            public float Age = -1f;
            public bool Chirped;
        }

        private readonly Dictionary<GolemEntity, Visit> _visits = new Dictionary<GolemEntity, Visit>();
        private readonly List<GolemEntity> _gone = new List<GolemEntity>();
        private float _now;
        private float _lastStart = float.NegativeInfinity;

        /// <summary>A golem chirps: its voice's slot goes with it.</summary>
        public event Action<GolemEntity, string> Chirped;

        /// <summary>How many greetings have begun: for a scenario.</summary>
        public int Begun { get; private set; }

        /// <summary>How far into its greeting a golem is, in seconds, or -1.</summary>
        public float AgeOf(GolemEntity golem) =>
            _visits.Count > 0 && golem != null && _visits.TryGetValue(golem, out Visit visit) ? visit.Age : -1f;

        /// <summary>
        /// A golem has come into the world, built or loaded. If that's beside the player, nobody walked up to it: it
        /// greets the next time they come.
        /// </summary>
        public void Meet(GolemEntity golem)
        {
            if (golem != null)
            {
                _visits[golem] = new Visit { Near = true };
            }
        }

        /// <summary>A load: nobody is in the middle of a hello, and those beside the player have been met.</summary>
        public void Reset(IEnumerable<GolemEntity> golems)
        {
            _visits.Clear();
            foreach (GolemEntity golem in golems)
            {
                Meet(golem);
            }
        }

        /// <summary>It has its first program. It greets as soon as the Workbench is out of the way.</summary>
        public void ComeAlive(GolemEntity golem)
        {
            Visit visit = VisitOf(golem);
            visit.Wants = visit.First = true;
            visit.Waited = visit.Quiet = 0f;
        }

        /// <summary>
        /// Once a frame, in real time. <paramref name="free"/> is false while a screen is up: nobody begins, and
        /// those who want to go on wanting. <paramref name="hidden"/> is asked of a golem's cell.
        /// </summary>
        public void Advance(float seconds, Vector2 player, IReadOnlyList<GolemEntity> golems, GolemEntity carried,
            float tickFraction, bool free, Func<Vector2Int, bool> hidden)
        {
            _now += seconds;
            GolemEntity next = null;
            Visit nextVisit = null;
            for (int i = 0; i < golems.Count; i++)
            {
                GolemEntity golem = golems[i];
                if (golem == null || golem.IsRemoved)
                {
                    continue;
                }
                float dx = golem.Cell.x - player.x, dy = golem.Cell.y - player.y;
                float far = dx * dx + dy * dy;
                if (!_visits.TryGetValue(golem, out Visit visit))
                {
                    if (far > Reach * Reach)
                    {
                        continue;
                    }
                    _visits[golem] = visit = new Visit();
                }
                if (golem == carried)
                {
                    // In the player's hands, and beside them when it's put down: no visit.
                    visit.Near = true;
                    visit.Wants = visit.First = false;
                    visit.Age = -1f;
                    continue;
                }
                Come(visit, far, free && hidden?.Invoke(golem.Cell) != true);
                if (visit.Age < 0f && !visit.Wants)
                {
                    continue;
                }

                bool working = GolemWorkMotion.TryPose(golem, tickFraction, out _);
                bool stopped = GolemMoodRules.IsStopped(golem.Mood);
                // Just unstuck, it's drawn red until its waiting has lasted: no hello under a red badge.
                visit.Quiet = stopped ? -GolemMoodRules.WaitingDwellSeconds : working ? 0f : visit.Quiet + seconds;
                if (visit.Age >= 0f)
                {
                    Continue(golem, visit, seconds, working || stopped);
                }
                else if (free)
                {
                    visit.Waited += seconds;
                    if (visit.Waited > (visit.First ? FirstPatienceSeconds : PatienceSeconds))
                    {
                        // Its first program's hello comes all the same, in its voice alone.
                        if (visit.First && !stopped)
                        {
                            visit.Last = _now;
                            Chirp(golem);
                        }
                        visit.Wants = visit.First = false;
                    }
                    else if (visit.Quiet >= GapSeconds && (nextVisit == null || visit.Waited > nextVisit.Waited))
                    {
                        next = golem;
                        nextVisit = visit;
                    }
                }
            }
            if (next != null && _now - _lastStart >= ApartSeconds)
            {
                nextVisit.Wants = nextVisit.First = nextVisit.Chirped = false;
                nextVisit.Age = 0f;
                nextVisit.Last = _lastStart = _now;
                Begun++;
            }
            Forget();
        }

        private void Come(Visit visit, float far, bool seen)
        {
            if (visit.Near)
            {
                if (far > LeaveReach * LeaveReach)
                {
                    visit.Near = false;
                    visit.Wants &= visit.First;
                }
                return;
            }
            if (far <= Reach * Reach && seen)
            {
                visit.Near = true;
                if (_now - visit.Last >= CooldownSeconds && !visit.Wants)
                {
                    visit.Wants = true;
                    visit.Waited = 0f;
                    visit.Quiet = GapSeconds; // one that stands idle already needn't prove it
                }
            }
        }

        private void Continue(GolemEntity golem, Visit visit, float seconds, bool cut)
        {
            visit.Age += seconds;
            if (cut || visit.Age >= Seconds)
            {
                visit.Age = -1f;
            }
            else if (visit.Age >= HopAt && !visit.Chirped)
            {
                visit.Chirped = true;
                Chirp(golem);
            }
        }

        private void Chirp(GolemEntity golem)
        {
            string voice = VoiceOf(golem.Program?.chassis?.name);
            if (voice != null)
            {
                Chirped?.Invoke(golem, voice);
            }
        }

        private Visit VisitOf(GolemEntity golem)
        {
            if (!_visits.TryGetValue(golem, out Visit visit))
            {
                _visits[golem] = visit = new Visit();
            }
            return visit;
        }

        /// <summary>Those that have left the world.</summary>
        private void Forget()
        {
            foreach (GolemEntity golem in _visits.Keys)
            {
                if (golem.IsRemoved)
                {
                    _gone.Add(golem);
                }
            }
            foreach (GolemEntity golem in _gone)
            {
                _visits.Remove(golem);
            }
            _gone.Clear();
        }
    }
}
