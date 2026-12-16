using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// A bar on the HUD: how much of what is wanted there is, filled from the left. Drawn, so it's
    /// one control, and drawn again only when what it shows changes.
    /// </summary>
    public sealed partial class HudBar : Control
    {
        private static readonly Color Track = Ugui.ToGodot(HudColours.BarTrack);

        private float _share;
        private Color _fill;

        /// <summary>The lit edge along the top of the fill, in pixels.</summary>
        public float Edge { get; init; } = 1f;

        /// <summary>How much of the bar is filled, 0 to 1, and in what colour; for scenarios.</summary>
        public float Share => _share;
        public Color Fill => _fill;

        public HudBar()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void Show(float share, Color fill)
        {
            if (share == _share && fill == _fill)
            {
                return;
            }
            _share = share;
            _fill = fill;
            QueueRedraw();
        }

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Track);
            float width = Mathf.Round(Size.X * _share);
            if (width > 0f)
            {
                DrawRect(new Rect2(0f, 0f, width, Size.Y), _fill);
                DrawRect(new Rect2(0f, 0f, width, Edge), _fill.Lightened(0.35f));
            }
        }
    }
}
