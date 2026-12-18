using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Album;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.Settings;
using GolemFactory.Tests.EditMode;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Tests.Album
{
    /// <summary>Photo mode (docs/photo-milestones-design.md §1), on the world the game composes.</summary>
    public class PhotoModeTests
    {
        private const float Frame = 1f / 60f;

        private SandboxWorld _world;

        private sealed class AScreen : IClosableScreen
        {
            public bool IsOpen { get; set; }
            public void Close() => IsOpen = false;
        }

        [SetUp]
        public void SetUp()
        {
            _world = CrateWorld.Compose();
            KeyNames.Bindings = null;
            KeyNames.Pad = false;
        }

        [TearDown]
        public void TearDown()
        {
            KeyNames.Bindings = null;
            KeyNames.Pad = false;
        }

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                _world.Advance(Frame);
            }
        }

        // --- Opening and closing ----------------------------------------------------------------

        [Test]
        public void Opening_IsAFullScreen_AndTheCameraGoesWhereTheViewIs()
        {
            Assert.IsTrue(_world.OpenPhoto(new Vector2(2f, 3f)));
            Assert.IsTrue(_world.Photo.IsOpen);
            Assert.IsTrue(_world.Screens.AnyOpen, "the HUD, the guide and the player's keys step aside");
            Assert.AreEqual(CameraFocus.Photo, _world.Camera.Focus);
            Assert.AreEqual(new Vector2(2f, 3f), _world.Photo.Point);

            _world.Photo.Close();
            Assert.IsFalse(_world.Screens.AnyOpen);
            Assert.AreEqual(CameraFocus.Player, _world.Camera.Focus, "back to the player");
        }

        [Test]
        public void ItWontOpen_OverAScreen_OnTheTitle_OrInTheTowersEvent_AndAnotherScreenClosesIt()
        {
            var screen = new AScreen { IsOpen = true };
            _world.Screens.Register(screen);
            Assert.IsFalse(_world.OpenPhoto(Vector2.zero), "over a screen");
            screen.IsOpen = false;

            _world.Camera.BeginShowcase(Vector2.zero);
            Assert.IsFalse(_world.OpenPhoto(Vector2.zero), "on the title");
            _world = CrateWorld.Compose();

            _world.Camera.BeginTowerEvent(1, "Foundation");
            Assert.IsFalse(_world.OpenPhoto(Vector2.zero), "the tower's event");
            Assert.IsFalse(_world.Photo.IsOpen);
        }

        [Test]
        public void TheTowersEvent_TakesTheCamera_AndPhotoModeCloses()
        {
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            _world.Photo.TurnHour(1, 2f, _world.Sky.ShownHour);
            Run(0.1f);
            _world.Camera.BeginTowerEvent(2, "The Movement");
            Run(0.1f);
            Assert.IsFalse(_world.Photo.IsOpen, "the moment is the player's to see");
            Assert.AreEqual(CameraFocus.TowerEvent, _world.Camera.Focus, "and the event keeps the camera");
            Assert.IsNull(_world.Sky.LookHour, "the light is the hour it is again");
        }

        // --- Looking around ---------------------------------------------------------------------

        [Test]
        public void TheView_MovesBySharesOfTheScreen_AndStaysWhereThePlayerCouldStand()
        {
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            _world.Photo.Move(new Vector2(1f, 0f), 10f, 0.5f);
            Assert.AreEqual(PhotoMode.PanViewsPerSecond * 10f * 0.5f, _world.Photo.Point.x, 1e-4f, "half a second at Normal");
            _world.Photo.Move(new Vector2(1f, 1f), 3f, 0.5f);
            Assert.AreEqual(Math.Sqrt(0.5) * PhotoMode.PanViewsPerSecond * 3f * 0.5f, _world.Photo.Point.y, 1e-4f, "a diagonal is no faster");

            for (int i = 0; i < 100; i++)
            {
                _world.Photo.Move(new Vector2(0f, 1f), 15f, 1f);
            }
            Assert.AreEqual(_world.Bounds.NorthExtent, _world.Photo.Point.y, 1e-4f, "the north wall");
            for (int i = 0; i < 100; i++)
            {
                _world.Photo.Move(new Vector2(1f, -1f), 15f, 1f);
            }
            Assert.AreEqual(FloorLayout.StreetHalfExtent, _world.Photo.Point.x, 1e-4f, "the street's east end, with the Docks shut");
            Assert.LessOrEqual(_world.Photo.Point.x, CityBackdrop.East);
            Assert.GreaterOrEqual(_world.Photo.Point.y, CityBackdrop.South);
        }

        [Test]
        public void TheZoom_HasOneLevelCloser_AndThePlayersComesBack()
        {
            _world.Camera.ZoomStep(-1);
            Assert.AreEqual(15f, _world.Camera.TargetSize, "the player was at Wide");
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            Assert.AreEqual(15f, _world.Camera.TargetSize, "photo mode starts where the player was");
            for (int i = 0; i < 10; i++)
            {
                _world.Camera.ZoomStep(1);
            }
            Assert.AreEqual(2f, _world.Camera.TargetSize, "closer than Close");
            Assert.IsFalse(CameraDirector.ZoomLevels.Contains(2f), "and only here");
            _world.Photo.Close();
            Assert.AreEqual(15f, _world.Camera.TargetSize, "the player's own zoom");
        }

        [Test]
        public void TheRoof_FollowsTheView_AndAToolInHandDoesntLiftIt()
        {
            _world.Interactor.Position = new Vector3(0f, 0f, 0f);
            PlaceableBuilding belt = _world.Placeables.Single(p => p.Key == "BeltPrefab").Prefab;
            _world.Build.SetActivePrefab(belt);
            Assert.IsTrue(_world.Build.IsBuildToolActive);
            Run(1f);
            Assert.AreEqual(0f, _world.WorkshopView.Roof, "a tool in hand: every cell can be seen");

            Assert.IsTrue(_world.OpenPhoto(new Vector2(0f, -FloorLayout.HalfExtent - 4f)));
            Run(1f);
            Assert.IsFalse(_world.WorkshopView.Indoors, "the view is out on the street");
            Assert.AreEqual(1f, _world.WorkshopView.Roof, "and from there the workshop has its roof on");
            _world.Photo.Close();
            Run(1f);
            Assert.AreEqual(0f, _world.WorkshopView.Roof, "back with the player, inside, tool in hand");
        }

        // --- The hour ---------------------------------------------------------------------------

        [Test]
        public void TheHour_TurnsTheLightOnly_AndClosingGivesItBack()
        {
            Run(0.1f);
            long ticks = _world.Sky.Ticks;
            float hour = _world.Sky.Hour;
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            Assert.IsNull(_world.Photo.Hour, "the hour it is, until turned");

            // Round to nine at night: the lamps come on.
            float toNight = ((21f - hour) % 24f + 24f) % 24f;
            _world.Photo.TurnHour(1, toNight / PhotoMode.HoursPerSecond, _world.Sky.ShownHour);
            _world.Clock.Pause();
            Run(0.1f);
            Assert.AreEqual(21f, _world.Sky.ShownHour, 1e-3f);
            Assert.IsTrue(_world.Sky.LampsLit, "the lamps are lit in the picture");
            Assert.AreEqual(ticks, _world.Sky.Ticks, "the city's clock didn't move");
            Assert.AreEqual(hour, _world.Sky.Hour, 1e-4f);
            Assert.AreEqual(_world.Sky.Ticks, _world.Sky.HandsTicks, "the tower's hands tell the hour it is");

            _world.Photo.TurnHour(1, 4f, _world.Sky.ShownHour);
            Assert.AreEqual(9f, _world.Photo.Hour.Value, 1e-3f, "round past midnight");
            _world.Photo.TurnHour(-1, 4f, _world.Sky.ShownHour);
            Assert.AreEqual(21f, _world.Photo.Hour.Value, 1e-3f, "and back");

            _world.Photo.Close();
            Run(0.1f);
            Assert.IsNull(_world.Sky.LookHour);
            Assert.AreEqual(hour, _world.Sky.ShownHour, 1e-3f);
        }

        [Test]
        public void TheHour_TurnsWithDayAndNightOff_FromNoon()
        {
            _world.Sky.AlwaysDay = true;
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            Assert.AreEqual(DayCycle.Noon, _world.Sky.ShownHour);
            _world.Photo.TurnHour(1, 1f, _world.Sky.ShownHour);
            Run(Frame);
            Assert.AreEqual(DayCycle.Noon + PhotoMode.HoursPerSecond, _world.Sky.ShownHour, 1e-3f, "the picture's own hour");
            _world.Photo.Close();
            Run(Frame);
            Assert.AreEqual(DayCycle.Noon, _world.Sky.ShownHour, "the setting's noon again");
        }

        // --- Badges, the note and the flash ------------------------------------------------------

        [Test]
        public void TheBadges_GoWithTheHud_AndComeBackOnlyIfThePlayerBringsThem()
        {
            Assert.IsFalse(_world.BadgesHidden);
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            Assert.IsTrue(_world.BadgesHidden);
            _world.Photo.ToggleBadges();
            Assert.IsFalse(_world.BadgesHidden, "brought back");
            _world.Photo.Close();
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            Assert.IsTrue(_world.BadgesHidden, "each time photo mode opens, they go");
            _world.Photo.Close();

            var screen = new AScreen();
            _world.Screens.Register(screen);
            screen.IsOpen = true;
            Assert.IsTrue(_world.BadgesHidden, "over any other screen, as before");
        }

        [Test]
        public void APicture_FlashesAndSaysWhereItIs_ThenBoth_Fade()
        {
            Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
            _world.Photo.Taken(7, "Pictures/Golem Factory", flash: true);
            Assert.AreEqual("Taken · photo 7 · in Pictures/Golem Factory", _world.Photo.Note);
            Assert.AreEqual(1f, _world.Photo.Flash);
            Run(PhotoMode.FlashSeconds + Frame);
            Assert.AreEqual(0f, _world.Photo.Flash);
            Assert.IsNotNull(_world.Photo.Note);
            Run(PhotoMode.NoteSeconds);
            Assert.IsNull(_world.Photo.Note);

            _world.Photo.Taken(8, "Pictures/Golem Factory", flash: false);
            Assert.AreEqual(0f, _world.Photo.Flash, "Reduced motion: no flash");
            _world.Photo.Failed();
            Assert.AreEqual(PhotoText.Failed, _world.Photo.Note);
        }

        // --- Looks only -------------------------------------------------------------------------

        [Test]
        public void TheFactoryRunsTickForTickTheSame_WithPhotoModeOpenOrNot()
        {
            List<string> Minute(bool photo)
            {
                _world = CrateWorld.Compose();
                _world.Wallet.Pack.SetCapacityPerType(100000);
                foreach (string good in new[] { ItemType.Scrap, ItemType.Brass, ItemType.IronPlate, ItemType.Coke, ItemType.Coal, ItemType.Gear })
                {
                    CrateWorld.Give(_world, good, 1000);
                }
                ICrate from = CrateWorld.PlaceDepot(_world, new Vector2Int(-1, 2));
                CrateWorld.PlaceDepot(_world, new Vector2Int(1, 2));
                CrateTransfer.Put(_world.Wallet.Pack, from, ItemType.Scrap, 20);
                var boiler = CrateWorld.Place(_world, "BoilerPrefab", new Vector2Int(0, 3)).GetPart<PlaceableBoiler>();
                Assert.IsTrue(_world.Interactor.TryRefuelBoiler(boiler), _world.Interactor.LastStatusMessage);
                Assert.IsTrue(_world.StarterStation.TryConstructGolem(_world.Definitions.Chassis["ClockworkScavenger"], out GolemEntity golem));
                golem.SetPlacement(new Vector2Int(0, 2), Facing.East);
                golem.Program.logicCore = _world.Definitions.LogicCores["AlwaysOnCore"];
                Assert.IsTrue(golem.Program.TryAddAppendage(_world.Definitions.Appendages["HaulScrap"]));
                Assert.IsTrue(golem.Program.TryAddAppendage(_world.Definitions.Appendages["PushOutput"]));
                _world.Clock.Play();
                if (photo)
                {
                    Assert.IsTrue(_world.OpenPhoto(Vector2.zero));
                    _world.Photo.ToggleBadges();
                }
                var ticks = new List<string>();
                for (int frame = 0; frame < 3600; frame++)
                {
                    if (photo)
                    {
                        _world.Photo.Move(new Vector2(frame % 600 < 300 ? 1f : -1f, 0f), 10f, Frame);
                        _world.Photo.TurnHour(1, Frame, _world.Sky.ShownHour);
                    }
                    _world.Advance(Frame);
                    ticks.Add($"{_world.Clock.CurrentTick} {golem.Program.State} {golem.Program.CurrentStepIndex} {golem.Program.StepProgressTicks} {golem.Mood} " +
                              $"{golem.CompletedCycles} {_world.Build.Buildings.Single(b => !b.IsRemoved && b.Cell == new Vector2Int(1, 2)).GetPart<ICrate>().Buffer.GetQuantity(ItemType.Scrap)}");
                }
                return ticks;
            }
            List<string> plain = Minute(false);
            CollectionAssert.AreEqual(plain, Minute(true));
            Assert.AreNotEqual(plain[0], plain[^1]);
        }

        // --- The words --------------------------------------------------------------------------

        [Test]
        public void TheKeys_NameTheDeviceInHand_AndTheHourShown()
        {
            Assert.AreEqual("WASD look around · Wheel zoom · [ ] 8:12 PM · B badges · E take · Space pause · Escape back", PhotoText.Keys(20.2f));
            KeyNames.Pad = true;
            Assert.AreEqual("the left stick look around · Up and Down zoom · L1 R1 12:00 AM · Y badges · A take · View pause · B back", PhotoText.Keys(0f));
            KeyNames.Pad = false;

            KeyBindings keys = KeyBindings.Defaults();
            keys.Rebind("interact", "F");
            KeyNames.Bindings = keys;
            StringAssert.Contains("F take", PhotoText.Keys(12f), "a rebind reaches it");
            Assert.AreEqual("12:00 PM", PhotoText.HourName(12f));
            Assert.AreEqual("11:59 PM", PhotoText.HourName(23.999f));
            Assert.AreEqual("12:00 AM", PhotoText.HourName(24f));
        }

        [Test]
        public void AFixedKey_GivesWayToAKeyThePlayerBoundToLookAroundTakeOrLeave()
        {
            Assert.IsTrue(PhotoText.MeansItself(PhotoText.BadgesKey));
            Assert.IsTrue(PhotoText.MeansItself(PhotoText.HourBackKey));

            KeyBindings keys = KeyBindings.Defaults();
            keys.Rebind("move_left", "B");
            keys.Rebind("build_undo", PhotoText.HourOnKey);
            KeyNames.Bindings = keys;
            Assert.IsFalse(PhotoText.MeansItself(PhotoText.BadgesKey), "B walks left for this player, so it looks left");
            Assert.IsTrue(PhotoText.MeansItself(PhotoText.HourOnKey), "undo does nothing in photo mode: ] turns the hour");
        }

        [Test]
        public void APicturesFile_IsNamedByTheComputersClock_AndNeverWritesOverAnother()
        {
            var now = new DateTime(2026, 12, 17, 20, 12, 33);
            Assert.AreEqual("Golem Factory 2026-12-17 20.12.33.png", PhotoText.FileName(now));
            var taken = new HashSet<string> { "Golem Factory 2026-12-17 20.12.33.png", "Golem Factory 2026-12-17 20.12.33 (2).png" };
            Assert.AreEqual("Golem Factory 2026-12-17 20.12.33 (3).png", PhotoText.UniqueFileName(now, taken.Contains));
            Assert.IsTrue(PhotoText.IsPhoto("Golem Factory 2026-12-17 20.12.33 (3).png"));
            Assert.IsFalse(PhotoText.IsPhoto("holiday.png"));
        }

        [Test]
        public void PhotoMode_HasItsOwnKey_P_AndAnOlderSettingsFileGetsIt()
        {
            CollectionAssert.AreEqual(new[] { "P" }, KeyBindings.Defaults().Get(KeyNames.PhotoAction));
            Assert.AreEqual("P", KeyNames.Photo);

            var pairs = new GameSettings().ToPairs();
            pairs.Remove("key." + KeyNames.PhotoAction);
            CollectionAssert.AreEqual(new[] { "P" }, GameSettings.FromPairs(pairs).Keys.Get(KeyNames.PhotoAction));

            pairs["key.interact"] = "P";
            KeyBindings older = GameSettings.FromPairs(pairs).Keys;
            CollectionAssert.AreEqual(new[] { "P" }, older.Get("interact"), "the player's keys stay");
            Assert.AreEqual(1, older.Get(KeyNames.PhotoAction).Count);
            Assert.AreNotEqual("P", older.Get(KeyNames.PhotoAction)[0], "and photo mode takes a spare");
        }
    }
}
