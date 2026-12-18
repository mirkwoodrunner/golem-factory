using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GolemFactory.Album;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.Save;
using GolemFactory.Tests.EditMode;
using GolemFactory.World;

namespace GolemFactory.Tests.Album
{
    /// <summary>The workshop's wall, its frames and the view of one (docs/photo-milestones-design.md §3).</summary>
    public class WallTests
    {
        private const float Frame = 1f / 60f;
        private const string Taken = "Day 2 · 9:00 AM · 3 golems at work";

        private static MilestoneFacts Facts(int golems = 0, long goods = 0, int stagesDone = 0, bool complete = false, int contracts = 0,
            bool docks = false, string first = null, string record = null) =>
            new MilestoneFacts(golems, goods, stagesDone, 4, complete, contracts, docks, first, record, n => "Stage " + n);

        private static readonly MilestoneFacts All = Facts(golems: 100, goods: 100000, stagesDone: 4, complete: true, contracts: 1, docks: true,
            first: "Scavenger #1", record: "Bessie #5");

        private static MilestoneAlbum Begun(MilestoneFacts? before = null)
        {
            var album = new MilestoneAlbum();
            album.Check(before ?? Facts(), 0);
            return album;
        }

        // --- The places -------------------------------------------------------------------------

        [Test]
        public void EighteenPlaces_OnTheSegmentsWithoutALamp_FromTheWest()
        {
            Assert.AreEqual(18, AlbumWall.Places, "the 25 segments of wall but its 7 lamps");
            CollectionAssert.AreEqual(AlbumWall.Columns.OrderBy(c => c), AlbumWall.Columns, "numbered from the west");
            foreach (int column in AlbumWall.Columns)
            {
                Assert.AreNotEqual(0, ((column % SandboxLayout.LampSpacing) + SandboxLayout.LampSpacing) % SandboxLayout.LampSpacing,
                    $"column {column} has a lamp");
                Assert.LessOrEqual(Math.Abs(column), FloorLayout.HalfExtent);
            }
            var lamps = SandboxLayout.Walls().Where(p => p.HasSconce).Select(p => (int)p.Anchor.x);
            CollectionAssert.IsEmpty(AlbumWall.Columns.Intersect(lamps), "the wall's own lamps");
        }

        [Test]
        public void AFrame_HangsOnTheNorthWallsLine_AndMovesNorthWithIt()
        {
            Vector3 at = AlbumWall.Position(0, FloorLayout.DefaultNorthExtent);
            Assert.AreEqual(AlbumWall.Columns[0], at.x);
            Assert.AreEqual(FloorLayout.DefaultNorthExtent + 0.5f, at.y);
            Assert.AreEqual(FloorLayout.DefaultNorthExtent + 4.5f, AlbumWall.Position(0, FloorLayout.DefaultNorthExtent + 4).y);
        }

        // --- What hangs where -------------------------------------------------------------------

        [Test]
        public void Milestones_HangAsTheyPass_FromTheWest_AndThoseFromBeforeTheAlbumDont()
        {
            MilestoneAlbum album = Begun(Facts(golems: 10, first: "Scavenger #1"));
            CollectionAssert.IsEmpty(album.Wall, "what had passed before the album began has no picture to hang");

            album.Check(Facts(golems: 10, goods: 1000, first: "Scavenger #1"), 100);
            album.Check(Facts(golems: 10, goods: 1000, contracts: 1, first: "Scavenger #1"), 200);
            CollectionAssert.AreEqual(new[] { Milestones.Goods1000, Milestones.FirstContract }, album.Wall.Select(f => f.Milestone.Id));
            CollectionAssert.AreEqual(new[] { 0, 1 }, album.Wall.Select(f => f.Place));
            WallFrame frame = album.Wall[0];
            Assert.AreEqual("1,000 goods made", frame.Title);
            Assert.AreEqual(Milestones.DayOf(frame.Detail) + " · 1,000 goods made", frame.Caption);
            StringAssert.StartsWith("Day ", frame.Caption);
            Assert.IsNull(frame.Picture, "until it's taken");
            album.Pictured(album.Passed[0], "milestone-goods-1000.png");
            Assert.AreEqual("milestone-goods-1000.png", frame.Picture, "the milestone's picture is the frame's");
        }

