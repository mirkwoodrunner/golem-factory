using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GolemFactory.Civic;
using GolemFactory.ClockTower;
using GolemFactory.Contracts;
using GolemFactory.Economy;
using GolemFactory.World;

namespace GolemFactory.UI
{
    /// <summary>What the city's column shows at its top (docs/hud-design.md §2.4).</summary>
    public enum TowerCardKind
    {
        /// <summary>One line: the tower's site isn't open yet.</summary>
        Line,

        /// <summary>A title and a sentence: there is nothing to build.</summary>
        Note,

        /// <summary>The stage under way: how far up it is, how fast, and each of its goods.</summary>
        Stage,
    }

    /// <summary>How one of the stage's goods is doing.</summary>
    public enum TowerGoodTone
    {
        /// <summary>Enough arrives, or another good is shorter.</summary>
        Plain,

        /// <summary>Short, and the shortest: it sets the stage's pace.</summary>
        Pace,

        /// <summary>It ran out, which stopped the stage. Red's meaning: the player must act.</summary>
        Stopped,
    }

    /// <summary>One good the stage wants: "Great Cog", "2 of 3 a min", and the share of its demand that is.</summary>
    public readonly struct TowerCardGood
    {
        public TowerCardGood(ClockTowerDemandReading demand, TowerGoodTone tone)
        {
            ItemType = demand.ItemType;
            Rate = GoodCount.Of(demand.DeliveredPerMinute, demand.RequiredPerMinute) + " a min";
            Share = demand.RequiredPerMinute <= 0 ? 1f
                : Math.Min(1f, demand.DeliveredPerMinute / (float)demand.RequiredPerMinute);
            Tone = tone;
        }

        public string ItemType { get; }

        /// <summary>The good by the player's name for it, never its id.</summary>
        public string Name => ItemTiers.DisplayName(ItemType);

        /// <summary>Delivered in the last minute, of what the stage wants: "5 of 3 a min" is more than enough.</summary>
        public string Rate { get; }

        /// <summary>0 to 1: full at what the stage wants, however much more arrives.</summary>
        public float Share { get; }

        public TowerGoodTone Tone { get; }
    }

    /// <summary>
    /// The top of the city's column (docs/hud-design.md §2.4): what the factory is building for the
    /// city, how far along it is, and what holds it back. The Clock Tower's stages, then the civic
    /// works'. The node draws it; every word and fraction is decided here.
    /// </summary>
    public sealed class TowerCard
    {
        public const string CreativeTitle = "Creative world";
        public const string CreativeNote = "Every card and building is yours, and nothing costs a thing. Your pack refills itself. No guide, no Clock Tower.";
        public const string TowerStands = "Clock Tower complete";

        /// <summary>The tower's blueprint. A civic work names its own in its data.</summary>
        public const string TowerBlueprint = "hud_blueprint_tower";

        /// <summary>After a blueprint's name, its plan: the same building as drawn before it's built.</summary>
        public const string PlanSuffix = "_plan";

        private static readonly TowerCardGood[] NoGoods = Array.Empty<TowerCardGood>();

        private TowerCard(TowerCardKind kind, string title, string sentence)
        {
            Kind = kind;
            Title = title;
            Sentence = sentence;
        }

        public TowerCardKind Kind { get; }

        /// <summary>The stage or work under way, or the note's heading. A line's whole text.</summary>
        public string Title { get; }

        /// <summary>Which of how many stages: "2 of 4". Empty off a stage.</summary>
        public string Stage { get; private init; } = "";

        /// <summary>"42% built · 66% speed", what stopped it, or a note's words. Empty on a line.</summary>
        public string Sentence { get; }

        /// <summary>A good ran out: the sentence says which, in red's ink.</summary>
        public bool IsStopped { get; private init; }

        /// <summary>The tower stands, and every civic work with it.</summary>
        public bool IsDone { get; private init; }

        /// <summary>How much of this stage is built, 0 to 1.</summary>
        public float Progress { get; private init; }

        /// <summary>The blueprint's sprite, in <c>art/UI/Hud/</c>. Null off a stage.</summary>
        public string Blueprint { get; private init; }

