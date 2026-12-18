using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Steam;
using GolemFactory.World;

namespace GolemFactory.Tutorial
{
    /// <summary>
    /// Round 3 of the marked-tile plan: the guide lays its tiles out around what the player
    /// actually built, not at fixed offsets from the stalls.
    ///
    /// <para>
    /// Every golem in the guide works the same way: it stands on a free tile with its source
    /// behind it and its target in front, two tiles apart in a straight line. So each chapter's
    /// layout hangs off one building the player COMMITS to -- the first depot, the coal line's
    /// boiler, the smelter's depots, the first belt, the Slag Heap -- and the golem's tile is the
    /// free tile between it and its source. Until that building exists, the default layout (the
    /// one the guide always drew) stands, so a player who follows the marks sees exactly what
    /// they always did. Pipe suggestions keep their hand-drawn default routes for the default
    /// layout and are found by a shortest-path search otherwise.
    /// </para>
    ///
    /// <para>
    /// Computed once per change to the built world (a building placed, removed or turned), and
    /// read many times a frame by Done, Target, Progress and the panel's marks.
    /// </para>
    /// </summary>
    public sealed partial class TutorialGuide
    {
        private sealed class LayoutPlan
        {
            public Vector2Int Golem1, Depot1;
            public Facing Facing1;
            public Vector2Int Presser, PresserDepot;
            public Facing PresserFacing;
            public Vector2Int Coker, Boiler2;
            public Facing CokerFacing;
            public Vector2Int Scav2, Depot3;
            public Facing Scav2Facing;
            public Vector2Int Smelter, SmeltIn, SmeltOut, Carrier, SlagHeap;
            public Facing SmelterFacing, CarrierFacing;
            public Vector2Int Extractor, Unloader, CopperDepot, Zeppelin, Mast;
            public Vector2Int[] Belts;
            public Facing CopperFacing;
            public Vector2Int[] Pipe1, Pipe2, Pipe3, Pipe4, ZeppelinPipe;
            public Vector2Int[] Post;
            public bool Golem1Steamable;
            // Chapter 8's fed smelter: a crate on the street row between a coker (Coal cart side)
            // and a Scavenger (Scrap cart side), the smelter's column running off it.
            public Vector2Int FeedCoker, FeedCrate, FeedScav, FeedScrapCart, FeedSmelter, FeedOut, FeedCarrier, FeedHeap;
            public Facing FeedRow, FeedColumn;
            public Vector2Int[] FeedPipe;
        }

        private LayoutPlan _plan;
        private bool _planDirty = true;
        private bool _planWired;
        private int _planNorthExtent = int.MinValue;
        private int _planStreet = int.MinValue;
        private long _planGolems = long.MinValue;

        /// <summary>Bumped each time the plan is recomputed, so a step can cache its marks.</summary>
        internal int PlanVersion
        {
            get
            {
                _ = Plan;
                return _planVersion;
            }
        }

        private int _planVersion;

        private LayoutPlan Plan
        {
            get
            {
                if (!_planWired && _world.Build != null)
                {
                    _planWired = true;
                    _world.Build.BuildingPlaced += _ => _planDirty = true;
                    _world.Build.BuildingRemoved += _ => _planDirty = true;
                    _world.Build.ConnectedShapesChanged += () => _planDirty = true;
                }
                // Buildable ground changes with Floor Expansion (and a load that restores fewer
                // rows) without any building event, so the floor's extent is part of the key; the
                // street's carts anchor the lines beside them, so its version is too.
                int north = _world.Bounds?.NorthExtent ?? 0;
                int street = _world.Supply?.Version ?? 0;
                // Chapter 8's fed line reads which golems stand where, and how they're programmed.
                long golems = GolemLayout.Epoch;
                if (_planDirty || _plan == null || north != _planNorthExtent || street != _planStreet || golems != _planGolems)
                {
                    _planDirty = false;
                    _planNorthExtent = north;
                    _planStreet = street;
                    _planGolems = golems;
                    _buildOrder = null;
                    _plan = ComputePlan();
                    _planVersion++;
                }
                return _plan;
            }
        }

