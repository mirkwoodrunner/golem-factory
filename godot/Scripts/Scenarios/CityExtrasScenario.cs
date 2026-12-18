using System;
using Godot;
using GolemFactory.Menus;
using GolemFactory.Player;
using GolemFactory.World;
using CoreVector3 = GolemFactory.Compat.Vector3;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// What the civic works put in the city, and the barge (docs/city-backdrop-design.md §4), with a real wheel and keys:
    /// <list type="number">
    ///   <item>A new game: both lots are fenced sites, no rails are laid and no tram runs; the sheet is the size
    ///   <see cref="CityArt"/> reads.</item>
    ///   <item>The barge is moored off the gasworks; with the clock on, it sails east; Space holds it still, and so does
    ///   Reduced motion, moored.</item>
    ///   <item>Each civic stage shows as its name says: the rails, then a tram that waits at its stop and leaves; the dome, then
    ///   the lens; the belfry, then the bell. A save and a load show what was saved.</item>
    ///   <item>Each look is seen from the street at Normal and Wide, and the city stays darker than the street.</item>
    /// </list>
    /// Writes only <c>user://scenario-saves</c>.
    /// </summary>
    public sealed class CityExtrasScenario : StepScenario
    {
        private SandboxWorld Sandbox => WorldNode.Find(Runner).Sandbox;
        private CityLayer City => Tree.GetFirstNodeInGroup(CityLayer.GroupName) as CityLayer;
        private CameraRigNode Camera => Tree.Root.FindChild("Camera", true, false) as CameraRigNode;
        private CityExtras Extras => Sandbox.CityExtras;

        private static bool Windowed => DisplayServer.GetName() != "headless";

        private Vector2 _barge;
        private Vector2 _tram;
        private Image _lot;
        private int _saved;

        protected override void Plan()
        {
            Do("a fresh game: the lots are fenced, no rails, no tram", () =>
            {
                Sandbox.Tutorial?.Dismiss();
                if (City.CivicSize != (Vector2)CityArt.CivicSize)
                {
                    return $"the civic sheet is {City.CivicSize}, and CityArt expects {CityArt.CivicSize}";
                }
                foreach (CityLandmark lot in CityBackdrop.CivicLots)
                {
                    if (!CityArt.HasCivicLot(lot))
                    {
                        return $"no three looks {lot.Width} x {lot.Depth} cells for the {lot.Name}";
                    }
                }
                return Extras.Shown == 0 && City.ExtrasDrawn == 0 && !City.TramShown
                    ? null : $"shown {Extras.Shown}, drawn {City.ExtrasDrawn}, tram {City.TramShown}";
            });
            PlanBarge();
            PlanTram();
            PlanLots();
            PlanSaveLoad();
        }

        // --- The barge -----------------------------------------------------------------------------------

        private void PlanBarge()
        {
            Stand("gasworks", 33f, -20f);
            Do("the barge is moored off the gasworks, its bow to the west", () =>
            {
                Vector2 moored = Foot(CityTraffic.BargeMoored, CityTraffic.BargeFoot);
                return City.BargeFoot == moored && !City.BargeFacesEast ? null : $"at {City.BargeFoot}, not {moored}; east {City.BargeFacesEast}";
            });
            Look("barge-moored", wide: true);
            Do("a minute and a half on the factory's clock", () =>
            {
                Sandbox.Clock.Advance((CityTraffic.BargeDwell + 300) / Sandbox.Clock.TicksPerSecond / Sandbox.Clock.Speed);
                return null;
            });
            Wait(0.1);
            Do("it's sailing east", () =>
            {
                _barge = City.BargeFoot;
                return _barge.X > Foot(CityTraffic.BargeMoored, 0f).X + 2f * GridConversions.CellPixels && City.BargeFacesEast
                    ? null : $"at {_barge}, east {City.BargeFacesEast}";
            });
            Look("barge-sailing", wide: true);
            Do("Space", () => { _barge = City.BargeFoot; Tap(Key.Space); return null; });
            Wait(0.5);
            Do("paused, it holds still; Space again", () =>
            {
                if (City.BargeFoot != _barge)
                {
                    return $"it moved from {_barge} to {City.BargeFoot} while paused";
                }
                Tap(Key.Space);
                return null;
            });
            Wait(0.5);
            Do("running, it sails on", () => City.BargeFoot.X > _barge.X ? null : $"still at {City.BargeFoot}");
            Do("Reduced motion", () => { Sandbox.Motion.Reduced = true; return null; });
            Wait(0.2);
            Do("it's moored, and stays", () =>
            {
                _barge = City.BargeFoot;
                return _barge == Foot(CityTraffic.BargeMoored, CityTraffic.BargeFoot) && !City.BargeFacesEast ? null : $"at {_barge}";
            });
            Wait(0.5);
            Do("still moored; Reduced motion off", () =>
            {
                Sandbox.Motion.Reduced = false;
                return City.BargeFoot == _barge ? null : $"it moved to {City.BargeFoot}";
            });
        }

        // --- The Tramway --------------------------------------------------------------------------------

        private void PlanTram()
        {
            Do("the Clock Tower finished; The Rails built", () =>
            {
                Sandbox.ClockTower.Site.RestoreProgress(Sandbox.ClockTower.Site.StageCount, 0L, true);
                Restore(0, 1);
                return null;
            });
            Wait(0.1);
            Do("rails, and no tram yet", () =>
                Extras.Rails && !Extras.Trams && City.ExtrasDrawn == Extras.Shown && !City.TramShown
                    ? null : $"rails {Extras.Rails}, trams {Extras.Trams}, drawn {City.ExtrasDrawn} of {Extras.Shown}, tram {City.TramShown}");
            Stand("street-west", -34f, -17f);
            Look("rails", wide: false);
            Do("The Trams built, as the tram's round begins", () => { Restore(1, 0); AdvanceTo(CityTraffic.TramCycle, 0); return null; });
            Wait(0.1);
            Do("a tram at its stop, short of the buffer", () =>
            {
                Vector2 stop = Foot(CityTraffic.TramStop, CityTraffic.TramFoot);
                return City.TramShown && City.TramFoot == stop ? null : $"shown {City.TramShown} at {City.TramFoot}, not {stop}";
            });
            Look("tram-stop", wide: false);
            Do("its wait out, and a little more", () => { AdvanceTo(CityTraffic.TramCycle, CityTraffic.TramDwell + 90); return null; });
            Wait(0.1);
            Do("it's leaving to the west", () =>
            {
                _tram = City.TramFoot;
                return _tram.X < Foot(CityTraffic.TramStop, 0f).X - 8f ? null : $"at {_tram}";
            });
            Look("tram-leaving", wide: false);
            Wait(0.5);
            Do("and goes on", () => City.TramFoot.X < _tram.X ? null : $"still at {City.TramFoot}");
            Do("Reduced motion", () => { Sandbox.Motion.Reduced = true; return null; });
            Wait(0.2);
            Do("it waits at its stop; Reduced motion off", () =>
            {
                Sandbox.Motion.Reduced = false;
                Vector2 stop = Foot(CityTraffic.TramStop, CityTraffic.TramFoot);
                return City.TramFoot == stop ? null : $"at {City.TramFoot}, not {stop}";
            });
        }

        // --- The Observatory and the Great Bell ---------------------------------------------------------

        private void PlanLots()
        {
            // Reduced motion holds the smoke and the barge still, so only a lot's own look changes its pixels.
            Do("Reduced motion, for still pictures", () => { Sandbox.Motion.Reduced = true; return null; });
            Stand("observatory", -21f, -20f);
            Do("its site, before the dome", () => { _lot = LotOnScreen(0); return Extras.ObservatoryLook == CityExtras.Site ? null : "built already"; });
            Do("The Dome built", () => { Restore(1, 1); return null; });
            Wait(0.1);
            Do("the dome stands where the site was", () => Drawn(0, CityExtras.Built));
            Look("observatory-dome", wide: true);
            Do("The Great Lens built", () => { _lot = LotOnScreen(0); Restore(1, 2); return null; });
            Wait(0.1);
            Do("the lens looks out of the slit", () => Drawn(0, CityExtras.Fitted));
            Look("observatory-lens", wide: false);

            Stand("belfry", 24f, -20f);
            Do("its site, before the belfry", () => { _lot = LotOnScreen(1); return Extras.BelfryLook == CityExtras.Site ? null : "built already"; });
            Do("The Belfry built", () => { Restore(2, 1); return null; });
            Wait(0.1);
            Do("the belfry stands", () => Drawn(1, CityExtras.Built));
            Look("belfry", wide: true);
            Do("The Bell built", () => { _lot = LotOnScreen(1); Restore(2, 2); return null; });
            Wait(0.1);
            Do("the bell hangs in it", () => Drawn(1, CityExtras.Fitted));
            Look("belfry-bell", wide: false);
            Do("Reduced motion off", () => { Sandbox.Motion.Reduced = false; return null; });
        }

        /// <summary>Core says the look, the layer drew it, and in a window the lot's pixels changed.</summary>
        private string Drawn(int lot, int look)
        {
            int now = lot == 0 ? Extras.ObservatoryLook : Extras.BelfryLook;
            if (now != look || City.ExtrasDrawn != Extras.Shown)
            {
                return $"look {now}, not {look}; drawn {City.ExtrasDrawn} of {Extras.Shown}";
            }
            Image after = LotOnScreen(lot);
            int changed = Differ(_lot, after);
            if (Windowed)
            {
                Log($"{CityBackdrop.CivicLots[lot].Name} look {look}: {changed} of {after.GetWidth() * after.GetHeight()} pixels changed");
            }
            // With the city held still nothing else changes there: a look that isn't drawn changes none. The bell, the
            // smallest change, is about 280 at 1280 x 720.
            return !Windowed || changed > 50 ? null : $"only {changed} pixels of the lot changed";
        }

        // --- Saves -----------------------------------------------------------------------------------------

        private void PlanSaveLoad()
        {
            string path = null;
            Do("saved with the dome and lens up and the belfry a site; then every work built", () =>
            {
                ScenarioSaves.Clear();
                Restore(2, 0);
                path = SaveSlots.PathIn(SavePaths.Folder, "slot-1");
                Sandbox.SaveTo(path);
                _saved = Extras.Shown;
                Restore(3, 0);
                return null;
            });
            Wait(0.1);
            Do("loaded", () =>
            {
                if (City.ExtrasDrawn == _saved)
                {
                    return "nothing changed to lose";
                }
                Sandbox.LoadFrom(path);
                return null;
            });
            Wait(0.1);
            Do("the city shows what was saved", () =>
            {
                Log($"the city's extras followed {Sandbox.Civic.Works.Count} works' stages; the barge and tram held still paused and with Reduced motion");
                return City.ExtrasDrawn == _saved && Extras.BelfryLook == CityExtras.Site && Extras.ObservatoryLook == CityExtras.Fitted
                    ? null : $"drawn {City.ExtrasDrawn}, saved {_saved}";
            });
        }

        protected override void Cleanup()
        {
            ScenarioSaves.Clear();
            if (Sandbox != null)
            {
                Sandbox.Motion.Reduced = false;
            }
        }

        // --- Helpers ------------------------------------------------------------------------------------

        private void Restore(int worksBuilt, int stage) =>
            Sandbox.Civic.Restore(new Save.CivicEntry { worksBuilt = worksBuilt, stageIndex = stage });

        /// <summary>Runs the factory's clock on until the tick is <paramref name="phase"/> into a round of <paramref name="cycle"/>.</summary>
        private void AdvanceTo(int cycle, long phase)
        {
            long ticks = ((phase - Sandbox.Clock.CurrentTick) % cycle + cycle) % cycle;
            Sandbox.Clock.Advance((ticks + 0.5f) / Sandbox.Clock.TicksPerSecond / Sandbox.Clock.Speed); // half a tick over, never one short
        }

        private static Vector2 Foot(float x, float y) => GridConversions.PointToWorld(new Compat.Vector2(x, y)).Round();

        private void Stand(string name, float x, float y)
        {
            Do("stand: " + name, () => { Sandbox.Interactor.Teleport(new CoreVector3(x, y, 0f)); return null; });
            Until("the camera arrives: " + name, 4, () =>
                Camera.GlobalPosition.DistanceTo(GridConversions.PointToWorld(new Compat.Vector2(x, y))) < 6f ? null : "still gliding");
        }

        /// <summary>A capture at Normal, and at Wide too, by the real wheel; the city in view darker than the street.</summary>
        private void Look(string name, bool wide)
        {
            Do("look: " + name, () => Dark("extras-" + name));
            if (!wide)
            {
                return;
            }
            Do("wheel out: " + name, () => { Wheel(MouseButton.WheelDown); return null; });
            Until("wide: " + name, 3, () => Camera.OrthographicSize > CameraRigRules.MaxOrthographicSize - 0.02f ? null : $"size {Camera.OrthographicSize}");
            Do("look wide: " + name, () => Dark("extras-" + name + "-wide"));
            Do("wheel in: " + name, () => { Wheel(MouseButton.WheelUp); return null; });
            Until("normal: " + name, 3, () => Camera.OrthographicSize < CameraRigRules.DefaultOrthographicSize + 0.02f ? null : $"size {Camera.OrthographicSize}");
        }

        private string Dark(string name)
        {
            ScenarioCapture.Shot(Runner.GetViewport(), name);
            if (!Windowed)
            {
                return null;
            }
            double? light = CityLook.MeanLightness(Runner.GetViewport(), Tree.Root, out string problem);
            if (light == null)
            {
                return problem == null ? null : $"{name}: {problem}";
            }
            double most = CityLook.Most(Sandbox.Sky.Light);
            return light <= most ? null : $"{name}: the city's mean lightness is {light:0.000}, over the street's {most:0.000}";
        }

        /// <summary>What's on the screen over a lot's top half, where the building rises; null headless.</summary>
        private Image LotOnScreen(int lot)
        {
            if (!Windowed)
            {
                return null;
            }
            CityLandmark at = CityBackdrop.CivicLots[lot];
            Vector2 corner = GridConversions.PointToWorld(new Compat.Vector2(at.X - 0.5f, at.Y + at.Depth - 0.5f));
            var world = new Rect2(corner, new Vector2(at.Width * GridConversions.CellPixels, 2f * GridConversions.CellPixels));
            Transform2D toScreen = Runner.GetViewport().GetCanvasTransform();
            float scale = Tree.Root.ContentScaleFactor;
            var on = new Rect2I((Vector2I)(toScreen * world.Position * scale), (Vector2I)(world.Size * toScreen.Scale * scale));
            Image image = Runner.GetViewport().GetTexture().GetImage();
            on = on.Intersection(new Rect2I(Vector2I.Zero, image.GetSize()));
            if (on.Size.X <= 0 || on.Size.Y <= 0)
            {
                throw new InvalidOperationException($"the {at.Name} is off the screen");
            }
            return image.GetRegion(on);
        }

        private static int Differ(Image a, Image b)
        {
            int changed = 0;
            for (int y = 0; a != null && y < Math.Min(a.GetHeight(), b.GetHeight()); y++)
            {
                for (int x = 0; x < Math.Min(a.GetWidth(), b.GetWidth()); x++)
                {
                    changed += a.GetPixel(x, y) == b.GetPixel(x, y) ? 0 : 1;
                }
            }
            return changed;
        }

        private void Wheel(MouseButton button)
        {
            Vector2 at = Tree.Root.GetVisibleRect().GetCenter();
            foreach (bool pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, Position = at, GlobalPosition = at });
            }
        }
    }
}
