using System;
using System.Collections.Generic;
using System.Linq;
using GolemFactory.UI;

namespace GolemFactory.Tutorial
{
    /// <summary>
    /// How far along a guide step is (docs/hud-design.md §2.4): the goods it counts, which the guide
    /// draws with their icons, and words for what isn't a good ("Add the Coal cart"). Most steps
    /// have one or the other, and some have neither.
    /// </summary>
    public sealed class StepProgress
    {
        public static readonly StepProgress None = new StepProgress("", Array.Empty<GoodCount>());

        public StepProgress(string words, IReadOnlyList<GoodCount> goods)
        {
            Words = words ?? "";
            Goods = goods ?? Array.Empty<GoodCount>();
        }

        public string Words { get; }
        public IReadOnlyList<GoodCount> Goods { get; }

        public static implicit operator StepProgress(string words) =>
            string.IsNullOrEmpty(words) ? None : new StepProgress(words, Array.Empty<GoodCount>());

        /// <summary>What both say, in order.</summary>
        public static StepProgress operator +(StepProgress a, StepProgress b) =>
            new StepProgress(
                a.Words.Length == 0 ? b.Words : b.Words.Length == 0 ? a.Words : a.Words + "  ·  " + b.Words,
                a.Goods.Concat(b.Goods).ToList());

        /// <summary>Whether <paramref name="other"/> says the same, so the guide redraws on a change only.</summary>
        public bool Says(StepProgress other)
        {
            if (other == null || Words != other.Words || Goods.Count != other.Goods.Count)
            {
                return false;
            }
            for (int i = 0; i < Goods.Count; i++)
            {
                if (!Goods[i].Equals(other.Goods[i]))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>"Scrap 1 of 2 · Coke 1 of 1".</summary>
        public override string ToString() =>
            string.Join(" · ", (Words.Length == 0 ? Enumerable.Empty<string>() : new[] { Words }).Concat(Goods.Select(g => g.ToString())));
    }
}
