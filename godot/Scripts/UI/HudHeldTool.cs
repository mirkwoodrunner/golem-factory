using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The plate over the tool rack (docs/hud-design.md §2.5): the tool in hand by name, and each
    /// good of its price, in red while the player has too little of it. What it says is Core's
    /// <see cref="HeldTool"/>; <see cref="BuildMenuNode"/> places it.
    /// </summary>
    public sealed class HudHeldTool
    {
        private const float Gap = 14f;       // between the name and the first good
        private const float Padding = 8f;    // over and under the goods
        private const float WidestGoods = 480f;
        private const float TwoLines = 52f;  // a name and a hint, as tall as one row of goods
        private const float HintDrop = 20f;  // between the two lines' middles

        private readonly Label _name = HudStyle.Title("Name", "", Ugui.ToGodot(HudColours.Title));
        private readonly Label _hint = Ugui.Text("Hint", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
        private readonly Label _note = Ugui.Text("Note", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
        private readonly HudGoods _price = new HudGoods { Name = "Price", AsPrice = true };
        private bool _riveted = true;

        public HudHeldTool()
        {
            Plate.AddChild(_name);
            Plate.AddChild(_hint);
            Plate.AddChild(_note);
            Plate.AddChild(_price);
        }

        public Panel Plate { get; } = HudStyle.Plate("HeldTool");

        /// <summary>Whether there is a tool to name.</summary>
        public bool HasTool { get; private set; }

        /// <summary>The name, and the price as drawn ("Iron Plate 4 of 10", "Free"); for scenarios.</summary>
        public string NameText => _name.Text;
        public string HintText => _hint.Text;
        public string PriceText => _note.Text.Length > 0 ? _note.Text : _price.Text;

        /// <summary>Writes <paramref name="tool"/> on the plate and sizes it to that; null is empty hands.</summary>
        public void Show(HeldTool tool)
        {
            HasTool = tool != null;
            if (tool == null)
            {
                return;
            }
            bool hasPrice = tool.Price.Count > 0;
            bool hasHint = tool.Hint.Length > 0;
            if ((hasPrice || hasHint) != _riveted)
            {
                _riveted = hasPrice || hasHint; // one line has no room for rivets
                HudStyle.SetRiveted(Plate, _riveted);
            }
            _name.Text = tool.Name;
            _hint.Text = tool.Hint;
            _note.Text = tool.Note;
            float goods = _price.Show(tool.Price, WidestGoods);
            float height = Mathf.Max(hasHint ? TwoLines : HudColumn.LineHeight, goods + 2f * Padding);
            float left = hasHint
                ? Mathf.Max(PlaceLine(_name, HudStyle.Inset, height - HintDrop), PlaceLine(_hint, HudStyle.Inset, height + HintDrop))
                : PlaceLine(_name, HudStyle.Inset, height);
            float x = HudStyle.Inset + left + (hasPrice || tool.Note.Length > 0 ? Gap : 0f);
            _price.Position = new Vector2(x, Padding);
            // The goods' widest row, not their last: a layout's can need two.
            Plate.Size = new Vector2(x + (hasPrice ? _price.WidestRow : PlaceLine(_note, x, height)) + HudStyle.Inset, height);
        }

        // Each line is centred in a height of its own: the plate's, or for two lines one less and one more.
        private static float PlaceLine(Label line, float x, float height)
        {
            float width = HudStyle.WidthOf(line, line.Text);
            float text = line.GetCombinedMinimumSize().Y;
            line.Size = new Vector2(width, text);
            line.Position = new Vector2(x, Mathf.Floor((height - text) / 2f));
            return width;
        }
    }
}