        private static readonly Facing[] Compass = { Facing.North, Facing.East, Facing.South, Facing.West };

        private static IEnumerable<Facing> Prefer(Facing first) => new[] { first }.Concat(Compass.Where(f => f != first));

        private static Facing Opposite(Facing f) => FacingUtility.RotateClockwise(FacingUtility.RotateClockwise(f));

        private static Vector2Int D(Facing f) => FacingUtility.Delta(f);

        // Where each building stands in the order it was built. A save keeps that order, so the
        // same buildings commit the same layout after a load.
        private Dictionary<PlaceableBuilding, int> _buildOrder;

        private int BuildIndex(PlaceableBuilding building)
        {
            if (_buildOrder == null)
            {
                _buildOrder = new Dictionary<PlaceableBuilding, int>();
                int i = 0;
                foreach (PlaceableBuilding b in Built)
                {
                    _buildOrder[b] = i++;
                }
            }
            return building != null && _buildOrder.TryGetValue(building, out int index) ? index : int.MaxValue;
        }

        // The street's spots are fixed by sandbox.json for the life of the world, so this is built
        // once. A spot is never planned on, cart or not: a cart may stand there yet.
        private HashSet<Vector2Int> _stallCells;

        private bool IsStallCell(Vector2Int cell)
        {
            _stallCells ??= new HashSet<Vector2Int>(
                (_world.Supply?.Spots ?? new List<Supply.CartSpot>()).Select(s => s.Cell));
            return _stallCells.Contains(cell);
        }

        /// <summary>A tile a golem or a new building can use: on the ground, no building, no cart spot.</summary>
        private bool Open(Vector2Int cell) =>
            !_world.Grid.IsOccupied(cell) && _world.Build.IsCellBuildable(cell) && !IsStallCell(cell);

        // Tiles an earlier chapter's layout already uses, while the plan is being computed. A later
        // chapter plans around them: chapter 5's carrier once stood on chapter 6's first belt tile.
        private readonly HashSet<Vector2Int> _taken = new HashSet<Vector2Int>();

        /// <summary><see cref="Open"/>, and not already part of an earlier chapter's layout.</summary>
        private bool Usable(Vector2Int cell) => Open(cell) && !_taken.Contains(cell);

        private bool OpenOr(Vector2Int cell, System.Func<PlaceableBuilding, bool> kind)
        {
            if (Open(cell))
            {
                return true;
            }
            PlaceableBuilding there = BuildingOn(cell);
            return there != null && kind(there);
        }

        private bool IsAt(Vector2Int cell, System.Func<PlaceableBuilding, bool> kind)
        {
            PlaceableBuilding there = BuildingOn(cell);
            return there != null && kind(there);
        }

        /// <summary>
        /// The direction a golem standing beside <paramref name="source"/> faces, with the target
        /// two tiles out: the line where a <paramref name="committed"/> building stands -- the
        /// EARLIEST built, so a later building of the same kind (chapter 4's depot beside the
        /// Scrap stall) can never take over a line an earlier chapter committed -- else
        /// <paramref name="preferred"/> if that line is free, else the first free line.
        /// </summary>
        private Facing Line(Vector2Int source, Facing preferred, System.Func<PlaceableBuilding, bool> committed,
            System.Func<Facing, bool> allowed = null, System.Func<Facing, bool> secondChoice = null)
        {
            var lines = Prefer(preferred).Where(f => (allowed == null || allowed(f))
                && Usable(source + D(f)) && (Usable(source + D(f) * 2) || IsAt(source + D(f) * 2, committed))).ToList();
            Facing? earliest = null;
            int earliestIndex = int.MaxValue;
            foreach (Facing f in lines)
            {
                PlaceableBuilding there = BuildingOn(source + D(f) * 2);
                if (there != null && committed(there) && BuildIndex(there) < earliestIndex)
                {
                    earliestIndex = BuildIndex(there);
                    earliest = f;
                }
            }
            if (earliest != null)
            {
                return earliest.Value;
            }
            if (secondChoice != null)
            {
                foreach (Facing f in lines)
                {
                    if (secondChoice(f))
                    {
                        return f;
                    }
                }
            }
            if (lines.Count > 0)
            {
                return lines[0];
            }
            // Nothing free: the preferred line if it is allowed (the notes then name what is in the
            // way), never one the caller ruled out, such as the first golem's own side.
            return Prefer(preferred).Where(f => allowed == null || allowed(f)).DefaultIfEmpty(preferred).First();
        }

