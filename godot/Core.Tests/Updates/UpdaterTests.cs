using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using GolemFactory.Settings;
using GolemFactory.Updates;

namespace GolemFactory.Tests.Updates
{
    /// <summary>
    /// The game updating itself (docs/updates-design.md §0, §3), against releases in a temp folder signed with a key of the
    /// test's own: checking, planning, downloading, the swap, going back, and every way it can fail leaving the folder as it was.
    /// </summary>
    public class UpdaterTests
    {
        private string _root;
        private string _game;
        private string _releases;
        private string _private;
        private string _public;
        private UpdateManifest _last;
        private readonly Dictionary<string, Dictionary<string, string>> _builds = new Dictionary<string, Dictionary<string, string>>();

        [SetUp]
        public void MakeFolders()
        {
            _root = Path.Combine(Path.GetTempPath(), "gf-updates-" + Guid.NewGuid().ToString("N"));
            _game = Path.Combine(_root, "game");
            _releases = Path.Combine(_root, "releases");
            Directory.CreateDirectory(_game);
            Directory.CreateDirectory(_releases);
            (_private, _public) = ReleaseSigning.NewKey();
            _last = null;
            _builds.Clear();
        }

        [TearDown]
        public void RemoveFolders()
        {
            foreach (string file in Directory.Exists(_root) ? Directory.GetFiles(_root, "*", SearchOption.AllDirectories) : new string[0])
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        private static Dictionary<string, string> Files(string pack, string core = "core 1", string engine = "engine 1") => new Dictionary<string, string>
        {
            ["GolemFactory.exe"] = engine,
            ["GolemFactory.pck"] = pack,
            ["data_GolemFactory.Godot_windows_x86_64/GolemFactory.Core.dll"] = core,
            ["data_GolemFactory.Godot_windows_x86_64/System.Runtime.dll"] = "runtime",
        };

        /// <summary>A release as the release tool makes one: its new files under their names, its manifest signed.</summary>
        private UpdateManifest Release(string version, Dictionary<string, string> files, string signWith = null)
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
            File.WriteAllText(Path.Combine(tag, UpdateManifest.SignatureName(UpdateManifest.Windows)),
                ReleaseSigning.Sign(System.Text.Encoding.UTF8.GetBytes(json), signWith ?? _private));
            _last = manifest;
            _builds[version] = files;
            return manifest;
        }

        private void InstallBuild(string version)
        {
            foreach (KeyValuePair<string, string> file in _builds[version])
            {
                Write(Path.Combine(_game, file.Key), file.Value);
            }
        }

        private GameUpdater Updater(string running, IReleaseSource source = null) =>
            new GameUpdater(_game, UpdateManifest.Windows, GameVersion.Parse(running), _public, source ?? new FolderReleases(_releases));

        /// <summary>Every file in the game's folder with its text, but the updater's own folders.</summary>
        private Dictionary<string, string> GameFiles(bool withPrevious = false) =>
            Directory.GetFiles(_game, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(_game, f).Replace('\\', '/'))
                .Where(p => !p.StartsWith(GameUpdater.StagingFolder + "/") && (withPrevious || !p.StartsWith(GameUpdater.PreviousFolder + "/")))
                .ToDictionary(p => p, p => File.ReadAllText(Path.Combine(_game, p)));

        private static void Write(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }

        // --- Checking ---------------------------------------------------------------------------

        [Test]
        public async Task TheNewestVersion_IsCurrent_AndNothingIsOffered()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            GameUpdater updater = Updater("0.1.0");
            Assert.AreEqual(UpdateState.Idle, updater.State);
            await updater.Check();
            Assert.AreEqual(UpdateState.Current, updater.State);
            Assert.IsFalse(updater.CanUpdate);
            Assert.IsNull(UpdateText.Plate(updater, false), "the title says nothing");
            Assert.IsFalse(UpdateText.HasAction(updater), "nor offers a stop on its menu");
            Assert.AreEqual("This is the newest version.", UpdateText.Status(updater));
        }

