using Godot;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.World;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The workshop from inside and from the street (docs/city-backdrop-design.md §2a), with real keys, the wheel
    /// and the pointer, over <see cref="StreetFixture"/>'s golems:
    /// <list type="number">
    ///   <item>Inside, the roof is off and the city is dimmed, its lit windows as many as ever.</item>
    ///   <item>Walked out of the shop front, the roof is on and the city isn't dimmed.</item>
    ///   <item>Under the roof a stopped golem still shows its badge, a waiting one doesn't, and the pointer
    ///   finds neither.</item>
    ///   <item>A build tool takes the roof off, and so does the alert strip's golem, until the player walks.</item>
    ///   <item>A bought floor row is roofed. Walked back in, it's as it was.</item>
    ///   <item>In the square, the City Office goes see-through as the player walks behind it, and for a build tool.</item>
    /// </list>
    /// </summary>
    public sealed class RoofScenario : StreetFixture
    {
        private WorkshopRoofLayer Roof => Tree.GetFirstNodeInGroup(WorkshopRoofLayer.GroupName) as WorkshopRoofLayer;
        private CityLayer City => Tree.GetFirstNodeInGroup(CityLayer.GroupName) as CityLayer;
        private ShellNode Shell => Tree.GetFirstNodeInGroup(ShellNode.GroupName) as ShellNode;
        private CityOfficeView Office => (Tree.GetFirstNodeInGroup(BuildingsLayer.GroupName) as BuildingsLayer)?.Office;
        private GolemHoverNode Hover => Tree.Root.FindChild("GolemHover", true, false) as GolemHoverNode;

        private static void Hold(Key key, bool down) =>
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });

        private void Wheel(MouseButton button)
        {
            Vector2 at = Viewport.GetVisibleRect().GetCenter();
            foreach (bool pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, Position = at, GlobalPosition = at });
            }
        }

        private string Inside() =>
            Roof.Visible ? $"the roof shows, {Roof.Modulate.A:0.00}"
            : CityTint(World.Sky.Light.Houses * World.Sky.Light.CityFromIndoors);

        /// <summary>The houses as they end up on screen, under the whole world's tint: the hour's light, and this on top of it.</summary>
        private string CityTint(Compat.Color onTop)
        {
            Color wanted = Ugui.ToGodot(World.Sky.Light.Outdoors * onTop);
            Color drawn = City.HousesTint * Shell.Ambient.Color;
            return Mathf.Abs(drawn.R - wanted.R) < 0.01f && Mathf.Abs(drawn.G - wanted.G) < 0.01f && Mathf.Abs(drawn.B - wanted.B) < 0.01f
                ? null : $"the city's tint is {drawn}, not {wanted}";
        }

        private string RoofOn() => Roof.Visible && Roof.Modulate.A > 0.99f ? null : $"the roof is {(Roof.Visible ? Roof.Modulate.A : 0f):0.00} on";

        private string Street() => RoofOn() ?? CityTint(World.Sky.Light.Houses);

        protected override void Plan()
        {
            int lit = 0;
            GolemNode waiting = null, stopped = null;

            Do("the art, and the golems", () =>
            {
                World.Tutorial?.Dismiss();
                ProgramTheStuck();
                waiting = NodeOf(P);
                stopped = NodeOf(N);
                lit = City.LitWindows;
                return Roof.DrawnSheetSize != WorkshopRoofLayer.SheetSize || Roof.DrawnGlowSize != WorkshopRoofLayer.SheetSize
                    ? $"the roof's sheets are {Roof.DrawnSheetSize} and {Roof.DrawnGlowSize}" : Inside();
            });
            Until("one waits and one has stopped, both saying so", 5, () =>
                Is(waiting, GolemMood.Waiting) ?? Is(stopped, GolemMood.Stalled) ?? (waiting.BadgeVisible && stopped.BadgeVisible ? null : "a badge is missing"));
            Do("capture it, and go to the shop front", () =>
            {
                ScenarioCapture.Shot(Viewport, "roof-inside");
                Stand(-12f, -11f); // so that on the street, wide, N is clear of the HUD
                return null;
            });
            Wait(1.2);
            Do("still inside, by the open front; S", () =>
            {
                ScenarioCapture.Shot(Viewport, "roof-front");
                Hold(Key.S, true);
                return Inside();
            });
            float seen = 0f;
            Until("the roof comes on as the player steps out", 3, () =>
            {
                float shown = Roof.Visible ? Roof.Modulate.A : 0f;
                seen = shown is > 0.1f and < 0.9f ? shown : seen;
                return Street();
            });
            Do("out on the cobbles", () =>
            {
                Hold(Key.S, false);
                Log.Add($"walked out to y {World.Interactor.Position.y:0.0}: the roof faded on past {seen:0.00}");
                return World.Interactor.Position.y > -FloorLayout.HalfExtent - 0.5f ? "the roof came on over a player inside"
                    : seen == 0f ? "it didn't fade"
                    : City.LitWindows != lit ? $"{City.LitWindows} windows lit, {lit} before" : null;
            });
            Wait(0.8);
            Do("capture it; wheel out", () =>
            {
                ScenarioCapture.Shot(Viewport, "roof-street");
                Wheel(MouseButton.WheelDown);
                Stand(-12f, -13f);
                return null;
            });
            Until("wide", 3, () => World.Camera.TargetSize >= CameraRigRules.MaxOrthographicSize ? null : $"size {World.Camera.TargetSize}");
            Wait(1.2);
            Until("under the roof, the stopped golem's badge shows and the waiting one's doesn't", 2, () =>
                !stopped.BadgeVisible || !Viewport.GetVisibleRect().Encloses(stopped.BadgeRect) ? "the stopped golem's badge isn't on screen" : waiting.BadgeVisible ? "the waiting golem's badge is over the roof" : null);
            Do("capture it; point at the stopped golem", () =>
            {
                ScenarioCapture.Shot(Viewport, "roof-street-wide");
                PointAtCell(N.Cell);
                return null;
            });
            Wait(0.6);
            Do("the roof is in the way; 1 for a Depot", () =>
            {
                if (Hover.Hovered != null)
                {
                    return "hovering " + Hover.Hovered.GolemId + " through the roof";
                }
                Tap(Key.Key1);
                return null;
            });
            Until("a tool in hand takes the roof off, the city as it was", 2, () =>
                !World.Build.IsBuildToolActive ? "no tool in hand" : Roof.Visible ? "the roof is still there" : CityTint(World.Sky.Light.Houses));
            Until("and the golem can be pointed at", 1, () => Hover.Hovered == N ? null : "nothing hovered");
            Do("capture it; Escape", () =>
            {
                ScenarioCapture.Shot(Viewport, "roof-building");
                Tap(Key.Escape);
                return null;
            });
            Until("the roof is back", 2, RoofOn);

            Do("the alert strip's golem, inside", () => World.FocusNextAlert() != null ? null : "no golem to go to");
            Until("the camera's on it, so the roof is off and the city dimmed", 2, Inside);
            Do("walk", () => { Hold(Key.D, true); return null; });
            Until("the view is back on the street", 2, Street);
            Do("stop; buy a floor row", () =>
            {
                Hold(Key.D, false);
                return World.FloorExpansion.TryPurchaseExpansion(free: true) ? null : World.FloorExpansion.LastStatusMessage;
            });
            Until("the roof reaches the new back wall", 1, () =>
                Roof.DrawnNorth == World.Bounds.NorthExtent ? null : $"drawn to {Roof.DrawnNorth}, the floor is at {World.Bounds.NorthExtent}");
            Do("W, back in", () => { Hold(Key.W, true); return null; });
            Until("as it was", 3, Inside);
            Do("done", () =>
            {
                Hold(Key.W, false);
                Stand(TownSquare.OfficeCell.x - 3f, TownSquare.OfficeOrigin.y + 2.4f);
                return null;
            });
            Wait(0.5);
            Do("beside the City Office; D", () =>
            {
                Hold(Key.D, true);
                return Office.Solid == 1f ? null : $"the office is {Office.Solid:0.00} solid with nothing behind it";
            });
            Until("behind it, the player is seen through it", 2, () =>
                Office.Solid == CityOfficeView.SeeThrough && World.Interactor.Position.x > TownSquare.OfficeCell.x - 0.5f
                    ? null : $"{Office.Solid:0.00} solid, the player at x {World.Interactor.Position.x:0.0}");
            Do("stop and capture it; then in front, with a tool", () =>
            {
                Hold(Key.D, false);
                if (World.Interactor.Position.x > TownSquare.OfficeCell.x + 1.5f)
                {
                    return "already past it";
                }
                ScenarioCapture.Shot(Viewport, "roof-office-behind");
                Stand(TownSquare.OfficeCell.x, TownSquare.OfficeOrigin.y - 1f);
                return null;
            });
            Until("solid again in front of it", 2, () => Office.Solid == 1f ? null : $"{Office.Solid:0.00} solid");
            Wait(0.8);
            Do("capture it; 1", () => { ScenarioCapture.Shot(Viewport, "roof-office"); Tap(Key.Key1); return null; });
            Until("a tool shows the ground behind it", 2, () => Office.Solid == CityOfficeView.SeeThrough ? null : $"{Office.Solid:0.00} solid");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("solid", 2, () => Office.Solid == 1f ? null : $"{Office.Solid:0.00} solid");
            Do("finish", () =>
            {
                Log.Add("a stopped golem's badge over the roof, a waiting one's under it; a tool and an alert each took it off");
                return null;
            });
        }
    }
}
