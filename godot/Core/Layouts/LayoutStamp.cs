using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.World;

namespace GolemFactory.Layouts
{
    /// <summary>What a stamp would do with one piece of a layout.</summary>
    public enum StampState
    {
        /// <summary>Built by this click.</summary>
        Built,

        /// <summary>Not built: the goods run out, a golem waits for its buildings, or the workshop holds no more golems.</summary>
        Short,

        /// <summary>Something is in the way, which stops the whole stamp.</summary>
        Blocked,

        /// <summary>The same thing stands there already: nothing to build, and nothing to pay.</summary>
        Standing,
    }

    /// <summary>One piece of a layout at the cell it would stand on: a building or a golem.</summary>
    public sealed class StampPiece
    {
        /// <summary>The piece to build, its cell in the world; one of the two is null.</summary>
        public BuildingCopy Building { get; internal set; }
        public GolemCopy Golem { get; internal set; }

        /// <summary>The same piece as the layout has it, for its picture.</summary>
        public BuildingCopy Drawn { get; internal set; }
        internal GolemCopy DrawnGolem { get; set; }
        public StampState State { get; internal set; }

        public Vector2Int Cell => Building?.Cell ?? Golem.Cell;
    }

    /// <summary>
    /// A layout held over the floor: what a click there would build, and what it would cost
    /// (docs/layouts-design.md §2, §3). The ghost, the plate and the click all read this, so they can't
    /// disagree. It's a snapshot: the click plans again.
    /// </summary>
    public sealed class LayoutStamp
    {
        public const string TileTaken = "something is in the way";
        public const string GolemInTheWay = "a golem is in the way";
        public const string NoMoreGolems = "the workshop holds no more golems";

        private readonly List<StampPiece> _pieces = new List<StampPiece>();

        /// <summary>The buildings, then the golems: the order they're built in, so no golem wakes up facing a crate that isn't there.</summary>
        public IReadOnlyList<StampPiece> Pieces => _pieces;

        /// <summary>The world's cell under the layout's south-west corner.</summary>
        public Vector2Int Corner { get; private set; }

        /// <summary>The price of everything that isn't standing yet.</summary>
        public List<RecipeIngredient> Price { get; private set; }

        /// <summary>The price of what this click builds.</summary>
        public List<RecipeIngredient> Cost { get; private set; }

        /// <summary>
        /// Why nothing can be stamped here, in a few words for the cursor, or null. With outlines, why
        /// the first blocked one stays.
        /// </summary>
        public string Refusal { get; private set; }

        /// <summary>How many pieces aren't standing yet, and how many of them this click builds.</summary>
        public int ToBuild { get; private set; }
        public int Builds { get; private set; }

        /// <summary>Whether a golem stays out because the workshop holds no more of them, its goods being there.</summary>
        public bool WorkshopFull { get; private set; }

        public int Count(StampState state) => _pieces.Count(p => p.State == state);

        /// <param name="passOver">For outlines: a blocked piece stays behind, and the rest is built.</param>
        internal static LayoutStamp Plan(BuildModeController build, FactoryLayout layout, Vector2Int corner,
            IEnumerable<GolemEntity> golems, int golemRoom, bool passOver = false)
        {
            var plan = new LayoutStamp { Corner = corner };
            var standing = new Dictionary<Vector2Int, GolemEntity>();
            foreach (GolemEntity golem in golems)
            {
                if (golem != null && !golem.IsRemoved && !golem.IsHeld)
                {
                    standing[golem.Cell] = golem;
                }
            }

            plan._pieces.Capacity = layout.Count;
            var alreadyBuilt = new HashSet<Vector2Int>();
            foreach (BuildingCopy drawn in layout.Buildings)
            {
                BuildingCopy copy = drawn.At(corner + drawn.Cell, drawn.Facing);
                plan._pieces.Add(new StampPiece { Building = copy, Drawn = drawn, State = plan.Ground(build, layout, copy, drawn, standing) });
                if (plan._pieces[plan._pieces.Count - 1].State == StampState.Standing)
                {
                    alreadyBuilt.Add(copy.Cell);
                }
            }
            foreach (GolemCopy drawn in layout.Golems)
            {
                GolemCopy copy = drawn.At(corner + drawn.Cell, drawn.Facing);
                plan._pieces.Add(new StampPiece { Golem = copy, DrawnGolem = drawn, State = plan.Ground(build, copy, standing, alreadyBuilt) });
            }
            plan.Pay(build, layout, golemRoom, passOver);
            return plan;
        }

