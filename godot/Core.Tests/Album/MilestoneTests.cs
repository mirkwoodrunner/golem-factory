using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Album;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Menus;
using GolemFactory.Save;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.Album
{
    /// <summary>Milestones and their pictures (docs/photo-milestones-design.md §2, §4, §5).</summary>
    public class MilestoneTests
    {
        private const float Frame = 1f / 60f;

        private static readonly string[] StageNames = { "Foundation", "The Movement", "Aether Illumination", "The Chronometer" };

        private static MilestoneFacts Facts(int golems = 0, long goods = 0, int stagesDone = 0, bool complete = false, int contracts = 0,
            bool docks = false, string first = null, string record = null) =>
            new MilestoneFacts(golems, goods, stagesDone, StageNames.Length, complete, contracts, docks, first, record,
                n => n >= 1 && n <= StageNames.Length ? StageNames[n - 1] : null);

        private static MilestoneAlbum Begun()
        {
            var album = new MilestoneAlbum();
            album.Check(Facts(), 0);
            return album;
        }

        // --- Which have passed ------------------------------------------------------------------

        [Test]
        public void EveryMilestone_PassesOnItsFact_InTheOrderAFactoryMeetsThem_WithItsTitle()
        {
            var passed = Milestones.Passed(Facts(golems: 100, goods: 100000, stagesDone: 4, complete: true, contracts: 1, docks: true,
                first: "Scavenger #1", record: "Bessie #5")).ToList();
            CollectionAssert.AreEqual(new[]
            {
                "first-golem", "golems-10", "golems-100", "goods-1000", "goods-100000", "tower-stage-1", "tower-stage-2", "tower-stage-3",
                "tower-finished", "first-contract", "docks-open", "golem-1000",
            }, passed.Select(p => p.Id), "the 12 of decision 2: the last stage is the finished tower's, not a stage's");
            CollectionAssert.AreEqual(new[]
            {
                "Your first golem: Scavenger #1", "10 golems at work", "100 golems at work", "1,000 goods made", "100,000 goods made",
                "The tower's Foundation is built", "The tower's Movement is built", "The tower's Aether Illumination is built",
                "The first lantern over the square", "The city's first contract", "The Docks open", "Bessie #5: 1,000 goods on its record",
            }, passed.Select(p => p.Title));
        }

        [Test]
        public void JustShortOfEachFact_NothingPasses()
        {
            CollectionAssert.IsEmpty(Milestones.Passed(Facts(golems: 9, goods: 999)).ToList());
            CollectionAssert.AreEqual(new[] { "golems-10", "goods-1000" }, Milestones.Passed(Facts(golems: 10, goods: 1000)).Select(p => p.Id), "on the dot");
            CollectionAssert.AreEqual(new[] { "golems-10", "golems-100", "goods-1000", "goods-100000" },
                Milestones.Passed(Facts(golems: 100, goods: 100000)).Select(p => p.Id));
            CollectionAssert.AreEqual(new[] { "first-golem", "golems-10", "goods-1000" },
                Milestones.Passed(Facts(golems: 99, goods: 99999, first: "Scavenger #1")).Select(p => p.Id));
            CollectionAssert.AreEqual(new[] { "tower-stage-1", "tower-stage-2" },
                Milestones.Passed(Facts(stagesDone: 2)).Select(p => p.Id), "two stages: no third, and no finished tower");
        }

        [Test]
        public void EachIsFramedWhereItHappened()
        {
            Assert.AreEqual(MilestonePlace.Tower, Milestones.PlaceOf("tower-stage-2"));
            Assert.AreEqual(MilestonePlace.Tower, Milestones.PlaceOf(Milestones.TowerFinished));
            Assert.AreEqual(MilestonePlace.Office, Milestones.PlaceOf(Milestones.FirstContract));
            Assert.AreEqual(MilestonePlace.Docks, Milestones.PlaceOf(Milestones.DocksOpen));
            foreach (string id in new[] { Milestones.FirstGolem, Milestones.Golems100, Milestones.Goods1000, Milestones.RecordGolem })
            {
                Assert.AreEqual(MilestonePlace.Floor, Milestones.PlaceOf(id), id);
            }
        }

        [Test]
        public void TheFloorsFrame_HoldsTheWholeFloor_AsItGrowsNorth_AtEitherShapeOfScreen()
        {
            var bounds = new FloorBounds();
            foreach (float aspect in new[] { 16f / 9f, 16f / 10f, 4f / 3f })
            {
                (Vector2 middle, float half) = Milestones.Frame(MilestonePlace.Floor, bounds, aspect);
                Assert.LessOrEqual(middle.y - half, -FloorLayout.HalfExtent - 0.5f, "the south row");
                Assert.GreaterOrEqual(middle.y + half, bounds.NorthExtent + 0.5f, "the north row");
                Assert.GreaterOrEqual(half * aspect, FloorLayout.HalfExtent + 0.5f, "east to west");
                Assert.AreEqual(0f, middle.x);
            }
            (Vector2 _, float before) = Milestones.Frame(MilestonePlace.Floor, bounds, 16f / 9f);
            bounds.Expand(4);
            (Vector2 grown, float after) = Milestones.Frame(MilestonePlace.Floor, bounds, 16f / 9f);
            Assert.Greater(after, before, "a grown floor is a wider picture");
            Assert.GreaterOrEqual(grown.y + after, bounds.NorthExtent + 0.5f);
        }

        [Test]
        public void TheCaption_SaysTheDayTheHourAndTheGolemsAtWork()
        {
            Assert.AreEqual("Day 1 · 8:00 AM · 1 golem at work", Milestones.Detail(0, 1));
            long ticks = DayCycle.TicksPerHour * (24 * 40 + 12) + DayCycle.TicksPerStep * 12;
            Assert.AreEqual("Day 41 · 8:12 PM · 112 golems at work", Milestones.Detail(ticks, 112));
            Assert.AreEqual("A milestone: 100 golems at work", Milestones.Note("100 golems at work"));
            Assert.AreEqual("milestone-golems-100.png", Milestones.FileName(Milestones.Golems100));
        }

        // --- The album --------------------------------------------------------------------------

        [Test]
        public void TheFirstCheck_MarksWhatsAlreadyTrue_AsBefore_WithNoPictureOrNote()
        {
            var album = new MilestoneAlbum();
            var reached = new List<string>();
            album.Reached += m => reached.Add(m.Id);
            album.Check(Facts(golems: 12, goods: 5000, first: "Scavenger #1"), 0);
            Assert.IsTrue(album.Started);
            CollectionAssert.AreEqual(new[] { "first-golem", "golems-10", "goods-1000" }, album.Before);
            CollectionAssert.IsEmpty(album.Passed, "an older save takes no burst of pictures of things long past");
            CollectionAssert.IsEmpty(reached);

            album.Check(Facts(golems: 100, goods: 5000, first: "Scavenger #1"), 0);
            CollectionAssert.AreEqual(new[] { "golems-100" }, album.Passed.Select(m => m.Id), "what passes after that is the album's");
            CollectionAssert.AreEqual(new[] { "golems-100" }, reached);
        }

        [Test]
        public void AMilestonePassesOnce_WithTheTimeItPassed()
        {
            MilestoneAlbum album = Begun();
            var reached = new List<Milestone>();
            album.Reached += reached.Add;
            album.Check(Facts(golems: 1, first: "Scavenger #1"), DayCycle.TicksPerHour * 2);
            album.Check(Facts(golems: 1, first: "Rusty #1"), DayCycle.TicksPerHour * 30);
            album.Check(Facts(golems: 0), DayCycle.TicksPerHour * 31);
            Assert.AreEqual(1, reached.Count, "the golem renamed, or gone, and come back: still once");
            Milestone first = album.Passed.Single();
            Assert.AreEqual("Your first golem: Scavenger #1", first.Title);
            Assert.AreEqual("Day 1 · 10:00 AM · 1 golem at work", first.Detail);
            Assert.IsNull(first.Picture);
        }

        [Test]
        public void TheFactsAreReadTwiceASecond_NotEveryFrame()
        {
            MilestoneAlbum album = Begun();
            int asked = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                album.Advance(Frame, () =>
                {
                    asked++;
                    return Facts();
                }, 0);
            }
            Assert.That(asked, Is.InRange(1, 3));
        }

        [Test]
        public void ThePicturesWait_TheirTurnInOrder_AndTheirPlace()
        {
            MilestoneAlbum album = Begun();
            album.Check(Facts(golems: 10, stagesDone: 1, first: "Scavenger #1"), 0);
            CollectionAssert.AreEqual(new[] { "first-golem", "golems-10", "tower-stage-1" }, album.Passed.Select(m => m.Id));

            Assert.AreEqual("first-golem", album.NextPicture(_ => true).Id);
            Assert.AreEqual("tower-stage-1", album.NextPicture(m => m.Place == MilestonePlace.Tower).Id, "the street's while the player is out");
            Assert.IsNull(album.NextPicture(_ => false));

            Milestone first = album.NextPicture(_ => true);
            int version = album.Version;
            album.Pictured(first, Milestones.FileName(first.Id));
            Assert.AreEqual("milestone-first-golem.png", first.Picture);
            Assert.Greater(album.Version, version);
            Assert.AreEqual("golems-10", album.NextPicture(_ => true).Id);

            album.Pictured(album.NextPicture(_ => true), null);
            Assert.AreEqual("tower-stage-1", album.NextPicture(_ => true).Id, "one that couldn't be written waits for the next session");
        }

        [Test]
        public void TheAlbum_IsSaved_AndAnOlderSaveIsGivenAnIdAndBeginsAtItsLoad()
        {
            MilestoneAlbum album = Begun();
            album.Check(Facts(golems: 10, first: "Scavenger #1"), 0);
            album.Pictured(album.Passed[0], "milestone-first-golem.png");

            var back = new MilestoneAlbum();
            back.Restore(album.Capture());
            Assert.AreEqual(album.GameId, back.GameId);
            Assert.IsTrue(back.Started);
            CollectionAssert.AreEqual(album.Passed.Select(m => m.Id + m.Title + m.Detail + m.Picture), back.Passed.Select(m => m.Id + m.Title + m.Detail + m.Picture));
            Assert.AreEqual("golems-10", back.NextPicture(_ => true).Id, "a picture not taken before the save is taken after the load");

            back.Restore(null);
            Assert.AreNotEqual(album.GameId, back.GameId, "an older save: a game of its own");
            Assert.IsFalse(back.Started);
            CollectionAssert.IsEmpty(back.Passed);
            back.Check(Facts(golems: 10, first: "Scavenger #1"), 0);
            CollectionAssert.IsEmpty(back.Passed, "it begins at its load");

            var later = new AlbumEntry { gameId = "abc", started = true };
            later.passed.Add(new MilestoneEntry { id = "a-later-milestone", title = "Something new", detail = "Day 9", picture = "" });
            back.Restore(later);
            Assert.AreEqual("a-later-milestone", back.Passed.Single().Id, "a load never clamps: a milestone this build doesn't know is kept");
            Assert.AreEqual("abc", back.Capture().gameId);
            Assert.AreEqual("a-later-milestone", back.Capture().passed.Single().id);
        }

        [Test]
        public void NewGames_HaveTheirOwnIds_ThatAreFolderNames()
        {
            string a = new MilestoneAlbum().GameId, b = new MilestoneAlbum().GameId;
            Assert.AreNotEqual(a, b);
            StringAssert.IsMatch("^[0-9a-f]{32}$", a);
        }

        // --- On the world -----------------------------------------------------------------------

        [Test]
        public void OnTheWorld_AGolemBuilt_PassesItsMilestone_WithANoteInTheOverview()
        {
            SandboxWorld world = CrateWorld.Compose();
            Run(world, 1f);
            Assert.IsTrue(world.Album.Started);
            CollectionAssert.IsEmpty(world.Album.Before, "a new game: nothing had passed");

            GolemEntity golem = Build(world);
            Run(world, 1f);
            Milestone first = world.Album.Passed.Single();
            Assert.AreEqual(Milestones.FirstGolem, first.Id);
            Assert.AreEqual("Your first golem: " + GolemFactory.UI.GolemNames.Short(golem), first.Title);
            Assert.IsTrue(world.Alerts.Log.Entries.Any(e => e.IsNote && e.Text == "A milestone: " + first.Title), "a note, the way a contract's is");
            Assert.IsFalse(world.Screens.AnyOpen, "nothing interrupts");
        }

        [Test]
        public void OnTheWorld_AGolemsRecord_PassesItsMilestone()
        {
            SandboxWorld world = CrateWorld.Compose();
            GolemEntity golem = Build(world);
            Run(world, 1f);
            golem.Record.NoteMade(ItemType.Gear, Milestones.RecordGoods - 1);
            Run(world, 1f);
            Assert.IsFalse(world.Album.Has(Milestones.RecordGolem));
            golem.Record.NoteMoved(1);
            Run(world, 1f);
            Assert.IsTrue(world.Album.Has(Milestones.RecordGolem), "made and moved, as the record counts them");
        }

        [Test]
        public void OnTheWorld_TheFloorsPictureWaitsForTheRoof_AndNoneIsTakenInPhotoMode()
        {
            SandboxWorld world = CrateWorld.Compose();
            Run(world, 1f);
            Build(world);
            Run(world, 1f);
            world.Interactor.Position = new Vector3(0f, 0f, 0f);
            Run(world, 1f);
            Assert.AreEqual(Milestones.FirstGolem, world.NextPicture?.Id, "inside: the floor can be seen");

            Assert.IsTrue(world.OpenPhoto(Vector2.zero));
            Run(world, 0.1f);
            Assert.IsNull(world.NextPicture, "photo mode turns the hour: the picture waits");
            world.Photo.Close();

            world.Interactor.Position = new Vector3(0f, -FloorLayout.HalfExtent - 4f, 0f);
            Run(world, 1f);
            Assert.Greater(world.WorkshopView.Roof, 0f);
            Assert.IsNull(world.NextPicture, "from the street the roof is on: it waits for the player to go in");
        }

        [Test]
        public void OnTheWorld_TheAlbumIsSaved_AndComesBackWithTheLoad()
        {
            string folder = Path.Combine(Path.GetTempPath(), "gf-album-" + Guid.NewGuid().ToString("N"));
            try
            {
                SandboxWorld world = CrateWorld.Compose();
                Run(world, 1f);
                Build(world);
                Run(world, 1f);
                world.Album.Pictured(world.Album.Passed[0], "milestone-first-golem.png");
                Directory.CreateDirectory(folder);
                string path = SaveSlots.PathIn(folder, SaveSlots.ManualKey(1));
                world.SaveTo(path);
                string id = world.Album.GameId;

                SandboxWorld other = CrateWorld.Compose();
                Assert.AreNotEqual(id, other.Album.GameId);
                other.LoadFrom(path);
                Assert.AreEqual(id, other.Album.GameId, "the game's pictures stay its own");
                Assert.AreEqual("milestone-first-golem.png", other.Album.Passed.Single().Picture);
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Test]
        public void AGamesFolder_GoesOnlyWhenNoSaveOfItsGameIsLeft()
        {
            string folder = Path.Combine(Path.GetTempPath(), "gf-albums-" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (string game in new[] { "kept", "played", "gone" })
                {
                    Directory.CreateDirectory(AlbumFolders.For(folder, game));
                    File.WriteAllText(Path.Combine(AlbumFolders.For(folder, game), "milestone-first-golem.png"), "picture");
                }
                SaveFileIO.WriteToFile(new SaveData { album = new AlbumEntry { gameId = "kept" } }, SaveSlots.PathIn(folder, SaveSlots.ManualKey(2)));
                SaveFileIO.WriteToFile(new SaveData(), SaveSlots.PathIn(folder, SaveSlots.AutosaveKey)); // an older save names none

                Assert.AreEqual(1, AlbumFolders.Sweep(folder, keep: "played"));
                Assert.IsTrue(Directory.Exists(AlbumFolders.For(folder, "kept")), "a save names it");
                Assert.IsTrue(Directory.Exists(AlbumFolders.For(folder, "played")), "the game being played");
                Assert.IsFalse(Directory.Exists(AlbumFolders.For(folder, "gone")));

                File.WriteAllText(SaveSlots.PathIn(folder, SaveSlots.ManualKey(3)), "{ not a save");
                Assert.AreEqual(0, AlbumFolders.Sweep(folder, keep: null), "a save that can't be read might name one: nothing goes");
                Assert.IsTrue(Directory.Exists(AlbumFolders.For(folder, "played")));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        // --- Helpers ----------------------------------------------------------------------------

        private static void Run(SandboxWorld world, float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                world.Advance(Frame);
            }
        }

        private static GolemEntity Build(SandboxWorld world)
        {
            world.Wallet.Pack.SetCapacityPerType(100000);
            foreach (string good in new[] { ItemType.Scrap, ItemType.Brass, ItemType.IronPlate, ItemType.Coke, ItemType.Coal, ItemType.Gear })
            {
                CrateWorld.Give(world, good, 1000);
            }
            Assert.IsTrue(world.StarterStation.TryConstructGolem(world.Definitions.Chassis["ClockworkScavenger"], out GolemEntity golem));
            golem.SetPlacement(new Vector2Int(0, 2), Facing.East);
            return golem;
        }
    }
}
