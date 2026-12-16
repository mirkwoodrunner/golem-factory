using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Diagnostics;
using GolemFactory.Player;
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
    ///   <item>It can't be touched: a click with a depot in hand builds nothing on a roof, and the player
    ///   can't walk onto it.</item>
    ///   <item>A floor row bought and the Docks opened are drawn over it.</item>
    /// </list>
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
            PlanUntouchable();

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
        }

        protected override void Cleanup()
        {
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
