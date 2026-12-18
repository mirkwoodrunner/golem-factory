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
        public const string PlacesPath = "res://art/city_places.png";
        public const string YardPath = "res://art/city_yard.png";
        public const string CobblePath = "res://art/street_cobble.png";
        public const string WaterPath = "res://art/docks_water.png";
        public const string CivicPath = "res://art/city_civic.png";

        private const int Cell = GridConversions.CellPixels;

        /// <summary>A roof's back slope, its ridge included, and the longest front slope on the sheet.</summary>
        public const int Back = 40;
        public const int Front = 96;
        public const int RidgeHeight = 8;

        /// <summary>The tallest wall, and the ground floor at the bottom of it, with the floors over it.</summary>
        public const int Wall = Ground + (CityHouse.MostStoreys - 1) * Storey;
        public const int Ground = 112;
        public const int Storey = 80;

        /// <summary>How far the eave hangs over the wall's top.</summary>
        public const int Eave = 8;

        /// <summary>An end cap's width, and how much of it hangs past the house.</summary>
        public const int Cap = 8;
        public const int CapOverhang = 5;

        private const int ColourPitch = 2 * Cell + 2 * Cap;
        private const int WallTop = Back + Front + 8;
        private const int SmallTop = WallTop + Wall + 8;

        public static readonly Vector2I SheetSize = new Vector2I(CityBackdrop.RoofColours * ColourPitch, SmallTop + 268);

        private static readonly Dictionary<string, Rect2> Small = new Dictionary<string, Rect2>
        {
            { "window_lit", At(0, 0, 28, 42) },
            { "skylight", At(36, 0, 36, 26) },
            { "skylight_lit", At(36, 30, 36, 26) },
            { "ink", At(74, 0, 4, 4) },
            { "chimney_brick", At(80, 0, 34, 64) },
            { "chimney_stone", At(116, 0, 34, 64) },
            { "fence", At(152, 0, 64, 36) },
            { "fence_side", At(220, 0, 10, 64) },
            { "bank", At(236, 0, 64, 14) },
            { "bank_side", At(304, 0, 12, 64) },
            { "timber", At(320, 0, 120, 56) },
            { "heap", At(444, 0, 100, 60) },
            { "barge", At(0, 78, 448, 190) },
        };

        /// <summary>
        /// Where each shop front and landmark sits on <c>city_places.png</c>, as in
        /// <c>Tools/Art/generate_city_places.py</c>. Their lit windows alone are <see cref="PlacesGlow"/> further down.
        /// </summary>
        private static readonly Dictionary<string, Rect2> Places = new Dictionary<string, Rect2>
        {
            { "gasworks", new Rect2(0, ShopHeight, 10 * Cell, 7 * Cell) },
            { "church", new Rect2(10 * Cell, ShopHeight, 7 * Cell, 9 * Cell) },
            { "tram_shed", new Rect2(0, ShopHeight + 9 * Cell, 10 * Cell, 5 * Cell) },
            { "water_tower", new Rect2(10 * Cell, ShopHeight + 9 * Cell, 4 * Cell, 7 * Cell) },
        };

        /// <summary>A shop front's height: its house's wall, and the gable over the eave.</summary>
        private const int ShopHeight = Wall + 48;

        public const int PlacesGlow = ShopHeight + 16 * Cell;

        public static readonly Vector2I PlacesSize = new Vector2I(17 * Cell, 2 * PlacesGlow);

        public static bool HasPlace(CityLandmark landmark) =>
            Places.TryGetValue(landmark.Name, out Rect2 at) && at.Size == new Vector2(landmark.Width, landmark.Depth) * Cell;

        public static Rect2 Place(CityLandmark landmark) => Places[landmark.Name];

        /// <summary>
        /// Where each of the civic works' pictures sits on <c>city_civic.png</c>, as in
        /// <c>Tools/Art/generate_city_places.py</c>'s CIVIC: each lot in three looks (<see cref="CityExtras"/>), the
        /// tram, its rails, the spur from the shed, the buffer and the stop. Their lit windows are <see cref="CivicGlow"/> further down.
        /// </summary>
        private static readonly Dictionary<string, Rect2> Civic = new Dictionary<string, Rect2>
        {
            { "observatory_0", new Rect2(0, 0, 6 * Cell, 6 * Cell) },
            { "observatory_1", new Rect2(6 * Cell, 0, 6 * Cell, 6 * Cell) },
            { "observatory_2", new Rect2(12 * Cell, 0, 6 * Cell, 6 * Cell) },
            { "belfry_0", new Rect2(0, 6 * Cell, 4 * Cell, 6 * Cell) },
            { "belfry_1", new Rect2(4 * Cell, 6 * Cell, 4 * Cell, 6 * Cell) },
            { "belfry_2", new Rect2(8 * Cell, 6 * Cell, 4 * Cell, 6 * Cell) },
            { "tram", new Rect2(12 * Cell, 6 * Cell, 208, 2 * Cell) },
            { "rail", new Rect2(976, 6 * Cell, Cell, Cell) },
            { "spur", new Rect2(1040, 6 * Cell, Cell, Cell) },
            { "buffer", new Rect2(976, 7 * Cell, Cell, Cell) },
            { "stop", new Rect2(1040, 7 * Cell, 32, 2 * Cell) },
        };

        public const int CivicGlow = 12 * Cell;

        public static readonly Vector2I CivicSize = new Vector2I(18 * Cell, 2 * CivicGlow);

        /// <summary>The spur's two rails on its picture, 58 px apart: the tram shed's middle door has them at 289 and 347.</summary>
        public const int SpurRail = 2;
        public const int ShedRail = 289;

        public static Rect2 CivicPiece(string name) => Civic[name];

        public static Rect2 CivicLot(CityLandmark lot, int look) => Civic[lot.Name + "_" + look];

        /// <summary>Whether all three of a lot's looks are on the sheet, each the lot's size.</summary>
        public static bool HasCivicLot(CityLandmark lot)
        {
            for (int look = CityExtras.Site; look <= CityExtras.Fitted; look++)
            {
                if (!Civic.TryGetValue(lot.Name + "_" + look, out Rect2 at) || at.Size != new Vector2(lot.Width, lot.Depth) * Cell)
                {
                    return false;
                }
            }
            return true;
        }

        public static Rect2 ShopFront(int shop) =>
            new Rect2(shop * CityBackdrop.ShopWidth * Cell, 0, CityBackdrop.ShopWidth * Cell, ShopHeight);

        private static Rect2 At(int x, int y, int width, int height) => new Rect2(x, SmallTop + y, width, height);

        public static Rect2 Piece(string name) => Small[name];

        public static bool Has(string name) => Small.ContainsKey(name);

        /// <summary>A house's wall, by its storeys.</summary>
        public static int WallOf(CityHouse house) => Ground + (house.Storeys - 1) * Storey;

        /// <summary>
        /// How much of the roof's back slope shows, its ridge included. The wall takes its height from the
        /// roof, so only the deepest houses show all of it.
        /// </summary>
        public static int BackOf(CityHouse house) => Mathf.Clamp((house.Depth * Cell - WallOf(house)) * 2 / 5, RidgeHeight, Back);

        /// <summary>The bottom <paramref name="height"/> pixels of a back slope, so its ridge is always there.</summary>
        public static Rect2 RoofBack(int colour, int slates, int height) =>
            new Rect2(colour * ColourPitch + slates * Cell, Back - height, Cell, height);

        /// <summary>The bottom <paramref name="height"/> pixels of a front slope, so its eave is always there.</summary>
        public static Rect2 RoofFront(int colour, int slates, int height) =>
            new Rect2(colour * ColourPitch + slates * Cell, Back + Front - height, Cell, height);

        public static Rect2 RoofCap(int colour, bool east, int height) =>
            new Rect2(colour * ColourPitch + 2 * Cell + (east ? Cap : 0), 0, Cap, height);

        /// <summary>The bottom <paramref name="height"/> pixels of a wall's column.</summary>
        public static Rect2 WallColumn(int colour, CityWall wall, int height) =>
            new Rect2(colour * 3 * Cell + (int)wall * Cell, WallTop + Wall - height, Cell, height);

        /// <summary>A wall window's top left corner, from its column's foot.</summary>
        public static Vector2 WindowAt(int slot) =>
            new Vector2(18, slot == CityWindow.Lower ? 26 - Ground : 18 - Ground - Storey * (slot == CityWindow.Top ? 2 : 1));
    }
}
