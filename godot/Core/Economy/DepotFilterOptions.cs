using System.Collections.Generic;
using System.Linq;

namespace GolemFactory.Economy
{
    /// <summary>
    /// The goods a crate's label can name right now: the short, live list its picker offers, each
    /// ticked or not (docs/inventory-screens-design.md §10; a label was one good, cycled with
    /// <c>[E]</c>, before).
    ///
    /// <para>
    /// <b>Why the list is dynamic rather than the whole roster.</b> There are 24 goods in §5.1, and
    /// early on 20 of the entries would be for goods the player has never seen. The list is
    /// instead built from what the factory has actually made: four to eight entries a few minutes
    /// into a game, growing with the factory.
    /// </para>
    ///
    /// <para>
    /// Engine-free static so the ordering and the wrap-around are a test rather than a comment --
    /// the same split <c>HandCrankRules.NextIndex</c> uses for the bench's recipe cycle, which
    /// this deliberately mirrors.
    /// </para>
    /// </summary>
    public static class DepotFilterOptions
    {
        /// <summary>
        /// The "accepts anything" entry. <c>null</c> rather than a magic string, because it is
        /// what an unset one-good field held: the picker's first entry, which takes every label off.
        /// </summary>
        public const string AnyGoods = null;

        /// <summary>What the readout calls <see cref="AnyGoods"/>.</summary>
        public const string AnyGoodsLabel = "any goods";

        /// <summary>
        /// The options this depot's picker offers, in order.
        ///
        /// <para>
        /// Always leads with <see cref="AnyGoods"/>, the way back to the default. Then every type in <paramref name="knownTypes"/>
        /// in <see cref="ItemTiers.CanonicalOrder"/>, deduplicated. Then
        /// <paramref name="current"/>, any not already present.
        /// </para>
        ///
        /// <para>
        /// THAT LAST RULE IS THE ONE THAT MATTERS. A depot filtered for Iron Plate whose last
        /// Plate has just been consumed would otherwise find its own setting missing from its own
        /// list, with no way to untick it. A label stays on
        /// the crate until the player takes it off.
        /// </para>
        /// </summary>
        public static IReadOnlyList<string> BuildCycle(
            IEnumerable<string> knownTypes, params string[] current)
        {
            var options = new List<string> { AnyGoods };
            var seen = new HashSet<string>();

            if (knownTypes != null)
            {
                foreach (string itemType in knownTypes)
                {
                    if (!string.IsNullOrEmpty(itemType) && seen.Add(itemType))
                    {
                        options.Add(itemType);
                    }
                }
            }

            foreach (string label in current ?? System.Array.Empty<string>())
            {
                if (!string.IsNullOrEmpty(label) && seen.Add(label))
                {
                    options.Add(label);
                }
            }

            // Sorted AFTER collection rather than inserted in order, so the caller may hand over
            // a dictionary's keys (StorageBuffer.Quantities) without the cycle inheriting
            // dictionary iteration order -- which .NET does not make contractual, and which two
            // depots reaching the same contents by different routes could therefore disagree on.
            //
            // Index 0 is left alone: AnyGoods leads by rule, not by sort position.
            options.Sort(1, options.Count - 1, CanonicalComparer.Instance);
            return options;
        }

        /// <summary>The label for one option, on the prompt and on the crate's own readout.</summary>
        public static string Describe(string filterItemType) =>
            string.IsNullOrEmpty(filterItemType)
                ? AnyGoodsLabel
                : ItemTiers.DisplayName(filterItemType);

        /// <summary>
        /// A crate's whole label: "any goods", "Copper Ore", "Scrap, Coke", or for more than three
        /// "Scrap, Coke and 4 more".
        /// </summary>
        public static string DescribeAll(IReadOnlyList<string> labels)
        {
            if (labels == null || labels.Count == 0)
            {
                return AnyGoodsLabel;
            }
            int named = labels.Count <= 3 ? labels.Count : 2;
            string text = string.Join(", ", labels.Take(named).Select(ItemTiers.DisplayName));
            return named == labels.Count ? text : text + " and " + (labels.Count - named) + " more";
        }

        /// <summary>
        /// Labels as a crate keeps them: each good once, in tier order, with no blanks. Empty
        /// means any goods, so two crates labelled in a different order read and hand out alike.
        /// </summary>
        public static IReadOnlyList<string> Normalise(IEnumerable<string> goods)
        {
            List<string> labels = (goods ?? System.Array.Empty<string>()).Where(g => !string.IsNullOrEmpty(g)).Distinct().ToList();
            labels.Sort(CanonicalComparer.Instance);
            return labels.AsReadOnly();
        }

        /// <summary>
        /// Whether two filter values mean the same thing. Null and empty both mean
        /// <see cref="AnyGoods"/>, and a serialized field comes back as <c>""</c> where code
        /// writes <c>null</c> -- so comparing them with <c>==</c> would make a freshly loaded
        /// depot disagree with an identical freshly placed one.
        /// </summary>
        public static bool Same(string a, string b)
        {
            bool aAny = string.IsNullOrEmpty(a);
            bool bAny = string.IsNullOrEmpty(b);
            if (aAny || bAny)
            {
                return aAny && bAny;
            }

            return string.Equals(a, b, System.StringComparison.Ordinal);
        }

        private sealed class CanonicalComparer : IComparer<string>
        {
            public static readonly CanonicalComparer Instance = new CanonicalComparer();

            public int Compare(string x, string y)
            {
                int byTier = ItemTiers.CanonicalPosition(x).CompareTo(ItemTiers.CanonicalPosition(y));
                // Ties are goods ItemTiers has never heard of, which both sort to int.MaxValue.
                // Falling back to ordinal keeps the order total, so the cycle is stable rather
                // than dependent on the input's own arrangement.
                return byTier != 0 ? byTier : string.CompareOrdinal(x, y);
            }
        }
    }
}