        private LayoutPlan ComputePlan()
        {
            var p = new LayoutPlan();
            _taken.Clear();
            long tick = _world.Clock.CurrentTick;
            Vector2Int scrap = StallCell;
            Vector2Int coal = CoalCell;
            Vector2Int copper = CopperCell;

            // Chapter 1: the first golem between the Scrap stall and its depot. A boiler the
            // player put elsewhere commits too: the line whose golem tile it steams.
            p.Facing1 = Line(scrap, Facing.North, IsDepot,
                secondChoice: f => _world.Steam.Reaches(scrap + D(f), tick));
            p.Golem1 = scrap + D(p.Facing1);
            p.Depot1 = scrap + D(p.Facing1) * 2;
            _taken.UnionWith(new[] { p.Golem1, p.Depot1, BoilerSpot });
            p.Golem1Steamable = Prefer(Facing.North).Any(f => Open(scrap + D(f)) && OpenOr(scrap + D(f) * 2, IsDepot)
                && _world.Steam.Reaches(scrap + D(f), tick));

            // Chapter 2: the Presser on the first depot's far side, carrying the line on.
            p.PresserFacing = Line(p.Depot1, p.Facing1, IsDepot, allowed: f => f != Opposite(p.Facing1));
            p.Presser = p.Depot1 + D(p.PresserFacing);
            p.PresserDepot = p.Depot1 + D(p.PresserFacing) * 2;
            _taken.UnionWith(new[] { p.Presser, p.PresserDepot });

            // Chapter 3: the coking Presser between the Coal stall and the coal line's boiler.
            // Never the FIRST boiler (the earliest built): the coal line's is a second one, and
            // chapter 3's pipes join the two.
            PlaceableBuilding firstBoiler = BoilerBuildings.OrderBy(BuildIndex).FirstOrDefault();
            p.CokerFacing = Line(coal, Facing.North, b => IsBoiler(b) && b != firstBoiler);
            p.Coker = coal + D(p.CokerFacing);
            p.Boiler2 = coal + D(p.CokerFacing) * 2;
            _taken.UnionWith(new[] { p.Coker, p.Boiler2 });

            // Chapter 4: the second Scavenger on another side of the Scrap stall (east by default),
            // so turning it is the lesson. Never the first golem's side.
            var used = new HashSet<Vector2Int> { p.Depot1, p.PresserDepot };
            p.Scav2Facing = Line(scrap, Facing.East, b => IsDepot(b) && !used.Contains(b.Cell), allowed: f => f != p.Facing1);
            p.Scav2 = scrap + D(p.Scav2Facing);
            p.Depot3 = scrap + D(p.Scav2Facing) * 2;
            used.Add(p.Depot3);
            _taken.UnionWith(new[] { p.Scav2, p.Depot3 });

            // Chapter 5: the smelter between two depots, the carrier beyond the second, the heap
            // beyond that. By default a column two east of the coal line's boiler, facing north.
            Vector2Int defaultSmelter = DefaultSmelter(p.Boiler2);
            (Vector2Int smelter, Facing facing) = SmelterLine(defaultSmelter, used);
            p.Smelter = smelter;
            p.SmelterFacing = facing;
            p.SmeltIn = smelter - D(facing);
            p.SmeltOut = smelter + D(facing);
            p.CarrierFacing = Line(p.SmeltOut, facing, b => b.GetPart<PlaceableSlagHeap>() != null,
                allowed: f => f != Opposite(facing));
            p.Carrier = p.SmeltOut + D(p.CarrierFacing);
            p.SlagHeap = p.SmeltOut + D(p.CarrierFacing) * 2;
            _taken.UnionWith(new[] { p.Smelter, p.SmeltIn, p.SmeltOut, p.Carrier, p.SlagHeap });

            // Chapter 6: the copper line runs away from the stall, along the first belt laid.
            // Committed by the first belt laid along a line that fits; else north if it fits, else
            // the first line that does, else north regardless (the notes then name what's in the way).
            p.CopperFacing = Compass.Where(f => CopperLineFits(copper, f))
                .OrderBy(f => _world.Belts.TryGetBelt(copper + D(f) * 2, out PlacedBelt belt) && belt.Facing == f ? 0 : 1)
                .ThenBy(f => f == Facing.North ? 0 : 1)
                .DefaultIfEmpty(Facing.North).First();
            Vector2Int run = D(p.CopperFacing);
            p.Extractor = copper + run;
            p.Belts = new[] { copper + run * 2, copper + run * 3, copper + run * 4 };
            p.Unloader = copper + run * 5;
            p.CopperDepot = copper + run * 6;

            // Chapter 9: the Zeppelin past the labelled depot, the depot behind it.
            p.Zeppelin = p.CopperDepot + run;
            p.Mast = p.Zeppelin + new Vector2Int(4, 3);

            // Pipe routes last, kept off every tile the layout uses.
            var reserved = new HashSet<Vector2Int>
            {
                p.Golem1, p.Depot1, p.Presser, p.PresserDepot, p.Coker, p.Boiler2, p.Scav2, p.Depot3,
                p.Smelter, p.SmeltIn, p.SmeltOut, p.Carrier, p.SlagHeap, p.Extractor, p.Unloader,
                p.CopperDepot, p.Zeppelin, p.Mast, BoilerSpot,
            };
            reserved.UnionWith(p.Belts);

            bool defaultCh1 = p.Facing1 == Facing.North && p.PresserFacing == Facing.North;
            p.Pipe1 = HandRoute(defaultCh1, new[] { scrap + new Vector2Int(1, 2), scrap + new Vector2Int(1, 3) }, p.Presser)
                ?? RouteTo(AllNetworks(), new[] { p.Presser }, reserved);

            p.Pipe2 = HandRoute(p.CokerFacing == Facing.North && p.Facing1 == Facing.North, DefaultPipe2(p), p.Coker)
                ?? CokerRoute(p, reserved);

            bool defaultCh5 = p.CokerFacing == Facing.North && p.SmelterFacing == Facing.North
                && p.Smelter == defaultSmelter && p.CarrierFacing == Facing.North;
            p.Pipe3 = HandRoute(defaultCh5, new[]
                {
                    p.Smelter + new Vector2Int(-1, 0), p.Smelter + new Vector2Int(-1, 1), p.Smelter + new Vector2Int(-1, 2),
                }, p.Smelter, p.Carrier)
                ?? RouteTo(AllNetworks(), new[] { p.Smelter, p.Carrier }, reserved);

            bool defaultCh6 = defaultCh5 && p.CopperFacing == Facing.North;
            p.Pipe4 = HandRoute(defaultCh6, DefaultPipe4(p), p.Extractor, p.Unloader)
                ?? RouteTo(AllNetworks(), new[] { p.Extractor, p.Unloader }, reserved);

            p.ZeppelinPipe = HandRoute(defaultCh6, new[] { p.Zeppelin + new Vector2Int(-1, 0) }, p.Zeppelin)
                ?? RouteTo(AllNetworks(), new[] { p.Zeppelin }, reserved);

            // Chapter 8's fed smelter, after every earlier route, so planning it never moves one.
            PlanFeed(p);
            reserved.UnionWith(new[] { p.FeedCoker, p.FeedCrate, p.FeedScav, p.FeedScrapCart, p.FeedSmelter, p.FeedOut, p.FeedCarrier, p.FeedHeap });
            p.FeedPipe = RouteTo(AllNetworks(), new[] { p.FeedCoker, p.FeedScav, p.FeedSmelter, p.FeedCarrier }, reserved);

            // Chapter 8's Post crates, last: unmarked, so only the kit reads them. Off every
            // tile above and every pipe, and not beside any of them, so they never close a line.
            reserved.UnionWith(p.Pipe1.Concat(p.Pipe2).Concat(p.Pipe3).Concat(p.Pipe4).Concat(p.ZeppelinPipe).Concat(p.FeedPipe));
            // The starter bench and station are not grid occupants, so they are named here.
            reserved.UnionWith(_world.AuthoredBuildings.Select(b => b.Cell));
            p.Post = PostPair(reserved);
            return p;
        }

