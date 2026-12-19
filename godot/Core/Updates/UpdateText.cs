using System.Globalization;

namespace GolemFactory.Updates
{
    /// <summary>
    /// What the title's plate and the Settings tab say about updates (docs/updates-design.md §3). Never a URL, a path or a
    /// file's name (§0.6). The title says nothing unless there's something to act on; Settings says where things are.
    /// </summary>
    public static class UpdateText
    {
        public const string TitleKey = "U";
        public const string PadKey = "Y";
        public const string Heading = "Updates";
        public const string CheckNow = "Check for updates";
        public const string UpdateNow = "Update";
        public const string CheckAtStart = "Look for updates when the game starts";
        public const string NotThisBuild = "This copy doesn't update itself: it runs from the project, or has no release key.";
        public const string Checking = "Looking for a newer version...";

        /// <summary>The bottom right corner's line, and Settings' first: "Version 0.4.1".</summary>
        public static string RunningLine(GameVersion running) => "Version " + running;

        /// <summary>A size as the player reads it: "2.9 MB", never under 0.1.</summary>
        public static string Size(long bytes)
        {
            double mb = bytes / 1048576.0;
            return (mb < 0.1 ? 0.1 : mb).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        public static string Reason(UpdateProblem problem) => problem switch
        {
            UpdateProblem.NoConnection => "the releases couldn't be reached",
            UpdateProblem.NoRelease => "there's no release yet",
            UpdateProblem.NotSigned => "the release isn't signed by the game's maker",
            UpdateProblem.Damaged => "a file arrived damaged",
            UpdateProblem.OtherPlatform => "the release is for another system",
            UpdateProblem.CantWrite => "the game's folder couldn't be written",
            UpdateProblem.Cancelled => "it was stopped",
            _ => "",
        };

        /// <summary>
        /// The title's plate, or null when the title should say nothing: while checking, when current, and when the check
        /// at the start failed (no connection isn't news on a train). <paramref name="pad"/> names the pad's key.
        /// </summary>
        public static string Plate(GameUpdater updater, bool pad)
        {
            string key = "[" + (pad ? PadKey : TitleKey) + "] ";
            switch (updater.State)
            {
                case UpdateState.Available:
                    return $"Version {updater.Offered} is ready  ·  {Size(updater.DownloadSize)}  ·  {key}Update";
                case UpdateState.Downloading:
                    return $"Updating to {updater.Offered}  ·  {Size(updater.Downloaded)} of {Size(updater.DownloadSize)}  ·  {key}Stop";
                case UpdateState.Installed:
                    return $"Version {updater.Offered} is installed  ·  Quit and start again to play it";
                case UpdateState.WentBack:
                    return $"Version {updater.Offered} is back  ·  Quit and start again to play it";
                case UpdateState.GoingBack:
                    return "Putting the previous version back...";
                case UpdateState.CantInstall:
                    return $"Version {updater.Offered} is ready, but this folder can't be written  ·  It's on the game's Releases page";
                case UpdateState.Failed when updater.CanUpdate:
                    return $"The update to {updater.Offered} didn't finish: {Reason(updater.Problem)}  ·  {key}Try again";
                case UpdateState.Failed when updater.CheckedByHand || updater.Problem == UpdateProblem.NotSigned:
                    return "No update: " + Reason(updater.Problem);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Whether the plate offers something to do, the times it names a key: update, try again, or stop a download. Then
        /// it is a stop on the title's menu too (<see cref="Menus.TitleMenu.OfferUpdate"/>).
        /// </summary>
        public static bool HasAction(GameUpdater updater) =>
            updater != null && (updater.State == UpdateState.Downloading || updater.CanUpdate);

        /// <summary>Settings' status line, which also says when all is well.</summary>
        public static string Status(GameUpdater updater)
        {
            switch (updater.State)
            {
                case UpdateState.Idle:
                    return "Not looked yet.";
                case UpdateState.Checking:
                    return Checking;
                case UpdateState.Current:
                    return "This is the newest version.";
                case UpdateState.Available:
                    return $"Version {updater.Offered} is ready: {Size(updater.DownloadSize)} to download.";
                case UpdateState.Downloading:
                    return $"Updating to {updater.Offered}: {Size(updater.Downloaded)} of {Size(updater.DownloadSize)}.";
                case UpdateState.Installed:
                    return $"Version {updater.Offered} is installed. Quit and start again to play it.";
                case UpdateState.GoingBack:
                    return "Putting the previous version back...";
                case UpdateState.WentBack:
                    return $"Version {updater.Offered} is back. Quit and start again to play it.";
                case UpdateState.CantInstall:
                    return $"Version {updater.Offered} is ready, but this folder can't be written. It's on the game's Releases page.";
                case UpdateState.Failed:
                    return updater.Offered > updater.Running && updater.CanUpdate
                        ? $"The update to {updater.Offered} didn't finish: {Reason(updater.Problem)}."
                        : $"Couldn't look for updates: {Reason(updater.Problem)}.";
                default:
                    return "";
            }
        }

        /// <summary>The button that puts the previous version back.</summary>
        public static string GoBack(GameVersion previous) => "Go back to " + previous;

        /// <summary>Beside it: what going back can cost.</summary>
        public static string GoBackNote(GameVersion running, GameVersion previous) =>
            $"A game saved in {running} might not load in {previous}.";
    }
}
