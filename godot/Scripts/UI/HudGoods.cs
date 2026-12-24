using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Goods, and how many there are of how many wanted (docs/hud-design.md §2.4): a contract's, or
    /// what the guide's step counts. Each is its icon, its name and, under the name, "34 of 35",
    /// green once it's all there. They fill a row, then start the next. The tool in hand shows its
    /// price the same way (<see cref="AsPrice"/>): "10", or "4 of 10" in red while there's too little.
    /// </summary>
    public sealed partial class HudGoods : Control
    {
        private const float IconSize = 32f; // as drawn: an icon scaled down loses pixels
        private const float IconGap = 6f;
        private const float CellGap = 14f;
        private const float RowHeight = 36f;
        private const float RowGap = 4f;

        private static readonly Color NameInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color CountInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color DoneInk = Ugui.ToGodot(HudColours.Done);
        private static readonly Color ShortInk = Ugui.ToGodot(HudColours.Alarm);

        private readonly List<(TextureRect icon, Label name, Label count)> _cells = new List<(TextureRect, Label, Label)>();
        private IReadOnlyList<GoodCount> _goods = System.Array.Empty<GoodCount>();
        private float _width;

        /// <summary>How far the last row reaches: what stands beside it asks if there is room.</summary>
        public float LastRowWidth { get; private set; }

        /// <summary>How far the longest row reaches.</summary>
        public float WidestRow { get; private set; }

        /// <summary>What is drawn, "Casing 34 of 35 · Lens 2 of 10", or "" while it's hidden; for scenarios.</summary>
        public string Text => !Visible ? "" : string.Join(" · ", _cells.Where(c => c.icon.Visible).Select(c => c.name.Text + " " + c.count.Text));

        public HudGoods()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        /// <summary>How far apart goods start, where they fit in that: two short names in columns. 0 packs them.</summary>
        public float Columns { get; init; }

        /// <summary>Whether the goods are a price to pay, not a count on its way up.</summary>
        public bool AsPrice { get; init; }

        /// <summary>Shows <paramref name="goods"/> in rows of <paramref name="width"/>, and returns how tall they are.</summary>
        public float Show(IReadOnlyList<GoodCount> goods, float width)
        {
            if (width != _width || !goods.SequenceEqual(_goods))
            {
                _width = width;
                _goods = goods;
                LayOut();
            }
            return Size.Y;
        }

        private void LayOut()
        {
            while (_cells.Count < _goods.Count)
            {
                AddCell();
            }
            float x = 0f;
            float y = 0f;
            LastRowWidth = 0f;
            WidestRow = 0f;
            for (int i = 0; i < _cells.Count; i++)
            {
                (TextureRect icon, Label name, Label count) = _cells[i];
                bool shown = i < _goods.Count;
                icon.Visible = name.Visible = count.Visible = shown;
                if (!shown)
                {
                    continue;
                }
                GoodCount good = _goods[i];
                icon.Texture = ItemIcons.Load(good.ItemType);
                name.Text = good.Name;
                count.Text = AsPrice ? good.Price : good.Count;
                HudStyle.SetInk(count, good.IsMet == AsPrice ? CountInk : AsPrice ? ShortInk : DoneInk);

                float text = Mathf.Max(HudStyle.WidthOf(name, name.Text), HudStyle.WidthOf(count, count.Text));
                float natural = IconSize + IconGap + text;
                if (x > 0f && x + natural > _width)
                {
                    x = 0f;
                    y += RowHeight + RowGap;
                }
                icon.Position = new Vector2(x, y + (RowHeight - IconSize) / 2f);
                name.Position = new Vector2(x + IconSize + IconGap, y);
                name.Size = new Vector2(text, 0f);
                count.Position = new Vector2(x + IconSize + IconGap, y + 14f);
                count.Size = new Vector2(text, 0f);
                LastRowWidth = x + natural;
                WidestRow = Mathf.Max(WidestRow, LastRowWidth);
                x += natural <= Columns ? Columns : natural + CellGap;
            }
            Size = new Vector2(_width, _goods.Count == 0 ? 0f : y + RowHeight);
        }

        private void AddCell()
        {
            var icon = new TextureRect { Name = "Icon" + _cells.Count, TextureFilter = ArtTexture.Filter, MouseFilter = MouseFilterEnum.Ignore };
            Label name = Ugui.Text("Name" + _cells.Count, "", HudStyle.SentenceSize, NameInk);
            Label count = HudStyle.Title("Count" + _cells.Count, "", CountInk);
            AddChild(icon);
            AddChild(name);
            AddChild(count);
            _cells.Add((icon, name, count));
        }
    }
}