        [Test]
        public void Photos_HangInTheNextFreePlace_ButTheMilestonesToComeKeepTheirs()
        {
            MilestoneAlbum album = Begun();
            Assert.AreEqual(12, album.StillToCome);
            Assert.AreEqual(6, album.PhotoRoom, "decision 2: 12 milestones leave 6 of the 18 places for photos");
            Assert.AreEqual("photo-1.png", album.NextPhotoFile);

            WallFrame first = album.HangPhoto(Taken);
            Assert.AreEqual(0, first.Place);
            Assert.IsTrue(first.IsPhoto);
            Assert.AreEqual(1, first.Number);
            Assert.AreEqual("photo-1.png", first.Picture);
            Assert.AreEqual("Day 2 · Your photo", first.Caption);

            album.Check(Facts(goods: 1000), 100);
            Assert.AreEqual(1, album.Wall.Single(f => !f.IsPhoto).Place, "a milestone takes the next free place too");

            while (album.PhotoRoom > 0)
            {
                Assert.IsNotNull(album.HangPhoto(Taken));
            }
            Assert.AreEqual(6, album.Wall.Count(f => f.IsPhoto));
            Assert.IsNull(album.HangPhoto(Taken), "the rest are kept");
            Assert.AreEqual(6, album.PhotosHung);

            album.Check(All, 300);
            Assert.AreEqual(AlbumWall.Places, album.Wall.Count, "every milestone found its place");
            Assert.AreEqual(6, album.Wall.Count(f => f.IsPhoto), "and none took a photo down");
            CollectionAssert.AreEqual(Enumerable.Range(0, AlbumWall.Places), album.Wall.Select(f => f.Place));
        }

        [Test]
        public void WhatPassedBeforeTheAlbum_LeavesMoreRoomForPhotos()
        {
            MilestoneAlbum album = Begun(Facts(golems: 10, goods: 1000, first: "Scavenger #1"));
            Assert.AreEqual(9, album.StillToCome);
            Assert.AreEqual(9, album.PhotoRoom);
        }

        [Test]
        public void ANewPhoto_TakesThePlaceOfOneOfThePlayers_NeverAMilestones()
        {
            MilestoneAlbum album = Begun();
            album.Check(Facts(goods: 1000), 100);
            WallFrame photo = album.HangPhoto(Taken);
            WallFrame milestone = album.Wall.Single(f => !f.IsPhoto);

            Assert.IsNull(album.ReplacePhoto(milestone, Taken));
            Assert.IsTrue(album.Wall.Contains(milestone));

            WallFrame hung = album.ReplacePhoto(photo, "Day 3 · 1:00 PM · 4 golems at work");
            Assert.AreEqual(photo.Place, hung.Place, "where the old one hung");
            Assert.AreEqual(2, hung.Number);
            Assert.AreEqual("photo-2.png", hung.Picture, "a file of its own: an older save still hangs the first");
            Assert.IsFalse(album.Wall.Contains(photo));
            Assert.IsNull(album.ReplacePhoto(photo, Taken), "one already down");
        }

        // --- The save ---------------------------------------------------------------------------

        [Test]
        public void TheWall_IsSaved_EveryFrameInItsPlace()
        {
            MilestoneAlbum album = Begun();
            album.HangPhoto(Taken);
            album.Check(Facts(goods: 1000), 100);
            WallFrame second = album.HangPhoto(Taken);
            album.ReplacePhoto(album.Wall[0], Taken);

            AlbumEntry entry = album.Capture();
            var other = new MilestoneAlbum();
            other.Restore(entry);
            CollectionAssert.AreEqual(album.Wall.Select(f => (f.Place, f.Number, f.Milestone?.Id, f.Picture, f.Caption)),
                other.Wall.Select(f => (f.Place, f.Number, f.Milestone?.Id, f.Picture, f.Caption)));
            Assert.AreEqual("photo-4.png", other.NextPhotoFile, "the next photo is numbered after every one hung, down or not");
            Assert.AreSame(other.Passed[0], other.Wall.Single(f => !f.IsPhoto).Milestone, "the frame shows the album's milestone");
            Assert.AreEqual(second.Place, other.Wall.Single(f => f.Number == 2).Place);
        }

        [Test]
        public void ASaveFromBeforeTheWall_HangsItsMilestonesInTheOrderTheyPassed()
        {
            var entry = new AlbumEntry { gameId = "game", started = true, wall = null };
            entry.passed.Add(new MilestoneEntry { id = Milestones.Golems10, title = "10 golems at work", detail = "Day 4 · 1:00 PM · 10 golems at work" });
            entry.passed.Add(new MilestoneEntry { id = Milestones.FirstContract, title = "The city's first contract", detail = "Day 5 · 1:00 PM · 12 golems at work" });
            var album = new MilestoneAlbum();
            album.Restore(entry);
            CollectionAssert.AreEqual(new[] { (0, Milestones.Golems10), (1, Milestones.FirstContract) }, album.Wall.Select(f => (f.Place, f.Milestone.Id)));
            Assert.AreEqual(0, album.PhotosHung);
        }

