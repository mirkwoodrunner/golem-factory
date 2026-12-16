using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using GolemFactory.Compat;
using GolemFactory.Golems;
using GolemFactory.UI;

namespace GolemFactory.Tests.EditMode
{
    /// <summary>
    /// docs/hud-design.md invariants 3 and 5: the HUD's text can be read, and its plates and
    /// buttons leave the reserved colours to the alarms.
    /// </summary>
    public class HudColoursTests
    {
        private const float Readable = 4.5f;

        // What isn't written on a plate. Any other colour on HudColours is an ink, so one added
        // later is checked without being named here.
        private static readonly string[] NotInks =
        {
            nameof(HudColours.Plate), nameof(HudColours.ButtonFace), nameof(HudColours.Button),
            nameof(HudColours.ButtonHover), nameof(HudColours.ButtonDim), nameof(HudColours.ButtonActive), nameof(HudColours.ButtonActiveText),
            nameof(HudColours.Bar), nameof(HudColours.BarTrack),
            nameof(HudColours.StoppedPlate), nameof(HudColours.NoSteamPlate), nameof(HudColours.Sign),
        };

        private static IEnumerable<(string name, Color colour)> Inks() =>
            typeof(HudColours).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(Color) && !NotInks.Contains(f.Name))
                .Select(f => (f.Name, (Color)f.GetValue(null)));

        private static Color Tinted(Color tint) =>
            new Color(HudColours.ButtonFace.r * tint.r, HudColours.ButtonFace.g * tint.g, HudColours.ButtonFace.b * tint.b);

        [Test]
        public void EveryInk_ReadsOnAPlate_WhateverIsBehindIt()
        {
            // White is brighter than anything in the world, so it's the worst a plate can sit on.
            Color plate = Contrast.Over(HudColours.Plate, Color.white, HudColours.PlateAlpha);

            Assert.That(Inks().Count(), Is.GreaterThanOrEqualTo(6));
            foreach ((string name, Color ink) in Inks())
            {
                Assert.That(Contrast.Ratio(ink, plate), Is.GreaterThanOrEqualTo(Readable), name);
            }
        }

        [Test]
        public void TheQuietLine_ReadsOnItsWash_WhateverIsBehindIt()
        {
            Assert.That(Contrast.Ratio(HudColours.Quiet, Contrast.Over(HudColours.Plate, Color.white, HudColours.WashAlpha)), Is.GreaterThanOrEqualTo(Readable));
        }

        [Test]
        public void ANameReadsOnTheStreetSign()
        {
            Assert.That(Contrast.Ratio(HudColours.Title, HudColours.Sign), Is.GreaterThanOrEqualTo(Readable));
        }

        [Test]
        public void AnAlert_ReadsOnItsPlate_AndThePlatesAreTheBadgesColours()
        {
            foreach (Color face in new[] { HudColours.StoppedPlate, HudColours.NoSteamPlate })
            {
                Assert.That(Contrast.Ratio(HudColours.Text, Contrast.Over(face, Color.white, HudColours.PlateAlpha)), Is.GreaterThanOrEqualTo(Readable));
            }
            (float hue, _, float lightness) = Hsl(HudColours.NoSteamPlate);
            (float badgeHue, _, float badgeLightness) = Hsl(GolemMoodPalette.Badge(GolemMood.Starved));
            Assert.AreEqual(badgeHue, hue, 1f, "blue as the golems' own badges");
            Assert.AreEqual(badgeLightness, lightness, 0.01f);
            Assert.AreEqual(Hsl(GolemMoodPalette.Badge(GolemMood.Stalled)).hue, Hsl(HudColours.StoppedPlate).hue, 1f, "red as theirs");
        }

        [Test]
        public void AButtonsText_ReadsOnIt_InEveryState()
        {
            Assert.That(Contrast.Ratio(HudColours.Text, Tinted(HudColours.Button)), Is.GreaterThanOrEqualTo(Readable), "at rest");
            Assert.That(Contrast.Ratio(HudColours.Text, Tinted(HudColours.ButtonHover)), Is.GreaterThanOrEqualTo(Readable), "pointed at");
            Assert.That(Contrast.Ratio(HudColours.Title, Tinted(HudColours.Button)), Is.GreaterThanOrEqualTo(Readable), "a tile's key");
            Assert.That(Contrast.Ratio(HudColours.Title, Tinted(HudColours.ButtonDim)), Is.GreaterThanOrEqualTo(Readable), "a dimmed tile's key");
            Assert.That(Contrast.Ratio(HudColours.ButtonActiveText, Tinted(HudColours.ButtonActive)), Is.GreaterThanOrEqualTo(Readable), "lit");
        }

        [Test]
        public void TheLitButton_StandsOutByBrightness_NotByHueAlone()
        {
            Assert.That(Contrast.Ratio(Tinted(HudColours.ButtonActive), Tinted(HudColours.Button)), Is.GreaterThan(2f));
        }

        [Test]
        public void ABarsFill_StandsOutFromItsEmptyPart()
        {
            // 3:1, WCAG's least for a shape that says something.
            foreach (Color fill in new[] { HudColours.Bar, HudColours.Pace, HudColours.Alarm })
            {
                Assert.That(Contrast.Ratio(fill, HudColours.BarTrack), Is.GreaterThanOrEqualTo(3f));
            }
        }

        [Test]
        public void OnlyAlarm_IsRed_AndOnlyTheNoSteamPlateIsSteelBlue()
        {
            // palette.json's reserved ranges (docs/art-style-bible.md §5.3).
            foreach (FieldInfo f in typeof(HudColours).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(Color)))
            {
                (float hue, float saturation, float lightness) = Hsl((Color)f.GetValue(null));
                bool red = (hue >= 345f || hue <= 15f) && saturation > 0.55f && lightness > 0.35f;
                Assert.That(red, Is.EqualTo(f.Name == nameof(HudColours.Alarm)), f.Name + " is red");
                Assert.That(hue >= 200f && hue <= 230f && saturation > 0.3f, Is.EqualTo(f.Name == nameof(HudColours.NoSteamPlate)), f.Name + " is steel blue");
            }
        }

        private static (float hue, float saturation, float lightness) Hsl(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            float d = max - min;
            float l = (max + min) / 2f;
            if (d < 1e-5f)
            {
                return (0f, 0f, l);
            }
            float s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
            float h = max == c.r ? (c.g - c.b) / d + (c.g < c.b ? 6f : 0f) : max == c.g ? (c.b - c.r) / d + 2f : (c.r - c.g) / d + 4f;
            return (h * 60f, s, l);
        }
    }
}
