using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.Steam;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Layouts
{
    /// <summary>
    /// A piece of the player's factory, copied to stamp down again (docs/layouts-design.md §2): its
    /// buildings and golems, on cells counted from its south-west corner. Never changes: turning it
    /// makes another.
    ///
    /// <para>
    /// The code's word is <c>FactoryLayout</c> because <c>SandboxLayout</c> and <c>GolemLayout</c> were
    /// taken; the player reads "layout".
    /// </para>
    /// </summary>
    public sealed class FactoryLayout
    {
        private readonly Func<string, PlaceableBuilding> _prefabs;
        private readonly Dictionary<Vector2Int, BuildingCopy> _belts = new Dictionary<Vector2Int, BuildingCopy>();
        private readonly Dictionary<Vector2Int, BuildingCopy> _pipes = new Dictionary<Vector2Int, BuildingCopy>();
        private readonly HashSet<Vector2Int> _boilers = new HashSet<Vector2Int>();
        private readonly Dictionary<Vector2Int, Facing> _crossings = new Dictionary<Vector2Int, Facing>();

        private FactoryLayout(IEnumerable<BuildingCopy> buildings, IEnumerable<GolemCopy> golems, IReadOnlyList<string> leftOut,
            Vector2Int size, Func<string, PlaceableBuilding> prefabs)
        {
            Buildings = buildings.ToArray();
            Golems = golems.ToArray();
            LeftOut = leftOut;
            Size = size;
            _prefabs = prefabs;
            foreach (BuildingCopy building in Buildings)
            {
                PlaceableBuilding prefab = PrefabOf(building);
                if (prefab.GetPart<PlaceableBelt>() != null)
                {
                    _belts[building.Cell] = building;
                }
                else if (prefab.GetPart<PlaceableSteamPipe>() != null)
                {
                    _pipes[building.Cell] = building;
                }
                else if (prefab.GetPart<PlaceableBoiler>() != null)
                {
                    _boilers.Add(building.Cell);
                }
            }
            foreach (Vector2Int cell in _pipes.Keys.Where(_belts.ContainsKey))
            {
                _crossings[cell] = PipeCrossingRules.AxisUnder(_belts[cell].Facing);
            }
        }

        public IReadOnlyList<BuildingCopy> Buildings { get; }
        public IReadOnlyList<GolemCopy> Golems { get; }

        /// <summary>The player's names for what stood in the box and can't be copied, each once.</summary>
        public IReadOnlyList<string> LeftOut { get; }

        /// <summary>How many cells it spans, east and north.</summary>
        public Vector2Int Size { get; }

        public int Count => Buildings.Count + Golems.Count;

        /// <summary>The south-west corner when <paramref name="pointer"/> is in its middle.</summary>
        public Vector2Int CornerAt(Vector2Int pointer) => pointer - new Vector2Int(Size.x / 2, Size.y / 2);

        public PlaceableBuilding PrefabOf(BuildingCopy building) => _prefabs(building.PrefabKey);

        /// <summary>
        /// What stands from <paramref name="from"/> to <paramref name="to"/>, two corners in any order,
        /// trimmed to what it holds. Empty, not null, when there's nothing to copy.
        /// </summary>
        internal static FactoryLayout Copy(BuildModeController build, IEnumerable<GolemEntity> golems, Vector2Int from, Vector2Int to)
        {
            var min = new Vector2Int(Math.Min(from.x, to.x), Math.Min(from.y, to.y));
            var max = new Vector2Int(Math.Max(from.x, to.x), Math.Max(from.y, to.y));
            var buildings = new List<BuildingCopy>();
            var leftOut = new List<string>();
            var seen = new HashSet<object>(); // the Clock Tower is on nine cells
            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    var cell = new Vector2Int(x, y);
                    foreach (PlaceableBuilding there in new[] { build.OccupantAt(cell) as PlaceableBuilding, build.PipeUnder(cell) })
                    {
                        if (there == null || !seen.Add(there))
                        {
                            continue;
                        }
                        BuildingCopy copy = BuildingCopy.Of(there);
                        if (copy != null && build.FindPrefab(copy.PrefabKey) != null)
                        {
                            buildings.Add(copy);
                        }
                        else
                        {
                            Name(leftOut, NameOf(there));
                        }
                    }
                }
            }

            bool InBox(Vector2Int cell) => cell.x >= min.x && cell.x <= max.x && cell.y >= min.y && cell.y <= max.y;
            foreach (PlaceableBuilding authored in build.Authored?.Invoke() ?? Array.Empty<PlaceableBuilding>())
            {
                if (InBox(authored.Cell) && seen.Add(authored))
                {
                    Name(leftOut, NameOf(authored));
                }
            }

            var copies = new List<GolemCopy>();
            foreach (GolemEntity golem in golems.Where(g => g != null && !g.IsRemoved && !g.IsHeld && InBox(g.Cell)))
            {
                GolemCopy copy = GolemCopy.Of(golem);
                if (copy != null)
                {
                    copies.Add(copy);
                }
                else
                {
                    Name(leftOut, GolemNames.Short(golem));
                }
            }
            return Trimmed(buildings, copies, leftOut, build.FindPrefab);
        }

        /// <summary>One golem, as the pick key takes it.</summary>
        internal static FactoryLayout Of(GolemCopy golem, Func<string, PlaceableBuilding> prefabs) =>
            Trimmed(new List<BuildingCopy>(), new List<GolemCopy> { golem }, Array.Empty<string>(), prefabs);

        /// <summary>Pieces read back from a save, trimmed to what's left of them.</summary>
        internal static FactoryLayout Of(List<BuildingCopy> buildings, List<GolemCopy> golems, Func<string, PlaceableBuilding> prefabs) =>
            Trimmed(buildings, golems, Array.Empty<string>(), prefabs);

        /// <summary>Pieces on the world's own cells, as outlines are kept.</summary>
        internal static FactoryLayout InPlace(IEnumerable<BuildingCopy> buildings, IEnumerable<GolemCopy> golems, Func<string, PlaceableBuilding> prefabs) =>
            new FactoryLayout(buildings, golems, Array.Empty<string>(), Vector2Int.zero, prefabs);

        private static string NameOf(PlaceableBuilding building) =>
            building.GetPart<PlaceableClockTower>()?.DisplayName ?? BuildMenuLabels.NameFor(building.PrefabKey ?? building.name);

        private static void Name(List<string> names, string name)
        {
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        private static FactoryLayout Trimmed(List<BuildingCopy> buildings, List<GolemCopy> golems, IReadOnlyList<string> leftOut,
            Func<string, PlaceableBuilding> prefabs)
        {
            Vector2Int[] cells = buildings.Select(b => b.Cell).Concat(golems.Select(g => g.Cell)).ToArray();
            if (cells.Length == 0)
            {
                return new FactoryLayout(buildings, golems, leftOut, Vector2Int.zero, prefabs);
            }
            var corner = new Vector2Int(cells.Min(c => c.x), cells.Min(c => c.y));
            var size = new Vector2Int(cells.Max(c => c.x) - corner.x + 1, cells.Max(c => c.y) - corner.y + 1);
            return new FactoryLayout(buildings.Select(b => b.At(b.Cell - corner, b.Facing)),
                golems.Select(g => g.At(g.Cell - corner, g.Facing)), leftOut, size, prefabs);
        }

        /// <summary>The same, a quarter turn clockwise: cells and facings together, so a golem keeps the crates behind and in front of it.</summary>
        public FactoryLayout Turned()
        {
            Vector2Int Turn(Vector2Int cell) => new Vector2Int(cell.y, Size.x - 1 - cell.x);
            return new FactoryLayout(
                Buildings.Select(b => b.At(Turn(b.Cell), FacingUtility.RotateClockwise(b.Facing))),
                Golems.Select(g => g.At(Turn(g.Cell), FacingUtility.RotateClockwise(g.Facing))),
                LeftOut, new Vector2Int(Size.y, Size.x), _prefabs);
        }

        /// <summary>What all of it costs to build, each good once.</summary>
        public IReadOnlyList<RecipeIngredient> Price => _price ??= BuildModeController.Totals(
            Buildings.SelectMany(b => PrefabOf(b).Cost).Concat(Golems.SelectMany(g => g.Chassis.cost)));

        private IReadOnlyList<RecipeIngredient> _price;

        /// <summary>Whether <paramref name="other"/> is this layout, whichever way either is turned. Who the golems were doesn't count.</summary>
        internal bool IsSameAs(FactoryLayout other)
        {
            if (other.Buildings.Count != Buildings.Count || other.Golems.Count != Golems.Count)
            {
                return false;
            }
            for (int turn = 0; turn < 4; turn++, other = other.Turned())
            {
                if (other.Size == Size && HasAllOf(other))
                {
                    return true;
                }
            }
            return false;
        }

        private bool HasAllOf(FactoryLayout other)
        {
            ILookup<Vector2Int, BuildingCopy> buildings = Buildings.ToLookup(b => b.Cell);
            ILookup<Vector2Int, GolemCopy> golems = Golems.ToLookup(g => g.Cell);
            return other.Buildings.All(o => buildings[o.Cell].Any(b => LayoutStamp.IsSame(b, o, PrefabOf(o)) && b.Labels.SequenceEqual(o.Labels)))
                && other.Golems.All(o => golems[o.Cell].Any(g => g.Facing == o.Facing && g.SameProgram(o)));
        }

        /// <summary>"2 golems, 6 buildings".</summary>
        public string Summary => Describe(Golems.Count, Buildings.Count);

        internal static string Describe(int golems, int buildings)
        {
            string g = golems == 0 ? "" : golems + (golems == 1 ? " golem" : " golems");
            string b = buildings == 0 ? "" : buildings + (buildings == 1 ? " building" : " buildings");
            return g.Length == 0 && b.Length == 0 ? "Nothing to copy" : g.Length == 0 ? b : b.Length == 0 ? g : g + ", " + b;
        }

        // --- The pictures its belts and pipes draw, from each other alone -------------------------

        private static readonly Facing[] Sides = { Facing.North, Facing.East, Facing.South, Facing.West };

        /// <summary>The shape of the belt in <paramref name="building"/>, from the layout's own belts that feed it.</summary>
        public BeltShape BeltShapeOf(BuildingCopy building)
        {
            if (!_shapes.TryGetValue(building, out BeltShape shape))
            {
                _shapes[building] = shape = ResolveShape(building);
            }
            return shape;
        }

        // A layout never changes, and its ghost asks again at every cell.
        private readonly Dictionary<BuildingCopy, BeltShape> _shapes = new Dictionary<BuildingCopy, BeltShape>();

        private BeltShape ResolveShape(BuildingCopy building)
        {
            var entries = new List<Facing>(4);
            foreach (Facing side in Sides)
            {
                if (_belts.TryGetValue(FacingUtility.TargetCell(building.Cell, side), out BuildingCopy from)
                    && (IsSplitter(from) ? BeltPlacementRules.ShouldSplitTo(from.Cell, building.Cell, building.Facing)
                        : BeltPlacementRules.ShouldLink(from.Cell, from.Facing, building.Cell, building.Facing)))
                {
                    entries.Add(BeltShapeRules.EntryDirectionFromSide(side));
                }
            }
            return BeltShapeRules.Resolve(building.Facing, entries);
        }

        /// <summary>The piece a pipe in the layout draws, and which way round.</summary>
        public PipeShape PipeShapeOf(BuildingCopy building, out Facing orientation)
        {
            if (_crossings.TryGetValue(building.Cell, out orientation))
            {
                return PipeShape.Crossing;
            }
            PipeShapeRules.Resolve(Joins(building.Cell, Facing.North), Joins(building.Cell, Facing.East),
                Joins(building.Cell, Facing.South), Joins(building.Cell, Facing.West), building.Facing,
                out PipeShape shape, out orientation);
            return shape;
        }

        /// <summary>Whether the layout's pipe on <paramref name="cell"/> joins a pipe or a boiler of its own on this side.</summary>
        internal bool Joins(Vector2Int cell, Facing side)
        {
            Vector2Int next = FacingUtility.TargetCell(cell, side);
            return PipeCrossingRules.Conducts(_crossings, cell, next - cell)
                && (_boilers.Contains(next) || (_pipes.ContainsKey(next) && PipeCrossingRules.Conducts(_crossings, next, next - cell)));
        }

        private bool IsSplitter(BuildingCopy belt) => PrefabOf(belt).GetPart<PlaceableBeltSplitter>() != null;
    }
}
