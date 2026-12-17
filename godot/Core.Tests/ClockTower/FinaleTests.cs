using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Audio;
using GolemFactory.ClockTower;
using GolemFactory.Compat;
using GolemFactory.Events;
using GolemFactory.Player;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>docs/finale-design.md: what finishing the Clock Tower plays.</summary>
    public class FinaleTests
    {
        private const float Frame = 1f / 60f;

        private sealed class AScreen : IClosableScreen
        {
            public bool IsOpen { get; set; }
            public void Close() => IsOpen = false;
        }

        private SandboxWorld _world;

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            _world.Clock.Play();
            _world.Advance(Frame);
        }

        [TearDown]
        public void TearDown() => _world.Dispose();

        private Finale Finale => _world.Finale;
        private CityLights Lights => _world.CityLights;

        private static void Finish(SandboxWorld world)
        {
            ClockTowerSite site = world.ClockTower.Site;
            site.RestoreProgress(site.StageCount, 0L, true);
            EventBus.Publish(new ClockTowerStageCompletedEvent(site.StageCount, site.LastStage.stageName, true, world.Clock.CurrentTick));
        }

        private void Run(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / Frame); i > 0; i--)
            {
                _world.Advance(Frame);
            }
        }

        /// <summary>Plays on until so many seconds into it.</summary>
        private void PlayTo(float seconds)
        {
            while (Finale.Playing && Finale.Seconds < seconds)
            {
                _world.Advance(Frame);
            }
            Assert.IsTrue(Finale.Playing, "still playing at " + seconds);
        }

        private void PlayToTheCard()
        {
            PlayTo(Finale.CardAt - 0.1f);
            Run(0.2f);
            Assert.IsTrue(Finale.ShowsCard);
            Run(Finale.CardFadeSeconds);
            Assert.IsTrue(Finale.CardReady);
        }

        private void PlayOut()
        {
            PlayToTheCard();
            Finale.CloseCard();
            Assert.IsFalse(Finale.Playing);
        }

        private void SetHour(float hour) =>
            _world.Sky.Restore((long)((hour - DayCycle.FirstHour + 24) % 24 * DayCycle.TicksPerHour), _world.Clock.CurrentTick);

        [Test]
        public void ItShowsTheTower_SweepsTo8PM_StrikesEight_AndLightsTheWholeCity()
        {
            int lit = Lights.LitCount();
            Finish(_world);
            Run(Frame);
            Assert.IsTrue(Finale.Playing);
            Assert.IsTrue(Finale.HoldsTower, "the tower wears the stage before");
            Assert.AreEqual(CameraFocus.TowerEvent, _world.Camera.Focus);
            Assert.AreEqual(TowerEventPhase.None, _world.Camera.TowerPhase, "not the stages' own event");
            Assert.AreEqual(1, _world.Audio.Requested(AudioRules.TowerFanfare));

            PlayTo(Finale.RevealAt + 0.05f);
            Assert.IsFalse(Finale.HoldsTower);
            Assert.AreEqual("Stage 4 complete · The Chronometer", Finale.StageBanner);
            Assert.IsTrue(Finale.ShowsStage);

            PlayTo(Finale.SweepAt);
            Assert.AreEqual(8f, _world.Sky.Hour, 0.2f);
            float hour = _world.Sky.Hour;
            while (Finale.Seconds < Finale.StrikeAt - Frame)
            {
                _world.Advance(Frame);
                Assert.GreaterOrEqual(_world.Sky.Hour, hour, "the hands only go forward");
                hour = _world.Sky.Hour;
            }
            Assert.AreEqual(lit, Lights.LitCount(), "no window before the first stroke");

            int rings = 0;
            float size = Finale.NearSize;
            for (int stroke = 1; stroke <= Finale.Strokes; stroke++)
            {
                PlayTo(Finale.StrikeAt + (stroke - 1) * Finale.SecondsAStroke + 0.5f);
                Assert.AreEqual(stroke, Finale.Struck);
                Assert.AreEqual(stroke, _world.Audio.Requested(AudioRules.TowerStroke));
                Assert.Greater(Lights.LitCount(), lit, $"stroke {stroke} lights some");
                Assert.Greater(Lights.RingsLit, rings);
                Assert.Greater(_world.Camera.TargetSize, size, "the camera draws back");
                (lit, rings, size) = (Lights.LitCount(), Lights.RingsLit, _world.Camera.TargetSize);
            }
            Assert.AreEqual(CityLights.All.Count, lit, "every window");
            Assert.AreEqual(20f, _world.Sky.Hour, 0.3f);
            Assert.AreEqual(0, _world.Audio.Requested(AudioRules.TowerBell), "its own strokes, not the hour's bell");

            PlayOut();
            Assert.IsFalse(Finale.Due);
            Assert.AreEqual(CameraFocus.Player, _world.Camera.Focus);
            Assert.AreEqual(CameraDirector.ZoomLevels[CameraDirector.DefaultZoomLevel], _world.Camera.TargetSize);
            Run(3f);
            Assert.IsFalse(Finale.Playing, "once");
        }

        [Test]
        public void TheLongNight_EndsAt8InTheMorning_WithWhatThePlayerLit()
        {
            Finish(_world);
            Run(Frame);
            PlayOut();
            Lights.Settle();
            int all = Lights.LitCount();
            _world.Clock.Advance((Finale.LongNightUntil - _world.Sky.Ticks - 20) / _world.Clock.TicksPerSecond);
            _world.Advance(Frame);
            Assert.AreEqual(all, Lights.LitCount(), "just before 8");
            Run(1f + 4f + 2f);
            Assert.AreEqual(8f, _world.Sky.Hour, 0.2f);
            Assert.AreEqual(0, Lights.RingsLit);
            Assert.That(Lights.LitCount() / (float)CityLights.All.Count, Is.EqualTo(0.26f).Within(0.02f), "a new game's, and the four stages'");
        }

        [TestCase(4.1f, 20f)]
        [TestCase(19.9f, 20f)]
        [TestCase(20.5f, 20.5f)]
        [TestCase(23f, 23f)]
        [TestCase(2f, 2f)]
        public void TheHour_GoesOnTo8PM_OrStaysWhereItsNightAlready(float from, float to)
        {
            SetHour(from);
            long before = _world.Sky.Ticks;
            Finish(_world);
            Run(Frame);
            PlayTo(Finale.StrikeAt + 0.1f);
            Assert.AreEqual(to, _world.Sky.Hour, 0.25f);
            Assert.GreaterOrEqual(_world.Sky.Ticks, before);
            Assert.Less(_world.Sky.Ticks - before, 24 * DayCycle.TicksPerHour);
            Assert.AreEqual(LightingRules.Night.Outdoors.r, _world.Sky.Light.Outdoors.r, 0.001f, "night");
        }

        [Test]
        public void WithTheDayKept_ItBorrowsANight_AndGivesTheDayBack()
        {
            _world.Sky.AlwaysDay = true;
            Finish(_world);
            Run(Frame);
            PlayTo(Finale.StrikeAt + 0.1f);
            Assert.AreEqual(LightingRules.Night.Outdoors.r, _world.Sky.Light.Outdoors.r, 0.001f);
            PlayToTheCard();
            Assert.AreEqual(LightingRules.Night.Outdoors.r, _world.Sky.Light.Outdoors.r, 0.001f, "night behind the card");
            Finale.CloseCard();
            Run(Finale.RewindSeconds + 0.1f);
            Assert.IsNull(_world.Sky.LookHour);
            Assert.AreEqual(LightingRules.Day.Outdoors.r, _world.Sky.Light.Outdoors.r, 0.001f);
        }

        [Test]
        public void ItWaitsForAScreen_AndThenHasTheScreenItself()
        {
            var screen = new AScreen { IsOpen = true };
            _world.Screens.Register(screen);
            int lit = Lights.LitCount();
            Finish(_world);
            Run(5f);
            Assert.IsFalse(Finale.Playing);
            Assert.IsTrue(Finale.HoldsTower);
            Assert.AreEqual(lit, Lights.LitCount(), "nor does the city tell");
            Assert.AreEqual(0, _world.Audio.Requested(AudioRules.TowerFanfare));
            screen.Close();
            Run(Frame);
            Assert.IsTrue(Finale.Playing);
            Assert.IsTrue(_world.Screens.AnyOpen, "a screen: the player stands still and the HUD hides");
            Assert.IsFalse(_world.Camera.LookAt("anyone"));
            Assert.IsFalse(_world.Camera.ZoomStep(1));
            PlayOut();
            Assert.IsFalse(_world.Screens.AnyOpen);
        }

        [Test]
        public void ATapDoesntSkip_AndAKeyStillDownFromBeforeDoesntCount()
        {
            Finale.SkipHeld = true; // the Escape that closed the last screen
            Finish(_world);
            Run(1.5f);
            Assert.AreEqual(0f, Finale.SkipFill);
            Assert.IsFalse(Finale.ShowsSkip);
            Finale.SkipHeld = false;
            Run(Frame);
            Finale.SkipHeld = true;
            Run(0.5f);
            Assert.AreEqual(0.5f, Finale.SkipFill, 0.05f);
            Assert.IsTrue(Finale.ShowsSkip);
            Finale.SkipHeld = false;
            Run(0.3f);
            Assert.AreEqual(0f, Finale.SkipFill, "let go early, it empties");
            Assert.IsTrue(Finale.Playing);
        }

        [TestCase(0.5f)]
        [TestCase(5f)]
        [TestCase(10f)]
        public void HeldForTheWholeCircle_ItSkips_AndEverythingIsAsItWouldHaveBeen(float at)
        {
            Finish(_world);
            Run(Frame);
            PlayTo(at);
            Finale.SkipHeld = true;
            Run(Finale.SkipSeconds + 0.1f);
            Assert.IsTrue(Finale.ShowsCard);
            Assert.AreEqual(1f, Finale.LanternLight, "the lanterns rise behind it");
            Assert.AreEqual(Finale.FarSize, _world.Camera.TargetSize);
            Assert.IsFalse(Finale.Due);
            Run(3f);
            Assert.IsTrue(Finale.ShowsCard, "the key still down doesn't close it");
            Assert.AreEqual(0f, Finale.SkipFill);
            Finale.CloseCard();
            Assert.IsFalse(Finale.Playing);
            Assert.IsFalse(Finale.HoldsTower);
            Assert.AreEqual(20f, _world.Sky.Hour, 0.3f);
            Assert.AreEqual(CityLights.All.Count, Lights.LitCount());
            Assert.Greater(Finale.LongNightUntil, _world.Sky.Ticks);
            Assert.AreEqual(CameraFocus.Player, _world.Camera.Focus);
        }

        [Test]
        public void ASaveInTheMiddle_PlaysItAgain_AndOneAfterItKeepsTheLongNight()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-finale-" + Guid.NewGuid() + ".json");
            try
            {
                Finish(_world);
                Run(Frame);
                PlayTo(5f);
                _world.SaveTo(path);
                PlayOut();
                _world.LoadFrom(path);
                Assert.IsFalse(Finale.Playing);
                Assert.AreEqual(0, Lights.RingsLit);
                Run(Frame);
                Assert.IsTrue(Finale.Playing, "the save was made before its end");
                PlayOut();

                _world.SaveTo(path);
                SandboxWorld another = CrateWorld.Compose();
                another.LoadFrom(path);
                another.Advance(Frame);
                Assert.IsFalse(another.Finale.Due);
                Assert.IsFalse(another.Finale.Playing);
                Assert.AreEqual(CityLights.All.Count, another.CityLights.LitCount());
                Assert.AreEqual(Finale.LongNightUntil, another.Finale.LongNightUntil);
                another.Dispose();
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ASaveBetweenTheStrokes_PlaysFromAnUnlitCity()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-finale-" + Guid.NewGuid() + ".json");
            try
            {
                Finish(_world);
                Run(Frame);
                PlayTo(Finale.StrikeAt + 3.5f);
                _world.SaveTo(path);
                _world.LoadFrom(path);
                Assert.AreEqual(0, Lights.RingsLit);
                Run(Frame);
                PlayTo(Finale.StrikeAt - 0.1f);
                Assert.Less(Lights.LitCount(), CityLights.All.Count / 2);
                PlayTo(Finale.StruckAt);
                Assert.AreEqual(CityLights.All.Count, Lights.LitCount());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void AnotherScreenOpenedOverIt_EndsItAsASkipDoes()
        {
            Finish(_world);
            Run(Frame);
            PlayTo(5f);
            var screen = new AScreen { IsOpen = true };
            _world.Screens.Register(screen);
            _world.Screens.Opening(screen);
            Assert.IsFalse(Finale.Playing);
            Assert.IsFalse(Finale.Due);
            Assert.AreEqual(20f, _world.Sky.Hour, 0.1f);
            Assert.AreEqual(CityLights.Rings, Lights.RingsLit);
        }

        // --- The card, and watching again ----------------------------------------------------------------

        [Test]
        public void TheCard_StaysUntilItsClosed_AndAnythingBeforeItsUpIsIgnored()
        {
            Finish(_world);
            Run(Frame);
            Finale.CloseCard();
            Assert.IsTrue(Finale.Playing, "there's no card to close yet");
            PlayToTheCard();
            Assert.IsFalse(Finale.Due, "a save now doesn't play it again");
            Assert.IsFalse(Finale.ShowsSkip);
            Run(60f);
            Assert.IsTrue(Finale.ShowsCard);
            Assert.IsTrue(_world.Screens.AnyOpen);
            Assert.IsFalse(_world.Audio.LayersRest, "the factory's music is back when the piece is over, card or not");
            Finale.CloseCard();
            Assert.IsFalse(_world.Screens.AnyOpen);
            Assert.AreEqual(CameraFocus.Player, _world.Camera.Focus);
        }

        [Test]
        public void LeftUpAllNight_TheCityGoesBackBehindTheCard()
        {
            Finish(_world);
            Run(Frame);
            PlayToTheCard();
            Assert.AreEqual(CityLights.Rings, Lights.RingsLit);
            _world.Sky.Restore(Finale.LongNightUntil, _world.Clock.CurrentTick);
            Run(CityLights.Rings * 2f);
            Assert.IsTrue(Finale.ShowsCard);
            Assert.AreEqual(0, Lights.RingsLit);
            Finale.CloseCard();
            Run(2f);
            Assert.AreEqual(0, Lights.RingsLit);
        }

        [Test]
        public void TheCard_SaysWhatTheFactoryHasDone()
        {
            for (int i = 0; i < 3; i++)
            {
                _world.AdoptGolem(new GolemFactory.Golems.GolemEntity());
            }
            Finish(_world);
            Run(Frame);
            PlayToTheCard();
            FinaleFacts facts = _world.FinaleFacts;
            Assert.AreEqual(1, facts.Days);
            Assert.AreEqual(3, facts.Golems);
            Assert.AreEqual(_world.GoodsMadeEver, facts.Goods);
            Assert.AreEqual(_world.Patents.Blueprints.Count, facts.Patents);
            Assert.AreEqual(_world.Contracts.Done.Count, facts.Contracts);
            Assert.AreEqual(Lights.LitByThePlayer(), facts.Windows);
            Assert.Less(facts.Windows, CityLights.All.Count / 2, "without the one night's");
            Assert.AreEqual("41,280", FinaleCard.Number(41280));
            Assert.AreEqual(FinaleCard.Labels.Count, 6);
            _world.Sky.Restore(DayCycle.NextAt(_world.Sky.Ticks, 0), _world.Clock.CurrentTick);
            Assert.AreEqual(2, _world.FinaleFacts.Days, "a new day at midnight");
        }

        private void FinishedLongAgo(float hour)
        {
            _world.ClockTower.Site.RestoreProgress(_world.ClockTower.Site.StageCount, 0L, true);
            SetHour(hour);
            Lights.Settle();
            Run(Frame);
        }

        [TestCase(14f, false)]
        [TestCase(23f, false)]
        [TestCase(3f, false)]
        [TestCase(14f, true)]
        public void WatchedAgain_ItPlaysTheSame_AndGivesEverythingBack(float hour, bool skipped)
        {
            FinishedLongAgo(hour);
            long ticks = _world.Sky.Ticks;
            int lit = Lights.LitCount();
            Assert.IsTrue(_world.CanWatchFinale, "from a save before there was a finale, too");
            _world.WatchFinale();
            Assert.IsTrue(Finale.Replaying);
            Assert.IsFalse(Finale.Due);
            Assert.IsTrue(Finale.HoldsTower, "the tower wears the stage before");
            PlayTo(Finale.SweepAt - 0.1f);
            Assert.AreEqual(LightingRules.Day.Outdoors.r, _world.Sky.Light.Outdoors.r, 0.001f, "it starts by day, whatever the hour");
            Assert.AreEqual(12f, DayCycle.HourAt(_world.Sky.HandsTicks), 0.05f);
            if (skipped)
            {
                Finale.SkipHeld = true;
                Run(Finale.SkipSeconds + 0.1f);
            }
            else
            {
                PlayTo(Finale.StrikeAt - 0.1f);
                Assert.AreEqual(lit, Lights.LitCount());
                PlayToTheCard();
                Assert.AreEqual(Finale.Strokes, _world.Audio.Requested(AudioRules.TowerStroke));
            }
            Assert.AreEqual(CityLights.All.Count, Lights.LitCount());
            Assert.AreEqual(20f, DayCycle.HourAt(_world.Sky.HandsTicks), 0.05f);
            Assert.AreEqual(LightingRules.Night.Outdoors.r, _world.Sky.Light.Outdoors.r, 0.001f);
            Assert.AreEqual(0, Finale.LongNightUntil, "no long night");
            Finale.CloseCard();
            Run(Finale.RewindSeconds + 0.1f);
            Assert.IsNull(_world.Sky.LookHour);
            Assert.AreEqual(_world.Sky.Ticks, _world.Sky.HandsTicks);
            Assert.AreEqual(lit, Lights.LitCount());
            Assert.Less(_world.Sky.Ticks - ticks, DayCycle.TicksPerHour * 2, "the city's time only went on");
        }

        [Test]
        public void WatchedAgainFromTheFirstCard_TheLongNightIsStillThere()
        {
            Finish(_world);
            Run(Frame);
            PlayToTheCard();
            long until = Finale.LongNightUntil;
            _world.WatchFinale();
            Assert.IsTrue(Finale.Replaying);
            PlayTo(Finale.SweepAt);
            Assert.AreEqual(0, Lights.RingsLit, "the windows go out for it");
            PlayToTheCard();
            Finale.CloseCard();
            Run(2f);
            Assert.AreEqual(until, Finale.LongNightUntil);
            Assert.AreEqual(CityLights.Rings, Lights.RingsLit);
            Assert.AreEqual(20f, _world.Sky.Hour, 1.5f);
        }

        [Test]
        public void Rewinding_NeitherTheLightNorTheHandsJump()
        {
            FinishedLongAgo(23f);
            _world.WatchFinale();
            float before = _world.Sky.Hour;
            for (int i = 0; i < 90; i++)
            {
                _world.Advance(Frame);
                float now = _world.Sky.LookHour.Value;
                Assert.Less(Math.Abs(now - before), 0.4f);
                before = now;
            }
            Assert.AreEqual(12f, before, 0.001f);
        }

        [TestCase(14f, 6f)]
        [TestCase(3f, 7f)]
        public void AtItsEnd_TheLightGoesBackTheShorterWay_WithoutAJump(float hour, float way)
        {
            FinishedLongAgo(hour);
            _world.WatchFinale();
            Run(Frame);
            Finale.SkipHeld = true;
            Run(2f);
            Assert.IsTrue(Finale.CardReady);
            Finale.CloseCard();
            float before = Finale.StrikeHour, gone = 0f;
            for (int i = 0; i < 90; i++)
            {
                _world.Advance(Frame);
                float now = _world.Sky.LookHour ?? _world.Sky.Hour;
                float step = Math.Abs(now - before);
                step = Math.Min(step, 24f - step);
                Assert.Less(step, 0.4f);
                gone += step;
                before = now;
            }
            Assert.IsNull(_world.Sky.LookHour);
            Assert.AreEqual(way, gone, 0.3f);
        }

        [Test]
        public void ItCantBeWatchedAgain_BeforeTheTowerIsDone_OrWhileItHasToPlay()
        {
            Assert.IsFalse(_world.CanWatchFinale);
            _world.WatchFinale();
            Assert.IsFalse(Finale.Playing);
            var screen = new AScreen { IsOpen = true };
            _world.Screens.Register(screen);
            Finish(_world);
            Run(1f);
            Assert.IsFalse(_world.CanWatchFinale, "the first time is still to come");
        }

        [Test]
        public void ASaveWhileItsWatchedAgain_KeepsTheRealHour_AndDoesntPlayIt()
        {
            string path = Path.Combine(Path.GetTempPath(), "golem-finale-" + Guid.NewGuid() + ".json");
            try
            {
                FinishedLongAgo(14f);
                int lit = Lights.LitCount();
                _world.WatchFinale();
                PlayTo(Finale.StrikeAt + 5f);
                _world.SaveTo(path);
                _world.LoadFrom(path);
                Run(0.2f);
                Assert.IsFalse(Finale.Playing);
                Assert.IsNull(_world.Sky.LookHour);
                Assert.AreEqual(14f, _world.Sky.Hour, 0.5f);
                Lights.Settle();
                Assert.AreEqual(0, Lights.RingsLit);
                Assert.AreEqual(lit, Lights.LitCount(), CityLights.All.Count * 0.05f);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TheLedgersLastPlaque_OffersIt()
        {
            TechTreeReadout readout = _world.LedgerReadout;
            readout.Select(TechTreeReadout.FinaleNodeId);
            Assert.IsFalse(readout.OffersFinale, "the tower isn't done");
            FinishedLongAgo(14f);
            Assert.IsTrue(readout.OffersFinale);
            readout.Select("tower.stage4");
            Assert.IsFalse(readout.OffersFinale, "only the last");
            readout.Select(TechTreeReadout.FinaleNodeId);
            readout.WatchFinale();
            Assert.IsTrue(Finale.Replaying);
        }

        // --- The lanterns and the music ------------------------------------------------------------------

        [Test]
        public void ALanternRises_ForEachGolemOnTheFloor_AndTheyGoOutAtTheEnd()
        {
            for (int i = 0; i < 5; i++)
            {
                _world.AdoptGolem(new GolemFactory.Golems.GolemEntity());
            }
            Finish(_world);
            Run(Frame);
            PlayTo(Finale.LanternsAt - 0.1f);
            Assert.AreEqual(0f, Finale.LanternLight);
            PlayTo(Finale.LanternsAt + 0.1f);
            Assert.AreEqual(5, Finale.Lanterns);
            Assert.AreEqual(1f, Finale.LanternLight);
            _world.AdoptGolem(new GolemFactory.Golems.GolemEntity());
            PlayTo(Finale.CardAt - 0.1f);
            Assert.AreEqual(5, Finale.Lanterns, "no lantern appears in the sky halfway");
            Run(8f);
            Assert.AreEqual(1f, Finale.LanternLight, "they keep rising behind the card");
            Finale.CloseCard();
            Run(0.4f);
            Assert.That(Finale.LanternLight, Is.GreaterThan(0f).And.LessThan(1f));
            Run(1f);
            Assert.AreEqual(0f, Finale.LanternLight);
        }

        [Test]
        public void ItHasTheMusicToItself_UntilItsPieceIsOver()
        {
            Finish(_world);
            Run(Frame);
            Run(Frame);
            Assert.IsTrue(_world.Audio.LayersRest);
            PlayTo(Finale.MusicAt + 0.1f);
            Assert.AreEqual(1, _world.Audio.Requested(AudioRules.FinaleMusic));
            PlayOut();
            Assert.IsTrue(_world.Audio.LayersRest, "it rings on");
            Assert.IsEmpty(_world.Audio.DrainFading());
            Run(Finale.MusicAt + Finale.MusicSeconds - Finale.CardAt + 0.2f);
            Assert.IsFalse(_world.Audio.LayersRest);
        }

        [Test]
        public void ASkipOrALoad_StopsItsMusic_AndItCanPlayAgain()
        {
            _world.Audio.SetLength(AudioRules.FinaleMusic, Finale.MusicSeconds);
            Finish(_world);
            Run(Frame);
            PlayTo(10f);
            Finale.SkipHeld = true;
            Run(Finale.SkipSeconds + 0.1f);
            CollectionAssert.AreEqual(new[] { AudioRules.FinaleMusic }, _world.Audio.DrainFading());
            Assert.IsFalse(_world.Audio.LayersRest);
            Finale.SkipHeld = false;
            Finale.Close();

            Finish(_world);
            Run(Frame);
            PlayTo(10f);
            Assert.AreEqual(2, _world.Audio.Requested(AudioRules.FinaleMusic));
            Finale.Restore(false, 0);
            CollectionAssert.AreEqual(new[] { AudioRules.FinaleMusic }, _world.Audio.DrainFading());
        }

        [Test]
        public void TheLanterns_LeaveTheSquareOneByOne_Climb_AndSpread()
        {
            const int count = 112;
            float[] lows = new float[count];
            int lit = 0;
            for (float t = 0f; t <= LanternFlight.ReleaseSeconds + 1f; t += 0.5f)
            {
                int now = 0;
                for (int i = 0; i < count; i++)
                {
                    LanternFlight.At(i, count, t, false, out Vector2 at, out float light);
                    now += light > 0f ? 1 : 0;
                    if (light == 0f)
                    {
                        Assert.IsTrue(TownSquare.Contains(new Vector2Int(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y))), $"{i} waits at {at}");
                        lows[i] = at.y;
                    }
                    else
                    {
                        Assert.GreaterOrEqual(at.y, lows[i], "it only goes up");
                        lows[i] = at.y;
                    }
                }
                Assert.GreaterOrEqual(now, lit);
                Assert.LessOrEqual(now, count * t / LanternFlight.ReleaseSeconds + 1f, "one by one");
                lit = now;
            }
            Assert.AreEqual(count, lit);
            var spots = new HashSet<(int, int)>();
            float west = 0f, east = 0f;
            for (int i = 0; i < count; i++)
            {
                LanternFlight.At(i, count, 10f, false, out Vector2 at, out float _);
                spots.Add((Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y)));
                west = Math.Min(west, at.x);
                east = Math.Max(east, at.x);
            }
            Assert.Greater(spots.Count, 90, "they don't climb in a bunch");
            Assert.Less(west, -15f);
            Assert.Greater(east, 15f);
        }

        [Test]
        public void ALantern_NeverJumps_WhileItBurns()
        {
            for (int i = 0; i < 20; i++)
            {
                LanternFlight.At(i, 20, 0f, false, out Vector2 before, out float was);
                for (float t = Frame; t < 60f; t += Frame)
                {
                    LanternFlight.At(i, 20, t, false, out Vector2 at, out float light);
                    Assert.Less(Math.Abs(light - was), 0.05f, "nothing flashes");
                    if (light > 0.05f && was > 0.05f)
                    {
                        Assert.Less((at - before).magnitude, 0.12f, $"{i} at {t}");
                    }
                    (before, was) = (at, light);
                }
            }
        }

        [Test]
        public void WithReducedMotion_TheyHangStill_ApartAndInView()
        {
            var spots = new HashSet<(int, int)>();
            for (int i = 0; i < 112; i++)
            {
                LanternFlight.At(i, 112, 2f, true, out Vector2 at, out float light);
                LanternFlight.At(i, 112, 9f, true, out Vector2 later, out float _);
                Assert.AreEqual(at, later);
                Assert.AreEqual(1f, light);
                Assert.Less(Math.Abs(at.x), Finale.FarSize * 16f / 9f);
                spots.Add((Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y)));
            }
            Assert.Greater(spots.Count, 108);
        }

        [Test]
        public void ASaveFromBefore_WithTheTowerDone_NeverPlaysIt()
        {
            _world.ClockTower.Site.RestoreProgress(_world.ClockTower.Site.StageCount, 0L, true);
            Run(1f);
            Assert.IsFalse(Finale.Due);
            Assert.IsFalse(Finale.HoldsTower);
        }

        [Test]
        public void ReducedMotion_CutsToTheView_AndLightsTheCityTogether()
        {
            _world.Motion.Reduced = true;
            Finish(_world);
            Run(Frame);
            PlayTo(Finale.SweepAt + 0.1f);
            Assert.AreEqual(20f, _world.Sky.Hour, 0.1f, "in one step");
            PlayTo(Finale.StrikeAt + 0.1f);
            Assert.AreEqual(Finale.FarSize, _world.Camera.TargetSize);
            Assert.AreEqual(CityLights.All.Count, Lights.LitCount());
        }

        [Test]
        public void EveryRing_HasWindowsInItsView_AndTheFarViewStaysOnTheCity()
        {
            List<int> rings = CityLights.All.Select(CityLights.RingOf).ToList();
            for (int ring = 0; ring < CityLights.Rings; ring++)
            {
                Assert.Greater(rings.Count(r => r == ring), 45, "windows by ring: " + string.Join(" ", Enumerable.Range(0, CityLights.Rings).Select(r => rings.Count(x => x == r))));
            }
            const float wide = Finale.FarSize * CityBackdrop.WidestAspect;
            float middle = TownSquare.TowerCentre.y - TownSquare.TowerSize / 2f + 0.45f * ClockTowerArt.CanvasHeight / 64f; // as the camera aims
            Assert.Greater(TownSquare.TowerCentre.x - wide, CityBackdrop.West - 0.5f);
            Assert.Less(TownSquare.TowerCentre.x + wide, CityBackdrop.East + 0.5f);
            Assert.Greater(middle - Finale.FarSize, CityBackdrop.South - 0.5f);
            Assert.Less(middle + Finale.FarSize, CityBackdrop.North + 0.5f);
        }

        [TestCase(0, 8, 0)]
        [TestCase(1, 8, 14400)]
        [TestCase(0, 20, 7200)]
        [TestCase(7200, 20, 7200)]
        [TestCase(7201, 20, 21600)]
        [TestCase(9600, 8, 14400)]
        public void TheNextTimeItsAnHour(long ticks, int hour, long next)
        {
            Assert.AreEqual(next, DayCycle.NextAt(ticks, hour));
            Assert.AreEqual(hour, DayCycle.HourAt(next), 0.0001f);
        }
    }
}
