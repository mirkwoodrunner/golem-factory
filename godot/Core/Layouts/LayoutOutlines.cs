using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Compat;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.Player;
using GolemFactory.PunchCards;
using GolemFactory.Save;
using GolemFactory.UI;
using GolemFactory.World;

namespace GolemFactory.Layouts
{
    /// <summary>A building or a golem still to build, drawn on the floor where it will stand.</summary>
    public sealed class Outline
    {
        internal Outline(StampPiece piece, object site)
        {
            Building = piece.Building;
            Golem = piece.Golem;
            Site = site;
        }

        internal Outline(BuildingCopy building, GolemCopy golem, object site)
        {
            Building = building;
            Golem = golem;
            Site = site;
        }

        /// <summary>What to build, its cell in the world; one of the two is null.</summary>
        public BuildingCopy Building { get; }
        public GolemCopy Golem { get; }

        public Vector2Int Cell => Building?.Cell ?? Golem.Cell;

        /// <summary>The same for every outline one stamp left: what one press of E builds.</summary>
        internal object Site { get; }
    }

    /// <summary>
    /// What the player stamped and couldn't pay for yet (docs/layouts-design.md §3): outlines on the
    /// floor, built when they come back with the goods.
    ///
    /// <para>
    /// An outline is only a drawing. It isn't in the grid, so it blocks nobody, carries nothing and
    /// costs nothing; whatever is really built on its tile replaces it. It never builds itself:
    /// <see cref="BuildModeController.BuildOutlines"/> does, on E, through the doors a stamp uses.
    /// </para>
    /// </summary>
    public sealed class LayoutOutlines
    {
        // A prompt beside an outline stays up while goods arrive and golems move.
        private const float PlanSeconds = 0.25f;

        private const int GoodsNamed = 4;

        private readonly BuildModeController _build;
        private readonly List<Outline> _all = new List<Outline>();
        private FactoryLayout _picture;
        private LayoutStamp _plan;
        private object _planned; // the site _plan is for
        private float _untilSettle;

        internal LayoutOutlines(BuildModeController build) => _build = build;

        public IReadOnlyList<Outline> All => _all;

        /// <summary>Goes up when an outline comes or goes, or what stands beside one does: time to draw them again.</summary>
        public int Version { get; private set; }

        private void Changed()
        {
            Version++;
            _picture = null;
            _planned = null;
        }

        /// <summary>What stands changed; a belt's outline beside it may turn.</summary>
        internal void StandingChanged()
        {
            if (_all.Count > 0)
            {
                Changed();
            }
        }

        // --- Coming and going -----------------------------------------------------------------------

        /// <summary>Whether <paramref name="stamp"/> would leave the outlines other than as they are.</summary>
        internal bool WouldChange(LayoutStamp stamp)
        {
            ILookup<Vector2Int, Outline> at = _all.ToLookup(o => o.Cell);
            return stamp.Pieces.Any(p => p.State == StampState.Short && !at[p.Cell].Any(o => Same(o, p)))
                || InTheWayOf(stamp, at).Any(o => !stamp.Pieces.Any(p => p.State == StampState.Short && p.Cell == o.Cell && Same(o, p)));
        }

        /// <summary>The outlines on the tiles <paramref name="stamp"/> builds on make way, before it does.</summary>
        internal void MakeWay(LayoutStamp stamp) => Swap(InTheWayOf(stamp, _all.ToLookup(o => o.Cell)).ToList(), new List<Outline>());

        /// <summary>What <paramref name="stamp"/> couldn't build stays as outlines, one site.</summary>
        internal void Leave(LayoutStamp stamp)
        {
            var site = new object();
            Swap(new List<Outline>(), stamp.Pieces.Where(p => p.State == StampState.Short).Select(p => new Outline(p, site)).ToList());
        }

        /// <summary><paramref name="building"/> stands now: what was outlined on its tile goes, but for the other half of a crossing.</summary>
        internal void Built(PlaceableBuilding building)
        {
            if (_all.Count == 0)
            {
                return;
            }
            Swap(_all.Where(o => o.Cell == building.Cell && !CanShare(o, building)).ToList(), new List<Outline>());
            Changed();
        }

        /// <summary>The wrecking bar on <paramref name="cell"/>: its outlines go for nothing. Returns how many there were.</summary>
        internal int Clear(Vector2Int cell)
        {
            List<Outline> there = _all.Where(o => o.Cell == cell).ToList();
            Swap(there, new List<Outline>());
            return there.Count;
        }

