using System;
using GolemFactory.Compat;
using GolemFactory.World;

namespace GolemFactory.ClockTower
{
    /// <summary>
    /// Where the finale's paper lanterns are (docs/finale-design.md §1): let go one after another from the square, round the
    /// tower's foot, and carried up over the roofs, spreading as they climb. The same each time, from a lantern's place in
    /// the line and how long it's been.
    /// </summary>
    public static class LanternFlight
    {
        /// <summary>The time from the first lantern to the last, however many there are.</summary>
        public const float ReleaseSeconds = 3.5f;

        /// <summary>One climbs for this long, well past the top of the view. Then another leaves in its place.</summary>
        public const float ClimbSeconds = 14f;

        private const float KindleSeconds = 0.8f;
        private const float DimSeconds = 2f;

        // Up, and out to the sides, in cells a second.
        private const float SlowestRise = 2.8f, FastestRise = 5f;
        private const float Spread = 3f;

        // Reduced motion: over this much of the far view, from its middle.
        private const float StillAcross = 32f, StillUp = 17f;

        /// <summary>One lantern, <paramref name="seconds"/> after the first was let go.</summary>
        /// <param name="still">Reduced motion: they hang over the roofs instead, all lit together.</param>
        /// <param name="at">In cells.</param>
        /// <param name="light">How brightly it burns, 0 to 1. 0 before it's let go.</param>
        public static void At(int index, int count, float seconds, bool still, out Vector2 at, out float light)
        {
            float across = Share(index, 1), along = Share(index, 2), pace = Share(index, 3), lean = Share(index, 4);
            if (still)
            {
                // Evenly strewn: each lands in the widest gap the ones before it left.
                float x = Fraction(0.5f + index * 0.7548777f), y = Fraction(0.5f + index * 0.5698403f);
                at = new Vector2(TownSquare.TowerCentre.x + (x * 2f - 1f) * StillAcross, TownSquare.TowerCentre.y + 2f + (y * 2f - 1f) * StillUp);
                light = Mathf.Clamp(seconds / KindleSeconds, 0f, 1f);
                return;
            }
            float since = seconds - (count > 1 ? index * ReleaseSeconds / (count - 1) : 0f);
            float age = since < 0f ? 0f : since % ClimbSeconds;
            // From a standstill: it hangs for a moment, then goes.
            float climbed = age - 1f + (float)Math.Exp(-age);
            float side = across * 2f - 1f;
            at = new Vector2(
                TownSquare.TowerCentre.x + side * (TownSquare.HalfExtent - 1f)
                    + (side * 0.6f + (lean * 2f - 1f) * 0.4f) * Spread * climbed
                    + 0.3f * (float)(Math.Sin(age * 0.8f + lean * 6.28f) - Math.Sin(lean * 6.28f)),
                Mathf.Lerp(TownSquare.Bottom, TownSquare.TowerOrigin.y, along) + Mathf.Lerp(SlowestRise, FastestRise, pace) * climbed);
            light = since < 0f ? 0f : Mathf.Clamp(Math.Min(age / KindleSeconds, (ClimbSeconds - age) / DimSeconds), 0f, 1f);
        }

        private static float Share(int index, int salt) => (CityBackdrop.Hash(index, 71, salt) & 0xffff) / 65536f;

        private static float Fraction(float x) => x - (float)Math.Floor(x);
    }
}
