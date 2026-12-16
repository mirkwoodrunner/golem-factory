using Godot;
using GolemFactory.Contracts;
using GolemFactory.Golems;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The golem order in the column (docs/golem-sales-design.md §4), on one line: the golem, who
    /// wants it, and how many are sold.
    /// </summary>
    public sealed class HudGolemOrder : IHudPiece
    {
        // The golem at half its size, from its head down: a plate of one line shows 28 rows of it,
        // which is its head, its chest and most of its arms.
        private const float PortraitX = 8f;
        private const float PortraitEdge = 3f;
        private const float PortraitGap = 4f;
        private const float CountGap = 6f;

        private readonly AtlasTexture _golem = new AtlasTexture();
        private readonly TextureRect _portrait;
        private readonly Label _line = HudStyle.Sentence("Line", Ugui.ToGodot(HudColours.Text));
        private readonly Label _count = HudStyle.Title("Count", "", Ugui.ToGodot(HudColours.Title), align: 4);
        private string _chassis;
        private Vector2 _golemAt;   // where it is on its sprite
        private Vector2 _golemSize; // at half its size

        public HudGolemOrder()
        {
            Plate = HudStyle.SlimPlate("GolemOrder");
            _portrait = new TextureRect
            {
                Name = "Portrait",
                Texture = _golem,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                // Each pixel the average of four of the sprite's. Nearest keeps one in four, and an
                // outline one pixel wide came out in pieces.
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            };
            Plate.AddChild(_portrait);
            Plate.AddChild(_line);
            Plate.AddChild(_count);
        }

        public Panel Plate { get; }

        /// <summary>"Tramway Company wants Pressers" and "1 of 3", as drawn; empty with no order. For scenarios.</summary>
        public string LineText => Plate.Visible ? _line.Text : "";
        public string CountText => Plate.Visible ? _count.Text : "";

        public float Show(SandboxWorld world)
        {
            GolemOrderBoard orders = world.GolemOrders;
            string line = GolemOrderText.HudLine(orders);
            if (line.Length == 0)
            {
                return 0f;
            }
            _line.Text = line;
            _count.Text = GolemOrderText.HudCount(orders);
            if (orders.Current.Chassis != _chassis)
            {
                _chassis = orders.Current.Chassis;
                TakeGolem(world, _chassis);
            }

            const float right = HudColumn.Width - HudStyle.Inset;
            float count = HudStyle.WidthOf(_count, _count.Text);
            float from = PortraitX + _golemSize.X + PortraitGap;
            float height = HudColumn.PlaceLine(_line, from, right - count - CountGap - from);
            _count.Size = new Vector2(count, 0f);
            _count.Position = new Vector2(right - count, Mathf.Floor((height - _count.Size.Y) / 2f));

            var portrait = new Vector2(_golemSize.X, Mathf.Min(_golemSize.Y, height - 2f * PortraitEdge));
            if (portrait != _portrait.Size)
            {
                _portrait.Size = portrait;
                _golem.Region = new Rect2(_golemAt, 2f * portrait);
            }
            _portrait.Position = new Vector2(PortraitX, height - PortraitEdge - portrait.Y);
            return height;
        }

        private void TakeGolem(SandboxWorld world, string chassis)
        {
            // The board only ever orders a chassis that is defined.
            string stem = GolemFrames.Stem(world.Definitions.Chassis[chassis].chassisSprite);
            var texture = GD.Load<Texture2D>("res://art/" + GolemFrames.FileName(stem, GolemFrameKey.Base(Facing.South)));
            // No wider or taller than it's drawn, in pairs of pixels: some golems are much smaller than others.
            Rect2I drawn = texture.GetImage().GetUsedRect();
            Vector2I from = drawn.Position / 2;
            Vector2I to = (drawn.End + Vector2I.One) / 2;
            _golem.Atlas = texture;
            _golemAt = 2 * from;
            _golemSize = to - from;
            _portrait.Size = Vector2.Zero; // its part of the sprite is taken again, whatever size the last golem was
        }
    }
}
