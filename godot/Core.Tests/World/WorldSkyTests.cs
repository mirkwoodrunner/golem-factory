using System;
using System.IO;
using NUnit.Framework;
using GolemFactory.Compat;
using GolemFactory.Save;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.World
{
    /// <summary>docs/day-night-design.md: the hour on the factory's clock, and the light it gives.</summary>
    public class WorldSkyTests
    {
        private const float Frame = 1f / 60f;

        private SandboxWorld _world;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Clock.Play();
            Stand(0f);
            _world.Advance(Frame);
        }

        [TearDown]
        public void TearDown() => _world.Dispose();

        private WorldSky Sky => _world.Sky;

        private void Stand(float y) => _world.Interactor.Position = new Vector3(0f, y, 0f);

        /// <summary>Runs the factory's clock to so many of the city's hours on, then shows a frame.</summary>
        private void Pass(float hours)
        {
            _world.Clock.Advance(hours * DayCycle.TicksPerHour / _world.Clock.TicksPerSecond / _world.Clock.Speed);
            _world.Advance(Frame);
        }

        private void GoOut()
        {
            Stand(-20f);
            for (int i = 0; i < 60; i++)
            {
                _world.Advance(Frame);
            }
            Assert.AreEqual(0f, _world.WorkshopView.CityDim);
        }

        private static void Same(Color wanted, Color drawn) =>
            Assert.That(Math.Max(Math.Abs(wanted.r - drawn.r), Math.Max(Math.Abs(wanted.g - drawn.g), Math.Abs(wanted.b - drawn.b))),
                Is.LessThan(0.001), $"wanted {wanted}, drawn {drawn}");

        [TestCase(0, 8f)]
        [TestCase(600, 9f)]
        [TestCase(9 * 600, 17f)]
        [TestCase(16 * 600, 0f)]
        [TestCase(24 * 600, 8f)]
        [TestCase(1000 * 24 * 600 + 300, 8.5f)]
        public void ADayIs24Hours_AnHourIs600Ticks_AndTheFirstStartsAt8(long ticks, float hour) =>
            Assert.AreEqual(hour, DayCycle.HourAt(ticks), 0.0001f);

        [Test]
        public void ShopsAndLanterns_ThrowNoLightByDay_AndAllOfItAtMidnight()
        {
            var sky = new WorldSky();
            for (long ticks = 0; ticks < DayCycle.TicksPerHour * DayCycle.HoursPerDay; ticks += DayCycle.TicksPerStep)
            {
                sky.Advance(ticks, 0f);
                bool day = sky.Hour >= 8f && sky.Hour <= 17f;
                Assert.AreEqual(day, sky.ShopSpill.a <= 0f, $"a shop at {sky.Hour}");
                Assert.AreEqual(sky.LampsLit, sky.LanternSpill.a > 0f, $"a lantern at {sky.Hour}");
            }
            sky.Advance(9600, 0f);
            Assert.AreEqual(1f, sky.ShopSpill.a, "midnight");
            Assert.AreEqual(1f, sky.LanternSpill.a);
            float outside = sky.ShopSpill.r;
            sky.Advance(9600, 1f);
            Assert.Less(sky.ShopSpill.r, outside, "from indoors the lane is dimmed, and the light on it");
            sky.AlwaysDay = true;
            sky.Advance(9600, 0f);
            Assert.AreEqual(0f, sky.ShopSpill.a, "kept day");
            Assert.AreEqual(0f, sky.LanternSpill.a);
        }

        private int Struck => _world.Audio.Requested(GolemFactory.Audio.AudioRules.TowerBell);

        private void RunTo(long ticks)
        {
            _world.Clock.Advance((ticks - Sky.Ticks) / _world.Clock.TicksPerSecond / _world.Clock.Speed);
            _world.Audio.Update(10f, null, null, 0); // the last sound is over, or the copy cap drops the next
            _world.Advance(Frame);
        }

        private void FinishTheTower() =>
            _world.ClockTower.Site.RestoreProgress(_world.ClockTower.Site.StageCount, 0L, true);

        [Test]
        public void TheFinishedTower_StrikesAt8_MorningAndEvening_AndAnUnfinishedOneNever()
        {
            const int eightPm = 7200, eightAm = 14400;
            RunTo(eightPm + 100);
            Assert.AreEqual(0, Struck, "no tower yet");
            FinishTheTower();
            _world.Advance(Frame);
            Assert.AreEqual(0, Struck, "finished after 8: it waits for the next");
            RunTo(eightAm - 100);
            Assert.AreEqual(0, Struck);
            RunTo(eightAm + 10);
            Assert.AreEqual(1, Struck, "8 AM");
            _world.Advance(Frame);
            Assert.AreEqual(1, Struck, "once");
            RunTo(eightAm + eightPm + 10);
            Assert.AreEqual(2, Struck, "8 PM");
        }

        [Test]
        public void ALoad_DoesntStrike_WhateverHourItOpensAt()
        {
            FinishTheTower();
            string path = Path.Combine(Path.GetTempPath(), "golem-strike-" + Guid.NewGuid() + ".json");
            try
            {
                RunTo(7300);
                int before = Struck;
                _world.SaveTo(path);
                SandboxWorld another = CrateWorld.Compose(); // at 8 AM, and the save is from after 8 PM
                another.LoadFrom(path);
                another.Advance(Frame);
                Assert.AreEqual(1, before);
                Assert.AreEqual(0, another.Audio.Requested(GolemFactory.Audio.AudioRules.TowerBell));
                another.Dispose();
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestCase(0L, "Day 1 · 8:00 AM")]
        [TestCase(9L, "Day 1 · 8:00 AM")]
        [TestCase(10L, "Day 1 · 8:01 AM")]
        [TestCase(2400L, "Day 1 · 12:00 PM")]
        [TestCase(7600L, "Day 1 · 8:40 PM")]
        [TestCase(9590L, "Day 1 · 11:59 PM")]
        [TestCase(9600L, "Day 2 · 12:00 AM")]
        [TestCase(14400L, "Day 2 · 8:00 AM")]
        [TestCase(-5L, "Day 1 · 8:00 AM")]
        public void TheHour_ReadsAsAClockDoes(long ticks, string expected) => Assert.AreEqual(expected, DayCycle.Describe(ticks));

        [Test]
        public void TheHands_TellTheCitysTime()
        {
            Assert.AreEqual(0f, DayCycle.LongHandTurn(0));
            Assert.AreEqual(8f / 12f, DayCycle.ShortHandTurn(0), 1e-6f, "8 o'clock, when a new game starts");
            Assert.AreEqual(0.25f, DayCycle.LongHandTurn(150), "a quarter past");
            Assert.AreEqual(0.25f, DayCycle.LongHandTurn(159), "it steps on the minute");
            Assert.AreEqual(0f, DayCycle.LongHandTurn(600), "and is back up on the hour");
            Assert.AreEqual(8.5f / 12f, DayCycle.ShortHandTurn(300), 1e-6f, "half past 8: the short hand is between two hours");
            Assert.AreEqual(0f, DayCycle.ShortHandTurn(2400), "noon");
            Assert.AreEqual(0f, DayCycle.ShortHandTurn(9600), "midnight");
            Assert.AreEqual(0.25f, DayCycle.LongHandTurn(360_000_000_150L), "no drift over a very long game");
        }

        [Test]
        public void TheStreetLamps_AreLitFrom6To6_AndNeverWhileItsKeptDay()
        {
            var sky = new WorldSky();
            foreach ((float hour, bool lit) in new[] { (8f, false), (17.95f, false), (18f, true), (23.9f, true), (0f, true), (5.95f, true), (6f, false), (12f, false) })
            {
                long ticks = (long)System.Math.Round(((hour - DayCycle.FirstHour + 24f) % 24f) * DayCycle.TicksPerHour);
                sky.AlwaysDay = false;
                sky.Advance(ticks, 0f);
                Assert.AreEqual(lit, sky.LampsLit, $"at {hour}");
                sky.AlwaysDay = true;
                sky.Advance(ticks, 0f);
                Assert.IsFalse(sky.LampsLit, $"kept day, at {hour}");
            }
        }

        [Test]
        public void ADayTakes24Minutes_AtNormalSpeed() =>
            Assert.AreEqual(24f, DayCycle.TicksPerHour * DayCycle.HoursPerDay / _world.Clock.TicksPerSecond / 60f);

        [Test]
        public void TheLightIsTheHours_AndGoesBetweenThemInStepsTooSmallToSee()
        {
            Same(LightingRules.Day.Outdoors, DayCycle.LightAt(8f).Outdoors);
            Same(LightingRules.Day.Outdoors, DayCycle.LightAt(17f).Outdoors);
            Same(LightingRules.Dusk.Outdoors, DayCycle.LightAt(18.5f).Outdoors);
            Same(LightingRules.Night.Outdoors, DayCycle.LightAt(20f).Outdoors);
            Same(LightingRules.Night.Outdoors, DayCycle.LightAt(0f).Outdoors);
            Same(LightingRules.Night.Outdoors, DayCycle.LightAt(5f).Outdoors);
            Same(LightingRules.Dawn.Outdoors, DayCycle.LightAt(6.5f).Outdoors);

            for (long tick = 0; tick < DayCycle.TicksPerHour * DayCycle.HoursPerDay; tick += DayCycle.TicksPerStep)
            {
                SkyLight a = DayCycle.LightAt(DayCycle.HourAt(tick)), b = DayCycle.LightAt(DayCycle.HourAt(tick + DayCycle.TicksPerStep));
                foreach ((Color from, Color to) in new[]
                {
                    (a.Outdoors, b.Outdoors), (a.Indoors, b.Indoors), (a.Outdoors * a.Houses, b.Outdoors * b.Houses),
                    (a.Outdoors * a.Windows, b.Outdoors * b.Windows), (a.Outdoors * a.Ground, b.Outdoors * b.Ground),
                })
                {
                    float step = Math.Max(Math.Abs(from.r - to.r), Math.Max(Math.Abs(from.g - to.g), Math.Abs(from.b - to.b)));
                    Assert.That(step, Is.LessThan(2f / 255f), $"at {DayCycle.HourAt(tick)}");
                }
            }
        }

        [Test]
        public void ANewGameStartsInTheMorning_UnderTheRoomsOwnLamps_AndOutsideIsBrighter()
        {
            Assert.AreEqual(8f, Sky.Hour);
            Same(LightingRules.Ambient, Sky.World);
            GoOut();
            Same(LightingRules.Day.Outdoors, Sky.World);
            Same(LightingRules.Day.Houses, Sky.Houses);
        }

        // One tint covers the whole world, so the city's own must undo the room's.
        [Test]
        public void TheRoomsLampsDontLightTheCity_AndItsWindowsArentDimmedFromIndoors()
        {
            Pass(14f);
            SkyLight night = LightingRules.Night;
            Assert.AreEqual(22f, Sky.Hour, 0.02f);
            Same(night.Indoors, Sky.World);
            Same(night.Outdoors * night.Houses * night.CityFromIndoors, Sky.World * Sky.Houses);
            Same(night.Outdoors * night.CityFromIndoors, Sky.World * Sky.Open);
            Same(night.Outdoors * night.Windows, Sky.World * Sky.Windows);
            GoOut();
            Same(night.Outdoors, Sky.World);
            Same(night.Outdoors * night.Houses, Sky.World * Sky.Houses);
            Same(night.Outdoors * night.Windows, Sky.World * Sky.Windows);
        }

        [Test]
        public void TheLightStandsStill_WhileTheClockIsPaused()
        {
            Pass(10.5f);
            _world.Clock.Pause();
            int version = Sky.Version;
            float hour = Sky.Hour;
            for (int i = 0; i < 600; i++)
            {
                _world.Advance(Frame);
            }
            Assert.AreEqual(version, Sky.Version);
            Assert.AreEqual(hour, Sky.Hour);
        }

        [Test]
        public void At4x_TheDayGoesByFourTimesAsFast()
        {
            _world.Clock.Speed = 4f;
            float before = Sky.Hour;
            for (int i = 0; i < 15 * 60; i++)
            {
                _world.Advance(Frame);
            }
            Assert.AreEqual(1f, Sky.Hour - before, 0.04f);
        }

        [Test]
        public void SwitchedOff_ItsAlwaysNoonsLight_AndTheHourStillGoesBy()
        {
            Pass(14f);
            Sky.AlwaysDay = true;
            _world.Advance(Frame);
            Same(LightingRules.Day.Indoors, Sky.World);
            Assert.AreEqual(22f, Sky.Hour, 0.02f);
            Sky.AlwaysDay = false;
            _world.Advance(Frame);
            Same(LightingRules.Night.Indoors, Sky.World);
        }

        private void SaveThen(Action<string> then, Action<SaveData> change = null)
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-sky-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                _world.SaveTo(path);
                if (change != null)
                {
                    SaveData data = SaveFileIO.ReadFromFile(path);
                    change(data);
                    SaveFileIO.WriteToFile(data, path);
                }
                then(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ASave_OpensAtItsOwnHour_InThisGameAndInAnother()
        {
            Pass(10.5f);
            float dusk = Sky.Hour;
            SaveThen(path =>
            {
                Pass(6f);
                _world.LoadFrom(path);
                _world.Advance(Frame);
                Assert.AreEqual(dusk, Sky.Hour, 0.02f);

                SandboxWorld another = CrateWorld.Compose(); // its clock starts at 0
                another.LoadFrom(path);
                another.Advance(Frame);
                Assert.AreEqual(dusk, another.Sky.Hour, 0.02f);
                another.Dispose();
            });
        }

        [Test]
        public void ASaveFromBeforeDayAndNight_OpensInTheMorning()
        {
            Pass(12f);
            SaveThen(path =>
            {
                _world.LoadFrom(path);
                _world.Advance(Frame);
                Assert.AreEqual(8f, Sky.Hour, 0.02f);
            }, data => data.skyTicks = 0);
        }
    }
}
