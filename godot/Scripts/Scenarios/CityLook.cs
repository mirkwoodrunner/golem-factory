using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>The city's pixels on screen, for `city` and `day-night`: how light they are, and the most they may be at an hour.</summary>
    internal static class CityLook
    {
        /// <summary>A pixel nothing was drawn on, where the scenario cleared the screen to magenta.</summary>
        private static bool IsEmpty(Color pixel) => pixel.R > 0.9f && pixel.G < 0.1f && pixel.B > 0.9f;

        /// <summary>The street's own lightness under the hour's light: the city is no lighter (docs/day-night-design.md §0.6).</summary>
        public static double Most(SkyLight light) => Lightness(Ugui.ToGodot(LightingRules.StreetTone * light.Outdoors));

        /// <summary>
        /// The mean OKLab lightness of the city's pixels in a windowed view, off every fourth one and not those under the
        /// HUD: null with too few to speak of. <paramref name="problem"/> names a pixel nothing was drawn on.
        /// </summary>
        public static double? MeanLightness(Viewport viewport, Window root, out string problem)
        {
            problem = null;
            Transform2D toWorld = viewport.GetCanvasTransform().AffineInverse();
            using Image image = viewport.GetTexture().GetImage();
            List<Rect2> hud = Hud(root);
            double light = 0;
            int count = 0;
            for (int y = 2; y < image.GetHeight(); y += 4)
            {
                for (int x = 2; x < image.GetWidth(); x += 4)
                {
                    Color pixel = image.GetPixel(x, y);
                    Vector2 at = new Vector2(x, y) / root.ContentScaleFactor; // the canvas's pixel, not the window's
                    CoreVector2Int cell = GridConversions.WorldToCell(toWorld * at);
                    if (IsEmpty(pixel))
                    {
                        problem = $"nothing is drawn at {x}, {y} (cell {cell})";
                        return null;
                    }
                    if (CityBackdrop.IsKept(cell.x, cell.y) || hud.Any(r => r.HasPoint(at)))
                    {
                        continue;
                    }
                    light += Lightness(pixel);
                    count++;
                }
            }
            return count < 200 ? null : light / count;
        }

        /// <summary>The mean lightness of the lit windows in a windowed view, a third of the way into their glass, clear of the HUD; null with none.</summary>
        public static double? WindowLightness(Viewport viewport, Window root, CityLights lights)
        {
            Transform2D toCanvas = viewport.GetCanvasTransform();
            using Image image = viewport.GetTexture().GetImage();
            List<Rect2> hud = Hud(root);
            var view = new Rect2I(Vector2I.Zero, image.GetSize());
            List<double> seen = CityLights.All.Where(lights.IsLit).Select(l => CityLayer.PlaceOf(l)).Select(r => toCanvas * (r.Position + r.Size * 0.33f))
                .Where(at => view.HasPoint((Vector2I)(at * root.ContentScaleFactor)) && !hud.Any(r => r.HasPoint(at)))
                .Select(at => Lightness(image.GetPixelv((Vector2I)(at * root.ContentScaleFactor)))).ToList();
            return seen.Count == 0 ? null : seen.Average();
        }

        private static List<Rect2> Hud(Window root) =>
            root.FindChildren("*", nameof(Control), true, false).OfType<Control>()
                .Where(c => c.IsVisibleInTree() && c.Size.X < 600f && c.Size.Y < 400f).Select(c => c.GetGlobalRect()).ToList();

        public static double Lightness(Color c)
        {
            static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            return 0.2104542553 * Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
                + 0.7936177850 * Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
                - 0.0040720468 * Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        }
    }
}
