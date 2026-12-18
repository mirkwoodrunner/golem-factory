using System.Collections.Generic;
using GolemFactory.Buildings;
using GolemFactory.Compat;

namespace GolemFactory.World
{
    /// <summary>
    /// A steam pipe passing under a belt on one tile (docs/crossings-design.md): which two
    /// buildings can share a tile, and which way steam runs through it. Pure, like
    /// <see cref="BeltShapeRules"/>; <c>BuildModeController</c> owns what stands where.
    /// </summary>
    public static class PipeCrossingRules
    {
        /// <summary>
        /// The way a pipe runs under a belt facing <paramref name="beltFacing"/>: straight across it.
        /// <see cref="Facing.North"/> stands for north and south, <see cref="Facing.East"/> for east and west.
        /// </summary>
        public static Facing AxisUnder(Facing beltFacing) => IsNorthSouth(beltFacing) ? Facing.East : Facing.North;

        public static bool IsAlong(Facing axis, Facing way) => IsNorthSouth(axis) == IsNorthSouth(way);

        /// <summary>
        /// Whether steam passes between <paramref name="pipe"/> and the cell <paramref name="offset"/>
        /// from it. A pipe in the open joins on all four sides; one under a belt only along its axis.
        /// </summary>
        public static bool Conducts(IReadOnlyDictionary<Vector2Int, Facing> crossings, Vector2Int pipe, Vector2Int offset) =>
            crossings == null || !crossings.TryGetValue(pipe, out Facing axis) || IsNorthSouth(axis) == (offset.x == 0);

        /// <summary>One of the two carries goods and the other steam: the pair a crossing is made of, or nearly.</summary>
        public static bool IsBeltAndPipe(PlaceableBuilding a, PlaceableBuilding b) =>
            (HasBelt(a) && HasPipe(b)) || (HasPipe(a) && HasBelt(b));

        /// <summary>Whether the two can share a tile at all. A splitter sends goods every way, so it never can.</summary>
        public static bool CanShareTile(PlaceableBuilding a, PlaceableBuilding b) =>
            IsBeltAndPipe(a, b) && a.GetPart<PlaceableBeltSplitter>() == null && b.GetPart<PlaceableBeltSplitter>() == null;

        private static bool HasBelt(PlaceableBuilding b) => b?.GetPart<PlaceableBelt>() != null;

        private static bool HasPipe(PlaceableBuilding b) => b?.GetPart<PlaceableSteamPipe>() != null;

        private static bool IsNorthSouth(Facing f) => f == Facing.North || f == Facing.South;
    }
}
