using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Simulation;
using GolemFactory.Steam;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The Sandbox's world HUD, as WorkbenchCanvas.prefab and SimulationControlBar laid it out
    /// (G8), replacing the spike's debug readout:
    /// <list type="bullet">
    ///   <item>top-left, the steam gauge (Coke left and how long it lasts at the current draw);</item>
    ///   <item>top-centre, the simulation control bar (tick, state, play/pause, speeds);</item>
    ///   <item>under it, the alerts strip ("All golems running." or the worst stall), as wide as
    ///   its sentence needs;</item>
    ///   <item>top-right, the city's column (<see cref="HudColumn"/>): the Clock Tower, the
    ///   contract and the golem order.</item>
    /// </list>
    /// All of it hides while a full screen is open, as Unity's hideWhileOpen chrome did. Every
    /// line of text is a Core readout's; this node only places it, in <see cref="HudStyle"/>'s
    /// plates and fonts.
    /// </summary>
    public partial class HudOverlay : CanvasLayer
    {
        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color TextInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color QuietInk = Ugui.ToGodot(HudColours.Quiet);
        private static readonly Color AlarmInk = Ugui.ToGodot(HudColours.Alarm);
        private static readonly Color PausedInk = Ugui.ToGodot(HudColours.Paused);
        private static readonly Color LitInk = Ugui.ToGodot(HudColours.ButtonActiveText);

        // SimulationControlBar was authored against a 1920x1080 reference; at the 1280x720
        // window everything in it is two thirds of its authored size.
        private const float BarScale = 1280f / 1920f;
        private const float BarTop = 6f;
        private const float BarHeight = 52f * BarScale;
        private const float BarGearRoom = 18f; // the gear's half inside the bar's left end
        private const float BarPadding = 8f;

        private WorldNode _world;
        private Control _root;
        private Label _alerts;
        private Label _gauge;
        private Label _tick;
        private Label _state;
        private Button _playPause;
        private Label _playPauseText;
        private ColorRect _clockGear;
        private const float ClockGearSize = 26f;

        // Stopped and dimmed while the factory is paused.
        private static readonly Color ClockGearPaused = new Color(0.62f, 0.60f, 0.58f);

        // The palette's brass (docs/art-style-bible.md §1).
        private static readonly Color ClockGearBody = new Color(0.769f, 0.584f, 0.267f);  // #c49544
        private static readonly Color ClockGearLight = new Color(0.886f, 0.761f, 0.478f); // #e2c27a
        private static readonly Color ClockGearShade = new Color(0.588f, 0.471f, 0.314f); // #967850

        /// <summary>The clock bar's gear, drawn by a shader on the factory's clock: for a scenario.</summary>
        public ColorRect ClockGear => _clockGear;
        private readonly Button[] _speeds = new Button[ClockReadout.SpeedPresets.Length];
        private float _untilRefresh;

        public string AlertsText => _alerts.Text;

        // The strip is as wide as its sentence, between these. The widest stops short of the tower
        // panel, and holds every sentence StallDiagnostics writes ("management" measures them).
        private const float AlertsMinWidth = 340f;
        private const float AlertsMaxWidth = 600f;

        /// <summary>Whether <paramref name="sentence"/> shows whole on the strip at its widest; for a scenario.</summary>
        public bool AlertFits(string sentence) => AlertsWidthFor(sentence) <= AlertsMaxWidth;

        private float AlertsWidthFor(string sentence) => HudStyle.WidthOf(_alerts, sentence) + 2f * HudStyle.Inset;

        private void ShowAlert(string sentence)
        {
            if (_alerts.Text == sentence)
            {
                return;
            }
            _alerts.Text = sentence;
            float half = Mathf.Ceil(Mathf.Clamp(AlertsWidthFor(sentence), AlertsMinWidth, AlertsMaxWidth) / 2f);
            AlertsStrip.OffsetLeft = -half;
            AlertsStrip.OffsetRight = half;
        }

        /// <summary>The alert strip: a click on it looks at the next stopped golem.</summary>
        public Control AlertsStrip { get; private set; }

        private Control _banner;
        private Label _bannerText;

        /// <summary>The tower's stage banner's text while it shows; empty otherwise.</summary>
        public string BannerText => _banner.Visible ? _bannerText.Text : "";

        /// <summary>The line under the last stage's banner, while it shows; empty otherwise.</summary>
        public string BannerNext => _banner.Visible && _bannerSub.Visible ? _bannerSub.Text : "";

        private Label _bannerSub;
        public string GaugeText => _gauge.Text;
        public string TickText => _tick.Text;
        public Button PlayPauseButton => _playPause;
        public Button SpeedButton(int i) => _speeds[i];

        /// <summary>The clock bar's plate, which holds every one of its buttons; for a scenario.</summary>
        public Control ControlBar { get; private set; }
        public bool Showing => _root.Visible;

        private Control _region;
        private Label _regionText;

        /// <summary>
        /// The city's column, top right. The guide's plate docks under it (<see cref="HudColumn.Bottom"/>):
        /// it's drawn on a layer above this one, so at one fixed height it covered the contract's
        /// and the golem order's lines.
        /// </summary>
        public HudColumn City { get; private set; }

        /// <summary>Every plate of the HUD, shown or not: a scenario checks none is over another.</summary>
        public IEnumerable<Control> Pieces =>
            new[] { _gauge.GetParent<Control>(), ControlBar, AlertsStrip, _region, _banner }.Concat(City.Plates);

        /// <summary>The HUD's region plate as drawn, empty outside the Docks; for scenarios.</summary>
        public string RegionLine => _region != null && _region.Visible ? _regionText.Text : "";

        public override void _Ready()
        {
            Layer = 2;
            _world = WorldNode.Find(this);
            _root = Ugui.Fill(new Control { Name = "Hud", MouseFilter = Control.MouseFilterEnum.Ignore });
            AddChild(_root);

            // Alerts strip, under the clock bar, where there is room on both sides for a long
            // sentence: beside the steam gauge it was cut off before the cause.
            Panel strip = Ugui.Place(HudStyle.SlimPlate("AlertsStrip"), 0.5f, 1f, 0.5f, 1f, 0f, -46f, AlertsMinWidth, 26f, 0.5f, 1f);
            _root.AddChild(strip);
            _alerts = Ugui.Fill(Ugui.Text("Text", "All golems running.", HudStyle.SentenceSize, TextInk, align: 2));
            strip.AddChild(_alerts);
            // A click glides the camera to the next stopped golem (docs/game-feel-design.md §2).
            strip.MouseFilter = Control.MouseFilterEnum.Stop;
            strip.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            strip.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    _world.Sandbox.FocusNextAlert();
                }
            };
            AlertsStrip = strip;

            // The Clock Tower's stage banner, while its event plays (§3).
            _banner = Ugui.Place(HudStyle.Plate("TowerBanner"), 0.5f, 0.5f, 0.5f, 0.5f, 0f, 200f, 520f, 64f, 0.5f, 0.5f);
            _bannerText = Ugui.Fill(HudStyle.Banner("BannerText", TitleInk));
            _banner.AddChild(_bannerText);
            // The last stage's banner is the game's end screen: under it, where the game goes on
            // (docs/endless-design.md §3).
            _bannerSub = Ugui.Fill(Ugui.Text("Next", GolemFactory.Contracts.ContractText.EndlessInvitation, HudStyle.SentenceSize, TextInk, align: 2));
            _bannerSub.OffsetTop = 38f;
            _bannerSub.OffsetBottom = -4f;
            _bannerSub.Visible = false;
            _banner.AddChild(_bannerSub);
            _banner.Visible = false;
            _root.AddChild(_banner);

            // Steam gauge.
            Panel gauge = Ugui.Place(HudStyle.SlimPlate("SteamGauge"), 0f, 1f, 0f, 1f, 12f, -10f, 400f, 34f, 0f, 1f);
            _root.AddChild(gauge);
            _gauge = OnSlimPlate(gauge, HudStyle.Title("GaugeText", "", TitleInk));

            City = new HudColumn(_root);

            // The region's name while the player stands in the Docks (docs/region-design.md §5),
            // top centre under the alerts strip, clear of the right-hand panels.
            _region = Ugui.Place(HudStyle.SlimPlate("RegionPlate"), 0.5f, 1f, 0.5f, 1f, 0f, -80f, 380f, 28f, 0.5f, 1f);
            _root.AddChild(_region);
            _regionText = OnSlimPlate(_region, HudStyle.Title("RegionText", "", TitleInk, align: 2));
            _region.Visible = false;

            BuildControlBar();
        }

        private static Label OnSlimPlate(Control plate, Label label)
        {
            Ugui.Fill(label);
            label.OffsetLeft = HudStyle.Inset;
            label.OffsetRight = -HudStyle.Inset;
            plate.AddChild(label);
            return label;
        }

        private void BuildControlBar()
        {
            Panel bar = Ugui.Place(HudStyle.SlimPlate("SimControlBar"),
                // Top centre (G10): the bottom edge belongs to the build bar since it went
                // horizontal. Its width is set below, from what it holds.
                0.5f, 1f, 0.5f, 1f, 0f, -BarTop, 0f, BarHeight, 0.5f, 1f);
            bar.MouseFilter = Control.MouseFilterEnum.Stop;
            _root.AddChild(bar);
            ControlBar = bar;

            // The clock's gear, geared into the bar's left end (clockwork_gear.gdshader): it turns
            // a notch a tick, faster at 2x and 4x, and stands still while the factory is paused.
            _clockGear = ShaderRect.Gear("ClockGear", ClockGearSize, 8, ClockGearBody, ClockGearLight, ClockGearShade);
            _root.AddChild(_clockGear);
            var row = Ugui.Fill(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass });
            row.AddThemeConstantOverride("separation", (int)(8 * BarScale));
            bar.AddChild(row);

            _tick = BarLabel("TickLabel", 150f); // room for "TICK 1,234,567"
            _state = BarLabel("StateLabel", 106f);
            row.AddChild(_tick);
            row.AddChild(_state);
            _playPause = BarButton("PlayPause", 96f, "PAUSE");
            _playPauseText = _playPause.GetNode<Label>("Label");
            _playPause.Pressed += TogglePlayPause;
            row.AddChild(_playPause);
            for (int i = 0; i < _speeds.Length; i++)
            {
                Button speed = BarButton("Speed" + i, 54f, ClockReadout.FormatSpeed(ClockReadout.SpeedPresets[i]));
                int captured = i;
                speed.Pressed += () => _world.Clock.Speed = ClockReadout.SpeedPresets[captured];
                _speeds[i] = speed;
                row.AddChild(speed);
            }

            // As wide as its contents, so a button can't hang off its end: a fixed width was 22 px
            // short of them.
            float content = row.GetCombinedMinimumSize().X;
            row.OffsetLeft = BarGearRoom;
            row.OffsetRight = -BarPadding;
            float half = Mathf.Ceil((content + BarGearRoom + BarPadding) / 2f);
            bar.OffsetLeft = -half;
            bar.OffsetRight = half;
            Ugui.Place(_clockGear, 0.5f, 1f, 0.5f, 1f, -half + 4f, -BarTop - BarHeight / 2f, ClockGearSize, ClockGearSize, 0.5f, 0.5f);
        }

        private static Label BarLabel(string name, float width)
        {
            Label label = HudStyle.Title(name, "", TitleInk, align: 2);
            label.CustomMinimumSize = new Vector2(width * BarScale, 32f * BarScale);
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            return label;
        }

        private static Button BarButton(string name, float width, string text)
        {
            var button = new Button
            {
                Name = name,
                CustomMinimumSize = new Vector2(width * BarScale, 34f * BarScale),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                FocusMode = Control.FocusModeEnum.None,
            };
            HudStyle.Face(button, lit: false, pointedAt: false);
            button.AddChild(Ugui.Fill(HudStyle.Title("Label", text, TextInk, align: 2)));
            return button;
        }

        // How each of the bar's buttons was last drawn, to restyle one only when that changes.
        private readonly Dictionary<Button, (bool lit, bool pointedAt)> _drawnAs = new Dictionary<Button, (bool, bool)>();

        private void ShowButton(Button button, bool lit, Control pointedAt)
        {
            (bool, bool) look = (lit, button == pointedAt);
            if (_drawnAs.TryGetValue(button, out (bool, bool) drawn) && drawn == look)
            {
                return;
            }
            _drawnAs[button] = look;
            HudStyle.Face(button, lit, button == pointedAt);
            button.GetNode<Label>("Label").AddThemeColorOverride("font_color", lit ? LitInk : TextInk);
        }

        /// <summary>
        /// Pause (Space or the pad's Back) does the bar's PAUSE/PLAY button; the pad's d-pad right
        /// does a click on the alert strip (docs/steam-deck-design.md D4). Neither over a full screen.
        /// </summary>
        public override void _UnhandledInput(InputEvent e)
        {
            if (ModalScreens.AnyOpen(GetTree()))
            {
                return;
            }
            if (e.IsActionPressed(PadBindings.Pause))
            {
                TogglePlayPause();
                GetViewport().SetInputAsHandled();
            }
            else if (e.IsActionPressed(PadBindings.AlertNext))
            {
                _world.Sandbox.FocusNextAlert();
                GetViewport().SetInputAsHandled();
            }
        }

        private void TogglePlayPause()
        {
            if (_world.Clock.State == ClockState.Paused)
            {
                _world.Clock.Play();
            }
            else
            {
                _world.Clock.Pause();
            }
        }

        public override void _Process(double delta)
        {
            using var perf = NodePerf.Measure("node.hud");
            _root.Visible = !ModalScreens.AnyOpen(GetTree());
            if (!_root.Visible)
            {
                return;
            }

            SimulationClock clock = _world.Clock;
            _tick.Text = "TICK " + ClockReadout.FormatTick(clock.CurrentTick);
            bool paused = clock.State == ClockState.Paused;
            _state.Text = ClockReadout.Describe(clock.State, clock.TicksPerSecond, clock.Speed);
            HudStyle.SetInk(_state, paused ? PausedInk : QuietInk);
            _playPauseText.Text = paused ? "PLAY" : "PAUSE";
            // Asked of the viewport, as the build bar does: a headless run never sends enter and exit.
            Control pointedAt = GetViewport().GuiGetHoveredControl();
            ShowButton(_playPause, lit: false, pointedAt);
            _clockGear.SelfModulate = paused ? ClockGearPaused : Colors.White;
            int active = ClockReadout.IndexOfSpeed(clock.Speed);
            for (int i = 0; i < _speeds.Length; i++)
            {
                ShowButton(_speeds[i], lit: i == active, pointedAt);
            }

            ShowAlert(_world.Sandbox.Alerts?.Text ?? "");
            Player.CameraDirector camera = _world.Sandbox.Camera;
            _banner.Visible = camera.TowerPhase != Player.TowerEventPhase.None && camera.TowerRevealed;
            if (_banner.Visible)
            {
                _bannerText.Text = Player.TowerBanner.Text(camera.TowerStageNumber, camera.TowerStageName);
                bool last = camera.TowerStageNumber >= _world.Sandbox.ClockTower.Site.StageCount;
                _bannerSub.Visible = last;
                _bannerText.OffsetBottom = last ? -24f : 0f;
            }

            // The two readouts refresh on Unity's 0.25 s interval rather than every frame.
            _untilRefresh -= (float)delta;
            if (_untilRefresh > 0f)
            {
                return;
            }
            _untilRefresh = 0.25f;

            SteamNetwork steam = _world.Sandbox.Steam;
            SteamGaugeReading reading = SteamGaugeUtility.Compute(steam.TotalCokeStock, steam.LastEvaluatedWorkingCount, steam.TotalPeakCokeStock);
            // Labelled: "0 Coke - 0/min - idle" alone did not say it was the boilers' fuel (G10).
            _gauge.Text = "Boiler fuel  " + SteamGaugeUtility.Format(reading);
            HudStyle.SetInk(_gauge, reading.IsLow ? AlarmInk : reading.HasCountdown ? TitleInk : QuietInk);

            City.Show(_world.Sandbox);

            string region = GolemFactory.World.Docks.RegionName(_world.Sandbox.Interactor.PlayerCell, _world.Sandbox.Bounds.DocksNorth);
            _regionText.Text = region;
            _region.Visible = region.Length > 0;
        }
    }
}
