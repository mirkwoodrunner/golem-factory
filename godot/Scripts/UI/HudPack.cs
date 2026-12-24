using System;
using Godot;
using GolemFactory.Economy;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The pack glance, bottom left (docs/hud-design.md §2.6): up to six goods in the player's pack,
    /// each its icon and how many. A click opens the Pack screen. Pointed at, a good is named over
    /// it. Which goods, and where, is Core's <see cref="PackGlance"/>.
    ///
    /// <para>
    /// The first three places are the bottom row and the rest stand on it, so the plate grows up and
    /// to the right and no good moves. With both rows it's as tall as the tool rack beside it.
    /// </para>
    /// </summary>
    public sealed class HudPack
    {
        private const int Columns = 3;
        private const float FromTheLeft = 8f;
        private const float Padding = 6f;     // over and under the icons: two rows are the rack's height
        private const float SidePadding = 8f;
        private const float IconSize = 32f;   // as drawn: an icon scaled down loses pixels
        private const float CountGap = 3f;
        private const float CellGap = 4f;
        private const float HintHeight = 26f;
        private const float Refresh = 0.25f;

        private static readonly Color CountInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color NoneInk = Ugui.ToGodot(HudColours.Quiet);

        // Coal and Coke are nearly the plate's own colour, and here a good has no name beside it.
        private static readonly Color SlotFace = Ugui.ToGodot(HudColours.BarTrack);

        private readonly Control[] _cells = new Control[PackGlance.Places];
        private readonly TextureRect[] _icons = new TextureRect[PackGlance.Places];
        private readonly Label[] _counts = new Label[PackGlance.Places];
        private readonly string[] _goods = new string[PackGlance.Places];
        private readonly int[] _drawn = new int[PackGlance.Places];
        private readonly Label _hint = Ugui.Text("PackHint", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text), align: 2);
        private readonly float _cellWidth;
        private object _tool;
        private float _untilRefresh;

        /// <param name="open">Opens the Pack screen.</param>
        public HudPack(Control hud, Action open)
        {
            for (int i = 0; i < PackGlance.Places; i++)
            {
                _counts[i] = HudStyle.Title("Count" + i, "", CountInk);
                _icons[i] = new TextureRect { Name = "Icon" + i, TextureFilter = ArtTexture.Filter, Size = new Vector2(IconSize, IconSize), MouseFilter = Control.MouseFilterEnum.Ignore };
                _cells[i] = new Control { Name = "Good" + i, MouseFilter = Control.MouseFilterEnum.Pass, Visible = false };
                _cells[i].AddChild(new ColorRect
                {
                    Name = "Slot", Color = SlotFace, Position = new Vector2(1f, 1f), Size = new Vector2(IconSize - 2f, IconSize - 2f),
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                });
                _cells[i].AddChild(_icons[i]);
                _cells[i].AddChild(_counts[i]);
                Plate.AddChild(_cells[i]);
                _drawn[i] = -1;
            }
            // Every digit is as wide as the next, so any three are as wide as these.
            float count = HudStyle.WidthOf(_counts[0], "999");
            _cellWidth = IconSize + CountGap + count;
            for (int i = 0; i < PackGlance.Places; i++)
            {
                _cells[i].Size = new Vector2(_cellWidth, IconSize);
                _counts[i].Position = new Vector2(IconSize + CountGap, 0f);
                _counts[i].Size = new Vector2(count, IconSize);
            }

            Plate.MouseFilter = Control.MouseFilterEnum.Stop; // a click on it isn't one on the floor
            Plate.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            Plate.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    open();
                }
            };
            Plate.Visible = false;
            hud.AddChild(Plate);
            Hint.Visible = false;
            Hint.AddChild(Ugui.Fill(_hint));
            hud.AddChild(Hint);
        }

        public Panel Plate { get; } = HudStyle.SlimPlate("PackGlance");

        /// <summary>The name of the good pointed at, over the plate.</summary>
        public Panel Hint { get; } = HudStyle.SlimPlate("PackHintPlate");
        public string HintText => Hint.Visible ? _hint.Text : "";

        /// <summary>A good's place on the plate, and what is drawn there ("Scrap 12", or "" for none); for scenarios.</summary>
        public Control Cell(int place) => _cells[place];
        public string TextAt(int place) => _cells[place].IsVisibleInTree() ? ItemTiers.DisplayName(_goods[place]) + " " + _counts[place].Text : "";

        /// <summary>Called each frame with what the pointer is on. The goods are read as often as the HUD's other readouts, and at once when the tool in hand changes.</summary>
        public void Show(SandboxWorld world, Control pointedAt, float delta)
        {
            _untilRefresh -= delta;
            object tool = (object)world.Build.Layouts.Stamp ?? world.Build.ActivePrefab;
            if (_untilRefresh <= 0f || _tool != tool)
            {
                _untilRefresh = Refresh;
                _tool = tool;
                world.LookInPack();
                Draw(world.Glance);
            }

            int at = Plate.Visible && pointedAt != null ? Array.IndexOf(_cells, pointedAt) : -1;
            Hint.Visible = at >= 0;
            if (at >= 0)
            {
                _hint.Text = ItemTiers.DisplayName(_goods[at]);
                float wide = HudStyle.WidthOf(_hint, _hint.Text) + 2f * HudStyle.Inset;
                Ugui.Place(Hint, 0f, 0f, 0f, 0f, FromTheLeft, BuildMenuNode.BottomGap + Plate.Size.Y + BuildMenuNode.PieceGap, wide, HintHeight, 0f, 0f);
            }
        }

        private void Draw(PackGlance glance)
        {
            Plate.Visible = glance.IsShown;
            if (!glance.IsShown)
            {
                return;
            }
            bool moved = false;
            int last = 0;
            for (int i = 0; i < PackGlance.Places; i++)
            {
                string good = glance.Goods[i];
                if (good != null)
                {
                    last = i;
                }
                if (good != _goods[i])
                {
                    moved = true;
                    _goods[i] = good;
                    _drawn[i] = -1;
                    _cells[i].Visible = good != null;
                    if (good != null)
                    {
                        _icons[i].Texture = ItemIcons.Load(good);
                    }
                }
                if (good != null && glance.CountAt(i) != _drawn[i])
                {
                    _drawn[i] = glance.CountAt(i);
                    _counts[i].Text = PackGlance.Describe(_drawn[i]);
                    HudStyle.SetInk(_counts[i], _drawn[i] > 0 ? CountInk : NoneInk);
                }
            }
            if (!moved)
            {
                return;
            }
            int rows = last / Columns + 1;
            int columns = rows > 1 ? Columns : last + 1;
            float height = rows * IconSize + 2f * Padding;
            for (int i = 0; i < PackGlance.Places; i++)
            {
                _cells[i].Position = new Vector2(SidePadding + i % Columns * (_cellWidth + CellGap), height - Padding - (i / Columns + 1) * IconSize);
            }
            Ugui.Place(Plate, 0f, 0f, 0f, 0f, FromTheLeft, BuildMenuNode.BottomGap, columns * (_cellWidth + CellGap) - CellGap + 2f * SidePadding, height, 0f, 0f);
        }
    }
}