        // What the ground says of a building: standing already, blocked, or (as Built) free.
        private StampState Ground(BuildModeController build, FactoryLayout layout, BuildingCopy copy, BuildingCopy drawn,
            Dictionary<Vector2Int, GolemEntity> golems)
        {
            PlaceableBuilding prefab = layout.PrefabOf(copy);
            if (IsSame(build.OccupantAt(copy.Cell) as PlaceableBuilding, copy, prefab) || IsSame(build.PipeUnder(copy.Cell), copy, prefab))
            {
                return StampState.Standing;
            }
            if (!build.IsCellBuildable(copy.Cell))
            {
                return Block("off the ground");
            }
            if (golems.ContainsKey(copy.Cell))
            {
                return Block(GolemInTheWay);
            }
            if (!build.HasRoomFor(prefab, copy.Cell, copy.Facing, out string why))
            {
                return Block(why.Length > 0 ? why : TileTaken);
            }
            // Over or under something that stands: HasRoomFor knows the world's belts and pipes, and
            // the layout brings its own, which can't turn on a crossing either.
            if (build.OccupantAt(copy.Cell) is PlaceableBuilding there)
            {
                if (prefab.GetPart<PlaceableBelt>() != null)
                {
                    return layout.BeltShapeOf(drawn) == BeltShape.Straight ? StampState.Built : Block("can't turn over a pipe");
                }
                return layout.Joins(drawn.Cell, there.Facing) || layout.Joins(drawn.Cell, FacingUtility.Opposite(there.Facing))
                    ? Block("only straight across a belt") : StampState.Built;
            }
            return StampState.Built;
        }

        // A golem stands where the player could set one down: on bare ground with no golem on it.
        private StampState Ground(BuildModeController build, GolemCopy copy, Dictionary<Vector2Int, GolemEntity> golems, HashSet<Vector2Int> alreadyBuilt)
        {
            if (golems.TryGetValue(copy.Cell, out GolemEntity there))
            {
                return there.Facing == copy.Facing && copy.SameProgram(there) ? StampState.Standing : Block(GolemInTheWay);
            }
            if (!build.IsCellBuildable(copy.Cell))
            {
                return Block("off the ground");
            }
            return build.OccupantAt(copy.Cell) == null || alreadyBuilt.Contains(copy.Cell) ? StampState.Built : Block(TileTaken);
        }

        private StampState Block(string why)
        {
            Refusal ??= why;
            return StampState.Blocked;
        }

        // A facing is part of what a belt and a station do. On anything else it's only how it was set
        // down, and a depot laid facing east is still the depot.
        private static bool IsSame(PlaceableBuilding there, BuildingCopy copy, PlaceableBuilding prefab) =>
            there != null && there.PrefabKey == copy.PrefabKey && SameWay(there.Facing, copy, prefab);

        internal static bool IsSame(BuildingCopy there, BuildingCopy copy, PlaceableBuilding prefab) =>
            there.PrefabKey == copy.PrefabKey && SameWay(there.Facing, copy, prefab);

        private static bool SameWay(Facing facing, BuildingCopy copy, PlaceableBuilding prefab) => facing == copy.Facing
                || prefab.GetPart<PlaceableBeltSplitter>() != null
                || (prefab.GetPart<PlaceableBelt>() == null && prefab.GetPart<GolemConstructionStation>() == null);

        // A plan is made at every cell the pointer crosses, so this makes no lists.
        private static bool Covers(IReadOnlyList<RecipeIngredient> cost, Func<string, int> left)
        {
            for (int i = 0; i < cost.Count; i++)
            {
                int wanted = 0;
                for (int j = 0; j < cost.Count; j++)
                {
                    wanted += cost[j].itemType == cost[i].itemType ? cost[j].quantity : 0;
                }
                if (left(cost[i].itemType) < wanted)
                {
                    return false;
                }
            }
            return true;
        }

        // Builds down the list while the goods last, passing over a piece they don't cover.
        private void Pay(BuildModeController build, FactoryLayout layout, int golemRoom, bool passOver)
        {
            PlayerWallet wallet = build.Wallet;
            bool free = wallet == null || wallet.CostsWaived;
            var left = new Dictionary<string, int>();
            int Left(string good) => left.TryGetValue(good, out int quantity) ? quantity : left[good] = wallet.Quantity(good);

            var price = new List<RecipeIngredient>();
            var cost = new List<RecipeIngredient>();
            bool buildingShort = false;
            foreach (StampPiece piece in _pieces.Where(p => p.State != StampState.Standing))
            {
                IReadOnlyList<RecipeIngredient> pieceCost = piece.Golem != null ? piece.Golem.Chassis.cost : layout.PrefabOf(piece.Building).Cost;
                price.AddRange(pieceCost);
                ToBuild++;
                if (piece.State == StampState.Blocked)
                {
                    buildingShort |= passOver && piece.Building != null;
                    continue;
                }
                bool paid = free || Covers(pieceCost, Left);
                // Golems wait for every building, or one wakes up facing a crate that isn't there.
                bool waits = piece.Golem != null && buildingShort;
                if (!paid || waits || (piece.Golem != null && golemRoom <= 0))
                {
                    WorkshopFull |= paid && !waits;
                    buildingShort |= piece.Building != null;
                    piece.State = StampState.Short;
                    continue;
                }
                Builds++;
                cost.AddRange(pieceCost);
                if (piece.Golem != null)
                {
                    golemRoom--;
                }
                if (!free)
                {
                    foreach (RecipeIngredient c in pieceCost)
                    {
                        left[c.itemType] = Left(c.itemType) - c.quantity;
                    }
                }
            }
            Price = BuildModeController.Totals(price);
            Cost = BuildModeController.Totals(cost);
        }
    }
}