        [Test]
        public void ALoad_KeepsWhatItCant_Place_AndNeverHangsTwoInOnePlace()
        {
            var entry = new AlbumEntry { gameId = "game", started = true, photos = 2, wall = new List<WallEntry>() };
            entry.passed.Add(new MilestoneEntry { id = "a-milestone-of-a-newer-build", title = "Something new", detail = "Day 4 · 1:00 PM · 10 golems at work" });
            entry.wall.Add(new WallEntry { place = 3, milestone = "a-milestone-of-a-newer-build" });
            entry.wall.Add(new WallEntry { place = 3, number = 2, detail = Taken, picture = "photo-2.png" });
            entry.wall.Add(new WallEntry { place = 5, number = 7, detail = Taken, picture = "photo-7.png" });
            var album = new MilestoneAlbum();
            album.Restore(entry);
            CollectionAssert.AreEqual(new[] { 3, 5 }, album.Wall.Select(f => f.Place));
            Assert.AreEqual("Something new", album.Wall[0].Title, "a milestone this build doesn't know still hangs");
            Assert.AreEqual("photo-8.png", album.NextPhotoFile, "never a number already used");
        }

        [Test]
        public void TheWall_GoesThroughASaveFile()
        {
            MilestoneAlbum album = Begun();
            album.HangPhoto(Taken);
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gf-wall-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                SaveFileIO.WriteToFile(new SaveData { album = album.Capture() }, path);
                var other = new MilestoneAlbum();
                other.Restore(SaveFileIO.ReadFromFile(path).album);
                Assert.AreEqual(Taken, other.Wall.Single().Detail);
                Assert.AreEqual(1, other.PhotosHung);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        // --- The view ---------------------------------------------------------------------------

        [Test]
        public void TheView_GoesRoundTheWall_FromTheFrameOpened()
        {
            MilestoneAlbum album = Begun();
            album.Check(Facts(goods: 1000), 100);
            album.HangPhoto(Taken);
            album.Check(Facts(goods: 1000, contracts: 1), 200);
            var view = new WallView(album);

            Assert.IsFalse(view.Open(new WallFrame(0, 1, Taken, "photo-1.png")), "a frame not on the wall");
            Assert.IsTrue(view.Open(album.Wall[1]));
            Assert.AreEqual("2 of 3", view.Position);
            view.Step(1);
            Assert.AreSame(album.Wall[2], view.Current);
            view.Step(1);
            Assert.AreSame(album.Wall[0], view.Current, "round the wall");
            view.Step(-1);
            Assert.AreSame(album.Wall[2], view.Current);
            Assert.IsFalse(view.ChoosingDown);
            view.Close();
            Assert.IsFalse(view.IsOpen);
            Assert.IsNull(view.Current);
        }

        [Test]
        public void ChoosingAPhotoToTakeDown_StartsOnTheOldest_AndPassesTheMilestonesBy()
        {
            MilestoneAlbum album = Begun();
            var view = new WallView(album);
            Assert.IsFalse(view.OpenToChoose(new PendingPhoto("new.png", Taken)), "none of the player's photos is hung");

            album.Check(Facts(goods: 1000), 100);
            WallFrame first = album.HangPhoto(Taken);
            album.Check(Facts(goods: 1000, contracts: 1), 200);
            WallFrame second = album.HangPhoto(Taken);
            album.ReplacePhoto(first, Taken); // photo 3, in the first's place: west of photo 2, but newer

            Assert.IsTrue(view.OpenToChoose(new PendingPhoto("new.png", Taken)));
            Assert.IsTrue(view.ChoosingDown);
            Assert.AreSame(second, view.Current, "the oldest hung, wherever it is");
            Assert.AreEqual("2 of 2", view.Position, "of the player's photos alone");
            view.Step(1);
            Assert.IsTrue(view.Current.IsPhoto);
            Assert.AreEqual(3, view.Current.Number);
            view.Step(1);
            Assert.AreSame(second, view.Current);
        }

        // --- On the world -----------------------------------------------------------------------

        [Test]
        public void OnTheWorld_UnderAFrame_ThePromptSaysItsCaption_AndEOpensItLarge()
        {
            SandboxWorld world = CrateWorld.Compose();
            Run(world, 1f);
            world.Album.Check(Facts(goods: 1000), world.Sky.Ticks);
            WallFrame frame = world.Album.Wall.Single();
            Vector3 at = world.FramePosition(frame);

            world.Interactor.Position = new Vector3(at.x, at.y - 0.9f, 0f);
            world.Interactor.RefreshAffordance();
            Assert.AreEqual(InteractionKind.Frame, world.Interactor.CurrentPick.Kind);
            Assert.AreEqual("[E]  Look  -  " + frame.Caption, world.Interactor.CurrentPrompt);

            world.Interactor.Position = new Vector3(at.x, at.y - 3f, 0f);
            world.Interactor.RefreshAffordance();
            Assert.AreEqual("Move closer to look  -  " + frame.Caption, world.Interactor.CurrentPrompt);

            world.Interactor.Position = new Vector3(at.x, at.y - 0.9f, 0f);
            Assert.IsTrue(world.Interactor.Interact());
            Assert.IsTrue(world.WallView.IsOpen);
            Assert.AreSame(frame, world.WallView.Current);
            Assert.IsTrue(world.Screens.AnyOpen, "a full screen: the HUD and the player's keys step aside");
            Assert.IsFalse(world.OpenPhoto(Vector2.zero), "photo mode doesn't open over it");
            world.WallView.Close();
            Assert.IsFalse(world.Screens.AnyOpen);
        }

        [Test]
        public void OnTheWorld_SomethingBuiltNearer_IsWhatEMeans()
        {
            SandboxWorld world = CrateWorld.Compose();
            Run(world, 1f);
            world.Album.Check(Facts(goods: 1000), world.Sky.Ticks);
            Vector3 at = world.FramePosition(world.Album.Wall.Single());
            GolemEntity golem = Build(world, new Vector2Int((int)at.x, FloorLayout.DefaultNorthExtent));
            world.Interactor.Position = new Vector3(at.x, at.y - 0.9f, 0f);
            world.Interactor.RefreshAffordance();
            Assert.AreEqual(InteractionKind.Program, world.Interactor.CurrentPick.Kind, $"{golem.Cell} is nearer than the wall's line");
        }

        [Test]
        public void OnTheWorld_HangingAsksTheWall()
        {
            SandboxWorld world = CrateWorld.Compose();
            Run(world, 1f);
            Assert.AreEqual(PhotoHang.Hang, world.HangChoice);
            while (world.Album.PhotoRoom > 0)
            {
                world.Album.HangPhoto(Taken);
            }
            Assert.AreEqual(PhotoHang.Choose, world.HangChoice);

            Assert.IsTrue(world.OpenPhoto(Vector2.zero));
            Assert.IsTrue(world.ChoosePhotoDown(new PendingPhoto("new.png", Taken)));
            Assert.IsFalse(world.Photo.IsOpen, "photo mode closes for the wall's question");
            Assert.IsTrue(world.WallView.IsOpen && world.WallView.ChoosingDown);
            Assert.AreEqual(1, world.WallView.Current.Number);

            var full = new MilestoneAlbum();
            full.Restore(new AlbumEntry { gameId = "g", started = true });
            Assert.AreEqual(6, full.PhotoRoom, "a new album: photos have the places milestones won't need");
        }

        [Test]
        public void OnTheWorld_ThePhotosDetail_IsTheMomentItsTaken()
        {
            SandboxWorld world = CrateWorld.Compose();
            Run(world, 1f);
            Assert.AreEqual(Milestones.Detail(world.Sky.Ticks, world.ReadMilestoneFacts().Golems), world.PhotoDetail());
        }

        [Test]
        public void TheWord_DayOf_IsTheDetailsFirstPart()
        {
            Assert.AreEqual("Day 41", Milestones.DayOf("Day 41 · 8:12 PM · 112 golems at work"));
            Assert.AreEqual("", Milestones.DayOf(null));
            Assert.AreEqual("odd", Milestones.DayOf("odd"));
            Assert.AreEqual(12, Milestones.Ids(4).Count());
            CollectionAssert.AreEquivalent(Milestones.Passed(All).Select(p => p.Id), Milestones.Ids(4), "every milestone that can pass");
        }

        // --- Helpers ----------------------------------------------------------------------------

        private static void Run(SandboxWorld world, float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                world.Advance(Frame);
            }
        }

        private static GolemEntity Build(SandboxWorld world, Vector2Int cell)
        {
            world.Wallet.Pack.SetCapacityPerType(100000);
            foreach (string good in new[] { ItemType.Scrap, ItemType.Brass, ItemType.IronPlate, ItemType.Coke, ItemType.Coal, ItemType.Gear })
            {
                CrateWorld.Give(world, good, 1000);
            }
            Assert.IsTrue(world.StarterStation.TryConstructGolem(world.Definitions.Chassis["ClockworkScavenger"], out GolemEntity golem));
            golem.SetPlacement(cell, Facing.East);
            return golem;
        }
    }
}
