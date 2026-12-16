using GolemFactory.Compat;

namespace GolemFactory.UI
{
    /// <summary>
    /// The HUD's colours (docs/hud-design.md §0): the plates' dark face, the buttons, and every ink
    /// text is written in. Here, not on the nodes that draw with them, so <c>HudColoursTests</c>
    /// holds each ink at 4.5:1 against what is behind it.
    ///
    /// <para>
    /// The reserved colours keep their meanings: <see cref="Alarm"/> is the only red, for what the
    /// player must act on, and no plate, title or button uses red or steel blue as decoration
    /// (docs/art-style-bible.md §5.3). The alerts strip's two plates carry those meanings.
    /// </para>
    /// </summary>
    public static class HudColours
    {
        /// <summary>
        /// The face of <c>hud_panel_bolted.png</c> and <c>hud_panel_slim.png</c>, which are drawn
        /// untinted: <c>generate_hud_art.py</c>'s PLATE_FACE. The <c>hud</c> scenario reads it off
        /// the sprites, so the two can't drift apart.
        /// </summary>
        public static readonly Color Plate = Rgb(35, 23, 16);

        /// <summary>How solid a plate is drawn: a bright floor must not show through behind text.</summary>
        public const float PlateAlpha = 0.97f;

        /// <summary>
        /// How solid the wash behind the alerts strip's quiet line is: <see cref="Plate"/> with no edge,
        /// so it reads on the lamp-lit floor and still isn't a plate.
        /// </summary>
        public const float WashAlpha = 0.88f;

        /// <summary>The alerts strip's plate while the stop it names is the player's to clear: the stall badge's red, deep enough for text.</summary>
        public static readonly Color StoppedPlate = Rgb(148, 33, 22);

        /// <summary>The same plate while the stop is only steam: the no-steam badge's steel blue.</summary>
        public static readonly Color NoSteamPlate = Rgb(51, 92, 148);

        /// <summary>The street sign's painted board (<c>hud_sign.png</c>): the palette's dark mahogany.</summary>
        public static readonly Color Sign = Rgb(67, 46, 37);

        /// <summary>Titles, times and counts: the palette's lightest brass.</summary>
        public static readonly Color Title = Rgb(226, 194, 122);

        /// <summary>Sentences.</summary>
        public static readonly Color Text = Rgb(232, 220, 200);

        /// <summary>What is there to be found, not to be read: the guide's counter, an idle gauge.</summary>
        public static readonly Color Quiet = Rgb(170, 158, 140);

        /// <summary>Red's ink: short of something the player must bring.</summary>
        public static readonly Color Alarm = Rgb(255, 133, 102);

        /// <summary>Finished: the tower stands, or a good is all there.</summary>
        public static readonly Color Done = Rgb(158, 219, 140);

        /// <summary>The good that sets the tower's pace, being the shortest: the palette's fire, not red.</summary>
        public static readonly Color Pace = Rgb(240, 160, 64);

        /// <summary>The clock is stopped, which the player chose.</summary>
        public static readonly Color Paused = Rgb(255, 199, 89);

        // --- Bars ---------------------------------------------------------------------------

        /// <summary>How full a bar is, its top edge in <see cref="Title"/>: the palette's brass.</summary>
        public static readonly Color Bar = Rgb(196, 149, 68);

        /// <summary>The empty part of a bar.</summary>
        public static readonly Color BarTrack = Rgb(67, 46, 37);

        // --- Buttons: a tint over the sprite's tan face ---------------------------------------

        /// <summary>The face of <c>hud_button.png</c> and <c>hud_button_active.png</c> before the tint.</summary>
        public static readonly Color ButtonFace = Rgb(198, 152, 102);

        public static readonly Color Button = new Color(0.50f, 0.43f, 0.35f);
        public static readonly Color ButtonHover = new Color(0.62f, 0.54f, 0.44f);
        public static readonly Color ButtonActive = new Color(1f, 0.82f, 0.50f);

        /// <summary>A tile of the tool rack that the player can't pay for yet: darker than one at rest.</summary>
        public static readonly Color ButtonDim = new Color(0.34f, 0.29f, 0.24f);

        /// <summary>How much of a tile's picture shows while the player can't pay for it.</summary>
        public const float DimPicture = 0.5f;

        /// <summary>Text on the button that is lit: the plates' own dark.</summary>
        public static readonly Color ButtonActiveText = Plate;

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
