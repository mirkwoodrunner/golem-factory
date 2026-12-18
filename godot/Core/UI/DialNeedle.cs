using System;

namespace GolemFactory.UI
{
    /// <summary>
    /// The steam dial's needle (docs/hud-design.md §2.1): where a share of the scale is on the face,
    /// and how the needle gets to a new reading. It moves on the factory's clock, so it stops where
    /// the factory does.
    /// </summary>
    public static class DialNeedle
    {
        /// <summary>The scale starts down to the left and runs clockwise through three quarters of a turn.</summary>
        public const float SweepTurns = 0.75f;

        private const float StartTurn = -SweepTurns / 2f;

        /// <summary>The needle covers two thirds of what is left in about this many ticks.</summary>
        private const float EaseTicks = 2.5f;

        // Less than the needle's tip can show: about a fifth of a pixel.
        private const float AtRest = 0.002f;

        /// <summary>The needle at <paramref name="share"/> of the scale, in turns clockwise from straight up.</summary>
        public static float Turn(float share) => StartTurn + SweepTurns * Clamp01(share);

        /// <summary>
        /// Where the needle is drawn <paramref name="ticks"/> after it was at <paramref name="shown"/>, on
        /// its way to <paramref name="share"/>. It's set straight there with Reduced motion, and while
        /// no time passes: paused, or a load that put the clock back.
        /// </summary>
        public static float Follow(float shown, float share, double ticks, bool motion)
        {
            share = Clamp01(share);
            if (!motion || ticks <= 0.0)
            {
                return share;
            }
            float next = share + (shown - share) * (float)Math.Exp(-ticks / EaseTicks);
            return Math.Abs(next - share) < AtRest ? share : next;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
