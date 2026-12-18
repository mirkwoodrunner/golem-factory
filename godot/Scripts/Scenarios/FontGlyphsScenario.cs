using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The game's fonts cover every character it is allowed to draw.
    ///
    /// <para>
    /// The rule comes from the Unity project's TMP text (root CLAUDE.md, "TMP text is Latin-1
    /// plus four baked glyphs"): game text is printable Latin-1 plus <c>→ ≥ █ ░</c>, with
    /// <c>·</c> as the separator. In Unity a missing glyph rendered as a box on one machine and
    /// re-dirtied a committed atlas on another. Godot draws from the bundled TTF directly, so the
    /// question becomes simply whether that file has every glyph -- answered here, headless,
    /// rather than by noticing a box in a screenshot.
    /// </para>
    ///
    /// <para>
    /// Also checks that the font IS the project font (<c>gui/theme/custom_font</c>), so a
    /// passing check cannot be about a file nothing uses.
    /// </para>
    ///
    /// <para>
    /// The HUD's two pixel fonts (<see cref="HudStyle"/>) lack a few of the characters, and borrow
    /// them from the project font. Plain text and the · separator must be their own, or a title
    /// would change font halfway, and every digit as wide as the next, or a countdown would move
    /// what follows it.
    /// </para>
    /// </summary>
    public sealed class FontGlyphsScenario : IScenario
    {
        public const string FontPath = "res://fonts/LiberationSans.ttf";

        /// <summary>The four allowlisted characters above U+00FF.</summary>
        public static readonly int[] AllowlistedAboveLatin1 = { 0x2192, 0x2265, 0x2588, 0x2591 };

        private ScenarioResult _result;

        public void Begin(ScenarioRunner runner)
        {
            string configured = (string)ProjectSettings.GetSetting("gui/theme/custom_font", "");
            if (configured != FontPath)
            {
                _result = new ScenarioResult(false,
                    $"the project font is '{configured}', not {FontPath}");
                return;
            }

            var font = GD.Load<FontFile>(FontPath);
            if (font == null)
            {
                _result = new ScenarioResult(false, $"{FontPath} did not load as a font");
                return;
            }

            var missing = new List<string>();
            var wanted = new List<int>();
            for (int c = 0x20; c <= 0x7E; c++)
            {
                wanted.Add(c);
            }
            for (int c = 0xA0; c <= 0xFF; c++)
            {
                wanted.Add(c);
            }
            wanted.AddRange(AllowlistedAboveLatin1);

            foreach (int c in wanted)
            {
                if (!font.HasChar(c))
                {
                    missing.Add($"U+{c:X4}");
                }
            }

            if (missing.Count > 0)
            {
                _result = new ScenarioResult(false,
                    $"{FontPath} lacks {missing.Count}: {string.Join(", ", missing)} -- add a fallback font");
                return;
            }

            string wrong = PixelFontProblem(HudStyle.TitleFont, HudStyle.TitleSize, wanted) ?? PixelFontProblem(HudStyle.BannerFont, HudStyle.BannerSize, wanted);
            _result = wrong == null
                ? new ScenarioResult(true,
                    $"{FontPath} covers printable Latin-1 and → ≥ █ ░ ({wanted.Count} characters), and so do the HUD's two pixel fonts with it behind them")
                : new ScenarioResult(false, wrong);
        }

        private static string PixelFontProblem(FontFile font, int size, List<int> wanted)
        {
            string name = font.ResourcePath;
            int lacks = wanted.FirstOrDefault(c => !font.HasChar(c));
            if (lacks != 0)
            {
                return $"{name} and its fallback lack U+{lacks:X4}";
            }
            TextServer text = TextServerManager.GetPrimaryInterface();
            Rid own = font.GetRids()[0];
            int borrowed = wanted.FirstOrDefault(c => (c <= 0x7E || c == '·') && !text.FontHasChar(own, c));
            if (borrowed != 0)
            {
                return $"{name} has no '{(char)borrowed}' of its own";
            }
            float[] digits = "0123456789".Select(d => font.GetStringSize(d.ToString(), HorizontalAlignment.Left, -1f, size).X).Distinct().ToArray();
            return digits.Length == 1 ? null : $"{name}'s digits are {string.Join(", ", digits)} px wide";
        }

        public ScenarioResult? Step(double delta) => _result.Report == null ? (ScenarioResult?)null : _result;
    }
}
