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
