using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using GolemFactory.Album;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The frames on the workshop's back wall (docs/photo-milestones-design.md §3): each a small sprite
    /// on the brick, its picture shrunk into a brass frame. Which frame hangs where is Core's
    /// (<see cref="MilestoneAlbum.Wall"/>, <see cref="AlbumWall"/>). They join the y-sorted entities just
    /// in front of the wall's line, so the wall is behind them and anything on the floor is in front.
    ///
    /// <para>
    /// A picture is read and shrunk off the main thread, once a session: a frame shows a bare canvas
    /// until its picture is ready, as does a milestone's whose picture is still to take.
    /// </para>
    /// </summary>
    public partial class WallFramesNode : Node2D
    {
        /// <summary>The picture in a frame, in art pixels (one a world pixel): 5 by 3, near a screen's shape.</summary>
        public const int PictureWidth = 40;
        public const int PictureHeight = 24;

        /// <summary>The frame round it: a dark edge, a pixel of walnut lit from above, and a brass lip.</summary>
        public const int Border = 3;

        /// <summary>
        /// How far the frame's middle is over the wall's line, in pixels: on the brick, clear of the rail at the top of the
        /// panelling (rows 59 to 61 of the wall's 96) and level with the lamps' flames.
        /// </summary>
        public const float LiftPixels = 63f;

        // Just in front of the wall's line, in Godot's y (down is south): after the wall, before the floor's first row.
        private const float InFront = 0.5f;

        private static readonly Color Edge = Color.Color8(33, 22, 18);
        private static readonly Color WoodLight = Color.Color8(124, 84, 52);
        private static readonly Color WoodDark = Color.Color8(68, 44, 28);
        private static readonly Color Brass = Color.Color8(164, 126, 58);
        private static readonly Color Canvas = Color.Color8(58, 42, 32);
        private static readonly Color Shadow = new Color(0f, 0f, 0f, 0.35f);

        private readonly Node2D[] _places = new Node2D[AlbumWall.Places];
        private readonly Sprite2D[] _sprites = new Sprite2D[AlbumWall.Places];
        private readonly Dictionary<string, ImageTexture> _pictures = new Dictionary<string, ImageTexture>();
        private readonly HashSet<string> _asked = new HashSet<string>();
        private SandboxWorld _sandbox;
        private ImageTexture _bare;
        private int _version = -1;
        private int _north = int.MinValue;
        private string _game;

        public static WallFramesNode Find(Node from) =>
            from.GetTree().CurrentScene?.GetNodeOrNull<WallFramesNode>("Entities/WallFrames");

        // --- For scenarios ------------------------------------------------------------------

        /// <summary>The frames drawn now.</summary>
        public int Shown { get; private set; }

        /// <summary>The frames drawn with their picture in them.</summary>
        public int Pictured { get; private set; }

        /// <summary>A place's frame node, for its position on screen.</summary>
        public Node2D PlaceNode(int place) => _places[place];

        /// <summary>Whether a place's frame shows its picture, not a bare canvas.</summary>
        public bool ShowsPicture(int place) => _sprites[place].Visible && _sprites[place].Texture != _bare;

        public override void _Ready()
        {
            YSortEnabled = true;
            _sandbox = WorldNode.Find(this).Sandbox;
            _bare = ImageTexture.CreateFromImage(Compose(null));
            for (int place = 0; place < AlbumWall.Places; place++)
            {
                var node = new Node2D { Name = "Place" + place, Visible = false };
                var sprite = new Sprite2D { Name = "Frame", Texture = _bare, Centered = true, Offset = new Vector2(0f, -LiftPixels - InFront) };
                node.AddChild(sprite);
                AddChild(node);
                _places[place] = node;
                _sprites[place] = sprite;
            }
        }

        public override void _Process(double delta)
        {
            MilestoneAlbum album = _sandbox.Album;
            int north = _sandbox.Bounds.NorthExtent;
            if (album.Version == _version && north == _north && album.GameId == _game)
            {
                return;
            }
            if (album.GameId != _game)
            {
                _pictures.Clear();
                _asked.Clear();
                _game = album.GameId;
            }
            _version = album.Version;
            _north = north;
            Refresh(album);
        }

        private void Refresh(MilestoneAlbum album)
        {
            var hung = new WallFrame[AlbumWall.Places];
            foreach (WallFrame frame in album.Wall)
            {
                if (AlbumWall.IsPlace(frame.Place))
                {
                    hung[frame.Place] = frame;
                }
            }
            Shown = Pictured = 0;
            for (int place = 0; place < AlbumWall.Places; place++)
            {
                WallFrame frame = hung[place];
                Node2D node = _places[place];
                node.Visible = frame != null;
                if (frame == null)
                {
                    continue;
                }
                Compat.Vector3 at = AlbumWall.Position(place, _north);
                node.Position = new Vector2(at.x * GridConversions.CellPixels, -at.y * GridConversions.CellPixels + InFront);
                Shown++;
                ImageTexture picture = frame.Picture != null && _pictures.TryGetValue(frame.Picture, out ImageTexture loaded) ? loaded : null;
                _sprites[place].Texture = picture ?? _bare;
                if (picture != null)
                {
                    Pictured++;
                }
                else if (frame.Picture != null && _asked.Add(frame.Picture))
                {
                    Load(frame.Picture);
                }
            }
        }

        private async void Load(string picture)
        {
            string folder = _sandbox.SaveFolder;
            string game = _game;
            if (folder == null)
            {
                return;
            }
            string path = Path.Combine(AlbumFolders.For(folder, game), picture);
            Image framed = await Task.Run(() =>
            {
                try
                {
                    return File.Exists(path) ? Compose(Image.LoadFromFile(path)) : null;
                }
                catch (Exception)
                {
                    return null; // a picture gone or unreadable: the frame keeps its bare canvas
                }
            });
            if (framed == null || game != _game || !IsInsideTree())
            {
                return;
            }
            _pictures[picture] = ImageTexture.CreateFromImage(framed);
            _version = -1;
        }

        /// <summary>A frame with <paramref name="picture"/> shrunk into it, or a bare canvas for null: safe off the main thread.</summary>
        public static Image Compose(Image picture)
        {
            int w = PictureWidth + 2 * Border, h = PictureHeight + 2 * Border;
            Image framed = Image.CreateEmpty(w + 1, h + 1, false, Image.Format.Rgba8);
            framed.FillRect(new Rect2I(1, 1, w, h), Shadow);
            framed.FillRect(new Rect2I(0, 0, w, h), Edge);
            framed.FillRect(new Rect2I(1, 1, w - 2, h - 2), WoodDark);
            framed.FillRect(new Rect2I(1, 1, w - 3, h - 3), WoodLight);
            framed.FillRect(new Rect2I(2, 2, w - 4, h - 4), Brass);
            framed.FillRect(new Rect2I(Border, Border, PictureWidth, PictureHeight), Canvas);
            Image shrunk = picture == null || picture.IsEmpty() ? null : Shrink(picture);
            if (shrunk != null)
            {
                framed.BlitRect(shrunk, new Rect2I(0, 0, PictureWidth, PictureHeight), new Vector2I(Border, Border));
            }
            return framed;
        }

        // The middle of the picture at the frame's shape, halved until it's near, then brought to size:
        // each halving averages four pixels, so the small picture keeps the large one's colours.
        private static Image Shrink(Image picture)
        {
            Image image = (Image)picture.Duplicate();
            image.Convert(Image.Format.Rgba8);
            int width = image.GetWidth(), height = image.GetHeight();
            int cropW = Math.Min(width, height * PictureWidth / PictureHeight);
            int cropH = Math.Min(height, width * PictureHeight / PictureWidth);
            image = image.GetRegion(new Rect2I((width - cropW) / 2, (height - cropH) / 2, cropW, cropH));
            while (image.GetWidth() >= PictureWidth * 4)
            {
                image.Resize(image.GetWidth() / 2, image.GetHeight() / 2, Image.Interpolation.Bilinear);
            }
            image.Resize(PictureWidth * 2, PictureHeight * 2, Image.Interpolation.Lanczos);
            image.Resize(PictureWidth, PictureHeight, Image.Interpolation.Bilinear);
            return image;
        }
    }
}
