using System.Collections.Generic;
using System.Globalization;

namespace GolemFactory.ClockTower
{
    /// <summary>What the factory has done, for the finale's card (docs/finale-design.md §4).</summary>
    public readonly struct FinaleFacts
    {
        /// <summary>The city's days, today's included.</summary>
        public readonly long Days;
        public readonly long Golems;
        public readonly long Goods;
        public readonly long Patents;
        public readonly long Contracts;

        /// <summary>The city's windows that the player has lit, without the one night's extra.</summary>
        public readonly long Windows;

        public FinaleFacts(long days, long golems, long goods, long patents, long contracts, long windows)
        {
            Days = days;
            Golems = golems;
            Goods = goods;
            Patents = patents;
            Contracts = contracts;
            Windows = windows;
        }

        /// <summary>The number on one of <see cref="FinaleCard.Labels"/>' rows.</summary>
        public long this[int row] => row switch { 0 => Days, 1 => Golems, 2 => Goods, 3 => Patents, 4 => Contracts, _ => Windows };
    }

    /// <summary>The words on the card that ends the finale.</summary>
    public static class FinaleCard
    {
        public const string Title = Menus.TitleMenu.Subtitle;
        public const string Line = "The Clock Tower stands, and the city keeps its time.";
        public const string KeepBuilding = "Keep building";
        public const string WatchAgain = "Watch again";

        public static readonly IReadOnlyList<string> Labels = new[]
        {
            "Days in the workshop", "Golems at work", "Goods made", "Patents filed", "Contracts filled", "Windows lit",
        };

        /// <summary>"41,280".</summary>
        public static string Number(long value) => value.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
