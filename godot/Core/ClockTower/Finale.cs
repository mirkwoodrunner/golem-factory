using System;
using GolemFactory.Audio;
using GolemFactory.Compat;
using GolemFactory.Player;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.ClockTower
{
    /// <summary>
    /// What finishing the Clock Tower plays (docs/finale-design.md): the camera at the tower, the last stage shown, the
    /// hands swept on to 8 in the evening, and eight strokes that light the city ring by ring while the camera draws
    /// back. Then a paper lantern for each golem rises from the square, and a card says what the factory has done, until
    /// the player closes it. In real seconds, with the factory running throughout. Looks only: no rule reads it, and it moves the
    /// city's hour once.
    ///
    /// <para>
    /// It's a full screen to <see cref="ScreenCoordinator"/>, so the player stands still, the HUD hides and no other key
    /// does anything. It waits for any other screen to close. Only a key held down skips it, and then to the card.
    /// </para>
    ///
    /// <para>
    /// The player can watch it again. That borrows the light, the tower's hands and the city's windows, and gives them
    /// back: the city's time goes on as if it weren't playing.
    /// </para>
    /// </summary>
    public sealed class Finale : IClosableScreen
    {
        // Seconds from its start (§1).
        public const float RevealAt = CameraDirector.TowerGlideInSeconds + CameraDirector.TowerRevealAt;
        public const float SweepAt = 3.5f;
        public const float StrikeAt = 7.5f;
        public const float SecondsAStroke = 1f;
        public const int Strokes = 8;
        public const float StruckAt = StrikeAt + Strokes * SecondsAStroke;
        public const float LanternsAt = StruckAt;
        public const float CardAt = 22f;

        /// <summary>How long the card takes to come up. Until it has, no key or click closes it.</summary>
        public const float CardFadeSeconds = 0.5f;

        /// <summary>Watched again, the hands go back to noon first, and at the end the light goes back to the hour it is.</summary>
        public const float RewindSeconds = 1.2f;

        /// <summary>When its music starts, with the hands, and how long that is. It ends under the card.</summary>
        public const float MusicAt = SweepAt;
        public const float MusicSeconds = 28f;

        /// <summary>How long the lanterns take to go out when it's over.</summary>
        private const float LanternsOutSeconds = 0.8f;

        /// <summary>The hour the hands sweep to, and the one the long night ends at.</summary>
        public const int StrikeHour = 20;
        public const int MorningHour = 8;

        /// <summary>From this hour until <see cref="StrikeHour"/> the hands sweep. Outside it, it's night already, with enough left.</summary>
        public const int SweepFromHour = 4;

        /// <summary>The view at the tower, and drawn back over the city: farther out than the player can zoom.</summary>
        public const float NearSize = 10f;
        public const float FarSize = 21f;

        public const float SkipSeconds = 1f;
        public const float SkipEmptiesInSeconds = 0.25f;

        /// <summary>When the way to skip it is shown to a player who hasn't touched the key.</summary>
        public const float SkipShownAt = 2f;

        /// <summary>How often a ring goes dark when the long night is over.</summary>
        private const float DouseSeconds = 0.5f;

        private readonly CameraDirector _camera;
        private readonly WorldSky _sky;
        private readonly CityLights _lights;
        private readonly MotionPreference _motion;
        private readonly Action<string> _play;
        private readonly Action<string> _fadeOut;
        private readonly Func<int> _golems;
        private float _musicLeft;

        private bool _skipReady;
        private bool _swept;
        private bool _scored;
        private long _from, _to, _clock;
        private float _untilDouse;
        private bool _lanternsUp;

        // Watched again: the light it started in and the city's rings then, and at the end the way back.
        private float _lookFrom;
        private int _ringsBefore;
        private bool _returning;
        private float _returned;

        public Finale(ClockTowerStageDefinition lastStage, CameraDirector camera, WorldSky sky, CityLights lights, MotionPreference motion,
            Action<string> play, Action<string> fadeOut, Func<int> golems)
        {
            _camera = camera;
            StageBanner = TowerBanner.Text(lastStage?.stageNumber ?? 0, lastStage?.stageName);
            _sky = sky;
            _lights = lights;
            _motion = motion;
            _play = play;
            _fadeOut = fadeOut;
            _golems = golems;
        }

        /// <summary>The tower is finished and the finale hasn't played to its end. Saved, so a load in the middle plays it.</summary>
        public bool Due { get; private set; }

        /// <summary>From its start until the card is closed.</summary>
        public bool Playing { get; private set; }

        /// <summary>The player asked to see it again.</summary>
        public bool Replaying { get; private set; }

        public bool IsOpen => Playing;

        /// <summary>Real seconds since it began.</summary>
        public float Seconds { get; private set; }

        /// <summary>The strokes struck so far.</summary>
        public int Struck { get; private set; }

        /// <summary>The city's time, in ticks, when the night the whole city stays up for is over. 0 with none.</summary>
        public long LongNightUntil { get; private set; }

        /// <summary>The tower still wears the stage before: the finale hasn't shown the last one.</summary>
        public bool HoldsTower => Playing ? Seconds < RevealAt : Due;

        /// <summary>The last stage's windows wait for the first stroke.</summary>
        public bool HoldsCity => Due && Struck == 0;

        /// <summary>The last stage's banner is up.</summary>
        public bool ShowsStage => Playing && Seconds >= RevealAt && Seconds < SweepAt + 1f;

        /// <summary>The card is up.</summary>
        public bool ShowsCard { get; private set; }

        /// <summary>How far the card has come up, 0 to 1, and whether it can be closed yet.</summary>
        public float CardLight => ShowsCard ? Mathf.Clamp((Seconds - CardAt) / CardFadeSeconds, 0f, 1f) : 0f;
        public bool CardReady => CardLight >= 1f;

        /// <summary>How many lanterns rise: the golems on the floor as the first is let go.</summary>
        public int Lanterns { get; private set; }

        /// <summary>Real seconds since the first lantern was let go.</summary>
        public float LanternSeconds { get; private set; }

        /// <summary>How brightly they all burn, 0 to 1: they go out together when it's over, before the camera is home.</summary>
        public float LanternLight { get; private set; }

        /// <summary>It has the music to itself: the factory's own layers rest until its piece is over.</summary>
        public bool HasTheMusic => (Playing && !ShowsCard) || _musicLeft > 0f;

        /// <summary>"Stage 4 complete · The Chronometer".</summary>
        public string StageBanner { get; }

        /// <summary>The player's key is down. Set every frame by the node that reads it.</summary>
        public bool SkipHeld { get; set; }

        /// <summary>How full the skip's circle is, 0 to 1.</summary>
        public float SkipFill { get; private set; }

        public bool ShowsSkip => Playing && !ShowsCard && (Seconds >= SkipShownAt || SkipFill > 0f);

        /// <summary>The last stage was completed in play.</summary>
        public void TowerFinished() => Due = true;

        /// <summary>Plays it again, from the card or from the Ledger. Not while it still has to play, or is playing.</summary>
        public void WatchAgain()
        {
            if (Due || (Playing && !ShowsCard))
            {
                return;
            }
            float look = _sky.LookHour ?? (_sky.AlwaysDay ? DayCycle.Noon : _sky.Hour);
            CloseCard();
            StopMusic();
            Replaying = true;
            Begin();
            _lookFrom = look;
        }

        /// <summary>The card's Keep building: back to the player and the hour it is.</summary>
        public void CloseCard()
        {
            if (ShowsCard)
            {
                End();
            }
        }

        /// <summary>One frame, in real seconds.</summary>
        /// <param name="clock">The factory's tick, which the city's time is counted on.</param>
        /// <param name="free">Nothing else has the screen.</param>
        public void Advance(float seconds, long clock, bool free)
        {
            _clock = clock;
            _musicLeft = Math.Max(0f, _musicLeft - seconds);
            if (LanternLight > 0f)
            {
                LanternSeconds += seconds;
                LanternLight = _lanternsUp ? 1f : Math.Max(0f, LanternLight - seconds / LanternsOutSeconds);
            }
            if (_returning)
            {
                Return(seconds);
            }
            if (Due && !Playing && free)
            {
                Begin();
            }
            else if (Playing)
            {
                Seconds += seconds;
                if (ShowsCard)
                {
                    if (!Replaying)
                    {
                        AdvanceMorning(seconds); // the card can be left up all night
                    }
                    return;
                }
                if (AdvanceSkip(seconds))
                {
                    Skip(clock);
                    return;
                }
                Play(clock);
                if (Seconds >= CardAt)
                {
                    ShowCard();
                }
            }
            else
            {
                AdvanceMorning(seconds);
            }
        }

        private void Begin()
        {
            Playing = true;
            Seconds = 0f;
            Struck = 0;
            SkipFill = 0f;
            _skipReady = false;
            _swept = false;
            _scored = false;
            _lanternsUp = false;
            _returning = false;
            _from = -1;
            _ringsBefore = _lights?.RingsLit ?? 0;
            _camera.BeginFinale(NearSize);
            _play(AudioRules.TowerFanfare);
        }

        private void Play(long clock)
        {
            if (!_scored && Seconds >= MusicAt)
            {
                _scored = true;
                _musicLeft = MusicSeconds;
                _play(AudioRules.FinaleMusic);
            }
            if (Replaying && Seconds < SweepAt)
            {
                Rewind();
            }
            if (Seconds >= SweepAt)
            {
                Sweep((Seconds - SweepAt) / (StrikeAt - SweepAt), clock);
            }
            int strokes = Seconds < StrikeAt ? 0 : Math.Min(Strokes, (int)((Seconds - StrikeAt) / SecondsAStroke) + 1);
            if (strokes > Struck)
            {
                Strike(strokes);
                _play(AudioRules.TowerStroke);
            }
            if (Struck > 0)
            {
                float out01 = _motion.CameraGlides ? Smooth((Seconds - StrikeAt) / (StruckAt - StrikeAt)) : 1f;
                _camera.HeldSize = Mathf.Lerp(NearSize, FarSize, out01);
            }
            if (!_lanternsUp && Seconds >= LanternsAt)
            {
                LetLanternsGo();
            }
        }

        private void LetLanternsGo()
        {
            _lanternsUp = true;
            Lanterns = _golems();
            LanternSeconds = 0f;
            LanternLight = 1f;
        }

        // Back to noon, whatever the hour, with the one night's windows out: the show starts by day every time.
        private void Rewind()
        {
            float share = _motion.Reduced ? 1f : Mathf.Clamp(Seconds / RewindSeconds, 0f, 1f);
            _sky.HandsFollowLook = true;
            _sky.LookHour = Toward(_lookFrom, DayCycle.Noon, Smooth(share));
            _lights?.LightRings((int)Math.Ceiling(_ringsBefore * (1f - share)));
        }

        // And at the end to the light it is by then, with the hands.
        private void Return(float seconds)
        {
            _returned += seconds;
            float to = _sky.AlwaysDay ? DayCycle.Noon : _sky.Hour;
            float share = _motion.Reduced ? 1f : Mathf.Clamp(_returned / RewindSeconds, 0f, 1f);
            _sky.LookHour = Toward(StrikeHour, to, Smooth(share));
            if (share >= 1f)
            {
                _returning = false;
                _sky.LookHour = null;
                _sky.HandsFollowLook = false;
            }
        }

        // The shorter way round the clock from one hour to another.
        private static float Toward(float from, float to, float share)
        {
            float way = (to - from + 36f) % 24f - 12f;
            return (from + way * share + 24f) % 24f;
        }

        private void Strike(int strokes)
        {
            if (Struck == 0 && !Replaying)
            {
                LongNightUntil = DayCycle.NextAt(_sky.Ticks, MorningHour);
            }
            Struck = strokes;
            _lights?.LightRings(_motion.Reduced ? CityLights.Rings : strokes * CityLights.Rings / Strokes);
        }

        // The hands and the light go together. With the setting that keeps it day, the light starts from noon.
        private void Sweep(float share, long clock)
        {
            if (_swept)
            {
                return;
            }
            if (_from < 0)
            {
                _from = _sky.Ticks;
                float hour = _sky.Hour;
                _to = !Replaying && hour >= SweepFromHour && hour < StrikeHour ? DayCycle.NextAt(_from, StrikeHour) : _from;
            }
            float left = 1f - Mathf.Clamp(share, 0f, 1f);
            float done = _motion.Reduced ? 1f : 1f - left * left * left; // fast at first, so the dusk has most of the time
            if (_to > _from)
            {
                _sky.Restore(_from + (long)((_to - _from) * (double)done), clock);
            }
            if (_sky.AlwaysDay || Replaying)
            {
                _sky.HandsFollowLook = Replaying;
                _sky.LookHour = Mathf.Lerp(DayCycle.Noon, StrikeHour, done);
            }
            _swept = done >= 1f;
        }

        // Full circle: true. The key has to come up once first, as the one that closed the last screen may still be down.
        private bool AdvanceSkip(float seconds)
        {
            _skipReady |= !SkipHeld;
            bool held = SkipHeld && _skipReady;
            SkipFill = Mathf.Clamp(SkipFill + (held ? seconds / SkipSeconds : -seconds / SkipEmptiesInSeconds), 0f, 1f);
            return SkipFill >= 1f;
        }

        /// <summary>Straight to the card, with everything as it would have been: the tower, the hour, the city and the lanterns.</summary>
        private void Skip(long clock)
        {
            Seconds = CardAt;
            Sweep(1f, clock);
            if (Struck < Strokes)
            {
                Strike(Strokes);
            }
            _camera.HeldSize = FarSize;
            if (!_lanternsUp)
            {
                LetLanternsGo();
            }
            StopMusic();
            ShowCard();
        }

        // It has played, so a save from here on doesn't play it.
        private void ShowCard()
        {
            ShowsCard = true;
            Due = false;
            SkipFill = 0f;
        }

        private void StopMusic()
        {
            if (_musicLeft > 0f)
            {
                _musicLeft = 0f;
                _fadeOut(AudioRules.FinaleMusic);
            }
        }

        private void End()
        {
            if (Replaying)
            {
                _lights?.LightRings(_ringsBefore);
            }
            _returning = _sky.LookHour != null;
            _returned = 0f;
            Playing = false;
            Replaying = false;
            ShowsCard = false;
            SkipFill = 0f;
            _lanternsUp = false;
            _camera.EndFinale();
        }

        // At 8 in the morning the city goes back to what the player has lit, the farthest first.
        private void AdvanceMorning(float seconds)
        {
            if (_lights == null || _lights.RingsLit == 0 || _sky.Ticks < LongNightUntil)
            {
                return;
            }
            LongNightUntil = 0;
            _untilDouse -= seconds;
            if (_untilDouse <= 0f)
            {
                _untilDouse = DouseSeconds;
                _lights.LightRings(_motion.Reduced ? 0 : _lights.RingsLit - 1);
            }
        }

        /// <summary>Another screen opened over it. None can by key, but if one does, it ends as a skip does.</summary>
        public void Close()
        {
            if (Playing && !ShowsCard)
            {
                Skip(_clock);
            }
            CloseCard();
        }

        /// <summary>A save's: whether it still has to play, and until when the city stays up. The city's time is restored first.</summary>
        public void Restore(bool due, long longNightUntil)
        {
            if (Playing)
            {
                End();
            }
            StopMusic();
            LanternLight = 0f;
            _returning = false;
            _sky.LookHour = null;
            _sky.HandsFollowLook = false;
            Due = due;
            Struck = 0;
            // One that still has to play lights the city itself, whatever stroke the save was made at.
            LongNightUntil = !due && longNightUntil > _sky.Ticks ? longNightUntil : 0;
            _lights?.LightRings(LongNightUntil > 0 ? CityLights.Rings : 0);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
