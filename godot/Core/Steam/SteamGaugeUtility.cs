using System.Globalization;

namespace GolemFactory.Steam
{
    /// <summary>
    /// One boiler gauge reading, already resolved to the three numbers §8 asks for, and how far
    /// round the dial its needle stands.
    /// </summary>
    public readonly struct SteamGaugeReading
    {
        public SteamGaugeReading(
            int cokeStock, int poweredGolems, int burnPerMinute,
            bool hasCountdown, int secondsRemaining, bool isLow, float fill)
        {
            CokeStock = cokeStock;
            PoweredGolems = poweredGolems;
            BurnPerMinute = burnPerMinute;
            HasCountdown = hasCountdown;
            SecondsRemaining = secondsRemaining;
            IsLow = isLow;
            Fill = fill;
        }

        public int CokeStock { get; }
        public int PoweredGolems { get; }

        /// <summary>Coke per minute at the CURRENT powered-golem count.</summary>
        public int BurnPerMinute { get; }

        /// <summary>
        /// False when nothing is drawing steam. An idle boiler burns nothing (§3.1), so its
        /// countdown is genuinely infinite -- and printing "999:59 left" or a bare "0:00" would
        /// both be lies about a factory that is simply not running yet.
        /// </summary>
        public bool HasCountdown { get; }

        /// <summary>Whole seconds until the Coke runs out. Meaningless unless HasCountdown.</summary>
        public int SecondsRemaining { get; }

        /// <summary>§8's "alert at 25 %". See <see cref="SteamGaugeUtility.LowFuelNumerator"/>.</summary>
        public bool IsLow { get; }

        /// <summary>
        /// The Coke held over the most there has been, 0 to 1: what <see cref="IsLow"/> measures too, so
        /// the needle enters the dial's painted quarter exactly when the alert fires.
        /// </summary>
        public float Fill { get; }

        /// <summary>The fires went out: the boilers have held Coke, and none is left.</summary>
        public bool IsOut => CokeStock == 0 && IsLow;
    }

    // The fuel gauge (docs/progression-design.md §8, and §3.1's "the countdown responds live to
    // every golem placed"). §12's self-assessment is explicit that this is not polish: cut the
    // legibility surfaces and "the economy becomes invisible and this point fails" -- steam is
    // ~41 % of the endgame factory, and a running cost the player cannot see is a running cost
    // they cannot plan against.
    //
    // Pure and engine-free, beside a thin view (HudSteamDial), the same split
    // BufferTrendUtility/StallDiagnostics already use: the arithmetic is
    // unit-tested without a scene and the node only paints the result.
    public static class SteamGaugeUtility
    {
        /// <summary>
        /// 3 Coke/min per working golem (G10; §3.1 had 6). Derived here from the tick constant
        /// rather than restated as a literal, so a retune of the burn rate can never leave the
        /// gauge quoting the old figure: 60 s x 10 ticks / 200 ticks-per-Coke.
        /// </summary>
        public const int CokePerMinutePerGolem =
            60 * 10 / SteamNetwork.TicksPerCokePerPoweredGolem;

        /// <summary>
        /// The alert fires at or below one quarter of the reference stock (§8). Held as an
        /// integer fraction rather than a 0.25f so the boundary case is exact -- at 240/60 a
        /// float comparison is one ULP away from flickering the alert on and off.
        /// </summary>
        public const int LowFuelNumerator = 1;
        public const int LowFuelDenominator = 4;

        /// <summary>
        /// Coke per minute at <paramref name="poweredGolems"/>. Exactly proportional, which is
        /// the entire point of §3.1: a flat per-boiler burn would make this number identical for
        /// 1 golem and 8, and the marginal cost the player optimises against would be zero.
        /// </summary>
        public static int BurnPerMinute(int poweredGolems) =>
            poweredGolems > 0 ? poweredGolems * CokePerMinutePerGolem : 0;

