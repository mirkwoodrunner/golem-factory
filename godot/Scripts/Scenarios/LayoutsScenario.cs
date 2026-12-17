using System.Linq;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The pick key and undo (docs/layouts-design.md §4), with real keys, the mouse and the pad:
    /// <list type="number">
    ///   <item>Q over a belt takes the belt, facing its way; over bare ground it puts it down.</item>
    ///   <item>A dragged run goes in one press of Z, and its Scrap comes back.</item>
    ///   <item>A labelled crate taken with the wrecking bar comes back labelled on Ctrl+Z.</item>
    ///   <item>A working golem taken with the wrecking bar comes back with its name and program, is
    ///   drawn, and runs.</item>
    ///   <item>Z does nothing with a screen open, says so with nothing left, and a rebound key works.</item>
    ///   <item>On the pad, Left on the d-pad picks with empty hands and undoes with a tool in hand.</item>
    /// </list>
    /// Writes only <c>user://scenario-settings.cfg</c>.
    /// </summary>
    public sealed class LayoutsScenario : StepScenario
    {
        private const string Belt = "BeltPrefab";
        private const string Depot = "DepotPrefab";
        private static readonly CoreVector2Int Run = new CoreVector2Int(-8, 5);
        private static readonly CoreVector2Int From = new CoreVector2Int(-4, 3);
        private static readonly CoreVector2Int GolemCell = new CoreVector2Int(-4, 4);
        private static readonly CoreVector2Int To = new CoreVector2Int(-4, 5);

        private WorldNode World => WorldNode.Find(Runner);
        private SandboxWorld Sandbox => World.Sandbox;
        private BuildModeController Build => Sandbox.Build;
        private int Scrap => Sandbox.Wallet.Quantity(ItemType.Scrap);
        private BuildCursorNode Cursor => Tree.Root.FindChildren("*", "Node2D", true, false).OfType<BuildCursorNode>().First();

        private BuildMenuNode Menu => Tree.Root.FindChildren("*", "CanvasLayer", true, false).OfType<BuildMenuNode>().First();

        private int _before;
        private string _golemId;
        private string _said;
        private GolemEntity _golem;

        protected override void Plan()
        {
            GameSettingsStore.ResetForScenario(Tree.Root);
            InputDevices.Reset();
            Wait(0.5);
            Do("a full pack, the guide away, beside the ground to build on", () =>
            {
                Sandbox.Tutorial?.Dismiss();
                Sandbox.Wallet.Pack.SetCapacityPerType(1000);
                foreach (string good in new[] { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear })
                {
                    Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, good, 500);
                }
                Sandbox.Interactor.Teleport(new CoreVector3(-6f, 3f, 0f));
                Sandbox.Interactor.PopupRaised += p => _said = p.Text;
                return null;
            });
            Wait(1.2);
            PlanRunAndPick();
            PlanCrate();
            PlanGolem();
            PlanRefusals();
            PlanPad();
        }

        protected override void Cleanup()
        {
            foreach (JoyButton b in new[] { JoyButton.DpadLeft, JoyButton.B })
            {
                Button(b, false);
            }
            InputDevices.Reset();
        }

        private void PlanRunAndPick()
        {
            Do("a belt in hand, pointed at the run's start", () =>
            {
                _before = Scrap;
                Build.SetActivePrefab(Sandbox.Placeables.First(p => p.Key == Belt).Prefab);
                PointAtCell(Run);
                return null;
            });
            Do("press", () => { Mouse(Run, true); return null; });
            Do("drag three south", () => { PointAtCell(Run + new CoreVector2Int(0, -3)); return null; });
            Do("let go", () => { Mouse(Run + new CoreVector2Int(0, -3), false); return null; });
            Do("four belts laid", () => Belts() == 4 && Scrap == _before - 4 ? null : $"{Belts()} belts, {_before - Scrap} Scrap");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("empty hands, at the run", () => { PointAtCell(Run); return Build.IsBuildToolActive ? "still holding" : null; });
            Do("Q", () => { Tap(Key.Q); return null; });
            Do("the belt is in hand, facing south", () =>
                Build.ActivePrefab?.name == Belt && Build.PlacementFacing == Facing.South ? null : $"holding {Build.ActivePrefab?.name ?? "nothing"}, {Build.PlacementFacing}");
            Wait(0.2);
            Do("picture: picked", () => { ScenarioCapture.Shot(Runner.GetViewport(), "layouts-pick"); return null; });
            Do("at bare ground", () => { PointAtCell(Run + new CoreVector2Int(2, 0)); return null; });
            Do("Q again", () => { Tap(Key.Q); return null; });
            Do("put down", () => Build.IsBuildToolActive ? "Q over bare ground kept the tool" : null);
            Do("Z", () => { Tap(Key.Z); return null; });
            Do("the whole run is taken back", () =>
            {
                string bad = Belts() == 0 && Scrap == _before ? null : $"{Belts()} belts left, {_before - Scrap} Scrap short";
                return bad ?? (_said == "Took back 4 Belts  ·  +4 Scrap" ? null : "said '" + _said + "'");
            });
            Wait(0.2);
            Do("picture: undone", () => { ScenarioCapture.Shot(Runner.GetViewport(), "layouts-undo-run"); Log("a run of 4 went in one Z"); return null; });
        }

        private void PlanCrate()
        {
            Do("two crates, the far one labelled", () =>
            {
                foreach (CoreVector2Int cell in new[] { From, To })
                {
                    Place(Depot, cell);
                }
                CrateAt(To).SetLabels(ItemType.Gear);
                CrateAt(From).Buffer.Deposit(ItemType.Gear, 60);
                _before = Scrap;
                return null;
            });
            Do("point at Demolish", () => { PointAt(Menu.DemolishRow); return null; });
            Wait(0.2);
            Do("its card says undo's key, whole", () =>
            {
                var text = Menu.HoverCard.FindChild("Text", true, false) as Label;
                ScenarioCapture.Shot(Runner.GetViewport(), "layouts-demolish-card");
                return !Menu.HoverCard.Visible || text?.Text.EndsWith("Z undoes it.") != true ? $"card shown {Menu.HoverCard.Visible}: '{text?.Text}'"
                    : text.GetVisibleLineCount() < text.GetLineCount() || !Menu.HoverCard.GetGlobalRect().Encloses(text.GetGlobalRect()) ? "its text is cut off" : null;
            });
            Do("X", () => { Tap(Key.X); return null; });
            Do("take the labelled crate", () => { ClickCell(To); return null; });
            Do("gone, paid back", () => CrateAt(To) == null && Scrap == _before + 15 ? null : $"crate there {CrateAt(To) != null}, Scrap {Scrap} from {_before}");
            Do("Ctrl+Z", () =>
            {
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Z, Keycode = Key.Z, CtrlPressed = true, Pressed = true });
                return null;
            });
            Do("it stands again, labelled, for its price", () =>
            {
                Press(Key.Z, false);
                if (CrateAt(To) is not ICrate crate)
                {
                    return "no crate: said '" + _said + "'";
                }
                return crate.Labels.SequenceEqual(new[] { ItemType.Gear }) && Scrap == _before
                    ? null : $"labels [{string.Join(",", crate.Labels)}], Scrap {Scrap} from {_before}";
            });
        }

        private void PlanGolem()
        {
            Do("a Presser carrying Gears from one to the other", () =>
            {
                if (!Sandbox.StarterStation.TryConstructGolem(Sandbox.Definitions.Chassis["BrassPresser"], out _golem))
                {
                    return "no golem: " + Sandbox.StarterStation.LastRefusalReason;
                }
                AppendageActionDefinition haul = Sandbox.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Haul);
                AppendageActionDefinition push = Sandbox.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Push);
                LogicCoreDefinition always = Sandbox.Definitions.LogicCores.Values.First(c => c.triggerType == TriggerType.AlwaysOn);
                if (!GolemProgramWriter.TryWrite(_golem.Program, _golem.Program.chassis, always, new[] { haul, push }, new[] { ItemType.Gear, "" }, new[] { 3, 1 }))
                {
                    return "the program was refused";
                }
                _golem.SetPlacement(GolemCell, Facing.North);
                _golemId = _golem.GolemId;
                FuelEverything();
                return null;
            });
            Until("it works", 20, () => CrateAt(To).Buffer.GetQuantity(ItemType.Gear) > 0 ? null : "no Gear moved: " + _golem.Program.State);
            Do("picture: working", () => { ScenarioCapture.Shot(Runner.GetViewport(), "layouts-golem"); return null; });
            Do("X", () => { Tap(Key.X); return null; });
            Do("take the golem", () => { ClickCell(GolemCell); return Build.IsDemolishActive ? null : "no wrecking bar"; });
            Do("gone", () => _golem.IsRemoved ? null : "still there: " + Build.LastStatusMessage);
            Wait(0.2);
            Do("picture: taken", () => { ScenarioCapture.Shot(Runner.GetViewport(), "layouts-golem-taken"); return null; });
            Do("Z", () => { Tap(Key.Z); return null; });
            Do("the same golem stands there, programmed and drawn", () =>
            {
                if (!Build.TryFindGolemAt(GolemCell, out GolemEntity again))
                {
                    return "no golem: said '" + _said + "'";
                }
                _golem = again;
                GolemNode node = GolemNode.All.FirstOrDefault(n => n.Entity == again);
                return again.GolemId != _golemId ? "it's " + again.GolemId
                    : again.Program.appendages.Count != 2 || again.Program.GetQuantityAt(0) != 3 ? "its program didn't come back"
                    : node == null || !node.IsVisibleInTree() ? "it isn't drawn"
                    : _said != null && _said.StartsWith("Put back Presser #") ? null : "said '" + _said + "'";
            });
            Do("empty its crate", () => { CrateAt(To).Buffer.TryWithdraw(ItemType.Gear, CrateAt(To).Buffer.GetQuantity(ItemType.Gear)); return null; });
            Until("and it works again", 20, () => CrateAt(To).Buffer.GetQuantity(ItemType.Gear) > 0 ? null : "no Gear moved: " + _golem.Program.State);
            Do("picture: put back", () => { ScenarioCapture.Shot(Runner.GetViewport(), "layouts-golem-back"); Log("a wrecked golem came back as itself and works"); return null; });
        }

        private void PlanRefusals()
        {
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("I opens the pack", () => { Sandbox.Interactor.Teleport(new CoreVector3(-7f, 1f, 0f)); Tap(Key.I); return null; });
            Until("a screen is open", 2, () => ModalScreens.AnyOpen(Tree) ? null : "no screen");
            Do("Z over it", () => { _before = Build.History.Count; Tap(Key.Z); return null; });
            Do("nothing undone", () => Build.History.Count == _before && CrateAt(To) != null ? null : "Z reached the factory under a screen");
            Do("I closes it", () => { Tap(Key.I); return null; });
            Until("closed", 2, () => ModalScreens.AnyOpen(Tree) ? "still open" : null);
            Do("Undo put on B in the settings", () =>
            {
                GameSettingsStore.Current.Keys.Rebind("build_undo", "B");
                GameSettingsStore.ApplyKeys();
                Build.History.Clear();
                _said = null;
                return null;
            });
            Do("B, with nothing left to undo", () => { Tap(Key.B); return null; });
            Do("it says so", () => _said == BuildHistory.Nothing ? null : "said '" + _said + "'");
            Do("the keys back", () => { GameSettingsStore.ResetForScenario(Tree.Root); return null; });
        }

        private void PlanPad()
        {
            Do("stand north of the labelled crate, facing it", () =>
            {
                Sandbox.Interactor.Teleport(new CoreVector3(To.x, To.y + 1.3f, 0f));
                Axis(JoyAxis.LeftY, 1f);
                return null;
            });
            Do("let go of the stick", () => { Axis(JoyAxis.LeftY, 0f); return null; });
            Wait(0.2);
            Do("Left on the d-pad, hands empty", () =>
            {
                if (!Cursor.UsingPad || Build.Buildings.All(b => b.IsRemoved || b.Cell != Cursor.PadCell))
                {
                    return $"pad {Cursor.UsingPad}, cursor at {Cursor.PadCell}, nothing there";
                }
                _before = Scrap;
                Button(JoyButton.DpadLeft, true);
                return null;
            });
            Do("the Depot is in hand", () =>
            {
                Button(JoyButton.DpadLeft, false);
                return Build.ActivePrefab?.name == Depot ? null : "holding " + (Build.ActivePrefab?.name ?? "nothing");
            });
            Do("build one clear of it", () =>
            {
                Build.Click(Run, false);
                Build.Release();
                return CrateAt(Run) != null ? null : Build.LastStatusMessage;
            });
            Do("Left again, the Depot still in hand", () => { Button(JoyButton.DpadLeft, true); return null; });
            Do("taken back", () =>
            {
                Button(JoyButton.DpadLeft, false);
                return CrateAt(Run) == null && Scrap == _before ? null : $"crate there {CrateAt(Run) != null}, Scrap {Scrap} from {_before}";
            });
            Do("B puts it down", () => { Button(JoyButton.B, true); return null; });
            Do("done", () =>
            {
                Button(JoyButton.B, false);
                Log("the pad's Left picked a Depot and undid one");
                return Build.IsBuildToolActive ? "B kept the tool" : null;
            });
        }

        // --- Helpers ----------------------------------------------------------------------------

        private int Belts() => Build.Buildings.Count(b => !b.IsRemoved && b.PrefabKey == Belt);

        private ICrate CrateAt(CoreVector2Int cell) =>
            Build.Buildings.FirstOrDefault(b => !b.IsRemoved && b.Cell == cell)?.GetPart<ICrate>();

        private void Place(string key, CoreVector2Int cell)
        {
            Build.SetActivePrefab(Sandbox.Placeables.First(p => p.Key == key).Prefab);
            Build.PlaceOrRemove(cell);
            Build.CancelPlacement();
        }

        // Steam for whatever the Presser needs: a boiler beside it, stoked.
        private void FuelEverything()
        {
            CoreVector2Int boiler = GolemCell + new CoreVector2Int(1, 0);
            Place("BoilerPrefab", boiler);
            Build.Buildings.First(b => !b.IsRemoved && b.Cell == boiler).GetPart<PlaceableBoiler>().Boiler.SetCoke(50);
        }

        private Vector2 OnScreen(CoreVector2Int cell) =>
            Runner.GetViewport().GetCanvasTransform() * GridConversions.CellToWorld(cell);

        private void PointAtCell(CoreVector2Int cell) => PointAt(OnScreen(cell));

        private void ClickCell(CoreVector2Int cell) => Click(OnScreen(cell));

        private void Mouse(CoreVector2Int cell, bool down)
        {
            Vector2 at = OnScreen(cell) * Tree.Root.ContentScaleFactor;
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
        }

        private static void Button(JoyButton button, bool down) =>
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down, Pressure = down ? 1f : 0f });

        private static void Axis(JoyAxis axis, float value) =>
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value });
    }
}
