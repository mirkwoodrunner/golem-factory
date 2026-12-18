using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using GolemFactory.Album;
using GolemFactory.Settings;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// A picture from the workshop's wall, large over the dimmed world (docs/photo-milestones-design.md §3).
    /// Core's <see cref="WallView"/> says which frame; this node draws it, reads the keys and the pad, and,
    /// while the player chooses which photo a new one takes the place of, hangs the new one.
    ///
    /// <para>
    /// While it's open it takes every key and pad button first and reads the pad by polling
    /// (<c>Scripts/UI/CLAUDE.md</c>), so the build menu and the camera behind it never hear them. The
    /// picture is read off the main thread: a dark canvas shows for the moment that takes.
    /// </para>
    /// </summary>
    public partial class WallViewNode : CanvasLayer
    {
        private const float DimAlpha = 0.78f;

        // The picture's share of the screen, so the words fit under it at any window's shape.
        private const float PictureWidthShare = 0.78f;
        private const float PictureHeightShare = 0.66f;
        private const float FrameBorder = 6f;

        private SandboxWorld _world;
        private Control _root;
        private Panel _frame;
        private TextureRect _picture;
        private Label _missing;
        private Label _title;
        private Label _detail;
        private Panel _askPlate;
        private Label _ask;
        private Panel _keysPlate;
        private Label _keys;
        private int _shownVersion = -1;
        private int _keysVersion = -1;
        private ulong _openedFrame;
        private bool _wasOpen;
        private bool _hanging;
        private string _loading;

        // --- For scenarios ------------------------------------------------------------------
        public WallView View => _world.WallView;
        public bool Shown => _root.Visible;
        public string TitleText => _title.Text;
        public string DetailText => _detail.Text;
        public string KeysText => _keys.Text;
        public string AskText => _askPlate.Visible ? _ask.Text : null;

        /// <summary>Whether the frame shown has its picture drawn, not the dark canvas.</summary>
        public bool PictureShown => _picture.Visible && _picture.Texture != null;

        /// <summary>A new photo is being copied in to take a place.</summary>
        public bool Hanging => _hanging;

        public static WallViewNode Find(Node from) => from.GetTree().CurrentScene?.GetNodeOrNull<WallViewNode>("WallView");

        public override void _Ready()
        {
            Layer = 30; // a full screen's, as the others are
            _world = WorldNode.Find(this).Sandbox;
            Build();
        }

        public override void _Input(InputEvent e)
        {
            if (!View.IsOpen)
            {
                return;
            }
            if (e is InputEventMouseMotion)
            {
                return;
            }
            GetViewport().SetInputAsHandled();
            bool pressed = e is InputEventKey { Pressed: true, Echo: false } || e is InputEventJoypadButton { Pressed: true };
            // The E or A that opened it is still "just pressed" in the frame it opens.
            if (!pressed || _hanging || Engine.GetProcessFrames() <= _openedFrame)
            {
                return;
            }
            if (e.IsActionPressed(BuildCursorNode.CancelAction) || e is InputEventJoypadButton { ButtonIndex: JoyButton.B })
            {
                View.Close();
            }
            else if (View.ChoosingDown && (e.IsActionPressed(PlayerNode.Interact) || e is InputEventJoypadButton { ButtonIndex: JoyButton.A }))
            {
                TakeDown();
            }
            else if (!View.ChoosingDown && e is InputEventKey && e.IsActionPressed(PlayerNode.Interact))
            {
                View.Close(); // E closes a screen, as at every other
            }
            else if (Steps(e, out int direction))
            {
                View.Step(direction);
            }
        }

        // The arrows, A and D or the player's keys for them, and the d-pad.
        private static bool Steps(InputEvent e, out int direction)
        {
            direction = 0;
            if (e is InputEventKey { PhysicalKeycode: Key.Left } || e is InputEventJoypadButton { ButtonIndex: JoyButton.DpadLeft }
                || e.IsActionPressed(PlayerNode.MoveLeft))
            {
                direction = -1;
            }
            else if (e is InputEventKey { PhysicalKeycode: Key.Right } || e is InputEventJoypadButton { ButtonIndex: JoyButton.DpadRight }
                || e.IsActionPressed(PlayerNode.MoveRight))
            {
                direction = 1;
            }
            return direction != 0;
        }

        public override void _Process(double delta)
        {
            bool open = View.IsOpen;
            if (open && !_wasOpen)
            {
                _openedFrame = Engine.GetProcessFrames();
            }
            _wasOpen = open;
            _root.Visible = open;
            if (!open)
            {
                if (_picture.Texture != null)
                {
                    _picture.Texture = null; // a large picture isn't kept while the screen is shut
                    _loading = null;
                    _shownVersion = -1;
                }
                return;
            }
            if (View.Version != _shownVersion || KeyNames.Version != _keysVersion)
            {
                _shownVersion = View.Version;
                _keysVersion = KeyNames.Version;
                ShowCurrent();
            }
            Layout();
        }

        private void ShowCurrent()
        {
            WallFrame frame = View.Current;
            if (frame == null)
            {
                return;
            }
            _title.Text = frame.Title;
            _detail.Text = frame.Detail;
            _askPlate.Visible = View.ChoosingDown;
            _ask.Text = WallText.Ask;
            _keys.Text = WallText.Keys(View.ChoosingDown, View.Position);
            _picture.Texture = null;
            _picture.Visible = false;
            _missing.Text = frame.Picture == null ? WallText.StillToTake : "";
            _missing.Visible = frame.Picture == null;
            if (frame.Picture != null)
            {
                Load(frame.Picture);
            }
        }

        private async void Load(string picture)
        {
            string folder = _world.SaveFolder;
            if (folder == null)
            {
                return;
            }
            string path = Path.Combine(AlbumFolders.For(folder, _world.Album.GameId), picture);
            _loading = path;
            Image image = await Task.Run(() =>
            {
                try
                {
                    return File.Exists(path) ? Image.LoadFromFile(path) : null;
                }
                catch (Exception)
                {
                    return null;
                }
            });
            if (_loading != path || !View.IsOpen)
            {
                return; // the player went on to another, or closed it
            }
            _loading = null;
            if (image == null || image.IsEmpty())
            {
                _missing.Text = WallText.Missing;
                _missing.Visible = true;
                return;
            }
            _picture.Texture = ImageTexture.CreateFromImage(image);
            _picture.Visible = true;
        }

        /// <summary>E, or A, while choosing: the photo shown comes down and the new one takes its place.</summary>
        private async void TakeDown()
        {
            WallFrame down = View.Current;
            PendingPhoto photo = View.Pending;
            if (down == null || photo == null || !down.IsPhoto)
            {
                return;
            }
            MilestoneAlbum album = _world.Album;
            string game = album.GameId;
            _hanging = true;
            bool copied = await CopyIn(photo, _world.SaveFolder, game, album.NextPhotoFile);
            _hanging = false;
            if (album != _world.Album || game != album.GameId)
            {
                return;
            }
            WallFrame hung = copied ? album.ReplacePhoto(down, photo.Detail) : null;
            if (hung == null)
            {
                View.Close();
                return;
            }
            View.Open(hung); // the new one, where the old one hung
        }

        /// <summary>
        /// Copies a photo the player hangs into its game's album folder as <paramref name="fileName"/>, off the main thread,
        /// so the wall keeps it with the game's saves whatever the player does with their Pictures folder.
        /// </summary>
        public static async Task<bool> CopyIn(PendingPhoto photo, string saveFolder, string game, string fileName)
        {
            if (saveFolder == null || photo?.Source == null)
            {
                return false;
            }
            string folder = AlbumFolders.For(saveFolder, game);
            try
            {
                await Task.Run(() =>
                {
                    Directory.CreateDirectory(folder);
                    File.Copy(photo.Source, Path.Combine(folder, fileName), overwrite: true);
                });
                return true;
            }
            catch (Exception failure)
            {
                GD.PushWarning($"The photo wasn't hung: {failure.Message}");
                return false;
            }
        }

        // The picture as large as the screen's share allows at its own shape, the words under it.
        private void Layout()
        {
            Vector2 screen = _root.Size;
            float aspect = _picture.Texture != null ? _picture.Texture.GetWidth() / (float)_picture.Texture.GetHeight() : screen.X / Mathf.Max(screen.Y, 1f);
            float width = screen.X * PictureWidthShare, height = width / aspect;
            if (height > screen.Y * PictureHeightShare)
            {
                height = screen.Y * PictureHeightShare;
                width = height * aspect;
            }
            float top = screen.Y * 0.08f;
            if (_askPlate.Visible)
            {
                float askWidth = HudStyle.WidthOf(_ask, _ask.Text) + 2f * HudStyle.Inset;
                _askPlate.Position = new Vector2((screen.X - askWidth) / 2f, top - 40f);
                _askPlate.Size = new Vector2(askWidth, 28f);
            }
            _frame.Position = new Vector2((screen.X - width) / 2f - FrameBorder, top - FrameBorder);
            _frame.Size = new Vector2(width + 2f * FrameBorder, height + 2f * FrameBorder);
            float under = top + height + FrameBorder + 14f;
            _title.Position = new Vector2(0f, under);
            _title.Size = new Vector2(screen.X, 26f);
            _detail.Position = new Vector2(0f, under + 28f);
            _detail.Size = new Vector2(screen.X, 22f);
            float keysWidth = HudStyle.WidthOf(_keys, _keys.Text) + 2f * HudStyle.Inset;
            _keysPlate.Position = new Vector2((screen.X - keysWidth) / 2f, screen.Y - 48f);
            _keysPlate.Size = new Vector2(keysWidth, 28f);
        }

        private void Build()
        {
            _root = new Control { Name = "Wall", MouseFilter = Control.MouseFilterEnum.Stop, Visible = false };
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);

            var dim = new ColorRect { Name = "Dim", Color = new Color(0f, 0f, 0f, DimAlpha), MouseFilter = Control.MouseFilterEnum.Ignore };
            dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(dim);

            _frame = HudStyle.Plate("Frame");
            _frame.MouseFilter = Control.MouseFilterEnum.Ignore;
            _root.AddChild(_frame);
            var canvas = new ColorRect { Name = "Canvas", Color = Color.Color8(24, 17, 13), MouseFilter = Control.MouseFilterEnum.Ignore };
            canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            canvas.OffsetLeft = canvas.OffsetTop = FrameBorder;
            canvas.OffsetRight = canvas.OffsetBottom = -FrameBorder;
            _frame.AddChild(canvas);
            _picture = new TextureRect
            {
                Name = "Picture",
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Visible = false,
            };
            _picture.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            canvas.AddChild(_picture);
            _missing = Ugui.Text("Missing", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
            _missing.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _missing.HorizontalAlignment = HorizontalAlignment.Center;
            _missing.VerticalAlignment = VerticalAlignment.Center;
            canvas.AddChild(_missing);

            _title = HudStyle.Title("Title", "", Ugui.ToGodot(HudColours.Text));
            _title.HorizontalAlignment = HorizontalAlignment.Center;
            _root.AddChild(_title);
            _detail = Ugui.Text("Detail", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
            _detail.HorizontalAlignment = HorizontalAlignment.Center;
            _root.AddChild(_detail);

            _askPlate = HudStyle.SlimPlate("AskPlate");
            _askPlate.MouseFilter = Control.MouseFilterEnum.Ignore;
            _askPlate.Visible = false;
            _root.AddChild(_askPlate);
            _ask = Ugui.Text("Ask", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
            _ask.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _ask.HorizontalAlignment = HorizontalAlignment.Center;
            _ask.VerticalAlignment = VerticalAlignment.Center;
            _askPlate.AddChild(_ask);

            _keysPlate = HudStyle.SlimPlate("KeysPlate");
            _keysPlate.MouseFilter = Control.MouseFilterEnum.Ignore;
            _root.AddChild(_keysPlate);
            _keys = Ugui.Text("Keys", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
            _keys.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _keys.HorizontalAlignment = HorizontalAlignment.Center;
            _keys.VerticalAlignment = VerticalAlignment.Center;
            _keysPlate.AddChild(_keys);
        }
    }
}
