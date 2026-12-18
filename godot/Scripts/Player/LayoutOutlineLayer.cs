using System.Linq;
using Godot;
using GolemFactory.Layouts;
using GolemFactory.Player;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The outlines on the floor (docs/layouts-design.md §3): each piece still to build, pale grey in a
    /// thin frame on its tile. On the floor's level, so the player and everything that stands is over
    /// them: they're a drawing. Drawn again only when one comes or goes, or the zoom asks for a wider line.
    /// </summary>
    public sealed partial class LayoutOutlineLayer : Node2D
    {
        // The ghost's grey, for what can't be paid for, and paler: it stays on the floor for minutes.
        private const float Alpha = 0.55f;

        private static readonly Color Short = new Color(0.5f, 0f, 0f); // the shader's word for grey

        private readonly LayoutOutlines _outlines;
        private readonly LayoutPictures _pictures;
        private int _drawn = -1;
        private float _line;

        public LayoutOutlineLayer() { } // Godot needs a parameterless constructor for every node type.

        public LayoutOutlineLayer(SandboxWorld world, LayoutPictures pictures)
        {
            Name = "LayoutOutlines";
            _outlines = world.Build.Outlines;
            _pictures = pictures;
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/layout_ghost.gdshader") };
            material.SetShaderParameter("short_of", new Color(Ugui.ToGodot(BuildGhostVisuals.UnaffordableTint), Alpha));
            Material = material;
        }

        /// <summary>How many outlines are drawn, and how often they have been, for scenarios.</summary>
        public int PiecesDrawn { get; private set; }
        public int Redraws { get; private set; }

        public override void _Process(double delta)
        {
            // A line thinner than a screen pixel loses some of its sides, so it's drawn wider from farther off.
            float line = Mathf.Max(2f, Mathf.Ceil(1f / GetScreenTransform().Scale.X));
            if (_drawn != _outlines.Version || _line != line)
            {
                (_drawn, _line) = (_outlines.Version, line);
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            Redraws++;
            PiecesDrawn = _outlines.All.Count;
            // A line is drawn around its middle, so half of it in keeps it on its own tile.
            var tile = new Rect2(Vector2.One * ((_line - GridConversions.CellPixels) / 2f), Vector2.One * (GridConversions.CellPixels - _line));
            foreach (Outline outline in _outlines.All)
            {
                Vector2 at = GridConversions.CellToWorld(outline.Cell);
                DrawSetTransform(at);
                DrawRect(tile, Short, filled: false, width: _line);
                if (_pictures.IsFloor(outline.Building))
                {
                    _pictures.DrawFloor(this, _outlines.Picture, outline.Building, at, Short);
                }
            }
            Outline[] standing = _outlines.All.Where(o => !_pictures.IsFloor(o.Building)).OrderByDescending(o => o.Cell.y).ToArray();
            foreach (Outline outline in standing) // north first, so a piece is over the one behind it
            {
                _pictures.DrawStanding(this, outline.Building, outline.Golem, GridConversions.CellToWorld(outline.Cell), Short);
            }
            foreach (Outline outline in standing)
            {
                _pictures.DrawArrow(this, outline.Building, outline.Golem, GridConversions.CellToWorld(outline.Cell), Short);
            }
            DrawSetTransform(Vector2.Zero);
        }
    }
}