        /// <summary>
        /// Two side-by-side usable tiles, neither on nor beside a <paramref name="reserved"/> one:
        /// the first pair found scanning the floor west to east, from the north wall down.
        /// </summary>
        private Vector2Int[] PostPair(HashSet<Vector2Int> reserved)
        {
            bool Clear(Vector2Int c) => Usable(c) && !reserved.Contains(c) && !Neighbours(c).Any(reserved.Contains);
            int half = _world.Bounds?.HalfExtent ?? 0;
            int north = _world.Bounds?.NorthExtent ?? 0;
            for (int y = north; y >= -half; y--)
            {
                for (int x = -half; x < half; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (Clear(c) && Clear(c + Vector2Int.right))
                    {
                        return new[] { c, c + Vector2Int.right };
                    }
                }
            }
            return new Vector2Int[0];
        }

        /// <summary>
        /// Whether the copper line fits running <paramref name="f"/> from the stall: the extractor's,
        /// unloader's, depot's and Zeppelin's tiles free (or already holding their building), and the
        /// three belt tiles free or belts. Without it a belt laid toward the next stall marked the
        /// rest of the line on top of that stall.
        /// </summary>
        private bool CopperLineFits(Vector2Int copper, Facing f)
        {
            Vector2Int run = D(f);
            for (int i = 2; i <= 4; i++)
            {
                Vector2Int cell = copper + run * i;
                if (!Usable(cell) && !IsAt(cell, b => b.GetPart<PlaceableBelt>() != null))
                {
                    return false;
                }
            }
            return Usable(copper + run) && Usable(copper + run * 5)
                && (Usable(copper + run * 6) || IsAt(copper + run * 6, IsDepot)) && Usable(copper + run * 7);
        }

