using NUnit.Framework;
using GolemFactory.UI;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>docs/hud-design.md §2.1 and invariant 7: the steam dial's needle.</summary>
    public class DialNeedleTests
    {
        [Test]
        public void TheScale_RunsClockwise_FromDownLeftToDownRight()
        {
            Assert.AreEqual(-0.375f, DialNeedle.Turn(0f), 1e-6f);
            Assert.AreEqual(0f, DialNeedle.Turn(0.5f), 1e-6f, "half full points straight up");
            Assert.AreEqual(0.375f, DialNeedle.Turn(1f), 1e-6f);
            Assert.AreEqual(0.375f, DialNeedle.Turn(1.7f), 1e-6f, "and no further");
        }

        [Test]
        public void ItSwingsToANewReading_AndComesToRestOnIt()
        {
            float shown = 0.1f;
            float last = shown;
            for (int tick = 0; tick < 40; tick++)
            {
                shown = DialNeedle.Follow(shown, 0.9f, 1.0, motion: true);
                Assert.That(shown, Is.GreaterThanOrEqualTo(last).And.LessThanOrEqualTo(0.9f), "without overshooting");
                last = shown;
            }
            Assert.AreEqual(0.9f, shown, "exactly: a needle that never arrives is redrawn for ever");
            Assert.That(DialNeedle.Follow(0.1f, 0.9f, 1.0, motion: true), Is.LessThan(0.5f), "not at once");
        }

        [Test]
        public void TheSwing_IsAsLongAtAnyFrameRate()
        {
            float whole = DialNeedle.Follow(0f, 1f, 2.0, motion: true);
            float halves = DialNeedle.Follow(DialNeedle.Follow(0f, 1f, 1.0, motion: true), 1f, 1.0, motion: true);
            Assert.AreEqual(whole, halves, 1e-4f);
        }

        [Test]
        public void WithReducedMotion_Paused_OrAfterALoad_ItIsSetStraight()
        {
            Assert.AreEqual(0.9f, DialNeedle.Follow(0.1f, 0.9f, 1.0, motion: false));
            Assert.AreEqual(0.9f, DialNeedle.Follow(0.1f, 0.9f, 0.0, motion: true));
            Assert.AreEqual(0.9f, DialNeedle.Follow(0.1f, 0.9f, -500.0, motion: true));
        }
    }
}
