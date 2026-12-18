using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Blueprints;
using GolemFactory.Buildings;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Layouts;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The pick key, undo and the copy tool (docs/layouts-design.md), with real keys, the mouse and the pad:
    /// <list type="number">
    ///   <item>Q over a belt takes the belt, facing its way; over bare ground it puts it down.</item>
    ///   <item>A dragged run goes in one press of Z, and its Scrap comes back.</item>
    ///   <item>A labelled crate taken with the wrecking bar comes back labelled on Ctrl+Z.</item>
    ///   <item>A working golem taken with the wrecking bar comes back with its name and program, is
    ///   drawn, and runs.</item>
    ///   <item>C says what opens copying, then copies that working line in a dragged box. Turned, it's
    ///   refused over the line, built in two visits as the goods allow, and works; a second one goes
    ///   in one press of Z. Q over the golem holds a copy of it.</item>
    ///   <item>With an empty pack a click leaves the whole line as outlines. They can be walked over, and a
    ///   save keeps them. Beside them, E builds what the goods allow, buildings first, and the pad's A the rest. Z
    ///   puts them back, and the wrecking bar clears them.</item>
    ///   <item>The plate's button keeps a layout in hand, and nothing lands under it. G then opens the Patents
    ///   tab on its name, where the letters of the game's keys are only letters. The list's buttons rename it, use it and,
    ///   on a second press, delete it, and the pad does the same.</item>
    ///   <item>Z does nothing with a screen open, says so with nothing left, and a rebound key works.</item>
    ///   <item>On the pad, Left on the d-pad picks with empty hands and undoes with a tool in hand.
    ///   L1's last stop is the copy tool: R2 and the right stick draw the box, R1 turns, R2 stamps.</item>
    /// </list>
    /// Writes only <c>user://scenario-settings.cfg</c> and <c>user://scenario-saves</c>.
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
            PlanCopy();
            PlanOutlines();
            PlanSaved();
            PlanRefusals();
            PlanPad();
            PlanPadCopy();
            PlanPadSaved();
        }

        protected override void Cleanup()
        {
            foreach (JoyButton b in new[] { JoyButton.A, JoyButton.X, JoyButton.DpadLeft, JoyButton.B, JoyButton.LeftShoulder, JoyButton.RightShoulder })
            {
                Button(b, false);
            }
            foreach (JoyAxis a in new[] { JoyAxis.TriggerRight, JoyAxis.RightX, JoyAxis.RightY })
            {
                Axis(a, 0f);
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

        private LayoutTool Tool => Build.Layouts;

        private void Picture(string name) => Do("picture: " + name, () => { ScenarioCapture.Shot(Runner.GetViewport(), "layouts-" + name); return null; });

        private string Plate(string name, string hint) =>
            Menu.Held.Plate.IsVisibleInTree() && Menu.Held.NameText == name && Menu.Held.HintText == hint ? HudCheck.Problem(Tree)
                : $"the plate, shown {Menu.Held.Plate.IsVisibleInTree()}: '{Menu.Held.NameText}', '{Menu.Held.HintText}'";

        private int Gears(CoreVector2Int crate) => CrateAt(crate)?.Buffer.GetQuantity(ItemType.Gear) ?? -1;

        private int _redraws;

        private void PlanCopy()
        {
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("C, before any patent", () => { _said = null; Tap(Key.C); return null; });
            Do("it says what opens copying", () => _said == LayoutTool.Closed && !Build.IsBuildToolActive && Menu.IsDim(Menu.CopyRow)
                ? null : $"said '{_said}', a tool in hand {Build.IsBuildToolActive}, dim {Menu.IsDim(Menu.CopyRow)}");
            Do("point at its tile", () => { PointAt(Menu.CopyRow); return null; });
            Wait(0.2);
            Do("its card says so too", () => Menu.HoverCardName == "Copy a layout   [C]" && Menu.HoverCardCost == LayoutTool.Closed
                ? null : $"'{Menu.HoverCardName}', '{Menu.HoverCardCost}'");
            Picture("copy-closed");
            Do("patent the Presser's program", () =>
            {
                GolemProgram p = _golem.Program;
                return Sandbox.Patents.TryPatent(new Blueprint("Carrier", "LocalPlayer", p.chassis, p.logicCore, p.appendages.ToList())) ? null : "refused";
            });
            Do("away from the rack", () => { PointAtCell(From + new CoreVector2Int(-1, -1)); return null; });
            Do("C", () => { Tap(Key.C); return null; });
            Wait(0.3);
            Do("the copy tool is out, its tile lit", () => !Tool.IsCopying || !Menu.IsLit(Menu.CopyRow) || Menu.IsDim(Menu.CopyRow) ? $"copying {Tool.IsCopying}, lit {Menu.IsLit(Menu.CopyRow)}"
                : !Cursor.GhostVisible ? "no tile under the pointer" : Plate(BuildMenuLabels.CopyName, BuildMenuLabels.CopyHint));
            Picture("copy-tool");
            Do("at the line's corner", () => { PointAtCell(From); return null; });
            Do("press", () => { Mouse(From, true); return null; });
            Do("drag over the line", () => { PointAtCell(To + new CoreVector2Int(1, 0)); return null; });
            Wait(0.3);
            Do("the box says what it holds", () => Cursor.Layout.ShowsBox && Cursor.Layout.CountText == "1 golem, 3 buildings"
                ? Plate(BuildMenuLabels.CopyName, "1 golem, 3 buildings") : $"box {Cursor.Layout.ShowsBox}, '{Cursor.Layout.CountText}'");
            Picture("copy-box");
            Do("let go", () => { Mouse(To + new CoreVector2Int(1, 0), false); return null; });
            Do("the layout is in hand", () => Tool.Held?.Summary == "1 golem, 3 buildings" ? null : "holding " + (Tool.Held?.Summary ?? "nothing"));
            Do("over the line it came from", () => { PointAtCell(From); return null; });
            Wait(0.3);
            Picture("copy-blocked");
            Do("count the drawings", () => { _redraws = Cursor.Layout.Redraws; return null; });
            Wait(0.3);
            Do("the red pulses without one", () => Cursor.Layout.Redraws == _redraws ? null : $"{Cursor.Layout.Redraws - _redraws} drawings");
            Do("click", () => { _before = Build.Buildings.Count; _said = null; ClickCell(From); return null; });
            Do("refused, and nothing built", () => Tool.Stamp.Refusal != null && Build.Buildings.Count == _before ? null : $"refusal '{Tool.Stamp.Refusal}', {Build.Buildings.Count - _before} built");
            Do("R, away from it", () => { Tap(Key.R); PointAtCell(NewLine); return null; });
            Wait(0.3);
            Do("turned, and paid for", () => Tool.Held.Size != new CoreVector2Int(3, 2) ? "not turned: " + Tool.Held.Size.x + " wide"
                : Tool.Stamp.Count(StampState.Built) != 4 || Cursor.Layout.PiecesDrawn != 4 ? $"{Tool.Stamp.Count(StampState.Built)} to build, {Cursor.Layout.PiecesDrawn} drawn, refusal '{Tool.Stamp.Refusal}'"
                : Plate(BuildMenuLabels.LayoutName, "R turns it, Escape puts it away"));
            Picture("copy-ghost");
            Do("a cell along", () => { _redraws = Cursor.Layout.Redraws; PointAtCell(NewLine + new CoreVector2Int(1, 0)); return null; });
            Wait(0.3);
            Do("it moved, and wasn't drawn again", () => Tool.Stamp.Corner == Tool.Held.CornerAt(NewLine + new CoreVector2Int(1, 0)) && Cursor.Layout.Redraws == _redraws
                && Cursor.Layout.DrawnAt == GridConversions.CellToWorld(Tool.Stamp.Corner) ? null : $"{Cursor.Layout.Redraws - _redraws} drawings, at {Cursor.Layout.DrawnAt}");
            Do("and back", () => { PointAtCell(NewLine); return null; });
            Wait(0.3);
            Do("too little Scrap for the golem", () =>
            {
                Sandbox.Wallet.Pack.TryWithdraw(ItemType.Scrap, Sandbox.Wallet.Pack.GetQuantity(ItemType.Scrap) - 60);
                return null;
            });
            Wait(0.5);
            Do("only it is grey", () => Tool.Stamp.Count(StampState.Built) == 3 && Tool.Stamp.Count(StampState.Short) == 1 ? HudCheck.Problem(Tree)
                : $"{Tool.Stamp.Count(StampState.Built)} gold, {Tool.Stamp.Count(StampState.Short)} grey");
            Picture("copy-short");
            Do("click", () => { ClickCell(NewLine); return null; });
            Do("its buildings stand, and it waits", () => CrateAt(NewFrom) != null && CrateAt(NewTo) != null && !Build.TryFindGolemAt(NewGolem, out _) ? null : "said '" + Build.LastStatusMessage + "'");
            Wait(0.3);
            Picture("copy-half");
            Do("Scrap again", () => { Sandbox.Wallet.Pack.Deposit(ItemType.Scrap, 600); return null; });
            Do("click the same spot", () => { _before = Scrap; ClickCell(NewLine); return null; });
            Do("the golem is built, and only it paid for", () =>
            {
                int price = _golem.Program.chassis.cost.Where(c => c.itemType == ItemType.Scrap).Sum(c => c.quantity);
                return !Build.TryFindGolemAt(NewGolem, out GolemEntity golem) ? "no golem: " + Build.LastStatusMessage
                    : _before - Scrap != price ? $"{_before - Scrap} Scrap, not {price}"
                    : GolemNode.All.Any(n => n.Entity == golem && n.IsVisibleInTree()) ? null : "it isn't drawn";
            });
            Do("goods and Coke for it", () =>
            {
                CrateAt(NewFrom).Buffer.Deposit(ItemType.Gear, 12);
                Build.Buildings.First(b => !b.IsRemoved && b.Cell == NewBoiler).GetPart<PlaceableBoiler>().Boiler.SetCoke(50);
                return null;
            });
            Wait(0.4);
            Do("the plate says it's built", () => Menu.Held.PriceText == BuildMenuLabels.LayoutBuilt && Cursor.Layout.PiecesDrawn == 0 ? HudCheck.Problem(Tree)
                : $"'{Menu.Held.PriceText}', {Cursor.Layout.PiecesDrawn} drawn");
            Until("the stamped line works", 30, () => Gears(NewTo) >= 3 ? null : $"{Gears(NewTo)} Gears moved");
            Picture("copy-works");
            Do("at a third spot", () => { PointAtCell(Third); return null; });
            Do("click", () => { _before = Scrap; ClickCell(Third); return null; });
            Do("a third line", () => Build.TryFindGolemAt(Third + (NewGolem - NewLine), out _) ? null : "said '" + Build.LastStatusMessage + "'");
            Wait(0.3);
            Picture("copy-third");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("Z", () => { Tap(Key.Z); return null; });
            Do("all of it goes in one press", () => !Build.IsBuildToolActive && Scrap == _before && CrateAt(Third + (NewFrom - NewLine)) == null && !Build.TryFindGolemAt(Third + (NewGolem - NewLine), out _)
                ? _said.StartsWith("Took back 1 golem, 3 buildings") ? null : "said '" + _said + "'" : $"{_before - Scrap} Scrap short, a tool in hand {Build.IsBuildToolActive}");
            Do("at the golem", () => { PointAtCell(GolemCell); return null; });
            Do("Q", () => { Tap(Key.Q); return null; });
            Do("a copy of it is in hand", () => Tool.Held?.Summary == "1 golem" ? null : "holding " + (Tool.Held?.Summary ?? "nothing"));
            Do("C", () => { Tap(Key.C); return null; });
            Do("a new box to draw", () => Tool.IsCopying && Tool.Held == null ? null : "C kept the layout");
            Do("click the lit tile", () => { Click(Menu.CopyRow); return null; });
            Do("put down", () => { Log("a working line copied, turned, stamped in two visits, and it works; a third undone in one Z"); return Build.IsBuildToolActive ? "the tile kept the tool" : null; });
        }

        private static readonly CoreVector2Int Outlined = new CoreVector2Int(-8, 3); // the line's south-west corner
        private static readonly CoreVector2Int OutlinedGolem = Outlined + new CoreVector2Int(0, 1);

        private PlayerInteractor Hands => Sandbox.Interactor;

        private string Drawn(int outlines) => Build.Outlines.All.Count == outlines && Cursor.Outlines.PiecesDrawn == outlines && Cursor.Outlines.IsVisibleInTree()
            ? null : $"{Build.Outlines.All.Count} outlines, {Cursor.Outlines.PiecesDrawn} drawn; said '{_said}'";

        private void Pay(params (string good, int count)[] goods)
        {
            foreach (string good in new[] { ItemType.Scrap, ItemType.IronPlate, ItemType.Gear })
            {
                Sandbox.Wallet.Pack.TryWithdraw(good, Sandbox.Wallet.Pack.GetQuantity(good));
                Sandbox.Wallet.Pack.Deposit(good, goods.Where(g => g.good == good).Sum(g => g.count));
            }
        }

        private void PlanOutlines()
        {
            Do("C", () => { Tap(Key.C); PointAtCell(From); return null; });
            Do("press", () => { Mouse(From, true); return null; });
            Do("drag over the line", () => { PointAtCell(To + new CoreVector2Int(1, 0)); return null; });
            Do("let go", () => { Mouse(To + new CoreVector2Int(1, 0), false); return null; });
            Do("an empty pack, over bare floor", () => { Pay(); PointAtCell(Outlined + new CoreVector2Int(1, 1)); return null; });
            Wait(0.5);
            Do("all of it grey", () => Tool.Stamp?.Count(StampState.Short) == 4 ? null : $"{Tool.Stamp?.Count(StampState.Short)} grey, refusal '{Tool.Stamp?.Refusal}'");
            Do("click", () => { _before = Build.Buildings.Count; ClickCell(Outlined + new CoreVector2Int(1, 1)); return null; });
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Wait(0.2);
            Do("the line is outlined, and nothing built", () => Build.Buildings.Count == _before ? Drawn(4) : $"{Build.Buildings.Count - _before} built");
            Wait(0.8);
            Picture("outlines");
            Do("from far off", () => { while (Sandbox.Camera.ZoomStep(-1)) { } return null; });
            Wait(0.8);
            Picture("outlines-far");
            Do("and back", () => { Sandbox.Camera.ZoomStep(1); Sandbox.Camera.ZoomStep(1); return null; });
            Wait(0.8);
            Do("A, to walk over them", () => { Press(Key.A, true); return null; });
            Until("through the line", 4, () => Hands.Position.x < Outlined.x - 0.2f ? null : $"stopped at {Hands.Position.x:0.0}");
            Do("stop", () => { Press(Key.A, false); return null; });
            Do("beside it", () => { Hands.Teleport(new CoreVector3(Outlined.x + 2f, Outlined.y + 1f, 0f)); return null; });
            Wait(0.5);
            Do("grey, saying what it needs", () => Hands.CurrentAffordance == InteractionAffordance.Unavailable && Hands.CurrentPrompt.StartsWith("Outlines  -  needs ")
                ? HudCheck.Problem(Tree) : $"{Hands.CurrentAffordance}, '{Hands.CurrentPrompt}'");
            Picture("outlines-needs");
            Do("save and load", () =>
            {
                string path = ProjectSettings.GlobalizePath("user://scenario-saves/outlines.json");
                Sandbox.SaveTo(path);
                Sandbox.LoadFrom(path);
                System.IO.File.Delete(path);
                Sandbox.Wallet.Pack.SetCapacityPerType(1000);
                Pay((ItemType.Scrap, 60), (ItemType.IronPlate, 100), (ItemType.Gear, 100));
                return null;
            });
            Wait(0.5);
            Do("still drawn, and E can build some", () => Drawn(4) ?? (Hands.CurrentPrompt.StartsWith("[E]  Build the rest  -  needs ") ? null : "'" + Hands.CurrentPrompt + "'"));
            Picture("outlines-ready");
            Do("E", () => { Tap(Key.E); return null; });
            Wait(0.3);
            Do("its buildings stand, and the golem is still outlined", () => CrateAt(Outlined) != null && CrateAt(Outlined + new CoreVector2Int(0, 2)) != null ? Drawn(1) : "not built: said '" + Build.LastStatusMessage + "'");
            Wait(0.8);
            Picture("outlines-rest");
            Do("a step nearer", () => { Hands.Teleport(new CoreVector3(OutlinedGolem.x - 1f, OutlinedGolem.y, 0f)); return null; });
            Wait(0.4);
            Do("between empty crates it says what the golem needs", () => Hands.CurrentPrompt.StartsWith("Outlines  -  needs ") ? null : "'" + Hands.CurrentPrompt + "'");
            Do("Scrap, and the pad", () =>
            {
                Pay((ItemType.Scrap, 500), (ItemType.IronPlate, 100), (ItemType.Gear, 100));
                Axis(JoyAxis.RightX, 1f); // any pad event hands the prompts over
                return null;
            });
            Do("the stick back", () => { Axis(JoyAxis.RightX, 0f); return null; });
            Wait(0.5);
            Do("the prompt names the pad's button", () => Hands.CurrentPrompt.StartsWith("[A]  Build the rest") ? null : "'" + Hands.CurrentPrompt + "'");
            Do("A", () => { Button(JoyButton.A, true); return null; });
            Do("the golem stands there, programmed and drawn", () =>
            {
                Button(JoyButton.A, false);
                return !Build.TryFindGolemAt(OutlinedGolem, out GolemEntity golem) ? "no golem: said '" + Build.LastStatusMessage + "'"
                    : golem.Program.appendages.Count != 2 ? "it has no program"
                    : GolemNode.All.Any(n => n.Entity == golem && n.IsVisibleInTree()) ? null : "it isn't drawn";
            });
            Wait(0.2);
            Do("nothing left to draw", () => Drawn(0));
            Do("Z", () => { Tap(Key.Z); return null; });
            Wait(0.2);
            Do("the golem is an outline again", () => Build.TryFindGolemAt(OutlinedGolem, out _) ? "it still stands: said '" + _said + "'" : Drawn(1));
            Do("Z", () => { Tap(Key.Z); return null; });
            Wait(0.2);
            Do("so are the buildings", () => CrateAt(Outlined) == null ? Drawn(4) : "a crate stands: said '" + _said + "'");
            Do("X, at the line's end", () => { Tap(Key.X); PointAtCell(Outlined); return null; });
            Do("press", () => { Mouse(Outlined, true); return null; });
            Do("sweep north", () => { PointAtCell(Outlined + new CoreVector2Int(0, 2)); return null; });
            Do("let go", () => { Mouse(Outlined + new CoreVector2Int(0, 2), false); return null; });
            Wait(0.2);
            Do("only the boiler's is left", () => Drawn(1));
            Do("click it", () => { _before = Scrap; ClickCell(Outlined + new CoreVector2Int(1, 1)); return null; });
            Wait(0.2);
            Do("cleared, for nothing", () => Scrap == _before ? Drawn(0) : $"{Scrap - _before} Scrap");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("a full pack again", () =>
            {
                Pay((ItemType.Scrap, 900), (ItemType.IronPlate, 500), (ItemType.Gear, 500));
                Log("a line stamped with an empty pack: outlined, saved, built by E and by the pad in two visits, undone and cleared");
                return null;
            });
        }

        private ManagementScreen Management => (ManagementScreen)Sandbox.ManagementScreen;
        private ManagementScreen.LayoutRow Row => Management.LayoutRows.FirstOrDefault();

        private void Copy()
        {
            Do("C", () => { Tap(Key.C); PointAtCell(From); return null; });
            Do("press", () => { Mouse(From, true); return null; });
            Do("drag over the line", () => { PointAtCell(To + new CoreVector2Int(1, 0)); return null; });
            Do("let go", () => { Mouse(To + new CoreVector2Int(1, 0), false); return null; });
            Wait(0.4);
        }

        // A letter at a time, as a keyboard sends them: the key, and what it writes.
        private void Type(string text)
        {
            foreach (char c in text)
            {
                var key = (Key)char.ToUpperInvariant(c);
                Do($"type '{c}'", () => { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Unicode = c, Pressed = true }); return null; });
                Do($"'{c}' up", () => { Press(key, false); return null; });
            }
        }

        private void PlanSaved()
        {
            Copy();
            Do("the plate offers to keep it", () => Menu.Held.ButtonText == "[G] Save layout" && Menu.Held.NameText == "Layout"
                ? HudCheck.Problem(Tree) : $"'{Menu.Held.NameText}', '{Menu.Held.ButtonText}'");
            Do("the pointer on the button", () => { PointAt(Menu.Held.Button); return null; });
            Wait(0.2);
            Picture("save");
            Do("click beside it", () =>
            {
                _before = Build.Buildings.Count + Build.Outlines.All.Count;
                Click(Menu.Held.Button.GetGlobalRect().Position + new Vector2(-4f, 10f));
                return null;
            });
            Wait(0.2);
            Do("nothing landed under the plate", () => Build.Buildings.Count + Build.Outlines.All.Count == _before ? null : "a piece was built: " + _said);
            Do("click it", () => { Click(Menu.Held.Button); return null; });
            Wait(0.2);
            Do("kept, said, named on the plate, and still in hand", () =>
                Sandbox.SavedLayouts.All.Count != 1 || Build.Buildings.Count + Build.Outlines.All.Count != _before ? $"{Sandbox.SavedLayouts.All.Count} kept"
                : _said != "Saved as Layout 1" || Tool.Held == null || Menu.Held.NameText != "Layout 1" || Menu.Held.ButtonText != "[G] Rename"
                    ? $"said '{_said}', the plate '{Menu.Held.NameText}', '{Menu.Held.ButtonText}'" : HudCheck.Problem(Tree));
            Do("the widest name there is", () => { Sandbox.SavedLayouts.Rename(Sandbox.SavedLayouts.All[0], new string('W', Layouts.SavedLayouts.NameLength)); return null; });
            Wait(0.3);
            Do("still whole, and clear of the rest", () => Menu.Held.NameText.Length == Layouts.SavedLayouts.NameLength ? HudCheck.Problem(Tree) : $"'{Menu.Held.NameText}'");
            Picture("widest");
            Do("its first name", () => { Sandbox.SavedLayouts.Rename(Sandbox.SavedLayouts.All[0], "Layout 1"); return null; });
            Do("R, then G", () => { Tap(Key.R); return null; });
            Do("G", () => { Press(Key.G, true); return null; });
            Wait(0.2);
            Do("held, it repeats", () => { Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.G, Keycode = Key.G, Unicode = 'g', Pressed = true, Echo = true }); return null; });
            Do("G up", () => { Press(Key.G, false); return null; });
            Wait(0.3);
            Do("the Patents tab, its name ready to type over", () => !Management.IsOpen || Management.Tabs.ActiveTab != ManagementTab.Patents ? "the tab isn't open"
                : Management.TypingRow != Row || !Row.Field.HasFocus() || Row.Field.GetSelectedText() != "Layout 1" ? $"the field says '{Row?.Field.Text}', '{Row?.Field.GetSelectedText()}' selected" : null);
            Type("gear zxceiq 1");
            Wait(0.2);
            Picture("naming");
            Do("every key was a letter", () => Management.IsOpen && Row.Field.Text == "gear zxceiq 1" && Tool.Held != null && !Build.IsDemolishActive ? null : $"'{Row?.Field.Text}', open {Management.IsOpen}");
            Do("Enter", () => { Tap(Key.Enter); return null; });
            Wait(0.2);
            Do("it has the name", () => Management.TypingRow == null && Row.Name.IsVisibleInTree() && Row.Name.Text == "gear zxceiq 1" ? null : $"'{Row.Name.Text}'");
            Do("Rename", () => { Click(Row.Rename); return null; });
            Wait(0.2);
            Type("no");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Wait(0.2);
            Do("the old name, and the screen still open", () => Management.IsOpen && Management.TypingRow == null && Row.Name.Text == "gear zxceiq 1" ? null : $"open {Management.IsOpen}, '{Row.Name.Text}'");
            Do("Rename", () => { Click(Row.Rename); return null; });
            Wait(0.2);
            Type("Gears");
            Picture("saved");
            // Down in one frame and up some frames later, as a hand clicks: what was typed is kept in between.
            Do("straight on to Use", () => { Button use = Row.Use; _at = use.GetGlobalRect().GetCenter(); ButtonAt(_at, true); return null; });
            Wait(0.1);
            Do("and up", () => { ButtonAt(_at, false); return null; });
            Wait(0.5);
            Do("in hand, with the name that was typed, the way it was kept", () => !Management.IsOpen && Tool.Held == Sandbox.SavedLayouts.All[0].Layout && Menu.Held.NameText == "Gears"
                ? null : $"open {Management.IsOpen}, the plate '{Menu.Held.NameText}'");
            Do("over bare floor", () => { PointAtCell(Outlined + new CoreVector2Int(1, 1)); return null; });
            Wait(0.5);
            Picture("used");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Copy();
            Do("the same line, copied again, is the one that's kept", () => Menu.Held.NameText == "Gears" ? null : $"'{Menu.Held.NameText}'");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("save and load", () =>
            {
                string path = ProjectSettings.GlobalizePath("user://scenario-saves/saved-layouts.json");
                Sandbox.SaveTo(path);
                Sandbox.LoadFrom(path);
                System.IO.File.Delete(path);
                Sandbox.Wallet.Pack.SetCapacityPerType(1000);
                return null;
            });
            Do("Tab", () => { Tap(Key.Tab); return null; });
            Wait(0.2);
            Do("the Patents tab", () => { Click(Management.TabButtons[ManagementTab.Patents]); return null; });
            Wait(0.3);
            Do("Delete", () => Row?.Name.Text == "Gears" ? Pressed(Row.Delete) : $"the list has '{Row?.Name.Text}'");
            Wait(0.2);
            Do("it asks first", () => Sandbox.SavedLayouts.All.Count == 1 && Row.DeleteText == LayoutBrowser.DeleteArmed ? null : $"{Sandbox.SavedLayouts.All.Count} left, '{Row?.DeleteText}'");
            Picture("delete");
            Do("again", () => Pressed(Row.Delete));
            Wait(0.2);
            Do("gone", () => Sandbox.SavedLayouts.All.Count == 0 && Row == null ? null : $"{Sandbox.SavedLayouts.All.Count} left");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Wait(0.2);
            Do("back in the workshop", () => { Log("a layout kept, named over the game's own keys, used, loaded and deleted"); return Management.IsOpen ? "still open" : null; });
        }

        private Vector2 _at;

        private void ButtonAt(Vector2 canvas, bool down)
        {
            PointAt(canvas);
            Vector2 window = canvas * Tree.Root.ContentScaleFactor;
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = window, GlobalPosition = window });
        }

        private string Pressed(Button button)
        {
            Click(button);
            return null;
        }

        private void PlanPadSaved()
        {
            Do("the line in hand again", () => { Sandbox.Build.Layouts.Hold(FactoryCopy()); return null; });
            Wait(0.4);
            Do("the plate names the pad's button", () => Menu.Held.ButtonText == "[X] Save layout" ? null : $"'{Menu.Held.ButtonText}'");
            PadPress(JoyButton.X);
            Do("X keeps it", () => Sandbox.SavedLayouts.All.Count == 1 ? null : "said '" + _said + "'");
            PadPress(JoyButton.X);
            Do("X asks for its name", () => Management.IsOpen && Management.TypingRow != null ? null : "no field");
            Picture("pad-naming");
            PadPress(JoyButton.B);
            Do("B lets it go, and the screen stays", () => Management.IsOpen && Management.TypingRow == null ? null : $"open {Management.IsOpen}");
            PadStep(() => Management.PadFocusControl == Row.Delete, JoyButton.DpadDown); // from the patent's Load, over it
            PadStep(() => Management.PadFocusControl == Row.Use, JoyButton.DpadLeft);
            PadStep(() => Management.PadFocusControl == Row.Use, JoyButton.DpadLeft);
            Do("the ring is on Use", () => Management.PadFocusControl == Row.Use ? null : $"on {Management.PadFocusControl?.Name}");
            PadPress(JoyButton.A);
            Do("A puts it in hand", () =>
            {
                Log("the pad kept a layout, named it and used it");
                return !Management.IsOpen && Tool.Held == Sandbox.SavedLayouts.All[0].Layout ? null : $"open {Management.IsOpen}";
            });
            PadPress(JoyButton.B);
            Do("B puts it away", () => Tool.IsActive ? "still in hand" : null);
        }

        private Layouts.FactoryLayout FactoryCopy()
        {
            Tool.Take();
            Build.Click(From, false);
            Build.Hover(To + new CoreVector2Int(1, 0));
            Build.Release();
            return Tool.Held;
        }

        private void PadPress(JoyButton button)
        {
            Do(button + "", () => { Button(button, true); return null; });
            Do(button + " up", () => { Button(button, false); return null; });
            Wait(0.3);
        }

        // One push of the d-pad unless the ring is there already.
        private void PadStep(System.Func<bool> there, JoyButton way)
        {
            Do(way + "", () => { if (!there()) { Button(way, true); } return null; });
            Do(way + " up", () => { Button(way, false); return null; });
            Wait(0.1);
        }

        // Where the turned copy goes: three wide, two tall, its corner one west and one south of the pointer.
        private static readonly CoreVector2Int NewLine = new CoreVector2Int(1, 5);
        private static readonly CoreVector2Int NewFrom = NewLine + new CoreVector2Int(-1, 0);
        private static readonly CoreVector2Int NewGolem = NewLine;
        private static readonly CoreVector2Int NewTo = NewLine + new CoreVector2Int(1, 0);
        private static readonly CoreVector2Int NewBoiler = NewLine + new CoreVector2Int(0, -1);
        private static readonly CoreVector2Int Third = new CoreVector2Int(-8, 5);

        private void PlanPadCopy()
        {
            void Push(JoyAxis axis, float value, int times)
            {
                for (int i = 0; i < times; i++)
                {
                    Do("the right stick", () => { Axis(axis, value); return null; });
                    Do("back", () => { Axis(axis, 0f); return null; });
                }
            }
            for (int i = 0; i <= Sandbox.Placeables.Count; i++)
            {
                Do("L1", () => { Button(JoyButton.LeftShoulder, true); return null; });
                Do("up", () => { Button(JoyButton.LeftShoulder, false); return null; });
            }
            Wait(0.3);
            Do("the copy tool, its card naming L1", () => Tool.IsCopying && Menu.HoverCardName == $"Copy a layout   [{Settings.KeyNames.PadL1}]" && Cursor.PadCell == To
                ? null : $"copying {Tool.IsCopying}, card '{Menu.HoverCardName}', cursor {Cursor.PadCell}");
            Picture("copy-pad-tool");
            Do("R2", () => { Axis(JoyAxis.TriggerRight, 1f); return null; });
            Push(JoyAxis.RightY, 1f, 2);
            Push(JoyAxis.RightX, 1f, 1);
            Wait(0.2);
            Do("the box holds the line", () => Tool.IsBoxing && Tool.InBox.Summary == "1 golem, 3 buildings" ? null : Tool.InBox?.Summary ?? "no box");
            Picture("copy-pad-box");
            Do("let go of R2", () => { Axis(JoyAxis.TriggerRight, 0f); return null; });
            Do("R1", () => { Button(JoyButton.RightShoulder, true); return null; });
            Do("turned", () => { Button(JoyButton.RightShoulder, false); return Tool.Held?.Size == new CoreVector2Int(3, 2) ? null : "holding " + (Tool.Held?.Summary ?? "nothing"); });
            Push(JoyAxis.RightX, -1f, 5);
            Wait(0.3);
            Do("a spot for it", () => Tool.Stamp.Count(StampState.Built) == 4 ? null : $"refusal '{Tool.Stamp.Refusal}' at {Cursor.PadCell}");
            Picture("copy-pad-ghost");
            Do("R2 stamps", () => { _before = Scrap; Axis(JoyAxis.TriggerRight, 1f); return null; });
            Do("built", () => { Axis(JoyAxis.TriggerRight, 0f); return Build.TryFindGolemAt(Cursor.PadCell, out _) ? null : "said '" + Build.LastStatusMessage + "'"; });
            Do("Left on the d-pad", () => { Button(JoyButton.DpadLeft, true); return null; });
            Do("taken back", () => { Button(JoyButton.DpadLeft, false); return Scrap == _before ? null : $"{_before - Scrap} Scrap short"; });
            Do("B", () => { Button(JoyButton.B, true); return null; });
            Do("put away", () =>
            {
                Button(JoyButton.B, false);
                Log("the pad copied, turned, stamped and undid the same line");
                return Build.IsBuildToolActive ? "B kept the layout" : null;
            });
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