        // --- Chapter 8's fed smelter -------------------------------------------------------------
        //
        // From playtest (2026-11-22): chapter 5's smelter stops whenever the crate the player fills
        // runs dry. Golems can fill it, but only from two apart: a crate on the street row, two
        // along from a Coal cart and two from a Scrap cart's spot, has a coker on one side and a
        // Scavenger on the other. Spots are four apart, so that crate is the tile halfway between.
        // The smelter's column runs off the crate, away from the row. By default that is chapter
        // 4's depot, which its Scavenger already fills from the first Scrap cart:
        //
        //     Scrap cart  Scavenger  crate  coker  Coal cart
        //                            smelter
        //                            depot
        //                            carrier
        //                            Slag Heap

        private void PlanFeed(LayoutPlan p)
        {
            var column5 = new HashSet<Vector2Int> { p.Smelter, p.SmeltIn, p.SmeltOut, p.Carrier, p.SlagHeap };
            var later = new HashSet<Vector2Int>(p.Belts) { p.Extractor, p.Unloader, p.CopperDepot, p.Zeppelin, p.Mast };
            List<GolemEntity> golems = LiveGolems.Where(g => !g.IsHeld).ToList();
            // Chapter 5's column may stand on the line (its depots taken up, it plans onto this
            // pair), so its tiles don't count against it; every other chapter's do.
            bool Free(Vector2Int c) => Open(c) && !later.Contains(c) && (!_taken.Contains(c) || column5.Contains(c))
                && !golems.Any(g => g.Cell == c);
            bool Golem(Vector2Int c, System.Func<GolemEntity, bool> kind) =>
                !_world.Grid.IsOccupied(c) && golems.Any(g => g.Cell == c && kind(g));

            List<Vector2Int> coals = (_world.Supply?.Spots ?? new List<Supply.CartSpot>())
                .Where(s => s.Cart?.ItemType == ItemType.Coal).Select(s => s.Cell).ToList();
            if (coals.Count == 0)
            {
                coals.Add(CoalCell);
            }

            (int blocked, int committed, int order)? best = null;
            for (int i = 0; i < coals.Count; i++)
            {
                foreach (Facing row in new[] { Facing.West, Facing.East })
                {
                    foreach (Facing col in new[] { Facing.North, Facing.South })
                    {
                        Vector2Int coal = coals[i];
                        Vector2Int k = coal + D(row), x = coal + D(row) * 2, f = coal + D(row) * 3, s = coal + D(row) * 4;
                        Vector2Int smelter = x + D(col), output = x + D(col) * 2, carrier = x + D(col) * 3, heap = x + D(col) * 4;
                        int blocked = 0, committed = 0;
                        void Check(bool free, bool holds)
                        {
                            if (holds)
                            {
                                committed++;
                            }
                            else if (!free)
                            {
                                blocked++;
                            }
                        }
                        Check(Free(k), Golem(k, g => IsCoker(g) && g.TargetCell == x));
                        Check(Free(x), IsAt(x, IsDepot));
                        Check(Free(f), Golem(f, g => IsProgrammed(g) && g.TargetCell == x));
                        Supply.CartSpot spot = _world.Supply?.SpotAt(s);
                        Check(spot != null && spot.IsEmpty, spot?.Cart?.ItemType == ItemType.Scrap);
                        Check(Free(smelter), Golem(smelter, g => IsSmelter(g) && g.SourceCell == x));
                        Check(Free(output), IsAt(output, IsDepot));
                        Check(Free(carrier), Golem(carrier, g => IsCarrier(g) && g.SourceCell == output));
                        Check(Free(heap), IsAt(heap, b => b.GetPart<PlaceableSlagHeap>() != null));
                        // Fewest blocked, then most already standing, then north, then west.
                        int order = i * 4 + (col == Facing.North ? 0 : 2) + (row == Facing.West ? 0 : 1);
                        if (best == null || blocked < best.Value.blocked
                            || (blocked == best.Value.blocked && (committed > best.Value.committed
                                || (committed == best.Value.committed && order < best.Value.order))))
                        {
                            best = (blocked, committed, order);
                            p.FeedRow = row;
                            p.FeedColumn = col;
                            p.FeedCoker = k;
                            p.FeedCrate = x;
                            p.FeedScav = f;
                            p.FeedScrapCart = s;
                            p.FeedSmelter = smelter;
                            p.FeedOut = output;
                            p.FeedCarrier = carrier;
                            p.FeedHeap = heap;
                        }
                    }
                }
            }
        }

