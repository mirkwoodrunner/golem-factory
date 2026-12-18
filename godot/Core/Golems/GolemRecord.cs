using System.Collections.Generic;

namespace GolemFactory.Golems
{
    /// <summary>
    /// What one golem has done since it was built (docs/golem-character-design.md §3). Only for the player to read: no rule,
    /// cost or order may ask it. It belongs to the golem, so it survives carrying, a new program, a save and the wrecking bar's undo.
    /// </summary>
    public sealed class GolemRecord
    {
        private readonly List<string> _goods = new List<string>();
        private readonly List<long> _made = new List<long>();

        /// <summary>What the player calls it, or "" for its chassis's name (<see cref="GolemNaming"/>).</summary>
        public string Name { get; private set; } = "";

        /// <summary>Calls it what was typed, cleaned; "" gives the chassis's name back.</summary>
        public void Rename(string typed)
        {
            string name = GolemNaming.Clean(typed);
            if (name != Name)
            {
                Name = name;
                Version++;
            }
        }

        /// <summary>The city's day it was built on (<c>DayCycle.DayOf</c>), or 0 for not known yet.</summary>
        public long SinceDay { get; private set; }

        /// <summary>The goods it has made, in the order it first made them, and how many of each.</summary>
        public IReadOnlyList<string> Goods => _goods;
        public IReadOnlyList<long> Made => _made;

        /// <summary>The goods it passed on and hadn't made: what a golem with no Assemble does.</summary>
        public long Moved { get; private set; }

        /// <summary>Everything it has made and moved.</summary>
        public long Total { get; private set; }

        /// <summary>Goes up with every change, so a view composes its words only then.</summary>
        public int Version { get; private set; }

        /// <summary>The good it has made most of, the earliest of equals; null and 0 for none.</summary>
        public string TopGood { get; private set; }
        public long TopMade { get; private set; }

        /// <summary>Its first day, unless it has one.</summary>
        public void EnterService(long day)
        {
            if (SinceDay <= 0)
            {
                SinceDay = day;
                Version++;
            }
        }

        public void NoteMade(string good, long quantity)
        {
            if (string.IsNullOrEmpty(good) || quantity <= 0)
            {
                return;
            }
            int at = _goods.IndexOf(good);
            if (at < 0)
            {
                at = _goods.Count;
                _goods.Add(good);
                _made.Add(0);
            }
            _made[at] += quantity;
            Total += quantity;
            if (_made[at] > TopMade)
            {
                TopGood = good;
                TopMade = _made[at];
            }
            Version++;
        }

        public void NoteMoved(long quantity)
        {
            if (quantity > 0)
            {
                Moved += quantity;
                Total += quantity;
                Version++;
            }
        }

        /// <summary>
        /// Takes on a saved record and name, in place of its own. <paramref name="sinceDay"/> is 0 from a save that had no records:
        /// then it's a fresh one, and <see cref="EnterService"/> gives it its day.
        /// </summary>
        public void Restore(long sinceDay, IReadOnlyList<string> goods, IReadOnlyList<long> made, long moved, string name = "")
        {
            Name = GolemNaming.Clean(name);
            _goods.Clear();
            _made.Clear();
            SinceDay = sinceDay > 0 ? sinceDay : 0;
            Moved = Total = TopMade = 0;
            TopGood = null;
            for (int i = 0; goods != null && made != null && i < goods.Count && i < made.Count; i++)
            {
                NoteMade(goods[i], made[i]);
            }
            NoteMoved(moved);
            Version++;
        }

        /// <summary>The wrecked golem's record, for the one that undo puts back in its place.</summary>
        public void TakeOver(GolemRecord other)
        {
            if (other != null && other != this)
            {
                Restore(other.SinceDay, other._goods, other._made, other.Moved, other.Name);
            }
        }
    }
}
