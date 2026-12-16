using GolemFactory.Events;

namespace GolemFactory.Civic
{
    /// <summary>What the player reads about the civic works (docs/endless-design.md §1.2, §3). Never an id.</summary>
    public static class CivicText
    {
        /// <summary>The alerts' note: "The Tramway: The Rails built", or "The Tramway is finished".</summary>
        public static string Built(CivicStageCompletedEvent e) =>
            e.WorkFinished
                ? e.WorkName + " is finished"
                : e.WorkName + ": " + (string.IsNullOrEmpty(e.StageName) ? "stage " + e.StageNumber : e.StageName) + " built";
    }
}
