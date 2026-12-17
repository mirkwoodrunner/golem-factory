using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Diagnostics;
using GolemFactory.Golems;
using GolemFactory.Menus;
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
            PlanLoad();
            PlanReduced();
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
                return null;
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
