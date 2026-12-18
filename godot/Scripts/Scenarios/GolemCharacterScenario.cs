using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Buildings;
using GolemFactory.Diagnostics;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Menus;
using GolemFactory.Player;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// Golems with character (docs/golem-character-design.md), on <see cref="StreetFixture"/>'s street with one of every chassis
    /// beside it:
    ///
    /// <list type="bullet">
    ///   <item>One that waits, and each chassis with no program, has its habit. The Presser's sigh puffs from its chimney.</item>
    ///   <item>The stuck and the dark stand dead still all the while, and one at work has no habit.</item>
    ///   <item>Walked past, each of the row blinks, hops and chirps in turn, in its own voice, and not again on the way back.
    ///   One that's stuck and one with no steam say nothing.</item>
    ///   <item>One given its first program at the Workbench greets as the screen closes.</item>
    ///   <item>Its card, the Workbench and the Overview say what it has done; a stuck one's card doesn't; a click on the
    ///   Overview's hardest worker goes to it; and a load keeps it all.</item>
    ///   <item>After a load, no two breathe and blink together.</item>
    ///   <item>With Reduced motion nothing sways, and eyes still blink.</item>
    /// </list>
    /// </summary>
    public sealed class GolemCharacterScenario : StreetFixture
    {
        // Long enough for every golem's next habit, and the dwell before it.
        private const double Watched = GolemHabits.GapMost * 1.15 + GolemHabits.Seconds + 2.0;

        private sealed class Seen
        {
            public float Shift, Forward, Lift, Skew, MinScale = 1f;
            public int Habits;
            public bool Was, Blinked;
        }

        private readonly Dictionary<GolemEntity, Seen> _seen = new Dictionary<GolemEntity, Seen>();
        private readonly Dictionary<string, GolemEntity> _row = new Dictionary<string, GolemEntity>();

        private void Watch(IEnumerable<GolemEntity> golems)
        {
            foreach (GolemEntity golem in golems)
            {
                GolemNode node = NodeOf(golem);
                if (!_seen.TryGetValue(golem, out Seen seen))
                {
                    _seen[golem] = seen = new Seen();
                }
                Vector2 at = node.DrawnOffset / GridConversions.CellPixels;
                seen.Forward = Math.Max(seen.Forward, Math.Abs(at.X));
                seen.Lift = Math.Max(seen.Lift, -at.Y);
                seen.Skew = Math.Max(seen.Skew, Math.Abs(node.DrawnSkew));
                seen.MinScale = Math.Min(seen.MinScale, node.DrawnScale.Y);
                bool now = node.DrawnHabit != GolemHabits.Habit.None;
                seen.Habits += now && !seen.Was ? 1 : 0;
                seen.Was = now;
                seen.Blinked |= node.DrawnFrame.State == GolemFrameState.Idle;
            }
        }

        private IEnumerable<GolemEntity> Golems => new[] { P, N, X, W }.Concat(_row.Values);

        private string Moved(GolemEntity golem)
        {
            Seen s = _seen[golem];
            return $"{s.Habits} habits, x {s.Forward:0.000}, lift {s.Lift:0.000}, skew {s.Skew:0.000}, scale {s.MinScale:0.00}";
        }

        // The boiler puffs too, so the sigh's own is the one over the Presser's chimney.
        private bool _puffed;

        private void WatchTheChimney()
        {
            GolemNode presser = NodeOf(_row["BrassPresser"]);
            Vector2 top = presser.GlobalPosition + new Vector2(GolemHabits.Chimney(presser.Entity.Facing).x, -GolemHabits.Chimney(presser.Entity.Facing).y);
            _puffed |= presser.DrawnHabit == GolemHabits.Habit.Sigh && FxLayer.Find(Tree.Root).GetChildren().OfType<Sprite2D>()
                .Any(s => s.Visible && s.GlobalPosition.DistanceTo(top) < 12f);
        }

        protected override void Plan()
        {
            Do("one of each chassis, with no program, and the stuck and the dark", () =>
            {
                int x = -7;
                foreach (string chassis in World.Definitions.Chassis.Keys.OrderBy(k => k))
                {
                    EndgameLoad.Grant(World, World.Definitions.Chassis[chassis].cost); // some cost more than a pack holds
                    GolemEntity golem = Build(chassis);
                    golem.SetPlacement(new CoreVector2Int(x, 5), Facing.East);
                    _row[chassis] = golem;
                    x += 2;
                }
                (World.WorkbenchScreen as WorkbenchScreen)?.Close();
                ProgramTheStuck();
                Stand(-11f, 6.5f); // out of reach of them all, so no prompt is in the frames
                return null;
            });
            Until("P waits, N is stuck, X is dark", 5, () =>
                Is(NodeOf(P), GolemMood.Waiting) ?? Is(NodeOf(N), GolemMood.Stalled) ?? Is(NodeOf(X), GolemMood.Starved));
            Wait(1); // the jolt of stopping is over
            Until("every golem's habit comes round", Watched, () => { Watch(Golems); WatchTheChimney(); return "watching"; }, mayTimeOut: true);
            Do("each chassis did its own", () =>
            {
                foreach ((string chassis, GolemEntity golem) in _row)
                {
                    Seen s = _seen[golem];
                    bool ok = s.Habits >= 1 && GolemHabits.HabitOf(chassis) switch
                    {
                        GolemHabits.Habit.LookRound => s.Skew > 0.1f,
                        GolemHabits.Habit.Sigh => s.MinScale < 0.94f,
                        GolemHabits.Habit.Roll => s.Forward > 0.08f,
                        GolemHabits.Habit.Shiver => s.Forward is > 0.02f and < 0.05f,
                        _ => s.Lift > 0.12f,
                    };
                    if (!ok)
                    {
                        return $"{chassis}: {Moved(golem)}";
                    }
                }
                Log.Add("habits: " + string.Join(", ", _row.Select(r => $"{r.Key} {_seen[r.Value].Habits}")));
                return _seen[P].Habits >= 1 && _seen[P].Skew > 0.1f ? null : $"the waiting Scavenger: {Moved(P)}";
            });
            Do("the sigh puffed", () => _puffed ? null : "no puff over the chimney");
            Do("the stuck and the dark stood dead still, and one at work has no habit", () =>
            {
                foreach (GolemEntity golem in new[] { N, X })
                {
                    Seen s = _seen[golem];
                    if (s.Habits > 0 || s.Forward > 0f || s.Lift > 0f || s.Skew > 0f || s.MinScale < 1f)
                    {
                        return $"{golem.Mood}: {Moved(golem)}";
                    }
                }
                return _seen[W].Habits == 0 ? null : $"W at work: {Moved(W)}";
            });
            PlanGreetings();
            PlanFirstProgram();
            PlanRecord();
            PlanLoad();
            PlanReduced();
            PlanReducedGreeting();
        }

        // --- The greeting (§2) -----------------------------------------------------------------

        private readonly List<string> _voices = new List<string>();
        private readonly Dictionary<GolemEntity, (float Lift, int Blinks, bool Lit)> _hops = new Dictionary<GolemEntity, (float, int, bool)>();

        private void Hold(Key key, bool down) =>
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });

        private int Chirps(string chassis) => World.Audio.Requested(GolemGreetings.VoiceOf(chassis));

        private int AllChirps => World.Definitions.Chassis.Keys.Sum(Chirps);

        private void WatchTheHops(IEnumerable<GolemEntity> golems)
        {
            foreach (GolemEntity golem in golems)
            {
                if (World.Greetings.AgeOf(golem) < 0f)
                {
                    continue;
                }
                GolemNode node = NodeOf(golem);
                _hops.TryGetValue(golem, out (float Lift, int Blinks, bool Lit) seen);
                bool lit = node.DrawnFrame.State == GolemFrameState.Idle;
                _hops[golem] = (Math.Max(seen.Lift, -node.DrawnOffset.Y / GridConversions.CellPixels), seen.Blinks + (lit && !seen.Lit ? 1 : 0), lit);
            }
        }

        private void PlanGreetings()
        {
            int before = 0;
            Do("walk along the row", () =>
            {
                World.Greetings.Chirped += (golem, voice) => _voices.Add(voice);
                Stand(-11f, 4f);
                before = World.Greetings.Begun;
                Hold(Key.D, true);
                return null;
            });
            Until("past the last", 8, () =>
            {
                WatchTheHops(_row.Values);
                return Player.Position.X / GridConversions.CellPixels > 4f ? null : $"at x {Player.Position.X / GridConversions.CellPixels:0.0}";
            });
            Do("stop", () => { Hold(Key.D, false); return null; });
            Do("each said hello, in turn", () =>
            {
                var wanted = _row.Keys.Select(GolemGreetings.VoiceOf).ToList(); // the row's order, west to east
                if (!_voices.SequenceEqual(wanted))
                {
                    return "heard " + string.Join(", ", _voices);
                }
                foreach ((string chassis, GolemEntity golem) in _row)
                {
                    if (!_hops.TryGetValue(golem, out (float Lift, int Blinks, bool Lit) seen) || seen.Lift < GolemGreetings.HopLift * 0.8f || seen.Blinks != 2)
                    {
                        return $"{chassis}: lift {seen.Lift:0.00}, {seen.Blinks} blinks";
                    }
                    if (Chirps(chassis) != 1)
                    {
                        return $"{chassis}: {Chirps(chassis)} chirps asked for";
                    }
                }
                Log.Add("walked past, five greeted in turn");
                return null;
            });
            Do("and back", () => { Hold(Key.A, true); return null; });
            Until("past the first", 8, () => Player.Position.X / GridConversions.CellPixels < -10f ? null : "walking");
            Do("nobody twice", () =>
            {
                Hold(Key.A, false);
                return World.Greetings.Begun == before + 5 ? null : $"{World.Greetings.Begun - before} greetings";
            });
            foreach ((string name, Func<GolemEntity> golem) in new (string, Func<GolemEntity>)[] { ("stuck", () => N), ("dark", () => X) })
            {
                Do($"walk up to the {name}", () =>
                {
                    before = World.Greetings.Begun;
                    Stand(golem().Cell.x, golem().Cell.y - 5f);
                    Hold(Key.W, true);
                    return null;
                });
                Until("beside it", 5, () => Math.Abs(golem().Cell.y - 1.2f + Player.Position.Y / GridConversions.CellPixels) < 0.3f ? null : $"at y {-Player.Position.Y / GridConversions.CellPixels:0.0}");
                Do("stay", () => { Hold(Key.W, false); return null; });
                Wait(GolemGreetings.PatienceSeconds + 1.0);
                Do($"the {name} says nothing", () => World.Greetings.Begun == before ? null : "it greeted");
            }
        }

        private void PlanFirstProgram()
        {
            int before = 0;
            WorkbenchScreen Screen() => World.WorkbenchScreen as WorkbenchScreen;
            Do("to one with no program, between two crates", () =>
            {
                Feed(Place<PlaceableDepot>("DepotPrefab", 5, -1), ItemType.Scrap, 20);
                Place<PlaceableDepot>("DepotPrefab", 7, -1);
                H.SetPlacement(new CoreVector2Int(6, -1), Facing.East); // away from the starter station, which E would open
                Stand(6f, -2.2f);
                return null;
            });
            Wait(0.5);
            Do("E at it", () => { before = AllChirps; Tap(Key.E); return null; });
            Until("the Workbench is open on it", 3, () => Screen()?.IsOpen == true && World.Workbench.TargetGolem == H ? null : $"open {Screen()?.IsOpen} on {World.Workbench.TargetGolem?.GolemId}, the pick was {World.Interactor.CurrentPick.Kind}");
            Do("a card, and the lever by mouse", () =>
            {
                // A fresh golem's draft has the default core already. What drags do is the workbench scenario's.
                World.Workbench.HandleDrop(WorkbenchCardRef.FromVault(World.Definitions.Appendages["HaulScrap"]), WorkbenchZone.Socket(0));
                Click(Screen().Lever);
                return null;
            });
            Wait(GolemGreetings.PatienceSeconds + 1.0); // long enough to have given up on a gap and spoken
            Do("programmed, and not a word behind the screen", () =>
                !H.HasRunnableProgram ? "no program: " + World.Workbench.StatusText : AllChirps == before ? null : "it chirped behind the Workbench");
            Do("close it", () => { Tap(Key.Escape); return null; });
            Until("it says hello", 4, () => AllChirps == before + 1 ? null : $"{AllChirps - before} chirps, {H.Mood}");
            Do("alive", () => { Log.Add("a first program is greeted as the Workbench closes"); return null; });
        }

        private void Click(Control control)
        {
            PointAt(control.GetGlobalRect().GetCenter());
            Vector2 at = control.GetGlobalRect().GetCenter() * Tree.Root.ContentScaleFactor; // an event is in the window's pixels
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
            }
        }

        // --- The record (§3) ---------------------------------------------------------------------

        private string _line;

        private void PlanRecord()
        {
            GolemHoverNode Hover() => Tree.Root.FindChild("GolemHover", true, false) as GolemHoverNode;
            WorkbenchScreen Bench() => World.WorkbenchScreen as WorkbenchScreen;
            ManagementScreen Management() => Tree.Root.FindChild("Management", true, false) as ManagementScreen;
            string Card(GolemEntity golem) => Hover()?.CardVisible == true && Hover().Hovered == golem ? Hover().CardText : null;

            Do("one that pushes what it hauls", () =>
            {
                H.Program.TryAddAppendage(World.Definitions.Appendages["PushOutput"]);
                return null;
            });
            Until("it has moved some", 8, () => H.Record.Moved >= 10 ? null : $"{H.Record.Moved} moved, {H.Mood}");
            Do("point at it", () => { Stand(9f, -4f); PointAtCell(H.Cell); return null; });
            Until("its card says so", 3, () =>
            {
                string line = GolemRecordText.Line(H.Record, World.Today);
                return Card(H)?.EndsWith("\n" + line) == true && line.StartsWith("In service since today · ") && line.EndsWith(" goods moved") ? null : $"card '{Card(H)}', line '{line}'";
            });
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "record-card"); return null; });
            Do("point at the stuck", () => { PointAtCell(N.Cell); return null; });
            Until("its card is for the fix", 3, () => Card(N) == null ? "no card" : Card(N).Contains("In service") ? Card(N) : null);

            Do("to the Workbench", () => { PointAt(new Vector2(5f, 400f)); Stand(H.Cell.x, H.Cell.y - 1.2f); return null; });
            Wait(0.3);
            Do("E at it", () => { Tap(Key.E); return null; });
            Until("under its picture too", 3, () =>
            {
                string lines = GolemRecordText.Service(H.Record, World.Today) + "\n" + GolemRecordText.Work(H.Record);
                return Bench()?.IsOpen == true && Bench().RecordText == lines ? null : $"'{Bench()?.RecordText}', wanted '{lines}'";
            });
            long then = 0;
            Do("note it", () => { ScenarioCapture.Shot(Tree.Root, "record-workbench"); then = H.Record.Total; return null; });
            Until("and it counts on behind the screen", 8, () =>
                H.Record.Total > then && Bench().RecordText.EndsWith("\n" + GolemRecordText.Work(H.Record)) ? null : $"{then} -> {H.Record.Total}, '{Bench().RecordText}'");
            PlanName(Bench);
            Do("close it", () => { Tap(Key.Escape); return null; });
            Wait(0.3);

            Do("Tab", () => { Tap(Key.Tab); return null; });
            Until("Management is open", 2, () => Management()?.IsOpen == true ? null : "not open");
            Do("the Overview", () => { Click(Management().TabButtons[ManagementTab.Overview]); return null; });
            Until("it names the hardest worker, by its name", 2, () =>
                World.HardestWorker == H && Management().Overview.HardestText == GolemRecordText.HardestLine(H) && Management().Overview.HardestText.StartsWith("Hardest worker: Bessie #")
                    ? null : $"'{Management().Overview.HardestText}'");
            Do("click it", () => { ScenarioCapture.Shot(Tree.Root, "record-overview"); Click(Management().Overview.HardestButton); return null; });
            Until("the camera is on it", 2, () =>
                !Management().IsOpen && World.Camera.Focus == CameraFocus.Alert && World.Camera.AlertGolemId == H.GolemId ? null : $"{World.Camera.Focus} {World.Camera.AlertGolemId}");
            Do("point at it", () => { PointAtCell(H.Cell); return null; });
            Until("its card is titled by its name", 3, () =>
                Card(H)?.StartsWith($"Bessie {GolemNames.NumberMark(H)} · Clockwork Scavenger\n") == true ? null : $"card '{Card(H)}'");
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "name-card"); return null; });
            Do("remember", () =>
            {
                World.Clock.Pause();
                _line = GolemRecordText.Line(H.Record, World.Today) + " · " + GolemNames.Short(H);
                Log.Add("a record: " + _line);
                return null;
            });
        }

        // --- The name (§4) -----------------------------------------------------------------------

        private void PlanName(Func<WorkbenchScreen> bench)
        {
            Vector2 stood = default;
            Do("click the name plate", () =>
            {
                stood = Player.GlobalPosition;
                return bench().NameField.Visible && bench().NameField.Text == "" && bench().NameField.PlaceholderText == "Name it"
                    ? Do(() => Click(bench().NameField)) : $"the plate: visible {bench().NameField.Visible}, '{bench().NameField.Text}'";
            });
            Until("it takes the keys", 1, () => bench().NameField.HasFocus() ? null : "not focused");
            Do("type Bessie: E and S only type", () => { Type("Bessie"); return null; });
            Wait(0.2);
            Do("Enter", () => { Type("\n"); return null; });
            Until("it's called Bessie at once, everywhere", 1, () =>
            {
                string number = GolemNames.NumberMark(H);
                if (H.Record.Name != "Bessie" || bench().NameField.HasFocus() || !bench().IsOpen)
                {
                    return $"named '{H.Record.Name}', focused {bench().NameField.HasFocus()}, open {bench().IsOpen}";
                }
                if (Player.GlobalPosition.DistanceTo(stood) > 1f)
                {
                    return "the player walked while typing";
                }
                return World.Workbench.TargetHeader.EndsWith("Bessie " + number) && World.Workbench.ChassisNameLine == "Clockwork Scavenger " + number
                    ? null : $"'{World.Workbench.TargetHeader}', '{World.Workbench.ChassisNameLine}'";
            });
            Do("capture", () => { ScenarioCapture.Shot(Tree.Root, "name-workbench"); return null; });
            Do("again, then Escape", () => { Click(bench().NameField); return null; });
            Until("focused", 1, () => bench().NameField.HasFocus() ? null : "not focused");
            Do("type Pip", () => { Type("Pip"); return null; });
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("Escape took it back, and the bench stays", 1, () =>
                H.Record.Name == "Bessie" && bench().NameField.Text == "Bessie" && !bench().NameField.HasFocus() && bench().IsOpen
                    ? null : $"'{H.Record.Name}', field '{bench().NameField.Text}', open {bench().IsOpen}");
            Do("the die", () => { Click(bench().NameDie); return null; });
            Until("it rolled a name", 1, () =>
                H.Record.Name != "Bessie" && GolemNaming.Names.Contains(H.Record.Name) && bench().NameField.Text == H.Record.Name ? null : $"'{H.Record.Name}'");
            Do("type Bessie back", () => { Click(bench().NameField); return null; });
            Until("focused again", 1, () => bench().NameField.HasFocus() ? null : "not focused");
            Do("Bessie, kept by a click away", () => { Type("Bessie"); return null; });
            Do("click the blueprint", () => { Click(bench().NameDie.GetParent<Control>()); return null; });
            Until("kept", 1, () => H.Record.Name == "Bessie" && !bench().NameField.HasFocus() ? null : $"'{H.Record.Name}'");
        }

        private static string Do(Action action)
        {
            action();
            return null;
        }

        /// <summary>Keys as typed: each down and up, with its letter; "\n" is Enter.</summary>
        private static void Type(string text)
        {
            foreach (char c in text)
            {
                Key key = c == '\n' ? Key.Enter : (Key)char.ToUpperInvariant(c);
                foreach (bool down in new[] { true, false })
                {
                    Input.ParseInputEvent(new InputEventKey
                    {
                        Keycode = key, PhysicalKeycode = key, Unicode = c == '\n' ? 0 : c, Pressed = down,
                        ShiftPressed = char.IsUpper(c),
                    });
                }
            }
        }

        private void PlanReducedGreeting()
        {
            int before = 0;
            GolemEntity first = null;
            Do("Reduced motion, another visit", () =>
            {
                World.Motion.Reduced = true;
                _hops.Clear();
                first = GolemNode.All.Select(n => n.Entity).First(g => g.Cell.x == -7 && g.Cell.y == 5);
                before = AllChirps;
                Stand(-11f, 2f);
                return null;
            });
            Wait(0.5);
            Do("walk up", () => { Stand(-7f, 3.8f); return null; });
            Until("it blinks and chirps, and stays on the floor", 2, () => { WatchTheHops(new[] { first }); return "watching"; }, mayTimeOut: true);
            Do("no hop", () =>
            {
                World.Motion.Reduced = false;
                return !_hops.TryGetValue(first, out (float Lift, int Blinks, bool Lit) seen) ? "no greeting" : seen.Lift > 0f ? $"it hopped {seen.Lift:0.00}"
                    : seen.Blinks != 2 ? $"{seen.Blinks} blinks" : AllChirps != before + 1 ? $"{AllChirps - before} chirps" : null;
            });
        }

        private void PlanLoad()
        {
            int frames = 0, together = 0;
            Do("save, and load", () =>
            {
                ScenarioSaves.Clear();
                string path = SaveSlots.PathIn(SavePaths.Folder, "slot-1");
                World.SaveTo(path);
                World.LoadFrom(path);
                ScenarioSaves.Clear();
                GolemEntity again = World.Golems.First(g => g.GolemId == H.GolemId);
                string line = GolemRecordText.Line(again.Record, World.Today) + " · " + GolemNames.Short(again);
                World.Clock.Play();
                return line == _line ? null : $"the record was '{_line}', loaded '{line}'";
            });
            Wait(0.5);
            Until("they blink, each in its own time", 8, () =>
            {
                var nodes = GolemNode.All.Where(n => GolemHabits.Has(n.DrawnMood)).ToList();
                int lit = nodes.Count(n => n.DrawnFrame.State == GolemFrameState.Idle);
                frames++;
                together += nodes.Count < 5 || lit == nodes.Count ? 1 : 0;
                return "watching";
            }, mayTimeOut: true);
            Do("never all at once", () =>
            {
                var lifts = GolemNode.All.Where(n => GolemHabits.Has(n.DrawnMood)).Select(n => n.DrawnOffset.Y).ToList();
                return together > 0 ? $"together in {together} of {frames} frames"
                    : lifts.Max() - lifts.Min() < 0.5f ? $"all breathing as one, {lifts.Min():0.00} to {lifts.Max():0.00}" : null;
            });
        }

        private void PlanReduced()
        {
            Do("Reduced motion", () => { World.Motion.Reduced = true; _seen.Clear(); return null; });
            Wait(0.1);
            Until("a habit's time passes", Watched, () => { Watch(GolemNode.All.Select(n => n.Entity)); return "watching"; }, mayTimeOut: true);
            Do("nothing swayed, and eyes blinked", () =>
            {
                World.Motion.Reduced = false;
                GolemEntity swayed = _seen.Keys.FirstOrDefault(g => _seen[g].Habits > 0 || _seen[g].Forward > 0f || _seen[g].Lift > 0f || _seen[g].Skew > 0f);
                return swayed != null ? $"{swayed.Program.chassis?.name}: {Moved(swayed)}"
                    : _seen.Count(s => s.Value.Blinked) < 5 ? "eyes stopped blinking" : null;
            });
        }
    }
}