        // --- Chapter 5's pair of depots ---------------------------------------------------------

        /// <summary>
        /// Where the smelter goes before any pair commits it: two east of the coal line's boiler,
        /// facing north, as the guide always drew it -- or, with the coal line built another way,
        /// two out on whichever side of the boiler has room for the whole column, so the marks never
        /// land on a stall.
        /// </summary>
        private Vector2Int DefaultSmelter(Vector2Int boiler2)
        {
            foreach (Vector2Int offset in new[] { new Vector2Int(2, 0), new Vector2Int(-2, 0), new Vector2Int(0, 2), new Vector2Int(0, -2) })
            {
                Vector2Int smelter = boiler2 + offset;
                Vector2Int up = D(Facing.North);
                // Free, or already holding the column's own building (the player is following it).
                bool depot(Vector2Int c) => Usable(c) || IsAt(c, IsDepot);
                bool heap(Vector2Int c) => Usable(c) || IsAt(c, b => b.GetPart<PlaceableSlagHeap>() != null);
                if (Usable(smelter) && depot(smelter - up) && depot(smelter + up) && Usable(smelter + up * 2) && heap(smelter + up * 3))
                {
                    return smelter;
                }
            }
            return boiler2 + new Vector2Int(2, 0);
        }

        private (Vector2Int smelter, Facing facing) SmelterLine(Vector2Int defaultSmelter, HashSet<Vector2Int> used)
        {
            // Two new depots two apart in a straight line, the tile between them free: that is a
            // smelter's place, whichever way round. The default column wins a tie.
            var depots = Built.Where(b => IsDepot(b) && !used.Contains(b.Cell)).Select(b => b.Cell).ToList();
            var depotSet = new HashSet<Vector2Int>(depots);
            (Vector2Int, Facing)? best = null;
            int bestScore = int.MaxValue;
            foreach (Vector2Int a in depots)
            {
                foreach (Facing f in Compass)
                {
                    Vector2Int middle = a + D(f);
                    if (!depotSet.Contains(a + D(f) * 2) || !Usable(middle))
                    {
                        continue;
                    }
                    // Which end is the smelter's input: the one that leaves the carrier room.
                    // The pair finished FIRST wins (by its later depot's build order), so a depot
                    // pair built in a later chapter never moves a finished smelter. Then which way
                    // round: the end that leaves the carrier room, north first.
                    Vector2Int beyond = a + D(f) * 3;
                    int completed = System.Math.Max(BuildIndex(BuildingOn(a)), BuildIndex(BuildingOn(a + D(f) * 2)));
                    int score = completed * 16 + (Usable(beyond) ? 0 : 4) + (f == Facing.North ? 0 : 1);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = (middle, f);
                    }
                }
            }
            return best ?? (defaultSmelter, Facing.North);
        }

