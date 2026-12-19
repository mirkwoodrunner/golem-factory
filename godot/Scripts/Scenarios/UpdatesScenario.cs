using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Godot;
using GolemFactory.Menus;
using GolemFactory.Updates;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// Updating from the title and from Settings (docs/updates-design.md §3), against releases in a folder and a scratch
    /// copy of a game's folder under user://, signed with a key of the scenario's own: never the network, never the game
    /// that's running. The plate offers 0.2.0 as the title opens; U starts the download and stops it, the mouse starts it
    /// again, and it's swapped in. Settings says so, and after a restart goes back to 0.1.0. The pad's Y updates again. A
    /// release the game's key didn't sign is refused, and no connection says nothing on the title until asked.
    /// </summary>
    public sealed class UpdatesScenario : StepScenario
    {
        private const string Pack = "GolemFactory.pck";
        private const string Core = "data_GolemFactory.Godot_windows_x86_64/GolemFactory.Core.dll";

        private string _root;
        private string _game;
        private string _releases;
        private string _private;
        private string _public;
        private string _oldPack;
        private string _newPack;
        private GameUpdater _updater;

        private TitleScreen Title => TitleScreen.Find(Runner);

        // The steps that wait on the updater's worker threads allow 120 s of game time: headless, under --fixed-fps,
        // game time runs far ahead of the wall clock the download and the swap take.
        private SettingsTab Settings => Title.Settings;

        /// <summary>
        /// An exported build's own update, end to end: <c>--update-release-folder=&lt;folder&gt;</c> holds releases laid out
        /// as <see cref="FolderReleases"/> reads them, signed with the key this build holds. The running game's own folder is
        /// updated: its pack and assemblies renamed into <c>previous/</c> while it runs. Never under the project.
        /// </summary>
        public const string ReleaseFolderArg = "--update-release-folder=";

        protected override void Plan()
        {
            GameSettingsStore.ResetForScenario(Tree.Root);
            string exported = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(ReleaseFolderArg))?.Substring(ReleaseFolderArg.Length);
            if (exported != null)
            {
                PlanExported(exported);
                return;
            }
            Do("a game folder at 0.1.0, and releases up to 0.2.0", MakeReleases);
            Do("the game's own updater is off under a scenario", () =>
                GameUpdates.Current == null ? null : "a scenario run made an updater that would reach GitHub");
            Do("hand the title an updater over the folder", () => { Use("0.1.0", new FolderReleases(_releases) { ChunkDelay = TimeSpan.FromMilliseconds(25) }); return null; });
            Reload("to the title", LaunchKind.Title);
            Until("the title is up", 5, () => Title != null && Title.IsOpen ? null : "no title");

            PlanOffer();
            PlanStopAndInstall();
            PlanSettingsAndGoingBack();
            PlanPad();
            PlanRefusals();
            Do("done", () =>
            {
                Log("offered 0.2.0 as the title opened; U downloaded and stopped it, the mouse installed it; Settings went back to 0.1.0; " +
                    "the pad, picked up on the title, reached the plate on the menu and installed it with A, Y stopping it; another key's release refused; no connection said nothing");
                return null;
            });
        }

        private void PlanExported(string releases)
        {
            string game = GameUpdates.GameFolder;
            Do("an exported build with a key", () =>
                BuildInfo.FromProject ? "run from the project: the end-to-end run needs an export" :
                ReleaseKey.Public.Length == 0 ? "this build holds no release key" : null);
            Do("its own folder, from the release folder", () =>
            {
                _updater = new GameUpdater(game, GameUpdates.Platform, BuildInfo.Version, ReleaseKey.Public, new FolderReleases(releases));
                _keep = true;
                GameUpdates.UseForScenario(_updater);
                return null;
            });
            Reload("to the title", LaunchKind.Title);
            Until("a newer version offered", 120, () =>
                _updater.State == UpdateState.Available ? null : $"{_updater.State} {_updater.Problem}");
            Do("U", () =>
            {
                Log($"running {_updater.Running}, offered {_updater.Offered}: {_updater.FilesToDownload} files, {UpdateText.Size(_updater.DownloadSize)}");
                Tap(Key.U);
                return null;
            });
            Until("installed into the running game's folder", 300, () =>
                _updater.State == UpdateState.Installed ? null : $"{_updater.State} {_updater.Problem}, {_updater.Downloaded} of {_updater.DownloadSize}");
            Do("every file as the new release lists it, the replaced ones kept", () =>
            {
                string tag = new FolderReleases(releases).LatestTag;
                UpdateManifest manifest = UpdateManifest.FromJson(File.ReadAllText(Path.Combine(releases, tag, UpdateManifest.FileName(GameUpdates.Platform))));
                List<ManifestFile> left = GameUpdater.Plan(manifest, game);
                if (left.Count > 0)
                {
                    return "still different: " + string.Join(", ", left.Select(f => f.path));
                }
                string[] kept = Directory.GetFiles(_updater.Previous, "*", SearchOption.AllDirectories);
                Log($"installed {_updater.Offered}: {kept.Length - 2} files kept in previous/, the game still running");
                return kept.Length > 2 ? null : "nothing kept to go back to";
            });
        }

        private bool _keep;

        // --- The offer --------------------------------------------------------------------------

        private void PlanOffer()
        {
            Until("the title looks as it opens, and offers 0.2.0", 120, () =>
                Title.UpdatePlateText == "Version 0.2.0 is ready  ·  1.4 MB  ·  [U] Update" ? null : $"the plate reads '{Title.UpdatePlateText}' ({_updater.State})");
            Do("the plate is in the corner, over the version, whole and clear of the menu", () =>
            {
                Rect2 plate = Title.UpdatePlate.GetGlobalRect();
                Rect2 version = Title.VersionLabel.GetGlobalRect();
                Rect2 screen = Runner.GetViewport().GetVisibleRect();
                Rect2 menu = Title.Entries[TitleChoice.Continue].GetGlobalRect().Merge(Title.Entries[TitleChoice.Quit].GetGlobalRect());
                if (!screen.Encloses(plate) || plate.Intersects(version) || plate.Intersects(menu) || plate.End.Y > version.Position.Y + 2f
                    || plate.Position.X < screen.Size.X / 2f)
                {
                    return $"the plate is at {plate}, the version at {version}, the menu at {menu}";
                }
                Label text = Title.UpdatePlate.GetNode<Label>("Text");
                float width = text.GetThemeFont("font").GetStringSize(text.Text, HorizontalAlignment.Left, -1, TitleScreen.UpdateTextSize).X;
                return width > text.Size.X + 0.5f ? $"{width:F0} px of text in {text.Size.X:F0}" : null;
            });
            Do("nothing in the folder changed by looking", () => Folder(Pack) == _oldPack && !Directory.Exists(_updater.Previous) ? null : "the check touched the game");
            Do("capture", () => { ScenarioCapture.Shot(Runner.GetViewport(), "update-offered"); return null; });
        }

        // --- Stopping, and installing -----------------------------------------------------------

        private void PlanStopAndInstall()
        {
            Do("U", () => { Tap(Key.U); return null; });
            Until("it downloads, the bar filling", 120, () =>
                _updater.State == UpdateState.Downloading && _updater.Downloaded > 0 && Title.UpdateBarFill > 0f && Title.UpdateBarFill < 1f
                && Title.UpdatePlateText.StartsWith("Updating to 0.2.0  ·  ") && Title.UpdatePlateText.EndsWith("  ·  [U] Stop")
                    ? null : $"{_updater.State}, bar {Title.UpdateBarFill}, '{Title.UpdatePlateText}'");
            Do("capture", () => { ScenarioCapture.Shot(Runner.GetViewport(), "update-downloading"); return null; });
            Do("U again stops it", () => { Tap(Key.U); return null; });
            Until("stopped, the game as it was", 120, () =>
                _updater.State == UpdateState.Failed && _updater.Problem == UpdateProblem.Cancelled && Folder(Pack) == _oldPack
                && Title.UpdatePlateText == "The update to 0.2.0 didn't finish: it was stopped  ·  [U] Try again"
                    ? null : $"{_updater.State} {_updater.Problem}, '{Title.UpdatePlateText}'");
            Do("the mouse on the plate tries again", () => { Click(Title.UpdatePlate); return null; });
            Until("installed: the new files in, the old kept", 120, () =>
            {
                if (_updater.State != UpdateState.Installed)
                {
                    return $"{_updater.State} {_updater.Problem}, {_updater.Downloaded} of {_updater.DownloadSize}";
                }
                if (Folder(Pack) != _newPack || Folder(Core) != "core 2" || File.ReadAllText(Path.Combine(_updater.Previous, Pack)) != _oldPack)
                {
                    return "the folder isn't 0.2.0's with 0.1.0's pack kept";
                }
                return Title.UpdatePlateText == "Version 0.2.0 is installed  ·  Quit and start again to play it" ? null : $"'{Title.UpdatePlateText}'";
            });
            Do("U now does nothing", () => { Tap(Key.U); return null; });
            Wait(0.2);
            Do("still installed", () => _updater.State == UpdateState.Installed && Title.IsOpen && !Title.SettingsOpen ? null : $"{_updater.State}");
            Do("capture", () => { ScenarioCapture.Shot(Runner.GetViewport(), "update-installed"); return null; });
        }

        // --- Settings, and going back -----------------------------------------------------------

        private void PlanSettingsAndGoingBack()
        {
            Do("open Settings", () => { Click(Title.Entries[TitleChoice.Settings]); return null; });
            Until("Settings says it's installed, with nothing more to press", 3, () =>
            {
                if (!Title.SettingsOpen || !Settings.UpdateLine.IsVisibleInTree())
                {
                    return "no Updates section";
                }
                string line = Settings.UpdateLine.Text;
                return line.Contains("Version 0.2.0 is installed. Quit and start again to play it.") && Settings.CheckUpdates.Disabled
                       && !Settings.InstallUpdate.Visible && !Settings.GoBack.Visible && Settings.CheckAtStart.ButtonPressed
                    ? null : $"'{line}', check disabled {Settings.CheckUpdates.Disabled}, update {Settings.InstallUpdate.Visible}, back {Settings.GoBack.Visible}";
            });
            Do("installed: the section whole, with no scrolling", Whole);
            Do("restarted on 0.2.0", () => { Use("0.2.0", new FolderReleases(_releases)); return null; });
            Do("Check for updates", () => { Click(Settings.CheckUpdates); return null; });
            Until("the newest, and 0.1.0 to go back to", 120, () =>
                Settings.GoBack.IsVisibleInTree()
                && Settings.GoBack.Text == "Go back to 0.1.0"
                && Settings.UpdateLine.Text == "Version 0.2.0" + (BuildInfo.FromProject ? " · from the project" : "")
                    + "  ·  This is the newest version. A game saved in 0.2.0 might not load in 0.1.0."
                    ? null : $"'{Settings.UpdateLine.Text}', go back '{Settings.GoBack.Text}' {Settings.GoBack.Visible}");
            Do("the section stays in its column, whole, and the column needs no scrolling", Whole);
            Do("capture", () => { ScenarioCapture.Shot(Runner.GetViewport(), "update-settings"); return null; });
            Do("Go back to 0.1.0", () => { Click(Settings.GoBack); return null; });
            Until("0.1.0 is back, and nothing kept", 120, () =>
                _updater.State == UpdateState.WentBack && Folder(Pack) == _oldPack && Folder(Core) == "core 1" && !Directory.Exists(_updater.Previous)
                && Settings.UpdateLine.Text.EndsWith("Version 0.1.0 is back. Quit and start again to play it.") && !Settings.GoBack.Visible
                    ? null : $"{_updater.State} {_updater.Problem}, '{Settings.UpdateLine.Text}'");
            Do("Look for updates when the game starts, off and kept", () => { Click(Settings.CheckAtStart); return null; });
            Until("off", 1, () => !GameSettingsStore.Current.CheckForUpdates ? null : "the click didn't take");
            Do("and on again", () => { Click(Settings.CheckAtStart); return null; });
            Until("on", 1, () => GameSettingsStore.Current.CheckForUpdates ? null : "the click didn't take");
            Do("Escape", () => { Tap(Key.Escape); return null; });
            Until("back on the title, which says 0.1.0 is back", 2, () =>
                !Title.SettingsOpen && Title.UpdatePlateText == "Version 0.1.0 is back  ·  Quit and start again to play it" ? null : $"'{Title.UpdatePlateText}'");
        }

        /// <summary>
        /// Every control of the Updates section inside its column, at its full height, and the column's whole length on the
        /// screen: Settings shows every setting at once at the default scale, without scrolling.
        /// </summary>
        private string Whole()
        {
            Control column = Settings.UpdateLine.GetParent<Control>();
            ScrollContainer scroll = column.GetParent<ScrollContainer>();
            if (column.GetCombinedMinimumSize().Y > scroll.Size.Y + 0.5f)
            {
                return $"the column is {column.GetCombinedMinimumSize().Y:F0} px in {scroll.Size.Y:F0}: it scrolls";
            }
            foreach (Control c in new Control[] { Settings.UpdateLine, Settings.CheckUpdates, Settings.InstallUpdate, Settings.GoBack, Settings.CheckAtStart })
            {
                if (!c.IsVisibleInTree())
                {
                    continue;
                }
                Rect2 at = c.GetGlobalRect();
                if (at.End.X > column.GetGlobalRect().End.X + 1f || at.Size.Y < 10f || at.End.Y > scroll.GetGlobalRect().End.Y + 0.5f)
                {
                    return $"{c.Name} at {at}, the column ends at {column.GetGlobalRect().End}";
                }
            }
            if (Settings.UpdateLine.GetLineCount() > 1 && Settings.UpdateLine.Size.Y < Settings.UpdateLine.GetLineHeight() * Settings.UpdateLine.GetLineCount())
            {
                return $"{Settings.UpdateLine.GetLineCount()} lines in {Settings.UpdateLine.Size.Y:F0} px";
            }
            return null;
        }

        // --- By pad -----------------------------------------------------------------------------

        private void PlanPad()
        {
            Do("restarted on 0.1.0, looking as the title opens", () =>
            {
                Use("0.1.0", new FolderReleases(_releases) { ChunkDelay = TimeSpan.FromMilliseconds(25) });
                _ = _updater.Check();
                return null;
            });
            Do("the keyboard in use, as after the mouse and U", () => InputDevices.PadInUse ? "the pad is already in use" : null);
            Do("the d-pad, picking the pad up on the title", () => { PadButton(JoyButton.DpadDown, true); return null; });
            Do("up", () => { PadButton(JoyButton.DpadDown, false); return null; });
            Do("the title knows the pad is in use", () => InputDevices.PadInUse && Title.MainHintText == TitleScreen.PadMainHint
                ? null : $"pad in use {InputDevices.PadInUse}, hint '{Title.MainHintText}'");
            Until("the plate names the pad's Y", 120, () =>
                Title.UpdatePlateText == "Version 0.2.0 is ready  ·  1.4 MB  ·  [Y] Update" ? null : $"'{Title.UpdatePlateText}'");
            Do("the plate isn't lit before the menu reaches it", () => Title.UpdatePlateLit ? "it's lit already" : null);
            for (int press = 0; press < 9; press++)
            {
                Do("down, toward the plate", () => { if (!Title.UpdatePlateLit) PadButton(JoyButton.DpadDown, true); return null; });
                Do("down up", () => { PadButton(JoyButton.DpadDown, false); return null; });
                Do("one step", () => null); // the title polls the pad: a press it read, then a frame clear of it
            }
            Do("down past Quit reaches the plate, lit", () => Title.UpdatePlateLit ? null : "the d-pad never reached the plate");
            Do("capture", () => { ScenarioCapture.Shot(Runner.GetViewport(), "update-pad-selected"); return null; });
            Do("A", () => { PadButton(JoyButton.A, true); return null; });
            Do("A up", () => { PadButton(JoyButton.A, false); return null; });
            Until("A on the plate downloads it", 120, () =>
                _updater.State == UpdateState.Downloading && _updater.Downloaded > 0 ? null : $"{_updater.State} {_updater.Problem}");
            Do("and the title never left", () => Title.IsOpen && !Title.SettingsOpen && !Title.LoadOpen ? null : "A did something else too");
            Do("Y stops it", () => { PadButton(JoyButton.Y, true); return null; });
            Do("Y up", () => { PadButton(JoyButton.Y, false); return null; });
            Until("stopped, the plate still lit to try again", 120, () =>
                _updater.State == UpdateState.Failed && _updater.Problem == UpdateProblem.Cancelled && Title.UpdatePlateLit
                    ? null : $"{_updater.State} {_updater.Problem}, lit {Title.UpdatePlateLit}");
            Do("A again", () => { PadButton(JoyButton.A, true); return null; });
            Do("A up again", () => { PadButton(JoyButton.A, false); return null; });
            Until("installed by pad", 120, () =>
                _updater.State == UpdateState.Installed && Folder(Pack) == _newPack ? null : $"{_updater.State} {_updater.Problem}");
            Do("installed, the plate is no stop: the highlight is back on the menu", () => !Title.UpdatePlateLit
                && Title.Entries.Values.Any(e => e.SelfModulate == ManagementScreen.SelectedTab) ? null : "the highlight stayed on the plate");
            Do("and the title never left", () => Title.IsOpen && !Title.SettingsOpen && !Title.LoadOpen ? null : "the pad did something else too");
        }

        // --- Refusals ---------------------------------------------------------------------------

        private void PlanRefusals()
        {
            Do("a release signed with another key", () =>
            {
                (string otherPrivate, _) = ReleaseSigning.NewKey();
                Release("0.3.0", Build("pack 3", "core 3"), otherPrivate);
                Use("0.2.0", new FolderReleases(_releases));
                _ = _updater.Check();
                return null;
            });
            Until("refused, and the title says why", 120, () =>
                _updater.Problem == UpdateProblem.NotSigned && Title.UpdatePlateText == "No update: the release isn't signed by the game's maker"
                    ? null : $"{_updater.State} {_updater.Problem}, '{Title.UpdatePlateText}'");
            Do("no connection, as the title opens", () =>
            {
                Use("0.2.0", new FolderReleases(_releases) { Offline = true });
                _ = _updater.Check();
                return null;
            });
            Until("the title says nothing", 120, () =>
                _updater.Problem == UpdateProblem.NoConnection && Title.UpdatePlateText == null ? null : $"{_updater.Problem}, '{Title.UpdatePlateText}'");
            Do("the folder is 0.2.0's, untouched by either", () => Folder(Pack) == _newPack && Folder(Core) == "core 2" ? null : "it changed");
            Do("with the start-up setting off, a title that opens", () =>
            {
                GameSettingsStore.Current.CheckForUpdates = false;
                GameSettingsStore.Save(); // the scenario's own settings file, which the new scene reads
                Use("0.1.0", new FolderReleases(_releases));
                return null;
            });
            Reload("to the title again", LaunchKind.Title);
            Wait(0.5);
            Do("doesn't look", () => _updater.State == UpdateState.Idle && Title.UpdatePlateText == null
                ? null : $"{_updater.State}, '{Title.UpdatePlateText}'");
            Do("the setting back on", () => { GameSettingsStore.Current.CheckForUpdates = true; GameSettingsStore.Save(); return null; });
        }

        protected override void Cleanup()
        {
            GameUpdates.UseForScenario(null);
            if (_keep)
            {
                return;
            }
            try
            {
                if (_root != null && Directory.Exists(_root))
                {
                    Directory.Delete(_root, true);
                }
            }
            catch (IOException)
            {
            }
        }

        // --- The folders ------------------------------------------------------------------------

        private string MakeReleases()
        {
            _root = ProjectSettings.GlobalizePath("user://scenario-updates");
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
            _game = Path.Combine(_root, "game");
            _releases = Path.Combine(_root, "releases");
            (_private, _public) = ReleaseSigning.NewKey();
            // A pack big enough for the bar to be seen filling: 1.4 MB in 64 KB pieces, 25 ms apart.
            _oldPack = new string('1', 1_500_000);
            _newPack = new string('2', 1_500_000);
            Release("0.1.0", Build(_oldPack, "core 1"), _private);
            Release("0.2.0", Build(_newPack, "core 2"), _private);
            foreach (KeyValuePair<string, string> file in Build(_oldPack, "core 1"))
            {
                Write(Path.Combine(_game, file.Key), file.Value);
            }
            return File.Exists(Path.Combine(_game, Pack)) ? null : "no game folder";
        }

        private UpdateManifest _last;

        private static Dictionary<string, string> Build(string pack, string core) => new Dictionary<string, string>
        {
            ["GolemFactory.exe"] = "engine",
            [Pack] = pack,
            [Core] = core,
        };

        private void Release(string version, Dictionary<string, string> files, string signWith)
        {
            string build = Path.Combine(_root, "builds", version);
            foreach (KeyValuePair<string, string> file in files)
            {
                Write(Path.Combine(build, file.Key), file.Value);
            }
            UpdateManifest manifest = ReleaseBuilder.Describe(build, GameVersion.Parse(version), UpdateManifest.Windows, _last);
            string tag = Path.Combine(_releases, manifest.tag);
            ReleaseBuilder.CopyAssets(build, manifest, tag);
            string json = manifest.ToJson();
            File.WriteAllText(Path.Combine(tag, UpdateManifest.FileName(UpdateManifest.Windows)), json);
            File.WriteAllText(Path.Combine(tag, UpdateManifest.SignatureName(UpdateManifest.Windows)), ReleaseSigning.Sign(Encoding.UTF8.GetBytes(json), signWith));
            _last = manifest;
        }

        private void Use(string running, IReleaseSource source)
        {
            _updater = new GameUpdater(_game, UpdateManifest.Windows, GameVersion.Parse(running), _public, source);
            GameUpdates.UseForScenario(_updater);
        }

        private string Folder(string path)
        {
            string file = Path.Combine(_game, path);
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }

        private static void Write(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }

        private static void PadButton(JoyButton button, bool down) =>
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down, Device = 0 });
    }
}
