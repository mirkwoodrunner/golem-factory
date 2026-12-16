using Godot;
using GolemFactory.UI;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// What every HUD piece is made of (docs/hud-design.md §3, §4): a brass-edged plate, buttons,
    /// and the pixel font. The colours are Core's <see cref="HudColours"/>, whose test holds every
    /// ink readable on the plates and buttons.
    ///
    /// <para>
    /// A title, a time or a count is in Jersey (<see cref="Title"/>). A sentence is in the project
    /// font, at <see cref="SentenceSize"/> or more: a pixel font is tiring to read at length.
    /// </para>
    /// </summary>
    public static class HudStyle
    {
        // --- Plates -----------------------------------------------------------------------------

        /// <summary>
        /// How far in from a plate's side its text starts: clear of the edge and the rivets. Slim
        /// plates use it too, so the text in a column of both starts on one line.
        /// </summary>
        public const float Inset = 14f;

        private static readonly Color PlateTint = new Color(1f, 1f, 1f, HudColours.PlateAlpha);

        /// <summary>A riveted plate, for a piece of more than one line.</summary>
        public static Panel Plate(string name) =>
            Ugui.Image(name, Ugui.NineSlice("res://art/UI/Hud/hud_panel_bolted.png", 12, 10, 12, 10), PlateTint);

        /// <summary>A plate one line of text tall, where a rivet would sit under the first letter.</summary>
        public static Panel SlimPlate(string name) =>
            Ugui.Image(name, Ugui.NineSlice("res://art/UI/Hud/hud_panel_slim.png", 5), PlateTint);

        // --- Buttons ----------------------------------------------------------------------------

        private static readonly string[] ButtonStates = { "normal", "hover", "pressed", "hover_pressed", "focus" };

        /// <summary>
        /// Draws <paramref name="button"/>'s plate at rest, pointed at, or lit: the tool in hand,
        /// the clock's speed. Its captions are children, because the tint is SelfModulate and would
        /// darken the button's own text with the plate. Call it only when the look changes: a theme
        /// override lays the button out again even when nothing differs.
        /// </summary>
        public static void Face(Button button, bool lit, bool pointedAt)
        {
            StyleBoxTexture face = Ugui.NineSlice(lit ? "res://art/UI/Hud/hud_button_active.png" : "res://art/UI/Hud/hud_button.png", 8);
            foreach (string state in ButtonStates)
            {
                button.AddThemeStyleboxOverride(state, face);
            }
            button.SelfModulate = Ugui.ToGodot(lit ? HudColours.ButtonActive : pointedAt ? HudColours.ButtonHover : HudColours.Button);
        }

        // --- Text -------------------------------------------------------------------------------

        /// <summary>The smallest a sentence is written on the HUD (docs/hud-design.md §0.5).</summary>
        public const int SentenceSize = 13;

        // A pixel font is right at one size only, where each of its pixels is a screen pixel: at
        // Jersey 10's nominal 20 strokes drop out until an 8 reads as a 0. Measured, §3.
        public const int TitleSize = 19;
        public const int BannerSize = 27;

        private static FontFile _titleFont;
        private static FontFile _bannerFont;
        private static bool _smooth;

        /// <summary>Jersey 10, for titles, times and counts: at <see cref="TitleSize"/> and no other size.</summary>
        public static FontFile TitleFont => _titleFont ??= Pixel("res://fonts/Jersey10.ttf");

        /// <summary>Jersey 15, for the Clock Tower's banner: at <see cref="BannerSize"/> and no other size.</summary>
        public static FontFile BannerFont => _bannerFont ??= Pixel("res://fonts/Jersey15.ttf");

        /// <summary>A label for a title, a time or a count. <paramref name="align"/> is <see cref="Ugui.Text"/>'s.</summary>
        public static Label Title(string name, string text, Color color, int align = 1)
        {
            Label label = Ugui.Text(name, text, TitleSize, color, align);
            label.AddThemeFontOverride("font", TitleFont);
            return label;
        }

        /// <summary>A label for the one line larger than a title: the Clock Tower's banner.</summary>
        public static Label Banner(string name, Color color)
        {
            Label label = Ugui.Text(name, "", BannerSize, color, align: 2);
            label.AddThemeFontOverride("font", BannerFont);
            return label;
        }

        /// <summary>
        /// Sets how the pixel font is drawn at <paramref name="scale"/>, the window's UI scale. From
        /// 1 up it's drawn once at its own size and scaled with the sprites, so every stroke
        /// survives and a text is as wide at each scale. Below 1 (a window smaller than the layout) scaling
        /// drops strokes, until "Coke" reads as "Doke", so there it's smoothed.
        /// </summary>
        public static void FitScale(float scale)
        {
            bool smooth = scale < 1f;
            if (smooth == _smooth)
            {
                return;
            }
            _smooth = smooth;
            Draw(_titleFont);
            Draw(_bannerFont);
        }

        private static FontFile Pixel(string path)
        {
            var font = GD.Load<FontFile>(path);
            font.Hinting = TextServer.Hinting.None;
            font.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
            font.KeepRoundingRemainders = false;
            // Every digit as wide as the next, so a countdown doesn't shuffle what follows it.
            font.OpentypeFeatureOverrides = new Godot.Collections.Dictionary
            {
                [TextServerManager.GetPrimaryInterface().NameToTag("tnum")] = 1,
            };
            // Jersey lacks 16 of the characters game text may use, → among them.
            font.Fallbacks = new Godot.Collections.Array<Font> { GD.Load<Font>("res://fonts/LiberationSans.ttf") };
            Draw(font);
            return font;
        }

        private static void Draw(FontFile font)
        {
            if (font == null)
            {
                return;
            }
            font.Antialiasing = _smooth ? TextServer.FontAntialiasing.Gray : TextServer.FontAntialiasing.None;
            font.Oversampling = _smooth ? 0f : 1f; // 0: the window's scale
        }
    }
}
