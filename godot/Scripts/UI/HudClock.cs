using System.Collections.Generic;
using Godot;
using GolemFactory.Simulation;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The clock, top centre (docs/hud-design.md §2.2): whether time is running, and how fast. A face
    /// that tells the city's time (docs/day-night-design.md §4): an hour there is a minute of the factory's. How
    /// long the factory has run is beside it, with the buttons that stop it and set its speed. Pointed at, it also
    /// says the day and the hour, and the tick, for a player timing a program. What it says is Core's
    /// <see cref="ClockReadout"/> and <see cref="DayCycle"/>.
    /// </summary>
    public sealed class HudClock
    {
        private const float FaceSize = 48f;
        private const float FromTheTop = 4f;
        private const float BarX = FaceSize / 2f; // from behind the face's middle
        private const float BarY = 3f;
        private const float BarHeight = 42f;
        private const float ButtonWidth = 36f;
        private const float ButtonHeight = 32f;
        private const float ButtonGap = 4f;
        private const float TextX = FaceSize - BarX + 8f;
        private const float HintHeight = 44f; // two lines

        /// <summary>The longest the time gets before the plate would have to grow: over a year of play.</summary>
        public const string LongestTime = "9999:59:59";

        /// <summary>Where the clock ends, from the top of the screen.</summary>
        public const float Bottom = FromTheTop + FaceSize;

        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color TextInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color PausedInk = Ugui.ToGodot(HudColours.Paused);
        private static readonly Color LitInk = Ugui.ToGodot(HudColours.ButtonActiveText);

        private static readonly StringName LongTurnKey = "long_turn";
        private static readonly StringName ShortTurnKey = "short_turn";

        private readonly SimulationClock _clock;
        private readonly WorldSky _sky;
        private readonly Label _time = HudStyle.Title("ClockTime", "", TitleInk);
        private readonly Control _face = HudStyle.Picture("ClockFace", "res://art/UI/Hud/hud_dial_clock.png");
        private readonly ShaderMaterial _hands;
        private readonly TextureRect _sign;
        private readonly Texture2D _pause = GD.Load<Texture2D>("res://art/UI/Hud/hud_icon_pause.png");
        private readonly Texture2D _play = GD.Load<Texture2D>("res://art/UI/Hud/hud_icon_play.png");
        private readonly Button[] _speeds = new Button[ClockReadout.SpeedPresets.Length];
        private readonly Label _hint = Ugui.Text("ClockHint", "", HudStyle.SentenceSize, TextInk, align: 2);

        private long _second = -1;
        private float _hour = -1f;
        private bool? _paused;

        public HudClock(Control hud, SimulationClock clock, WorldSky sky)
        {
            _clock = clock;
            _sky = sky;
            hud.AddChild(Body);

            // It keeps a click off the floor behind it.
            Bar.MouseFilter = Control.MouseFilterEnum.Stop;
            Bar.Position = new Vector2(BarX, BarY);
            Bar.AddChild(_time);
            Body.AddChild(Bar);
            float x = TextX + HudStyle.WidthOf(_time, LongestTime);
            _time.Position = new Vector2(TextX, 0f);
            _time.Size = new Vector2(x - TextX, BarHeight);
            x += 8f;

            PlayPause = MakeButton("PlayPause", ref x);
            PlayPause.Pressed += Toggle;
            _sign = new TextureRect
            {
                Name = "Sign", StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            PlayPause.AddChild(Ugui.Fill(_sign));
            for (int i = 0; i < _speeds.Length; i++)
            {
                int captured = i;
                _speeds[i] = MakeButton("Speed" + i, ref x);
                _speeds[i].Pressed += () => _clock.Speed = ClockReadout.SpeedPresets[captured];
                _speeds[i].AddChild(Ugui.Fill(HudStyle.Title("Label", ClockReadout.FormatSpeed(ClockReadout.SpeedPresets[i]), TextInk, align: 2)));
            }
            Bar.Size = new Vector2(x - ButtonGap + 8f, BarHeight);
            Ugui.Place(Body, 0.5f, 1f, 0.5f, 1f, 0f, -FromTheTop, Mathf.Ceil((BarX + Bar.Size.X) / 2f) * 2f, FaceSize, 0.5f, 1f);

            _face.MouseFilter = Control.MouseFilterEnum.Stop;
            Body.AddChild(_face);
            Body.AddChild(ShaderRect.Hands("ClockHands", FaceSize, 17f, 11f, 0f, 3f, out _hands));

            Hint = HudStyle.SlimPlate("ClockHintPlate");
            Hint.Visible = false;
            Hint.AddChild(Ugui.Fill(_hint));
            hud.AddChild(Hint);
        }

        /// <summary>The clock's face and its plate together.</summary>
        public Control Body { get; } = new Control { Name = "Clock", MouseFilter = Control.MouseFilterEnum.Ignore };

        /// <summary>The plate, which holds every one of the buttons.</summary>
        public Panel Bar { get; } = HudStyle.SlimPlate("SimControlBar");

        /// <summary>The hour's and the tick's plate, up while the clock is pointed at.</summary>
        public Panel Hint { get; }

        public Button PlayPause { get; }
        public Button Speed(int i) => _speeds[i];

        /// <summary>The factory's time, or "Paused"; and the hour's and the tick's lines while they're up, else empty.</summary>
        public string TimeText => _time.Text;
        public string HintText => Hint.Visible ? _hint.Text : "";

        /// <summary>The hands as their shader draws them, in turns from 12; for scenarios.</summary>
        public float LongTurn => _hands.GetShaderParameter(LongTurnKey).AsSingle();
        public float ShortTurn => _hands.GetShaderParameter(ShortTurnKey).AsSingle();

        private Button MakeButton(string name, ref float x)
        {
            var button = new Button
            {
                Name = name,
                Position = new Vector2(x, (BarHeight - ButtonHeight) / 2f),
                Size = new Vector2(ButtonWidth, ButtonHeight),
                FocusMode = Control.FocusModeEnum.None,
            };
            x += ButtonWidth + ButtonGap;
            HudStyle.Face(button, lit: false, pointedAt: false);
            Bar.AddChild(button);
            return button;
        }

        public void Toggle()
        {
            if (_clock.State == ClockState.Paused)
            {
                _clock.Play();
            }
            else
            {
                _clock.Pause();
            }
        }

        /// <summary>Called each frame. <paramref name="hintTop"/> is where the tick's plate goes, under the alerts strip.</summary>
        public void Show(Control pointedAt, float hintTop)
        {
            bool paused = _clock.State == ClockState.Paused;
            long second = ClockReadout.Seconds(_clock.CurrentTick, _clock.TicksPerSecond);
            if (second != _second || paused != _paused)
            {
                _second = second;
                _time.Text = ClockReadout.Describe(_clock.State, _clock.CurrentTick, _clock.TicksPerSecond);
            }
            if (_sky.Hour != _hour)
            {
                _hour = _sky.Hour;
                _hands.SetShaderParameter(LongTurnKey, DayCycle.LongHandTurn(_sky.Ticks));
                _hands.SetShaderParameter(ShortTurnKey, DayCycle.ShortHandTurn(_sky.Ticks));
            }
            if (paused != _paused)
            {
                _paused = paused;
                HudStyle.SetInk(_time, paused ? PausedInk : TitleInk);
                _sign.Texture = paused ? _play : _pause;
            }

            Draw(PlayPause, lit: false, pointedAt);
            int active = ClockReadout.IndexOfSpeed(_clock.Speed);
            for (int i = 0; i < _speeds.Length; i++)
            {
                Draw(_speeds[i], lit: i == active, pointedAt);
            }

            Hint.Visible = pointedAt != null && (pointedAt == _face || pointedAt == Bar || Bar.IsAncestorOf(pointedAt));
            if (Hint.Visible)
            {
                string hour = DayCycle.Describe(_sky.Ticks);
                string tick = ClockReadout.DescribeTick(_clock.State, _clock.CurrentTick, _clock.TicksPerSecond, _clock.Speed);
                _hint.Text = hour + "\n" + tick;
                float wide = Mathf.Max(HudStyle.WidthOf(_hint, hour), HudStyle.WidthOf(_hint, tick)) + 2f * HudStyle.Inset;
                Ugui.Place(Hint, 0.5f, 1f, 0.5f, 1f, 0f, -hintTop, Mathf.Ceil(wide / 2f) * 2f, HintHeight, 0.5f, 1f);
            }
        }

        // How each button was last drawn, to restyle one only when that changes.
        private readonly Dictionary<Button, (bool lit, bool pointedAt)> _drawnAs = new Dictionary<Button, (bool, bool)>();

        private void Draw(Button button, bool lit, Control pointedAt)
        {
            (bool, bool) look = (lit, button == pointedAt);
            if (_drawnAs.TryGetValue(button, out (bool, bool) drawn) && drawn == look)
            {
                return;
            }
            _drawnAs[button] = look;
            HudStyle.Face(button, lit, button == pointedAt);
            if (button != PlayPause)
            {
                HudStyle.SetInk(button.GetNode<Label>("Label"), lit ? LitInk : TextInk);
            }
        }
    }
}
