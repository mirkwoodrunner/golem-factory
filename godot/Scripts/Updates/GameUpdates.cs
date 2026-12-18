using System.IO;
using Godot;
using GolemFactory.Updates;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// The one updater a run of the game has (docs/updates-design.md §3). It lives as long as the process, past the scene
    /// reload that starts a game, so a download goes on behind play. Made only for an exported build with the release key,
    /// on Linux or Windows, and never under a scenario (§0.5): a scenario hands its own over with <see cref="UseForScenario"/>.
    /// </summary>
    public static class GameUpdates
    {
        private static bool _made;
        private static bool _checkedAtStart;

        /// <summary>The updater, or null when this copy doesn't update itself.</summary>
        public static GameUpdater Current { get; private set; }

        /// <summary>"linux" or "windows", as a release's manifests are named; null on any other system.</summary>
        public static string Platform => OS.GetName() switch
        {
            "Windows" => UpdateManifest.Windows,
            "Linux" => UpdateManifest.Linux,
            _ => null,
        };

        /// <summary>The folder the game runs from: where its executable, pack and assemblies are.</summary>
        public static string GameFolder => Path.GetDirectoryName(OS.GetExecutablePath());

        /// <summary>
        /// Called as the title opens: makes the updater once, and looks for a newer version once a run, if the setting
        /// allows. The look runs on a worker thread; the title is usable meanwhile.
        /// </summary>
        public static void Start()
        {
            if (!_made)
            {
                _made = true;
                if (!BuildInfo.FromProject && !PlaytestNode.UnderScenario && ReleaseKey.Public.Length > 0 && Platform != null)
                {
                    Current = new GameUpdater(GameFolder, Platform, BuildInfo.Version, ReleaseKey.Public, new GitHubReleases());
                }
            }
            if (Current != null && !_checkedAtStart && GameSettingsStore.Current.CheckForUpdates)
            {
                _checkedAtStart = true;
                _ = Current.Check();
            }
        }

        /// <summary>The title's key and plate, and Settings' button: update when it can, stop a download under way.</summary>
        public static void Act()
        {
            GameUpdater updater = Current;
            if (updater == null)
            {
                return;
            }
            if (updater.State == UpdateState.Downloading)
            {
                updater.Cancel();
            }
            else if (updater.CanUpdate)
            {
                _ = updater.Update();
            }
        }

        /// <summary>
        /// A scenario's updater, over a folder of releases and a copy of a game's folder; null puts it away. The next title
        /// to open looks for a newer version with it, as at the start of a run.
        /// </summary>
        public static void UseForScenario(GameUpdater updater)
        {
            _made = true;
            _checkedAtStart = false;
            Current = updater;
        }
    }
}
