using Godot;
using GolemFactory.Simulation;
using GolemFactory.Steam;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The steam dial, top left (docs/hud-design.md §2.1): how long until the fires go out. The needle
    /// is the Coke held over the most there has been, and beside it are the time that's left, the
    /// Coke and what burns it. There's nothing to measure before the first boiler, so it isn't
    /// shown. What it says is Core's <see cref="SteamGaugeUtility"/>.
    /// </summary>
    public sealed class HudSteamDial
    {
        private const float FaceSize = 74f;
        private const float PlateX = 38f;   // from behind the face
        private const float PlateY = 9f;
        private const float PlateHeight = 56f;
        private const float TextX = FaceSize - PlateX + 10f;
        private const float Width = 264f;   // "99,999 Coke · 480 a minute"; the hud scenario measures it
        private const float Refresh = 0.25f;

        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color QuietInk = Ugui.ToGodot(HudColours.Quiet);
        private static readonly Color AlarmInk = Ugui.ToGodot(HudColours.Alarm);

        private static readonly StringName LongTurn = "long_turn";

        private readonly Label _headline = HudStyle.Title("SteamHeadline", "", TitleInk);
        private readonly Label _detail = Ugui.Text("SteamDetail", "", HudStyle.SentenceSize, Ugui.ToGodot(HudColours.Text));
        private readonly ShaderMaterial _needle;
        private SteamGaugeReading _reading;
        private float _untilRefresh;
        private float _shown = float.NaN;
        private double _at;

        public HudSteamDial(Control hud)
        {
            Ugui.Place(Body, 0f, 1f, 0f, 1f, 12f, -8f, Width, FaceSize, 0f, 1f);
            Body.Visible = false;
            hud.AddChild(Body);

            Plate.Position = new Vector2(PlateX, PlateY);
            Plate.Size = new Vector2(Width - PlateX, PlateHeight);
            Body.AddChild(Plate);
            float wide = Plate.Size.X - TextX - HudStyle.Inset;
            _headline.Position = new Vector2(TextX, 6f);
            _headline.Size = new Vector2(wide, 24f);
            _detail.Position = new Vector2(TextX, 30f);
            _detail.Size = new Vector2(wide, 18f);
            Plate.AddChild(_headline);
            Plate.AddChild(_detail);

            Body.AddChild(HudStyle.Picture("SteamFace", "res://art/UI/Hud/hud_dial_steam.png"));
            Body.AddChild(ShaderRect.Hands("SteamNeedle", FaceSize, 24f, 0f, 6f, 4f, out _needle));
        }

        /// <summary>The dial and its plate, shown once there is a boiler.</summary>
        public Control Body { get; } = new Control { Name = "SteamDial", MouseFilter = Control.MouseFilterEnum.Ignore };

        /// <summary>The plate its words are on, behind the face.</summary>
        public Panel Plate { get; } = HudStyle.Plate("SteamPlate");

        public string HeadlineText => _headline.Text;
        public string DetailText => _detail.Text;

        /// <summary>Where the needle is drawn, as a share of the scale; for scenarios.</summary>
        public float Needle => _shown;

        /// <summary>Called each frame: the words every quarter of a second, the needle as the factory's clock runs.</summary>
        public void Show(SandboxWorld world, float seconds)
        {
            SteamNetwork steam = world.Steam;
            bool lit = steam.BoilerCount > 0;
            if (Body.Visible != lit)
            {
                Body.Visible = lit;
                _untilRefresh = 0f;
                _shown = float.NaN;
            }
            if (!lit)
            {
                return;
            }

            _untilRefresh -= seconds;
            if (_untilRefresh <= 0f)
            {
                _untilRefresh = Refresh;
                _reading = SteamGaugeUtility.Compute(steam.TotalCokeStock, steam.LastEvaluatedWorkingCount, steam.TotalPeakCokeStock);
                _headline.Text = SteamGaugeUtility.Headline(_reading);
                _detail.Text = SteamGaugeUtility.Detail(_reading);
                HudStyle.SetInk(_headline, _reading.IsLow ? AlarmInk : _reading.HasCountdown ? TitleInk : QuietInk);
            }

            SimulationClock clock = world.Clock;
            double now = clock.CurrentTick + (double)clock.TickFraction;
            float next = float.IsNaN(_shown) ? _reading.Fill
                : DialNeedle.Follow(_shown, _reading.Fill, now - _at, world.Motion.TickMotion);
            _at = now;
            if (next != _shown)
            {
                _shown = next;
                _needle.SetShaderParameter(LongTurn, DialNeedle.Turn(next));
            }
        }
    }
}
