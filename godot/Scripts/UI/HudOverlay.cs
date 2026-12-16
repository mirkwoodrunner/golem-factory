using Godot;
using GolemFactory.ClockTower;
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
    ///   <item>top-right, the Clock Tower panel (stage, demand table, starved alert).</item>
    /// </list>
    /// All of it hides while a full screen is open, as Unity's hideWhileOpen chrome did. Every
    /// line of text is a Core readout's; this node only places and colours it.
    /// </summary>
    public partial class HudOverlay : CanvasLayer
    {
        private static readonly Color Amber = new Color(0.85f, 0.66f, 0.32f, 1f);
        private static readonly Color Coral = new Color(1f, 0.52f, 0.40f, 1f);
        private static readonly Color Dim = new Color(0.55f, 0.52f, 0.47f, 1f);
        private static readonly Color Win = new Color(0.62f, 0.86f, 0.55f, 1f);
        private static readonly Color Plate = new Color(0.09f, 0.08f, 0.07f, 0.94f);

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
        private Label _headline;
        private Label _demand;
        private Label _starved;
        private Label _tick;
        private Label _state;
        private Button _playPause;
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
        private const float AlertsPadding = 12f;
        private const int AlertsFontSize = 13;

        /// <summary>Whether <paramref name="sentence"/> shows whole on the strip at its widest; for a scenario.</summary>
        public bool AlertFits(string sentence) => AlertsWidthFor(sentence) <= AlertsMaxWidth;

        private float AlertsWidthFor(string sentence) =>
            Mathf.Ceil(_alerts.GetThemeFont("font").GetStringSize(sentence, HorizontalAlignment.Left, -1f, AlertsFontSize).X)
            + 2f * AlertsPadding;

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

        public const string CreativeHeadline = "Creative world";
        public const string CreativeNote = "Every card and building is yours, and nothing costs a thing. Your pack refills itself. No guide, no Clock Tower.";

        private Control _tower;
        private Control _contract;
        private Label _contractText;
        private Control _order;
        private Label _orderText;
        private float _orderTop;
        private Control _region;
        private Label _regionText;

        /// <summary>The top-right column's plates, top to bottom, shown or not; for scenarios.</summary>
        public Control[] Column => new[] { _tower, _contract, _order };

        /// <summary>
        /// How far down the guide's plate docks: under the last of the column's plates that shows.
        /// It's drawn on a layer above this one, so at one fixed height it covered the contract's
        /// and the golem order's lines.
        /// </summary>
        public float GuideTop => (_order.Visible ? _order : _contract.Visible ? _contract : _tower).OffsetBottom + 10f;

        /// <summary>The HUD's region plate as drawn, empty outside the Docks; for scenarios.</summary>
        public string RegionLine => _region != null && _region.Visible ? _regionText.Text : "";

        /// <summary>The HUD's contract line as drawn, empty while none is up; for scenarios.</summary>
        public string ContractLine => _contract != null && _contract.Visible ? _contractText.Text : "";

        /// <summary>The golem order's line under the contract's (docs/golem-sales-design.md §4), or empty.</summary>
        public string OrderLine => _order != null && _order.Visible ? _orderText.Text : "";

        /// <summary>The tower panel's lines under the headline, as drawn, for scenarios.</summary>
        public string TowerDetail => _demand?.Text ?? "";

        /// <summary>The tower panel's headline as drawn, for scenarios.</summary>
        public string TowerHeadline => _headline?.Text ?? "";

        public override void _Ready()
        {
            Layer = 2;
            _world = WorldNode.Find(this);
            _root = Ugui.Fill(new Control { Name = "Hud", MouseFilter = Control.MouseFilterEnum.Ignore });
            AddChild(_root);

            // Alerts strip, under the clock bar, where there is room on both sides for a long
            // sentence: beside the steam gauge it was cut off before the cause.
            Panel strip = Ugui.Place(Ugui.Image("AlertsStrip", Ugui.NineSlice("res://art/UI/Hud/hud_panel_bolted.png", 12, 10, 12, 10), new Color(0f, 0f, 0f, 0.55f)),
                0.5f, 1f, 0.5f, 1f, 0f, -46f, AlertsMinWidth, 26f, 0.5f, 1f);
            _root.AddChild(strip);
            _alerts = Ugui.Fill(Ugui.Text("Text", "All golems running.", AlertsFontSize, Colors.White, align: 2));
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
            _banner = Ugui.Place(Ugui.Image("TowerBanner", Ugui.NineSlice("res://art/UI/Hud/hud_panel_bolted.png", 12, 10, 12, 10), new Color(0.16f, 0.11f, 0.07f, 0.92f)),
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 200f, 520f, 64f, 0.5f, 0.5f);
            _banner.MouseFilter = Control.MouseFilterEnum.Ignore;
            _bannerText = Ugui.Fill(Ugui.Text("Text", "", 22, Amber, align: 2, bold: true));
            _banner.AddChild(_bannerText);
            // The last stage's banner is the game's end screen: under it, where the game goes on
            // (docs/endless-design.md §3).
            _bannerSub = Ugui.Fill(Ugui.Text("Next", GolemFactory.Contracts.ContractText.EndlessInvitation, 13, ManagementScreen.ItemNameInk, align: 2));
            _bannerSub.OffsetTop = 38f;
            _bannerSub.OffsetBottom = -4f;
            _bannerSub.Visible = false;
            _banner.AddChild(_bannerSub);
            _banner.Visible = false;
            _root.AddChild(_banner);

            // Steam gauge.
            ColorRect gauge = Ugui.Place(Ugui.Rect("SteamGauge", Plate), 0f, 1f, 0f, 1f, 12f, -10f, 400f, 34f, 0f, 1f);
            _root.AddChild(gauge);
            _gauge = Ugui.Place(Ugui.Text("GaugeText", "", 16, Amber), 0f, 0f, 1f, 1f, 0f, 0f, -16f, -8f);
            gauge.AddChild(_gauge);

            // Clock Tower panel.
            _tower = Ugui.Place(Ugui.Rect("ClockTowerPanel", Plate), 1f, 1f, 1f, 1f, -12f, -10f, 320f, 148f, 1f, 1f);
            _root.AddChild(_tower);
            _headline = TopLeft(Ugui.Place(Ugui.Text("Headline", "", 17, Amber), 0f, 0.8f, 1f, 0.98f, 0f, 0f, -16f, 0f));
            _demand = TopLeft(Ugui.Place(Ugui.Text("DemandTable", "", 14, Amber), 0f, 0.26f, 1f, 0.78f, 0f, 0f, -16f, 0f));
            _starved = TopLeft(Ugui.Place(Ugui.Text("Alert", "", 14, Coral), 0f, 0.02f, 1f, 0.24f, 0f, 0f, -16f, 0f));
            _tower.AddChild(_headline);
            _tower.AddChild(_demand);
            _tower.AddChild(_starved);

            // The contract under it (docs/contracts-design.md §5), shown while one is up. Plain
            // ink: a contract is never an alarm.
            _contract = Ugui.Place(Ugui.Rect("ContractLine", Plate), 1f, 1f, 1f, 1f, -12f, -164f, 320f, 26f, 1f, 1f);
            _root.AddChild(_contract);
            _contractText = Ugui.Place(Ugui.Text("ContractText", "", 13, ManagementScreen.ItemNameInk), 0f, 0f, 1f, 1f, 0f, 0f, -16f, -4f);
            _contractText.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            _contract.AddChild(_contractText);

            // The golem order's line, under the contract's; in its place when there is none.
            _order = Ugui.Place(Ugui.Rect("OrderLine", Plate), 1f, 1f, 1f, 1f, -12f, -194f, 320f, 26f, 1f, 1f);
            _root.AddChild(_order);
            _orderTop = _order.OffsetTop;
            _orderText = Ugui.Place(Ugui.Text("OrderText", "", 13, ManagementScreen.ItemNameInk), 0f, 0f, 1f, 1f, 0f, 0f, -16f, -4f);
            _orderText.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            _order.AddChild(_orderText);

            // The region's name while the player stands in the Docks (docs/region-design.md §5),
            // top centre under the alerts strip, clear of the right-hand panels.
            _region = Ugui.Place(Ugui.Rect("RegionPlate", Plate), 0.5f, 1f, 0.5f, 1f, 0f, -80f, 380f, 28f, 0.5f, 1f);
            _root.AddChild(_region);
            _regionText = Ugui.Place(Ugui.Text("RegionText", "", 15, Amber), 0f, 0f, 1f, 1f, 0f, 0f, 0f, 0f);
            _regionText.HorizontalAlignment = HorizontalAlignment.Center;
            _region.AddChild(_regionText);
            _region.Visible = false;

            BuildControlBar();
        }

        private static Label TopLeft(Label label)
        {
            label.VerticalAlignment = VerticalAlignment.Top;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.ClipText = false;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            return label;
        }

        private void BuildControlBar()
        {
            ColorRect bar = Ugui.Place(Ugui.Rect("SimControlBar", new Color(0.16f, 0.11f, 0.07f, 0.96f)),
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
            _state = BarLabel("StateLabel", 130f);
            row.AddChild(_tick);
            row.AddChild(_state);
            _playPause = BarButton("PlayPause", 96f, "PAUSE");
            _playPause.Pressed += TogglePlayPause;
            row.AddChild(_playPause);
            for (int i = 0; i < _speeds.Length; i++)
            {
                Button speed = BarButton("Speed" + i, 48f, ClockReadout.FormatSpeed(ClockReadout.SpeedPresets[i]));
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
            Label label = Ugui.Text(name, "", (int)(20 * BarScale), new Color(0.93f, 0.86f, 0.72f), align: 2);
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
            var face = new StyleBoxFlat { BgColor = Colors.White };
            foreach (string state in new[] { "normal", "hover", "pressed", "focus" })
            {
                button.AddThemeStyleboxOverride(state, face);
            }
            button.SelfModulate = new Color(0.38f, 0.28f, 0.19f);
            button.AddChild(Ugui.Fill(Ugui.Text("Label", text, (int)(18 * BarScale), new Color(0.97f, 0.92f, 0.82f), align: 2, bold: true)));
            return button;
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
            _state.AddThemeColorOverride("font_color", paused ? new Color(1f, 0.78f, 0.35f) : new Color(0.82f, 0.86f, 0.78f));
            _playPause.GetNode<Label>("Label").Text = paused ? "PLAY" : "PAUSE";
            _clockGear.SelfModulate = paused ? ClockGearPaused : Colors.White;
            int active = ClockReadout.IndexOfSpeed(clock.Speed);
            for (int i = 0; i < _speeds.Length; i++)
            {
                _speeds[i].SelfModulate = i == active ? new Color(0.95f, 0.62f, 0.20f) : new Color(0.38f, 0.28f, 0.19f);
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
            _gauge.AddThemeColorOverride("font_color", reading.IsLow ? Coral : reading.HasCountdown ? Amber : Dim);

            string contract = GolemFactory.Contracts.ContractText.HudLine(_world.Sandbox.Contracts);
            _contractText.Text = contract;
            _contract.Visible = contract.Length > 0;

            string order = GolemFactory.Contracts.GolemOrderText.HudLine(_world.Sandbox.GolemOrders);
            _orderText.Text = order;
            _order.Visible = order.Length > 0;
            float shift = _contract.Visible ? 0f : -30f;
            float height = _order.OffsetBottom - _order.OffsetTop;
            _order.OffsetTop = _orderTop + shift;
            _order.OffsetBottom = _order.OffsetTop + height;

            string region = GolemFactory.World.Docks.RegionName(_world.Sandbox.Interactor.PlayerCell, _world.Sandbox.Bounds.DocksNorth);
            _regionText.Text = region;
            _region.Visible = region.Length > 0;

            if (_world.Sandbox.Creative)
            {
                // A Creative world has no tower to build toward (docs/menus-design.md §9): the
                // panel says what kind of world this is instead.
                _headline.Text = CreativeHeadline;
                _demand.Text = CreativeNote;
                _starved.Text = "";
                return;
            }
            ClockTowerReading tower = _world.Sandbox.ClockTower.Site.BuildReading();
            // Once the tower stands, the panel follows the civic work under way, as it followed the
            // tower's stage (docs/endless-design.md §3).
            Civic.CivicWorks civic = _world.Sandbox.Civic;
            if (tower.IsComplete && civic != null && civic.IsOpen)
            {
                ClockTowerReading work = civic.Site.BuildReading();
                _headline.Text = Civic.CivicText.Headline(civic, work);
                _headline.AddThemeColorOverride("font_color", Amber);
                _demand.Text = ClockTowerReadout.FormatDemandTable(work);
                _starved.Text = Civic.CivicText.Starved(civic, work);
                return;
            }
            _headline.Text = ClockTowerReadout.FormatHeadline(tower);
            _headline.AddThemeColorOverride("font_color", tower.IsComplete ? Win : tower.HasActiveStage ? Amber : Dim);
            _demand.Text = tower.IsComplete
                ? GolemFactory.Contracts.ContractText.EndlessInvitation
                : ClockTowerReadout.FormatDemandTable(tower);
            _starved.Text = ClockTowerReadout.FormatStarvedAlert(tower);
        }
    }
}
