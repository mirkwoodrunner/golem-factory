namespace GolemFactory.Simulation
{
    // Presentation-side formatting for the simulation clock. Engine-free static so it is
    // unit-testable without a scene, the same math/state split GridCoordinateConverter,
    // WorkbenchDiagnostics and StallDiagnostics already use.
    //
    // Nothing here reads or mutates the clock -- SimulationClock stays the single source of
    // truth for tick advancement; this only decides how that state is worded.
    public static class ClockReadout
    {
        // The speeds the control bar offers. 1x is the authored TicksPerSecond; the rest are
        // multipliers on it, matching SimulationClock.Speed's meaning.
        public static readonly float[] SpeedPresets = { 0.5f, 1f, 2f, 4f };

        // Ticks are the unit golem programs are authored in (durationTicks, Interval triggers),
        // so the raw counter is genuinely useful to a player debugging a cycle -- but a bare
        // long is unreadable past a few thousand, hence the grouping separator.
        public static string FormatTick(long tick)
        {
            if (tick < 0)
            {
                tick = 0;
            }

            return tick.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Trailing ".0" on whole multipliers reads as noise on a HUD that updates every frame.
        public static string FormatSpeed(float speed)
        {
            if (speed < 0f)
            {
                speed = 0f;
            }

            bool isWhole = speed == (long)speed;
            string number = isWhole
                ? ((long)speed).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return number + "x";
        }

        /// <summary>
        /// The factory's own time, "3:42:10": how long it has run at 1x. It goes by faster at 4x and
        /// stands still while paused. Hours are uncapped.
        /// </summary>
        public static string FormatTime(long tick, float ticksPerSecond)
        {
            long seconds = Seconds(tick, ticksPerSecond);
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}",
                seconds / 3600, seconds / 60 % 60, seconds % 60);
        }

        /// <summary>What the clock says beside its face. Paused is a state the player chose, so it's stated plainly.</summary>
        public static string Describe(ClockState state, long tick, float ticksPerSecond) =>
            state == ClockState.Paused ? "Paused" : FormatTime(tick, ticksPerSecond);

        /// <summary>
        /// "Tick 133,300 · 10 a second", for a player timing a program. The rate is the effective one:
        /// 2x of 10 a second is 20.
        /// </summary>
        public static string DescribeTick(ClockState state, long tick, float ticksPerSecond, float speed) =>
            "Tick " + FormatTick(tick) + " · " + (state == ClockState.Paused
                ? "paused"
                : (ticksPerSecond * speed).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " a second");

        /// <summary>The long hand's place, in turns clockwise from 12: once round a minute, a step each second.</summary>
        public static float LongHandTurn(long tick, float ticksPerSecond) => Seconds(tick, ticksPerSecond) % 60 / 60f;

        /// <summary>The short hand's place, in turns clockwise from 12: once round an hour.</summary>
        public static float ShortHandTurn(long tick, float ticksPerSecond) => Seconds(tick, ticksPerSecond) % 3600 / 3600f;

        /// <summary>The factory's time in whole seconds. In doubles: a tick count outgrows a float long before a save does.</summary>
        public static long Seconds(long tick, float ticksPerSecond) =>
            tick <= 0 || ticksPerSecond <= 0f ? 0 : (long)(tick / (double)ticksPerSecond);

        // Which preset a Play/Pause-independent speed corresponds to, so the bar can show the
        // active one selected. Returns -1 when the clock is on a speed no button offers (a
        // bootstrap or a test may set any value), rather than falsely highlighting the nearest.
        public static int IndexOfSpeed(float speed)
        {
            for (int i = 0; i < SpeedPresets.Length; i++)
            {
                if (SpeedPresets[i] == speed)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
