using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Economy;

namespace GolemFactory.UI
{
    /// <summary>
    /// One line of a Pack or Crate screen panel: a good held, or the panel's one message row when
    /// it holds nothing (<see cref="IsMessage"/>).
    /// </summary>
    public readonly struct CrateScreenRow
    {
        public readonly string ItemType;
        public readonly string Name;
        public readonly int Quantity;

        /// <summary>"37/50", or "112/100" above the cap; the bare count where nothing caps it.</summary>
        public readonly string QuantityText;

        public readonly StockBar Bar;

        /// <summary>Whether a click would move anything. A row that can't still takes the click, to say why.</summary>
        public readonly bool CanMove;

        /// <summary>The refusal a click would give, else null.</summary>
        public readonly string Reason;

        public bool IsMessage => ItemType == null;

        public CrateScreenRow(string itemType, string name, int quantity, string quantityText, StockBar bar, bool canMove, string reason)
        {
            ItemType = itemType;
            Name = name;
            Quantity = quantity;
            QuantityText = quantityText;
            Bar = bar;
            CanMove = canMove;
            Reason = reason;
        }

        public static CrateScreenRow Message(string text) =>
            new CrateScreenRow(null, text, 0, "", default, false, null);
    }

    /// <summary>
    /// The rules behind the Pack and Crate screens (docs/inventory-screens-design.md §2): what a
    /// row says, what a click moves and why one is refused, and which labels a crate is offered.
    /// The screens draw these rows and forward clicks here; every move goes through
    /// <see cref="CrateTransfer"/>, so the screen and E's collect can't disagree.
    /// </summary>
    public sealed class CrateScreenReadout
    {
        public const string CrateEmpty = "Empty.";
        public const string PackEmpty = "Your pack is empty.";
        public const string PackTitle = "Your pack";
        public const string PostTitle = "Pneumatic Post";
        public const string ChoosingLabel = "Choose a label";
        public const string MastLabel = "A mast's crate takes no label";

        /// <summary>The City Office's crate takes what its contract asks, so it has no label of its own.</summary>
        public const string OfficeLabel = "The office takes what its contract asks";

        /// <summary>A Golem Foundry takes what its order's chassis is made of (docs/golem-sales-design.md §2.2).</summary>
        public const string FoundryLabel = "The Foundry takes what the golem order's chassis needs";

        private readonly StorageBufferRegistry _buffers;
        private readonly string _packId;
        private readonly string _postId;
        private readonly Func<IEnumerable<string>> _knownGoods;

        /// <param name="knownGoods">Every good the factory has made: the ledger, which only grows.</param>
        /// <param name="postId">The Pneumatic Post's store, shown under the pack (inventory spec §4.5); null for none.</param>
        public CrateScreenReadout(StorageBufferRegistry buffers, string packId, Func<IEnumerable<string>> knownGoods, string postId = null)
        {
            _buffers = buffers;
            _packId = packId;
            _knownGoods = knownGoods;
            _postId = postId;
        }

        public StorageBuffer Pack => _buffers.GetOrCreate(_packId);

        // --- Rows ------------------------------------------------------------------------------

        /// <summary>The crate's goods, each clickable into the pack.</summary>
        public List<CrateScreenRow> CrateRows(ICrate crate) =>
            Rows(crate?.Buffer, good => CrateTransfer.PlanTake(crate, Pack, good, int.MaxValue), CrateEmpty);

        /// <summary>The pack's goods: into <paramref name="crate"/> when one is open, else only shown.</summary>
        public List<CrateScreenRow> PackRows(ICrate crate) =>
            Rows(Pack, crate == null ? null : good => CrateTransfer.PlanPut(Pack, crate, good, int.MaxValue), PackEmpty);

        /// <summary>
        /// The pack's goods while discarding. A good in <paramref name="clicked"/> that ran out keeps
        /// its row, at 0, so the next good never moves under a pointer still clicking (or the pad's
        /// ring) and gets thrown away in its place. An empty pack says so, as ever.
        /// </summary>
        public List<CrateScreenRow> DiscardRows(IEnumerable<string> clicked)
        {
            List<CrateScreenRow> rows = PackRows(null);
            List<string> gone = clicked.Where(good => Pack.GetQuantity(good) <= 0).Distinct().ToList();
            if (gone.Count == 0 || rows[0].IsMessage)
            {
                return rows;
            }
            int cap = Pack.CapacityPerType;
            Dictionary<string, CrateScreenRow> byGood = rows.ToDictionary(r => r.ItemType);
            foreach (string good in gone)
            {
                byGood[good] = new CrateScreenRow(good, ItemTiers.DisplayName(good), 0, cap > 0 ? "0/" + cap : "0",
                    StockBarPolicy.Evaluate(0, cap, rows.Max(r => r.Quantity)), false, NoneLeft(good));
            }
            List<string> order = byGood.Keys.ToList();
            BufferTrendUtility.SortItemTypes(order);
            return order.Select(good => byGood[good]).ToList();
        }

