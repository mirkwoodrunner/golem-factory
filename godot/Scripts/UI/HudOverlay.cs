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
    ///   contract and the golem order;</item>
    ///   <item>bottom-left, the pack glance (<see cref="HudPack"/>), once there's anything in it;</item>
    ///   <item>under the strip, the Docks' street sign, while the player is there.</item>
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

        /// <summary>The finale's way to skip it.</summary>
        public HudFinale Finale { get; private set; }
        public Button PlayPauseButton => Clock.PlayPause;
        public Button SpeedButton(int i) => Clock.Speed(i);

        /// <summary>The clock's plate, which holds every one of its buttons; for a scenario.</summary>
        public Control ControlBar => Clock.Bar;
        public bool Showing => _root.Visible;

        /// <summary>The pack glance, bottom left.</summary>
        public HudPack Pack { get; private set; }

        private const float SignInset = 22f;
        private const float SignHeight = HudStyle.SignChains + 28f;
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
            new[] { Steam.Body, Clock.Body, Clock.Hint, AlertsStrip, _region, _banner, Pack.Plate, Pack.Hint }.Concat(City.Plates);

        /// <summary>The Docks' street sign as drawn, empty outside the Docks; for scenarios.</summary>
        public string RegionLine => _region != null && _region.Visible ? _regionText.Text : "";

        public override void _Ready()
        {
            Layer = 2;
            _world = WorldNode.Find(this);
            _root = Ugui.Fill(new Control { Name = "Hud", MouseFilter = Control.MouseFilterEnum.Ignore });
            AddChild(_root);

            Steam = new HudSteamDial(_root);
            Clock = new HudClock(_root, _world.Clock, _world.Sandbox.Sky);
            Alerts = new HudAlerts(_root, () => _world.Sandbox.FocusNextAlert());

            // The Clock Tower's stage banner, while its event plays (§3).
            _banner = HudStyle.Plate("TowerBanner");
            PlaceBanner(StageBannerUp);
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
            // Not on the HUD's own root, which hides while the finale has the screen.
            Control over = Ugui.Fill(new Control { Name = "Over", MouseFilter = Control.MouseFilterEnum.Ignore });
            AddChild(over);
            over.AddChild(_banner);
            Finale = new HudFinale(over);

            City = new HudColumn(_root);
            Pack = new HudPack(_root, () => _world.Sandbox.Interactor.OpenPack());

            // The street sign while the player stands in the Docks (docs/region-design.md §5),
            // top centre under the alerts strip, clear of the right-hand panels.
            _region = HudStyle.Sign("RegionSign");
            _root.AddChild(_region);
            _regionText = Ugui.Fill(HudStyle.Title("RegionText", "", TitleInk, align: 2));
            _regionText.OffsetTop = HudStyle.SignChains;
            _region.AddChild(_regionText);
            _region.Visible = false;
        }

        private float _regionTop;
        private float _regionWidth;

        /// <summary>Hangs the street sign from <paramref name="top"/>, as wide as the name on it.</summary>
        private void PlaceRegion(float top, float width)
        {
            if (top != _regionTop || width != _regionWidth)
            {
                _regionTop = top;
                _regionWidth = width;
                Ugui.Place(_region, 0.5f, 1f, 0.5f, 1f, 0f, -top, width, SignHeight, 0.5f, 1f);
            }
        }

        // How far over the screen's middle: the finished tower stands taller than the stages before it, and the finale
        // has no clock or alert strip to keep clear of.
        private const float StageBannerUp = 200f, FinaleBannerUp = 285f;
        private float _bannerUp;

        private void PlaceBanner(float up)
        {
            if (up != _bannerUp)
            {
                _bannerUp = up;
                Ugui.Place(_banner, 0.5f, 0.5f, 0.5f, 0.5f, 0f, up, 520f, 64f, 0.5f, 0.5f);
            }
        }

        // A stage's banner while its event plays, and the finale's two: the last stage's, and the end's.
        private void ShowBanner(bool screen)
        {
            Player.CameraDirector camera = _world.Sandbox.Camera;
            ClockTower.Finale finale = _world.Sandbox.Finale;
            string text = null;
            bool end = false;
            if (finale?.Playing == true)
            {
                finale.SkipHeld = Input.IsActionPressed(BuildCursorNode.CancelAction);
                end = finale.ShowsEnd;
                text = end ? Menus.TitleMenu.Subtitle : finale.ShowsStage ? finale.StageBanner : null;
            }
            else if (!screen && camera.TowerPhase != Player.TowerEventPhase.None && camera.TowerRevealed)
            {
                text = Player.TowerBanner.Text(camera.TowerStageNumber, camera.TowerStageName);
            }
            if (finale != null)
            {
                Finale.Show(finale);
            }
            _banner.Visible = text != null;
            PlaceBanner(finale?.Playing == true ? FinaleBannerUp : StageBannerUp);
            if (text != null)
            {
                _bannerText.Text = text;
                _bannerSub.Visible = end;
                _bannerText.OffsetBottom = end ? -24f : 0f;
            }
        }

        /// <summary>While the finale plays, every key and button stops here: the one that skips it is read by polling.</summary>
        public override void _Input(InputEvent e)
        {
            if (_world?.Sandbox?.Finale?.Playing == true && e is InputEventKey or InputEventMouseButton or InputEventJoypadButton or InputEventJoypadMotion)
            {
                InputDevices.Observe(e); // what watches for it doesn't get it after this
                GetViewport().SetInputAsHandled();
            }
        }

        /// <summary>
        /// Pause (Space or the pad's Back) does the clock's pause button; the pad's d-pad right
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
            bool screen = ModalScreens.AnyOpen(GetTree());
            ShowBanner(screen);
            _root.Visible = !screen;
            if (!_root.Visible)
            {
                return;
            }

            Alerts.Show(_world.Sandbox.Alerts);
            // Asked of the viewport, as the build bar does: a headless run never sends enter and exit.
            // The tick's plate and the Docks' sign share the place under the strip, one under the other.
            float under = (AlertsStrip.Visible ? HudAlerts.Bottom : HudClock.Bottom) + 4f;
            Control pointedAt = GetViewport().GuiGetHoveredControl();
            Clock.Show(pointedAt, under);
            Pack.Show(_world.Sandbox, pointedAt, (float)delta);
            PlaceRegion(Clock.Hint.Visible ? under + Clock.Hint.Size.Y + 4f : under, _regionWidth);
            Steam.Show(_world.Sandbox, (float)delta);
            // The column and the region's name refresh on Unity's 0.25 s interval rather than every frame.
            _untilRefresh -= (float)delta;
            if (_untilRefresh > 0f)
            {
                return;
            }
            _untilRefresh = 0.25f;

            City.Show(_world.Sandbox);

            string region = GolemFactory.World.Docks.RegionName(_world.Sandbox.Interactor.PlayerCell, _world.Sandbox.Bounds.DocksNorth);
            _region.Visible = region.Length > 0;
            if (region != _regionText.Text)
            {
                _regionText.Text = region;
                PlaceRegion(_regionTop, Mathf.Ceil((HudStyle.WidthOf(_regionText, region) + 2f * SignInset) / 2f) * 2f);
            }
        }
    }
}
