using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.Buildings;
using GolemFactory.Economy;
using GolemFactory.Golems;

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

        /// <summary>A pack good some golem takes from the open crate, and its label lets in: the row says "needed".</summary>
        public readonly bool Needed;

        public bool IsMessage => ItemType == null;

        public CrateScreenRow(string itemType, string name, int quantity, string quantityText, StockBar bar, bool canMove, string reason, bool needed = false)
        {
            ItemType = itemType;
            Name = name;
            Quantity = quantity;
            QuantityText = quantityText;
            Bar = bar;
            CanMove = canMove;
            Reason = reason;
            Needed = needed;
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
        /// <summary>The label button while the picker is open: a press closes it.</summary>
        public const string ChoosingLabel = "Done";

        /// <summary>The status line as the picker opens.</summary>
        public const string TickGoods = "Tick every good this crate is for";
        public const string MastLabel = "A mast's crate takes no label";

        /// <summary>The City Office's crate takes what its contract asks, so it has no label of its own.</summary>
        public const string OfficeLabel = "The office takes what its contract asks";

        /// <summary>A Golem Foundry takes what its order's chassis is made of (docs/golem-sales-design.md §2.2).</summary>
        public const string FoundryLabel = "The Foundry takes what the golem order's chassis needs";

        private readonly StorageBufferRegistry _buffers;
        private readonly string _packId;
        private readonly string _postId;
        private readonly Func<IEnumerable<string>> _knownGoods;
        private readonly Func<StorageBuffer, IReadOnlyList<GolemEntity>> _takers;

        /// <param name="knownGoods">Every good the factory has made: the ledger, which only grows.</param>
        /// <param name="postId">The Pneumatic Post's store, shown under the pack (inventory spec §4.5); null for none.</param>
        /// <param name="takers">The golems that take from a store (<c>StallFactsProbe.TakersFrom</c>); null for none.</param>
        public CrateScreenReadout(StorageBufferRegistry buffers, string packId, Func<IEnumerable<string>> knownGoods, string postId = null,
            Func<StorageBuffer, IReadOnlyList<GolemEntity>> takers = null)
        {
            _takers = takers;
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
            crate == null
                ? Rows(Pack, null, PackEmpty)
                : Rows(Pack, good => CrateTransfer.PlanPut(Pack, crate, good, int.MaxValue), PackEmpty,
                    NeededGoods(crate).Where(good => OnLabel(crate, good)).ToList());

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
        private static List<CrateScreenRow> Rows(StorageBuffer side, Func<string, TransferResult> plan, string emptyMessage,
            ICollection<string> needed = null)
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
                    would?.Refusal,
                    needed != null && needed.Contains(good)));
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

        /// <summary>The label button: "Label: Scrap, Coke", "Done" while picking, or a mast's.</summary>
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
            return picking ? ChoosingLabel : "Label: " + DepotFilterOptions.DescribeAll(crate.Labels);
        }

        /// <summary>What a picker option is called: "Any goods" for none, else the good's name.</summary>
        public static string OptionName(string itemType) =>
            string.IsNullOrEmpty(itemType) ? "Any goods" : ItemTiers.DisplayName(itemType);

        // --- What a crate is for (2026-12-15, §9) ------------------------------------------------

        private IReadOnlyList<GolemEntity> Takers(ICrate crate) =>
            crate == null || crate is IIntakeCrate ? Array.Empty<GolemEntity>() : _takers?.Invoke(crate.Buffer) ?? Array.Empty<GolemEntity>();

        /// <summary>The goods the golems taking from <paramref name="crate"/> name, in tier order.</summary>
        public List<string> NeededGoods(ICrate crate)
        {
            List<string> goods = Takers(crate).SelectMany(g => GolemIntake.Of(g.Program).Goods).Select(g => g.itemType).Distinct().ToList();
            BufferTrendUtility.SortItemTypes(goods);
            return goods;
        }

        public const string FeedsNobody = "No golem takes from it";
        public const string FeedsNobodyOnLabel = "No golem takes what its label allows";

        private static bool OnLabel(ICrate crate, string good) => crate.Labels.Count == 0 || crate.Labels.Contains(good);

        /// <summary>
        /// "Feeds Hauler #1: 2 Scrap + 1 Coke": who takes from the crate, and what a cycle of it.
        /// Several golems, or more than two goods, list the goods without counts, to fit the panel.
        /// Empty for an intake crate, whose cap line says what it takes.
        ///
        /// <para>
        /// <b>A label can keep a golem's goods from it</b>, and then the line says that instead:
        /// "Hauler #1 needs Coke: not on the label". Not at a Post crate, where a golem may be
        /// served by another crate's label; there the line keeps to this label's goods.
        /// </para>
        /// </summary>
        public string FeedsLine(ICrate crate)
        {
            if (crate == null || crate is IIntakeCrate)
            {
                return "";
            }
            IReadOnlyList<GolemEntity> takers = Takers(crate);
            if (takers.Count == 0)
            {
                return FeedsNobody;
            }
            List<string> goods = NeededGoods(crate);
            List<string> blocked = goods.Where(good => !OnLabel(crate, good)).ToList();
            if (blocked.Count > 0 && crate.OwnsBuffer)
            {
                List<GolemEntity> without = takers.Where(g => GolemIntake.Of(g.Program).Goods.Any(i => blocked.Contains(i.itemType))).ToList();
                return (without.Count == 1 ? GolemNames.Short(without[0]) + " needs " : without.Count + " golems need ")
                    + DepotFilterOptions.DescribeAll(blocked) + ": not on the label";
            }
            if (blocked.Count > 0)
            {
                goods = goods.Except(blocked).ToList();
                takers = takers.Where(g => GolemIntake.Of(g.Program) is GolemIntake i && (i.Anything || i.Goods.Any(good => goods.Contains(good.itemType)))).ToList();
                if (takers.Count == 0)
                {
                    return FeedsNobodyOnLabel;
                }
            }
            string who = takers.Count == 1 ? GolemNames.Short(takers[0])
                : takers.Count == 2 && goods.Count <= 2 ? GolemNames.Short(takers[0]) + " and " + GolemNames.Short(takers[1])
                : takers.Count + " golems";
            bool anything = takers.Any(g => GolemIntake.Of(g.Program).Anything);
            string what;
            if (takers.Count == 1 && !anything && goods.Count <= 2)
            {
                what = string.Join(" + ", GolemIntake.Of(takers[0].Program).Goods.Where(g => goods.Contains(g.itemType)).Select(g => g.quantity + " " + ItemTiers.DisplayName(g.itemType)));
            }
            else
            {
                IEnumerable<string> names = goods.Select(ItemTiers.DisplayName);
                what = string.Join(", ", anything ? names.Append(crate.Labels.Count == 0 ? "any goods" : "any labelled goods") : names);
            }
            return "Feeds " + who + ": " + what;
        }

        public const string FillButton = "Fill";
        public const string FillNothingKnown = "No golem takes from it yet: click a good to put it in";
        public const string FillAnything = "It takes any goods: click one to put it in";
        public const string FillNoneTaken = "Nothing in your pack it takes";
        public const string FillNoneHeld = "Your pack has none of its goods";

        /// <summary>
        /// What Fill puts in: an intake crate's goods; a labelled crate's goods; what the golems
        /// taking from it need; with none of those, more of what it already holds.
        /// </summary>
        private List<string> FillGoods(ICrate crate)
        {
            if (crate is IIntakeCrate intake)
            {
                return Pack.HeldGoods().Where(good => intake.RefusalFor(good) == null).ToList();
            }
            if (crate.Labels.Count > 0)
            {
                return crate.Labels.ToList();
            }
            List<string> needed = NeededGoods(crate);
            return needed.Count > 0 ? needed : crate.Buffer.HeldGoods();
        }

        // Why an intake crate takes nothing the pack holds, as a click on a row would say. A reason
        // about one good ("It has all the Scrap it asked for") beats the one the others share.
        private string FillRefusal(IIntakeCrate intake) =>
            Pack.HeldGoods().Select(intake.RefusalFor).Where(r => r != null)
                .GroupBy(r => r).OrderBy(g => g.Count()).FirstOrDefault()?.Key ?? FillNoneTaken;

        /// <summary>
        /// Fill, Take all's opposite: all that fits from the pack of every good the crate is for.
        /// Returns the status line, which names a good the crate still lacks.
        /// </summary>
        public string Fill(ICrate crate)
        {
            if (crate?.Buffer == null)
            {
                return FillNoneTaken;
            }
            List<string> goods = FillGoods(crate);
            if (goods.Count == 0)
            {
                return crate is IIntakeCrate intake ? FillRefusal(intake)
                    : Takers(crate).Count > 0 ? FillAnything : FillNothingKnown;
            }
            List<TransferResult> results = goods.Select(good => CrateTransfer.Put(Pack, crate, good, int.MaxValue)).ToList();
            List<string> lacking = goods.Where(good => crate.Buffer.GetQuantity(good) <= 0).ToList();
            string none = lacking.Count == 0 ? null
                : lacking.Count <= 2 ? "No " + string.Join(" or ", lacking.Select(ItemTiers.DisplayName)) + " in your pack"
                : FillNoneHeld;
            if (results.Any(r => r.Moved > 0))
            {
                string line = "Moved " + CrateTransfer.Describe(results) + " into the crate";
                return none == null || crate is IIntakeCrate ? line
                    : line + " · " + (lacking.Count <= 2 ? none : lacking.Count + " of its goods still missing");
            }
            // Nothing went: a full crate says so before a pack with none of it.
            string full = results.Select(r => r.Refusal).FirstOrDefault(r => r != CrateTransfer.NoneLeft);
            return full != null ? (none != null ? full + " · " + none : full) : none ?? FillNoneHeld;
        }

        // --- Clicks ----------------------------------------------------------------------------

        /// <summary>Goods went from a crate into the pack: the collect sound.</summary>
        public event Action Collected;

        /// <summary>A crate row's click: one, ten or all that fits into the pack. Returns the status line.</summary>
        public string Take(ICrate crate, string itemType, MoveAmount amount)
        {
            TransferResult moved = CrateTransfer.Take(crate, Pack, itemType, CrateTransfer.AmountFor(amount));
            if (moved.Moved > 0)
            {
                Collected?.Invoke();
            }
            return Said(moved, "to your pack", CrateTransfer.PlanTake(crate, Pack, itemType, 1));
        }

        /// <summary>A pack row's click: one, ten or all that fits into the crate. Returns the status line.</summary>
        public string Put(ICrate crate, string itemType, MoveAmount amount)
        {
            TransferResult moved = CrateTransfer.Put(Pack, crate, itemType, CrateTransfer.AmountFor(amount));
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
        // never the Post or a crate. Undo puts the last throw back until the
        // screen closes (2026-12-15); after that they are gone and come back through nothing. They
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

        /// <summary>A pack row's click while discarding: one, ten or all of that good away. Returns the status line.</summary>
        public string Discard(string itemType, MoveAmount amount)
        {
            int held = itemType == null ? 0 : Pack.GetQuantity(itemType);
            if (held <= 0)
            {
                return itemType == null || Pack.HeldGoods().Count == 0 ? NothingToDiscard : NoneLeft(itemType);
            }
            var thrown = new List<Thrown>();
            int gone = Throw(itemType, Math.Min(held, CrateTransfer.AmountFor(amount)), thrown);
            if (gone <= 0)
            {
                return NoneLeft(itemType);
            }
            _thrown.Add(thrown);
            Discarded?.Invoke();
            return "Threw away " + gone + " " + ItemTiers.DisplayName(itemType);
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
            var thrown = new List<Thrown>();
            foreach (string good in goods)
            {
                total += Throw(good, Pack.GetQuantity(good), thrown);
            }
            if (total <= 0)
            {
                return NothingToDiscard;
            }
            _thrown.Add(thrown);
            Discarded?.Invoke();
            return "Emptied your pack: threw away " + total + (total == 1 ? " good" : " goods");
        }

        // How much actually left the pack: 0 when the withdrawal is refused. Noted for Undo.
        private int Throw(string itemType, int amount, List<Thrown> thrown)
        {
            int before = Pack.GetQuantity(itemType);
            if (amount <= 0 || !Pack.TryWithdraw(itemType, amount))
            {
                return 0;
            }
            thrown.Add(new Thrown { Good = itemType, Amount = amount, Before = before });
            return amount;
        }

        // --- Undoing a discard (2026-12-15, §9) ---------------------------------------------------

        private sealed class Thrown
        {
            public string Good;
            public int Amount;
            public int Before; // what the pack held, which may be above its cap
        }

        // Each press that threw something away, the last one last.
        private readonly List<List<Thrown>> _thrown = new List<List<Thrown>>();

        public const string UndoButton = "Undo";
        public const string NothingToUndo = "Nothing to put back";

        public bool CanUndoDiscard => _thrown.Count > 0;

        /// <summary>
        /// Puts the last throw back into the pack, whole. A good is never put back above its cap,
        /// or above what the pack held before the throw if that was more; what doesn't fit stays
        /// undoable. Returns the status line.
        /// </summary>
        public string UndoDiscard()
        {
            if (_thrown.Count == 0)
            {
                return NothingToUndo;
            }
            List<Thrown> last = _thrown[_thrown.Count - 1];
            int back = 0;
            string first = last[0].Good;
            foreach (Thrown t in last)
            {
                int held = Pack.GetQuantity(t.Good);
                int limit = Pack.CapacityPerType > 0 ? Math.Max(Pack.CapacityPerType, t.Before) : int.MaxValue;
                int fits = Math.Max(0, Math.Min(t.Amount, limit - held));
                if (fits > 0)
                {
                    Pack.RestoreQuantity(t.Good, held + fits);
                    t.Amount -= fits;
                    back += fits;
                }
            }
            bool one = last.Count == 1;
            last.RemoveAll(t => t.Amount <= 0);
            if (last.Count == 0)
            {
                _thrown.RemoveAt(_thrown.Count - 1);
            }
            return back <= 0 ? "Pack full of " + ItemTiers.DisplayName(last[0].Good)
                : "Put back " + back + " " + (one ? ItemTiers.DisplayName(first) : back == 1 ? "good" : "goods");
        }

        /// <summary>The Pack screen closed, or a save was loaded: what was thrown away is gone for good.</summary>
        public void ForgetDiscards() => _thrown.Clear();

        // --- Labels ----------------------------------------------------------------------------

        /// <summary>
        /// "Any goods" (null) first, then every good the factory has made, in tier order, plus any
        /// of the crate's own labels that is somehow missing. Empty for a crate that takes no label.
        /// </summary>
        public IReadOnlyList<string> LabelOptions(ICrate crate) =>
            crate == null || !crate.CanLabel
                ? new string[0]
                : DepotFilterOptions.BuildCycle(_knownGoods?.Invoke(), crate.Labels.ToArray());

        /// <summary>Whether the picker's option for <paramref name="itemType"/> is ticked: "any goods" (null) is, with no label.</summary>
        public static bool IsLabelled(ICrate crate, string itemType) =>
            string.IsNullOrEmpty(itemType) ? crate.Labels.Count == 0 : crate.Labels.Contains(itemType);

        /// <summary>
        /// A press on a picker option: ticks the good or unticks it, and "any goods" (null) takes
        /// every tick off, as unticking the last one does. Goods already inside stay. Returns the
        /// status line.
        /// </summary>
        public string ToggleLabel(ICrate crate, string itemType)
        {
            if (crate == null || !crate.CanLabel)
            {
                return MastLabel;
            }
            crate.SetLabels(string.IsNullOrEmpty(itemType) ? new string[0]
                : crate.Labels.Contains(itemType) ? crate.Labels.Where(good => good != itemType).ToArray()
                : crate.Labels.Append(itemType).ToArray());
            return LabelText(crate, picking: false);
        }
    }
}
