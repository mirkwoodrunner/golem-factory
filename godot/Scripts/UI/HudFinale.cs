using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.ClockTower;
using GolemFactory.Contracts;
using GolemFactory.UI;
using GolemFactory.World;
using Stop = GolemFactory.Nodes.PadFocus.Stop;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// What the finale writes over the city (docs/finale-design.md §1, §4): how to skip it, bottom right, with a circle that
    /// fills while the key is down, and the card it ends with. The last stage's banner is <see cref="HudOverlay"/>'s. What
    /// shows is Core's <see cref="Finale"/>, and what the card says is <see cref="FinaleCard"/> and <see cref="FinaleFacts"/>.
    /// </summary>
    public sealed class HudFinale
    {
        public const string KeyPrompt = "Hold Esc to skip";
        public const string PadPrompt = "Hold B to skip";

        private const string RingShader = "res://shaders/hold_ring.gdshader";
        private const float RingSize = 32f;
        private const float PlateHeight = 44f;
        private const float Margin = 16f;

        private const float CardWidth = 560f, CardHeight = 416f;
        private const float RowsTop = 106f, RowHeight = 28f, RowsWidth = 380f, NumberWidth = 120f;
        private const int CardText = 15;
        private const float Shade = 0.35f; // how far the city is darkened behind it

        private static readonly StringName FillKey = "fill";

        private readonly SandboxWorld _sandbox;
        private readonly Panel _plate = HudStyle.SlimPlate("SkipPlate");
        private readonly Label _prompt = Ugui.Text("SkipPrompt", KeyPrompt, HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
        private readonly ShaderMaterial _ring;
        private float _fill;

        private readonly ColorRect _shade;
        private readonly Panel _card = HudStyle.Plate("FinaleCard");
        private readonly Label[] _numbers = new Label[FinaleCard.Labels.Count];
        private readonly long[] _values = Enumerable.Repeat(-1L, FinaleCard.Labels.Count).ToArray();
        private long _countedAt = -1; // the tick: counting goes over every window in the city, and nothing changes between two
        private readonly Button[] _buttons = new Button[2];
        private readonly bool?[] _pointedAt = new bool?[2];
        private readonly List<Stop> _stops = new List<Stop>();
        private readonly PadFocus _pad;

        public HudFinale(Control over, SandboxWorld sandbox)
        {
            _sandbox = sandbox;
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

            // It takes every click that isn't a button's.
            _shade = Ugui.Fill(new ColorRect { Name = "FinaleShade", Color = new Color(0f, 0f, 0f, Shade), MouseFilter = Control.MouseFilterEnum.Stop, Visible = false });
            over.AddChild(_shade);
            Ugui.Place(_card, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, 0.5f, 0.5f);
            _shade.AddChild(_card);
            BuildCard();
            _pad = new PadFocus(_card);
            for (int i = 0; i < _buttons.Length; i++)
            {
                _stops.Add(new Stop("Button", i, _buttons[i]));
            }
        }

        private void BuildCard()
        {
            Color ink = Ugui.ToGodot(HudColours.Text), brass = Ugui.ToGodot(HudColours.Title);
            Label title = HudStyle.Banner("Title", brass);
            title.Text = FinaleCard.Title;
            Put(title, 0f, 24f, CardWidth, 40f);
            Put(Ugui.Text("Line", FinaleCard.Line, CardText, ink, align: 2), 0f, 66f, CardWidth, 24f);
            float left = (CardWidth - RowsWidth) / 2f;
            for (int i = 0; i < _numbers.Length; i++)
            {
                float top = RowsTop + i * RowHeight;
                Put(Ugui.Text("Label" + i, FinaleCard.Labels[i], CardText, ink), left, top, RowsWidth - NumberWidth, RowHeight);
                _numbers[i] = HudStyle.Title("Number" + i, "", brass, align: 4);
                Put(_numbers[i], left + RowsWidth - NumberWidth, top, NumberWidth, RowHeight);
                Put(new ColorRect { Name = "Rule" + i, Color = new Color(brass, 0.18f), MouseFilter = Control.MouseFilterEnum.Ignore },
                    left, top + RowHeight - 1f, RowsWidth, 1f);
            }
            Put(Ugui.Text("Next", ContractText.EndlessInvitation, CardText, ink, align: 2), 0f, 290f, CardWidth, 24f);
            string[] words = { FinaleCard.KeepBuilding, FinaleCard.WatchAgain };
            for (int i = 0; i < _buttons.Length; i++)
            {
                _buttons[i] = new Button { Name = "Button" + i, FocusMode = Control.FocusModeEnum.None };
                _buttons[i].AddChild(Ugui.Fill(HudStyle.Title("Words", words[i], i == 0 ? Ugui.ToGodot(HudColours.ButtonActiveText) : ink, align: 2)));
                Put(_buttons[i], CardWidth / 2f + (i == 0 ? -210f : 10f), 340f, 200f, 40f);
            }
            _buttons[0].Pressed += () => Answer(_sandbox.Finale.CloseCard);
            _buttons[1].Pressed += () => Answer(_sandbox.WatchFinale);
        }

        private void Put(Control control, float x, float y, float width, float height)
        {
            control.Position = new Vector2(x, y);
            control.Size = new Vector2(width, height);
            _card.AddChild(control);
        }

        // A press while the card is still coming up was for something else.
        private void Answer(System.Action action)
        {
            if (_sandbox.Finale.CardReady)
            {
                action();
            }
        }

        // --- For scenarios ----------------------------------------------------------------------

        /// <summary>The way to skip as drawn, empty while it doesn't show; and the circle's share.</summary>
        public string Prompt => _plate.Visible ? _prompt.Text : "";
        public float Fill => _fill;

        public Control Card => _card;
        public Control SkipPlate => _plate;
        public bool CardShown => _shade.Visible;
        public Button KeepBuilding => _buttons[0];
        public Button WatchAgain => _buttons[1];
        public string NumberShown(int row) => _numbers[row].Text;
        public bool PadRingVisible => CardShown && _pad.RingVisible;
        public int PadStop => _pad.Index;

        // --- Input, given by HudOverlay -----------------------------------------------------------

        /// <summary>A mouse's press belongs to the card while it's up.</summary>
        public bool Takes(InputEvent e) => e is InputEventMouseButton && _sandbox.Finale?.ShowsCard == true;

        /// <summary>A key or a pad's button, while the finale plays: the card's, if it's up.</summary>
        public void Pressed(InputEvent e)
        {
            if (!_sandbox.Finale.ShowsCard || !e.IsPressed() || e.IsEcho())
            {
                return;
            }
            bool enter = e is InputEventKey key && key.PhysicalKeycode is Key.Enter or Key.KpEnter;
            if (enter || e.IsAction(BuildCursorNode.CancelAction) || (e is InputEventKey && e.IsAction(PlayerNode.Interact)))
            {
                Answer(_sandbox.Finale.CloseCard);
            }
            else if (e is InputEventJoypadButton && e.IsAction(PlayerNode.Interact) && _pad.Current(_stops) is Stop at)
            {
                PadFocus.Press(at.Control);
            }
        }

        // --- Each frame ---------------------------------------------------------------------------

        public void Show(Finale finale, double delta)
        {
            _plate.Visible = finale.ShowsSkip;
            if (_plate.Visible)
            {
                _prompt.Text = InputDevices.PadInUse ? PadPrompt : KeyPrompt;
                if (_fill != finale.SkipFill)
                {
                    _fill = finale.SkipFill;
                    _ring.SetShaderParameter(FillKey, _fill);
                }
            }
            if (finale.ShowsCard)
            {
                ShowCard(finale, delta);
            }
            else if (_shade.Visible)
            {
                _shade.Visible = false;
                _countedAt = -1;
                _pad.Reset();
                _pad.Hide();
            }
        }

        private void Count(FinaleFacts facts)
        {
            for (int i = 0; i < _numbers.Length; i++)
            {
                if (_values[i] != facts[i])
                {
                    _values[i] = facts[i];
                    _numbers[i].Text = FinaleCard.Number(facts[i]);
                }
            }
        }

        private void ShowCard(Finale finale, double delta)
        {
            _shade.Visible = true;
            _shade.Modulate = new Color(1f, 1f, 1f, finale.CardLight);
            if (_countedAt != _sandbox.Clock.CurrentTick)
            {
                _countedAt = _sandbox.Clock.CurrentTick;
                Count(_sandbox.FinaleFacts);
            }
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool pointedAt = !InputDevices.PadInUse && _buttons[i].IsHovered();
                if (_pointedAt[i] != pointedAt)
                {
                    _pointedAt[i] = pointedAt;
                    HudStyle.Face(_buttons[i], lit: i == 0, pointedAt);
                }
            }
            if (InputDevices.PadInUse && finale.CardReady)
            {
                _pad.Update(_stops, delta);
            }
            else
            {
                _pad.Hide();
            }
        }
    }
}
