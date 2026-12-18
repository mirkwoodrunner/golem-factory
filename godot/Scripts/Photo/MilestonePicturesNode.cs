using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using GolemFactory.Album;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Takes each milestone's picture (docs/photo-milestones-design.md §2, §4): the world alone,
    /// framed where the milestone happened, by a view of its own that shares the world's canvas,
    /// as a save's picture is (<see cref="GameSaves"/>). The screen the player sees doesn't move.
    /// Which picture, and when its place is drawn right, is Core's (<see cref="SandboxWorld.NextPicture"/>).
    /// It's written beside the saves, in its game's folder, off the main thread. A headless run takes none.
    /// </summary>
    public partial class MilestonePicturesNode : Node
    {
        private WorldNode _world;
        private SubViewport _view;
        private bool _busy;

        /// <summary>The scene's node, by its place.</summary>
        public static MilestonePicturesNode Find(Node from) =>
            from.GetTree().CurrentScene?.GetNodeOrNull<MilestonePicturesNode>("MilestonePictures");

        /// <summary>Pictures written this session, and the last one's path: for scenarios.</summary>
        public int Taken { get; private set; }
        public string LastPicture { get; private set; }

        /// <summary>A picture is being drawn or written.</summary>
        public bool Busy => _busy;

        private SandboxWorld Sandbox => _world.Sandbox;

        public override void _Ready()
        {
            _world = WorldNode.Find(this);
        }

        public override void _Process(double delta)
        {
            if (_busy || _world?.Sandbox?.SaveFolder == null || DisplayServer.GetName() == "headless")
            {
                return;
            }
            Milestone next = Sandbox.NextPicture;
            if (next != null)
            {
                Take(next);
            }
        }

        private async void Take(Milestone milestone)
        {
            _busy = true;
            MilestoneAlbum album = Sandbox.Album;
            string game = album.GameId, folder = AlbumFolders.For(Sandbox.SaveFolder, game);
            string file = Milestones.FileName(milestone.Id);
            try
            {
                Image image = await Draw(milestone.Place);
                if (Sandbox.Album != album || album.GameId != game || milestone.Picture != null)
                {
                    return; // a load came between: the picture is another game's
                }
                if (image == null || image.IsEmpty())
                {
                    throw new InvalidOperationException("nothing was drawn");
                }
                // A PNG the size of the screen takes tens of milliseconds to write: not on the frame the player sees.
                string path = await Task.Run(() =>
                {
                    Directory.CreateDirectory(folder);
                    string to = Path.Combine(folder, file);
                    Error saved = image.SavePng(to);
                    return saved == Error.Ok ? to : throw new IOException(saved.ToString());
                });
                if (album.GameId == game)
                {
                    album.Pictured(milestone, file);
                    Taken++;
                    LastPicture = path;
                }
            }
            catch (Exception failure)
            {
                GD.PushWarning($"A milestone's picture wasn't saved: {failure.Message}");
                if (album.GameId == game)
                {
                    album.Pictured(milestone, null);
                }
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>The world drawn by the picture's own view, framed on <paramref name="place"/>, at the screen's size.</summary>
        private async Task<Image> Draw(MilestonePlace place)
        {
            Viewport main = GetViewport();
            if (_view == null)
            {
                // Kept for the scene: freeing a view that shares the world's canvas tripped the renderer (GameSaves).
                _view = new SubViewport
                {
                    Name = "MilestoneView",
                    World2D = main.World2D,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
                    CanvasItemDefaultTextureFilter = main.CanvasItemDefaultTextureFilter,
                };
                AddChild(_view);
            }
            Vector2 size = main.GetVisibleRect().Size;
            (Compat.Vector2 middle, float halfHeight) = Milestones.Frame(place, Sandbox.Bounds, size.X / size.Y);
            Vector2 at = GridConversions.PointToWorld(middle);
            float zoom = size.Y / 2f / (halfHeight * GridConversions.CellPixels);
            _view.Size = (Vector2I)size;
            _view.CanvasTransform = new Transform2D(new Vector2(zoom, 0f), new Vector2(0f, zoom), size / 2f - at * zoom);
            _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
            try
            {
                // Two frames: the one it was asked for in may already be drawing.
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                return _view.GetTexture().GetImage();
            }
            finally
            {
                if (IsInstanceValid(_view))
                {
                    _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
                }
            }
        }
    }
}
