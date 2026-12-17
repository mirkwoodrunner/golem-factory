using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.ClockTower;
using GolemFactory.Contracts;
using GolemFactory.Diagnostics;
using GolemFactory.Player;
using GolemFactory.Menus;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The city around the workshop (docs/city-backdrop-design.md §6), with a real wheel, keys and clicks:
    /// <list type="number">
    ///   <item>From the workshop, its corner, both ends of the street, the square, the yard and the Docks, at Normal and at Wide, the city fills the view. The run clears the screen to
    ///   <see cref="Empty"/>, a colour the game never draws, so one unpainted pixel fails a windowed run.</item>
    ///   <item>It stays darker than the street (<see cref="LightingRules.CityMaxLightness"/>).</item>
    ///   <item>Its smoke drifts, hangs still while Space has the clock paused, and with Reduced motion.</item>
    ///   <item>It can't be touched: a click with a depot in hand builds nothing on a roof, and the player
    ///   can't walk onto it.</item>
    ///   <item>A contract filled by hand at the office lights its windows, in its own ward, once the crate's screen
    ///   is closed.</item>
    ///   <item>A floor row bought and the Docks opened are drawn over it.</item>
    ///   <item>A Clock Tower stage, built from deliveries, lights more when the bell strikes.</item>
    ///   <item>A save and a load bring the same windows back at once, and the finished city stays darker than the
    ///   street.</item>
    /// </list>
    /// Writes only <c>user://scenario-saves</c>.
    /// </summary>
    public sealed class CityScenario : StepScenario
    {
        private static readonly Color Empty = new Color(1f, 0f, 1f);

        private Color _clear;
        private bool _clearChanged;

        private SandboxWorld Sandbox => WorldNode.Find(Runner).Sandbox;
        private CityLayer City => Tree.GetFirstNodeInGroup(CityLayer.GroupName) as CityLayer;
        private FloorLayer Floor => Tree.Root.FindChild("Floor", true, false) as FloorLayer;
        private CameraRigNode Camera => Tree.Root.FindChild("Camera", true, false) as CameraRigNode;
        private CityLights Lights => Sandbox.CityLights;
        private CrateScreen Crates => Tree.Root.FindChild("CrateScreen", true, false) as CrateScreen;

        private int _lit;
        private int _saved;

        private static bool Windowed => DisplayServer.GetName() != "headless";

        protected override void Plan()
        {
            Do("a fresh game; the city is under the floor", () =>
            {
                Sandbox.Tutorial?.Dismiss();
                _clear = RenderingServer.GetDefaultClearColor();
                _clearChanged = true;
                RenderingServer.SetDefaultClearColor(Empty);
                if (City.SheetSize != (Vector2)CityArt.SheetSize)
                {
                    return $"the sheet is {City.SheetSize}, and CityArt expects {CityArt.SheetSize}";
                }
                if (City.PlacesSize != (Vector2)CityArt.PlacesSize)
                {
                    return $"the shops' and landmarks' sheet is {City.PlacesSize}, and CityArt expects {CityArt.PlacesSize}";
                }
                foreach (CityLandmark landmark in CityBackdrop.Landmarks)
                {
                    if (!CityArt.HasPlace(landmark))
                    {
                        return $"no picture {landmark.Width} x {landmark.Depth} cells for the {landmark.Name}";
                    }
                }
                int player = GD.Load<Texture2D>("res://art/artificer_stand_down.png").GetImage().GetUsedRect().Size.Y;
                if (CityArt.Ground <= player)
                {
                    return $"a house's ground floor is {CityArt.Ground} px, and the player stands {player}";
                }
                foreach (CityHouse house in CityBackdrop.Houses)
                {
                    int back = CityArt.BackOf(house);
                    int front = house.Depth * GridConversions.CellPixels - CityArt.WallOf(house) - back + CityArt.Eave;
                    if (back < CityArt.RidgeHeight || front > CityArt.Front)
                    {
                        return $"the house at {house.X}, {house.Y} has a roof of {back} and {front} px, and the sheet's front slope is {CityArt.Front}";
                    }
                }
                string strange = CityBackdrop.Pieces.Select(p => p.Name).FirstOrDefault(n => !CityArt.Has(n));
                if (strange != null)
                {
                    return "no picture for the piece " + strange;
                }
                if (City.ZIndex != FloorLayer.FloorZ || City.GetIndex() > Floor.GetIndex())
                {
                    return $"drawn at z {City.ZIndex}, child {City.GetIndex()}; the floor is z {Floor.ZIndex}, child {Floor.GetIndex()}";
                }
                return City.LitWindows > 0 ? null : "no window is lit";
            });

            PlanLook("workshop", new CoreVector3(0f, 0f, 0f));
            PlanLook("corner", new CoreVector3(-12f, 12f, 0f));
            PlanLook("street-west", new CoreVector3(-34f, -16f, 0f));
            PlanLook("square", new CoreVector3(0f, -29f, 0f));
            PlanLook("gate", new CoreVector3(33f, -16f, 0f));
            PlanLook("shops", new CoreVector3(-22f, -14f, 0f));
            PlanLook("church", new CoreVector3(8f, -25f, 0f));
            PlanLook("water-tower", new CoreVector3(-8f, -25f, 0f));
            PlanLook("gasworks", new CoreVector3(33f, -20f, 0f));
            PlanSmoke();
            PlanUntouchable();
            PlanContract();

            Do("two floor rows and the Docks", () =>
            {
                int north = Sandbox.Bounds.NorthExtent;
                Sandbox.TechTree.Ledger.RecordChassis(SandboxWorld.ZeppelinChassis);
                return Sandbox.FloorExpansion.TryPurchaseExpansion(free: true) && Sandbox.Bounds.NorthExtent > north
                    ? null : "no row bought: " + Sandbox.FloorExpansion.LastStatusMessage;
            });
            Until("the Docks are paved over the wharf", 2, () => Floor.DocksPainted == Docks.StartNorth ? null : "not paved");
            PlanLook("yard", new CoreVector3(4f, Sandbox.Bounds.NorthExtent, 0f));
            PlanLook("quay", new CoreVector3(60f, Docks.Bottom, 0f));
            PlanLook("docks-east", new CoreVector3(Docks.East, Docks.StartNorth, 0f));
            PlanStage();
            PlanSaveLoad();
            PlanFinished();
        }

        // --- The smoke (§4) ------------------------------------------------------------------------------

        private void PlanSmoke()
        {
            Image before = null;
            CityHouse house = default;
            void Frame(string when, bool moves, Action then = null)
            {
                Do("the smoke, " + when, () => { before = Plume(house); return null; });
                Wait(0.6);
                Do(moves ? "it has drifted" : "it hasn't moved", () =>
                {
                    int changed = Differ(before, Plume(house));
                    then?.Invoke();
                    return !Windowed || changed > 100 == moves && (moves || changed == 0) ? null : $"{changed} pixels of it changed, {when}";
                });
            }

            Do("every smoking chimney has its plume; stand by one", () =>
            {
                List<CityHouse> smoking = CityBackdrop.Houses.Where(h => h.Smokes).ToList();
                // The one nearest to somewhere on the street's west half, where nothing else in view moves.
                static Vector2 Mouth(CityHouse h) => new Vector2(h.X + h.ChimneyColumn, h.Y + h.Depth);
                static Vector2 Near(CityHouse h) =>
                    Mouth(h).Clamp(new Vector2(-34f, FloorLayout.WorldMinY), new Vector2(-15f, -FloorLayout.HalfExtent - 1));
                house = smoking.OrderBy(h => Mouth(h).DistanceTo(Near(h))).First();
                Sandbox.Interactor.Teleport(new CoreVector3(Near(house).X, Near(house).Y, 0f));
                return City.Smoke.Count == smoking.Count && Workshop.Smoke.Count == 2 ? null
                    : $"{City.Smoke.Count} plumes for {smoking.Count} chimneys, {Workshop.Smoke.Count} on the workshop";
            });
            Wait(2.5);
            Frame("the clock running", moves: true, () => ScenarioCapture.Shot(Runner.GetViewport(), "city-smoke"));
            Do("Space", () => { Tap(Key.Space); return null; });
            Wait(0.2);
            Frame("paused", moves: false);
            Do("Space again", () => { Tap(Key.Space); return null; });
            Wait(0.2);
            Frame("running again", moves: true);
            Do("Reduced motion", () => { Sandbox.Motion.Reduced = true; return null; });
            Wait(0.2);
            Frame("with Reduced motion", moves: false, () => Sandbox.Motion.Reduced = false);
        }

        private WorkshopRoofLayer Workshop => Tree.GetFirstNodeInGroup(WorkshopRoofLayer.GroupName) as WorkshopRoofLayer;

        /// <summary>The screen over a chimney's mouth, where its smoke is thickest.</summary>
        private Image Plume(CityHouse house)
        {
            if (!Windowed)
            {
                return null;
            }
            Transform2D toScreen = Runner.GetViewport().GetCanvasTransform();
            Vector2 mouth = CityLayer.SmokeFrom(house);
            var world = new Rect2(mouth + new Vector2(-16f, -90f), new Vector2(56f, 88f));
            float scale = Tree.Root.ContentScaleFactor;
            var on = new Rect2I((Vector2I)(toScreen * world.Position * scale), (Vector2I)(world.Size * toScreen.Scale * scale));
            Image image = Runner.GetViewport().GetTexture().GetImage();
            if (!new Rect2I(Vector2I.Zero, image.GetSize()).Encloses(on))
            {
                throw new InvalidOperationException($"the plume at {on} is off the screen");
            }
            return image.GetRegion(on);
        }

        private static int Differ(Image a, Image b)
        {
            int changed = 0;
            for (int y = 0; a != null && y < a.GetHeight(); y++)
            {
                for (int x = 0; x < a.GetWidth(); x++)
                {
                    changed += a.GetPixel(x, y) == b.GetPixel(x, y) ? 0 : 1;
                }
            }
            return changed;
        }

        // --- The windows (docs/city-backdrop-design.md §3) -----------------------------------------------

        private void PlanContract()
        {
            ContractDefinition first = null;
            string good = null;
            Do("the first contract posts; out at the office", () =>
            {
                first = Sandbox.Contracts.Sequence[0];
                foreach (string seen in first.postWhenSeen.Concat(first.asks.Select(a => a.itemType)))
                {
                    Sandbox.TechTree.Ledger.RecordItem(seen);
                }
                Sandbox.Interactor.Teleport(new CoreVector3(TownSquare.OfficeCell.x, TownSquare.OfficeCell.y - 1, 0f));
                return null;
            });
            Until("posted", 2, () => Sandbox.Contracts.State == ContractState.Posted ? null : "nothing posted");
            Do("taken, and all but one of its goods in", () =>
            {
                if (!Sandbox.Contracts.Accept())
                {
                    return "not taken";
                }
                good = first.asks[first.asks.Count - 1].itemType;
                foreach (var ask in first.asks)
                {
                    Sandbox.Contracts.OfficeBuffer.Deposit(ask.itemType, ask.quantity - (ask.itemType == good ? 1 : 0));
                }
                Sandbox.Buffers.Deposit(Sandbox.StockpileBufferId, good, 1);
                return null;
            });
            Until("the camera is at the office", 4, () =>
                Camera.GlobalPosition.DistanceTo(GridConversions.CellToWorld(TownSquare.OfficeCell)) < 2f * GridConversions.CellPixels ? null : "still gliding");
            Do("I, for the office's crate", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "city-contract-before");
                Tap(Key.I);
                return null;
            });
            Wait(0.3);
            Do("click the last one in", () =>
            {
                _lit = City.LitWindows;
                if (!Crates.IsOpen || !Crates.PackRows.TryGetValue(good, out Button row))
                {
                    return $"crate screen open {Crates.IsOpen}, no {good} to click";
                }
                Click(row);
                return null;
            });
            Until("filled", 2, () => Sandbox.Contracts.Done.Contains(first.name) ? null : $"{Sandbox.Contracts.Remaining(good)} {good} still asked for");
            Wait(0.6);
            Do("the city waits behind the screen; Escape", () =>
            {
                if (!Crates.IsOpen || City.LitWindows != _lit)
                {
                    return $"screen open {Crates.IsOpen}, {City.LitWindows - _lit} windows came on unseen";
                }
                Tap(Key.Escape);
                return null;
            });
            Wait(1.0);
            Do("some are on, and more to come", () =>
            {
                int more = City.LitWindows - _lit;
                return more > 0 && more < CityLights.PerContract ? null : $"{more} of {CityLights.PerContract} after a second";
            });
            Until("its windows are lit", 3, () => City.LitWindows == _lit + CityLights.PerContract ? null : $"{City.LitWindows - _lit} of {CityLights.PerContract}");
            Do("and no more than those", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "city-contract-after");
                Log($"a contract filled by hand lit {CityLights.PerContract} windows");
                return Lights.Waking || City.LitWindows != Lights.LitCount() ? $"drew {City.LitWindows}, Core says {Lights.LitCount()}" : null;
            });
        }

        private void PlanStage()
        {
            Do("the Clock Tower's first stage nearly built; its goods delivered, as a golem pushes", () =>
            {
                _lit = City.LitWindows;
                Sandbox.Interactor.Teleport(new CoreVector3(0f, TownSquare.Bottom + 2, 0f));
                ClockTowerSite site = Sandbox.ClockTower.Site;
                site.RestoreProgress(0, site.ActiveStage.RequiredProgressUnits() - 1, false);
                if (!Sandbox.Endpoints.TryGetEndpoint(TownSquare.TowerCentre, out IItemEndpoint endpoint))
                {
                    return "no endpoint on the tower";
                }
                foreach (StageDemand demand in site.ActiveStage.demands)
                {
                    for (int i = 0; i < demand.ratePerMinute; i++)
                    {
                        if (!endpoint.TryGive(new Belts.ItemStack { ItemType = demand.itemType }))
                        {
                            return "the tower refused " + demand.itemType;
                        }
                    }
                }
                return null;
            });
            Until("the stage is built, the camera on its way", 3, () =>
                Sandbox.ClockTower.Site.StageIndex == 1 && Sandbox.Camera.TowerPhase == TowerEventPhase.GlideIn ? null
                    : $"stage {Sandbox.ClockTower.Site.StageIndex}, {Sandbox.Camera.TowerPhase}");
            Until("the bell; the city waited for it", 4, () =>
            {
                if (Sandbox.Camera.TowerRevealed)
                {
                    return null;
                }
                return City.LitWindows == _lit ? "no bell yet" : throw new InvalidOperationException("windows came on before the bell");
            });
            Until("a stage's windows are lit", 4, () => !Lights.Waking && City.LitWindows > _lit + CityLights.All.Count / 50 ? null : $"{City.LitWindows - _lit} more");
            Do("seen", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "city-stage");
                Log($"a tower stage lit {City.LitWindows - _lit} at the bell");
                return null;
            });
            Until("the camera is back", 4, () => Sandbox.Camera.TowerPhase == TowerEventPhase.None ? null : "still at the tower");
        }

        private void PlanSaveLoad()
        {
            string path = null;
            Do("saved; then more is done", () =>
            {
                ScenarioSaves.Clear();
                path = SaveSlots.PathIn(SavePaths.Folder, "slot-1");
                Sandbox.SaveTo(path);
                _saved = City.LitWindows;
                FinishTheCity();
                return null;
            });
            Wait(0.5);
            Do("loaded", () =>
            {
                if (City.LitWindows <= _saved)
                {
                    return "nothing came on to lose";
                }
                Sandbox.LoadFrom(path);
                return null;
            });
            Wait(0.05);
            Do("the windows are as they were saved, at once", () =>
                City.LitWindows == _saved && !Lights.Waking ? null : $"{City.LitWindows} lit, {_saved} saved");
        }

        private void PlanFinished()
        {
            Do("every contract filled and the tower finished", () => { FinishTheCity(); Lights.Settle(); return null; });
            Wait(0.1);
            PlanLook("finished-square", new CoreVector3(6f, -29f, 0f));
            PlanLook("finished-workshop", new CoreVector3(0f, 0f, 0f));
            PlanLook("finished-street", new CoreVector3(-30f, -16f, 0f));
            Do("three in five are lit", () =>
            {
                float share = City.LitWindows / (float)CityLights.All.Count;
                Log($"{share:P0} lit at the end");
                return share > 0.6f && share < 0.64f ? null : $"{share:P0} lit";
            });
        }

        private void FinishTheCity()
        {
            Sandbox.Contracts.Restore(new Save.ContractsEntry { done = Sandbox.Contracts.Sequence.Select(c => c.name).ToList() });
            Sandbox.ClockTower.Site.RestoreProgress(Sandbox.ClockTower.Site.StageCount, 0L, true);
        }

        protected override void Cleanup()
        {
            ScenarioSaves.Clear();
            if (_clearChanged)
            {
                RenderingServer.SetDefaultClearColor(_clear);
            }
        }

        private void PlanLook(string name, CoreVector3 from)
        {
            Do("stand: " + name, () =>
            {
                Sandbox.Interactor.Teleport(from);
                return null;
            });
            Until("the camera arrives: " + name, 4, () =>
                Camera.GlobalPosition.DistanceTo(GridConversions.PointToWorld(new Compat.Vector2(from.x, from.y))) < 6f ? null : "still gliding");
            Do("look: " + name, () => Look(name + "-normal"));
            Do("wheel out: " + name, () => { Wheel(MouseButton.WheelDown); return null; });
            Until("wide: " + name, 3, () => Camera.OrthographicSize > CameraRigRules.MaxOrthographicSize - 0.02f ? null : $"size {Camera.OrthographicSize}");
            Do("look wide: " + name, () => Look(name + "-wide"));
            Do("wheel in: " + name, () => { Wheel(MouseButton.WheelUp); return null; });
            Until("normal: " + name, 3, () => Camera.OrthographicSize < CameraRigRules.DefaultOrthographicSize + 0.02f ? null : $"size {Camera.OrthographicSize}");
        }

        /// <summary>The view is all ground, floor or city, and the city in it is darker than the street.</summary>
        private string Look(string name)
        {
            ScenarioCapture.Shot(Runner.GetViewport(), "city-" + name);
            Transform2D toWorld = Runner.GetViewport().GetCanvasTransform().AffineInverse();
            Rect2 screen = Runner.GetViewport().GetVisibleRect();
            var view = new Rect2(toWorld * screen.Position, Vector2.Zero);
            view = view.Expand(toWorld * screen.End);
            if (!CityLayer.Covers.Encloses(view))
            {
                return $"{name}: the view {view} is past the city's edge {CityLayer.Covers}";
            }
            if (!Windowed)
            {
                return null;
            }
            Image image = Runner.GetViewport().GetTexture().GetImage();
            List<Rect2> hud = Tree.Root.FindChildren("*", nameof(Control), true, false).OfType<Control>()
                .Where(c => c.IsVisibleInTree() && c.Size.X < 600f && c.Size.Y < 400f).Select(c => c.GetGlobalRect()).ToList();
            double light = 0;
            int count = 0;
            for (int y = 2; y < image.GetHeight(); y += 4)
            {
                for (int x = 2; x < image.GetWidth(); x += 4)
                {
                    Color pixel = image.GetPixel(x, y);
                    Vector2 at = new Vector2(x, y) / Tree.Root.ContentScaleFactor; // the canvas's pixel, not the window's
                    if (pixel.R > 0.9f && pixel.G < 0.1f && pixel.B > 0.9f)
                    {
                        return $"{name}: nothing is drawn at {x}, {y} (cell {GridConversions.WorldToCell(toWorld * at)})";
                    }
                    CoreVector2Int cell = GridConversions.WorldToCell(toWorld * at);
                    if (CityBackdrop.IsKept(cell.x, cell.y) || hud.Any(r => r.HasPoint(at)))
                    {
                        continue;
                    }
                    light += Lightness(pixel);
                    count++;
                }
            }
            if (count < 200)
            {
                return null; // no city to speak of in this view
            }
            light /= count;
            Log($"{name} {light:0.000}");
            return light <= LightingRules.CityMaxLightness ? null
                : $"{name}: the city's mean lightness is {light:0.000}, over {LightingRules.CityMaxLightness}";
        }

        private void PlanUntouchable()
        {
            // The workshop's west wall is at x -12.5, and the first houses stand past the lane behind it.
            CityHouse house = CityBackdrop.Houses.First(h => h.X + h.Width - 1 >= -16 && h.X + h.Width - 1 <= -14 && h.Y >= -4 && h.Y <= 2);
            var roof = new CoreVector2Int(house.X + house.Width - 1, house.Y + 1);
            CoreVector2Int floor = new CoreVector2Int(-9, roof.y);
            Do("by the west wall, a Depot in hand and paid for", () =>
            {
                Sandbox.Interactor.Teleport(new CoreVector3(-12f, roof.y, 0f));
                Tap(Key.Key1);
                return null;
            });
            Wait(1.2);
            Do("point at a roof", () =>
            {
                if (Sandbox.Build.ActivePrefab == null)
                {
                    return "key 1 put nothing in hand";
                }
                EndgameLoad.Grant(Sandbox, Sandbox.Build.ActivePrefab.Cost);
                PointAt(OnScreen(roof));
                return null;
            });
            Wait(0.2);
            Do("click the roof", () => { Click(OnScreen(roof)); return null; });
            Wait(0.2);
            Do("nothing is built there; point at the floor", () =>
            {
                ScenarioCapture.Shot(Runner.GetViewport(), "city-roof-click");
                if (Sandbox.Grid.IsOccupied(roof))
                {
                    return "a depot stands on a roof";
                }
                PointAt(OnScreen(floor));
                return null;
            });
            Wait(0.2);
            Do("click the floor", () => { Click(OnScreen(floor)); return null; });
            Until("the floor's depot", 1, () => Sandbox.Grid.IsOccupied(floor) ? null : "nothing on the floor either");
            Do("hand empty", () => { Tap(Key.Escape); return null; });
            Wait(0.2);
            Do("walk west", () => { Press(Key.A, true); return null; });
            Wait(1.0);
            Do("the wall stops the player", () =>
            {
                Press(Key.A, false);
                float x = Sandbox.Interactor.Position.x;
                return x >= -FloorLayout.HalfExtent - 0.01f ? null : $"walked to x {x:0.00}";
            });
        }

        private Vector2 OnScreen(CoreVector2Int cell) =>
            Runner.GetViewport().GetCanvasTransform() * GridConversions.CellToWorld(cell);

        private void Wheel(MouseButton button)
        {
            Vector2 at = Tree.Root.GetVisibleRect().GetCenter();
            foreach (bool pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, Position = at, GlobalPosition = at });
            }
        }

        private static double Lightness(Color c)
        {
            static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            return 0.2104542553 * Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
                + 0.7936177850 * Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
                - 0.0040720468 * Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        }
    }
}
