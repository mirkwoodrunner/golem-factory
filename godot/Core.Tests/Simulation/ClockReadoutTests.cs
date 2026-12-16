using NUnit.Framework;
using GolemFactory.Simulation;

namespace GolemFactory.Tests.EditMode
{
    public class ClockReadoutTests
    {
        [TestCase(1234567, "1,234,567", TestName = "FormatTick_GroupsLargeCountsSoTheyStayReadable")]
        [TestCase(0, "0", TestName = "FormatTick_Zero_IsZero")]
        [TestCase(-5, "0", TestName = "FormatTick_NegativeTick_ClampsRatherThanShowingAMinus")]
        public void FormatTick_ReadsATickCount(long tick, string expected)
        {
            Assert.AreEqual(expected, ClockReadout.FormatTick(tick));
        }

        [Test]
        public void FormatSpeed_WholeMultiplier_HasNoTrailingDecimal()
        {
            Assert.AreEqual("1x", ClockReadout.FormatSpeed(1f));
            Assert.AreEqual("4x", ClockReadout.FormatSpeed(4f));
        }

        [Test]
        public void FormatSpeed_FractionalMultiplier_KeepsItsDecimal()
        {
            Assert.AreEqual("0.5x", ClockReadout.FormatSpeed(0.5f));
        }

        [TestCase(0, "0:00:00")]
        [TestCase(9, "0:00:00", TestName = "FormatTime_RoundsDown")]
        [TestCase(610, "0:01:01")]
        [TestCase(133300, "3:42:10")]
        [TestCase(36000000, "1000:00:00", TestName = "FormatTime_HoursAreUncapped")]
        [TestCase(-5, "0:00:00")]
        public void FormatTime_IsTheFactorysOwnTime(long tick, string expected)
        {
            Assert.AreEqual(expected, ClockReadout.FormatTime(tick, 10f));
        }

        [Test]
        public void Describe_IsTheTime_AndPausedSaysSo()
        {
            Assert.AreEqual("Paused", ClockReadout.Describe(ClockState.Paused, 610, 10f));
            Assert.AreEqual("0:01:01", ClockReadout.Describe(ClockState.Running, 610, 10f));
        }

        [Test]
        public void DescribeTick_ReportsTheEffectiveRateNotTheBareMultiplier()
        {
            // Speed alone is meaningless without TicksPerSecond -- 2x of 10/s is 20/s.
            Assert.AreEqual("Tick 133,300 · 20 a second", ClockReadout.DescribeTick(ClockState.Running, 133300, 10f, 2f));
            Assert.AreEqual("Tick 5 · 2.5 a second", ClockReadout.DescribeTick(ClockState.Running, 5, 5f, 0.5f));
            Assert.AreEqual("Tick 5 · paused", ClockReadout.DescribeTick(ClockState.Paused, 5, 10f, 1f));
        }

        [Test]
        public void TheHands_GoRoundOnceAMinuteAndOnceAnHour()
        {
            Assert.AreEqual(0f, ClockReadout.LongHandTurn(0, 10f));
            Assert.AreEqual(0.25f, ClockReadout.LongHandTurn(150, 10f), "15 seconds: a quarter past");
            Assert.AreEqual(0.25f, ClockReadout.LongHandTurn(159, 10f), "it steps on the second");
            Assert.AreEqual(0f, ClockReadout.LongHandTurn(600, 10f), "and is back up on the minute");
            Assert.AreEqual(0.5f, ClockReadout.ShortHandTurn(18000, 10f), "half an hour");
            Assert.AreEqual(0f, ClockReadout.ShortHandTurn(36000, 10f));
            Assert.AreEqual(0.25f, ClockReadout.LongHandTurn(360_000_000_150L, 10f), "no drift over a very long game");
        }

        [Test]
        public void IndexOfSpeed_EachPreset_ResolvesToItself()
        {
            for (int i = 0; i < ClockReadout.SpeedPresets.Length; i++)
            {
                Assert.AreEqual(i, ClockReadout.IndexOfSpeed(ClockReadout.SpeedPresets[i]));
            }
        }

        [Test]
        public void IndexOfSpeed_ASpeedNoButtonOffers_IsUnmatchedRatherThanNearest()
        {
            // A bootstrap or test may set any speed; highlighting the nearest button would
            // claim the clock is on a preset it isn't.
            Assert.AreEqual(-1, ClockReadout.IndexOfSpeed(3f));
        }

        [Test]
        public void SpeedPresets_AreAscendingAndIncludeRealtime()
        {
            for (int i = 1; i < ClockReadout.SpeedPresets.Length; i++)
            {
                Assert.Greater(ClockReadout.SpeedPresets[i], ClockReadout.SpeedPresets[i - 1]);
            }

            Assert.AreNotEqual(-1, ClockReadout.IndexOfSpeed(1f), "no 1x preset to return to");
        }
    }
}
