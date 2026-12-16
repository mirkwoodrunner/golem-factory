using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The Sandbox's world HUD, as WorkbenchCanvas.prefab and SimulationControlBar laid it out
    /// (G8), replacing the spike's debug readout:
    /// <list type="bullet">
    ///   <item>top-left, the steam dial (<see cref="HudSteamDial"/>), from the first boiler;</item>
    ///   <item>top-centre, the clock (<see cref="HudClock"/>): the time, pause and the speeds;</item>
    ///   <item>under it, the alerts strip (<see cref="HudAlerts"/>): the worst stall, or a quiet line;</item>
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
        private WorldNode _world;
        private Control _root;
        private float _untilRefresh;

        /// <summary>The steam dial, top left.</summary>
        public HudSteamDial Steam { get; private set; }

        /// <summary>The clock, top centre.</summary>
        public HudClock Clock { get; private set; }

        /// <summary>The alerts strip, under the clock.</summary>
        public HudAlerts Alerts { get; private set; }

        public string AlertsText => Alerts.Text;

        /// <summary>The alert strip: a click on it looks at the next stopped golem.</summary>
        public Control AlertsStrip => Alerts.Plate;

        private Control _banner;
        private Label _bannerText;

        /// <summary>The tower's stage banner's text while it shows; empty otherwise.</summary>
        public string BannerText => _banner.Visible ? _bannerText.Text : "";

        /// <summary>The line under the last stage's banner, while it shows; empty otherwise.</summary>
        public string BannerNext => _banner.Visible && _bannerSub.Visible ? _bannerSub.Text : "";

        private Label _bannerSub;
        public Button PlayPauseButton => Clock.PlayPause;
        public Button SpeedButton(int i) => Clock.Speed(i);

        /// <summary>The clock's plate, which holds every one of its buttons; for a scenario.</summary>
        public Control ControlBar => Clock.Bar;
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
            new[] { Steam.Body, Clock.Body, Clock.Hint, AlertsStrip, _region, _banner }.Concat(City.Plates);

        /// <summary>The HUD's region plate as drawn, empty outside the Docks; for scenarios.</summary>
        public string RegionLine => _region != null && _region.Visible ? _regionText.Text : "";

        public override void _Ready()
        {
            Layer = 2;
            _world = WorldNode.Find(this);
            _root = Ugui.Fill(new Control { Name = "Hud", MouseFilter = Control.MouseFilterEnum.Ignore });
            AddChild(_root);

            Steam = new HudSteamDial(_root);
            Clock = new HudClock(_root, _world.Clock);
            Alerts = new HudAlerts(_root, () => _world.Sandbox.FocusNextAlert());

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

            City = new HudColumn(_root);

            // The region's name while the player stands in the Docks (docs/region-design.md §5),
            // top centre under the alerts strip, clear of the right-hand panels.
            _region = HudStyle.SlimPlate("RegionPlate");
            PlaceRegion(HudAlerts.Bottom + 4f);
            _root.AddChild(_region);
            _regionText = OnSlimPlate(_region, HudStyle.Title("RegionText", "", TitleInk, align: 2));
            _region.Visible = false;
        }

        private float _regionTop;

        private void PlaceRegion(float top)
        {
            if (top != _regionTop)
            {
                _regionTop = top;
                Ugui.Place(_region, 0.5f, 1f, 0.5f, 1f, 0f, -top, 380f, 28f, 0.5f, 1f);
            }
        }

        private static Label OnSlimPlate(Control plate, Label label)
        {
            Ugui.Fill(label);
            label.OffsetLeft = HudStyle.Inset;
            label.OffsetRight = -HudStyle.Inset;
            plate.AddChild(label);
            return label;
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
                Clock.Toggle();
                GetViewport().SetInputAsHandled();
            }
            else if (e.IsActionPressed(PadBindings.AlertNext))
            {
                _world.Sandbox.FocusNextAlert();
                GetViewport().SetInputAsHandled();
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

            Alerts.Show(_world.Sandbox.Alerts);
            // Asked of the viewport, as the build bar does: a headless run never sends enter and exit.
            // The tick's plate and the region's share the place under the strip, one under the other.
            float under = (AlertsStrip.Visible ? HudAlerts.Bottom : HudClock.Bottom) + 4f;
            Clock.Show(GetViewport().GuiGetHoveredControl(), under);
            PlaceRegion(Clock.Hint.Visible ? under + Clock.Hint.Size.Y + 4f : under);
            Steam.Show(_world.Sandbox, (float)delta);
            Player.CameraDirector camera = _world.Sandbox.Camera;
            _banner.Visible = camera.TowerPhase != Player.TowerEventPhase.None && camera.TowerRevealed;
            if (_banner.Visible)
            {
                _bannerText.Text = Player.TowerBanner.Text(camera.TowerStageNumber, camera.TowerStageName);
                bool last = camera.TowerStageNumber >= _world.Sandbox.ClockTower.Site.StageCount;
                _bannerSub.Visible = last;
                _bannerText.OffsetBottom = last ? -24f : 0f;
            }

            // The column and the region's name refresh on Unity's 0.25 s interval rather than every frame.
            _untilRefresh -= (float)delta;
            if (_untilRefresh > 0f)
            {
                return;
            }
            _untilRefresh = 0.25f;

            City.Show(_world.Sandbox);

            string region = GolemFactory.World.Docks.RegionName(_world.Sandbox.Interactor.PlayerCell, _world.Sandbox.Bounds.DocksNorth);
            _regionText.Text = region;
            _region.Visible = region.Length > 0;
        }
    }
}