        [Test]
        public async Task ANewerVersion_IsOffered_WithOnlyWhatDiffers()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Release("0.2.0", Files("pack 2, longer"));
            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            Assert.AreEqual(UpdateState.Available, updater.State);
            Assert.AreEqual(GameVersion.Parse("0.2.0"), updater.Offered);
            Assert.AreEqual(1, updater.FilesToDownload, "the pack alone");
            Assert.AreEqual("pack 2, longer".Length, updater.DownloadSize);
            Assert.AreEqual("Version 0.2.0 is ready  ·  0.1 MB  ·  [U] Update", UpdateText.Plate(updater, false));
            Assert.AreEqual("Version 0.2.0 is ready  ·  0.1 MB  ·  [Y] Update", UpdateText.Plate(updater, true));
            Assert.IsTrue(UpdateText.HasAction(updater), "and a stop on the title's menu, for a pad or the arrows");
        }

        [Test]
        public async Task AReleaseNotSignedByTheGamesKey_IsNeverOffered()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            (string otherPrivate, _) = ReleaseSigning.NewKey();
            Release("0.2.0", Files("pack 2"), signWith: otherPrivate);
            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            Assert.AreEqual(UpdateState.Failed, updater.State);
            Assert.AreEqual(UpdateProblem.NotSigned, updater.Problem);
            Assert.IsFalse(updater.CanUpdate);
            await updater.Update();
            Assert.AreEqual("pack 1", File.ReadAllText(Path.Combine(_game, "GolemFactory.pck")), "nothing was installed");

            // A manifest changed after signing is refused the same way.
            string manifest = Path.Combine(_releases, "v0.2.0", UpdateManifest.FileName(UpdateManifest.Windows));
            File.WriteAllText(Path.Combine(_releases, "v0.2.0", UpdateManifest.SignatureName(UpdateManifest.Windows)),
                ReleaseSigning.Sign(File.ReadAllBytes(manifest), _private));
            File.AppendAllText(manifest, " ");
            GameUpdater again = Updater("0.1.0");
            await again.Check();
            Assert.AreEqual(UpdateProblem.NotSigned, again.Problem);
        }

        [Test]
        public async Task AGameWithNoKey_TrustsNoRelease()
        {
            Release("0.1.0", Files("pack 1"));
            Release("0.2.0", Files("pack 2"));
            InstallBuild("0.1.0");
            var updater = new GameUpdater(_game, UpdateManifest.Windows, GameVersion.Parse("0.1.0"), "", new FolderReleases(_releases));
            await updater.Check();
            Assert.AreEqual(UpdateProblem.NotSigned, updater.Problem);
        }

        [Test]
        public async Task NoConnection_OrNoRelease_AtTheStart_SaysNothingOnTheTitle()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            GameUpdater offline = Updater("0.1.0", new FolderReleases(_releases) { Offline = true });
            await offline.Check();
            Assert.AreEqual(UpdateProblem.NoConnection, offline.Problem);
            Assert.IsNull(UpdateText.Plate(offline, false), "no connection isn't news on the title");
            Assert.AreEqual("Couldn't look for updates: the releases couldn't be reached.", UpdateText.Status(offline));

            await offline.Check(byHand: true);
            Assert.AreEqual("No update: the releases couldn't be reached", UpdateText.Plate(offline, false), "asked for, it answers");

            GameUpdater none = Updater("0.1.0", new FolderReleases(Path.Combine(_root, "no releases")));
            await none.Check();
            Assert.AreEqual(UpdateProblem.NoRelease, none.Problem);
        }

        [Test]
        public async Task AReleaseForAnotherSystem_IsRefused()
        {
            Release("0.1.0", Files("pack 1"));
            Release("0.2.0", Files("pack 2"));
            InstallBuild("0.1.0");
            // The Windows list, renamed as Linux's: signed, but it says windows.
            string tag = Path.Combine(_releases, "v0.2.0");
            File.Copy(Path.Combine(tag, UpdateManifest.FileName(UpdateManifest.Windows)), Path.Combine(tag, UpdateManifest.FileName(UpdateManifest.Linux)));
            File.Copy(Path.Combine(tag, UpdateManifest.SignatureName(UpdateManifest.Windows)), Path.Combine(tag, UpdateManifest.SignatureName(UpdateManifest.Linux)));
            var updater = new GameUpdater(_game, UpdateManifest.Linux, GameVersion.Parse("0.1.0"), _public, new FolderReleases(_releases));
            await updater.Check();
            Assert.AreEqual(UpdateProblem.OtherPlatform, updater.Problem);
        }

        // --- Updating ---------------------------------------------------------------------------

        [Test]
        public async Task AnUpdate_SwapsInTheNewFiles_KeepsTheOldOnes_AndLeavesTheRest()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Release("0.2.0", Files("pack 2", core: "core 2"));
            Write(Path.Combine(_game, "a tester's notes.txt"), "mine");
            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            Assert.AreEqual(2, updater.FilesToDownload);
            await updater.Update();

            Assert.AreEqual(UpdateState.Installed, updater.State, updater.Problem.ToString());
            Dictionary<string, string> now = GameFiles();
            Assert.AreEqual("pack 2", now["GolemFactory.pck"]);
            Assert.AreEqual("core 2", now["data_GolemFactory.Godot_windows_x86_64/GolemFactory.Core.dll"]);
            Assert.AreEqual("engine 1", now["GolemFactory.exe"]);
            Assert.AreEqual("mine", now["a tester's notes.txt"], "a file not in the build is left alone");
            Assert.AreEqual("pack 1", File.ReadAllText(Path.Combine(_game, "previous", "GolemFactory.pck")));
            Assert.AreEqual("core 1", File.ReadAllText(Path.Combine(_game, "previous", "data_GolemFactory.Godot_windows_x86_64", "GolemFactory.Core.dll")));
            Assert.IsFalse(File.Exists(Path.Combine(_game, "previous", "GolemFactory.exe")), "only what was replaced is kept");
            Assert.AreEqual(GameVersion.Parse("0.1.0"), updater.PreviousVersion);
            Assert.IsFalse(Directory.Exists(updater.Staging), "the staging is cleared");
            Assert.AreEqual(GameVersion.Parse("0.1.0"), updater.Running, "the running game is still the old one");
            Assert.AreEqual("Version 0.2.0 is installed  ·  Quit and start again to play it", UpdateText.Plate(updater, false));
            Assert.IsFalse(updater.CanCheck, "nothing more until the restart");
            Assert.IsFalse(updater.CanGoBack, "nor going back");

            GameUpdater restarted = Updater("0.2.0");
            await restarted.Check();
            Assert.AreEqual(UpdateState.Current, restarted.State);
            Assert.IsTrue(restarted.CanGoBack);
        }

        [Test]
        public async Task ATesterSeveralVersionsBehind_DownloadsEachFileFromTheReleaseThatHoldsIt()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Release("0.2.0", Files("pack 2"));
            Release("0.3.0", Files("pack 2", core: "core 3"));
            var source = new CountingSource(new FolderReleases(_releases));
            GameUpdater updater = Updater("0.1.0", source);
            await updater.Check();
            Assert.AreEqual(GameVersion.Parse("0.3.0"), updater.Offered);
            await updater.Update();
            Assert.AreEqual(UpdateState.Installed, updater.State, updater.Problem.ToString());
            CollectionAssert.AreEquivalent(new[] { "v0.2.0 GolemFactory.pck", "v0.3.0 GolemFactory.Core.dll" },
                source.Downloads.Select(d => d.Tag + " " + d.Asset.Substring(65)));
            Assert.AreEqual("pack 2", GameFiles()["GolemFactory.pck"]);
            Assert.AreEqual("core 3", GameFiles()["data_GolemFactory.Godot_windows_x86_64/GolemFactory.Core.dll"]);
        }

        [Test]
        public async Task ADamagedFile_IsThrownAway_AndTheFolderIsAsItWas()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            UpdateManifest newer = Release("0.2.0", Files("pack 2", core: "core 2"));
            ManifestFile pack = newer.Find("GolemFactory.pck");
            string asset = Path.Combine(_releases, "v0.2.0", pack.Asset);
            File.WriteAllText(asset, "pack X"); // the same size, other bytes
            Dictionary<string, string> before = GameFiles(withPrevious: true);

            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            await updater.Update();
            Assert.AreEqual(UpdateState.Failed, updater.State);
            Assert.AreEqual(UpdateProblem.Damaged, updater.Problem);
            CollectionAssert.AreEquivalent(before, GameFiles(withPrevious: true), "nothing in the folder changed");
            Assert.AreEqual("The update to 0.2.0 didn't finish: a file arrived damaged  ·  [U] Try again", UpdateText.Plate(updater, false));

            // Mended, the next try downloads only what wasn't already staged and checked.
            File.WriteAllText(asset, "pack 2");
            var source = new CountingSource(new FolderReleases(_releases));
            GameUpdater again = Updater("0.1.0", source);
            await again.Check();
            await again.Update();
            Assert.AreEqual(UpdateState.Installed, again.State);
            Assert.AreEqual("pack 2", GameFiles()["GolemFactory.pck"]);
        }

        [Test]
        public async Task AFileMissingFromTheRelease_FailsTheUpdate_NotTheGame()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            UpdateManifest newer = Release("0.2.0", Files("pack 2"));
            File.Delete(Path.Combine(_releases, "v0.2.0", newer.Find("GolemFactory.pck").Asset));
            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            await updater.Update();
            Assert.AreEqual(UpdateState.Failed, updater.State);
            Assert.IsTrue(updater.CanUpdate, "it can be tried again");
            Assert.AreEqual("pack 1", GameFiles()["GolemFactory.pck"]);
        }

        [Test]
        public async Task AFileThatArrivesLongerThanListed_IsStopped()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            UpdateManifest newer = Release("0.2.0", Files("pack 2"));
            File.WriteAllText(Path.Combine(_releases, "v0.2.0", newer.Find("GolemFactory.pck").Asset), new string('x', 200_000));
            var source = new CountingSource(new FolderReleases(_releases));
            GameUpdater updater = Updater("0.1.0", source);
            await updater.Check();
            await updater.Update();
            Assert.AreEqual(UpdateProblem.Damaged, updater.Problem);
            Assert.LessOrEqual(updater.Downloaded, updater.DownloadSize);
            Assert.LessOrEqual(source.Bytes, 64 * 1024, "stopped at the first piece past its size, not read to the end");
        }

        [Test]
        public async Task ALostConnection_KeepsWhatArrived_ForTheNextTry()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            UpdateManifest newer = Release("0.2.0", Files("pack 2", core: "core 2"));
            var folder = new FolderReleases(_releases);
            var source = new CountingSource(folder) { GoOfflineAfter = 1 };
            GameUpdater updater = Updater("0.1.0", source);
            await updater.Check();
            await updater.Update();
            Assert.AreEqual(UpdateState.Failed, updater.State);
            Assert.AreEqual(UpdateProblem.NoConnection, updater.Problem);
            Assert.AreEqual("pack 1", GameFiles()["GolemFactory.pck"]);

            folder.Offline = false;
            source.GoOfflineAfter = int.MaxValue;
            source.Downloads.Clear();
            await updater.Update();
            Assert.AreEqual(UpdateState.Installed, updater.State, updater.Problem.ToString());
            Assert.AreEqual(1, source.Downloads.Count, "the file that arrived before isn't downloaded again");
            Assert.AreEqual(newer.files.Where(f => f.release == "v0.2.0").Sum(f => f.size), updater.Downloaded);
        }

        [Test]
        public async Task Stopping_ADownload_LeavesTheFolderAsItWas()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Release("0.2.0", Files(new string('p', 600_000)));
            var source = new FolderReleases(_releases) { ChunkDelay = TimeSpan.FromMilliseconds(40) };
            GameUpdater updater = Updater("0.1.0", source);
            await updater.Check();
            Task update = updater.Update();
            Assert.AreEqual(UpdateState.Downloading, updater.State);
            for (int i = 0; i < 200 && updater.Downloaded == 0; i++)
            {
                await Task.Delay(10);
            }
            Assert.Greater(updater.Downloaded, 0);
            StringAssert.StartsWith("Updating to 0.2.0  ·  0.1 MB of 0.6 MB  ·  [U] Stop", UpdateText.Plate(updater, false));
            updater.Cancel();
            await update;
            Assert.AreEqual(UpdateState.Failed, updater.State);
            Assert.AreEqual(UpdateProblem.Cancelled, updater.Problem);
            Assert.IsTrue(updater.CanUpdate);
            Assert.AreEqual("pack 1", GameFiles()["GolemFactory.pck"]);
            Assert.IsFalse(Directory.Exists(updater.Previous));

            // Tried again, it finishes.
            Task again = updater.Update();
            Task done = await Task.WhenAny(again, Task.Delay(TimeSpan.FromSeconds(10)));
            Assert.AreSame(again, done, $"still {updater.State}, {updater.Downloaded} of {updater.DownloadSize}");
            Assert.AreEqual(UpdateState.Installed, updater.State, updater.Problem.ToString());
            Assert.AreEqual(new string('p', 600_000), GameFiles()["GolemFactory.pck"]);
        }

        [Test]
        public async Task AFolderThatCantBeWritten_SaysWhereTheNewVersionIs()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Release("0.2.0", Files("pack 2"));
            File.WriteAllText(Path.Combine(_game, GameUpdater.StagingFolder), "a file where the staging folder goes");
            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            Assert.AreEqual(UpdateState.CantInstall, updater.State);
            Assert.IsFalse(updater.CanUpdate);
            Assert.AreEqual("Version 0.2.0 is ready, but this folder can't be written  ·  It's on the game's Releases page", UpdateText.Plate(updater, false));
        }

        [Test]
        public async Task ASwapThatFailsHalfway_IsUndone_TheVersionBeforeKept()
        {
            if (!OperatingSystem.IsWindows())
            {
                Assert.Ignore("a file held open stops a rename only on Windows");
            }
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Write(Path.Combine(_game, "previous", "GolemFactory.pck"), "pack 0");
            Write(Path.Combine(_game, "previous", GameUpdater.PreviousVersionFile), "0.0.9");
            Release("0.2.0", Files("pack 2", core: "core 2", engine: "engine 2"));
            Dictionary<string, string> before = GameFiles(withPrevious: true);
            GameUpdater updater = Updater("0.1.0");
            await updater.Check();
            Assert.AreEqual(3, updater.FilesToDownload);
            // The last file in the plan held open without sharing: its rename fails after the first two are in.
            using (new FileStream(Path.Combine(_game, "data_GolemFactory.Godot_windows_x86_64", "GolemFactory.Core.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                await updater.Update();
            }
            Assert.AreEqual(UpdateState.Failed, updater.State);
            Assert.AreEqual(UpdateProblem.CantWrite, updater.Problem);
            CollectionAssert.AreEquivalent(before, GameFiles(withPrevious: true), "every move undone, the version before 0.1.0 kept");
        }

        // --- Going back -------------------------------------------------------------------------

        [Test]
        public async Task GoingBack_PutsThePreviousFilesBack_AndTakesAwayWhatTheUpdateAdded()
        {
            Release("0.1.0", Files("pack 1"));
            InstallBuild("0.1.0");
            Dictionary<string, string> newer = Files("pack 2", core: "core 2");
            newer["data_GolemFactory.Godot_windows_x86_64/New.dll"] = "new";
            Release("0.2.0", newer);
            Dictionary<string, string> before = GameFiles();
            GameUpdater first = Updater("0.1.0");
            await first.Check();
            await first.Update();
            Assert.AreEqual("new", GameFiles()["data_GolemFactory.Godot_windows_x86_64/New.dll"]);

            GameUpdater restarted = Updater("0.2.0");
            Assert.IsTrue(restarted.CanGoBack);
            Assert.AreEqual("Go back to 0.1.0", UpdateText.GoBack(restarted.PreviousVersion.Value));
            Assert.AreEqual("A game saved in 0.2.0 might not load in 0.1.0.", UpdateText.GoBackNote(restarted.Running, restarted.PreviousVersion.Value));
            await restarted.GoBack();
            Assert.AreEqual(UpdateState.WentBack, restarted.State, restarted.Problem.ToString());
            CollectionAssert.AreEquivalent(before, GameFiles(), "0.1.0's files, and New.dll gone");
            Assert.IsFalse(Directory.Exists(restarted.Previous));
            Assert.IsNull(restarted.PreviousVersion);
            Assert.AreEqual("Version 0.1.0 is back  ·  Quit and start again to play it", UpdateText.Plate(restarted, false));
            Assert.IsFalse(restarted.CanCheck);

            // Back on 0.1.0, 0.2.0 is offered again.
            GameUpdater older = Updater("0.1.0");
            await older.Check();
            Assert.AreEqual(UpdateState.Available, older.State);
        }

        // --- The setting and the words ----------------------------------------------------------

        [Test]
        public void TheSetting_IsOnUntilTurnedOff_AndKeptAsSuch()
        {
            Assert.IsTrue(new GameSettings().CheckForUpdates);
            Assert.IsTrue(GameSettings.FromPairs(new Dictionary<string, string>()).CheckForUpdates, "an older settings file");
            var off = new GameSettings { CheckForUpdates = false };
            Assert.IsFalse(GameSettings.FromPairs(off.ToPairs()).CheckForUpdates);
            Assert.IsTrue(GameSettings.FromPairs(new GameSettings().ToPairs()).CheckForUpdates);
        }

        [Test]
        public void Sizes_ReadInMegabytes_NeverUnderATenth()
        {
            Assert.AreEqual("0.1 MB", UpdateText.Size(0));
            Assert.AreEqual("0.1 MB", UpdateText.Size(5));
            Assert.AreEqual("2.9 MB", UpdateText.Size(3_040_000));
            Assert.AreEqual("174.0 MB", UpdateText.Size(182_452_224));
        }

        [Test]
        public void ThePlayersText_HasNoPathOrAddress_AndOnlyTheFontsCharacters()
        {
            var texts = new List<string> { UpdateText.NotThisBuild, UpdateText.CheckAtStart, UpdateText.Checking, UpdateText.CheckNow };
            foreach (UpdateProblem problem in Enum.GetValues(typeof(UpdateProblem)))
            {
                texts.Add(UpdateText.Reason(problem));
            }
            foreach (string text in texts)
            {
                StringAssert.DoesNotContain("/", text);
                StringAssert.DoesNotContain("http", text);
                StringAssert.DoesNotContain(".json", text);
                Assert.IsTrue(text.All(c => c >= ' ' && c <= '~' || c == '·'), text);
            }
        }

        /// <summary>A source that notes each download, and can lose its connection after so many.</summary>
        private sealed class CountingSource : IReleaseSource
        {
            private readonly FolderReleases _inner;

            public CountingSource(FolderReleases inner)
            {
                _inner = inner;
            }

            public List<(string Tag, string Asset)> Downloads { get; } = new List<(string, string)>();
            public int GoOfflineAfter { get; set; } = int.MaxValue;

            /// <summary>Every byte the source handed over.</summary>
            public long Bytes { get; private set; }

            public Task<byte[]> ReadLatestAsync(string name, CancellationToken cancel) => _inner.ReadLatestAsync(name, cancel);

            public Task DownloadAsync(string tag, string asset, Stream into, Action<long> read, CancellationToken cancel)
            {
                if (Downloads.Count >= GoOfflineAfter)
                {
                    _inner.Offline = true;
                }
                Downloads.Add((tag, asset));
                return _inner.DownloadAsync(tag, asset, into, n => { Bytes += n; read(n); }, cancel);
            }
        }
    }
}
