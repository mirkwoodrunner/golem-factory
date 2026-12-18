using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>One piece of the city's column: a plate that draws itself and says how tall that is.</summary>
    public interface IHudPiece
    {
        Panel Plate { get; }

        /// <summary>Draws what <paramref name="world"/> has for it now, and returns how tall it is: 0 with nothing to say.</summary>
        float Show(SandboxWorld world);
    }

    /// <summary>
    /// The city's column, top right (docs/hud-design.md §2.4): what the player is working toward.
    /// The Clock Tower, the contract and the golem order, each only as tall as what it says and the
    /// next one under it. The guide docks under the last (<see cref="Bottom"/>).
    ///
    /// <para>
    /// It's laid out by hand, not by a container, because the guide is drawn later in the same frame
    /// on a layer of its own: a container would move the plates a frame after that.
    /// </para>
    /// </summary>
    public sealed class HudColumn
    {
        public const float Width = 320f;
        public const float FromTheRight = 12f;
        private const float Top = 10f;
        private const float Gap = 6f; // the fullest column, with the guide's longest step, stops just over the tool rack

        /// <summary>A piece of one line, and the room over and under its text.</summary>
        internal const float LineHeight = 34f;
        private const float LinePadding = 8f;

        private readonly IHudPiece[] _pieces;

        public HudColumn(Control hud)
        {
            _pieces = new IHudPiece[] { Tower, Contract, Order };
            foreach (IHudPiece piece in _pieces)
            {
                Ugui.Place(piece.Plate, 1f, 1f, 1f, 1f, -FromTheRight, -Top, Width, LineHeight, 1f, 1f);
                piece.Plate.Visible = false;
                hud.AddChild(piece.Plate);
            }
        }

        public HudTowerCard Tower { get; } = new HudTowerCard();
        public HudContract Contract { get; } = new HudContract();
        public HudGolemOrder Order { get; } = new HudGolemOrder();

        /// <summary>Every plate, top to bottom, shown or not; for scenarios.</summary>
        public IEnumerable<Control> Plates => _pieces.Select(p => p.Plate);

        /// <summary>Where the next piece goes: the guide's plate.</summary>
        public float Bottom { get; private set; } = Top;

        public void Show(SandboxWorld world)
        {
            float top = Top;
            foreach (IHudPiece piece in _pieces)
            {
                float height = piece.Show(world);
                piece.Plate.Visible = height > 0f;
                if (height > 0f)
                {
                    piece.Plate.OffsetTop = top;
                    piece.Plate.OffsetBottom = top + height;
                    top += height + Gap;
                }
            }
            Bottom = top;
        }

        /// <summary>
        /// Puts <paramref name="line"/> on a one-line piece from <paramref name="x"/>, as wide as
        /// <paramref name="width"/>, and returns how tall the piece is: a long sentence wraps, and
        /// the piece grows for it.
        /// </summary>
        internal static float PlaceLine(Label line, float x, float width)
        {
            float text = HudStyle.HeightAt(line, width);
            float height = Mathf.Max(LineHeight, text + 2f * LinePadding);
            line.Position = new Vector2(x, Mathf.Floor((height - text) / 2f));
            return height;
        }
    }
}
