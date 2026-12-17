using System.Collections.Generic;
using System.Globalization;
using GolemFactory.Economy;
using GolemFactory.Golems;

namespace GolemFactory.UI
{
    /// <summary>The words for a golem's record (docs/golem-character-design.md §3).</summary>
    public static class GolemRecordText
    {
        /// <summary>"In service since day 3", "In service since today"; "" before it has a day.</summary>
        public static string Service(GolemRecord record, long today) =>
            record == null || record.SinceDay <= 0 ? ""
            : record.SinceDay >= today ? "In service since today"
            : "In service since day " + Number(record.SinceDay);

        /// <summary>
        /// "4,212 Iron Plate made", the good it has made most of, or "9,310 goods moved" for a golem that has passed on more than
        /// that; "" for one that has done neither.
        /// </summary>
        public static string Work(GolemRecord record)
        {
            if (record == null || record.Total <= 0)
            {
                return "";
            }
            return record.TopMade >= record.Moved
                ? Number(record.TopMade) + " " + ItemTiers.DisplayName(record.TopGood) + " made"
                : Goods(record.Moved) + " moved";
        }

        /// <summary>The hover card's line: both, with the separator.</summary>
        public static string Line(GolemRecord record, long today)
        {
            string service = Service(record, today), work = Work(record);
            return service == "" || work == "" ? service + work : service + " · " + work;
        }

        /// <summary>The golem that has made and moved the most, the longest standing of equals; null when none has done any.</summary>
        public static GolemEntity HardestWorker(IReadOnlyList<GolemEntity> golems)
        {
            GolemEntity best = null;
            for (int i = 0; i < golems.Count; i++)
            {
                GolemEntity golem = golems[i];
                if (golem != null && !golem.IsRemoved && golem.Record.Total > (best?.Record.Total ?? 0))
                {
                    best = golem;
                }
            }
            return best;
        }

        /// <summary>The Overview's "Hardest worker: Scavenger #4 · 4,212 goods"; "" for none.</summary>
        public static string HardestLine(GolemEntity golem) =>
            golem == null ? "" : "Hardest worker: " + GolemNames.Short(golem) + " · " + Goods(golem.Record.Total);

        private static string Goods(long count) => Number(count) + (count == 1 ? " good" : " goods");

        private static string Number(long n) => n.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
