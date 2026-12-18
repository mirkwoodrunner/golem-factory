using System.Collections.Generic;
using GolemFactory.Compat;

namespace GolemFactory.World
{
    /// <summary>One house of the city: a run of columns, its roof seen from above and its wall facing south.</summary>
    public readonly struct CityHouse
    {
        /// <summary>The house's west column and south row, in cells. The wall's foot is the south row's south edge.</summary>
        public readonly int X;
        public readonly int Y;

        public readonly int Width;

        /// <summary>Cells from the wall's foot to the back of the roof.</summary>
        public readonly int Depth;

        /// <summary>Which of <see cref="CityBackdrop.RoofColours"/> and <see cref="CityBackdrop.WallColours"/> it wears.</summary>
        public readonly int Roof;
        public readonly int Wall;

        /// <summary>Which of <see cref="CityBackdrop.ShopFronts"/> it has on its ground floor, or -1 for a plain house.</summary>
        public readonly int Shop;

        public CityHouse(int x, int y, int width, int depth, int roof, int wall, int shop = -1)
        {
            Shop = shop;
            X = x;
            Y = y;
            Width = width;
            Depth = depth;
            Roof = roof;
            Wall = wall;
        }

        /// <summary>One to <see cref="MostStoreys"/>. A wall takes its height from the roof, so a shallow house has fewer.</summary>
        public const int MostStoreys = 3;

        public int Storeys => Depth >= 6 ? 3 : Depth == 5 ? 2 + CityBackdrop.Hash(X, Y, 14) % 2 : Depth == 4 ? 2 : 1;

        /// <summary>The column with the street door: always one, with a window over it if there's a floor over it.</summary>
        public int DoorColumn => CityBackdrop.Hash(X, Y, 3) % Width;

        /// <summary>
        /// What a column of the wall holds, each floor over the ground floor like the next. A shop's
        /// ground floor is behind its front, and upstairs it has a window in every column.
        /// </summary>
        public CityWall WallAt(int column) =>
            Shop >= 0 ? CityWall.TwoWindows
            : column == DoorColumn ? CityWall.DoorAndWindow
            : CityBackdrop.Hash(X + column, Y, 4) % 4 == 0 ? CityWall.OneWindow : CityWall.TwoWindows;

        /// <summary>Which of the two slate patterns a column's roof has.</summary>
        public int SlatesAt(int column) => CityBackdrop.Hash(X + column, Y, 5) % 2;

        /// <summary>The column whose roof has a skylight, or -1. Only a deep roof has room for one.</summary>
        public int SkylightColumn => Depth == 5 && Storeys == 2 && CityBackdrop.Hash(X, Y, 6) % 5 < 2 ? CityBackdrop.Hash(X, Y, 7) % Width : -1;

        /// <summary>The column whose ridge has a chimney, or -1: three houses in four.</summary>
        public int ChimneyColumn => CityBackdrop.Hash(X, Y, 8) % 4 == 0 ? -1 : CityBackdrop.Hash(X, Y, 9) % Width;

        public bool StoneChimney => CityBackdrop.Hash(X, Y, 10) % 3 == 0;

        /// <summary>How far a plume reaches past the back of its house, in cells, and how far east of its chimney's column.</summary>
        public const int PlumeRows = 4;
        public const int PlumeColumns = 1;

        /// <summary>
        /// Whether its chimney smokes: about one in three. Never one whose plume would reach ground the player has
        /// or can buy, where the floor would cut it off.
        /// </summary>
        public bool Smokes
        {
            get
            {
                if (ChimneyColumn < 0 || CityBackdrop.Hash(X, Y, 15) % 5 >= 2)
                {
                    return false;
                }
                for (int x = 0; x <= PlumeColumns; x++)
                {
                    for (int y = 0; y <= PlumeRows; y++)
                    {
                        if (CityBackdrop.IsKept(X + ChimneyColumn + x, Y + Depth - 1 + y))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }
        }
    }

    /// <summary>A column of a house's wall, in the order the art's sheet has them.</summary>
    public enum CityWall
    {
        /// <summary>One on every floor.</summary>
        TwoWindows,

        /// <summary>The street door, and a window on every floor over it.</summary>
        DoorAndWindow,

        /// <summary>On the ground floor, under a blank wall.</summary>
        OneWindow,
    }

    /// <summary>A window of a house: lit while its rank is under the city's lit share.</summary>
    public readonly struct CityWindow
    {
        /// <summary>Where in its column a window is: the ground floor, the floor over it, the roof, or the third floor.</summary>
        public const int Lower = 0;
        public const int Upper = 1;
        public const int Skylight = 2;
        public const int Top = 3;

        public readonly int Column;
        public readonly int Slot;

        /// <summary>0 to 999: the order windows light in. A thousandth of the city's windows lights at each.</summary>
        public readonly int Rank;

        public CityWindow(int column, int slot, int rank)
        {
            Column = column;
            Slot = slot;
            Rank = rank;
        }
    }

    /// <summary>A lone thing in the city: a fence panel, a stack of timber, a moored barge, a length of quay wall.</summary>
    public readonly struct CityPiece
    {
        /// <summary>The piece's name on the art's sheet.</summary>
        public readonly string Name;

        /// <summary>Where the middle of its foot stands, in cell coordinates (cell centres are integers).</summary>
        public readonly Vector2 Foot;

        public CityPiece(string name, float x, float y)
        {
            Name = name;
            Foot = new Vector2(x, y);
        }
    }

    /// <summary>A building the city has one of, on a lot of its own, so that places can be told apart.</summary>
    public readonly struct CityLandmark
    {
        /// <summary>The landmark's name on the art's sheet.</summary>
        public readonly string Name;

        /// <summary>The lot's west column and south row, in cells. The picture fills the lot.</summary>
        public readonly int X, Y, Width, Depth;

        public CityLandmark(string name, int x, int y, int width, int depth)
        {
            Name = name;
            X = x;
            Y = y;
            Width = width;
            Depth = depth;
        }
    }

    /// <summary>What lies between the houses.</summary>
    public enum CityGround
    {
        Cobbles,
        Yard,
        Harbour,
    }

    /// <summary>A rectangle of one ground, in whole cells, both corners in it, at a brightness (1 is the tile as painted).</summary>
    public readonly struct CityPatch
    {
        public readonly CityGround Ground;
        public readonly int West, East, South, North;
        public readonly float Brightness;

        public CityPatch(CityGround ground, int west, int east, int south, int north, float brightness = 1f)
        {
            Ground = ground;
            West = west;
            East = east;
            South = south;
            North = north;
            Brightness = brightness;
        }
    }

    /// <summary>
    /// The city drawn around the workshop, the street, the square and the Docks
    /// (docs/city-backdrop-design.md). Looks only: nothing here is in the grid, and no rule reads it.
    ///
    /// <para>
    /// One fixed city, worked out once from hashes of its own cells, so it's the same on every machine and
    /// in every game and no save keeps it. Houses stand in terraces, laid out south and north from the
    /// street, on every cell that isn't <see cref="IsKept"/>.
    /// </para>
    /// </summary>
    public static class CityBackdrop
    {
        /// <summary>
        /// The city's edges: as far as a 21:9 screen shows at the widest zoom
        /// (<see cref="Player.CameraRigRules.MaxOrthographicSize"/>) from anywhere the player can stand.
        /// </summary>
        public const int West = -70;
        public const int East = 100;
        public const int South = -45;
        public const int North = 39;

        /// <summary>The widest screen the edges allow for: 21:9 as it is sold, 3440 x 1440.</summary>
        public const float WidestAspect = 3440f / 1440f;

        public const int RoofColours = 6;
        public const int WallColours = 4;

        /// <summary>The shop fronts the art has, and the size of every shop: as wide as its front, with three storeys.</summary>
        public const int ShopFronts = 3;
        public const int ShopWidth = 5;
        public const int ShopDepth = 6;

        /// <summary>
        /// Each in view of somewhere the player walks outdoors, where the city isn't dimmed: the church and the
        /// water tower on either side of the square, the tram shed past the street's west end, and the gasworks near
        /// its east end, by the harbour its coal comes in at.
        /// </summary>
        public static readonly IReadOnlyList<CityLandmark> Landmarks = new[]
        {
            new CityLandmark("church", TownSquare.HalfExtent + 2, FloorLayout.WorldMinY - 10, 7, 9),
            new CityLandmark("tram_shed", -FloorLayout.StreetHalfExtent - 12, FloorLayout.WorldMinY + 2, 10, 5),
            new CityLandmark("water_tower", -TownSquare.HalfExtent - 5, FloorLayout.WorldMinY - 8, 4, 7),
            new CityLandmark("gasworks", Docks.West - 11, FloorLayout.WorldMinY - 8, 10, 7),
        };

        /// <summary>
        /// The lots of the civic works seen from the street (§4, <see cref="CityExtras"/>): the Observatory's south of the
        /// street's west half, the Great Bell's between the church and the gasworks, each far enough from the square to leave the City Watch's
        /// windows in view. Fenced sites from the start, so no
        /// house is knocked down for them (invariant 5); each picture rises to the street's pavement, in view from it.
        /// </summary>
        public static readonly IReadOnlyList<CityLandmark> CivicLots = new[]
        {
            new CityLandmark("observatory", -TownSquare.HalfExtent - 16, FloorLayout.WorldMinY - 7, 6, 6),
            new CityLandmark("belfry", TownSquare.HalfExtent + 15, FloorLayout.WorldMinY - 7, 4, 6),
        };

        /// <summary>Ranks run 0 to this, so a lit share is in thousandths.</summary>
        public const int WindowRanks = 1000;

        /// <summary>The share of windows lit in a new game, in thousandths.</summary>
        public const int LitAtFirst = 120;

        // The ground kept for Floor Expansion and for the Docks (§2): never a house on it.
        private const int YardNorth = FloorLayout.MaxNorthExtent + 2; // the back wall's face is two cells tall
        private const int HarbourNorth = Docks.Bottom - 1;

        private static List<CityHouse> _houses;
        private static List<CityPiece> _pieces;

        /// <summary>Every house, from the north to the south, so drawing in order puts the nearer one in front.</summary>
        public static IReadOnlyList<CityHouse> Houses => _houses ??= Build();

        public static IReadOnlyList<CityPiece> Pieces => _pieces ??= new List<CityPiece>(BuildPieces());

        public static bool InExtent(int x, int y) => x >= West && x <= East && y >= South && y <= North;

        public static bool IsHarbour(int x, int y) => x >= Docks.West && y <= HarbourNorth;

        /// <summary>
        /// Whether a cell stays clear of houses: ground the player has or can buy, the walls and kerbs
        /// round it, the harbour with its bank, and a lane along every edge the player can walk to.
        /// </summary>
        public static bool IsKept(int x, int y)
        {
            int room = FloorLayout.HalfExtent + 1;
            int street = FloorLayout.StreetHalfExtent + 1;
            int square = TownSquare.HalfExtent + 1;
            return (x >= -room && x <= room && y >= -room && y <= YardNorth + 1)
                // The street and the Docks' lane, with the pavement south of them and the wall's face north.
                || (x >= -street && x <= Docks.West && y >= FloorLayout.WorldMinY - 1 && y <= -FloorLayout.HalfExtent + 1)
                || (x >= -square && x <= square && y >= TownSquare.Bottom - 1 && y <= TownSquare.Top)
                || (x >= Docks.West - 1 && x <= Docks.East + 1 && y >= Docks.Bottom - 1 && y <= Docks.MaxNorth + 1)
                || (x >= Docks.West - 1 && y <= HarbourNorth + 1);
        }

        /// <summary>The ground, painted in order: cobbles everywhere, then the yard, then the harbour, darker with distance.</summary>
        public static IEnumerable<CityPatch> Grounds()
        {
            yield return new CityPatch(CityGround.Cobbles, West, East, South, North);
            yield return new CityPatch(CityGround.Yard, -FloorLayout.HalfExtent, FloorLayout.HalfExtent, FloorLayout.DefaultNorthExtent + 1, YardNorth);
            for (int y = HarbourNorth; y >= South; y--)
            {
                yield return new CityPatch(CityGround.Harbour, Docks.West, East, y, y, WaterBrightness(y));
            }
        }

        /// <summary>The harbour by row: the two rows under the quay as the open Docks paint them, then darker every second row, down to a dark sea.</summary>
        public static float WaterBrightness(int y) =>
            Mathf.Clamp(1f - 0.19f * ((HarbourNorth - y) / 2), 0.34f, 1f);

        /// <summary>A house's windows, west to east, the skylight last.</summary>
        public static IEnumerable<CityWindow> WindowsOf(CityHouse house)
        {
            for (int column = 0; column < house.Width; column++)
            {
                CityWall wall = house.WallAt(column);
                if (wall != CityWall.DoorAndWindow && house.Shop < 0)
                {
                    yield return new CityWindow(column, CityWindow.Lower, RankOf(house, column, CityWindow.Lower));
                }
                if (wall != CityWall.OneWindow && house.Storeys > 1)
                {
                    yield return new CityWindow(column, CityWindow.Upper, RankOf(house, column, CityWindow.Upper));
                    if (house.Storeys > 2)
                    {
                        yield return new CityWindow(column, CityWindow.Top, RankOf(house, column, CityWindow.Top));
                    }
                }
            }
            int skylight = house.SkylightColumn;
            if (skylight >= 0)
            {
                yield return new CityWindow(skylight, CityWindow.Skylight, RankOf(house, skylight, CityWindow.Skylight));
            }
        }

        private static int RankOf(CityHouse house, int column, int slot) =>
            Hash(house.X + column, house.Y, 20 + slot) % WindowRanks;

        /// <summary>A small hash of a cell, never negative and the same on every machine.</summary>
        public static int Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)x) * 16777619u;
                h ^= h >> 13;
                h = (h ^ (uint)y) * 16777619u;
                h ^= h >> 15;
                h = (h ^ (uint)salt) * 16777619u;
                h ^= h >> 13;
                h *= 1540483477u;
                h ^= h >> 16;
                return (int)(h & 0x7fffffff);
            }
        }

        private static List<CityHouse> Build()
        {
            var taken = new bool[East - West + 1, North - South + 1];
            for (int x = West; x <= East; x++)
            {
                for (int y = South; y <= North; y++)
                {
                    taken[x - West, y - South] = IsKept(x, y);
                }
            }

            // Every cell of the house must be free, and the row south of it, so its door opens onto a lane.
            bool Fits(int x, int y, int width, int depth)
            {
                for (int cx = x; cx < x + width; cx++)
                {
                    for (int cy = y - 1; cy < y + depth; cy++)
                    {
                        if (!InExtent(cx, cy) || taken[cx - West, cy - South])
                        {
                            // A lane the player can see already (a kept cell south of the door) will do.
                            if (cy == y - 1 && InExtent(cx, cy) && IsKept(cx, cy))
                            {
                                continue;
                            }
                            return false;
                        }
                    }
                }
                return true;
            }

            var houses = new List<CityHouse>();
            void Place(int x, int y, int width, int depth, int shop = -1)
            {
                int roof = Hash(x, y, 1) % RoofColours;
                if (houses.Count > 0 && houses[houses.Count - 1].Roof == roof)
                {
                    roof = (roof + 1) % RoofColours; // two neighbours never share a roof
                }
                houses.Add(new CityHouse(x, y, width, depth, roof, Hash(x, y, 2) % WallColours, shop));
                Take(x, y, width, depth);
            }

            // A building's own cells, and the lane south of it.
            void Take(int x, int y, int width, int depth)
            {
                for (int cx = x; cx < x + width; cx++)
                {
                    for (int cy = y - 1; cy < y + depth; cy++)
                    {
                        taken[cx - West, cy - South] = true;
                    }
                }
            }

            foreach (CityLandmark landmark in Landmarks)
            {
                Take(landmark.X, landmark.Y, landmark.Width, landmark.Depth);
            }
            foreach (CityLandmark lot in CivicLots)
            {
                Take(lot.X, lot.Y, lot.Width, lot.Depth);
            }

            // The market street's north side, on either side of the workshop: shops, each front unlike its neighbours'.
            int fronts = 0;
            foreach (int first in new[] { -FloorLayout.StreetHalfExtent, FloorLayout.HalfExtent + 2 })
            {
                for (int x = first; x < first + 4 * ShopWidth; x += ShopWidth)
                {
                    Place(x, -FloorLayout.HalfExtent + 2, ShopWidth, ShopDepth, fronts++ % ShopFronts);
                }
            }

            // Terraces: every house on a row is as deep as the next, so the roofs line up along a street.
            void Terrace(int y, int depth, int west, int east)
            {
                for (int x = west; x <= east; x++)
                {
                    int width = 6 + Hash(x, y, 12) % 4;
                    while (width >= 4 && (x + width - 1 > east || !Fits(x, y, width, depth)))
                    {
                        width--;
                    }
                    if (width < 4)
                    {
                        continue;
                    }
                    Place(x, y, width, depth);
                    x += width - 1 + (Hash(x, y, 13) % 6 == 0 ? 1 : 0); // an alley now and then
                }
            }

            // South of the street, downward from its pavement, so the houses nearest the player stand close
            // behind it; a shallower house where the square's end leaves less room.
            for (int top = FloorLayout.WorldMinY - 2, depth = 6; top - depth > South; top -= depth + 1, depth = 11 - depth)
            {
                Terrace(top - depth + 1, depth, West, Docks.West - 1);
                Terrace(top - depth + 1, depth - 1, West, Docks.West - 1);
            }
            for (int y = FloorLayout.WorldMinY - 1; y <= North; y++)
            {
                Terrace(y, 5 + Hash(0, y, 11) % 2, West, East);
            }

            // Then the gaps the terraces left, with whatever fits.
            for (int y = South + 1; y <= North; y++)
            {
                for (int x = West; x <= East; x++)
                {
                    bool placed = false;
                    for (int depth = 5; depth >= 2 && !placed; depth--)
                    {
                        for (int width = 7; width >= 2 && !placed; width--)
                        {
                            if (Fits(x, y, width, depth))
                            {
                                Place(x, y, width, depth);
                                placed = true;
                            }
                        }
                    }
                }
            }

            houses.Sort((a, b) => a.Y != b.Y ? b.Y.CompareTo(a.Y) : a.X.CompareTo(b.X));
            return houses;
        }

        private static IEnumerable<CityPiece> BuildPieces()
        {
            // The yard north of the workshop, fenced, shrinking as Floor Expansion is bought. The room's
            // own floor and walls are drawn over it.
            foreach ((string name, float x, float y) in new[]
                     {
                         ("heap", -7f, 25f), ("timber", 6f, 24f), ("timber", 8.5f, 24.4f), ("timber", -5f, 21f),
                         ("heap", 4.5f, 20f), ("heap", 6f, 19.6f), ("timber", -10f, 22.5f), ("heap", -9f, 17f),
                         ("timber", 7f, 16f), ("timber", -1f, 17.5f), ("heap", 10.5f, 18f), ("timber", 1f, 25f),
                         // The wharf, empty until the Docks open.
                         ("timber", 45f, 4f), ("timber", 47.5f, 4.4f), ("heap", 57f, 5f), ("heap", 46f, -2f), ("heap", 47.5f, -2.4f),
                         ("timber", 59f, -1f), ("timber", 52f, 1.5f), ("heap", 62.5f, 2f), ("timber", 42f, -6f),
                         ("timber", 49f, -8f), ("heap", 60f, -11f), ("heap", 44f, -14f), ("timber", 55f, -16f),
                         // Moored in the harbour, well off the quay.
                         ("barge", 49f, -31f), ("barge", 66f, -25f), ("barge", 59f, -32f), ("barge", 85f, -29f), ("barge", 74f, -37f),
                     })
            {
                yield return new CityPiece(name, x, y);
            }

            for (int y = FloorLayout.DefaultNorthExtent + 1; y <= YardNorth; y++)
            {
                yield return new CityPiece("fence_side", -FloorLayout.HalfExtent - 0.5f, y - 0.5f);
                yield return new CityPiece("fence_side", FloorLayout.HalfExtent + 0.5f, y - 0.5f);
            }
            for (int x = -FloorLayout.HalfExtent; x <= FloorLayout.HalfExtent; x++)
            {
                yield return new CityPiece("fence", x, YardNorth + 0.5f);
            }

            for (int y = Docks.Bottom; y <= Docks.MaxNorth; y++)
            {
                if (y > Docks.LaneTop)
                {
                    yield return new CityPiece("fence_side", Docks.West - 0.5f, y - 0.5f);
                }
                yield return new CityPiece("fence_side", Docks.East + 0.5f, y - 0.5f);
            }
            for (int x = Docks.West; x <= Docks.East; x++)
            {
                yield return new CityPiece("fence", x, Docks.MaxNorth + 0.5f);
            }

            // The harbour's stone edge: along the quay and on past it, and down its west side.
            for (int x = Docks.West; x <= East; x++)
            {
                yield return new CityPiece("bank", x, HarbourNorth + 0.28f);
            }
            for (int y = HarbourNorth; y >= South; y--)
            {
                yield return new CityPiece("bank_side", Docks.West - 0.5f, y - 0.5f);
            }
        }
    }
}
