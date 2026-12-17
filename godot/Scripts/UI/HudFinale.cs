using Godot;
using GolemFactory.ClockTower;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// What the finale writes over the city (docs/finale-design.md §1): how to skip it, bottom right, with a circle that
    /// fills while the key is down. The banner is <see cref="HudOverlay"/>'s. What shows and how full is Core's
    /// <see cref="Finale"/>.
    /// </summary>
    public sealed class HudFinale
    {
        public const string KeyPrompt = "Hold Esc to skip";
        public const string PadPrompt = "Hold B to skip";

        private const string RingShader = "res://shaders/hold_ring.gdshader";
        private const float RingSize = 32f;
        private const float PlateHeight = 44f;
        private const float Margin = 16f;

        private static readonly StringName FillKey = "fill";

        private readonly Panel _plate = HudStyle.SlimPlate("SkipPlate");
        private readonly Label _prompt = Ugui.Text("SkipPrompt", KeyPrompt, HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
        private readonly ShaderMaterial _ring;
        private float _fill;

        public HudFinale(Control over)
        {
            float text = Mathf.Ceil(Mathf.Max(HudStyle.WidthOf(_prompt, KeyPrompt), HudStyle.WidthOf(_prompt, PadPrompt)));
            float width = 14f + text + 10f + RingSize + 8f;
            Ugui.Place(_plate, 1f, 0f, 1f, 0f, -Margin, Margin, width, PlateHeight, 1f, 0f);
            _prompt.Position = new Vector2(14f, 0f);
            _prompt.Size = new Vector2(text, PlateHeight);
            _plate.AddChild(_prompt);
            ColorRect ring = ShaderRect.Make("SkipRing", RingShader, out _ring);
            ring.Position = new Vector2(width - RingSize - 8f, (PlateHeight - RingSize) / 2f);
            ring.Size = new Vector2(RingSize, RingSize);
            _plate.AddChild(ring);
            _plate.Visible = false;
            over.AddChild(_plate);
        }

        /// <summary>The way to skip as drawn, empty while it doesn't show; and the circle's share. For scenarios.</summary>
        public string Prompt => _plate.Visible ? _prompt.Text : "";
        public float Fill => _fill;

        public void Show(Finale finale)
        {
            _plate.Visible = finale.ShowsSkip;
            if (!_plate.Visible)
            {
                return;
            }
            _prompt.Text = InputDevices.PadInUse ? PadPrompt : KeyPrompt;
            if (_fill != finale.SkipFill)
            {
                _fill = finale.SkipFill;
                _ring.SetShaderParameter(FillKey, _fill);
            }
        }
    }
}
