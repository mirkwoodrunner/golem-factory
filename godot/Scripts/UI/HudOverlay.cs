using System.Collections.Generic;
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
    /// line of text is a Core readout's; this node only places it, in <see cref="HudStyle"/>'s
    /// plates and fonts.
    /// </summary>
    public partial class HudOverlay : CanvasLayer
    {
        private static readonly Color TitleInk = Ugui.ToGodot(HudColours.Title);
        private static readonly Color TextInk = Ugui.ToGodot(HudColours.Text);
        private static readonly Color QuietInk = Ugui.ToGodot(HudColours.Quiet);
        private static readonly Color AlarmInk = Ugui.ToGodot(HudColours.Alarm);
        private static readonly Color DoneInk = Ugui.ToGodot(HudColours.Done);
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
        private Label _headline;
        private Label _sentence;
        private Label _demand;
        private Label _starved;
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

        private float AlertsWidthFor(string sentence) =>
            Mathf.Ceil(_alerts.GetThemeFont("font").GetStringSize(sentence, HorizontalAlignment.Left, -1f, HudStyle.SentenceSize).X)
            + 2f * HudStyle.Inset;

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
        private Control _region;
        private Label _regionText;

        /// <summary>The top-right column's plates, top to bottom, shown or not; for scenarios.</summary>
        public Control[] Column => new[] { _tower, _contract, _order };

        /// <summary>Every plate of the HUD, shown or not: a scenario checks none is over another.</summary>
        public IEnumerable<Control> Pieces =>
            new[] { _gauge.GetParent<Control>(), ControlBar, AlertsStrip, _region, _banner, _tower, _contract, _order };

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

        /// <summary>The tower panel's headline as drawn, a title or a sentence, for scenarios.</summary>
        public string TowerHeadline => _headline == null ? "" : _headline.Visible ? _headline.Text : _sentence.Text;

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

            // Clock Tower panel.
            _tower = Ugui.Place(HudStyle.Plate("ClockTowerPanel"), 1f, 1f, 1f, 1f, -12f, -10f, 320f, 148f, 1f, 1f);
            _root.AddChild(_tower);
            // One under another, each as tall as its lines: at fixed heights, the finished tower's
            // two-line headline ran into the sentence under it.
            var rows = Ugui.Fill(new VBoxContainer { Name = "Rows", MouseFilter = Control.MouseFilterEnum.Ignore });
            rows.OffsetLeft = HudStyle.Inset;
            rows.OffsetRight = -HudStyle.Inset;
            rows.OffsetTop = 8f;
            rows.OffsetBottom = -8f;
            rows.AddThemeConstantOverride("separation", 4);
            _tower.AddChild(rows);
            _headline = HudStyle.Title("Headline", "", TitleInk);
            _sentence = Wrapped(Ugui.Text("Sentence", "", HudStyle.SentenceSize, TextInk));
            _demand = Wrapped(Ugui.Text("DemandTable", "", HudStyle.SentenceSize, TextInk));
            _starved = Wrapped(Ugui.Text("Alert", "", HudStyle.SentenceSize, AlarmInk));
            rows.AddChild(_headline);
            rows.AddChild(_sentence);
            rows.AddChild(_demand);
            rows.AddChild(_starved);

            // The contract under it (docs/contracts-design.md §5), shown while one is up. Plain
            // ink: a contract is never an alarm.
            _contract = Ugui.Place(HudStyle.SlimPlate("ContractLine"), 1f, 1f, 1f, 1f, -12f, -164f, 320f, LineHeight, 1f, 1f);
            _root.AddChild(_contract);
            _contractText = OnSlimPlate(_contract, Wrapped(Ugui.Text("ContractText", "", HudStyle.SentenceSize, TextInk)));

            // The golem order's line, under the contract's; in its place when there is none.
            _order = Ugui.Place(HudStyle.SlimPlate("OrderLine"), 1f, 1f, 1f, 1f, -12f, -194f, 320f, LineHeight, 1f, 1f);
            _root.AddChild(_order);
            _orderText = OnSlimPlate(_order, Wrapped(Ugui.Text("OrderText", "", HudStyle.SentenceSize, TextInk)));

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

        private static Label Wrapped(Label label)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.ClipText = false;
            label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            return label;
        }

        // A line's plate in the column, and the gaps under the tower's panel and between lines.
        private const float LineHeight = 26f;
        private const float ColumnGap = 6f;
        private const float LineGap = 4f;

        /// <summary>
        /// Shows <paramref name="sentence"/> on one of the column's lines, <paramref name="top"/>
        /// down, and grows its plate a row if it needs one: "Lamplighters' Guild has work at the
        /// City Office" used to end in an ellipsis. Returns where the next plate starts.
        /// </summary>
        private static float ShowLine(Control plate, Label label, string sentence, float top)
        {
            plate.Visible = sentence.Length > 0;
            if (!plate.Visible)
            {
                return top;
            }
            if (label.Text != sentence)
            {
                label.Text = sentence;
            }
            int more = Mathf.Max(0, label.GetLineCount() - 1);
            plate.OffsetTop = top;
            plate.OffsetBottom = top + LineHeight + more * (label.GetLineHeight() + label.GetThemeConstant("line_spacing"));
            return plate.OffsetBottom + LineGap;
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

        private static readonly StringName FontColor = "font_color";

        private static void SetInk(Label label, Color ink)
        {
            // An override lays the label out again even when it's the colour it has.
            if (label.GetThemeColor(FontColor) != ink)
            {
                label.AddThemeColorOverride(FontColor, ink);
            }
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
            SetInk(_state, paused ? PausedInk : QuietInk);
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
            SetInk(_gauge, reading.IsLow ? AlarmInk : reading.HasCountdown ? TitleInk : QuietInk);

            float next = ShowLine(_contract, _contractText,
                GolemFactory.Contracts.ContractText.HudLine(_world.Sandbox.Contracts), _tower.OffsetBottom + ColumnGap);
            ShowLine(_order, _orderText, GolemFactory.Contracts.GolemOrderText.HudLine(_world.Sandbox.GolemOrders), next);

            string region = GolemFactory.World.Docks.RegionName(_world.Sandbox.Interactor.PlayerCell, _world.Sandbox.Bounds.DocksNorth);
            _regionText.Text = region;
            _region.Visible = region.Length > 0;

            if (_world.Sandbox.Creative)
            {
                // A Creative world has no tower to build toward (docs/menus-design.md §9): the
                // panel says what kind of world this is instead.
                ShowTower(CreativeHeadline, "", CreativeNote, "");
                return;
            }
            ClockTowerReading tower = _world.Sandbox.ClockTower.Site.BuildReading();
            // Once the tower stands, the panel follows the civic work under way, as it followed the
            // tower's stage (docs/endless-design.md §3).
            Civic.CivicWorks civic = _world.Sandbox.Civic;
            if (tower.IsComplete && civic != null && civic.IsOpen)
            {
                ClockTowerReading work = civic.Site.BuildReading();
                ShowTower(Civic.CivicText.Headline(civic, work), "", ClockTowerReadout.FormatDemandTable(work), Civic.CivicText.Starved(civic, work));
                return;
            }
            string headline = ClockTowerReadout.FormatHeadline(tower);
            SetInk(_sentence, tower.IsComplete ? DoneInk : TextInk);
            ShowTower(
                tower.HasActiveStage ? headline : "",
                tower.HasActiveStage ? "" : headline,
                tower.IsComplete ? GolemFactory.Contracts.ContractText.EndlessInvitation : ClockTowerReadout.FormatDemandTable(tower),
                ClockTowerReadout.FormatStarvedAlert(tower));
        }

        /// <summary>
        /// The tower's panel, top to bottom: what is being built, as a title, or a sentence when
        /// nothing is; what it needs; and the alarm. A row with nothing to say takes no room.
        /// </summary>
        private void ShowTower(string title, string sentence, string needs, string alarm)
        {
            ShowRow(_headline, title);
            ShowRow(_sentence, sentence);
            ShowRow(_demand, needs);
            ShowRow(_starved, alarm);
        }

        private static void ShowRow(Label row, string text)
        {
            row.Visible = text.Length > 0;
            if (row.Text != text)
            {
                row.Text = text;
            }
        }
    }
}
