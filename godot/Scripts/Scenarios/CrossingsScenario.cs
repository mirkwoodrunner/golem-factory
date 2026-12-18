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
    /// A steam pipe under a belt (docs/crossings-design.md), with real keys, the mouse and the pad:
    /// <list type="number">
    ///   <item>Two belts laid by dragging; the ghost over one is gold for a pipe and red for a boiler.</item>
    ///   <item>One drag of the pipe crosses both, and the pipe shows at the sides of each belt.</item>
    ///   <item>A boiler on one side runs a golem on the other, the pieces under the belts drawn hot,
    ///   while Scrap rides over the crossing.</item>
    ///   <item>X and a click take the pipe and leave the belt running; Z puts it back; a sweep takes both.</item>
    ///   <item>A click with a pipe on a corner builds nothing, takes nothing and says why.</item>
    ///   <item>The pad lays a belt over a pipe.</item>
    /// </list>
    /// </summary>
    public sealed class CrossingsScenario : StepScenario
    {
        private const string Belt = "BeltPrefab";
        private const string Pipe = "SteamPipePrefab";
        private const int BeltRow = 4;
        private const int PipeColumn = -6;
        private static readonly CoreVector2Int Crossing = new CoreVector2Int(PipeColumn, BeltRow);
        private static readonly CoreVector2Int Second = new CoreVector2Int(PipeColumn, BeltRow - 1);
        private static readonly CoreVector2Int GolemCell = new CoreVector2Int(PipeColumn + 1, BeltRow - 3);

        private SandboxWorld Sandbox => WorldNode.Find(Runner).Sandbox;
        private BuildModeController Build => Sandbox.Build;
        private string _said;
        private GolemEntity _golem;

        protected override void Plan()
        {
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
                Sandbox.Interactor.Teleport(new CoreVector3(-3f, 1f, 0f));
                Build.PopupRaised += p => _said = p.Text;
                return null;
            });
            Wait(1.2);
            PlanCross();
            PlanSteam();
            PlanTakeAndUndo();
            PlanRefusal();
            PlanPad();
        }

        protected override void Cleanup()
        {
            foreach (JoyButton b in new[] { JoyButton.A, JoyButton.B })
            {
                Button(b, false);
            }
            Axis(JoyAxis.TriggerRight, 0f);
            Axis(JoyAxis.RightX, 0f);
            InputDevices.Reset();
        }

        private void PlanCross()
        {
            Drag(Belt, new CoreVector2Int(-8, BeltRow), new CoreVector2Int(-4, BeltRow));
            Drag(Belt, new CoreVector2Int(-8, BeltRow - 1), new CoreVector2Int(-4, BeltRow - 1));
            Do("a boiler over the belt", () => { Hold("BoilerPrefab"); PointAtCell(Crossing); return null; });
            Do("its ghost is red", () => Build.GhostStateFor(Crossing) == BuildGhostState.Blocked ? null : "it reads " + Build.GhostStateFor(Crossing));
            Do("the pipe over the belt", () => { Hold(Pipe); PointAtCell(Crossing); return null; });
            Wait(0.2);
            Do("its ghost is gold", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "crossings-ghost");
                return Build.GhostStateFor(Crossing) == BuildGhostState.Valid ? null : "it reads " + Build.GhostStateFor(Crossing);
            });
            Drag(Pipe, new CoreVector2Int(PipeColumn, BeltRow + 2), new CoreVector2Int(PipeColumn, BeltRow - 3));
            Do("it went under both belts, and shows at their sides", () =>
            {
                foreach (CoreVector2Int cell in new[] { Crossing, Second })
                {
                    if (At(cell, Belt) == null || At(cell, Pipe) == null)
                    {
                        return $"at {cell}: belt {At(cell, Belt) != null}, pipe {At(cell, Pipe) != null}";
                    }
                    if (View(cell, Pipe)?.SpriteName != "steam_pipe_crossing")
                    {
                        return $"the pipe at {cell} is drawn as {View(cell, Pipe)?.SpriteName}";
                    }
                }
                return At(new CoreVector2Int(PipeColumn, BeltRow - 3), Pipe) != null ? null : "the run stopped at the belts";
            });
        }

        private void PlanSteam()
        {
            Do("a boiler north of the belts, a golem south of them", () =>
            {
                CoreVector2Int boiler = new CoreVector2Int(PipeColumn, BeltRow + 3);
                Place("BoilerPrefab", boiler);
                At(boiler, "BoilerPrefab").GetPart<PlaceableBoiler>().Boiler.SetCoke(50);
                Place("DepotPrefab", GolemCell + new CoreVector2Int(0, -1));
                Place("DepotPrefab", GolemCell + new CoreVector2Int(1, 0));
                Place("DepotPrefab", GolemCell + new CoreVector2Int(0, 1));
                if (!Sandbox.StarterStation.TryConstructGolem(Sandbox.Definitions.Chassis["BrassPresser"], out _golem))
                {
                    return "no golem: " + Sandbox.StarterStation.LastRefusalReason;
                }
                AppendageActionDefinition haul = Sandbox.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Haul);
                AppendageActionDefinition push = Sandbox.Definitions.Appendages.Values.First(a => a.actionType == AppendageActionType.Push);
                LogicCoreDefinition always = Sandbox.Definitions.LogicCores.Values.First(c => c.triggerType == TriggerType.AlwaysOn);
                if (!GolemProgramWriter.TryWrite(_golem.Program, _golem.Program.chassis, always, new[] { haul, push }, new[] { ItemType.Gear, "" }, new[] { 1, 1 }))
                {
                    return "the program was refused";
                }
                _golem.SetPlacement(GolemCell, Facing.North);
                CrateAt(GolemCell + new CoreVector2Int(0, -1)).Buffer.Deposit(ItemType.Gear, 40);
                return null;
            });
            Until("steam under both belts runs it", 20, () =>
                CrateAt(GolemCell + new CoreVector2Int(0, 1)).Buffer.GetQuantity(ItemType.Gear) > 0 ? null : $"no Gear moved: {_golem.Program.State}");
            Do("Scrap on the belt", () =>
                At(new CoreVector2Int(-8, BeltRow), Belt).GetPart<PlaceableBelt>().Segment.TryEnqueue(new GolemFactory.Belts.ItemStack { ItemType = ItemType.Scrap }) ? null : "the belt took none");
            Until("it rides over the crossing", 5, () => Cargo(Crossing) > 0 ? null : "none on the crossing");
            Do("the pipes under the belts are hot", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "crossings-steam");
                return View(Crossing, Pipe).SpriteName == "steam_pipe_crossing_hot" ? null : "drawn as " + View(Crossing, Pipe).SpriteName;
            });
            Until("and on to the belt's end", 5, () => Cargo(new CoreVector2Int(-4, BeltRow)) > 0 ? null : "it never arrived");
            Do("said", () => { Log("one drag took a pipe under two belts; a boiler ran a golem on the far side while Scrap rode over"); return null; });
        }

        private void PlanTakeAndUndo()
        {
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Do("X", () => { Tap(Key.X); return null; });
            Do("click the crossing", () => { Click(OnScreen(Crossing)); return null; });
            Do("the pipe is gone, the belt stays", () => At(Crossing, Pipe) == null && At(Crossing, Belt) != null ? null : "the click took the wrong one");
            Do("the far side is cold", () => View(new CoreVector2Int(PipeColumn, BeltRow - 2), Pipe).SpriteName.EndsWith("_hot") ? "still drawn hot" : null);
            Do("Z", () => { Tap(Key.Z); return null; });
            Do("the pipe is back under it", () => At(Crossing, Pipe) != null && At(Crossing, Belt) != null ? null : "undo didn't put it back");
            Do("sweep: press on the crossing", () => { PointAtCell(Crossing); Mouse(Crossing, true); return null; });
            Do("to the belt's end", () => { PointAtCell(new CoreVector2Int(-4, BeltRow)); return null; });
            Do("let go", () => { Mouse(new CoreVector2Int(-4, BeltRow), false); return null; });
            Do("both are gone", () => At(Crossing, Pipe) == null && At(Crossing, Belt) == null ? null : "the sweep left one of them");
            Do("Z again", () => { Tap(Key.Z); return null; });
            Do("both are back", () =>
            {
                Log("the bar took the pipe, then a sweep took both, and Z put back each");
                return At(Crossing, Pipe) != null && At(Crossing, Belt) != null && At(Crossing, Belt).Facing == Facing.East ? null : "undo left one out";
            });
            Do("the bar away", () => { Tap(Key.Escape); return null; });
        }

        private void PlanRefusal()
        {
            CoreVector2Int corner = new CoreVector2Int(-1, 5);
            Do("a belt that turns", () =>
            {
                Hold(Belt);
                Build.Click(corner + new CoreVector2Int(-1, 0), false);
                Build.Hover(corner);
                Build.Hover(corner + new CoreVector2Int(0, -1));
                Build.Release();
                Hold(Pipe);
                _said = null;
                return null;
            });
            Do("click its corner with a pipe", () => { Click(OnScreen(corner)); return null; });
            Do("nothing built, nothing taken, and why", () =>
                At(corner, Pipe) != null || At(corner, Belt) == null ? "the click changed the corner"
                : _said == "can't cross a corner" ? null : "said '" + _said + "'");
            Wait(0.1);
            Do("picture: refused", () => { ScenarioCapture.Shot(Runner.GetViewport(), "crossings-refused"); Tap(Key.Escape); return null; });
        }

        private void PlanPad()
        {
            CoreVector2Int stand = new CoreVector2Int(0, 2);
            Do("a pipe two tiles ahead of the Artificer, a belt in hand facing east", () =>
            {
                Sandbox.Interactor.Teleport(new CoreVector3(stand.x, stand.y, 0f));
                for (int y = -1; y <= 1; y++)
                {
                    Place(Pipe, stand + new CoreVector2Int(2, y));
                }
                Button(JoyButton.A, true); // any pad event hands the cursor over
                return null;
            });
            Do("A up", () => { Button(JoyButton.A, false); Hold(Belt); return null; });
            Until("the stick brings the cursor west of the pipe", 4, () =>
            {
                Axis(JoyAxis.RightX, 0f);
                Axis(JoyAxis.RightY, 0f);
                CoreVector2Int d = stand + new CoreVector2Int(1, 0) - Cursor.PadCell;
                if (d.x == 0 && d.y == 0)
                {
                    return null;
                }
                Axis(d.x != 0 ? JoyAxis.RightX : JoyAxis.RightY, d.x != 0 ? System.Math.Sign(d.x) : -System.Math.Sign(d.y));
                return $"cursor at {Cursor.PadCell}";
            });
            Do("hold RT", () => { Axis(JoyAxis.TriggerRight, 1f); return null; });
            Until("step east across the pipe", 4, () =>
            {
                bool there = Cursor.PadCell.x >= stand.x + 3;
                Axis(JoyAxis.RightX, there ? 0f : 1f);
                return there ? null : $"cursor at {Cursor.PadCell}";
            });
            Do("let go", () => { Axis(JoyAxis.TriggerRight, 0f); return null; });
            Do("the belt crosses it", () =>
            {
                CoreVector2Int cell = stand + new CoreVector2Int(2, 0);
                if (At(cell, Belt) == null || At(cell, Pipe) == null || At(cell + new CoreVector2Int(1, 0), Belt) == null)
                {
                    return $"at {cell}: belt {At(cell, Belt) != null}, pipe {At(cell, Pipe) != null}; {Build.LastStatusMessage}";
                }
                Log("the pad laid a belt over a pipe");
                return View(cell, Pipe).SpriteName.StartsWith("steam_pipe_crossing") ? null : "drawn as " + View(cell, Pipe).SpriteName;
            });
        }

        // --- Helpers ----------------------------------------------------------------------------

        private BuildCursorNode Cursor => Tree.Root.FindChildren("*", "Node2D", true, false).OfType<BuildCursorNode>().First();

        private PlaceableBuilding At(CoreVector2Int cell, string key) =>
            Build.Buildings.FirstOrDefault(b => !b.IsRemoved && b.Cell == cell && b.PrefabKey == key);

        private BuildingView View(CoreVector2Int cell, string key) =>
            Tree.Root.FindChildren("*", "Node2D", true, false).OfType<BuildingView>().FirstOrDefault(v => v.Building == At(cell, key));

        private ICrate CrateAt(CoreVector2Int cell) => At(cell, "DepotPrefab").GetPart<ICrate>();

        private int Cargo(CoreVector2Int cell) => At(cell, Belt).GetPart<PlaceableBelt>().Segment.Items.Count;

        private void Hold(string key) => Build.SetActivePrefab(Sandbox.Placeables.First(p => p.Key == key).Prefab);

        private void Place(string key, CoreVector2Int cell)
        {
            Hold(key);
            Build.PlaceOrRemove(cell);
            Build.CancelPlacement();
        }

        private void Drag(string key, CoreVector2Int from, CoreVector2Int to)
        {
            Do($"{key}: press at {from}", () => { Hold(key); PointAtCell(from); Mouse(from, true); return null; });
            Do($"drag to {to}", () => { PointAtCell(to); return null; });
            Do("let go there", () => { Mouse(to, false); return null; });
        }

        private Vector2 OnScreen(CoreVector2Int cell) =>
            Runner.GetViewport().GetCanvasTransform() * GridConversions.CellToWorld(cell);

        private void PointAtCell(CoreVector2Int cell) => PointAt(OnScreen(cell));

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
