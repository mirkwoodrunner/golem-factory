using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Compat;
using GolemFactory.Contracts;

namespace GolemFactory.Civic
{
    /// <summary>One thing a plot can wear. Its name is what a save keeps.</summary>
    public sealed class DressingPiece
    {
        public string name;

        /// <summary>As the player reads it: "Gas lamp".</summary>
        public string pieceName;

        public string sprite;

        /// <summary>A lamp's picture by day, with its flame out (docs/day-night-design.md §7). Null for the rest.</summary>
        public string unlitSprite;
    }

    /// <summary>One plot: where it is, and what the player calls it. Its name is what a save keeps.</summary>
    public sealed class DressingPlot
    {
        public string name;

        /// <summary>As the player reads it: "Far west lamp".</summary>
        public string plotName;

        /// <summary>The heading it is listed under: "The square".</summary>
        public string place;

        /// <summary>Its turn in its place's list, 1 first.</summary>
        public int order;

        /// <summary>Its cell, or the middle one of a bigger plot's.</summary>
        public int x;
        public int y;
    }

    /// <summary>
    /// A kind of plot (docs/city-dressing-design.md §1), authored in <c>data/city_dressing.json</c>:
    /// its price, which every piece shares, the pieces to choose from, and where its plots are.
    /// </summary>
    public sealed class DressingKind
    {
        public string name;
        public int order;

        /// <summary>What a plot costs, whichever piece goes on it. Changing the piece is free.</summary>
        public int vouchers = 1;

        /// <summary>The footprint's side, in cells: 1, or 3 for the centrepiece.</summary>
        public int size = 1;

        /// <summary>Whether its pieces are lamps: drawn with a pool of light.</summary>
        public bool givesLight;

        public List<DressingPiece> pieces = new List<DressingPiece>();
        public List<DressingPlot> plots = new List<DressingPlot>();
    }

    /// <summary>A plot in this world, and what stands on it.</summary>
    public sealed class DressingSite
    {
        internal DressingSite(DressingKind kind, DressingPlot plot)
        {
            Kind = kind;
            Plot = plot;
            int reach = (Math.Max(1, kind.size) - 1) / 2;
            var cells = new List<Vector2Int>();
            for (int y = plot.y - reach; y <= plot.y + reach; y++)
            {
                for (int x = plot.x - reach; x <= plot.x + reach; x++)
                {
                    cells.Add(new Vector2Int(x, y));
                }
            }
            Cells = cells.ToArray();
        }

        public DressingKind Kind { get; }
        public DressingPlot Plot { get; }
        public Vector2Int Cell => new Vector2Int(Plot.x, Plot.y);
        public IReadOnlyList<Vector2Int> Cells { get; }

        /// <summary>What stands on it, or null: an empty plot, still to buy.</summary>
        public DressingPiece Piece { get; internal set; }
    }

    /// <summary>
    /// Dressing the city (docs/city-dressing-design.md): after the Clock Tower, vouchers buy plots
    /// in the square and along the street, and the player picks what stands on each.
    ///
    /// <para>
    /// Looks only, and never in the factory's way (§0.1, §0.2): a plot is not in the grid, not an
    /// endpoint and not a target, so anything can be built on it, and <see cref="IsCovered"/> says
    /// when its piece steps aside for what was. Nothing is refunded, and changing a piece is free.
    /// </para>
    /// </summary>
    public sealed class CityDressing
    {
        private readonly CityVouchers _vouchers;
        private readonly Func<bool> _offered;
        private readonly Func<Vector2Int, bool> _occupied;
        private readonly List<DressingSite> _sites;

        /// <param name="free">Creative: every plot costs nothing.</param>
        public CityDressing(
            IEnumerable<DressingKind> kinds, CityVouchers vouchers, Func<bool> offered, Func<Vector2Int, bool> occupied, bool free = false)
        {
            _vouchers = vouchers;
            _offered = offered ?? (() => false);
            _occupied = occupied ?? (_ => false);
            IsFree = free;
            // Grouped by place, each place where its first kind comes, then in the place's own order.
            _sites = (kinds ?? Enumerable.Empty<DressingKind>())
                .OrderBy(k => k.order)
                .SelectMany(k => k.plots.Select(p => new DressingSite(k, p)))
                .GroupBy(s => s.Plot.place)
                .SelectMany(place => place.OrderBy(s => s.Plot.order))
                .ToList();
        }

        /// <summary>Every plot, in the order the panel lists them: the square's, then the street's.</summary>
        public IReadOnlyList<DressingSite> Sites => _sites;

        /// <summary>Whether the office sells plots yet: once the Clock Tower stands, or in Creative.</summary>
        public bool IsOffered => _sites.Count > 0 && _offered();

        public bool IsFree { get; }

        public int Vouchers => _vouchers?.Count ?? 0;

        public int DressedCount => _sites.Count(s => s.Piece != null);

        /// <summary>Bumped whenever a piece goes up, changes or is loaded.</summary>
        public int Version { get; private set; }

        /// <summary>The player put a piece up or changed one; never raised by a load.</summary>
        public event Action<DressingSite> Dressed;

        /// <summary>What choosing a piece for this plot costs now: nothing once it is bought.</summary>
        public int PriceOf(DressingSite site) => IsFree || site?.Piece != null ? 0 : Math.Max(0, site?.Kind.vouchers ?? 0);

        public bool CanAfford(DressingSite site) => PriceOf(site) <= Vouchers || PriceOf(site) == 0;

        /// <summary>
        /// Something is built, or a golem stands, on the plot: its piece steps aside until it goes.
        /// </summary>
        public bool IsCovered(DressingSite site)
        {
            for (int i = 0; i < site.Cells.Count; i++)
            {
                if (_occupied(site.Cells[i]))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Puts <paramref name="piece"/> on the plot, buying the plot if it is empty. Refused, and
        /// nothing spent, before the tower stands, for a piece of another kind, for the piece
        /// already there, or without the vouchers.
        /// </summary>
        public bool TryDress(DressingSite site, DressingPiece piece)
        {
            if (site == null || piece == null || !IsOffered || !_sites.Contains(site)
                || !site.Kind.pieces.Contains(piece) || site.Piece == piece)
            {
                return false;
            }
            int price = PriceOf(site);
            if (price > 0 && (_vouchers == null || !_vouchers.TrySpend(price, () => true)))
            {
                return false;
            }
            site.Piece = piece;
            Version++;
            Dressed?.Invoke(site);
            return true;
        }

        // --- Saves -----------------------------------------------------------------------------

        public List<Save.DressingEntry> Capture() =>
            _sites.Where(s => s.Piece != null)
                .Select(s => new Save.DressingEntry { plot = s.Plot.name, piece = s.Piece.name })
                .ToList();

        /// <summary>
        /// The plots as a save left them; a save from before plots leaves every one empty. A plot or
        /// piece this build doesn't know is skipped with a warning, and the rest come back.
        /// </summary>
        public void Restore(IEnumerable<Save.DressingEntry> entries)
        {
            foreach (DressingSite site in _sites)
            {
                site.Piece = null;
            }
            foreach (Save.DressingEntry entry in entries ?? Enumerable.Empty<Save.DressingEntry>())
            {
                DressingSite site = _sites.Find(s => s.Plot.name == entry?.plot);
                DressingPiece piece = site?.Kind.pieces.Find(p => p.name == entry.piece);
                if (piece == null)
                {
                    Debug.LogWarning($"This save dresses '{entry?.plot}' with '{entry?.piece}', which this build doesn't have: skipped.");
                    continue;
                }
                site.Piece = piece;
            }
            Version++;
        }
    }
}