        /// <summary>
        /// The Post store's goods, read-only, for the Pack screen under the pack's own rows
        /// (inventory spec §4.5). Empty, with no message row, while the store holds nothing: the
        /// panel then shows no Post header at all.
        /// </summary>
        public List<CrateScreenRow> PostRows()
        {
            StorageBuffer post = _postId != null && _buffers.TryGetBuffer(_postId, out StorageBuffer b) ? b : null;
            return post == null || post.HeldGoods().Count == 0
                ? new List<CrateScreenRow>()
                : Rows(post, null, PostTitle);
        }

        /// <summary>
        /// One row per good <paramref name="side"/> holds, in tier order. <paramref name="plan"/>
        /// says what a click would move; null for a side that is only shown.
        /// </summary>
        private static List<CrateScreenRow> Rows(StorageBuffer side, Func<string, TransferResult> plan, string emptyMessage)
        {
            var rows = new List<CrateScreenRow>();
            List<string> goods = side?.HeldGoods();
            if (goods == null || goods.Count == 0)
            {
                rows.Add(CrateScreenRow.Message(emptyMessage));
                return rows;
            }

            int cap = side.CapacityPerType;
            int largest = goods.Max(side.GetQuantity);
            foreach (string good in goods)
            {
                int quantity = side.GetQuantity(good);
                TransferResult? would = plan?.Invoke(good);
                rows.Add(new CrateScreenRow(
                    good,
                    ItemTiers.DisplayName(good),
                    quantity,
                    cap > 0 ? quantity + "/" + cap : quantity.ToString(),
                    StockBarPolicy.Evaluate(quantity, cap, largest),
                    would == null || would.Value.Moved > 0,
                    would?.Refusal));
            }
            return rows;
        }

        // --- Text ------------------------------------------------------------------------------

        /// <summary>"Crate (3,-2)", "Freight Mast (5,4)", or "Pneumatic Post" for a shared store.</summary>
        public static string Title(ICrate crate)
        {
            if (crate == null)
            {
                return "";
            }
            if (crate is IIntakeCrate intake)
            {
                return intake.Title;
            }
            if (!crate.OwnsBuffer)
            {
                return PostTitle;
            }
            string id = crate.CrateId ?? "";
            int open = id.IndexOf('(');
            string where = open >= 0 ? " " + id.Substring(open) : "";
            return (crate is PlaceableFreightMast ? "Freight Mast" : "Crate") + where;
        }

        public static string CapLine(ICrate crate)
        {
            if (crate is IIntakeCrate intake)
            {
                return intake.CapLine;
            }
            int cap = crate?.Buffer?.CapacityPerType ?? 0;
            string each = cap > 0 ? cap + " of each good" : "any amount of each good";
            return crate != null && !crate.OwnsBuffer ? "Shared by every Post crate · " + each : "Holds " + each;
        }

        public string PackCapLine =>
            Pack.CapacityPerType > 0 ? "Carries " + Pack.CapacityPerType + " of each good" : "Carries any amount of each good";

        /// <summary>"7 goods · 100 of each".</summary>
        public string PackSummary
        {
            get
            {
                int goods = Pack.HeldGoods().Count;
                string count = goods == 1 ? "1 good" : goods + " goods";
                return Pack.CapacityPerType > 0 ? count + " · " + Pack.CapacityPerType + " of each" : count;
            }
        }

        /// <summary>The label button: "Label: Copper Ore", "Choose a label" while picking, or a mast's.</summary>
        public static string LabelText(ICrate crate, bool picking)
        {
            if (crate is PlaceableGolemFoundry)
            {
                return FoundryLabel;
            }
            if (crate is IIntakeCrate)
            {
                return OfficeLabel;
            }
            if (crate == null || !crate.CanLabel)
            {
                return MastLabel;
            }
            return picking ? ChoosingLabel : "Label: " + DepotFilterOptions.Describe(crate.FilterItemType);
        }

        /// <summary>What a picker option is called: "Any goods" for none, else the good's name.</summary>
        public static string OptionName(string itemType) =>
            string.IsNullOrEmpty(itemType) ? "Any goods" : ItemTiers.DisplayName(itemType);

        // --- Clicks ----------------------------------------------------------------------------

        /// <summary>Goods went from a crate into the pack: the collect sound.</summary>
        public event Action Collected;

        /// <summary>A crate row's click: one into the pack, or all that fits with Shift. Returns the status line.</summary>
        public string Take(ICrate crate, string itemType, bool shift)
        {
            TransferResult moved = CrateTransfer.Take(crate, Pack, itemType, CrateTransfer.AmountFor(shift));
            if (moved.Moved > 0)
            {
                Collected?.Invoke();
            }
            return Said(moved, "to your pack", CrateTransfer.PlanTake(crate, Pack, itemType, 1));
        }

        /// <summary>A pack row's click: one into the crate, or all that fits with Shift. Returns the status line.</summary>
        public string Put(ICrate crate, string itemType, bool shift)
        {
            TransferResult moved = CrateTransfer.Put(Pack, crate, itemType, CrateTransfer.AmountFor(shift));
            return Said(moved, "into the crate", CrateTransfer.PlanPut(Pack, crate, itemType, 1));
        }

