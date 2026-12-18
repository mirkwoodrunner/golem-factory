using System.Collections.Generic;
using System.Globalization;
using GolemFactory.Compat;
using GolemFactory.World;

namespace GolemFactory.Album
{
    /// <summary>
    /// One frame on the workshop's back wall (docs/photo-milestones-design.md §3): a milestone's picture,
    /// or a photo the player hung there.
    /// </summary>
    public sealed class WallFrame
    {
        private readonly string _title;
        private readonly string _detail;
        private readonly string _picture;

        /// <summary>A milestone's frame: its words and its picture are the milestone's.</summary>
        public WallFrame(int place, Milestone milestone)
        {
            Place = place;
            Milestone = milestone;
        }

        /// <summary>A photo's frame: <paramref name="picture"/> is its copy's file name in the game's album folder.</summary>
        public WallFrame(int place, int number, string detail, string picture)
        {
            Place = place;
            Number = number;
            _title = AlbumWall.PhotoTitle;
            _detail = detail ?? "";
            _picture = picture;
        }

        /// <summary>Which of the wall's places, 0 the westmost.</summary>
        public int Place { get; }

        /// <summary>The milestone it shows; null for a photo of the player's.</summary>
        public Milestone Milestone { get; }

        public bool IsPhoto => Milestone == null;

        /// <summary>A photo's number, from 1, in the order they were hung; 0 for a milestone.</summary>
        public int Number { get; }

        /// <summary>"100 golems at work", or "Your photo".</summary>
        public string Title => Milestone?.Title ?? _title;

        /// <summary>"Day 41 · 8:12 PM · 112 golems at work".</summary>
        public string Detail => Milestone?.Detail ?? _detail;

        /// <summary>The picture's file name in the game's album folder; null while a milestone's is still to take.</summary>
        public string Picture => Milestone != null ? Milestone.Picture : _picture;

        /// <summary>What pointing at the frame says: "Day 3 · Your first golem: Scavenger #1".</summary>
        public string Caption
        {
            get
            {
                string day = Milestones.DayOf(Detail);
                return day.Length == 0 ? Title : day + " · " + Title;
            }
        }
    }

    /// <summary>
    /// The workshop's back wall as the album hangs it (§3): 18 places on the brick, one on each north
    /// segment that has no lamp, numbered from the west. They move north with the wall.
    /// </summary>
    public static class AlbumWall
    {
        public const string PhotoTitle = "Your photo";

        /// <summary>Each place's wall segment, from the west: the floor's columns without a lamp.</summary>
        public static readonly IReadOnlyList<int> Columns = MakeColumns();

        /// <summary>18: the 25 segments of wall but the 7 lamps.</summary>
        public static int Places => Columns.Count;

        /// <summary>
        /// Where a place's frame hangs, in cells: on the north wall's line, which the player stands below.
        /// The frame itself is drawn up on the brick, over this point.
        /// </summary>
        public static Vector3 Position(int place, int northExtent)
        {
            Vector2 at = FloorLayout.GetEdgeAnchor(FloorLayout.Edge.North, Columns[place], FloorLayout.HalfExtent, northExtent);
            return new Vector3(at.x, at.y, 0f);
        }

        public static bool IsPlace(int place) => place >= 0 && place < Places;

        /// <summary>A hung photo's copy in the game's album folder: "photo-3.png".</summary>
        public static string PhotoFile(int number) => "photo-" + number.ToString(CultureInfo.InvariantCulture) + ".png";

        private static IReadOnlyList<int> MakeColumns()
        {
            var columns = new List<int>();
            foreach (int index in FloorLayout.GetEdgeIndices(FloorLayout.HalfExtent))
            {
                int lamp = index % SandboxLayout.LampSpacing;
                if (lamp != 0)
                {
                    columns.Add(index);
                }
            }
            return columns;
        }
    }
}
