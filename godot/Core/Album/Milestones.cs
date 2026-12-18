using System;
using System.Collections.Generic;
using System.Globalization;
using GolemFactory.Compat;
using GolemFactory.World;

namespace GolemFactory.Album
{
    /// <summary>Where a milestone's picture is framed (docs/photo-milestones-design.md §2).</summary>
    public enum MilestonePlace
    {
        /// <summary>The workshop's floor from above.</summary>
        Floor,

        /// <summary>The Clock Tower on the square.</summary>
        Tower,

        /// <summary>The City Office on the square.</summary>
        Office,

        /// <summary>The Docks, east of the street.</summary>
        Docks,
    }

    /// <summary>
    /// What the world already knows that a milestone asks, read twice a second. Nothing here is a
    /// rule's: the album only reads it (§0.1).
    /// </summary>
    public readonly struct MilestoneFacts
    {
        public readonly int Golems;
        public readonly long GoodsMade;

        /// <summary>The tower's stages done, and how many it has: the last one finishes it.</summary>
        public readonly int TowerStagesDone;
        public readonly int TowerStages;
        public readonly bool TowerComplete;

        public readonly int ContractsDone;
        public readonly bool DocksOpen;

        /// <summary>The first golem on the floor, as the player reads it; null with none.</summary>
        public readonly string FirstGolem;

        /// <summary>The first golem with <see cref="Milestones.RecordGoods"/> on its record; null with none.</summary>
        public readonly string RecordGolem;

        /// <summary>A stage's name, from 1: "The Movement".</summary>
        public readonly Func<int, string> StageName;

        public MilestoneFacts(int golems, long goodsMade, int towerStagesDone, int towerStages, bool towerComplete, int contractsDone,
            bool docksOpen, string firstGolem, string recordGolem, Func<int, string> stageName)
        {
            Golems = golems;
            GoodsMade = goodsMade;
            TowerStagesDone = towerStagesDone;
            TowerStages = towerStages;
            TowerComplete = towerComplete;
            ContractsDone = contractsDone;
            DocksOpen = docksOpen;
            FirstGolem = firstGolem;
            RecordGolem = recordGolem;
            StageName = stageName;
        }
    }

    /// <summary>
    /// The milestones (docs/photo-milestones-design.md §2, decision 2): which have passed, from the
    /// facts, their captions and where each is framed. An id is saved: never rename one.
    /// </summary>
    public static class Milestones
    {
        public const string FirstGolem = "first-golem";
        public const string Golems10 = "golems-10";
        public const string Golems100 = "golems-100";
        public const string Goods1000 = "goods-1000";
        public const string Goods100000 = "goods-100000";
        public const string TowerStagePrefix = "tower-stage-";
        public const string TowerFinished = "tower-finished";
        public const string FirstContract = "first-contract";
        public const string DocksOpen = "docks-open";
        public const string RecordGolem = "golem-1000";

        /// <summary>The goods on one golem's record that make a milestone.</summary>
        public const long RecordGoods = 1000;

        /// <summary>
        /// The milestones passed by these facts, in the order a factory meets them, each with its title:
        /// "100 golems at work". A tower stage's id has its number, from 1.
        /// </summary>
        public static IEnumerable<(string Id, string Title)> Passed(MilestoneFacts facts)
        {
            if (facts.FirstGolem != null)
            {
                yield return (FirstGolem, "Your first golem: " + facts.FirstGolem);
            }
            if (facts.Golems >= 10)
            {
                yield return (Golems10, "10 golems at work");
            }
            if (facts.Golems >= 100)
            {
                yield return (Golems100, "100 golems at work");
            }
            if (facts.GoodsMade >= 1000)
            {
                yield return (Goods1000, "1,000 goods made");
            }
            if (facts.GoodsMade >= 100000)
            {
                yield return (Goods100000, "100,000 goods made");
            }
            // Every stage but the last: the last finishes the tower, which has its own.
            int stages = Math.Min(facts.TowerStagesDone, facts.TowerStages - 1);
            for (int stage = 1; stage <= stages; stage++)
            {
                yield return (TowerStagePrefix + stage.ToString(CultureInfo.InvariantCulture), StageTitle(facts.StageName?.Invoke(stage)));
            }
            if (facts.TowerComplete)
            {
                yield return (TowerFinished, "The first lantern over the square");
            }
            if (facts.ContractsDone > 0)
            {
                yield return (FirstContract, "The city's first contract");
            }
            if (facts.DocksOpen)
            {
                yield return (DocksOpen, "The Docks open");
            }
            if (facts.RecordGolem != null)
            {
                yield return (RecordGolem, facts.RecordGolem + ": 1,000 goods on its record");
            }
        }

