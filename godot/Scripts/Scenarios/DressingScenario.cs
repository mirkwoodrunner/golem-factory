using System.Collections.Generic;
using System.Linq;
using Godot;

using GolemFactory.Civic;
using GolemFactory.Contracts;
using GolemFactory.Menus;
using GolemFactory.Player;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// Dressing the city (docs/city-dressing-design.md), with real keys, clicks and joypad events:
    /// <list type="number">
    ///   <item>The tower stands and six vouchers are in hand: E at the City Office opens the notice,
    ///   and a click on "Dress the city" opens the panel, the camera on the centrepiece's plot.</item>
    ///   <item>Clicks put a lamp on the street and the fountain in the square, then swap the fountain
    ///   for the statue for nothing. A banner, at two, takes the rest; with none left a click is
    ///   refused and nothing changes. The keys step the plots and Enter swaps a piece.</item>
    ///   <item>Escape gives the camera back and clears the marks. A depot built on the lamp's plot
    ///   hides it; the wrecking bar brings it back.</item>
    ///   <item>Saved and loaded, the city is as it was, with no second landing.</item>
    ///   <item>A Creative world: E at the office opens the panel itself, and by pad a bench goes up
    ///   for nothing.</item>
    /// </list>
    /// Writes only <c>user://scenario-saves</c> and <c>user://scenario-settings.cfg</c>.
    /// </summary>
    public sealed class DressingScenario : StepScenario
    {
        private WorldNode World => WorldNode.Find(Runner);
        private SandboxWorld Sandbox => World.Sandbox;
        private CityDressing City => Sandbox.Dressing;
        private PlayerInteractor Hands => Sandbox.Interactor;
        private ContractScreen Notice => ContractScreen.Find(Runner);
        private DressingScreen Screen => DressingScreen.Find(Runner);
        private CityDressingView View => CityDressingView.Find(Runner);
        private FxLayer Fx => FxLayer.Find(Runner);

        private DressingSite Plot(string name) => City.Sites.First(s => s.Plot.name == name);
        private DressingSite Centre => Plot("Square_Centre");
        private DressingSite Lamp => Plot("Street_LampWest1");
        private DressingSite Banner => Plot("Square_BannerWest");
        private DressingSite Bench => Plot("Street_BenchWest1");

        private int _glints;
        private JoyButton? _held;

        protected override void Plan()
        {
            GameSettingsStore.ResetForScenario(Tree.Root);
            Do("no saves", () => { ScenarioSaves.Clear(); return null; });
            Wait(0.5);
            PlanOpen();
            PlanDress();
            PlanKeys();
            PlanStepAside();
            PlanSave();
            PlanFrames();
            PlanCreative();
        }

        protected override void Cleanup()
        {
            if (_held is JoyButton held)
            {
                Pad(held, false);
            }
            ScenarioSaves.Clear();
        }

        private static string Check(bool ok, string otherwise) => ok ? null : otherwise;

        private void AtTheOffice() =>
            Hands.Teleport(new CoreVector3(TownSquare.OfficeCell.x, TownSquare.OfficeCell.y - 1, 0f));

        // --- 1. From the notice to the panel -----------------------------------------------------

        private void PlanOpen()
        {
            Do("the tower stands, the authored contracts are done, and six vouchers are in hand", () =>
            {
                Sandbox.Tutorial?.Dismiss();
                foreach (string good in Economy.ItemTiers.CanonicalOrder)
                {
                    Sandbox.TechTree.Ledger.RecordItem(good);
                }
                Sandbox.Contracts.Restore(new Save.ContractsEntry { done = Sandbox.Contracts.Sequence.Select(c => c.name).ToList() });
                Sandbox.Vouchers.Give(6);
                if (City.IsOffered)
                {
                    return "plots are offered before the tower";
                }
                Sandbox.ClockTower.Site.RestoreProgress(Sandbox.ClockTower.Site.StageCount, 0L, true);
                AtTheOffice();
                return Check(City.IsOffered, "not offered after it");
            });
            Until("the office is open", 3, () => Check(Sandbox.Contracts.IsOpen, "still roped off"));
            Wait(1.0);
            Do("the square before", () => { ScenarioCapture.Shot(Runner.GetViewport(), "dressing-bare"); return null; });
            Do("E opens the notice", () => { Tap(Key.E); return null; });
            Wait(0.2);
            Do("the notice has the city's row, and its reward lines name the plots in full", () =>
            {
                Button row = Notice.Button(ContractAction.DressCity);
                if (!Notice.IsOpen || row == null)
                {
                    return $"notice open {Notice.IsOpen}, row {row != null}";
                }
                if (!Notice.Reward.EndsWith("or a plot in the city"))
                {
                    return "reward '" + Notice.Reward + "'";
                }
                foreach (string label in new[] { "Reward", "OrderReward" })
                {
                    var line = (Label)Notice.Panel.FindChild(label, true, false);
                    if (line.Text.Length > 0 && line.GetVisibleLineCount() < line.GetLineCount())
                    {
                        return $"{label} is cut off: {line.GetVisibleLineCount()} of {line.GetLineCount()} lines show";
                    }
                }
                ScenarioCapture.Shot(Runner.GetViewport(), "dressing-notice");
                Click(row);
                return null;
            });
            Wait(0.2);
            Do("the panel is open, the notice closed, every plot marked", () =>
            {
                if (!Screen.IsOpen || Notice.IsOpen || Screen.Selected != Centre)
                {
                    return $"panel {Screen.IsOpen}, notice {Notice.IsOpen}, on {Screen.Selected?.Plot.name}";
                }
                if (View.MarksShown != City.Sites.Count || Screen.CountLine != "0 of 19 plots dressed · 6 vouchers to spend")
                {
                    return $"{View.MarksShown} marks, '{Screen.CountLine}'";
                }
                return Check(Sandbox.Camera.Focus == CameraFocus.Place, "the camera is on " + Sandbox.Camera.Focus);
            });
        }

        // Where a plot is on the screen, in canvas pixels.
        private Vector2 OnScreen(DressingSite site) =>
            Runner.GetViewport().GetCanvasTransform() * GridConversions.CellToWorld(site.Cell);

        private string InTheClear(DressingSite site)
        {
            Vector2 at = OnScreen(site);
            Rect2 view = Runner.GetViewport().GetVisibleRect();
            return Check(view.Grow(-40f).HasPoint(at) && !Screen.PanelControl.GetGlobalRect().HasPoint(at), $"{site.Plot.plotName} is at {at}, off the view or under the panel");
        }

        // --- 2. Buying, swapping, refused ----------------------------------------------------------

        private void PlanDress()
        {
            ClickRow("the near west lamp's row", () => Lamp);
            Until("the camera brings it into the clear", 4, () => Screen.Selected != Lamp ? "selected " + Screen.Selected?.Plot.name : InTheClear(Lamp));
            Do("click its gas lamp", () => { _glints = Fx.Started.GetValueOrDefault(FxKind.Glint); Click(Screen.PieceButton(0)); return null; });
            Do("it stands, for one voucher, with a glint", () =>
            {
                if (Lamp.Piece?.name != "GasLamp" || Sandbox.Vouchers.Count != 5 || View.PieceArt(Lamp) != "dressing_lamp_gas_out")
                {
                    return $"{Lamp.Piece?.name}, {Sandbox.Vouchers.Count} vouchers, drawn {View.PieceArt(Lamp)}: {Screen.Status}";
                }
                return View.IsLampLit(Lamp) ? "it's lit in the morning" : Check(Fx.Started.GetValueOrDefault(FxKind.Glint) == _glints + 1, "no glint");
            });
            ClickRow("the centrepiece's row", () => Centre);
            Until("the camera is on the square", 4, () => Screen.Selected != Centre ? "selected " + Screen.Selected?.Plot.name : InTheClear(Centre));
            Do("click the fountain", () => { Click(Screen.PieceButton(0)); return null; });
            Wait(0.6);
            Do("three vouchers; the statue is now free", () =>
            {
                if (Centre.Piece?.name != "Fountain" || Sandbox.Vouchers.Count != 2 || Screen.PieceLine(0) != "Here now" || Screen.PieceLine(1) != "Swap for free")
                {
                    return $"{Centre.Piece?.name}, {Sandbox.Vouchers.Count} vouchers, '{Screen.PieceLine(0)}' '{Screen.PieceLine(1)}'";
                }
                ScenarioCapture.Shot(Runner.GetViewport(), "dressing-panel");
                Click(Screen.PieceButton(1));
                return null;
            });
            Do("swapped for nothing", () =>
                Check(Centre.Piece?.name == "GolemStatue" && Sandbox.Vouchers.Count == 2, $"{Centre.Piece?.name}, {Sandbox.Vouchers.Count} vouchers"));
            // The ground is a way in too: the west banner's plot is in view beside the panel.
            Until("the west banner's plot is in the clear", 4, () => InTheClear(Banner));
            Do("click its chalk on the ground", () => { Click(OnScreen(Banner)); return null; });
            Do("click its cog banner, for the last two", () =>
            {
                if (Screen.Selected != Banner)
                {
                    return "selected " + Screen.Selected?.Plot.name;
                }
                Click(Screen.PieceButton(0));
                return null;
            });
            Do("no vouchers left", () =>
                Check(Banner.Piece != null && Sandbox.Vouchers.Count == 0, $"{Banner.Piece?.name}, {Sandbox.Vouchers.Count} vouchers"));
            ClickRow("the west corner lamp's row", () => Plot("Square_LampWest"));
            Do("a lamp it can't pay for says so; click it anyway", () =>
            {
                if (Screen.PieceLine(0) != "1 voucher, and you have none")
                {
                    return "'" + Screen.PieceLine(0) + "'";
                }
                Click(Screen.PieceButton(0));
                return null;
            });
            Do("refused, and nothing changed", () =>
            {
                string id = Screen.DrawnText.Select(PlayerText.RawIdIn).FirstOrDefault(t => t != null);
                if (id != null)
                {
                    return "an id in the panel: " + id;
                }
                Log("the notice's row opened the panel; a lamp, a fountain swapped free for a statue and a banner took six vouchers, and a seventh was refused");
                return Check(City.DressedCount == 3 && Screen.Status.StartsWith("Not enough vouchers"), $"{City.DressedCount} dressed, '{Screen.Status}'");
            });
        }

        // Scrolled to first: a row scrolled away has no pixels to click, and moves a frame later.
        private void ClickRow(string name, System.Func<DressingSite> site)
        {
            Do("scroll to " + name, () =>
            {
                Button row = Screen.PlotButton(site());
                (row.GetParent().GetParent() as ScrollContainer).EnsureControlVisible(row);
                return null;
            });
            Do("click " + name, () => { Click(Screen.PlotButton(site())); return null; });
        }

        // --- 3. The keyboard, and back to the game ---------------------------------------------------

        private void PlanKeys()
        {
            Do("Up", () => { Tap(Key.Up); return null; });
            Do("Enter swaps the piece of the plot above", () =>
            {
                if (Screen.Selected != Plot("Square_BannerEast"))
                {
                    return "Up went to " + Screen.Selected?.Plot.name;
                }
                Tap(Key.Up);
                return null;
            });
            Do("Enter on the west banner", () => { Tap(Key.Enter); return null; });
            Do("the clock banner; then Escape", () =>
            {
                if (Banner.Piece?.name != "ClockBanner")
                {
                    return $"{Screen.Selected?.Plot.name}: {Banner.Piece?.name}";
                }
                Tap(Key.Escape);
                return null;
            });
            Do("the panel is gone, with its marks, and the camera is the player's", () =>
                Check(!Screen.IsOpen && View.MarksShown == 0 && Sandbox.Camera.Focus == CameraFocus.Player,
                    $"open {Screen.IsOpen}, {View.MarksShown} marks, camera {Sandbox.Camera.Focus}"));
        }

        // --- 4. Never in the factory's way ------------------------------------------------------------

        private void PlanStepAside()
        {
            Do("beside the lamp, with Scrap for a depot", () =>
            {
                Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, Economy.ItemType.Scrap, 100);
                Hands.Teleport(new CoreVector3(Lamp.Cell.x + 2, Lamp.Cell.y, 0f));
                return null;
            });
            Wait(1.5);
            Do("1 for a depot", () => { ScenarioCapture.Shot(Runner.GetViewport(), "dressing-street"); Tap(Key.Key1); return null; });
            Do("click the lamp's cell", () => { Click(OnScreen(Lamp)); return null; });
            Until("the depot stands and the lamp steps aside", 1, () =>
                Check(Sandbox.Grid.IsOccupied(Lamp.Cell) && !View.Piece(Lamp).Visible,
                    $"built {Sandbox.Grid.IsOccupied(Lamp.Cell)}, lamp shown {View.Piece(Lamp).Visible}: {Sandbox.Build.LastStatusMessage}"));
            Do("X for the wrecking bar", () => { Tap(Key.X); return null; });
            Do("click the depot", () => { Click(OnScreen(Lamp)); return null; });
            Until("the lamp is back", 1, () =>
                Check(!Sandbox.Grid.IsOccupied(Lamp.Cell) && View.Piece(Lamp).Visible, $"built {Sandbox.Grid.IsOccupied(Lamp.Cell)}, lamp shown {View.Piece(Lamp).Visible}"));
            Do("put the bar down", () =>
            {
                Tap(Key.Escape);
                Log("a depot built on the lamp's plot hid it, and demolishing brought it back");
                return null;
            });
        }

        // --- 5. Saved and loaded ----------------------------------------------------------------------

        private void PlanSave()
        {
            Do("saved, changed, loaded", () =>
            {
                string path = SaveSlots.PathIn(SavePaths.Folder, "slot-1");
                Sandbox.SaveTo(path);
                Sandbox.Vouchers.Give(1);
                City.TryDress(Bench, Bench.Kind.pieces[0]);
                City.TryDress(Centre, Centre.Kind.pieces[2]);
                _glints = Fx.Started.GetValueOrDefault(FxKind.Glint);
                Sandbox.LoadFrom(path);
                return null;
            });
            Do("the city as it was saved", () =>
            {
                if (City.DressedCount != 3 || Centre.Piece?.name != "GolemStatue" || Bench.Piece != null || Sandbox.Vouchers.Count != 0)
                {
                    return $"{City.DressedCount} dressed, {Centre.Piece?.name}, bench {Bench.Piece?.name}, {Sandbox.Vouchers.Count} vouchers";
                }
                if (View.PieceCount != 3 || View.PieceArt(Centre) != "dressing_golem_statue")
                {
                    return $"{View.PieceCount} drawn, the centrepiece as {View.PieceArt(Centre)}";
                }
                Log("a save brought it back as it was");
                return Check(Fx.Started.GetValueOrDefault(FxKind.Glint) == _glints, "the load glinted");
            });
        }

        // --- Every plot dressed, for the eye --------------------------------------------------------

        private void PlanFrames()
        {
            Do("every plot dressed", () =>
            {
                Sandbox.Vouchers.Give(30);
                int i = 0;
                foreach (DressingSite site in City.Sites.Where(s => s.Piece == null))
                {
                    City.TryDress(site, site.Kind.pieces[i++ % site.Kind.pieces.Count]);
                }
                AtTheOffice();
                return Check(City.DressedCount == City.Sites.Count, City.DressedCount + " dressed");
            });
            Wait(2);
            Do("the square by day; on to 9 at night", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "dressing-square-day");
                float hours = (21f - Sandbox.Sky.Hour + 24f) % 24f;
                Sandbox.Clock.Advance(hours * DayCycle.TicksPerHour / Sandbox.Clock.TicksPerSecond / Sandbox.Clock.Speed);
                return null;
            });
            Wait(2);
            Do("the square", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "dressing-square");
                DressingSite dark = City.Sites.FirstOrDefault(s => View.IsLampLit(s) != s.Kind.givesLight);
                return dark != null ? $"{dark.Plot.plotName} is {(dark.Kind.givesLight ? "dark" : "lit")} at {DayCycle.Describe(Sandbox.Sky.Ticks)}"
                    : Check(View.PieceCount == City.Sites.Count, View.PieceCount + " drawn");
            });
            Do("E", () => { Tap(Key.E); return null; });
            Wait(0.2);
            Do("every plot's row in the notice", () =>
            {
                Button row = Notice.Button(ContractAction.DressCity);
                string price = Notice.Rows.First(r => r.row.Action == ContractAction.DressCity).row.Price;
                if (price != "19 of 19 plots")
                {
                    return price;
                }
                Click(row);
                return null;
            });
            Wait(0.2);
            ClickRow("the east lamp's row", () => Plot("Street_LampEast2"));
            Until("the camera is there", 4, () => InTheClear(Plot("Street_LampEast2")));
            Wait(1.5);
            Do("the street's end", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "dressing-east");
                Tap(Key.Escape);
                return null;
            });
        }

        // --- 6. Creative, by pad -----------------------------------------------------------------------

        private void PlanCreative()
        {
            Reloading("a Creative world", 1, () =>
            {
                GameLaunch.Request(LaunchKind.NewGame, creative: true);
                Tree.ReloadCurrentScene();
            });
            Wait(0.5);
            Do("at the office, its rope down", () =>
            {
                AtTheOffice();
                var office = (Tree.GetFirstNodeInGroup(BuildingsLayer.GroupName) as BuildingsLayer).Office;
                return Check(Sandbox.Creative && office.SpritePath == CityOfficeView.OpenSprite, $"creative {Sandbox.Creative}, {office.SpritePath}");
            });
            Wait(0.3);
            PadTap("A opens the panel itself", JoyButton.A);
            Wait(0.3);
            Do("the ring is on the centrepiece, and it is free", () =>
            {
                if (!Screen.IsOpen || !Screen.PadRingVisible || Screen.PadFocusKind != DressingScreen.StopPlot)
                {
                    return $"open {Screen.IsOpen}, ring {Screen.PadRingVisible} on {Screen.PadFocusKind}; prompt '{Hands.CurrentPrompt}'";
                }
                return Check(Screen.CountLine == "0 of 19 plots dressed · free in Creative" && Screen.PieceLine(0) == "free", $"'{Screen.CountLine}' '{Screen.PieceLine(0)}'");
            });
            PadTap("down, to the west banner", JoyButton.DpadDown);
            PadTap("right, to its pieces", JoyButton.DpadRight);
            PadTap("down, to the second", JoyButton.DpadDown);
            Do("look at it", () => { ScenarioCapture.Shot(Runner.GetViewport(), "dressing-pad"); return null; });
            PadTap("A puts it up", JoyButton.A);
            Do("the clock banner, for nothing", () =>
                Check(Banner.Piece?.name == "ClockBanner" && City.DressedCount == 1, $"{Banner.Piece?.name}, {City.DressedCount} dressed, ring {Screen.PadFocusKind} {Screen.PadFocusIndex}"));
            PadTap("left, back to its plot", JoyButton.DpadLeft);
            Do("on the banner's row", () =>
                Check(Screen.PadFocusKind == DressingScreen.StopPlot && Screen.Selected == Banner, $"{Screen.PadFocusKind} {Screen.PadFocusIndex}, {Screen.Selected?.Plot.name}"));
            PadTap("B closes", JoyButton.B);
            Do("closed", () =>
            {
                Log("in Creative the office opened the panel itself, and by pad a banner went up for nothing");
                return Check(!Screen.IsOpen, "still open");
            });
        }

        private void PadTap(string name, JoyButton button)
        {
            Do(name, () => { Pad(button, true); _held = button; return null; });
            Do(name + " (up)", () => { Pad(button, false); _held = null; return null; });
        }

        private static void Pad(JoyButton button, bool down) =>
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down, Device = 0 });
    }
}
