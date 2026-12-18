using System;
using System.Globalization;
using GolemFactory.Economy;

namespace GolemFactory.UI
{
    /// <summary>
    /// A good, and how many there are of how many wanted: one of the guide's goods, or of the
    /// contract's (docs/hud-design.md §2.4). Drawn as its icon, its name and "34 of 35". It never
    /// counts past what is wanted, so a full pack reads "20 of 20".
    /// </summary>
    public readonly struct GoodCount : IEquatable<GoodCount>
    {
        public GoodCount(string itemType, int have, int goal)
        {
            ItemType = itemType;
            Have = Math.Min(have, goal);
            Goal = goal;
        }

        public string ItemType { get; }
        public int Have { get; }
        public int Goal { get; }

        public bool IsMet => Have >= Goal;

        /// <summary>The good by the player's name for it, never its id.</summary>
        public string Name => ItemTiers.DisplayName(ItemType);

        /// <summary>"34 of 35".</summary>
        public string Count => Of(Have, Goal);

        /// <summary>As a price: "10", or "4 of 10" while there's too little, so being short isn't told by the colour alone.</summary>
        public string Price => IsMet ? Goal.ToString(CultureInfo.InvariantCulture) : Count;

        internal static string Of(int have, int goal) =>
            have.ToString(CultureInfo.InvariantCulture) + " of " + goal.ToString(CultureInfo.InvariantCulture);

        public bool Equals(GoodCount other) => ItemType == other.ItemType && Have == other.Have && Goal == other.Goal;
        public override bool Equals(object other) => other is GoodCount count && Equals(count);
        public override int GetHashCode() => HashCode.Combine(ItemType, Have, Goal);

        /// <summary>"Casing 34 of 35".</summary>
        public override string ToString() => Name + " " + Count;
    }
}
