using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GolemFactory.Economy;
using GolemFactory.PunchCards;

namespace GolemFactory.UI
{
    /// <summary>
    /// The few goods of the pack the HUD shows, and where (docs/hud-design.md §2.6): the price of
    /// the tool in hand first, then what changed last. It reads the pack alone, not the Post or a
    /// crate: this is what's in the player's hands.
    ///
    /// <para>
    /// <b>A good keeps its place while it's shown</b>, so the eye finds it where it was and the
    /// numbers don't shuffle. One that's used up stays, at 0, until another needs the place.
    /// </para>
    /// </summary>
    public sealed class PackGlance
    {
        public const int Places = 6;

        private readonly string[] _goods = new string[Places];
        private readonly int[] _counts = new int[Places];
        private readonly Dictionary<string, (int quantity, long changed)> _seen = new Dictionary<string, (int, long)>();
        private long _looks;

        /// <summary>The good at each place, or null where there's none.</summary>
        public IReadOnlyList<string> Goods => _goods;

        /// <summary>How many of that good the pack holds.</summary>
        public int CountAt(int place) => _counts[place];

        /// <summary>Whether there's anything in the pack. An empty one isn't shown.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Another game's pack from here on: what was shown, and when it changed, is forgotten.</summary>
        public void Forget()
        {
            _seen.Clear();
            Array.Clear(_goods, 0, Places);
            Array.Clear(_counts, 0, Places);
            IsShown = false;
        }

        /// <summary>
        /// Looks at <paramref name="pack"/> again. <paramref name="price"/> is what the tool in hand
        /// costs, or null with empty hands.
        /// </summary>
        public void Look(StorageBuffer pack, IReadOnlyList<RecipeIngredient> price)
        {
            _looks++;
            foreach (KeyValuePair<string, int> good in pack.Quantities)
            {
                if (!_seen.TryGetValue(good.Key, out (int quantity, long changed) was) ? good.Value > 0 : was.quantity != good.Value)
                {
                    _seen[good.Key] = (good.Value, _looks);
                }
            }
            IsShown = pack.Quantities.Any(q => q.Value > 0);
            if (!IsShown)
            {
                Array.Clear(_goods, 0, Places);
                return;
            }

            List<string> wanted = Wanted(price);
            for (int i = 0; i < Places; i++)
            {
                if (!wanted.Remove(_goods[i]))
                {
                    _goods[i] = null;
                }
            }
            for (int i = 0; i < Places; i++)
            {
                if (_goods[i] == null && wanted.Count > 0)
                {
                    _goods[i] = wanted[0];
                    wanted.RemoveAt(0);
                }
                _counts[i] = _goods[i] == null ? 0 : pack.GetQuantity(_goods[i]);
            }
        }

        /// <summary>The goods that get a place, the first to get one first.</summary>
        private List<string> Wanted(IReadOnlyList<RecipeIngredient> price)
        {
            List<string> byChange = _seen.Keys.ToList();
            BufferTrendUtility.SortItemTypes(byChange);
            // Many change at once in a load, or the first look: then the most of any comes first.
            byChange = byChange.OrderByDescending(g => _seen[g].changed).ThenByDescending(g => _seen[g].quantity).ToList();

            return (price ?? Array.Empty<RecipeIngredient>()).Select(c => c.itemType)
                .Concat(byChange.Where(g => _seen[g].quantity > 0))
                .Concat(byChange.Where(g => _seen[g].quantity == 0 && Array.IndexOf(_goods, g) >= 0))
                .Distinct().Take(Places).ToList();
        }

        /// <summary>
        /// "250", and "12k" from a thousand: a save from before the pack had a cap can hold any
        /// number, and a place is three digits wide. "99k" is the most it says.
        /// </summary>
        public static string Describe(int count) => count < 1000
            ? count.ToString(CultureInfo.InvariantCulture) : Math.Min(count / 1000, 99).ToString(CultureInfo.InvariantCulture) + "k";
    }
}
