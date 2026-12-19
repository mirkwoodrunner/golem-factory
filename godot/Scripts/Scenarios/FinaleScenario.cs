using System;
using System.Linq;
using Godot;
using GolemFactory.Audio;
using GolemFactory.Belts;
using GolemFactory.ClockTower;
using GolemFactory.Diagnostics;
using GolemFactory.Events;
using GolemFactory.Menus;
using GolemFactory.Player;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// What finishing the Clock Tower plays (docs/finale-design.md), with real keys:
    /// <list type="number">
    ///   <item>The last stage's goods arrive while Management is open: nothing plays, and the city doesn't tell. Escape
    ///   closes it, and the finale begins with that Escape still down, which skips nothing.</item>
    ///   <item>The tower shows its last stage, the hands sweep on to 8 PM, and eight strokes light the city while the camera
    ///   draws back past the widest zoom. Then a lantern rises for each golem, to the finale's own music. Walking, Space and Tab do nothing, and a tap of Escape only starts the circle.</item>
    ///   <item>The card says what the factory has done, stays through other keys and clicks, and Keep building closes it.</item>
    ///   <item>It ends with the HUD back, the player's zoom, and the whole city lit, which a save and a load keep.</item>
    ///   <item>At 8 in the morning the city goes back to what the player has lit.</item>
    ///   <item>The Ledger's last plaque plays it again, by day, and so does the card. It moves no time, and gives back the day
    ///   and the windows.</item>
    ///   <item>A save in the middle plays it again on a load, and Escape held until the circle is full skips to the card.</item>
    ///   <item>Reduced motion cuts to the view, and lights the city in one go, and hangs the lanterns still; the pad's B, held, skips too.</item>
    /// </list>
    /// Writes only <c>user://scenario-saves</c>.
    /// </summary>
    public sealed class FinaleScenario : StepScenario
    {
        private SandboxWorld Sandbox => WorldNode.Find(Runner).Sandbox;
        private Finale Finale => Sandbox.Finale;
        private ClockTowerSite Tower => Sandbox.ClockTower.Site;
        private CityLayer City => Tree.GetFirstNodeInGroup(CityLayer.GroupName) as CityLayer;
        private CameraRigNode Camera => Tree.Root.FindChild("Camera", true, false) as CameraRigNode;
        private HudOverlay Hud => Tree.Root.FindChild("Hud", true, false) as HudOverlay;
        private TowerClock Clock => Tree.Root.FindChild("TowerClock", true, false) as TowerClock;

        private LanternLayer Lanterns => Tree.GetFirstNodeInGroup(LanternLayer.GroupName) as LanternLayer;
        private AudioNode Audio => AudioNode.Find(Runner);
        private int OnTheFloor => Sandbox.Golems.Count(g => g != null && !g.IsRemoved);

        /// <summary>The factory it plays over, in golems.</summary>
        private const int Floor = 40;

        private Vector2 _middle;
        private int _lit, _before;
        private float _size;
        private CoreVector3 _stood;

        protected override void Plan()
        {
            Do("the tower on its last stage, nearly built; 1 for a depot", () =>
            {
                Sandbox.Tutorial?.Dismiss();
                EndgameLoad.Build(Sandbox, EndgameLoadSpec.ForGolems(Floor));
                Sandbox.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
                Tower.RestoreProgress(Tower.StageCount - 1, 0L, false);
                Tower.RestoreProgress(Tower.StageCount - 1, Tower.ActiveStage.RequiredProgressUnits() - 1, false);
                Sandbox.CityLights.Settle();
                Tap(Key.Key1);
                return null;
            });
            Until("a depot in hand", 1, () => Sandbox.Build.IsBuildToolActive ? null : "no tool");
            Do("Tab", () => { Tap(Key.Tab); return null; });
            Until("Management is open", 2, () => Sandbox.Screens.AnyOpen ? null : "not open");
            Do("the last goods arrive", () =>
            {
                _before = City.LitWindows;
                if (!Sandbox.Endpoints.TryGetEndpoint(TownSquare.TowerCentre, out IItemEndpoint endpoint))
                {
                    return "no endpoint on the tower";
                }
                foreach (StageDemand demand in Tower.ActiveStage.demands)
                {
                    for (int i = 0; i < demand.ratePerMinute; i++)
                    {
                        if (!endpoint.TryGive(new ItemStack { ItemType = demand.itemType }))
                        {
                            return "the tower refused " + demand.itemType;
                        }
                    }
                }
                return null;
            });
            Until("the tower is finished", 4, () => Tower.IsComplete ? null : $"{Tower.ProgressPercent}%");
            Wait(2);
            Do("nothing plays behind the screen; Escape, and it stays down", () =>
            {
                if (Finale.Playing || !Finale.Due || City.LitWindows != _before || Sandbox.Audio.Requested(AudioRules.TowerFanfare) > 0)
                {
                    return $"playing {Finale.Playing}, due {Finale.Due}, {City.LitWindows - _before} windows more";
                }
                _stood = Sandbox.Interactor.Position;
                Press(Key.Escape, true);
                return null;
            });
            Until("it begins", 1, () => Finale.Playing ? null : "not playing");
            Until("the Escape that closed the screen skips nothing", 1.6, () =>
                Finale.SkipFill > 0f || Hud.Finale.Prompt != "" ? throw new InvalidOperationException("the circle fills") : Finale.Seconds > 1.2f ? null : "not yet");
            Do("the HUD is gone; the key comes up; a walk, Space and Tab", () =>
            {
                Press(Key.Escape, false);
                Press(Key.D, true);
                Tap(Key.Tab);
                return Hud.Showing ? "the HUD is up" : Clock?.IsVisibleInTree() == true ? "the clock shows before the stage" : null;
            });
            Until("the last stage, and its banner", 2, () => Hud.BannerText == "Stage 4 complete · The Chronometer" && Clock?.IsVisibleInTree() == true ? null : $"banner '{Hud.BannerText}'");
            Do("Space", () => { Tap(Key.Space); return Shot("stage"); });
            Until("the hands sweep", 4, () => Finale.Seconds > 5.5f ? null : "not yet");
            Do("part of the way round, the light with them", () =>
            {
                Press(Key.D, false);
                bool turned = Math.Abs(Clock.ShortTurn - Sandbox.Sky.Hour % 12f / 12f) < 0.03f;
                return Sandbox.Sky.Hour is < 10f or > 19.9f ? $"it's {Sandbox.Sky.Hour:0.0}" : !turned ? $"the short hand is at {Clock.ShortTurn:0.00}"
                    : City.LitWindows != _before ? "windows before the first stroke"
                    : Hud.Finale.Prompt != HudFinale.KeyPrompt ? $"the prompt is '{Hud.Finale.Prompt}'" : Shot("sweep");
            });
            Do("Escape goes down", () => { Press(Key.Escape, true); return null; });
            Wait(0.4);
            Do("the circle has started; let go", () =>
            {
                Press(Key.Escape, false);
                return Hud.Finale.Fill is > 0.25f and < 0.6f ? Shot("circle") : $"the circle is at {Hud.Finale.Fill:0.00}";
            });
            Wait(0.4);
            Do("it's empty again, and the finale goes on", () =>
                Finale.Playing && Hud.Finale.Fill == 0f ? null : $"playing {Finale.Playing}, the circle at {Hud.Finale.Fill:0.00}");
            _size = 0f;
            for (int stroke = 1; stroke <= Finale.Strokes; stroke++)
            {
                int n = stroke;
                Until("stroke " + n, 5, () => Finale.Seconds > Finale.StrikeAt + n - 1 + 0.6f ? null : "not yet");
                Do("more windows, from farther out", () =>
                {
                    int lit = City.LitWindows;
                    float size = Camera.OrthographicSize;
                    if (Finale.Struck != n || Sandbox.Audio.Requested(AudioRules.TowerStroke) != n || lit <= (n == 1 ? _before : _lit) || size <= _size)
                    {
                        return $"{Finale.Struck} strokes, {lit} windows after {_lit}, size {size:0.0} after {_size:0.0}";
                    }
                    (_lit, _size) = (lit, size);
                    return Shot("stroke-" + n);
                });
            }
            Until("the lanterns are up, one for each golem", 7, () =>
            {
                if (Finale.Seconds < Finale.LanternsAt + 1.5f)
                {
                    _middle = Lanterns.Middle;
                }
                return Lanterns.Alight == OnTheFloor && OnTheFloor >= Floor ? null : $"{Lanterns.Alight} for {OnTheFloor} golems";
            });
            Do("higher than they were, over the square, to the finale's own music", () =>
                Lanterns.Middle.Y > _middle.Y - GridConversions.CellPixels ? $"from {_middle} to {Lanterns.Middle}"
                    : Math.Abs(Lanterns.Middle.X) > 4f * GridConversions.CellPixels ? $"off to one side, {Lanterns.Middle}"
                    : !Audio.IsPlaying(AudioRules.FinaleMusic) ? "its music isn't playing"
                    : Audio.LayerLevel(1) > 0f ? "the factory's music plays under it" : Shot("lanterns"));
            Do("every window, at 8 PM, from past the widest zoom", () =>
            {
                Log($"{City.LitWindows} windows at 8 PM, from {_before}; the view {Camera.OrthographicSize:0.0} cells");
                Log($"{Lanterns.Alight} lanterns for {OnTheFloor} golems");
                return City.LitWindows != CityLights.All.Count ? $"{City.LitWindows} of {CityLights.All.Count}"
                    : Math.Abs(Sandbox.Sky.Hour - 20f) > 0.3f ? $"it's {Sandbox.Sky.Hour:0.0}"
                    : Camera.OrthographicSize < CameraRigRules.MaxOrthographicSize + 3f ? $"the view is {Camera.OrthographicSize:0.0} cells" : Shot("end");
            });
            Until("the lanterns are over the roofs", 5, () => Finale.Seconds > Finale.CardAt - 0.2f ? null : "not yet");
            Do("look at them", () => Shot("lanterns-high"));
            PlanCard();
            Until("over, and the HUD is back", 1, () => !Finale.Playing && Hud.Showing && Hud.Finale.Prompt == "" && Hud.BannerText == "" ? null : "not over");
            Until("the camera is back at the player's zoom", 4, () => Camera.OrthographicSize < CameraDirector.ZoomLevels[CameraDirector.DefaultZoomLevel] + 0.05f ? null : $"{Camera.OrthographicSize:0.0}");
            Until("the lanterns are out, the music rings on", 1, () =>
                Lanterns.Alight > 0 ? $"{Lanterns.Alight} lanterns left" : Audio.IsPlaying(AudioRules.FinaleMusic) ? null : "the music stopped");
            Do("no key got through: they stand where they stood, and the factory ran", () =>
            {
                CoreVector3 at = Sandbox.Interactor.Position;
                return at.x != _stood.x || at.y != _stood.y ? $"the player went from {_stood} to {at}"
                    : Sandbox.Clock.State == Simulation.ClockState.Paused ? "Space paused the factory"
                    : !Sandbox.Build.IsBuildToolActive ? "the tool in hand is gone" : null;
            });
            // docs/music-design.md §2, §4: the tower's piece joined with the finale, and plays first after its rest.
            Until("a rest after it", 8, () => Sandbox.Audio.Music.Resting ? null : $"{Sandbox.Audio.Music.Playing ?? "nothing"} plays");
            Do("then the tower's piece first, though the lamps are lit", () =>
            {
                MusicPlan music = Sandbox.Audio.Music;
                if (!Sandbox.Sky.LampsLit)
                {
                    return "the lamps aren't lit at 8";
                }
                Sandbox.Audio.Update(music.Left + 0.01f, null, null, 0);
                return music.Playing == TowerPiece ? null : $"then {music.Playing ?? "nothing"}";
            });
            Until("the player plays it", 1, () => Audio.MusicPlaying == TowerPiece ? null : $"the player plays {Audio.MusicPlaying ?? "nothing"}");
            PlanMorning();
            PlanWatchAgain();
            PlanSkip();
            PlanReduced();
        }

        /// <summary>The piece that joins when the tower is finished (<c>joinsAtStage</c> 4 in audio.json).</summary>
        private const string TowerPiece = "music.tower";

        // --- The card ---------------------------------------------------------------------------------------

        private HudFinale Card => Hud.Finale;

        private void PlanCard()
        {
            Until("the card comes up", 2, () => Finale.ShowsCard ? null : "no card");
            Do("Escape while it does", () => { Tap(Key.Escape); return null; });
            Until("it's up all the same", 1, () => !Finale.ShowsCard ? throw new InvalidOperationException("it closed") : Finale.CardReady ? null : "not yet");
            Do("it says what the factory has done", () =>
            {
                FinaleFacts facts = Sandbox.FinaleFacts;
                long[] known = { 1, OnTheFloor, Sandbox.GoodsMadeEver, Sandbox.Patents.Blueprints.Count, Sandbox.Contracts.Done.Count, Sandbox.CityLights.LitByThePlayer() };
                for (int i = 0; i < known.Length; i++)
                {
                    if (facts[i] != known[i] || Card.NumberShown(i) != FinaleCard.Number(known[i]))
                    {
                        return $"{FinaleCard.Labels[i]}: '{Card.NumberShown(i)}', not {known[i]}";
                    }
                }
                Log($"the card: day {known[0]}, {known[1]} golems, {known[2]} goods, {known[5]} windows");
                return !Card.CardShown || Card.Prompt != "" || Hud.BannerText != "" ? $"card {Card.CardShown}, prompt '{Card.Prompt}', banner '{Hud.BannerText}'"
                    : known[5] >= CityLights.All.Count ? "it counts the one night's windows"
                    : Finale.Due ? "a save now would play it again" : Shot("card");
            });
            Do("Tab, Space and a click on the city", () =>
            {
                Tap(Key.Tab);
                Click(new Vector2(60f, 60f));
                return null;
            });
            Wait(0.5);
            Do("the card stays, with the lanterns behind it; the pointer on a button", () =>
            {
                PointAt(Card.WatchAgain);
                return Finale.ShowsCard && Sandbox.Screens.OpenCount == 1 && Lanterns.Alight > 0 ? null : $"card {Finale.ShowsCard}, {Sandbox.Screens.OpenCount} screens, {Lanterns.Alight} lanterns";
            });
            Wait(0.1);
            Do("click Keep building", () => { Shot("card-pointed"); Click(Card.KeepBuilding); return null; });
        }

        private Button Tab(ManagementTab tab) => (Sandbox.ManagementScreen as ManagementScreen).TabButtons[tab];
        private LedgerTab Ledger => (Sandbox.ManagementScreen as ManagementScreen).Ledger;
        private long _ticks;

        /// <summary>Watched again from the Ledger, by day, and again from its card.</summary>
        private void PlanWatchAgain()
        {
            Do("2 PM; Tab", () =>
            {
                Sandbox.Sky.Restore(DayCycle.NextAt(Sandbox.Sky.Ticks, 14), Sandbox.Clock.CurrentTick);
                _before = City.LitWindows;
                Tap(Key.Tab);
                return null;
            });
            Wait(0.3);
            Do("click the Ledger", () => { Click(Tab(ManagementTab.TechTree)); return null; });
            Wait(0.2);
            Do("scroll to its last plaque", () =>
            {
                Button plaque = Ledger.PlaqueFor(TechTreeReadout.FinaleNodeId);
                (Ledger.Chart.GetParent() as ScrollContainer).EnsureControlVisible(plaque);
                return Ledger.PaneWatch.IsVisibleInTree() ? "Watch again shows with nothing picked" : null;
            });
            Wait(0.2);
            Do("click it", () => { Click(Ledger.PlaqueFor(TechTreeReadout.FinaleNodeId)); return null; });
            Wait(0.2);
            Do("its pane has Watch again; click it", () =>
            {
                if (!Ledger.PaneWatch.IsVisibleInTree())
                {
                    return $"no button: '{Ledger.PaneBody}'";
                }
                Shot("ledger");
                _ticks = Sandbox.Sky.Ticks;
                Click(Ledger.PaneWatch);
                return null;
            });
            Until("it plays, with the Ledger gone", 1, () => Finale.Replaying && Sandbox.Screens.OpenCount == 1 ? null : $"replaying {Finale.Replaying}, {Sandbox.Screens.OpenCount} screens");
            int seen = 0;
            Until("from when the tower is in view, it wears the stage before, then the last", 3, () =>
            {
                Vector2 onScreen = Clock.GetGlobalTransformWithCanvas().Origin;
                if (Finale.HoldsTower && Clock.GetViewportRect().HasPoint(onScreen) && seen++ > 0 && Clock.IsVisibleInTree())
                {
                    throw new InvalidOperationException($"the clock shows at {Finale.Seconds:0.00} s");
                }
                return Finale.Seconds > Finale.RevealAt + 0.1f && seen > 10 && Clock.IsVisibleInTree() ? null : $"in view for {seen} frames";
            });
            Until("eight strokes", 18, () => Finale.Struck == Finale.Strokes ? null : $"{Finale.Struck}");
            Wait(0.3);
            Do("night and every window, but the city's own time hasn't moved", () =>
            {
                long on = Sandbox.Sky.Ticks - _ticks;
                return Sandbox.Sky.LampsLit && City.LitWindows == CityLights.All.Count && Math.Abs(Clock.ShortTurn - 8f / 12f) < 0.01f && on > 0 && on < DayCycle.TicksPerHour * 2 ? Shot("again")
                    : $"lamps {Sandbox.Sky.LampsLit}, {City.LitWindows} windows, the short hand at {Clock.ShortTurn:0.00}, {on} ticks on";
            });
            Until("its card", 12, () => Finale.CardReady ? null : "no card");
            Do("click Watch again", () => { Click(Card.WatchAgain); return null; });
            Until("from the start", 1, () => Finale.Replaying && !Finale.ShowsCard && Finale.Seconds < 1f ? null : "not playing");
            Do("Escape, held to the card", () => { Press(Key.Escape, true); return null; });
            Until("the card", 3, () => Finale.CardReady ? null : "no card");
            Do("the same Escape doesn't close it; E does", () => { Press(Key.Escape, false); Tap(Key.E); return null; });
            Until("over", 1, () => Finale.Playing ? "still playing" : null);
            Until("the day and the windows are given back", 2, () =>
                Sandbox.Sky.LookHour == null && !Sandbox.Sky.LampsLit && City.LitWindows == _before && Math.Abs(Clock.ShortTurn - Sandbox.Sky.Hour % 12f / 12f) < 0.01f ? null
                    : $"look {Sandbox.Sky.LookHour}, {City.LitWindows} windows of {_before}, the short hand at {Clock.ShortTurn:0.00}");
            Do("nothing opened behind it", () => Sandbox.Screens.AnyOpen ? "a screen is open" : Shot("given-back"));
        }

        // --- Afterwards ---------------------------------------------------------------------------------

        private string _path;

        private void PlanMorning()
        {
            Do("saved, and loaded", () =>
            {
                Sandbox.Build.SetActivePrefab(null);
                ScenarioSaves.Clear();
                _path = SaveSlots.PathIn(SavePaths.Folder, "slot-1");
                Sandbox.SaveTo(_path);
                Sandbox.LoadFrom(_path);
                return null;
            });
            Wait(0.2);
            Do("the long night goes on, and it doesn't play again; on to just before 8 AM", () =>
            {
                if (Finale.Playing || City.LitWindows != CityLights.All.Count)
                {
                    return $"playing {Finale.Playing}, {City.LitWindows} windows";
                }
                Sandbox.Sky.Restore(Finale.LongNightUntil - 10, Sandbox.Clock.CurrentTick);
                return null;
            });
            Until("the city goes back to what the player has lit", 10, () => City.LitWindows < CityLights.All.Count / 2 && Sandbox.CityLights.RingsLit == 0 ? null : $"{City.LitWindows} lit");
            Do("which is the last stage's more", () =>
            {
                Log($"{City.LitWindows} windows after 8 AM");
                return City.LitWindows > _before ? null : $"{City.LitWindows}, from {_before}";
            });
        }

        private void PlanSkip()
        {
            Do("it plays again; the save is made in the middle", () => { Publish(); return null; });
            Until("in the middle", 8, () => Finale.Seconds > 5f ? null : "not yet");
            Do("save, and load", () =>
            {
                Sandbox.SaveTo(_path);
                Sandbox.LoadFrom(_path);
                return Finale.Due ? null : "the save forgot it";
            });
            Until("it plays from its start", 1, () => Finale.Playing && Finale.Seconds > 0.3f ? null : "not playing");
            Do("Escape, held", () => { Press(Key.Escape, true); return null; });
            Wait(0.8);
            Do("nearly full", () => Finale.Playing && Hud.Finale.Fill > 0.6f ? Shot("skip") : $"playing {Finale.Playing}, the circle at {Hud.Finale.Fill:0.00}");
            Until("skipped to the card", 0.6, () => Finale.ShowsCard ? null : "no card");
            Until("the key still down doesn't close it", 1, () => !Finale.ShowsCard ? throw new InvalidOperationException("it closed") : Finale.CardReady ? null : "not yet");
            Do("nor do its repeats", () =>
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true, Echo = true });
                return null;
            });
            Wait(0.1);
            Do("the card is still up", () => Finale.ShowsCard ? null : "it closed");
            Do("the key comes up, and goes down again", () => { Press(Key.Escape, false); Tap(Key.Escape); return null; });
            Until("over", 1, () => Finale.Playing ? "still playing" : null);
            Do("as if it had played: the tower, the hour and the city", () =>
            {
                return Finale.Due || Math.Abs(Sandbox.Sky.Hour - 20f) > 0.2f || Sandbox.CityLights.LitCount() != CityLights.All.Count
                    ? $"due {Finale.Due}, {Sandbox.Sky.Hour:0.0}, {Sandbox.CityLights.LitCount()} windows"
                    : Sandbox.Screens.AnyOpen ? "Escape opened something" : null;
            });
            Until("its music goes out, and the factory's comes back", 8, () =>
                Audio.IsPlaying(AudioRules.FinaleMusic) ? "still playing" : Audio.LayerLevel(1) < 1f ? "no factory music" : null);
        }

        private void PlanReduced()
        {
            Do("again, with Reduced motion, by day", () =>
            {
                Sandbox.Motion.Reduced = true;
                Sandbox.Sky.Restore(0, Sandbox.Clock.CurrentTick);
                Sandbox.CityLights.LightRings(0);
                Publish();
                return null;
            });
            Until("the first stroke", 10, () => Finale.Struck == 1 ? null : "not yet");
            Wait(0.1);
            Do("the whole city, from the far view, at once", () =>
                City.LitWindows == CityLights.All.Count && Math.Abs(Camera.OrthographicSize - Finale.FarSize) < 0.01f ? Shot("reduced")
                    : $"{City.LitWindows} windows from {Camera.OrthographicSize:0.0} cells");
            Until("the lanterns", 10, () => Finale.Seconds > Finale.LanternsAt + 1f ? null : "not yet");
            Do("they hang over the roofs, all lit", () =>
            {
                _middle = Lanterns.Middle;
                return Lanterns.Alight == OnTheFloor ? Shot("reduced-lanterns") : $"{Lanterns.Alight} for {OnTheFloor} golems";
            });
            Wait(1);
            Do("and don't move", () => Lanterns.Middle == _middle ? null : $"from {_middle} to {Lanterns.Middle}");
            Do("the pad's B, held", () => { Pad(JoyButton.B, true); return null; });
            Wait(0.5);
            Do("the words are the pad's, the circle filling", () =>
                Hud.Finale.Prompt == HudFinale.PadPrompt && Hud.Finale.Fill is > 0.3f and < 0.7f ? Shot("pad")
                    : $"'{Hud.Finale.Prompt}', the circle at {Hud.Finale.Fill:0.00}");
            Until("skipped to the card by pad", 2, () => Finale.CardReady ? null : "no card");
            Wait(0.1);
            Do("the ring is on Keep building; right", () =>
            {
                Pad(JoyButton.B, false);
                Pad(JoyButton.DpadRight, true);
                return Card.PadRingVisible && Card.PadStop == 0 ? null : $"ring {Card.PadRingVisible} at {Card.PadStop}";
            });
            Wait(0.1);
            Do("on Watch again; A", () =>
            {
                Pad(JoyButton.DpadRight, false);
                Shot("card-pad");
                Pad(JoyButton.A, true);
                return Card.PadStop == 1 ? null : $"at {Card.PadStop}";
            });
            Until("it plays again", 1, () => Finale.Replaying && !Finale.ShowsCard ? null : "not playing");
            Do("B, held to the card", () => { Pad(JoyButton.A, false); Pad(JoyButton.B, true); return null; });
            Until("the card again", 3, () => Finale.CardReady ? null : "no card");
            Do("B comes up, and goes down", () => { Pad(JoyButton.B, false); return null; });
            Wait(0.1);
            Do("down", () => { Pad(JoyButton.B, true); return null; });
            Until("over", 1, () => Finale.Playing ? "still playing" : null);
            Do("B comes up", () => { Pad(JoyButton.B, false); return Sandbox.Screens.AnyOpen ? "a screen is open" : null; });
        }

        private static void Pad(JoyButton button, bool down) =>
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down, Device = 0 });

        private void Publish() =>
            EventBus.Publish(new ClockTowerStageCompletedEvent(Tower.StageCount, Tower.LastStage.stageName, true, Sandbox.Clock.CurrentTick));

        private string Shot(string name)
        {
            ScenarioCapture.Shot(Runner.GetViewport(), "finale-" + name);
            return null;
        }

        protected override void Cleanup()
        {
            Press(Key.Escape, false);
            Press(Key.D, false);
            Pad(JoyButton.B, false);
            Sandbox.Motion.Reduced = false;
            ScenarioSaves.Clear();
        }
    }
}
