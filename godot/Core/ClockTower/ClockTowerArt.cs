using GolemFactory.Compat;

namespace GolemFactory.ClockTower
{
    /// <summary>
    /// Which picture the Clock Tower wears (G10): the roped-off site, then one picture per stage
    /// the player has completed, up to the finished tower. All six pictures share one 192x640
    /// canvas so they swap in place as the tower grows. They are an AI redraw (ComfyUI) that
    /// replaced <c>Tools/Art/generate_clock_tower_art.py</c>'s 192x448 originals, which is why
    /// that generator now refuses to write into <c>godot/art/</c>.
    /// </summary>
    public static class ClockTowerArt
    {
        public const string Site = "clock_tower_site";

        /// <summary>The pictures run stage0 (open, nothing built) to stage4 (finished).</summary>
        public const int FinalPicture = 4;

        /// <summary>The canvas: three cells wide, ten tall, bottom row on the footprint's south edge.</summary>
        public const int CanvasWidth = 192;
        public const int CanvasHeight = 640;

        /// <summary>The middle of the finished tower's clock on the canvas, where its hands turn (docs/finale-design.md §6).</summary>
        public const int FaceColumn = 96;
        public const int FaceRow = 144;

        // Where each stage's building ends on the finished tower, as rows from the top: the wall
        // and the door, the lantern's storey, the shaft under the clock, the spire. Read off the
        // stage pictures.
        private static readonly int[] StageTops = { 434, 296, 182, 2 };

        /// <summary>
        /// How much of the finished tower's height stands, 0 to 1, with <paramref name="built"/>
        /// stages done and the next one <paramref name="progress"/> of the way: a stage rises
        /// through its own part of the tower, from the ground up.
        /// </summary>
        public static float BuiltHeight(int built, float progress)
        {
            float from = built <= 0 ? CanvasHeight : StageTops[Mathf.Min(built, StageTops.Length) - 1];
            float to = StageTops[Mathf.Clamp(built, 0, StageTops.Length - 1)];
            float row = Mathf.Lerp(from, to, progress);
            return (CanvasHeight - row) / (CanvasHeight - StageTops[StageTops.Length - 1]);
        }

        public static string SpriteFor(ClockTowerSite site)
        {
            if (site == null)
            {
                return Site;
            }
            if (site.IsComplete)
            {
                return Stage(FinalPicture);
            }
            return site.IsOpen ? Stage(site.StageIndex) : Site;
        }

        /// <summary>The picture after <paramref name="completed"/> finished stages, capped at the last.</summary>
        /// <summary>
        /// The picture, holding back the stage just completed while <paramref name="holdBack"/>:
        /// the Clock Tower's event shows the new stage only once the camera has arrived
        /// (docs/game-feel-design.md §3).
        /// </summary>
        public static string SpriteFor(ClockTowerSite site, bool holdBack)
        {
            string now = SpriteFor(site);
            if (!holdBack || site == null || !site.IsOpen)
            {
                return now;
            }
            int shown = site.IsComplete ? FinalPicture : site.StageIndex;
            return shown > 0 ? Stage(shown - 1) : now;
        }

        public static string Stage(int completed) =>
            "clock_tower_stage" + (completed < 0 ? 0 : completed > FinalPicture ? FinalPicture : completed);
    }
}