        /// <summary>Every milestone a game can pass, for a tower of <paramref name="towerStages"/> stages: 12 for the tower of four.</summary>
        public static IEnumerable<string> Ids(int towerStages)
        {
            yield return FirstGolem;
            yield return Golems10;
            yield return Golems100;
            yield return Goods1000;
            yield return Goods100000;
            for (int stage = 1; stage < towerStages; stage++)
            {
                yield return TowerStagePrefix + stage.ToString(CultureInfo.InvariantCulture);
            }
            yield return TowerFinished;
            yield return FirstContract;
            yield return DocksOpen;
            yield return RecordGolem;
        }

        /// <summary>"Day 41", the start of a caption's detail; the whole detail if it has no " · ".</summary>
        public static string DayOf(string detail)
        {
            if (string.IsNullOrEmpty(detail))
            {
                return "";
            }
            int cut = detail.IndexOf(" · ", StringComparison.Ordinal);
            return cut < 0 ? detail : detail.Substring(0, cut);
        }

        /// <summary>"The tower's Movement is built", from "The Movement".</summary>
        public static string StageTitle(string stageName)
        {
            string name = string.IsNullOrWhiteSpace(stageName) ? "next stage" : stageName.Trim();
            if (name.StartsWith("The ", StringComparison.Ordinal))
            {
                name = name.Substring(4);
            }
            return "The tower's " + name + " is built";
        }

        /// <summary>Where a milestone's picture is framed.</summary>
        public static MilestonePlace PlaceOf(string id)
        {
            if (id == TowerFinished || id.StartsWith(TowerStagePrefix, StringComparison.Ordinal))
            {
                return MilestonePlace.Tower;
            }
            return id == FirstContract ? MilestonePlace.Office : id == DocksOpen ? MilestonePlace.Docks : MilestonePlace.Floor;
        }

        /// <summary>The caption's second line: "Day 41 · 8:12 PM · 112 golems at work".</summary>
        public static string Detail(long ticks, int golems) => string.Format(CultureInfo.InvariantCulture, "Day {0:N0} · {1} · {2:N0} {3} at work",
            DayCycle.DayOf(ticks), PhotoText.HourName(DayCycle.HourAt(ticks)), golems, golems == 1 ? "golem" : "golems");

        /// <summary>The Overview's note: "A milestone: 100 golems at work".</summary>
        public static string Note(string title) => "A milestone: " + title;

        /// <summary>A picture's file, in its game's album folder: "milestone-golems-100.png".</summary>
        public static string FileName(string id) => "milestone-" + id + ".png";

        /// <summary>
        /// What a place's picture shows, in cells: its middle, and half its height, for a view
        /// <paramref name="aspect"/> wide to 1 high.
        /// </summary>
        public static (Vector2 Middle, float HalfHeight) Frame(MilestonePlace place, FloorBounds bounds, float aspect)
        {
            switch (place)
            {
                case MilestonePlace.Tower:
                {
                    // The tower stands up off its tiles, its spire 8 cells over them at its last stage: room above it, the square below.
                    Vector2Int tower = TownSquare.TowerCentre;
                    return (new Vector2(tower.x, tower.y + 3f), 6.5f);
                }
                case MilestonePlace.Office:
                {
                    Vector2Int office = TownSquare.OfficeCell;
                    return (new Vector2(office.x, office.y + 1.5f), 5f);
                }
                case MilestonePlace.Docks:
                {
                    int north = bounds.DocksNorth == World.Docks.Closed ? World.Docks.StartNorth : bounds.DocksNorth;
                    // Three rows of the water past the quay, where the barges come in.
                    return Fit(World.Docks.West, World.Docks.East, World.Docks.Bottom - 3, north, aspect);
                }
                default:
                    return Fit(-FloorLayout.HalfExtent, FloorLayout.HalfExtent, -FloorLayout.HalfExtent, bounds.NorthExtent, aspect);
            }
        }

        // The cells west to east and south to north, with half a cell over at each edge.
        private static (Vector2 Middle, float HalfHeight) Fit(int west, int east, int south, int north, float aspect)
        {
            float halfWide = (east - west + 1) / 2f + 0.5f, halfHigh = (north - south + 1) / 2f + 0.5f;
            return (new Vector2((west + east) / 2f, (south + north) / 2f), Math.Max(halfHigh, halfWide / Math.Max(aspect, 0.1f)));
        }
    }
}