        /// <summary>Take all: E's collect. Returns the status line.</summary>
        public string TakeAll(ICrate crate)
        {
            List<TransferResult> results = CrateTransfer.Collect(crate, Pack);
            if (!results.Any(r => r.Moved > 0))
            {
                return results.Count == 0 ? "Nothing to take" : results[0].Refusal;
            }
            Collected?.Invoke();
            string line = "Moved " + CrateTransfer.Describe(results) + " to your pack";
            string first = crate.Buffer.Quantities.FirstOrDefault(q => q.Value > 0).Key;
            string left = first == null ? null : CrateTransfer.PlanTake(crate, Pack, first, 1).Refusal;
            return left != null && left != CrateTransfer.NoneLeft ? line + " · " + left : line;
        }

        // "Moved 2 Coke into the crate · Crate full of Coke": a move the receiver cut short says
        // so, since the player asked for more than went.
        private static string Said(TransferResult moved, string where, TransferResult next)
        {
            if (moved.Moved <= 0)
            {
                return moved.Refusal;
            }
            string line = "Moved " + moved.Moved + " " + ItemTiers.DisplayName(moved.ItemType) + " " + where;
            return next.Moved == 0 && next.Refusal != CrateTransfer.NoneLeft ? line + " · " + next.Refusal : line;
        }

        // --- Discarding (2026-11-26, the user's call) --------------------------------------------
        // The Pack screen can throw goods away: one, all of a good, or the whole pack. The pack only,
        // never the Post or a crate. Goods thrown away are gone and come back through nothing. They
        // publish no EventBus.Consumed: "goods spent" is the factory's own work, never the
        // player's hands (supply-design §4, ConsumptionTally).

        public const string DiscardButton = "Discard";
        public const string DiscardDone = "Done";
        public const string DiscardAllButton = "Discard all";
        /// <summary>The Discard all button once it has asked.</summary>
        public const string DiscardAllAgain = "Empty pack?";
        public const string DiscardAllConfirm = "Press Empty pack? to throw away everything you carry";

        /// <summary>
        /// How long the player must leave Discard all alone, in seconds, before a press confirms it:
        /// a double-click, or any run of quick presses, only asks.
        /// </summary>
        public const double DiscardAllPause = 0.5;
        public const string NothingToDiscard = "Your pack is empty";

        /// <summary>A row's click on a good the pack has none of left, while it holds others.</summary>
        public static string NoneLeft(string itemType) => "No " + ItemTiers.DisplayName(itemType) + " left";

        /// <summary>Goods left the pack for good: the screen's sound, if any.</summary>
        public event Action Discarded;

        /// <summary>A pack row's click while discarding: one away, or all of that good with Shift. Returns the status line.</summary>
        public string Discard(string itemType, bool shift)
        {
            int held = itemType == null ? 0 : Pack.GetQuantity(itemType);
            if (held <= 0)
            {
                return itemType == null || Pack.HeldGoods().Count == 0 ? NothingToDiscard : NoneLeft(itemType);
            }
            int amount = Throw(itemType, shift ? held : 1);
            if (amount <= 0)
            {
                return NoneLeft(itemType);
            }
            Discarded?.Invoke();
            return "Threw away " + amount + " " + ItemTiers.DisplayName(itemType);
        }

        /// <summary>
        /// Empties the pack. <paramref name="confirmed"/> false only asks (the first press of
        /// Discard all); true throws everything away. Returns the status line.
        /// </summary>
        public string DiscardAll(bool confirmed)
        {
            List<string> goods = Pack.HeldGoods();
            if (goods.Count == 0)
            {
                return NothingToDiscard;
            }
            if (!confirmed)
            {
                return DiscardAllConfirm;
            }
            int total = 0;
            foreach (string good in goods)
            {
                total += Throw(good, Pack.GetQuantity(good));
            }
            if (total <= 0)
            {
                return NothingToDiscard;
            }
            Discarded?.Invoke();
            return "Emptied your pack: threw away " + total + (total == 1 ? " good" : " goods");
        }

        // How much actually left the pack: 0 when the withdrawal is refused.
        private int Throw(string itemType, int amount) =>
            amount > 0 && Pack.TryWithdraw(itemType, amount) ? amount : 0;

        // --- Labels ----------------------------------------------------------------------------

        /// <summary>
        /// "Any goods" (null) first, then every good the factory has made, in tier order, plus the
        /// crate's own label if it is somehow missing. Empty for a crate that takes no label.
        /// </summary>
        public IReadOnlyList<string> LabelOptions(ICrate crate) =>
            crate == null || !crate.CanLabel
                ? new string[0]
                : DepotFilterOptions.BuildCycle(_knownGoods?.Invoke(), crate.FilterItemType);

        /// <summary>Labels the crate; goods already inside stay. Returns the status line.</summary>
        public string SetLabel(ICrate crate, string itemType)
        {
            if (crate == null || !crate.CanLabel)
            {
                return MastLabel;
            }
            crate.SetFilter(string.IsNullOrEmpty(itemType) ? null : itemType);
            return LabelText(crate, picking: false);
        }
    }
}