        /// <summary>A load: the outlines belong to the world it replaces.</summary>
        internal void ClearAll()
        {
            _all.Clear();
            Changed();
        }

        internal void Remove(IReadOnlyCollection<Outline> outlines) => Swap(outlines.Where(_all.Contains).ToList(), new List<Outline>());

        // Noted for undo, which puts the same ones back.
        private void Swap(List<Outline> gone, List<Outline> drawn)
        {
            if (gone.Count == 0 && drawn.Count == 0)
            {
                return;
            }
            var going = new HashSet<Outline>(gone);
            _all.RemoveAll(going.Contains);
            _all.AddRange(drawn);
            _build.History.Outlined(drawn, gone);
            Changed();
        }

        /// <summary>Undo: draws again what can be of <paramref name="outlines"/>. Returns how many.</summary>
        internal int PutBack(IEnumerable<Outline> outlines)
        {
            int back = 0;
            foreach (Outline outline in outlines.Where(CanReturn))
            {
                Swap(new List<Outline>(), new List<Outline> { outline });
                back++;
            }
            return back;
        }

        internal bool IsDrawn(Outline outline) => _all.Contains(outline);

        /// <summary>Whether an outline that went can be drawn again: nothing has come to its tile since.</summary>
        internal bool CanReturn(Outline outline)
        {
            if (_all.Any(o => o.Cell == outline.Cell && (o == outline || !CanShare(o, PrefabOf(outline)))) || _build.TryFindGolemAt(outline.Cell, out _))
            {
                return false;
            }
            return !(_build.OccupantAt(outline.Cell) is object there)
                || (_build.PipeUnder(outline.Cell) == null && CanShare(outline, there as PlaceableBuilding));
        }

        private PlaceableBuilding PrefabOf(Outline outline) => outline.Building == null ? null : _build.FindPrefab(outline.Building.PrefabKey);

        // The belt and the pipe of a crossing are outlined on one tile, as they stand on one.
        private bool CanShare(Outline outline, PlaceableBuilding with) => PipeCrossingRules.CanShareTile(PrefabOf(outline), with);

        private IEnumerable<Outline> InTheWayOf(LayoutStamp stamp, ILookup<Vector2Int, Outline> at) =>
            stamp.Pieces.Where(p => p.State != StampState.Standing)
                .SelectMany(p => at[p.Cell].Where(o => p.Building == null || !CanShare(o, _build.FindPrefab(p.Building.PrefabKey))))
                .Distinct();

        private bool Same(Outline outline, StampPiece piece) => piece.Building != null
            ? outline.Building != null && LayoutStamp.IsSame(outline.Building, piece.Building, _build.FindPrefab(piece.Building.PrefabKey))
                && outline.Building.Labels.SequenceEqual(piece.Building.Labels)
            : outline.Golem != null && outline.Golem.Facing == piece.Golem.Facing && outline.Golem.SameProgram(piece.Golem);

        // --- Building them ---------------------------------------------------------------------------

        /// <summary>
        /// What E beside <paramref name="outline"/> would build: its whole site, as far as the goods
        /// go. A tile something has come to since is passed over rather than stopping the rest.
        /// </summary>
        public LayoutStamp PlanFor(Outline outline, bool fresh = false)
        {
            if (fresh || _planned != outline.Site)
            {
                _planned = outline.Site;
                List<Outline> site = _all.Where(o => o.Site == outline.Site).ToList();
                _plan = LayoutStamp.Plan(_build, FactoryLayout.InPlace(site.Where(o => o.Building != null).Select(o => o.Building),
                    site.Where(o => o.Golem != null).Select(o => o.Golem), _build.FindPrefab), Vector2Int.zero, _build.Golems(), _build.GolemRoom, passOver: true);
            }
            return _plan;
        }

        /// <summary>The outlines of one site that <paramref name="plan"/> has built, or found standing.</summary>
        internal List<Outline> DoneBy(LayoutStamp plan, object site)
        {
            var done = new HashSet<object>(plan.Pieces.Where(p => p.State == StampState.Built || p.State == StampState.Standing)
                .Select(p => (object)p.Drawn ?? p.DrawnGolem));
            return _all.Where(o => o.Site == site && done.Contains((object)o.Building ?? o.Golem)).ToList();
        }

