using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Data;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.Player;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// What the copy tool draws over the factory (docs/layouts-design.md §2): the box being dragged and
    /// its count, then the layout in hand, each piece in gold, grey or red as <see cref="LayoutStamp"/>
    /// says. A piece that stands there already isn't drawn: it can be seen.
    ///
    /// <para>
    /// Drawn, not built of nodes, because a layout can be 256 pieces and is planned again at every
    /// cell. The floor's tiles are under what stands, and the rest is over it: a ghost behind a
    /// boiler couldn't be read.
    /// </para>
    /// </summary>
    public sealed partial class LayoutGhost : Node2D
    {
        private const int StandingZ = 5; // over everything that stands, under the roof
        private const float BoxFill = 0.10f;

        private sealed partial class Sheet : Node2D
        {
            public System.Action<Node2D> Paint;
            public override void _Draw() => Paint?.Invoke(this);
        }

        private readonly Dictionary<string, (Texture2D texture, Vector2 offset)> _pictures = new Dictionary<string, (Texture2D, Vector2)>();
        private readonly Dictionary<string, PlaceableEntry> _entries;
        private readonly SandboxWorld _world;
        private readonly Sheet _floor;
        private readonly Sheet _standing;
        private readonly Sheet _box;
        private readonly Label _count;
        private Texture2D _tile;
        private Texture2D _arrow;
        private readonly ShaderMaterial _tinted;
        private LayoutStamp _drawn;
        private FactoryLayout _drawnLayout;
        private readonly List<StampState> _drawnStates = new List<StampState>();
        private (CoreVector2Int min, CoreVector2Int max) _drawnBox;
        private Color _gold, _grey, _red;

        private static readonly StringName BuiltTint = "built";
        private static readonly StringName ShortTint = "short_of";
        private static readonly StringName BlockedTint = "blocked";

        public LayoutGhost() { } // Godot needs a parameterless constructor for every node type.

        public LayoutGhost(SandboxWorld world)
        {
            Name = "LayoutGhost";
            _world = world;
            _entries = world.AllPlaceables.ToDictionary(p => p.Key);
            _tinted = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/layout_ghost.gdshader") };
            _floor = new Sheet { Name = "Floor", Paint = PaintFloor, Material = _tinted, Visible = false };
            _standing = new Sheet { Name = "Standing", Paint = PaintStanding, Material = _tinted, ZAsRelative = false, ZIndex = StandingZ, Visible = false };
            _box = new Sheet { Name = "Box", Paint = PaintBox, ZAsRelative = false, ZIndex = StandingZ, Visible = false };
            _count = HudStyle.Title("Count", "", Ugui.ToGodot(UI.HudColours.Title));
            _count.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.05f, 0.03f, 0.9f)); // as the popups': it's over the factory
            _count.AddThemeConstantOverride("outline_size", 4);
            _count.ClipText = false; // a label that clips asks for no width
            _count.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            _count.Visible = false;
        }

        /// <summary>Whether a layout, or a box, is drawn, and the box's count; for scenarios.</summary>
        public bool ShowsLayout => _floor.Visible;
        public bool ShowsBox => _box.Visible;
        public string CountText => _count.Visible && _count.Size.X >= HudStyle.WidthOf(_count, _count.Text) - 1f ? _count.Text : "";

        /// <summary>How many pieces are drawn, for scenarios.</summary>
        public int PiecesDrawn { get; private set; }

        /// <summary>How many times the layout has been drawn, for scenarios: moving it, or a pulse, isn't one.</summary>
        public int Redraws { get; private set; }

        /// <summary>Where the layout's south-west cell is drawn, for scenarios.</summary>
        public Vector2 DrawnAt => _floor.Position;

        public override void _Ready()
        {
            _tile = GD.Load<Texture2D>("res://art/build_ghost_tile.png");
            _arrow = GD.Load<Texture2D>("res://art/facing_arrow.png");
            AddChild(_floor);
            AddChild(_standing);
            AddChild(_box);
            var overlay = new CanvasLayer { Layer = 5 }; // with the popups
            AddChild(overlay);
            overlay.AddChild(_count);
        }

        /// <summary>Called each frame; <paramref name="overUi"/> while the pointer is on the HUD, where a click isn't one on the floor.</summary>
        public void Show(LayoutTool tool, bool overUi, float time)
        {
            LayoutStamp stamp = overUi ? null : tool.Stamp;
            _floor.Visible = _standing.Visible = stamp != null;
            if (stamp != null)
            {
                Send(BuiltTint, ref _gold, Tint(BuildGhostState.Valid, time));
                Send(ShortTint, ref _grey, Tint(BuildGhostState.Unaffordable, time));
                Send(BlockedTint, ref _red, Tint(BuildGhostState.Blocked, time));
                // A plan is a new object at each cell, and mostly the same picture somewhere else.
                if (stamp != _drawn)
                {
                    _drawn = stamp;
                    _floor.Position = _standing.Position = GridConversions.CellToWorld(stamp.Corner);
                    if (PictureChanged(tool.Held, stamp))
                    {
                        Redraws++;
                        PiecesDrawn = stamp.Pieces.Count - stamp.Count(StampState.Standing);
                        _floor.QueueRedraw();
                        _standing.QueueRedraw();
                    }
                }
            }

            // A drag that crosses the HUD is still a drag.
            _box.Visible = _count.Visible = tool.IsBoxing;
            if (tool.IsBoxing)
            {
                if (_drawnBox != (tool.BoxMin, tool.BoxMax))
                {
                    _drawnBox = (tool.BoxMin, tool.BoxMax);
                    _box.QueueRedraw();
                }
                _count.Text = tool.InBox.Summary;
                _count.ResetSize();
                Rect2 box = BoxRect();
                Vector2 top = GetViewport().GetCanvasTransform() * new Vector2(box.GetCenter().X, box.Position.Y);
                _count.Position = new Vector2(Mathf.Floor(top.X - _count.Size.X / 2f), Mathf.Max(0f, Mathf.Floor(top.Y - _count.Size.Y - 2f)));
            }
        }

        private Color Tint(BuildGhostState state, float time) => Ugui.ToGodot(BuildGhostVisuals.Evaluate(state, time, _world.Motion.Pulse));

        private void Send(StringName name, ref Color sent, Color tint)
        {
            if (tint != sent)
            {
                sent = tint;
                _tinted.SetShaderParameter(name, tint);
            }
        }

        // Whether another layout is in hand, or a piece's state isn't the one it was drawn in.
        private bool PictureChanged(FactoryLayout layout, LayoutStamp stamp)
        {
            bool changed = layout != _drawnLayout || _drawnStates.Count != stamp.Pieces.Count;
            for (int i = 0; i < stamp.Pieces.Count && !changed; i++)
            {
                changed = stamp.Pieces[i].State != _drawnStates[i];
            }
            if (changed)
            {
                _drawnLayout = layout;
                _drawnStates.Clear();
                foreach (StampPiece piece in stamp.Pieces)
                {
                    _drawnStates.Add(piece.State);
                }
            }
            return changed;
        }

        // The state, for the shader to colour.
        private static Color TintOf(StampPiece piece) =>
            new Color(piece.State == StampState.Blocked ? 1f : piece.State == StampState.Short ? 0.5f : 0f, 0f, 0f);

        // From the layout's corner, where the sheets stand.
        private Vector2 PlaceOf(StampPiece piece) => GridConversions.CellToWorld(piece.Cell) - GridConversions.CellToWorld(_drawn.Corner);

        private IEnumerable<StampPiece> Drawn => _drawn.Pieces.Where(p => p.State != StampState.Standing);

        private bool IsFloor(StampPiece piece, out PlaceableBelt belt, out PlaceableSteamPipe pipe)
        {
            PlaceableBuilding prefab = piece.Building == null ? null : _world.Build.Layouts.Held.PrefabOf(piece.Building);
            belt = prefab?.GetPart<PlaceableBelt>();
            pipe = prefab?.GetPart<PlaceableSteamPipe>();
            return belt != null || pipe != null;
        }

        private void PaintFloor(Node2D on)
        {
            FactoryLayout layout = _world.Build.Layouts.Held;
            if (layout == null)
            {
                return;
            }
            foreach (StampPiece piece in Drawn)
            {
                Vector2 at = PlaceOf(piece);
                Color tint = TintOf(piece);
                on.DrawSetTransform(at);
                on.DrawTexture(_tile, -_tile.GetSize() / 2f, tint);
                if (!IsFloor(piece, out PlaceableBelt belt, out PlaceableSteamPipe pipe))
                {
                    continue;
                }
                string role;
                Facing facing;
                if (pipe != null)
                {
                    role = BuildingView.RoleOf(layout.PipeShapeOf(piece.Drawn, out facing));
                }
                else if (_world.Build.Layouts.Held.PrefabOf(piece.Building).GetPart<PlaceableBeltSplitter>() != null)
                {
                    (role, facing) = ("splitter", Facing.East); // its one picture isn't turned
                }
                else
                {
                    (role, facing) = (BuildingView.RoleOf(layout.BeltShapeOf(piece.Drawn)), piece.Building.Facing);
                }
                Texture2D texture = Picture(_entries[piece.Building.PrefabKey].ShapeSprites[role]).texture;
                on.DrawSetTransform(at, GridConversions.FacingToRotation(facing));
                on.DrawTexture(texture, -texture.GetSize() / 2f, tint);
            }
            on.DrawSetTransform(Vector2.Zero);
        }

        private void PaintStanding(Node2D on)
        {
            if (_world.Build.Layouts.Held == null)
            {
                return;
            }
            // North first, so a piece is over the one behind it.
            foreach (StampPiece piece in Drawn.Where(p => !IsFloor(p, out _, out _)).OrderByDescending(p => p.Cell.y))
            {
                (Texture2D texture, Vector2 offset) = piece.Golem != null
                    ? Standing(GolemNode.PictureOf(piece.Golem.Chassis, piece.Golem.Facing))
                    : Picture(_entries[piece.Building.PrefabKey].Sprite);
                on.DrawSetTransform(Vector2.Zero);
                on.DrawTexture(texture, PlaceOf(piece) + offset, TintOf(piece));
            }
            // Which way each golem works and each station builds, over the pictures.
            foreach (StampPiece piece in Drawn.Where(p => p.Golem != null || p.Building.PrefabKey == "GolemConstructionStationPrefab"))
            {
                Facing facing = piece.Golem?.Facing ?? piece.Building.Facing;
                on.DrawSetTransform(PlaceOf(piece) + GridConversions.FacingStep(facing) * 0.5f, GridConversions.FacingToRotation(facing));
                on.DrawTexture(_arrow, -_arrow.GetSize() / 2f, TintOf(piece));
            }
            on.DrawSetTransform(Vector2.Zero);
        }

        private Rect2 BoxRect()
        {
            Vector2 half = Vector2.One * GridConversions.CellPixels / 2f;
            CoreVector2Int min = _world.Build.Layouts.BoxMin, max = _world.Build.Layouts.BoxMax;
            Vector2 from = GridConversions.CellToWorld(new CoreVector2Int(min.x, max.y)) - half; // Core's north is Godot's less
            return new Rect2(from, GridConversions.CellToWorld(new CoreVector2Int(max.x, min.y)) + half - from);
        }

        private void PaintBox(Node2D on)
        {
            Color gold = Ugui.ToGodot(BuildGhostVisuals.ValidTint);
            on.DrawRect(BoxRect(), new Color(gold, BoxFill));
            on.DrawRect(BoxRect().Grow(-1f), gold, filled: false, width: 2f);
        }

        private static (Texture2D, Vector2) Standing(Texture2D texture) =>
            (texture, new Vector2(-texture.GetWidth() / 2f, -texture.GetHeight()));

        private (Texture2D texture, Vector2 offset) Picture(string name)
        {
            if (!_pictures.TryGetValue(name, out (Texture2D, Vector2) picture))
            {
                Sprite2D sprite = SpritePivots.Make(name);
                picture = (sprite.Texture, sprite.Offset);
                sprite.Free();
                _pictures[name] = picture;
            }
            return picture;
        }
    }
}