        // --- Pipe routes ----------------------------------------------------------------------

        /// <summary>
        /// The hand-drawn default route, while the layout is the default, the route is clear, and
        /// laying it would actually steam <paramref name="golemTiles"/> from a boiler. (A first
        /// boiler built elsewhere, or a chapter 5 steamed another way, leaves the hand route
        /// joined to nothing; the shortest-path route is used instead.)
        /// </summary>
        private Vector2Int[] HandRoute(bool layoutIsDefault, Vector2Int[] route, params Vector2Int[] golemTiles)
        {
            if (!layoutIsDefault || !route.All(c => Open(c) || _world.Steam.HasPipe(c)))
            {
                return null;
            }
            // Grow the steam network through the route's cells; every golem tile must end up
            // beside it.
            HashSet<Vector2Int> network = AllNetworks();
            var routeCells = new HashSet<Vector2Int>(route);
            var frontier = new Queue<Vector2Int>(network);
            var reached = new HashSet<Vector2Int>(network);
            while (frontier.Count > 0)
            {
                Vector2Int cell = frontier.Dequeue();
                foreach (Vector2Int n in Neighbours(cell))
                {
                    if (routeCells.Contains(n) && reached.Add(n))
                    {
                        frontier.Enqueue(n);
                    }
                }
            }
            return golemTiles.All(g => Neighbours(g).Any(reached.Contains)) ? route : null;
        }

        private Vector2Int[] DefaultPipe2(LayoutPlan p)
        {
            var spots = new List<Vector2Int>();
            for (int x = BoilerSpot.x + 1; x < p.Coker.x; x++)
            {
                spots.Add(new Vector2Int(x, BoilerSpot.y));
            }
            spots.Add(new Vector2Int(p.Coker.x - 1, p.Boiler2.y));
            return spots.ToArray();
        }

        private Vector2Int[] DefaultPipe4(LayoutPlan p)
        {
            var spots = new List<Vector2Int>();
            int west = CopperCell.x - 1;
            for (int y = p.Extractor.y; y <= p.Unloader.y + 1; y++)
            {
                spots.Add(new Vector2Int(west, y));
            }
            Vector2Int top = p.Smelter + new Vector2Int(-1, 2);
            int row = p.Unloader.y + 1;
            for (int x = west - 1; x >= top.x; x--)
            {
                spots.Add(new Vector2Int(x, row));
            }
            for (int y = row - 1; y > top.y; y--)
            {
                spots.Add(new Vector2Int(top.x, y));
            }
            return spots.ToArray();
        }

        /// <summary>Every boiler cell and every pipe cell joined to a boiler: where steam starts.</summary>
        private HashSet<Vector2Int> AllNetworks() => NetworksOf(_world.Steam.BoilersInOrder.Select(b => b.Cell));

        private HashSet<Vector2Int> NetworksOf(IEnumerable<Vector2Int> boilers)
        {
            var pipes = new HashSet<Vector2Int>(_world.Steam.PipeCells);
            var cells = new HashSet<Vector2Int>();
            var connected = new HashSet<Vector2Int>();
            foreach (Vector2Int boiler in boilers)
            {
                cells.Add(boiler);
                SteamPipeRules.CollectConnectedPipes(boiler, pipes, connected, _world.Steam.Crossings);
                // Not the pipes under belts: no route can start from the side of one.
                cells.UnionWith(connected.Where(c => !_world.Steam.Crossings.ContainsKey(c)));
            }
            return cells;
        }

