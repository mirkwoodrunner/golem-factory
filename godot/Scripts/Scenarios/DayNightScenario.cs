using System;
using System.Linq;
using Godot;
using GolemFactory.Civic;
using GolemFactory.Compat;
using GolemFactory.Golems;
using GolemFactory.Menus;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;
using Color = Godot.Color;
using Vector2 = Godot.Vector2;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// Day and night (docs/day-night-design.md §7, all three steps), with real keys and clicks, over
    /// <see cref="StreetFixture"/>'s golems:
    /// <list type="number">
    ///   <item>At noon, dusk, midnight and dawn: the player walks out of the shop front and back in. The world, the houses,
    ///   the windows and the workshop's roof are drawn in the hour's light. Windowed, the city's pixels are no
    ///   lighter than the street.</item>
    ///   <item>As many windows are lit at every hour, and they stand out most at midnight.</item>
    ///   <item>The clock's hands and its plate, pointed at, tell the hour. The street's lamps are lit at dusk and midnight, and
    ///   not by day: they go on at 6 PM and out at 6 AM.</item>
    ///   <item>With the lamps, the cart hangs a lit lantern, and the shops' light lies on the lane. The City Office's windows
    ///   have the city's tint.</item>
    ///   <item>At dusk, Space stops the light with the clock.</item>
    ///   <item>The setting keeps it day, and gives the night back.</item>
    ///   <item>A save made at dusk and loaded at dawn opens at dusk.</item>
    ///   <item>The tower strikes at 8 in the evening and the morning once it's finished, and never before.</item>
    /// </list>
    /// Writes only <c>user://scenario-saves</c>. The hours between are run through on the factory's own clock.
    /// </summary>
    public sealed class DayNightScenario : StreetFixture
    {
        private CityLayer City => Tree.GetFirstNodeInGroup(CityLayer.GroupName) as CityLayer;
        private ShellNode Shell => Tree.GetFirstNodeInGroup(ShellNode.GroupName) as ShellNode;
        private WorkshopRoofLayer Roof => Tree.GetFirstNodeInGroup(WorkshopRoofLayer.GroupName) as WorkshopRoofLayer;
        private ManagementScreen Management => Tree.Root.FindChild("Management", true, false) as ManagementScreen;
        private WorldSky Sky => World.Sky;
        private HudOverlay Hud => Tree.Root.FindChild("Hud", true, false) as HudOverlay;
        private CityDressingView Dressing => CityDressingView.Find(Tree.Root);
        private DressingSite[] Lamps => World.Dressing.Sites.Where(s => s.Plot.name is "Street_LampWest1" or "Street_LampWest2").ToArray();

        private CityOfficeView Office => (Tree.GetFirstNodeInGroup(BuildingsLayer.GroupName) as BuildingsLayer)?.Office;
        private CartSpotView[] Carts => Tree.Root.FindChildren("*", "Node2D", true, false).OfType<CartSpotView>().Where(v => v.Spot.Cart != null).ToArray();

        private static bool Windowed => DisplayServer.GetName() != "headless";

        // How far the lit windows stand out from the city round them, by the hour, in light.
        private double _noonGlow, _midnightGlow;

        protected override void Plan()
        {
            int lit = 0;
            Do("a new game's first morning, indoors", () =>
            {
                World.Tutorial?.Dismiss();
                ProgramTheStuck();
                lit = City.LitWindows;
                return Sky.Hour is < 8f or > 8.2f ? $"it starts at {Sky.Hour}" : lit == 0 ? "no window is lit" : Drawn(indoors: true);
            });
            Do("two golems out on the street, one stopped and one with no steam, and a lamp of each kind", () =>
            {
                N.SetPlacement(new CoreVector2Int(-15, -16), Facing.East);
                X.SetPlacement(new CoreVector2Int(-9, -18), Facing.East);
                World.Dressing.Restore(Lamps.Select((s, i) => new Save.DressingEntry { plot = s.Plot.name, piece = s.Kind.pieces[i].name }));
                return null;
            });

            PlanHour("noon", 12f, LightingRules.Day, () => lit);
            PlanLamps("just before 6 PM", 17.8f, on: true);
            PlanHour("dusk", 18.5f, LightingRules.Dusk, () => lit);
            PlanPause();
            PlanSave();
            PlanHour("midnight", 0f, LightingRules.Night, () => lit);
            PlanLook("midnight-cart", () => { Compat.Vector2Int at = Carts[0].Spot.Cell; Stand(at.x + 5f, at.y - 1f); });
            PlanLook("midnight-square", () => Stand(TownSquare.OfficeCell.x - 4f, TownSquare.OfficeCell.y - 2f));
            Do("back indoors", () => { Stand(-12f, -11f); return null; });
            Until("under the room's lamps", 4, () => Drawn(indoors: true));
            PlanSetting();
            PlanLamps("just before 6 AM", 5.8f, on: false);
            PlanHour("dawn", 6.5f, LightingRules.Dawn, () => lit);
            PlanLoad();
            PlanBell();

            Do("the windows stand out most at midnight", () =>
            {
                if (!Windowed)
                {
                    return null;
                }
                Log.Add($"a lit window is {_noonGlow:0.00} lighter than the city round it at noon and {_midnightGlow:0.00} at midnight");
                return _midnightGlow > _noonGlow + 0.1 ? null : $"{_midnightGlow:0.00} lighter than the houses at midnight, {_noonGlow:0.00} at noon";
            });
        }

        private void PlanHour(string name, float hour, SkyLight light, Func<int> lit)
        {
            Do($"on to {name}, indoors by the shop front", () =>
            {
                RunTo(hour);
                Stand(-12f, -11f);
                return null;
            });
            Wait(1.2);
            Do($"{name} indoors; S", () =>
            {
                ScenarioCapture.Shot(Viewport, "day-night-" + name + "-indoors");
                string problem = Near(Sky.Light.Outdoors, light.Outdoors) ?? Drawn(indoors: true) ?? Pixels(name + " indoors", out _);
                PointAt((Hud.Clock.Body.GetGlobalRect().Position + new Vector2(12f, 24f)) * Tree.Root.ContentScaleFactor);
                return problem;
            });
            Wait(0.1);
            Do($"{name}: the clock tells the hour; S", () =>
            {
                ScenarioCapture.Shot(Viewport, "day-night-" + name + "-clock");
                string problem = Clock();
                PointAt(Viewport.GetVisibleRect().Size * Tree.Root.ContentScaleFactor / 2f);
                Hold(Key.S, true);
                return problem;
            });
            Until($"{name}: out on the cobbles, in the sky's light", 3, () => Drawn(indoors: false));
            Do($"{name}: stop", () => { Hold(Key.S, false); Stand(-12f, -15f); return null; });
            Wait(1.2);
            Do($"{name} outdoors; W", () =>
            {
                ScenarioCapture.Shot(Viewport, "day-night-" + name);
                string problem = Pixels(name, out double glow);
                if (name == "noon")
                {
                    _noonGlow = glow;
                }
                if (name == "midnight")
                {
                    _midnightGlow = glow;
                }
                Hold(Key.W, true);
                return problem ?? LampsAre(DayCycle.LampsLitAt(hour)) ?? SmallLights(DayCycle.LampsLitAt(hour)) ?? (City.LitWindows == lit() ? null : $"{City.LitWindows} windows lit at {name}, {lit()} in the morning");
            });
            Until($"{name}: back in, under the room's lamps", 3, () => Drawn(indoors: true));
            Do($"{name}: stop again", () => { Hold(Key.W, false); return null; });
        }

        private void PlanLook(string name, Action go)
        {
            Do("to the " + name, () => { go(); return null; });
            Wait(1.5);
            Do("capture it", () => { ScenarioCapture.Shot(Viewport, "day-night-" + name); return null; });
        }

        private void PlanLamps(string when, float hour, bool on)
        {
            Do("on to " + when, () => { RunTo(hour); return null; });
            Wait(0.1);
            Do($"{when}: the lamps haven't changed", () => LampsAre(!on));
            Until($"and then they {(on ? "go on" : "go out")}, on the hour", 15, () =>
                LampsAre(on) ?? (Math.Abs(Sky.Hour - MathF.Round(Sky.Hour)) < 0.04f ? null : $"they changed at {Sky.Hour}"));
        }

        /// <summary>Both kinds of lamp are in the picture for it, and throw light or don't.</summary>
        private string LampsAre(bool on) => Lamps.Select(s =>
        {
            string art = on ? s.Piece.sprite : s.Piece.unlitSprite;
            return Dressing.PieceArt(s) == art && Dressing.IsLampLit(s) == on ? null
                : $"{DayCycle.Describe(Sky.Ticks)}: {s.Plot.plotName} is drawn as {Dressing.PieceArt(s)}, its light {(Dressing.IsLampLit(s) ? "on" : "off")}";
        }).FirstOrDefault(p => p != null);

        /// <summary>A cart's lantern goes with the lamps; the shops' light on the lane fades in with the dark.</summary>
        private string SmallLights(bool on)
        {
            CartSpotView[] carts = Carts;
            CartSpotView wrong = carts.FirstOrDefault(c => c.LanternShown != (on ? "cart_lantern" : "cart_lantern_out") || c.Spill > 0f != on);
            float shops = City.SpillTint.A;
            return carts.Length == 0 ? "no cart on the street"
                : City.SpillPatches.Any(n => n is < 2 or > 4) ? "the shops' patches of light are " + string.Join(", ", City.SpillPatches)
                : wrong != null ? $"{DayCycle.Describe(Sky.Ticks)}: a cart wears {wrong.LanternShown}, its light {wrong.Spill}"
                : Math.Abs(shops - Sky.Light.Spill) > 0.02f ? $"the shops' light on the lane is {shops}, not {Sky.Light.Spill}" : null;
        }

        private TowerClock TowerFace => Tree.Root.FindChild("TowerClock", true, false) as TowerClock;

        /// <summary>The tower's hands point where the HUD's do, and its glass is lit at night alone.</summary>
        private void PlanTowerClock(string when, float lit)
        {
            PlanLook("tower-" + when.Replace(":", "").Replace(" ", "-"), () => Stand(TownSquare.TowerCentre.x + 4f, TownSquare.TowerCentre.y + 3f));
            Do("the tower's clock at " + when, () =>
            {
                TowerClock face = TowerFace;
                if (face == null || !face.IsVisibleInTree())
                {
                    return "the finished tower has no clock";
                }
                if (Math.Abs(face.LongTurn - Sky.Hour % 1f) > 0.02f || Math.Abs(face.ShortTurn - Sky.Hour % 12f / 12f) > 0.005f)
                {
                    return $"its hands are at {face.LongTurn:0.00} and {face.ShortTurn:0.00} turns, at {Sky.Hour:0.00}";
                }
                return Math.Abs(face.GlowTint.A - lit) < 0.02f ? Near(face.GlowTint * Shell.Ambient.Color, Sky.Light.Outdoors * Sky.Light.Windows, "the tower's glass")
                    : $"its glass is lit {face.GlowTint.A:0.00}";
            });
        }

        private void PlanBell()
        {
            int Struck() => World.Audio.Requested(Audio.AudioRules.TowerBell);
            void At(float hour, string when, int strokes)
            {
                Do($"on to just before {when}", () => { RunTo(hour - 0.1f); return null; });
                Wait(0.1);
                Do("not yet", () => Struck() == strokes - 1 ? null : $"{Struck()} strikes before {when}");
                Until($"it strikes at {when}", 10, () => Struck() == strokes ? Sky.Hour - hour is >= 0f and < 0.05f ? null : $"it struck at {Sky.Hour}" : $"{Struck()} strikes");
            }
            Do("two days and no strike: the tower isn't built. Now it stands", () =>
            {
                if (Struck() > 0)
                {
                    return $"{Struck()} strikes from no tower";
                }
                World.ClockTower.Site.RestoreProgress(World.ClockTower.Site.StageCount, 0L, true);
                return TowerFace == null ? null : "the unfinished tower has a clock";
            });
            At(20f, "8 PM", 1);
            PlanTowerClock("8 PM", lit: 1f);
            At(8f, "8 AM", 2);
            PlanTowerClock("8 AM", lit: 0f);
            Do("on to 3:30 in the afternoon", () => { RunTo(15.5f); return null; });
            PlanTowerClock("3:30 PM", lit: 0f);
            Do("the bell", () => { Log.Add("the finished tower struck at 8 PM and 8 AM, and the unfinished one never"); return null; });
        }

        /// <summary>The hands as drawn, and the plate, give the sky's hour.</summary>
        private string Clock()
        {
            float hour = Sky.Hour;
            float handsSay = MathF.Round(Hud.Clock.ShortTurn * 12f - Hud.Clock.LongTurn) + Hud.Clock.LongTurn;
            return Math.Abs(handsSay - hour % 12f) > 0.02f ? $"the hands say {handsSay}, and it's {hour}"
                : !Hud.Clock.HintText.StartsWith(DayCycle.Describe(Sky.Ticks) + "\n") ? $"the plate says '{Hud.Clock.HintText}' at {DayCycle.Describe(Sky.Ticks)}"
                : HudCheck.Problem(Tree);
        }

        private void PlanPause()
        {
            int version = 0;
            Do("Space, at dusk", () => { Tap(Key.Space); return null; });
            Until("the clock is paused", 1, () => World.Clock.State == Simulation.ClockState.Paused ? null : "still running");
            Wait(0.1);
            Do("the light", () => { version = Sky.Version; return null; });
            Wait(2.5);
            Do("hasn't moved; Space", () => { Tap(Key.Space); return Sky.Version == version ? null : "it got darker while the game was paused"; });
            Until("and goes on with the clock", 3, () => Sky.Version > version ? null : "it stands still");
        }

        private void PlanSetting()
        {
            foreach (bool on in new[] { false, true })
            {
                string state = on ? "on" : "off";
                Do("Tab, at midnight", () => { Tap(Key.Tab); return null; });
                Until("Management opens", 0.5, () => Management.IsOpen ? null : "not open");
                Do("click the Settings tab", () => { Click(Management.TabButtons[UI.ManagementTab.Settings]); return null; });
                Until("Settings shows", 0.5, () => Management.TabContent[UI.ManagementTab.Settings].Visible ? null : "not showing");
                Do($"click Day and night {state}", () => { Click(Management.Settings.DayAndNight); return null; });
                Until($"it's {state}", 0.5, () => GameSettingsStore.Current.DayAndNight == on ? null : "the click didn't take");
                Do("capture it; Escape", () => { ScenarioCapture.Shot(Viewport, "day-night-setting-" + state); Tap(Key.Escape); return null; });
                Until("Management closes", 0.5, () => !Management.IsOpen ? null : "still open");
                Do($"the light is {(on ? "the night's" : "the day's")}, and it's still night by the clock", () =>
                    Near(Sky.Light.Outdoors, (on ? LightingRules.Night : LightingRules.Day).Outdoors) ?? Drawn(indoors: true)
                    ?? LampsAre(on) ?? SmallLights(on) ?? (Sky.Hour < 5f ? null : $"it's {Sky.Hour}"));
            }
        }

        private string _path;
        private float _savedHour;

        private void PlanSave() => Do("a save at dusk", () =>
        {
            ScenarioSaves.Clear();
            _path = SaveSlots.PathIn(SavePaths.Folder, "slot-1");
            _savedHour = Sky.Hour;
            World.SaveTo(_path);
            return null;
        });

        private void PlanLoad()
        {
            Do("loaded at dawn", () => { World.LoadFrom(_path); return null; });
            Wait(0.05);
            Do("opens at dusk, at once", () =>
            {
                ScenarioSaves.Clear();
                Log.Add($"a save from {_savedHour:0.0} opened at {Sky.Hour:0.0}");
                return Math.Abs(Sky.Hour - _savedHour) < 0.1f ? Drawn(indoors: true) : $"it opened at {Sky.Hour}, and was saved at {_savedHour}";
            });
        }

        /// <summary>Runs the factory's clock to the next time it's <paramref name="hour"/>.</summary>
        private void RunTo(float hour)
        {
            float on = (hour - Sky.Hour + DayCycle.HoursPerDay) % DayCycle.HoursPerDay;
            World.Clock.Advance(on * DayCycle.TicksPerHour / World.Clock.TicksPerSecond / World.Clock.Speed);
        }

        /// <summary>What every layer is drawn in, as it ends up on screen under the whole world's tint.</summary>
        private string Drawn(bool indoors)
        {
            SkyLight light = Sky.Light;
            Compat.Color dim = indoors ? light.CityFromIndoors : Compat.Color.white;
            Color world = Shell.Ambient.Color;
            string roof = indoors ? Roof.Visible ? "the roof is on" : null
                : !Roof.Visible || Roof.Modulate.A < 0.99f ? "the roof isn't on" : Near(Roof.SelfModulate * world, light.Outdoors * light.WorkshopRoof, "the roof")
                    ?? Near(Roof.GlowTint * world, light.Outdoors * light.Windows, "the roof's lit glass");
            return Near(world, indoors ? light.Indoors : light.Outdoors, "the world")
                ?? Near(City.HousesTint * world, light.Outdoors * light.Houses * dim, "the houses")
                ?? Near(City.WindowsTint * world, light.Outdoors * light.Windows, "the windows")
                ?? Near(Office.GlowTint * world, light.Outdoors * light.Windows, "the City Office's windows") ?? roof;
        }

        private static string Near(Compat.Color drawn, Compat.Color wanted) => Near(Ugui.ToGodot(drawn), wanted, "the light");

        private static string Near(Color drawn, Compat.Color wanted, string what) =>
            Math.Abs(drawn.R - wanted.r) < 0.02f && Math.Abs(drawn.G - wanted.g) < 0.02f && Math.Abs(drawn.B - wanted.b) < 0.02f
                ? null : $"{what}: drawn in {drawn}, not {wanted}";

        /// <summary>The city on screen is no lighter than the street, and how far a lit window stands out from it.</summary>
        private string Pixels(string name, out double glow)
        {
            glow = 0;
            if (!Windowed)
            {
                return null;
            }
            double? light = CityLook.MeanLightness(Viewport, Tree.Root, out _);
            if (light == null)
            {
                return name + ": no city in view";
            }
            double? windows = CityLook.WindowLightness(Viewport, Tree.Root, World.CityLights);
            if (windows == null)
            {
                return name + ": no lit window in view";
            }
            glow = windows.Value - light.Value;
            double most = CityLook.Most(Sky.Light);
            Log.Add($"{name}: the city {light:0.000}, the street {most:0.000}");
            return light <= most ? null : $"{name}: the city's mean lightness is {light:0.000}, over the street's {most:0.000}";
        }

        private static void Hold(Key key, bool down) =>
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });

        private void Click(Control control)
        {
            Vector2 at = control.GetGlobalRect().GetCenter();
            PointAt(at * Tree.Root.ContentScaleFactor);
            Vector2 window = at * Tree.Root.ContentScaleFactor;
            foreach (bool pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = window, GlobalPosition = window });
            }
        }
    }
}
