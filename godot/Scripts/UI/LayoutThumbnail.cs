using System;
using System.Linq;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.Overview;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// A kept layout's drawing in the list (docs/layouts-design.md §5). A small one is its pieces' own
    /// pictures. Those turn to a speckle in a large one, which is its shape instead, in the overview
    /// map's colours: a tile for each piece, the golems brightest. Drawn once, since a layout never changes.
    /// </summary>
    public sealed partial class LayoutThumbnail : Control
    {
        private const float Margin = 4f;
        private const float NarrowestPicture = 14f; // the pixels a tile needs for its piece to be recognized
        private const float Headroom = 0.75f;       // what stands rises over its own tile by about this much of one
        private static readonly Color Ground = new Color(0.16f, 0.12f, 0.09f, 1f);

        private readonly FactoryLayout _layout;

        public LayoutThumbnail() { } // Godot needs a parameterless constructor for every node type.

        public LayoutThumbnail(FactoryLayout layout, LayoutPictures pictures, Vector2 size)
        {
            Name = "Drawing";
            _layout = layout;
            CustomMinimumSize = size;
            MouseFilter = MouseFilterEnum.Ignore;
            float tile = Mathf.Min((size.X - 2f * Margin) / layout.Size.x, (size.Y - 2f * Margin) / (layout.Size.y + Headroom));
            if (tile < NarrowestPicture)
            {
                return;
            }
            float scale = Mathf.Min(tile / GridConversions.CellPixels, 0.5f); // the art is drawn at twice its size
            tile = scale * GridConversions.CellPixels;
            AddChild(new Pieces(layout, pictures)
            {
                Scale = Vector2.One * scale,
                // Cell 0,0 is the south-west one, and a node's y points south.
                Position = new Vector2((size.X - (layout.Size.x - 1) * tile) / 2f, (size.Y + (layout.Size.y + Headroom - 1) * tile) / 2f).Round(),
                TextureFilter = TextureFilterEnum.Linear,
            });
        }

        /// <summary>Whether it's drawn with its pieces' pictures, for scenarios.</summary>
        public bool HasPictures => GetChildCount() > 0;

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Ground);
            if (_layout == null || HasPictures)
            {
                return;
            }
            // Whole pixels, so every tile of a large one is as wide as the next.
            int tile = Math.Clamp((int)Mathf.Min((Size.X - 2f * Margin) / _layout.Size.x, (Size.Y - 2f * Margin) / _layout.Size.y), 1, (int)NarrowestPicture);
            Vector2 corner = ((Size - new Vector2(_layout.Size.x, _layout.Size.y) * tile) / 2f).Floor();
            Rect2 Tile(CoreVector2Int cell) => new Rect2(corner + new Vector2(cell.x, _layout.Size.y - 1 - cell.y) * tile, Vector2.One * tile); // +y is north
            float gap = tile >= 6 ? 1f : 0f;

            // A belt covers the pipe under it but for the pipe's ends, as on the floor.
            foreach (BuildingCopy building in _layout.Buildings.OrderBy(b => b.PrefabKey == PipeKey ? 0 : 1))
            {
                MapMarkKind kind = FactoryMap.KindOf(building.PrefabKey) ?? MapMarkKind.Machine;
                Rect2 rect = Tile(building.Cell);
                DrawRect(kind == MapMarkKind.Belt ? Strip(rect, building.Facing, 0.15f) : building.PrefabKey == PipeKey ? rect.Grow(-Mathf.Floor(tile * 0.25f)) : rect.Grow(-gap),
                    OverviewTab.MapView.ColourOf(kind));
            }
            foreach (GolemCopy golem in _layout.Golems)
            {
                Rect2 rect = Tile(golem.Cell).Grow(-gap);
                DrawRect(rect, OverviewTab.MapView.MoodColour(GolemMood.Working));
                if (tile >= 6)
                {
                    // A dark edge on the side it works toward.
                    Vector2 way = GridConversions.FacingStep(golem.Facing).Normalized();
                    float edge = Mathf.Floor(tile / 4f);
                    var side = new Vector2(way.X == 0f ? rect.Size.X : edge, way.Y == 0f ? rect.Size.Y : edge);
                    DrawRect(new Rect2(rect.GetCenter() + way * (rect.Size - side) / 2f - side / 2f, side), Ground);
                }
            }
        }

        private const string PipeKey = "SteamPipePrefab";

        // As long as its tile the way it runs, and narrower across, so a run of belts is one line.
        private static Rect2 Strip(Rect2 rect, Facing facing, float off)
        {
            float cut = Mathf.Floor(rect.Size.X * off);
            return facing == Facing.East || facing == Facing.West ? rect.GrowIndividual(0f, -cut, 0f, -cut) : rect.GrowIndividual(-cut, 0f, -cut, 0f);
        }

        private sealed partial class Pieces : Node2D
        {
            private readonly FactoryLayout _layout;
            private readonly LayoutPictures _pictures;

            public Pieces() { }

            public Pieces(FactoryLayout layout, LayoutPictures pictures)
            {
                _layout = layout;
                _pictures = pictures;
            }

            public override void _Draw()
            {
                foreach (BuildingCopy floor in _layout.Buildings.Where(_pictures.IsFloor).OrderBy(b => b.PrefabKey == PipeKey ? 1 : 0))
                {
                    _pictures.DrawFloor(this, _layout, floor, GridConversions.CellToWorld(floor.Cell), Colors.White);
                }
                // North first, so a piece is over the one behind it.
                foreach ((BuildingCopy building, GolemCopy golem) in _layout.Buildings.Where(b => !_pictures.IsFloor(b)).Select(b => (b, (GolemCopy)null))
                    .Concat(_layout.Golems.Select(g => ((BuildingCopy)null, g))).OrderByDescending(p => (p.Item1?.Cell ?? p.Item2.Cell).y))
                {
                    _pictures.DrawStanding(this, building, golem, GridConversions.CellToWorld(building?.Cell ?? golem.Cell), Colors.White);
                }
                DrawSetTransform(Vector2.Zero);
            }
        }
    }
}
