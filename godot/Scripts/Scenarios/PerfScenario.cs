using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using GolemFactory.Diagnostics;
using GolemFactory.Events;
using GolemFactory.Golems;
using GolemFactory.Simulation;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The endgame profile (docs/performance-report-template.md §4): Core's
    /// <see cref="EndgameLoad"/> builds about 96 golems, 500 belt items and 12 boilers into the
    /// Sandbox, and the scenario times six phases of 1,200 frames, each after a 120-frame
    /// warm-up: <c>flowing-1x</c>, <c>flowing-4x</c>, <c>starved</c> (every crate emptied),
    /// <c>hover</c> (starved, the pointer on a waiting golem), <c>unlit</c> (flowing, the room's
    /// tint and every light off) and <c>no-draw</c> (flowing, the world's drawing hidden). Frame time is wall time between this node's frames; Core's
    /// sections come from <see cref="SandboxWorld.Perf"/>; the renderer's from Godot's monitors.
    ///
    /// <para>
    /// Windowed, every phase but <c>no-draw</c> must hold p95 ≤ 16.6 ms and max ≤ 33.3 ms, and
    /// the lighting (<c>flowing-1x</c>'s median render CPU less <c>unlit</c>'s) at most 1.0 ms
    /// (art-pipeline-design.md §6.3).
    /// Headless there is no renderer, so it judges only Core's share: p95 ≤ 6 ms. One line per
    /// phase is printed, and a filled copy of the report's tables goes to
    /// <c>user://perf-report.md</c>. Nothing touches the player's save.
    /// </para>
    ///
    /// <para>
    /// Either way, a frame may make only so much garbage (<see cref="GarbageBudgetKb"/>) and so
    /// many engine objects (<see cref="EngineObjectsBudget"/>). Collecting them stops the game,
    /// and the engine objects, which .NET has to finalize, decide for how long
    /// (docs/performance-report-endless.md, "Spikes"). A slow PC makes no more of either, so a
    /// headless run judges both.
    /// </para>
    /// </summary>
    public sealed class PerfScenario : IScenario
    {
        public const int WarmupFrames = 120;
        public const int MeasureFrames = 1200;
        public const double LightingRenderBudget = 1.0;
        private const int StarveFramesMax = 1200;

        private const double FrameP95Budget = 16.6, FrameMaxBudget = 33.3, CoreP95Budget = 6.0;
        /// <summary>The worst frame of stamping or undoing the largest layout, 221 pieces, and of the new golems' first tick.</summary>
        private const double StampFrameBudget = 50.0;
        private const double GarbageBudgetKb = 40.0, EngineObjectsBudget = 4.0;

        private sealed class Phase
        {
            public string Name;
            public Action Enter;
            public int Frames;
            public readonly FrameTimeStats FrameMs = new FrameTimeStats(MeasureFrames);
            public readonly FrameTimeStats CoreMs = new FrameTimeStats(MeasureFrames);
            public readonly FrameTimeStats RenderCpu = new FrameTimeStats(MeasureFrames);
            public readonly FrameTimeStats RenderGpu = new FrameTimeStats(MeasureFrames);
            public readonly FrameTimeStats ProcessMs = new FrameTimeStats(MeasureFrames);
            public double Draws, Objects, Nodes, GarbageKb, EngineObjects;
            public double? OtherCores;
            public int Golems, BeltItems, Stalled, Waiting;
            public readonly Dictionary<string, (long calls, double p50, double p95, double max, double callsP95, double framesP95)> Sections =
                new Dictionary<string, (long, double, double, double, double, double)>();
            public readonly Dictionary<string, (int count, double p50, double p95, double max)> PerCall =
                new Dictionary<string, (int, double, double, double)>();
        }

        private SceneTree _tree;
        private Viewport _viewport;
        private SandboxWorld _world;
        private PlayerNode _player;
        private EndgameLoadResult _load;
        private PerfSampler _perf;
        private readonly List<Phase> _phases = new List<Phase>();
        private int _phase = -1;
        private int _frame;
        private ulong _lastUsec;
        private bool _headless;
        private string _failure;
        private GolemEntity _hovered;
        private Func<Vector2> _pointer;
        private int _starveWait;

        /// <summary>
        /// <c>-- --scenario perf --perf-load=endless</c>: the larger load endless play is measured
        /// at (docs/endless-design.md §4), its report written to <c>user://perf-report-endless.md</c>.
        /// </summary>
        public static bool Endless => OS.GetCmdlineUserArgs().Contains("--perf-load=endless");

        /// <summary><c>--perf-no-skip</c>: off-screen nodes draw as if on screen, to measure what skipping saves.</summary>
        public static bool NoSkip => OS.GetCmdlineUserArgs().Contains("--perf-no-skip");

        /// <summary>
        /// <c>--perf-dressed</c>: every plot in the city dressed (docs/city-dressing-design.md §0.10)
        /// through every phase, and two more at the farthest zoom over the street and the square,
        /// dressed and then bare at midnight, for what the pieces and their lamps cost.
        /// </summary>
        public static bool Dressed => OS.GetCmdlineUserArgs().Contains("--perf-dressed");

        /// <summary><c>--perf-gc</c>: a line for every garbage collection, with its pause and what it had to do.</summary>
        public static bool LogCollections => OS.GetCmdlineUserArgs().Contains("--perf-gc");

        // A frame over the max budget is logged (at most this many a phase) with what it spent.
        private const int SpikesLogged = 4;
        private int _spikes;

        /// <summary><c>--perf-golems=N</c>: a load of N golems in the endgame's proportions (<see cref="EndgameLoadSpec.ForGolems"/>).</summary>
        public static int? Golems
        {
            get
            {
                string arg = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--perf-golems="));
                return arg != null && int.TryParse(arg.Substring("--perf-golems=".Length), out int n) ? n : (int?)null;
            }
        }

        public void Begin(ScenarioRunner runner)
        {
            _tree = runner.GetTree();
            _viewport = runner.GetViewport();
            _world = runner.World.Sandbox;
            _player = _tree.Root.FindChild("Player", true, false) as PlayerNode;
            _headless = DisplayServer.GetName() == "headless";

            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
            RenderingServer.ViewportSetMeasureRenderTime(_viewport.GetViewportRid(), true);

            try
            {
                _load = EndgameLoad.Build(_world, Golems is int n ? EndgameLoadSpec.ForGolems(n) : Endless ? EndgameLoadSpec.Endless : null);
            }
            catch (Exception e)
            {
                _failure = "load: " + e.Message;
                return;
            }
            ViewRect.Enabled = !NoSkip;
            _perf = new PerfSampler();
            _world.Perf = _perf;
            NodePerf.Sampler = _perf;
            _player.TeleportTo(Standing);

            _phases.Add(new Phase { Name = "flowing-1x", Enter = () => Flowing(1f) });
            _phases.Add(new Phase { Name = "flowing-4x", Enter = () => Flowing(ClockReadout.SpeedPresets.Max()) });
            _phases.Add(new Phase { Name = "starved", Enter = Starve });
            _phases.Add(new Phase { Name = "hover", Enter = HoverAWaitingGolem });
            _phases.Add(new Phase { Name = "unlit", Enter = () => { Flowing(1f); Light(false); } });
            _phases.Add(new Phase { Name = "no-draw", Enter = () => { Flowing(1f); Light(true); DrawWorld(false); } });
            // The farthest zoom, the most of the factory on screen at once: what bounds the golem
            // cap once off-screen nodes skip their presentation (docs/region-design.md §4).
            _phases.Add(new Phase { Name = "flowing-far", Enter = () => { DrawWorld(true); Flowing(1f); ZoomFarthest(); } });
            // The copy tool with the largest layout in hand, moved over the factory, then stamped and undone.
            _phases.Add(new Phase { Name = "layout", Enter = () => { _player.TeleportTo(Standing); HoldLayout(); } });
            // The same layout as outlines, the player among them, then built by one E and undone.
            _phases.Add(new Phase { Name = "outlines", Enter = OutlineLayout });
            if (Dressed)
            {
                Dress(true);
                _phases.Add(new Phase { Name = "city-dressed", Enter = () => OverTheCity(true) });
                _phases.Add(new Phase { Name = "city-bare", Enter = () => OverTheCity(false) });
                _phases.Add(new Phase { Name = "finale", Enter = TheFinalesView });
            }
            if (OnlyPhase is string only)
            {
                _phases.RemoveAll(p => p.Name != only);
                if (_phases.Count == 0)
                {
                    _failure = "no phase called " + only;
                }
            }
        }

        /// <summary><c>--perf-phase=layout</c>: that phase alone, while working on what it measures.</summary>
        private static string OnlyPhase =>
            OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--perf-phase="))?.Substring("--perf-phase=".Length);

        // --- Phases -------------------------------------------------------------------------

        /// <summary>Where the player stands for every phase but hover: the middle of the chains, the factory filling the view.</summary>
        private static readonly CoreVector3 Standing = new CoreVector3(0f, 11.5f, 0f);

        private void Flowing(float speed)
        {
            _pointer = null;
            _player.TeleportTo(Standing);
            _world.Clock.Speed = speed;
            if (_load.Starved)
            {
                _load.Refill();
            }
        }

        private void Dress(bool dressed) => _world.Dressing.Restore(!dressed ? null : _world.Dressing.Sites.Select(
            s => new Save.DressingEntry { plot = s.Plot.name, piece = s.Kind.pieces[0].name }));

        private void OverTheCity(bool dressed)
        {
            Dress(dressed);
            _world.Sky.Restore((24 - DayCycle.FirstHour) * DayCycle.TicksPerHour, _world.Clock.CurrentTick); // the lamps are lit
            Flowing(1f);
            _player.TeleportTo(new CoreVector3(0f, -20f, 0f));
            ZoomFarthest();
        }

        private sealed class AnOpenScreen : UI.IClosableScreen
        {
            public bool IsOpen => true;
            public void Close()
            {
            }
        }

        /// <summary>
        /// The finale at its widest (docs/finale-design.md §0.9): the dressed city from its far view, every window lit, a lantern
        /// for each of the most golems there can be, and the HUD hidden as the finale's own screen hides it. Last, as the HUD stays hidden.
        /// </summary>
        private void TheFinalesView()
        {
            OverTheCity(true);
            _world.CityLights.LightRings(CityLights.Rings);
            _world.Camera.BeginFinale(ClockTower.Finale.FarSize);
            _world.Screens.Register(new AnOpenScreen());
            (_player.GetTree().GetFirstNodeInGroup(LanternLayer.GroupName) as LanternLayer).Rehearsed = 112;
        }

        private void ZoomFarthest()
        {
            while (_world.Camera.ZoomStep(-1))
            {
            }
        }

        private void Starve()
        {
            _player.TeleportTo(Standing);
            _world.Clock.Speed = 1f;
            _load.Starve();
            _starveWait = StarveFramesMax;
        }

        private void HoverAWaitingGolem()
        {
            // The waiting golem nearest where the player stands, so the view is the starved
            // phase's and only the hover differs.
            _player.TeleportTo(Standing);
            _hovered = _load.Golems
                .Where(g => g.Mood == GolemMood.Waiting)
                .OrderBy(g => Math.Abs(g.Cell.x - Standing.x) + Math.Abs(g.Cell.y - Standing.y))
                .FirstOrDefault();
            if (_hovered == null)
            {
                _failure = "hover: no waiting golem to point at";
                return;
            }
            CoreVector2Int cell = _hovered.Cell;
            _pointer = () => _viewport.GetCanvasTransform() * GridConversions.CellToWorld(cell);
        }

        private CoreVector2Int? _room;

        /// <summary>The busiest box the copy tool can draw, in hand and free, and a place it can be stamped.</summary>
        private void HoldLayout()
        {
            Flowing(1f);
            ZoomFarthest(); // how a big line is placed
            Layouts.LayoutTool tool = _world.Build.Layouts;
            tool.OpenWhen = () => true;
            _world.Buffers.CostsWaived = true;
            _world.AssemblyBay.ConfigureCap(_world.AssemblyBay.GolemCap + 256);
            int side = Layouts.LayoutTool.MaxSide - 1;
            var from = new CoreVector2Int();
            int most = 0;
            foreach (CoreVector2Int corner in _load.Golems.Select(g => g.Cell))
            {
                int held = _world.Build.Buildings.Count(b => b.Cell.x >= corner.x && b.Cell.x <= corner.x + side && b.Cell.y >= corner.y && b.Cell.y <= corner.y + side);
                if (held > most)
                {
                    (most, from) = (held, corner);
                }
            }
            tool.Take();
            _world.Build.Click(from, false);
            _world.Build.Hover(from + new CoreVector2Int(side, side));
            _world.Build.Release();
            for (int y = -40; y <= 60 && _room == null; y++)
            {
                for (int x = -60; x <= 60 && _room == null; x++)
                {
                    var at = new CoreVector2Int(x, y);
                    _world.Build.Hover(at);
                    _room = tool.Stamp.Refusal == null ? at : null;
                }
            }
            if (_room == null)
            {
                _failure = $"layout: nowhere to stamp {tool.Held.Summary}";
                return;
            }
            // Across the factory a cell every few frames, as a hand would: each cell is a new plan and picture.
            _pointer = () => _viewport.GetCanvasTransform() * GridConversions.CellToWorld(new CoreVector2Int(_frame / 6 % 24 - 12, 12));
        }

        private void OutlineLayout()
        {
            if (_room == null)
            {
                HoldLayout();
            }
            if (_failure != null)
            {
                return;
            }
            _pointer = null;
            _isStamped = false;
            _world.Wallet.Pack.ClearContents();
            _world.Buffers.CostsWaived = false;
            _world.Build.Hover(_room.Value);
            _world.Build.Click(_room.Value, false);
            _world.Build.Release();
            _world.Build.CancelPlacement();
            int outlined = _world.Build.Outlines.All.Count;
            if (outlined < 200)
            {
                _failure = $"outlines: {outlined} drawn ({_world.Build.LastStatusMessage})";
                return;
            }
            _lines.Add($"[perf] {outlined} outlines");
            CoreVector2Int beside = _world.Build.Outlines.All[outlined / 2].Cell;
            _player.TeleportTo(new CoreVector3(beside.x, beside.y, 0f));
        }

        // With the stamp standing, the factory has 157 golems and 160 more buildings. The p95 budget is for the
        // endgame's 96, so those frames, up to the last piece's coming down, are timed apart: held to the
        // stamp's own budget, and their p95 printed.
        private readonly FrameTimeStats _stampStanding = new FrameTimeStats(MeasureFrames);
        private bool _isStamped;
        private BuildingsLayer _pieces;
        private int _stampedAt = -1;
        private bool _hasStamped;
        private bool _undone;
        private double _worstStamp;

        private void StampAndUndo()
        {
            // Twice: the first stamp of a game is the slower, and the second finds what the first left behind.
            int at8 = (_frame - WarmupFrames) * 8 / MeasureFrames;
            bool stamp = at8 == 2 || at8 == 5;
            bool outlines = _phases[_phase].Name == "outlines";
            if ((_phases[_phase].Name != "layout" && !outlines) || (_frame - WarmupFrames) % (MeasureFrames / 8) != 0 || (!stamp && at8 != 4 && at8 != 7))
            {
                return;
            }
            Layouts.LayoutTool tool = _world.Build.Layouts;
            int before = _world.Build.Buildings.Count + _world.Golems.Count;
            ulong at = Time.GetTicksUsec();
            string did;
            if (stamp && outlines)
            {
                _world.Buffers.CostsWaived = true;
                _world.Build.BuildOutlines(_world.Build.Outlines.All[0]);
                did = "built the outlines";
            }
            else if (stamp)
            {
                _world.Build.Hover(_room.Value);
                _world.Build.Click(_room.Value, false);
                _world.Build.Release();
                did = $"stamped {tool.Held.Summary}";
            }
            else
            {
                did = _world.Undo().Text;
                _world.Buffers.CostsWaived = !outlines;
            }
            _isStamped = true;
            _undone = !stamp;
            _pieces ??= (BuildingsLayer)_tree.GetFirstNodeInGroup(BuildingsLayer.GroupName);
            _stampedAt = _frame;
            _hasStamped = true;
            _lines.Add(FormattableString.Invariant($"[perf] {did} in {(Time.GetTicksUsec() - at) / 1000.0:F1} ms"));
            if (_world.Build.Buildings.Count + _world.Golems.Count == before)
            {
                _failure = $"layout: nothing {(stamp ? "stamped" : "undone")} ({_world.Build.LastStatusMessage})";
            }
        }

        /// <summary>
        /// The room's tint and every light, on or off. Hidden rather than disabled: a boiler's
        /// glow sets its own Enabled each frame from its fuel.
        /// </summary>
        private void Light(bool on)
        {
            foreach (Node node in _tree.Root.FindChildren("*", nameof(CanvasModulate), true, false)
                         .Concat(_tree.Root.FindChildren("*", nameof(PointLight2D), true, false)))
            {
                switch (node)
                {
                    case CanvasModulate tint:
                        tint.Visible = on;
                        break;
                    case CanvasItem light:
                        light.Visible = on;
                        break;
                }
            }
        }

        private void DrawWorld(bool visible)
        {
            // The golems' badges share one layer outside the golem nodes, so they are hidden with them.
            if (_tree.Root.FindChild(GolemNode.BadgeLayerName, true, false) is CanvasLayer badges)
            {
                badges.Visible = visible;
            }
            foreach (StringName group in new StringName[] { GolemNodeGroup.Name, BuildingsLayer.GroupName, TickVisualsNode.GroupName })
            {
                foreach (CanvasItem item in _tree.GetNodesInGroup(group).OfType<CanvasItem>())
                {
                    item.Visible = visible;
                }
            }
        }

        // --- Per frame ----------------------------------------------------------------------

        public ScenarioResult? Step(double delta)
        {
            if (_failure != null)
            {
                return new ScenarioResult(false, _failure);
            }

            ulong now = Time.GetTicksUsec();
            double frameMs = _lastUsec == 0 ? 0 : (now - _lastUsec) / 1000.0;
            _lastUsec = now;
            _perf.EndFrame();

            if (_pointer != null)
            {
                Vector2 at = _pointer();
                _viewport.WarpMouse(at);
                using var motion = new InputEventMouseMotion { Position = at, GlobalPosition = at };
                Input.ParseInputEvent(motion);
                Input.FlushBufferedEvents();
            }

            if (_phase < 0 || _frame >= WarmupFrames + MeasureFrames)
            {
                if (_phase >= 0)
                {
                    Close(_phases[_phase]);
                }
                if (++_phase >= _phases.Count)
                {
                    DrawWorld(true);
                    NodePerf.Sampler = null;
                    _world.Perf = null;
                    return Verdict();
                }
                _frame = 0;
                _phases[_phase].Enter();
                if (_failure != null)
                {
                    return new ScenarioResult(false, _failure);
                }
                _perf.BeginFrame();
                return null;
            }

            Phase phase = _phases[_phase];
            _load.Maintain();

            if (phase.Name == "starved" && _starveWait > 0)
            {
                // Starving takes the lines a few cycles; measuring starts once ≥ 60 have stalled.
                _starveWait = _load.Stalled >= 60 ? 0 : _starveWait - 1;
                if (_starveWait == 0 && _load.Stalled < 60)
                {
                    return new ScenarioResult(false, $"starved: only {_load.Stalled} golems stalled");
                }
                _perf.BeginFrame();
                return null;
            }

            _frame++;
            StampAndUndo();
            if (_phase == 0 && _frame == WarmupFrames / 2)
            {
                // What building the load left behind isn't the factory's running: counted, it hid what was. Well
                // before the measuring starts, or this is the slowest frame measured.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                _sinceCollection = 0;
                _gcSeen[0] = GC.CollectionCount(0);
            }
            if (_frame == WarmupFrames)
            {
                _spikes = 0;
                if (!CheckBeforeMeasuring(phase))
                {
                    return new ScenarioResult(false, _failure);
                }
                _perf.Reset();
                _allocatedAt = GC.GetAllocatedBytesForCurrentThread();
                _othersAt = OthersCpuSeconds();
                _measuredFrom = now;
            }
            else if (_frame > WarmupFrames)
            {
                phase.Frames++;
                // This step starts where the last frame ends, so that's the frame this time is of.
                if (_stampedAt >= 0 && _frame == _stampedAt + 1)
                {
                    _worstStamp = Math.Max(_worstStamp, frameMs);
                    _lines.Add(FormattableString.Invariant($"[perf] that frame took {frameMs:F1} ms"));
                }
                else
                {
                    _isStamped &= !_undone || _pieces.Waiting > 0;
                    (_isStamped ? _stampStanding : phase.FrameMs).Add(frameMs);
                }
                if (frameMs > 33.3 && _spikes < SpikesLogged)
                {
                    _spikes++;
                    Rid vp = _viewport.GetViewportRid();
                    string heavy = string.Join(" ", _perf.Sections.Where(s => s.LastFrameMs > 2.0).Select(s => $"{s.Name}={s.LastFrameMs:F1}"));
                    _lines.Add($"[perf] spike phase={phase.Name} frame={phase.Frames} ms={frameMs:F1} process={Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0:F1} "
                        + $"render_cpu={RenderingServer.ViewportGetMeasuredRenderTimeCpu(vp):F1} "
                        + $"gc={GC.CollectionCount(0) - _gcSeen[0]}/{GC.CollectionCount(1) - _gcSeen[1]}/{GC.CollectionCount(2) - _gcSeen[2]} "
                        + $"gc_pause={(GC.GetTotalPauseDuration() - _gcPauseSeen).TotalMilliseconds:F1} {heavy}");
                }
                phase.CoreMs.Add(Last(PerfSampler.Tick) + Last(PerfSampler.Mood) + Last(PerfSampler.Strip) + Last(PerfSampler.Hover));
                phase.ProcessMs.Add(Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0);
                Rid viewport = _viewport.GetViewportRid();
                phase.RenderCpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport));
                phase.RenderGpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
                phase.Draws = Math.Max(phase.Draws, Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
                phase.Objects = Math.Max(phase.Objects, Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame));
                phase.Nodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
            }
            _sinceCollection++;
            if (GC.CollectionCount(0) != _gcSeen[0])
            {
                if (_logCollections)
                {
                    GCMemoryInfo info = GC.GetGCMemoryInfo(GCKind.Any);
                    _lines.Add($"[perf] collection phase={phase.Name} frame={_frame - WarmupFrames} gen={info.Generation} ms={frameMs:F1} "
                        + $"pause={(GC.GetTotalPauseDuration() - _gcPauseSeen).TotalMilliseconds:F1} after={_sinceCollection} to_finalize={info.FinalizationPendingCount} "
                        + $"promoted_kb={info.PromotedBytes / 1024} pinned={info.PinnedObjectsCount} heap_mb={info.HeapSizeBytes / 1048576.0:F1} "
                        + $"background={info.Concurrent} compacted={info.Compacted}");
                }
                // An undone layout's 60 golems are 1,000 engine objects to clear away, once. That isn't what a frame makes.
                if (_frame > WarmupFrames && !_hasStamped)
                {
                    phase.EngineObjects = Math.Max(phase.EngineObjects,
                        GC.GetGCMemoryInfo(GCKind.Any).FinalizationPendingCount / (double)_sinceCollection);
                }
                _sinceCollection = 0;
            }
            _gcSeen[0] = GC.CollectionCount(0);
            _gcSeen[1] = GC.CollectionCount(1);
            _gcSeen[2] = GC.CollectionCount(2);
            _gcPauseSeen = GC.GetTotalPauseDuration();
            _perf.BeginFrame();
            return null;
        }

        // --- Garbage, and the rest of the PC ------------------------------------------------------

        private long _allocatedAt;
        private int _sinceCollection; // frames: what a collection finds to finalize was made in these
        private double? _othersAt;
        private ulong _measuredFrom;

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        /// <summary>
        /// The CPU seconds every other program has used, or null off Windows: a phase measured
        /// while an editor indexes or a virus scan runs is slow whatever the game does.
        /// </summary>
        private static double? OthersCpuSeconds()
        {
            if (!OperatingSystem.IsWindows() || !GetSystemTimes(out long idle, out long kernel, out long user))
            {
                return null;
            }
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            return (TimeSpan.FromTicks(kernel - idle + user) - self.TotalProcessorTime).TotalSeconds; // kernel time counts idle time too
        }

        private readonly int[] _gcSeen = new int[3];
        private TimeSpan _gcPauseSeen;
        private readonly bool _logCollections = LogCollections;
        private readonly List<string> _lines = new List<string>(); // printed when the phase ends: a print takes milliseconds

        private double Last(string section) => _perf.Has(section) ? _perf.Get(section).LastFrameMs : 0.0;

        private bool CheckBeforeMeasuring(Phase phase)
        {
            if (_load.Golems.Count < 96 || _world.Golems.Count(g => !g.IsRemoved) < 96)
            {
                _failure = $"{phase.Name}: {_load.Golems.Count} golems stand";
                return false;
            }
            GolemEntity unpowered = _load.Golems.FirstOrDefault(g => g.StallReason == StallReason.NoSteam);
            if (unpowered != null || _load.Powered < _load.Golems.Count)
            {
                _failure = $"{phase.Name}: {_load.Golems.Count - _load.Powered} golems unpowered";
                return false;
            }
            if (_load.BeltItems < 500)
            {
                _failure = $"{phase.Name}: {_load.BeltItems} belt items";
                return false;
            }
            if (phase.Name == "starved" && _load.Stalled < 60)
            {
                _failure = $"starved: {_load.Stalled} stalled";
                return false;
            }
            if (phase.Name == "hover" && _world.Inspector.Hovered != _hovered)
            {
                _failure = $"hover: the pointer is not on {_hovered?.GolemId} (hovered {_world.Inspector.Hovered?.GolemId ?? "nothing"})";
                return false;
            }
            return true;
        }

        private void Close(Phase phase)
        {
            phase.GarbageKb = (GC.GetAllocatedBytesForCurrentThread() - _allocatedAt) / 1024.0 / phase.Frames;
            phase.OtherCores = (OthersCpuSeconds() - _othersAt) / ((Time.GetTicksUsec() - _measuredFrom) / 1e6);
            phase.Golems = _load.Golems.Count;
            phase.BeltItems = _load.BeltItems;
            phase.Stalled = _load.Stalled;
            phase.Waiting = _load.Golems.Count(g => g.Mood == GolemMood.Waiting);
            foreach (PerfSampler.Section s in _perf.Sections)
            {
                phase.Sections[s.Name] = (s.TotalCalls, s.FrameMs.P50, s.FrameMs.P95, s.FrameMs.Max, s.FrameCalls.Mean, s.FrameCalls.P95);
                if (s.CallMs != null)
                {
                    phase.PerCall[s.Name] = (s.CallMs.Count, s.CallMs.P50, s.CallMs.P95, s.CallMs.Max);
                }
            }
            _lines.ForEach(line => GD.Print(line));
            _lines.Clear();
            GD.Print(Line(phase));
            GD.Print("[perf]   sections p95 ms/frame: " + Sections(phase));
        }

        private (long calls, double p50, double p95, double max, double callsMean, double callsP95) S(Phase p, string name) =>
            p.Sections.TryGetValue(name, out var v) ? v : default;

        private string Line(Phase p)
        {
            var tick = p.PerCall.TryGetValue(PerfSampler.Tick, out var t) ? t : default;
            // One invariant string: concatenated interpolations bind to the handler, not to FormattableString.
            return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"[perf] phase={p.Name} frames={p.Frames} p50={p.FrameMs.P50:F1} p95={p.FrameMs.P95:F1} max={p.FrameMs.Max:F1} " +
                $"tick_p95={tick.p95:F2} core_p95={p.CoreMs.P95:F2} probe_calls={S(p, PerfSampler.ProbeRead).calls} " +
                $"probe_ms={S(p, PerfSampler.ProbeRead).p95:F2} mood_ms={S(p, PerfSampler.Mood).p95:F2} " +
                $"render_cpu_p50={p.RenderCpu.P50:F2} render_cpu_p95={p.RenderCpu.P95:F1} render_gpu_p95={p.RenderGpu.P95:F1} draws={p.Draws:F0} nodes={p.Nodes:F0} " +
                $"golems={p.Golems} belt_items={p.BeltItems} stalled={p.Stalled} waiting={p.Waiting} " +
                $"garbage_kb={p.GarbageKb:F1} engine_objects={p.EngineObjects:F1} other_cores={p.OtherCores:F1}");
        }

        /// <summary>Every section's per-frame p95, node sections included, heaviest first.</summary>
        private static string Sections(Phase p) => string.Join(" ", p.Sections
            .Where(s => s.Key != PerfSampler.LoopWalk)
            .OrderByDescending(s => s.Value.p95)
            .Select(s => FormattableString.Invariant($"{s.Key}={s.Value.p95:F2}")));

        // --- Verdict and report ----------------------------------------------------------------

        private Phase P(string name) => _phases.First(p => p.Name == name);

        private ScenarioResult Verdict()
        {
            var failures = new List<string>();
            foreach (Phase p in _phases)
            {
                if (p.GarbageKb > GarbageBudgetKb)
                {
                    failures.Add(FormattableString.Invariant($"{p.Name} makes {p.GarbageKb:F1} KB of garbage a frame > {GarbageBudgetKb}"));
                }
                if (p.EngineObjects > EngineObjectsBudget)
                {
                    failures.Add(FormattableString.Invariant($"{p.Name} makes {p.EngineObjects:F0} engine objects a frame > {EngineObjectsBudget} (a node made for each effect, or a string where the engine takes a StringName?)"));
                }
                if (_headless)
                {
                    if (p.CoreMs.P95 > CoreP95Budget)
                    {
                        failures.Add(FormattableString.Invariant($"{p.Name} core_p95={p.CoreMs.P95:F2} > {CoreP95Budget}"));
                    }
                }
                else if (p.Name != "no-draw")
                {
                    // Said with the failure: the same phase read 13.9 ms, and 22.2 while other
                    // programs held 3.6 of the PC's cores.
                    string busy = p.OtherCores is double cores
                        ? FormattableString.Invariant($" (other programs used {cores:F1} cores)") : "";
                    if (p.FrameMs.P95 > FrameP95Budget)
                    {
                        failures.Add(FormattableString.Invariant($"{p.Name} p95={p.FrameMs.P95:F1} > {FrameP95Budget}{busy}"));
                    }
                    if (p.FrameMs.Max > FrameMaxBudget)
                    {
                        failures.Add(FormattableString.Invariant($"{p.Name} max={p.FrameMs.Max:F1} > {FrameMaxBudget}{busy}"));
                    }
                }
            }
            if (!_headless && _hasStamped && _stampStanding.Max > StampFrameBudget)
            {
                failures.Add(FormattableString.Invariant($"with the largest layout stamped, max={_stampStanding.Max:F1} > {StampFrameBudget}"));
            }
            if (!_headless && _worstStamp > StampFrameBudget)
            {
                failures.Add(FormattableString.Invariant($"stamping or undoing the largest layout took a frame of {_worstStamp:F1} ms > {StampFrameBudget}"));
            }
            if (!_headless && OnlyPhase == null)
            {
                // Medians: two phases' p95s also differ by what other programs did meanwhile, and
                // read from +0.4 to +2.9 ms for the same lighting.
                double lighting = P("flowing-1x").RenderCpu.P50 - P("unlit").RenderCpu.P50;
                if (lighting > LightingRenderBudget)
                {
                    failures.Add(FormattableString.Invariant($"lighting render CPU p50 +{lighting:F2} ms > {LightingRenderBudget}"));
                }
            }
            if (OnlyPhase == null)
            {
                WriteReport(failures); // its tables compare the phases
            }
            string summary = string.Join("; ", _phases.Select(p => FormattableString.Invariant(
                $"{p.Name} p95 {p.FrameMs.P95:F1} max {p.FrameMs.Max:F1} core {p.CoreMs.P95:F2}")));
            if (_hasStamped)
            {
                summary += FormattableString.Invariant($"; the largest layout stamped and undone, worst frame {_worstStamp:F1}, with it standing p95 {_stampStanding.P95:F1} max {_stampStanding.Max:F1}");
            }
            return failures.Count == 0
                ? new ScenarioResult(true, (_headless ? "headless (Core budget): " : "windowed: ") + summary)
                : new ScenarioResult(false, string.Join("; ", failures));
        }

        private void WriteReport(List<string> failures)
        {
            var md = new StringBuilder();
            string F(double v) => v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

            md.AppendLine("# Perf run").AppendLine();
            md.AppendLine("```");
            md.AppendLine($"Date: {DateTime.Now:yyyy-MM-dd HH:mm}   Machine: {OS.GetProcessorName()} · {RenderingServer.GetVideoAdapterName()} · {OS.GetMemoryInfo()["physical"].AsInt64() / (1024 * 1024 * 1024)} GB");
            md.AppendLine($"Godot: {Engine.GetVersionInfo()["string"]}   Run: {(_headless ? "headless" : "windowed")}   Load: golems {_load.Golems.Count}  belt items {_load.BeltItems}  boilers {_load.Boilers.Count}");
            md.AppendLine("```").AppendLine();

            md.AppendLine("### 6.1 Frame time (ms)").AppendLine();
            md.AppendLine("| Phase | Frames | p50 | p95 | max | Pass (p95 ≤ 16.6, max ≤ 33.3) |").AppendLine("|---|---|---|---|---|---|");
            foreach (Phase p in _phases)
            {
                string pass = p.Name == "no-draw" ? "n/a" : _headless ? "headless: Core only" :
                    p.FrameMs.P95 <= FrameP95Budget && p.FrameMs.Max <= FrameMaxBudget ? "yes" : "no";
                md.AppendLine($"| `{p.Name}` | {p.Frames} | {F(p.FrameMs.P50)} | {F(p.FrameMs.P95)} | {F(p.FrameMs.Max)} | {pass} |");
            }

            md.AppendLine().AppendLine("### 6.2 Simulation tick (ms)").AppendLine();
            md.AppendLine("| Phase | Ticks | p50 | p95 | max | `tick.golems` p95 | `tick.belts` p95 | `tick.steam` p95 |").AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (string name in new[] { "flowing-1x", "flowing-4x", "starved" })
            {
                Phase p = P(name);
                var t = p.PerCall.TryGetValue(PerfSampler.Tick, out var tt) ? tt : default;
                md.AppendLine($"| `{name}` | {t.count} | {F(t.p50)} | {F(t.p95)} | {F(t.max)} | {F(S(p, PerfSampler.TickGolems).p95)} | {F(S(p, PerfSampler.TickBelts).p95)} | {F(S(p, PerfSampler.TickSteam).p95)} |");
            }
            md.AppendLine().AppendLine("(the `tick.*` columns are per frame; a frame runs at most one tick at 4×)");

            md.AppendLine().AppendLine("### 6.3 Core hot spots, per frame").AppendLine();
            md.AppendLine("| Phase | `mood` calls | `mood` ms p95 | `probe.read` calls | `probe.read` ms p95 | `loop.walk` golems visited p95 | `strip` ms p95 | `hover` ms p95 |").AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (string name in new[] { "flowing-1x", "starved", "hover" })
            {
                Phase p = P(name);
                md.AppendLine($"| `{name}` | {S(p, PerfSampler.Mood).callsP95:F0} | {F(S(p, PerfSampler.Mood).p95)} | {S(p, PerfSampler.ProbeRead).callsP95:F0} | {F(S(p, PerfSampler.ProbeRead).p95)} | {S(p, PerfSampler.LoopWalk).callsP95:F0} | {F(S(p, PerfSampler.Strip).p95)} | {F(S(p, PerfSampler.Hover).p95)} |");
            }

            md.AppendLine().AppendLine("### 6.4 Renderer").AppendLine();
            md.AppendLine("| Phase | Render CPU p95 | Render GPU p95 | Draw calls | Objects | Nodes |").AppendLine("|---|---|---|---|---|---|");
            Phase a = P("flowing-1x"), b = P("no-draw");
            md.AppendLine($"| `flowing-1x` | {F(a.RenderCpu.P95)} | {F(a.RenderGpu.P95)} | {a.Draws:F0} | {a.Objects:F0} | {a.Nodes:F0} |");
            md.AppendLine($"| `no-draw` | {F(b.RenderCpu.P95)} | {F(b.RenderGpu.P95)} | {b.Draws:F0} | {b.Objects:F0} | {b.Nodes:F0} |");
            md.AppendLine($"| Difference (world drawing) | {F(a.RenderCpu.P95 - b.RenderCpu.P95)} | {F(a.RenderGpu.P95 - b.RenderGpu.P95)} | {a.Draws - b.Draws:F0} | {a.Objects - b.Objects:F0} | |");
            Phase u = P("unlit");
            md.AppendLine($"| `unlit` | {F(u.RenderCpu.P95)} | {F(u.RenderGpu.P95)} | {u.Draws:F0} | {u.Objects:F0} | {u.Nodes:F0} |");
            md.AppendLine($"| Difference (lighting; CPU is the medians', ≤ {LightingRenderBudget:F1}) | {F(a.RenderCpu.P50 - u.RenderCpu.P50)} | {F(a.RenderGpu.P95 - u.RenderGpu.P95)} | {a.Draws - u.Draws:F0} | {a.Objects - u.Objects:F0} | |");

            md.AppendLine().AppendLine("### Lines").AppendLine().AppendLine("```");
            foreach (Phase p in _phases)
            {
                md.AppendLine(Line(p));
                md.AppendLine("  sections p95 ms/frame: " + Sections(p));
            }
            md.AppendLine("```").AppendLine();
            md.AppendLine(failures.Count == 0 ? "Verdict: PASS" : "Verdict: FAIL · " + string.Join("; ", failures));

            using FileAccess file = FileAccess.Open(Golems is int g ? $"user://perf-report-{g}.md" : Endless ? "user://perf-report-endless.md" : "user://perf-report.md", FileAccess.ModeFlags.Write);
            file?.StoreString(md.ToString());
        }
    }
}
