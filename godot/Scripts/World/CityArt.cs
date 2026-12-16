using System.Collections.Generic;
using Godot;
using GolemFactory.World;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Where each piece sits on <c>city_pieces.png</c>: the same table as
    /// <c>Tools/Art/generate_city_art.py</c>, which draws it. The `city` scenario checks the sheet's size.
    /// </summary>
    public static class CityArt
    {
        public const string SheetPath = "res://art/city_pieces.png";
        public const string YardPath = "res://art/city_yard.png";
        public const string CobblePath = "res://art/street_cobble.png";
        public const string WaterPath = "res://art/docks_water.png";

        private const int Cell = GridConversions.CellPixels;

        /// <summary>A roof's back slope, its ridge included, and the longest front slope on the sheet.</summary>
        public const int Back = 40;
        public const int Front = 208;

        public const int Wall = 72;

        /// <summary>An end cap's width, and how much of it hangs past the house.</summary>
        public const int Cap = 8;
        public const int CapOverhang = 5;

        private const int ColourPitch = 2 * Cell + 2 * Cap;
        private const int WallTop = Back + Front + 8;
        private const int SmallTop = WallTop + Wall + 8;

        public static readonly Vector2I SheetSize = new Vector2I(CityBackdrop.RoofColours * ColourPitch, SmallTop + 144);

        private static readonly Dictionary<string, Rect2> Small = new Dictionary<string, Rect2>
        {
            { "window_lit", At(0, 0, 14, 20) },
            { "skylight", At(16, 0, 28, 20) },
            { "skylight_lit", At(46, 0, 28, 20) },
            { "ink", At(76, 0, 4, 4) },
            { "chimney_brick", At(96, 0, 24, 44) },
            { "chimney_stone", At(122, 0, 24, 44) },
            { "fence", At(152, 0, 64, 36) },
            { "fence_side", At(220, 0, 10, 64) },
            { "bank", At(236, 0, 64, 14) },
            { "bank_side", At(304, 0, 12, 64) },
            { "timber", At(320, 0, 120, 56) },
            { "heap", At(444, 0, 100, 60) },
            { "barge", At(0, 68, 300, 76) },
        };

        private static Rect2 At(int x, int y, int width, int height) => new Rect2(x, SmallTop + y, width, height);

        public static Rect2 Piece(string name) => Small[name];

        public static bool Has(string name) => Small.ContainsKey(name);

        public static Rect2 RoofBack(int colour, int slates) => new Rect2(colour * ColourPitch + slates * Cell, 0, Cell, Back);

        /// <summary>The bottom <paramref name="height"/> pixels of a front slope, so its eave is always there.</summary>
        public static Rect2 RoofFront(int colour, int slates, int height) =>
            new Rect2(colour * ColourPitch + slates * Cell, Back + Front - height, Cell, height);

        public static Rect2 RoofCap(int colour, bool east, int height) =>
            new Rect2(colour * ColourPitch + 2 * Cell + (east ? Cap : 0), 0, Cap, height);

        public static Rect2 WallColumn(int colour, CityWall wall) =>
            new Rect2(colour * 3 * Cell + (int)wall * Cell, WallTop, Cell, Wall);

        /// <summary>A wall window's top left corner, from its column's.</summary>
        public static Vector2 WindowAt(int slot) => new Vector2(slot == 0 ? 9 : 41, 24);
    }
}