        /// <summary>
        /// The whole gauge. <paramref name="referenceCoke"/> is what the 25 % alert measures
        /// against -- SteamBoiler.PeakCokeStock in the game; see the note there for why a
        /// high-water mark rather than an invented capacity.
        /// </summary>
        public static SteamGaugeReading Compute(int cokeStock, int poweredGolems, int referenceCoke)
        {
            if (cokeStock < 0)
            {
                cokeStock = 0;
            }

            if (poweredGolems < 0)
            {
                poweredGolems = 0;
            }

            int burnPerMinute = BurnPerMinute(poweredGolems);

            bool hasCountdown = burnPerMinute > 0;
            int secondsRemaining = 0;
            if (hasCountdown)
            {
                // Integer division, rounding DOWN: the gauge must never promise more time than
                // the player has. 239 Coke at 24/min is 9:57, not 10:00.
                secondsRemaining = (int)((long)cokeStock * 60L / burnPerMinute);
            }

            // A reference of 0 means the boiler has never held any Coke, so there is no 100 % to
            // take a quarter of. An empty boiler with nothing drawing on it is not an emergency
            // -- it is a boiler nobody has fuelled yet -- so it does not raise the alert.
            bool isLow = referenceCoke > 0 &&
                         cokeStock * LowFuelDenominator <= referenceCoke * LowFuelNumerator;

            float fill = referenceCoke <= 0 ? 0f : cokeStock >= referenceCoke ? 1f : (float)cokeStock / referenceCoke;

            return new SteamGaugeReading(
                cokeStock, poweredGolems, burnPerMinute, hasCountdown, secondsRemaining, isLow, fill);
        }

        /// <summary>
        /// The dial's large line (docs/hud-design.md §2.1): "8:30 left". With no golem working there's
        /// no countdown: "0:00 left" reads as an emergency when the boilers are only standing by.
        /// </summary>
        public static string Headline(SteamGaugeReading reading) =>
            reading.IsOut ? "Out of Coke" : reading.HasCountdown ? FormatCountdown(reading.SecondsRemaining) + " left" : "Idle";

        /// <summary>The line under it: "153 Coke · 18 a minute".</summary>
        public static string Detail(SteamGaugeReading reading)
        {
            if (reading.IsOut)
            {
                return "The fires are out";
            }
            string coke = reading.CokeStock.ToString("N0", CultureInfo.InvariantCulture) + " Coke · ";
            return reading.HasCountdown
                ? coke + reading.BurnPerMinute.ToString(CultureInfo.InvariantCulture) + " a minute"
                : coke + "not burning";
        }

        /// <summary>mm:ss, with minutes uncapped so a long-lived boiler reads 102:30 rather than wrapping.</summary>
        /// <summary>
        /// One boiler's line, for its [E] caption (G10, from playtest: "there isn't a good
        /// indication of how long coke lasts"): its Coke, who draws on it, and how long that
        /// lasts -- "18 Coke · 2 golems · 1:30 left", or "18 Coke · no golems working".
        /// </summary>
        public static string FormatBoiler(int cokeStock, int poweredGolems)
        {
            SteamGaugeReading reading = Compute(cokeStock, poweredGolems, 0);
            string head = reading.CokeStock.ToString(CultureInfo.InvariantCulture) + " Coke";
            if (!reading.HasCountdown)
            {
                return head + " · no golems working";
            }
            string golems = (reading.PoweredGolems == 1 ? "1 golem" : reading.PoweredGolems.ToString(CultureInfo.InvariantCulture) + " golems") + " working";
            return head + " · " + golems + " · " + FormatCountdown(reading.SecondsRemaining) + " left";
        }

        /// <summary>
        /// How long <paramref name="coke"/> lasts one golem, for the refuel popup: the player
        /// learns the rate at the moment they pay it.
        /// </summary>
        public static string FormatLastsOneGolem(int coke) =>
            FormatCountdown((int)((long)coke * 60L / CokePerMinutePerGolem));

        public static string FormatCountdown(int totalSeconds)
        {
            if (totalSeconds < 0)
            {
                totalSeconds = 0;
            }

            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return minutes.ToString(CultureInfo.InvariantCulture) + ":" +
                   seconds.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
