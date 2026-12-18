using System.Collections.Generic;

namespace GolemFactory.ClockTower
{
    /// <summary>
    /// One good the stage demands: how much it wants, how much arrives, and how far that moves the
    /// stage. What is delivered is what counts, from a line or from stock
    /// (docs/contracts-design.md §11). <c>UI/TowerCard</c> puts it in words.
    /// </summary>
    public readonly struct ClockTowerDemandReading
    {
        public ClockTowerDemandReading(
            string itemType, int requiredPerMinute, int deliveredPerMinute,
            int multiplierMilli, int meterUnits, bool isStarved)
        {
            ItemType = itemType;
            RequiredPerMinute = requiredPerMinute;
            DeliveredPerMinute = deliveredPerMinute;
            MultiplierMilli = multiplierMilli;
            MeterUnits = meterUnits;
            IsStarved = isStarved;
        }

        public string ItemType { get; }

        /// <summary>The stage's sustained demand, in items per minute.</summary>
        public int RequiredPerMinute { get; }

        /// <summary>Units pushed into the tower over the last 60 s.</summary>
        public int DeliveredPerMinute { get; }

        /// <summary>This line's own <c>clamp(delivered/demand, 0, 3)</c>, in thousandths.</summary>
        public int MultiplierMilli { get; }

        /// <summary>The supply-pressure meter, in whole units of <c>[0, 60]</c>.</summary>
        public int MeterUnits { get; }

        /// <summary>True when this line's meter has bottomed out and is freezing the stage.</summary>
        public bool IsStarved { get; }

        /// <summary>How many more items per minute this line needs.</summary>
        public int DeficitPerMinute =>
            RequiredPerMinute > DeliveredPerMinute ? RequiredPerMinute - DeliveredPerMinute : 0;
    }

    /// <summary>The whole tower readout, already resolved to the numbers §8 asks for.</summary>
    public readonly struct ClockTowerReading
    {
        private static readonly ClockTowerDemandReading[] NoDemands = new ClockTowerDemandReading[0];

        private ClockTowerReading(
            bool hasActiveStage, bool isComplete, int stageNumber, string stageName,
            int progressPercent, int stageMultiplierMilli, string limitingItemType,
            string starvedItemType, int starvedDeficitPerMinute, long completedTick,
            IReadOnlyList<ClockTowerDemandReading> demands)
        {
            HasActiveStage = hasActiveStage;
            IsComplete = isComplete;
            StageNumber = stageNumber;
            StageName = stageName;
            ProgressPercent = progressPercent;
            StageMultiplierMilli = stageMultiplierMilli;
            LimitingItemType = limitingItemType;
            StarvedItemType = starvedItemType;
            StarvedDeficitPerMinute = starvedDeficitPerMinute;
            CompletedTick = completedTick;
            Demands = demands ?? NoDemands;
        }

        public bool HasActiveStage { get; }

        /// <summary>The win. §7 leaves the save running, so this is a state, not an ending.</summary>
        public bool IsComplete { get; }

        public int StageNumber { get; }
        public string StageName { get; }
        public int ProgressPercent { get; }
        public int StageMultiplierMilli { get; }

        /// <summary>The weakest line -- the one holding the whole stage's multiplier down.</summary>
        public string LimitingItemType { get; }

        public string StarvedItemType { get; }
        public int StarvedDeficitPerMinute { get; }
        public long CompletedTick { get; }

        public IReadOnlyList<ClockTowerDemandReading> Demands { get; }

        public bool IsStarved => !string.IsNullOrEmpty(StarvedItemType);

        /// <summary>
        /// Why a dormant site is dormant, when it is closed rather than merely unstarted
        /// ("opens with your first Zeppelin"); null otherwise.
        /// </summary>
        public string ClosedReason { get; init; }

        public static ClockTowerReading Dormant(string closedReason = null) =>
            new ClockTowerReading(false, false, 0, null, 0, 0, null, null, 0, -1, NoDemands) { ClosedReason = closedReason };

        public static ClockTowerReading Completed(string finalStageName, long completedTick) =>
            new ClockTowerReading(
                false, true, 0, finalStageName, 100, 0, null, null, 0, completedTick, NoDemands);

        public static ClockTowerReading Running(
            int stageNumber, string stageName, int progressPercent, int stageMultiplierMilli,
            string limitingItemType, string starvedItemType, int starvedDeficitPerMinute,
            IReadOnlyList<ClockTowerDemandReading> demands) =>
            new ClockTowerReading(
                true, false, stageNumber, stageName, progressPercent, stageMultiplierMilli,
                limitingItemType, starvedItemType, starvedDeficitPerMinute, -1, demands);
    }
}