        /// <summary>
        /// The pipes to lay so steam reaches every one of <paramref name="golemTiles"/>, in order,
        /// from <paramref name="network"/>: the shortest run of open tiles to a tile beside each.
        /// Empty when steam already reaches them all; never through a tile the layout uses.
        /// </summary>
        private Vector2Int[] RouteTo(HashSet<Vector2Int> network, IEnumerable<Vector2Int> golemTiles, HashSet<Vector2Int> reserved)
        {
            var route = new List<Vector2Int>();
            var grown = new HashSet<Vector2Int>(network);
            foreach (Vector2Int golem in golemTiles)
            {
                if (Neighbours(golem).Any(grown.Contains))
                {
                    continue; // a boiler or a joined pipe is already beside it
                }
                List<Vector2Int> leg = Shortest(grown, cell => Neighbours(golem).Contains(cell), reserved);
                if (leg == null)
                {
                    continue; // nothing reachable: the marks stay off, and the step's note says why
                }
                route.AddRange(leg);
                grown.UnionWith(leg);
            }
            return route.ToArray();
        }

        /// <summary>Chapter 3's route: from the FIRST boiler's run to the coker's side, then on to touch the new boiler.</summary>
        private Vector2Int[] CokerRoute(LayoutPlan p, HashSet<Vector2Int> reserved)
        {
            Vector2Int? first = BoilerBuildings.Where(b => b.Cell != p.Boiler2)
                .OrderBy(BuildIndex).Select(b => (Vector2Int?)b.Cell).FirstOrDefault();
            if (first == null)
            {
                return new Vector2Int[0];
            }
            HashSet<Vector2Int> network = NetworksOf(new[] { first.Value });
            var route = new List<Vector2Int>(RouteTo(network, new[] { p.Coker }, reserved));
            network.UnionWith(route);
            if (!Neighbours(p.Boiler2).Any(c => network.Contains(c) && c != first.Value))
            {
                List<Vector2Int> join = Shortest(network, cell => Neighbours(p.Boiler2).Contains(cell), reserved);
                if (join != null)
                {
                    route.AddRange(join);
                }
            }
            return route.ToArray();
        }

        private static IEnumerable<Vector2Int> Neighbours(Vector2Int cell) => SteamPipeRules.OrthogonalOffsets.Select(o => cell + o);

        /// <summary>Breadth-first over open, unreserved tiles from beside <paramref name="from"/> to the first goal tile.</summary>
        private List<Vector2Int> Shortest(HashSet<Vector2Int> from, System.Func<Vector2Int, bool> goal, HashSet<Vector2Int> reserved)
        {
            var parent = new Dictionary<Vector2Int, Vector2Int?>();
            var frontier = new Queue<Vector2Int>();
            foreach (Vector2Int seed in from.OrderBy(c => c.x).ThenBy(c => c.y))
            {
                foreach (Vector2Int n in Neighbours(seed))
                {
                    if (!parent.ContainsKey(n) && !from.Contains(n) && Open(n) && !reserved.Contains(n))
                    {
                        parent[n] = null;
                        frontier.Enqueue(n);
                    }
                }
            }
            while (frontier.Count > 0 && parent.Count < 6000)
            {
                Vector2Int cell = frontier.Dequeue();
                if (goal(cell))
                {
                    var path = new List<Vector2Int>();
                    for (Vector2Int? at = cell; at != null; at = parent[at.Value])
                    {
                        path.Add(at.Value);
                    }
                    path.Reverse();
                    return path;
                }
                foreach (Vector2Int n in Neighbours(cell))
                {
                    if (!parent.ContainsKey(n) && !from.Contains(n) && Open(n) && !reserved.Contains(n))
                    {
                        parent[n] = cell;
                        frontier.Enqueue(n);
                    }
                }
            }
            return null;
        }
    }
}
