using System.Collections.Generic;
using System.Linq;
using GolemFactory.Contracts;

namespace GolemFactory.Civic
{
    /// <summary>One plot's row in the panel.</summary>
    public sealed class DressingRow
    {
        public DressingSite Site { get; internal set; }
        public string Label { get; internal set; }

        /// <summary>What stands there, or "empty"; and "hidden" under something built.</summary>
        public string Detail { get; internal set; }

        /// <summary>"2 vouchers", "free", or nothing once bought.</summary>
        public string Price { get; internal set; }
    }

    /// <summary>One piece the selected plot can wear.</summary>
    public sealed class DressingChoice
    {
        public DressingPiece Piece { get; internal set; }
        public string Label { get; internal set; }

        /// <summary>"1 voucher", "Here now", "Swap for free", or what is missing.</summary>
        public string Price { get; internal set; }

        public bool Enabled { get; internal set; }

        /// <summary>It is the one standing there.</summary>
        public bool Standing { get; internal set; }
    }

    /// <summary>
    /// The office's "Dress the city" panel (docs/city-dressing-design.md §3): the plots by place,
    /// the pieces for the one selected, and what choosing one does. The node draws these and
    /// forwards clicks, as the notice does with <see cref="ContractPanel"/>.
    /// </summary>
    public sealed class DressingPanel
    {
        public const string Title = "Dress the city";

        private readonly CityDressing _dressing;

        public DressingPanel(CityDressing dressing)
        {
            _dressing = dressing;
        }

        public CityDressing Dressing => _dressing;

        public DressingSite Selected { get; private set; }

        /// <summary>Opening: the plot selected last time, or the first still empty, or the first.</summary>
        public void Open()
        {
            Selected ??= _dressing.Sites.FirstOrDefault(s => s.Piece == null) ?? _dressing.Sites.FirstOrDefault();
        }

        public void Select(DressingSite site)
        {
            if (site != null && _dressing.Sites.Contains(site))
            {
                Selected = site;
            }
        }

        /// <summary>"4 of 19 plots": how far the city has got.</summary>
        public static string Progress(CityDressing dressing) => dressing.DressedCount + " of " + dressing.Sites.Count + " plots";

        /// <summary>Under the title: "4 of 19 plots dressed · 3 vouchers to spend".</summary>
        public string CountLine => Progress(_dressing) + " dressed · "
            + (_dressing.IsFree ? "free in Creative" : Held(_dressing.Vouchers) + " to spend");

        public IReadOnlyList<DressingRow> Rows() => _dressing.Sites.Select(site => new DressingRow
        {
            Site = site,
            Label = site.Plot.plotName,
            Detail = (site.Piece?.pieceName ?? "empty") + (site.Piece != null && _dressing.IsCovered(site) ? " · hidden" : ""),
            Price = site.Piece != null ? "" : PriceText(_dressing.PriceOf(site)),
        }).ToList();

        /// <summary>Why the selected plot shows nothing, or "": something stands on it, and its piece comes back after.</summary>
        public string SelectedNote => Selected == null || !_dressing.IsCovered(Selected) ? ""
            : Selected.Piece != null ? "Hidden while something stands here. It comes back after."
            : "Something stands here. A piece shows once it is gone.";

        /// <summary>The plot above (-1) or below (+1) in the list, stopping at its ends.</summary>
        public void Step(int by)
        {
            int at = Selected == null ? -1 : _dressing.Sites.ToList().IndexOf(Selected);
            int next = System.Math.Clamp(at + by, 0, _dressing.Sites.Count - 1);
            if (_dressing.Sites.Count > 0)
            {
                Selected = _dressing.Sites[next];
            }
        }

        /// <summary>Enter: the first piece on an empty plot, and the next one on a plot that has one.</summary>
        public string ChooseNext()
        {
            List<DressingPiece> pieces = Selected?.Kind.pieces;
            return pieces == null || pieces.Count == 0 ? "" : Choose(pieces[(pieces.IndexOf(Selected.Piece) + 1) % pieces.Count]);
        }

        /// <summary>The selected plot's pieces.</summary>
        public IReadOnlyList<DressingChoice> Choices()
        {
            DressingSite site = Selected;
            if (site == null)
            {
                return new List<DressingChoice>();
            }
            int price = _dressing.PriceOf(site);
            bool afford = _dressing.CanAfford(site);
            return site.Kind.pieces.Select(piece => new DressingChoice
            {
                Piece = piece,
                Label = piece.pieceName,
                Standing = site.Piece == piece,
                Enabled = site.Piece != piece && afford,
                Price = site.Piece == piece ? "Here now"
                    : site.Piece != null ? "Swap for free"
                    : afford ? PriceText(price)
                    : PriceText(price) + ", and you have " + (_dressing.Vouchers == 0 ? "none" : _dressing.Vouchers.ToString()),
            }).ToList();
        }

        /// <summary>Puts <paramref name="piece"/> on the selected plot. Returns the status line.</summary>
        public string Choose(DressingPiece piece)
        {
            DressingSite site = Selected;
            if (site == null || piece == null)
            {
                return "";
            }
            if (site.Piece == piece)
            {
                return piece.pieceName + ": already here.";
            }
            bool swap = site.Piece != null;
            if (!_dressing.TryDress(site, piece))
            {
                return "Not enough vouchers: the City Office pays them for contracts and golem orders.";
            }
            string line = site.Plot.plotName + ": " + Lower(piece.pieceName) + (swap ? " now." : " up.");
            int left = _dressing.Sites.Count - _dressing.DressedCount;
            return swap ? line : line + (left == 0 ? " Every plot is dressed." : " " + left + (left == 1 ? " plot" : " plots") + " to go.");
        }

        private static string PriceText(int price) => price == 0 ? "free" : CityVouchers.Describe(price);

        private static string Held(int count) => count == 0 ? "no vouchers" : CityVouchers.Describe(count);

        private static string Lower(string text) => string.IsNullOrEmpty(text) ? "" : char.ToLowerInvariant(text[0]) + text.Substring(1);
    }
}