        /// <summary>How much of the blueprint's height stands, 0 to 1: the stages built, and this one so far.</summary>
        public float BuiltHeight { get; private init; }

        public IReadOnlyList<TowerCardGood> Goods { get; private init; } = NoGoods;

        /// <summary>What the column's top says in <paramref name="world"/> now.</summary>
        public static TowerCard For(SandboxWorld world)
        {
            if (world.Creative)
            {
                return new TowerCard(TowerCardKind.Note, CreativeTitle, CreativeNote);
            }
            ClockTowerSite tower = world.ClockTower.Site;
            if (!tower.IsComplete)
            {
                return ForTower(tower.BuildReading(), tower.StageCount);
            }
            // Once the tower stands, the card follows the civic work under way (docs/endless-design.md §3).
            CivicWorks civic = world.Civic;
            return civic != null && civic.IsOpen
                ? ForWork(civic.Current, civic.Site.BuildReading())
                : new TowerCard(TowerCardKind.Note, TowerStands, ContractText.EndlessInvitation) { IsDone = true };
        }

        /// <summary>The Clock Tower's stage or, while its site is closed, one line with the site's own reason.</summary>
        public static TowerCard ForTower(ClockTowerReading reading, int stageCount) =>
            !reading.HasActiveStage
                ? new TowerCard(TowerCardKind.Line, "Clock Tower" + (string.IsNullOrEmpty(reading.ClosedReason) ? "" : " · " + reading.ClosedReason), "")
                : ForStage(
                    reading, string.IsNullOrEmpty(reading.StageName) ? "Clock Tower" : reading.StageName, stageCount,
                    TowerBlueprint, ClockTowerArt.BuiltHeight(reading.StageNumber - 1, reading.ProgressPercent / 100f));

        /// <summary>A civic work's stage, named for the work: its own stage's name is in the alerts when it's built.</summary>
        public static TowerCard ForWork(CivicWorkDefinition work, ClockTowerReading reading) =>
            ForStage(
                reading, work.workName, work.stages.Count,
                work.blueprint, (reading.StageNumber - 1 + reading.ProgressPercent / 100f) / work.stages.Count);

        private static TowerCard ForStage(ClockTowerReading reading, string title, int stageCount, string blueprint, float builtHeight) =>
            new TowerCard(TowerCardKind.Stage, title, SentenceOf(reading))
            {
                Stage = GoodCount.Of(reading.StageNumber, stageCount),
                IsStopped = reading.IsStarved,
                Progress = reading.ProgressPercent / 100f,
                Blueprint = blueprint,
                BuiltHeight = builtHeight,
                Goods = reading.Demands.Select(d => new TowerCardGood(d, ToneOf(d, reading))).ToList(),
            };

        /// <summary>
        /// How fast the stage is going, or the good that stopped it. It names the good, because on
        /// a stage that wants three, "stopped" alone doesn't say which line to go and look at.
        /// </summary>
        private static string SentenceOf(ClockTowerReading reading)
        {
            if (reading.IsStarved)
            {
                string good = ItemTiers.DisplayName(reading.StarvedItemType);
                // Nothing to ask for: enough arrives again, and the line has only just restarted.
                return reading.StarvedDeficitPerMinute <= 0
                    ? "Stopped: ran out of " + good
                    : "Stopped: needs " + Number(reading.StarvedDeficitPerMinute) + " more " + good + " a minute";
            }
            string built = Number(reading.ProgressPercent) + "% built · ";
            // Truncated, so it never claims more speed than the tower credits. A stage nobody has
            // delivered to isn't stopped: it waits (ClockTowerSite arms the alarm on the first delivery).
            return built + (reading.StageMultiplierMilli <= 0 ? "waiting for goods" : Number(reading.StageMultiplierMilli / 10) + "% speed");
        }

        private static TowerGoodTone ToneOf(ClockTowerDemandReading demand, ClockTowerReading reading) =>
            reading.IsStarved
                ? demand.IsStarved ? TowerGoodTone.Stopped : TowerGoodTone.Plain
                : reading.StageMultiplierMilli > 0 && demand.ItemType == reading.LimitingItemType && demand.DeficitPerMinute > 0
                    ? TowerGoodTone.Pace
                    : TowerGoodTone.Plain;

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
