using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GolemFactory.Album;
using GolemFactory.Audio;
using GolemFactory.Settings;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector2 = GolemFactory.Compat.Vector2;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Photo mode's keys and marks (docs/photo-milestones-design.md §1). Core's <see cref="PhotoMode"/>
    /// decides; this node reads the keys and the pad, draws the corner marks, the keys along the foot,
    /// the note and the flash, and takes the picture: the screen as it is drawn, without its own marks.
    ///
    /// <para>
    /// The world's other nodes step aside because photo mode is a full screen
    /// (<see cref="ModalScreens"/>). While it's open this node takes every key and pad button first and
    /// reads the pad by polling (<c>Scripts/UI/CLAUDE.md</c>), so the build menu and the rest never hear
    /// them. The wheel passes, for the camera's zoom.
    /// </para>
    /// </summary>
    public partial class PhotoModeNode : CanvasLayer
    {
        public static readonly StringName OpenAction = KeyNames.PhotoAction;

        private const string CornerMarks = "Corners";
        private const float FlashAlpha = 0.7f;

        private SandboxWorld _world;
        private Control _root;
        private Panel _keysPlate;
        private Label _keys;
        private Panel _notePlate;
        private Label _note;
        private ColorRect _flash;
        private bool _taking;
        private bool _saving;
        private int _keysMinute = -1;
        private int _keysVersion = -1;

        /// <summary>Where the pictures go: the computer's Pictures folder, in "Golem Factory" (decision 3), never under a scenario.</summary>
        public static string Folder
        {
            get
            {
                if (PlaytestNode.UnderScenario)
                {
                    return ProjectSettings.GlobalizePath("user://scenario-photos");
                }
                string pictures = OS.GetSystemDir(OS.SystemDir.Pictures);
                return string.IsNullOrEmpty(pictures) ? ProjectSettings.GlobalizePath("user://photos") : Path.Combine(pictures, "Golem Factory");
            }
        }

        /// <summary>The folder as the note names it.</summary>
        private static string FolderName =>
            !PlaytestNode.UnderScenario && string.IsNullOrEmpty(OS.GetSystemDir(OS.SystemDir.Pictures)) ? "the game's own folder" : "Pictures/Golem Factory";

        // --- For scenarios ------------------------------------------------------------------
        public PhotoMode Photo => _world.Photo;
        public string KeysText => _keys.Text;
        public string NoteText => _notePlate.Visible ? _note.Text : null;
        public bool MarksShown => _root.Visible;
        public float FlashShown => _flash.Visible ? _flash.Color.A : 0f;

        /// <summary>The last picture's file, or null before one.</summary>
        public string LastPicture { get; private set; }

        /// <summary>Whether a picture is being taken: its frame hasn't been drawn yet.</summary>
        public bool Taking => _taking;

        public static PhotoModeNode Find(Node from) => from.GetTree().Root.FindChild("PhotoMode", true, false) as PhotoModeNode;

        public override void _Ready()
        {
            Layer = 44; // over every screen's; under the rack's card (45), which the build scenario keeps on top, and which is hidden here
            _world = WorldNode.Find(this).Sandbox;
            Build();
        }

        /// <summary>Opens photo mode where the camera is. False where it can't open: over a screen, the title, the finale or the tower's event.</summary>
        public bool Open()
        {
            Camera2D camera = GetViewport().GetCamera2D();
            CoreVector2 at = camera != null ? GridConversions.WorldToPoint(camera.GlobalPosition) : default;
            return _world.OpenPhoto(at);
        }

        public void Close() => Photo.Close();

        public override void _UnhandledInput(InputEvent e)
        {
            if (!Photo.IsOpen && e.IsActionPressed(OpenAction) && !TextEntry.IsTyping(GetViewport()) && Open())
            {
                GetViewport().SetInputAsHandled();
            }
        }

        public override void _Input(InputEvent e)
        {
            if (!Photo.IsOpen)
            {
                return;
            }
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown })
            {
                return; // the camera's zoom
            }
            if (e is InputEventMouseMotion)
            {
                return;
            }
            GetViewport().SetInputAsHandled();
            if (_taking)
            {
                return;
            }
            bool pressed = e is InputEventKey { Pressed: true, Echo: false } || e is InputEventJoypadButton { Pressed: true };
            if (!pressed)
            {
                return;
            }
            if (e.IsActionPressed(OpenAction) || e.IsActionPressed(BuildCursorNode.CancelAction))
            {
                Close();
            }
            else if (e.IsActionPressed(PlayerNode.Interact))
            {
                Take();
            }
            else if (e is InputEventKey { PhysicalKeycode: Key.H } && PhotoText.MeansItself(PhotoText.HangKey)
                || e is InputEventJoypadButton { ButtonIndex: JoyButton.X })
            {
                Hang();
            }
            else if (e is InputEventKey { PhysicalKeycode: Key.B } && PhotoText.MeansItself(PhotoText.BadgesKey)
                || e is InputEventJoypadButton { ButtonIndex: JoyButton.Y })
            {
                Photo.ToggleBadges();
            }
            else if (e.IsActionPressed(PadBindings.Pause))
            {
                if (_world.Clock.State == Simulation.ClockState.Paused)
                {
                    _world.Clock.Play();
                }
                else
                {
                    _world.Clock.Pause();
                }
            }
            else if (e is InputEventJoypadButton && e.IsActionPressed(CameraRigNode.ZoomIn))
            {
                _world.Camera.ZoomStep(1);
            }
            else if (e is InputEventJoypadButton && e.IsActionPressed(CameraRigNode.ZoomOut))
            {
                _world.Camera.ZoomStep(-1);
            }
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            if (!Photo.IsOpen)
            {
                _root.Visible = false;
                return;
            }
            _root.Visible = !_taking;

            Vector2 move = Input.GetVector(PlayerNode.MoveLeft, PlayerNode.MoveRight, PlayerNode.MoveDown, PlayerNode.MoveUp); // +y = north
            Photo.Move(new CoreVector2(move.X, move.Y), _world.Camera.TargetSize, dt);
            int turn = (Held(Key.Bracketright, PhotoText.HourOnKey, JoyButton.RightShoulder) ? 1 : 0)
                - (Held(Key.Bracketleft, PhotoText.HourBackKey, JoyButton.LeftShoulder) ? 1 : 0);
            Photo.TurnHour(turn, dt, _world.Sky.ShownHour);

            float hour = Photo.Hour ?? _world.Sky.ShownHour;
            int minute = (int)(hour * 60f);
            if (minute != _keysMinute || KeyNames.Version != _keysVersion)
            {
                _keysMinute = minute;
                _keysVersion = KeyNames.Version;
                _keys.Text = PhotoText.Keys(hour);
                float width = HudStyle.WidthOf(_keys, _keys.Text) + 2f * HudStyle.Inset;
                _keysPlate.OffsetLeft = -width / 2f;
                _keysPlate.OffsetRight = width / 2f;
            }

            string note = Photo.Note;
            _notePlate.Visible = note != null;
            if (note != null && _note.Text != note)
            {
                _note.Text = note;
                _notePlate.OffsetRight = _notePlate.OffsetLeft + HudStyle.WidthOf(_note, note) + 2f * HudStyle.Inset;
            }
            float flash = Photo.Flash * FlashAlpha;
            _flash.Visible = flash > 0f;
            _flash.Color = new Color(1f, 1f, 1f, flash);
        }

        private static bool Held(Key key, string keyName, JoyButton button)
        {
            if (Input.IsPhysicalKeyPressed(key) && PhotoText.MeansItself(keyName))
            {
                return true;
            }
            // The first pad's device is 0 whether or not one is connected, as a scenario's events are.
            if (Input.IsJoyButtonPressed(0, button))
            {
                return true;
            }
            foreach (int pad in Input.GetConnectedJoypads())
            {
                if (Input.IsJoyButtonPressed(pad, button))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Takes the picture: the marks go for one frame, the frame is drawn, and the screen as it was
        /// drawn is saved. Then the flash and the shutter. A headless run draws nothing to save.
        /// </summary>
        private async void Take()
        {
            if (_saving)
            {
                return; // one picture at a time, so two never take the same name
            }
            _taking = true;
            _root.Visible = false;
            if (DisplayServer.GetName() != "headless")
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            Image image = DisplayServer.GetName() == "headless" ? null : GetViewport().GetTexture().GetImage();
            _taking = false;
            if (!Photo.IsOpen)
            {
                return;
            }
            try
            {
                if (image == null || image.IsEmpty())
                {
                    throw new InvalidOperationException("nothing was drawn");
                }
                // Written off the main thread: a PNG of the screen took about 70 ms, a frame the player saw stop.
                string folder = Folder;
                _saving = true;
                (string path, int number) = await Task.Run(() =>
                {
                    Directory.CreateDirectory(folder);
                    string file = Path.Combine(folder, PhotoText.UniqueFileName(DateTime.Now, name => File.Exists(Path.Combine(folder, name))));
                    Error saved = image.SavePng(file);
                    if (saved != Error.Ok)
                    {
                        throw new IOException(saved.ToString());
                    }
                    return (file, Directory.EnumerateFiles(folder).Count(f => PhotoText.IsPhoto(Path.GetFileName(f))));
                });
                LastPicture = path;
                _saving = false;
                // Hung from the game's own folder, so a game with nowhere to save (the title's showcase) offers none.
                PendingPhoto hangable = _world.SaveFolder != null ? new PendingPhoto(path, _world.PhotoDetail()) : null;
                Photo.Taken(number, FolderName, flash: !_world.Motion.Reduced, hangable);
                _world.Audio.Play(AudioRules.Shutter);
            }
            catch (Exception failure)
            {
                _saving = false;
                if (DisplayServer.GetName() != "headless")
                {
                    GD.PushWarning($"The photo wasn't saved: {failure.Message}");
                }
                Photo.Failed();
            }
        }

        /// <summary>
        /// H, or X: the last photo goes on the workshop's wall (§3, decision 4), copied into the game's album folder so
        /// it goes with the game's saves. With the wall full the wall's view opens to choose which photo of the player's
        /// it takes the place of.
        /// </summary>
        private async void Hang()
        {
            PendingPhoto photo = Photo.Hangable;
            if (photo == null || _saving)
            {
                return;
            }
            switch (_world.HangChoice)
            {
                case PhotoHang.NoRoom:
                    Photo.Hung(PhotoText.NoRoom);
                    return;
                case PhotoHang.Choose:
                    _world.ChoosePhotoDown(photo);
                    return;
            }
            MilestoneAlbum album = _world.Album;
            string game = album.GameId;
            _saving = true;
            bool copied = await WallViewNode.CopyIn(photo, _world.SaveFolder, game, album.NextPhotoFile);
            _saving = false;
            if (album != _world.Album || game != album.GameId)
            {
                return; // a load came between
            }
            Photo.Hung(copied && album.HangPhoto(photo.Detail) != null ? PhotoText.Hung : PhotoText.HangFailed);
        }

        private void Build()
        {
            _root = new Control { Name = "Marks", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);

            _flash = new ColorRect { Name = "Flash", Color = new Color(1f, 1f, 1f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            _flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(_flash);

            var corners = new Corners { Name = CornerMarks, MouseFilter = Control.MouseFilterEnum.Ignore };
            corners.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(corners);

            _keysPlate = HudStyle.SlimPlate("KeysPlate");
            _keysPlate.MouseFilter = Control.MouseFilterEnum.Ignore;
            _keysPlate.AnchorLeft = _keysPlate.AnchorRight = 0.5f;
            _keysPlate.AnchorTop = _keysPlate.AnchorBottom = 1f;
            _keysPlate.OffsetTop = -48f;
            _keysPlate.OffsetBottom = -20f;
            _root.AddChild(_keysPlate);
            _keys = Ugui.Text("Keys", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
            _keys.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _keys.HorizontalAlignment = HorizontalAlignment.Center;
            _keys.VerticalAlignment = VerticalAlignment.Center;
            _keysPlate.AddChild(_keys);

            _notePlate = HudStyle.SlimPlate("NotePlate");
            _notePlate.MouseFilter = Control.MouseFilterEnum.Ignore;
            _notePlate.OffsetLeft = 44f;
            _notePlate.OffsetTop = 44f;
            _notePlate.OffsetBottom = 72f;
            _notePlate.Visible = false;
            _root.AddChild(_notePlate);
            _note = Ugui.Text("Note", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
            _note.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _note.HorizontalAlignment = HorizontalAlignment.Center;
            _note.VerticalAlignment = VerticalAlignment.Center;
            _notePlate.AddChild(_note);
        }

        /// <summary>A viewfinder's four corners, ivory on a dark edge so they read on snow or soot.</summary>
        private sealed partial class Corners : Control
        {
            private const float Inset = 24f;
            private const float Arm = 40f;
            private const float Width = 3f;
            private static readonly Color Ink = new Color(0.97f, 0.93f, 0.85f, 0.95f);
            private static readonly Color Edge = new Color(0f, 0f, 0f, 0.45f);

            public override void _Ready() => Resized += QueueRedraw;

            public override void _Draw()
            {
                Vector2 size = Size;
                foreach ((float x, float y, float dx, float dy) in new[]
                {
                    (Inset, Inset, 1f, 1f), (size.X - Inset, Inset, -1f, 1f),
                    (Inset, size.Y - Inset, 1f, -1f), (size.X - Inset, size.Y - Inset, -1f, -1f),
                })
                {
                    var corner = new Vector2(x, y);
                    foreach ((Color colour, float width, Vector2 shift) in new[] { (Edge, Width + 2f, new Vector2(1f, 1f)), (Ink, Width, Vector2.Zero) })
                    {
                        DrawLine(corner + shift, corner + shift + new Vector2(Arm * dx, 0f), colour, width);
                        DrawLine(corner + shift, corner + shift + new Vector2(0f, Arm * dy), colour, width);
                    }
                }
            }
        }
    }
}