        /// <summary>
        /// What the prompt says of the rest: "needs 135 Scrap, 16 Iron Plate, 4 Gear". The goods still
        /// short come first, since a large layout has more of them than a line holds. With nothing to
        /// pay, what's left; with nothing that can be built for another reason, that reason.
        /// </summary>
        public string Needs(LayoutStamp plan)
        {
            if (plan.Builds == 0 && plan.WorkshopFull)
            {
                return LayoutStamp.NoMoreGolems;
            }
            PlayerWallet wallet = _build.Wallet;
            bool free = wallet == null || wallet.CostsWaived;
            if (plan.Builds == 0 && plan.Refusal != null && (free || wallet.CanAfford(plan.Price)))
            {
                return plan.Refusal;
            }
            if (free || plan.Price.Count == 0)
            {
                return FactoryLayout.Describe(plan.Pieces.Count(p => p.Golem != null && p.State != StampState.Standing),
                    plan.Pieces.Count(p => p.Building != null && p.State != StampState.Standing));
            }
            List<RecipeIngredient> price = plan.Price.OrderBy(c => wallet.Quantity(c.itemType) >= c.quantity).ToList();
            string goods = string.Join(", ", price.Take(GoodsNamed).Select(c => c.quantity + " " + ItemTiers.DisplayName(c.itemType)));
            int more = price.Count - GoodsNamed;
            return "needs " + goods + (more <= 0 ? "" : $" and {more} more {(more == 1 ? "good" : "goods")}");
        }

        /// <summary>The host's frame: the prompt's plan is made again, and a golem the player set down as outlined takes its outline's place.</summary>
        internal void Advance(float seconds)
        {
            _untilSettle -= seconds;
            if (_untilSettle > 0f || _all.Count == 0)
            {
                return;
            }
            _untilSettle = PlanSeconds;
            _planned = null;
            if (_all.All(o => o.Golem == null))
            {
                return;
            }
            var standing = new Dictionary<Vector2Int, GolemEntity>();
            foreach (GolemEntity golem in _build.Golems().Where(g => g != null && !g.IsRemoved && !g.IsHeld))
            {
                standing[golem.Cell] = golem;
            }
            if (_all.RemoveAll(o => o.Golem != null && standing.TryGetValue(o.Cell, out GolemEntity there)
                && there.Facing == o.Golem.Facing && o.Golem.SameProgram(there)) > 0)
            {
                Changed();
            }
        }

        // --- The picture -------------------------------------------------------------------------------

        /// <summary>
        /// Every outline, and the belts, pipes and boilers that stand beside them: what an outlined
        /// belt's or pipe's shape is worked out from.
        /// </summary>
        public FactoryLayout Picture
        {
            get
            {
                if (_picture == null)
                {
                    List<BuildingCopy> buildings = _all.Where(o => o.Building != null).Select(o => o.Building).ToList();
                    var seen = new HashSet<PlaceableBuilding>();
                    foreach (Vector2Int cell in buildings.Select(b => b.Cell).ToList())
                    {
                        foreach (Vector2Int near in new[] { cell, cell + Vector2Int.up, cell + Vector2Int.right, cell - Vector2Int.up, cell - Vector2Int.right })
                        {
                            foreach (PlaceableBuilding there in new[] { _build.OccupantAt(near) as PlaceableBuilding, _build.PipeUnder(near) })
                            {
                                if (there != null && seen.Add(there) && BuildingCopy.Of(there) is BuildingCopy copy && _build.FindPrefab(copy.PrefabKey) != null)
                                {
                                    buildings.Add(copy);
                                }
                            }
                        }
                    }
                    _picture = FactoryLayout.InPlace(buildings, _all.Where(o => o.Golem != null).Select(o => o.Golem), _build.FindPrefab);
                }
                return _picture;
            }
        }

        // --- The save ------------------------------------------------------------------------------------

        /// <summary>One entry for each site, or null with none.</summary>
        internal List<LayoutEntry> Capture() => _all.Count == 0 ? null : _all.GroupBy(o => o.Site)
            .Select(site => LayoutEntries.Of(site.Where(o => o.Building != null).Select(o => o.Building), site.Where(o => o.Golem != null).Select(o => o.Golem)))
            .ToList();

        /// <summary>The outlines a save holds; none from a save before them. What this build can't name any more is left out.</summary>
        internal void Restore(List<LayoutEntry> entries, DefinitionCatalog catalog)
        {
            ClearAll();
            foreach (LayoutEntry entry in entries ?? new List<LayoutEntry>())
            {
                var site = new object();
                LayoutEntries.Read(entry, catalog, _build.FindPrefab, out List<BuildingCopy> buildings, out List<GolemCopy> golems);
                _all.AddRange(buildings.Select(b => new Outline(b, null, site)));
                _all.AddRange(golems.Select(g => new Outline(null, g, site)));
            }
            Changed();
        }
    }
}
