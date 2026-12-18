using System;
using System.IO;
using System.Linq;
using Godot;
using GolemFactory.Album;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.ClockTower;
using GolemFactory.World;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// Photo mode (docs/photo-milestones-design.md §1), on <see cref="StreetFixture"/>'s street with a stuck golem:
    ///
    /// <list type="bullet">
    ///   <item>P opens it: the HUD, the rack, the badges and the cost popups go, the corner marks and the keys come, and the player
    ///   stays put.</item>
    ///   <item>D moves the view and not the player; the wheel zooms one level closer than the game's Close; ] turns the light
    ///   to night, the lamps lit, while the city's clock and the tower's hands keep the hour it is.</item>
    ///   <item>B brings the badges back and takes them away again; E takes the picture: the file is the screen's size, without
    ///   the marks, and the note says where it went. Escape gives everything back.</item>
    ///   <item>Management's Photo button opens it, and P closes it.</item>
    ///   <item>By pad: Y the badges, L1 the hour back, Up on the d-pad zooms, A takes, B leaves.</item>
    /// </list>
    /// A headless run draws nothing, so it can't save a picture and says so.
    /// </summary>
    public sealed class PhotoScenario : StreetFixture
    {
        private PhotoModeNode Node => PhotoModeNode.Find(Tree.Root);
        private PhotoMode Photo => World.Photo;
        private HudOverlay Hud => Tree.Root.FindChild("Hud", true, false) as HudOverlay;
        private BuildMenuNode Rack => Tree.Root.FindChild("BuildMenu", true, false) as BuildMenuNode;
        private ManagementScreen Management => Tree.Root.FindChild("Management", true, false) as ManagementScreen;
        private InteractionPromptNode Prompt => Tree.Root.FindChild("InteractionPrompt", true, false) as InteractionPromptNode;
        private static bool Headless => DisplayServer.GetName() == "headless";

        private Vector2 _stood;
        private Vector2 _camera;
        private float _point;
        private long _ticks;
        private int _pictures;

        protected override void Plan()
        {
            Do("no photos yet", () =>
            {
                if (Directory.Exists(PhotoModeNode.Folder))
                {
                    Directory.Delete(PhotoModeNode.Folder, true);
                }
                ProgramTheStuck();
                return null;
            });
            Until("F is stuck, its badge up", 10, () => NodeOf(F)?.BadgeVisible == true ? null : $"F {F.Mood}");

            Do("P", () =>
            {
                _stood = Player.GlobalPosition;
                _ticks = World.Clock.CurrentTick;
                Place<Buildings.PlaceableDepot>("DepotPrefab", -10, 6); // its cost pops up over it
                Tap(Key.P);
                return null;
            });
            Until("photo mode: the HUD, the rack and the badges go; the marks and the keys come", 1, () =>
                !Photo.IsOpen ? "not open"
                : Hud.Showing ? "the HUD shows"
                : Rack.Panel.Visible ? "the rack shows"
                : NodeOf(F).BadgeVisible ? "F's badge shows"
                : Prompt.LivePopups == 0 ? "no popup to hide"
                : Prompt.ShownPopups > 0 ? $"{Prompt.ShownPopups} popups show"
                : !Node.MarksShown ? "no marks"
                : !Node.KeysText.StartsWith("WASD look around · Wheel zoom · [ ] ") ? $"keys '{Node.KeysText}'"
                : null);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "photo-mode"); return null; });

            Do("hold D", () =>
            {
                _camera = Viewport.GetCamera2D().GlobalPosition;
                _point = Photo.Point.x;
                Press(Key.D, true);
                return null;
            });
            Wait(1.0);
            Do("let go", () =>
            {
                Press(Key.D, false);
                if (Player.GlobalPosition.DistanceTo(_stood) > 0.5f)
                {
                    return "the player walked";
                }
                float moved = Photo.Point.x - _point;
                return moved > 0.8f * PhotoMode.PanViewsPerSecond * CameraDirector.ZoomLevels[CameraDirector.DefaultZoomLevel]
                    ? null : $"the view moved {moved} cells";
            });
            Until("the camera follows the view", 2, () =>
                Viewport.GetCamera2D().GlobalPosition.X > _camera.X + 8f * GridConversions.CellPixels ? null : $"camera at {Viewport.GetCamera2D().GlobalPosition}");

            for (int notch = 0; notch < 4; notch++)
            {
                Do("the wheel, in", () => { Wheel(MouseButton.WheelUp); return null; });
            }
            Until("one level closer than Close", 2, () =>
                World.Camera.TargetSize == CameraDirector.PhotoZoomLevels[0] && CameraDirector.PhotoZoomLevels[0] < CameraDirector.ZoomLevels[0]
                    ? null : $"size {World.Camera.TargetSize}");
            Wait(0.8);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "photo-close"); return null; });
            for (int notch = 0; notch < 3; notch++)
            {
                Do("the wheel, out", () => { Wheel(MouseButton.WheelDown); return null; });
            }

            Do("hold ]", () => { Press(Key.Bracketright, true); return null; });
            Until("night in the picture: the lamps lit", 9, () =>
                World.Sky.LampsLit && Photo.Hour is float h && h >= 20f && h < 23f ? null : $"hour {Photo.Hour}");
            Do("let go", () =>
            {
                Press(Key.Bracketright, false);
                float city = World.Sky.Hour;
                if (Math.Abs(city - Photo.Hour.Value) < 2f)
                {
                    return $"the city's hour moved with it: {city}";
                }
                if (World.Sky.HandsTicks != World.Sky.Ticks)
                {
                    return "the tower's hands follow the picture's hour";
                }
                return Node.KeysText.Contains(PhotoText.HourName(Photo.Hour.Value)) ? null : $"keys '{Node.KeysText}'";
            });
            Wait(0.6);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "photo-night"); return null; });

            Do("B", () => { Tap(Key.B); return null; });
            Until("the badges are back", 2, () => NodeOf(F).BadgeVisible ? null : "F's badge is hidden");
            Do("B again", () => { Tap(Key.B); return null; });
            Until("and gone", 2, () => !NodeOf(F).BadgeVisible ? null : "F's badge shows");

            Do("E", () => { Tap(Key.E); return null; });
            Until("taken: the note says where it went", 2, () =>
            {
                if (Headless)
                {
                    return Node.NoteText == PhotoText.Failed ? null : $"note '{Node.NoteText}'";
                }
                return Node.NoteText == "Taken · photo 1 · in Pictures/Golem Factory · H hang it on the wall" && Node.FlashShown > 0f ? null : $"note '{Node.NoteText}', flash {Node.FlashShown}";
            });
            Do("the picture: the screen, without the marks", () => Headless ? null : Picture());

            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("everything back: the HUD, the hour, the camera on the player", 3, () =>
                Photo.IsOpen ? "still open"
                : !Hud.Showing ? "no HUD"
                : World.Sky.LookHour != null ? "the picture's hour stayed"
                : World.Camera.Focus != CameraFocus.Player ? $"camera on {World.Camera.Focus}"
                : Viewport.GetCamera2D().GlobalPosition.DistanceTo(Player.GlobalPosition) > 4f ? "the camera is still on its way"
                : World.Clock.CurrentTick <= _ticks ? "the factory stopped"
                : null);

            Do("Tab", () => { Tap(Key.Tab); return null; });
            Until("Management", 2, () => Management.IsOpen && Management.PhotoButton.Size.X > 0f ? null : "not open");
            Do("click Photo", () => { Click(Management.PhotoButton); return null; });
            Until("photo mode, Management gone", 1, () => Photo.IsOpen && !Management.IsOpen ? null : $"photo {Photo.IsOpen}, management {Management.IsOpen}");
            Do("P", () => { Tap(Key.P); return null; });
            Until("P closes it", 1, () => !Photo.IsOpen && Hud.Showing ? null : "still open");

            // By pad: P opens it here, as Management's button is the pad's way and was clicked above.
            Do("P again", () => { Tap(Key.P); return null; });
            Until("open", 1, () => Photo.IsOpen ? null : "not open");
            Do("Y", () => { Pad(JoyButton.Y, true); return null; });
            Do("let go", () => { Pad(JoyButton.Y, false); return null; });
            Until("Y brings the badges", 2, () => NodeOf(F).BadgeVisible ? null : "hidden");
            Do("hold L1", () => { _point = World.Sky.ShownHour; Pad(JoyButton.LeftShoulder, true); return null; });
            Wait(0.5);
            Do("let go", () =>
            {
                Pad(JoyButton.LeftShoulder, false);
                float back = ((_point - World.Sky.ShownHour) % 24f + 24f) % 24f;
                return back > 1f && back < 3f ? null : $"the hour went back {back}";
            });
            Do("Up on the d-pad", () => { _point = World.Camera.TargetSize; Pad(JoyButton.DpadUp, true); return null; });
            Do("let go", () =>
            {
                Pad(JoyButton.DpadUp, false);
                return World.Camera.TargetSize < _point ? null : $"size {World.Camera.TargetSize}, was {_point}";
            });
            Do("A", () => { _pictures = Count(); Pad(JoyButton.A, true); return null; });
            Do("let go", () => { Pad(JoyButton.A, false); return null; });
            Until("A takes one", 2, () => Headless ? (Node.NoteText == PhotoText.Failed ? null : "no note") : Count() == _pictures + 1 ? null : $"{Count()} pictures");
            Do("B", () => { Pad(JoyButton.B, true); return null; });
            Do("let go", () => { Pad(JoyButton.B, false); return null; });
            Until("B leaves, and the badges' choice goes with it", 1, () => !Photo.IsOpen && !World.BadgesHidden ? null : "still open");
            Do("the rack never heard L1", () => World.Build.IsBuildToolActive ? "a tool was taken" : null);

            PlanMilestones();
        }

        // --- Milestones (§2, §4) ------------------------------------------------------------------

        private MilestonePicturesNode Pictures => MilestonePicturesNode.Find(Tree.Root);
        private int _taken;
        private string _game;

        private void PlanMilestones()
        {
            Do("the street's golems were standing before the album began", () =>
                !World.Album.Started ? "the album hasn't begun"
                : !World.Album.Has(Milestones.FirstGolem) || World.Album.Before.Count == 0 ? $"before: {string.Join(", ", World.Album.Before)}"
                : World.Album.Passed.Count > 0 ? $"passed: {World.Album.Passed[0].Title}"
                : null);

            Do("out on the street", () =>
            {
                Stand(0f, -FloorLayout.HalfExtent - 4f);
                _taken = Pictures.Taken;
                return null;
            });
            Until("the roof on", 2, () => World.WorkshopView.Roof >= 1f ? null : $"roof {World.WorkshopView.Roof}");
            Do("S's record reaches 1,000 goods", () => { S.Record.NoteMoved(Milestones.RecordGoods); return null; });
            Until("the milestone, and its note in the Overview", 2, () =>
            {
                Milestone m = World.Album.Passed.Count == 1 ? World.Album.Passed[0] : null;
                return m == null ? "not passed"
                    : m.Id != Milestones.RecordGolem || !m.Title.EndsWith(": 1,000 goods on its record") ? $"'{m.Title}'"
                    : UI.PlayerText.RawIdIn(m.Title) != null ? "an id in the caption"
                    : !m.Detail.StartsWith("Day ") || !m.Detail.EndsWith(" golems at work") ? $"detail '{m.Detail}'"
                    : !World.Alerts.Log.Entries.Any(e => e.IsNote && e.Text == Milestones.Note(m.Title)) ? "no note"
                    : World.Screens.AnyOpen || World.Camera.Focus != CameraFocus.Player ? "it interrupted"
                    : null;
            });
            Wait(1.0);
            Do("its picture waits: from the street the floor is under the roof", () =>
                World.NextPicture != null ? "ready under the roof" : Pictures.Taken != _taken ? "taken under the roof" : null);

            Do("walk in", () => { Press(Key.W, true); return null; });
            Until("in, the roof off", 8, () => World.WorkshopView.Indoors && World.WorkshopView.Roof <= 0f ? null : $"at {World.Interactor.Position}");
            Do("stop", () => { Press(Key.W, false); return null; });
            Until(Headless ? "its place can be seen" : "its picture, of the floor", 4, () =>
                Headless ? (World.CanPicture(World.Album.Passed[0]) ? null : "not ready")
                : World.Album.Passed[0].Picture == Milestones.FileName(Milestones.RecordGolem) && !Pictures.Busy ? null
                : $"picture '{World.Album.Passed[0].Picture}', {Pictures.Taken - _taken} taken");
            Do("the floor's picture: beside the saves, the screen's size, the floor in it", () => Headless ? null : Milestone("milestone-floor", MilestonePlace.Floor));

            Do("the tower's first stage nearly built; the player by the square", () =>
            {
                Stand(0f, TownSquare.Bottom + 2);
                World.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis); // the tower opens with the Zeppelin
                ClockTowerSite site = World.ClockTower.Site;
                site.RestoreProgress(0, site.ActiveStage.RequiredProgressUnits() - 1, false);
                if (!World.Endpoints.TryGetEndpoint(TownSquare.TowerCentre, out IItemEndpoint endpoint))
                {
                    return "no endpoint on the tower";
                }
                foreach (StageDemand demand in site.ActiveStage.demands)
                {
                    for (int i = 0; i < demand.ratePerMinute; i++)
                    {
                        if (!endpoint.TryGive(new Belts.ItemStack { ItemType = demand.itemType }))
                        {
                            return "the tower refused " + demand.itemType;
                        }
                    }
                }
                _taken = Pictures.Taken;
                return null;
            });
            Until("the stage passes; its picture waits out the tower's event", 4, () =>
                !World.Album.Has(Milestones.TowerStagePrefix + "1") ? $"stage {World.ClockTower.Site.StageIndex}"
                : World.Camera.TowerPhase == TowerEventPhase.None ? "no event"
                : World.NextPicture != null || Pictures.Taken != _taken ? "taken in the event" : null);
            Until("the event over, and no picture ready on any frame of it", 12, () =>
                World.Camera.TowerPhase == TowerEventPhase.None ? null
                : World.NextPicture != null || Pictures.Taken != _taken ? throw new InvalidOperationException($"a picture ready in the event's {World.Camera.TowerPhase}")
                : $"{World.Camera.TowerPhase}");
            Until(Headless ? "its place can be seen" : "the tower's picture", 4, () =>
            {
                Milestone stage = World.Album.Passed.First(m => m.Id == Milestones.TowerStagePrefix + "1");
                return stage.Title != "The tower's Foundation is built" ? $"'{stage.Title}'"
                    : Headless ? (World.CanPicture(stage) ? null : "not ready")
                    : stage.Picture != null && !Pictures.Busy ? null : "not taken";
            });
            Do("the tower's picture", () => Headless ? null : Milestone("milestone-tower", MilestonePlace.Tower));
            Until(Headless ? "the Docks' place can be seen" : "the Docks, opened with the Zeppelin: their picture", 4, () =>
            {
                Milestone docks = World.Album.Passed.FirstOrDefault(m => m.Id == Milestones.DocksOpen);
                return docks == null ? "the Docks didn't pass"
                    : Headless ? (World.CanPicture(docks) ? null : "not ready")
                    : docks.Picture != null && !Pictures.Busy ? null : "not taken";
            });
            Do("the Docks' picture", () => Headless ? null : Milestone("milestone-docks", MilestonePlace.Docks));

            Do("saved and loaded", () =>
            {
                _game = World.Album.GameId;
                string path = Menus.SaveSlots.PathIn(World.SaveFolder, Menus.SaveSlots.ManualKey(5));
                World.SaveTo(path);
                World.LoadFrom(path);
                return World.Album.GameId != _game ? "a new game's album"
                    : World.Album.Passed.Count < 2 ? $"{World.Album.Passed.Count} milestones"
                    : !Headless && World.Album.Passed.Take(2).Any(m => m.Picture == null) ? "a picture forgotten"
                    : null;
            });

            PlanWall();
        }

        // --- The wall (§3) ------------------------------------------------------------------------

        private WallFramesNode Frames => WallFramesNode.Find(Tree.Root);
        private WallViewNode View => WallViewNode.Find(Tree.Root);
        private WallFrame _first;
        private int _hung;

        private void PlanWall()
        {
            Do("the milestones hang in the order they passed, from the west", () =>
            {
                var wall = World.Album.Wall;
                var shown = World.Album.Passed.Select((m, i) => (m, i)).Where(x => x.i >= wall.Count || wall[x.i].Milestone != x.m || wall[x.i].Place != x.i);
                return wall.Count != World.Album.Passed.Count ? $"{wall.Count} frames for {World.Album.Passed.Count} milestones"
                    : shown.Any() ? $"'{shown.First().m.Title}' not in its place"
                    : World.Album.Before.Any(id => wall.Any(f => f.Milestone?.Id == id)) ? "a milestone from before the album hangs"
                    : null;
            });
            Until(Headless ? "a frame on the wall for each" : "a frame on the wall for each, its picture in it", 4, () =>
                Frames.Shown != World.Album.Wall.Count ? $"{Frames.Shown} shown"
                : !Headless && Frames.Pictured != World.Album.Wall.Count ? $"{Frames.Pictured} with pictures"
                : null);
            Do("each drawn in front of its wall, behind the floor's top row, on the brick", () =>
            {
                Node2D wall = Tree.Root.FindChild("WallNorth_" + AlbumWall.Columns[0], true, false) as Node2D;
                Node2D frame = Frames.PlaceNode(0);
                float topRow = GridConversions.CellToWorld(new GolemFactory.Compat.Vector2Int(AlbumWall.Columns[0], World.Bounds.NorthExtent)).Y;
                Sprite2D sprite = frame.GetChild<Sprite2D>(0);
                float top = frame.GlobalPosition.Y + sprite.Offset.Y - sprite.Texture.GetHeight() / 2f;
                float bottom = top + sprite.Texture.GetHeight();
                return wall == null ? "no wall segment"
                    : !Frames.YSortEnabled || !(Frames.GetParent() as Node2D).YSortEnabled ? "not y-sorted with the wall"
                    : frame.GlobalPosition.Y <= wall.GlobalPosition.Y ? $"behind the wall: {frame.GlobalPosition.Y} <= {wall.GlobalPosition.Y}"
                    : frame.GlobalPosition.Y >= topRow ? $"in front of the floor's top row: {frame.GlobalPosition.Y} >= {topRow}"
                    : Math.Abs(frame.GlobalPosition.X - wall.GlobalPosition.X) > 0.5f ? "off its segment"
                    : top < wall.GlobalPosition.Y - 93f || bottom > wall.GlobalPosition.Y - 93f + 59f ? $"off the brick: {top}..{bottom}, wall at {wall.GlobalPosition.Y}"
                    : null;
            });

            Do("below the first frame, walking north", () =>
            {
                _first = World.Album.Wall[0];
                Stand(AlbumWall.Columns[0], World.Bounds.NorthExtent - 3f);
                Press(Key.W, true);
                return null;
            });
            Until("at the wall: its caption on the plate", 4, () =>
                Prompt.Caption == "[E]  Look  -  " + _first.Caption ? null : $"'{Prompt.Caption}' at {World.Interactor.Position}");
            Do("stop", () =>
            {
                Press(Key.W, false);
                return _first.Caption.StartsWith("Day ") && _first.Caption.EndsWith(" · " + _first.Title) ? null : $"caption '{_first.Caption}'";
            });
            Wait(0.5);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "wall"); return null; });

            Do("E", () => { Tap(Key.E); return null; });
            Until("its picture, large: the HUD gone", 3, () =>
                !View.View.IsOpen ? "not open"
                : View.View.Current != _first ? $"on '{View.View.Current?.Title}'"
                : Hud.Showing ? "the HUD shows"
                : View.TitleText != _first.Title || View.DetailText != _first.Detail ? $"'{View.TitleText}' / '{View.DetailText}'"
                : View.KeysText != $"Left and Right another · 1 of {World.Album.Wall.Count} · Escape back" ? $"keys '{View.KeysText}'"
                : !Headless && !View.PictureShown ? "no picture"
                : null);
            Wait(0.3);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "wall-view"); return null; });
            Do("Tab, the wheel and Up on the d-pad", () =>
            {
                _point = World.Camera.TargetSize;
                Tap(Key.Tab);
                Wheel(MouseButton.WheelUp);
                Pad(JoyButton.DpadUp, true);
                return null;
            });
            Do("let go", () => { Pad(JoyButton.DpadUp, false); return null; });
            Wait(0.2);
            Do("the game behind never heard them", () =>
                Management.IsOpen ? "Management opened" : !View.View.IsOpen ? "the view closed"
                : World.Camera.TargetSize != _point ? $"the camera zoomed: {World.Camera.TargetSize}, was {_point}" : null);
            Do("Right", () => { Tap(Key.Right); return null; });
            Until("the next frame east", 1, () => View.View.Current == World.Album.Wall[1] && View.TitleText == World.Album.Wall[1].Title ? null : $"on '{View.TitleText}'");
            Do("Left twice", () => { Tap(Key.Left); return null; });
            Wait(0.1);
            Do("again", () => { Tap(Key.Left); return null; });
            Until("round the wall to the last", 1, () => View.View.Current == World.Album.Wall[World.Album.Wall.Count - 1] ? null : $"on '{View.TitleText}'");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("closed: the HUD back, the player where they stood", 2, () =>
                View.View.IsOpen || View.Shown ? "still open" : !Hud.Showing ? "no HUD" : World.Screens.AnyOpen ? "a screen open" : null);

            Do("A", () => { Pad(JoyButton.A, true); return null; });
            Do("let go", () => { Pad(JoyButton.A, false); return null; });
            Until("A opens it", 2, () => View.View.IsOpen && View.View.Current == _first ? null : "not open");
            Do("A again changes nothing", () => { Pad(JoyButton.A, true); return null; });
            Do("let go", () => { Pad(JoyButton.A, false); return View.View.IsOpen ? null : "A closed it"; });
            Do("Right on the d-pad", () => { Pad(JoyButton.DpadRight, true); return null; });
            Do("let go", () => { Pad(JoyButton.DpadRight, false); return null; });
            Until("the next", 1, () => View.View.Current == World.Album.Wall[1] ? null : $"on '{View.TitleText}'");
            Do("B", () => { Pad(JoyButton.B, true); return null; });
            Do("let go", () => { Pad(JoyButton.B, false); return null; });
            Until("B closes it", 1, () => !View.View.IsOpen ? null : "still open");
            Do("the camera never heard the d-pad", () => World.Camera.TargetSize == CameraDirector.ZoomLevels[CameraDirector.DefaultZoomLevel] ? null : $"size {World.Camera.TargetSize}");

            PlanHanging();
        }

        // A photo of the player's, hung with H, and with the wall full, one taken down for the next. A headless run takes no photo.
        private void PlanHanging()
        {
            Do("P, then E", () =>
            {
                _hung = World.Album.Wall.Count;
                Tap(Key.P);
                return null;
            });
            Until("photo mode", 1, () => Photo.IsOpen ? null : "not open");
            Do("E", () => { Tap(Key.E); return null; });
            Until("taken, and the note offers the wall", 2, () => Headless
                ? (Node.NoteText == PhotoText.Failed ? null : $"note '{Node.NoteText}'")
                : Node.NoteText != null && Node.NoteText.EndsWith(" · H hang it on the wall") ? null : $"note '{Node.NoteText}'");
            Do("H", () => { Tap(Key.H); return null; });
            if (Headless)
            {
                Wait(0.3);
                Do("no photo, nothing hung", () => World.Album.Wall.Count == _hung ? null : "a frame was hung");
                Do("Escape", () => { Tap(Key.Escape); return null; });
                return;
            }
            Until("hung in the next free place, copied beside the saves", 3, () =>
            {
                WallFrame frame = World.Album.Wall.FirstOrDefault(f => f.IsPhoto);
                string file = frame == null ? null : Path.Combine(AlbumFolders.For(World.SaveFolder, World.Album.GameId), frame.Picture);
                return frame == null ? $"note '{Node.NoteText}'"
                    : frame.Place != _hung || frame.Title != AlbumWall.PhotoTitle || !frame.Detail.StartsWith("Day ") ? $"place {frame.Place}, '{frame.Caption}'"
                    : !File.Exists(file) ? "no copy in the album folder"
                    : Node.NoteText != PhotoText.Hung ? $"note '{Node.NoteText}'"
                    : Photo.Hangable != null ? "it can be hung again"
                    : null;
            });
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("its frame on the wall, with its picture", 3, () => Frames.ShowsPicture(_hung) ? null : $"{Frames.Pictured} with pictures");

            Do("the wall filled with photos, but for the places kept for milestones", () =>
            {
                MilestoneAlbum album = World.Album;
                string folder = AlbumFolders.For(World.SaveFolder, album.GameId);
                string source = Path.Combine(folder, album.Wall.First(f => f.IsPhoto).Picture);
                while (album.PhotoRoom > 0)
                {
                    File.Copy(source, Path.Combine(folder, album.NextPhotoFile), true);
                    album.HangPhoto("Day 1 · 6:00 AM · 2 golems at work");
                }
                return album.StillToCome == 0 || album.Wall.Count + album.StillToCome != AlbumWall.Places ? $"{album.Wall.Count} hung, {album.StillToCome} to come" : null;
            });
            Do("P, E", () => { Tap(Key.P); return null; });
            Until("photo mode", 1, () => Photo.IsOpen ? null : "not open");
            Do("E", () => { Tap(Key.E); return null; });
            Until("taken", 2, () => Photo.Hangable != null ? null : $"note '{Node.NoteText}'");
            Do("H", () => { _hung = World.Album.PhotosHung; Tap(Key.H); return null; });
            Until("the wall asks which photo it takes the place of: the oldest first", 2, () =>
                Photo.IsOpen ? "photo mode stayed"
                : !View.View.IsOpen || !View.View.ChoosingDown ? "not asked"
                : View.View.Current?.Number != 1 ? $"on photo {View.View.Current?.Number}"
                : View.AskText != WallText.Ask ? $"ask '{View.AskText}'"
                : !View.KeysText.StartsWith("E take this one down · ") ? $"keys '{View.KeysText}'"
                : null);
            Wait(0.3);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "wall-full"); return null; });
            Do("Right", () => { Tap(Key.Right); return null; });
            Until("the next of the player's photos, never a milestone", 1, () =>
                View.View.Current?.IsPhoto == true && View.View.Current.Number == 2 ? null : $"on '{View.TitleText}' {View.View.Current?.Number}");
            Do("E", () => { _first = View.View.Current; Tap(Key.E); return null; });
            Until("photo 2 down, the new one in its place, shown", 3, () =>
            {
                WallFrame now = World.Album.Wall.FirstOrDefault(f => f.Place == _first.Place);
                return World.Album.Wall.Contains(_first) ? "still hung"
                    : now == null || now.Number != _hung + 1 ? $"place {_first.Place}: {now?.Number}"
                    : View.View.Current != now || View.View.ChoosingDown ? "not shown"
                    : World.Album.Wall.Count + World.Album.StillToCome != AlbumWall.Places ? "the wall's count changed"
                    : null;
            });
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("closed", 1, () => !View.View.IsOpen ? null : "still open");

            Do("saved and loaded: every frame in its place", () =>
            {
                var before = World.Album.Wall.Select(f => (f.Place, f.Number, f.Milestone?.Id, f.Picture)).ToList();
                string path = Menus.SaveSlots.PathIn(World.SaveFolder, Menus.SaveSlots.ManualKey(5));
                World.SaveTo(path);
                World.LoadFrom(path);
                var after = World.Album.Wall.Select(f => (f.Place, f.Number, f.Milestone?.Id, f.Picture)).ToList();
                return before.SequenceEqual(after) ? null : $"{before.Count} frames before, {after.Count} after";
            });
            Until("drawn again, each with its picture", 4, () =>
                Frames.Shown == World.Album.Wall.Count && Frames.Pictured == World.Album.Wall.Count ? null : $"{Frames.Shown} shown, {Frames.Pictured} pictured");
            Do("capture", () =>
            {
                Stand(0f, World.Bounds.NorthExtent - 4f);
                return null;
            });
            Wait(0.6);
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "wall-whole"); return null; });
        }

        /// <summary>A milestone's picture: in its game's folder beside the scenario's saves, the screen's shape, not one colour.</summary>
        private string Milestone(string name, MilestonePlace place)
        {
            string path = Pictures.LastPicture;
            string folder = AlbumFolders.For(World.SaveFolder, World.Album.GameId);
            if (path == null || !File.Exists(path) || Path.GetFullPath(Path.GetDirectoryName(path)) != Path.GetFullPath(folder) || !World.SaveFolder.Contains("scenario-saves"))
            {
                return $"not in the game's folder beside the scenario's saves: {path}";
            }
            Image image = Image.LoadFromFile(path);
            Vector2 size = Viewport.GetVisibleRect().Size;
            if (Math.Abs(image.GetWidth() / (float)image.GetHeight() - size.X / size.Y) > 0.01f || image.GetHeight() < 400)
            {
                return $"the picture is {image.GetSize()}, the screen {size}";
            }
            Color first = image.GetPixel(image.GetWidth() / 4, image.GetHeight() / 4);
            int differ = 0;
            for (int y = 0; y < image.GetHeight(); y += 37)
            {
                for (int x = 0; x < image.GetWidth(); x += 41)
                {
                    Color c = image.GetPixel(x, y);
                    differ += Math.Abs(c.R - first.R) + Math.Abs(c.G - first.G) + Math.Abs(c.B - first.B) > 0.1f ? 1 : 0;
                }
            }
            if (differ < 100)
            {
                return $"the picture is nearly one colour ({differ} samples differ)";
            }
            if (!string.IsNullOrEmpty(ScenarioCapture.Directory))
            {
                File.Copy(path, Path.Combine(ScenarioCapture.Directory, name + ".png"), true);
            }
            Log.Add($"{place}'s picture {image.GetSize()}");
            return null;
        }

        private string Picture()
        {
            string path = Node.LastPicture;
            if (path == null || !File.Exists(path) || !path.StartsWith(PhotoModeNode.Folder))
            {
                return $"no picture in the scenario's folder: {path}";
            }
            Image image = Image.LoadFromFile(path);
            // The screen's shape: a window can change size between the picture and this check.
            Vector2 size = Viewport.GetVisibleRect().Size;
            if (Math.Abs(image.GetWidth() / (float)image.GetHeight() - size.X / size.Y) > 0.01f || image.GetHeight() < 400)
            {
                return $"the picture is {image.GetSize()}, the screen {Viewport.GetTexture().GetSize()} ({size})";
            }
            // The top left corner mark's arm: ivory on the screen, the world in the picture.
            float scale = image.GetWidth() / (float)size.X;
            Color at = image.GetPixel((int)(40 * scale), (int)(24 * scale));
            if (at.R > 0.9f && at.G > 0.85f && at.B > 0.75f)
            {
                return $"the marks are in the picture: {at}";
            }
            if (!string.IsNullOrEmpty(ScenarioCapture.Directory))
            {
                File.Copy(path, Path.Combine(ScenarioCapture.Directory, "photo-picture.png"), true);
            }
            Log.Add("a picture " + image.GetSize());
            return null;
        }

        private static int Count() =>
            Directory.Exists(PhotoModeNode.Folder) ? Directory.GetFiles(PhotoModeNode.Folder, "*.png").Length : 0;

        private void Wheel(MouseButton button)
        {
            Vector2 at = Viewport.GetVisibleRect().Size / 2f * Tree.Root.ContentScaleFactor;
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = at, GlobalPosition = at });
            }
        }

        private void Click(Control control)
        {
            PointAt(control.GetGlobalRect().GetCenter());
            Vector2 at = control.GetGlobalRect().GetCenter() * Tree.Root.ContentScaleFactor; // an event is in the window's pixels
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
            }
        }

        private static void Press(Key key, bool down) =>
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });

        private static void Pad(JoyButton button, bool down) =>
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down, Pressure = down ? 1f : 0f, Device = 0 });
    }
}
