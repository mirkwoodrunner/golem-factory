using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GolemFactory.Updates
{
    /// <summary>Where an update is (docs/updates-design.md §3).</summary>
    public enum UpdateState
    {
        /// <summary>Not looked yet.</summary>
        Idle,
        Checking,
        /// <summary>The running version is the newest.</summary>
        Current,
        /// <summary>A newer version is listed, and <see cref="GameUpdater.DownloadSize"/> of it differs from this folder.</summary>
        Available,
        Downloading,
        /// <summary>Swapped in: the next start runs it.</summary>
        Installed,
        /// <summary>The last try failed (<see cref="GameUpdater.Problem"/>); the game folder is as it was.</summary>
        Failed,
        /// <summary>The game's folder can't be written, so it can't update itself.</summary>
        CantInstall,
        /// <summary>The previous version's files are back: the next start runs it.</summary>
        WentBack,
        GoingBack,
    }

    /// <summary>Why a check or an update didn't finish, as the player is told it (<see cref="UpdateText.Reason"/>).</summary>
    public enum UpdateProblem
    {
        None,
        NoConnection,
        NoRelease,
        NotSigned,
        Damaged,
        OtherPlatform,
        CantWrite,
        Cancelled,
    }

    /// <summary>
    /// Checks for a newer release, downloads the files that differ from the game's folder, and swaps them in, all or nothing
    /// (docs/updates-design.md §0, §3). Every file is checked against a manifest the game's key signed before anything in
    /// the folder changes. The work runs on worker threads; a node reads <see cref="State"/> and the rest each frame, and
    /// redraws when <see cref="Version"/> changes. Saves aren't in the game's folder, so an update never touches them.
    /// </summary>
    public sealed class GameUpdater
    {
        public const string StagingFolder = "update-staging";
        public const string PreviousFolder = "previous";
        public const string PreviousVersionFile = "version.txt";

        /// <summary>In <see cref="PreviousFolder"/>: the files the update added, with nothing of the version before in their place.</summary>
        public const string AddedFile = "added.txt";

        private readonly object _lock = new object();
        private readonly IReleaseSource _source;
        private readonly string _publicKey;
        private CancellationTokenSource _cancel;
        private UpdateManifest _manifest;
        private List<ManifestFile> _plan = new List<ManifestFile>();
        private long _downloaded;

        public GameUpdater(string gameFolder, string platform, GameVersion running, string publicKey, IReleaseSource source)
        {
            GameFolder = gameFolder;
            Platform = platform;
            Running = running;
            _publicKey = publicKey;
            _source = source;
        }

        public string GameFolder { get; }
        public string Platform { get; }

        /// <summary>The version that's running: an update changes the folder, never the running game.</summary>
        public GameVersion Running { get; }

        public UpdateState State { get; private set; } = UpdateState.Idle;
        public UpdateProblem Problem { get; private set; }

        /// <summary>Bumped on every change a node shows.</summary>
        public int Version { get; private set; }

        /// <summary>The newer version listed, or the one gone back to.</summary>
        public GameVersion Offered { get; private set; }

        /// <summary>The bytes an update downloads: only the files that differ.</summary>
        public long DownloadSize { get; private set; }

        public long Downloaded => Interlocked.Read(ref _downloaded);

        /// <summary>How many of the build's files differ, and so are downloaded.</summary>
        public int FilesToDownload { get; private set; }

        /// <summary>Whether the last check was the player's own, not the one at the start.</summary>
        public bool CheckedByHand { get; private set; }

        public string Staging => Path.Combine(GameFolder, StagingFolder);
        public string Previous => Path.Combine(GameFolder, PreviousFolder);

        /// <summary>The version an update replaced, while its files are kept to go back to; null otherwise.</summary>
        public GameVersion? PreviousVersion
        {
            get
            {
                try
                {
                    string file = Path.Combine(Previous, PreviousVersionFile);
                    return File.Exists(file) && GameVersion.TryParse(File.ReadAllText(file), out GameVersion v) ? v : null;
                }
                catch (IOException)
                {
                    return null;
                }
            }
        }

        public bool Busy => State == UpdateState.Checking || State == UpdateState.Downloading || State == UpdateState.GoingBack;

        /// <summary>Whether <see cref="Check"/> may start: not while busy, nor once an install or a going back waits for a restart.</summary>
        public bool CanCheck => !Busy && State != UpdateState.Installed && State != UpdateState.WentBack;

        public bool CanUpdate => State == UpdateState.Available || (State == UpdateState.Failed && _manifest != null && Problem != UpdateProblem.NotSigned
                                                                    && Problem != UpdateProblem.OtherPlatform);

        public bool CanGoBack => !Busy && State != UpdateState.Installed && State != UpdateState.WentBack && PreviousVersion.HasValue;

        // --- Checking ---------------------------------------------------------------------------

        /// <summary>Reads the latest release's manifest and, when it's newer, plans what differs. Never throws.</summary>
        public Task Check(bool byHand = false)
        {
            lock (_lock)
            {
                if (!CanCheck)
                {
                    return Task.CompletedTask;
                }
                CheckedByHand = byHand;
                Set(UpdateState.Checking, UpdateProblem.None);
                _cancel = new CancellationTokenSource();
            }
            CancellationToken cancel = _cancel.Token;
            return Task.Run(async () =>
            {
                try
                {
                    byte[] json = await _source.ReadLatestAsync(UpdateManifest.FileName(Platform), cancel).ConfigureAwait(false);
                    byte[] signature = await _source.ReadLatestAsync(UpdateManifest.SignatureName(Platform), cancel).ConfigureAwait(false);
                    if (!ReleaseSigning.Verify(json, Encoding.UTF8.GetString(signature), _publicKey))
                    {
                        Fail(UpdateProblem.NotSigned);
                        return;
                    }
                    UpdateManifest manifest = UpdateManifest.FromJson(Encoding.UTF8.GetString(json));
                    if (manifest.platform != Platform)
                    {
                        Fail(UpdateProblem.OtherPlatform);
                        return;
                    }
                    if (manifest.Version <= Running)
                    {
                        lock (_lock)
                        {
                            _manifest = null;
                            Offered = manifest.Version;
                            Set(UpdateState.Current, UpdateProblem.None);
                        }
                        return;
                    }
                    List<ManifestFile> plan = Plan(manifest, GameFolder, cancel);
                    lock (_lock)
                    {
                        _manifest = manifest;
                        _plan = plan;
                        Offered = manifest.Version;
                        DownloadSize = plan.Sum(f => f.size);
                        FilesToDownload = plan.Count;
                        Interlocked.Exchange(ref _downloaded, 0);
                        Set(CanWrite(GameFolder) ? UpdateState.Available : UpdateState.CantInstall, UpdateProblem.None);
                    }
                }
                catch (Exception failure)
                {
                    Fail(Classify(failure, cancel));
                }
            });
        }

        /// <summary>The manifest's files that this folder doesn't hold as listed: missing, another size, or other bytes.</summary>
        public static List<ManifestFile> Plan(UpdateManifest manifest, string gameFolder, CancellationToken cancel = default)
        {
            var plan = new List<ManifestFile>();
            foreach (ManifestFile file in manifest.files)
            {
                cancel.ThrowIfCancellationRequested();
                string here = Path.Combine(gameFolder, file.path);
                if (!File.Exists(here) || new FileInfo(here).Length != file.size || ManifestFile.Checksum(here) != file.sha256)
                {
                    plan.Add(file);
                }
            }
            return plan;
        }

        /// <summary>Whether a file can be made in <paramref name="folder"/>: Program Files and a read-only card can't.</summary>
        public static bool CanWrite(string folder)
        {
            try
            {
                string probe = Path.Combine(folder, StagingFolder, "probe-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.GetDirectoryName(probe));
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // --- Updating ---------------------------------------------------------------------------

        /// <summary>Downloads what differs, checks it, and swaps it in. Never throws: a failure leaves the folder as it was.</summary>
        public Task Update()
        {
            UpdateManifest manifest;
            List<ManifestFile> plan;
            lock (_lock)
            {
                if (!CanUpdate)
                {
                    return Task.CompletedTask;
                }
                manifest = _manifest;
                plan = _plan;
                Interlocked.Exchange(ref _downloaded, 0);
                Set(UpdateState.Downloading, UpdateProblem.None);
                _cancel = new CancellationTokenSource();
            }
            CancellationToken cancel = _cancel.Token;
            return Task.Run(async () =>
            {
                try
                {
                    string staged = Path.Combine(Staging, manifest.version);
                    foreach (ManifestFile file in plan)
                    {
                        await Fetch(file, Path.Combine(staged, file.path), cancel).ConfigureAwait(false);
                    }
                    cancel.ThrowIfCancellationRequested();
                    Install(manifest, plan, staged);
                    TryDelete(Staging);
                    lock (_lock)
                    {
                        Set(UpdateState.Installed, UpdateProblem.None);
                    }
                }
                catch (Exception failure)
                {
                    Fail(Classify(failure, cancel));
                }
            });
        }

        /// <summary>Stops a check or a download; what was staged and checked is kept for the next try.</summary>
        public void Cancel()
        {
            lock (_lock)
            {
                if (Busy)
                {
                    _cancel?.Cancel();
                }
            }
        }

        // A file already staged and whole is kept: a try after a lost connection downloads only the rest.
        private async Task Fetch(ManifestFile file, string staged, CancellationToken cancel)
        {
            if (File.Exists(staged) && new FileInfo(staged).Length == file.size && ManifestFile.Checksum(staged) == file.sha256)
            {
                Interlocked.Add(ref _downloaded, file.size);
                Bump();
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(staged));
            string part = staged + ".part";
            long got = 0;
            try
            {
                using (var into = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    await _source.DownloadAsync(file.release, file.Asset, into, read =>
                    {
                        got += read;
                        if (got > file.size)
                        {
                            throw new InvalidDataException("more arrived than " + file.path + " is");
                        }
                        Interlocked.Add(ref _downloaded, read);
                        Bump();
                    }, cancel).ConfigureAwait(false);
                }
                if (new FileInfo(part).Length != file.size || ManifestFile.Checksum(part) != file.sha256)
                {
                    throw new InvalidDataException(file.path + " arrived damaged");
                }
                File.Move(part, staged, overwrite: true);
            }
            catch (ReleaseUnavailableException missing) when (missing.Status == 404)
            {
                // The manifest lists it, so the release is broken rather than absent.
                Interlocked.Add(ref _downloaded, -got);
                TryDeleteFile(part);
                throw new InvalidDataException(file.path + " is missing from release " + file.release, missing);
            }
            catch
            {
                Interlocked.Add(ref _downloaded, -got);
                TryDeleteFile(part);
                throw;
            }
        }

        /// <summary>
        /// Swaps the staged files in: each old one into <see cref="PreviousFolder"/>, each new one into its place. Renaming
        /// works while the game runs, on Linux and on Windows (measured, §8). If any move fails, every one made is undone
        /// and the folder is as it was, the previous version's files included.
        /// </summary>
        private void Install(UpdateManifest manifest, List<ManifestFile> plan, string staged)
        {
            // The version before last goes, but only once this one is in: until then it waits beside the staging.
            string before = Path.Combine(Staging, "previous-before");
            TryDelete(before);
            if (Directory.Exists(Previous))
            {
                Directory.Move(Previous, before);
            }
            var done = new List<(string Target, string Kept)>();
            var added = new List<string>();
            try
            {
                Directory.CreateDirectory(Previous);
                foreach (ManifestFile file in plan)
                {
                    string target = Path.Combine(GameFolder, file.path);
                    string kept = Path.Combine(Previous, file.path);
                    string fresh = Path.Combine(staged, file.path);
                    if (File.Exists(target))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(kept));
                        File.Move(target, kept);
                        done.Add((target, kept));
                    }
                    else
                    {
                        done.Add((target, null));
                        added.Add(file.path);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Move(fresh, target);
                    if (file.exec && !OperatingSystem.IsWindows())
                    {
                        File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    }
                }
                File.WriteAllText(Path.Combine(Previous, AddedFile), string.Join("\n", added));
                File.WriteAllText(Path.Combine(Previous, PreviousVersionFile), Running.ToString());
            }
            catch
            {
                for (int i = done.Count - 1; i >= 0; i--)
                {
                    (string target, string kept) = done[i];
                    if (File.Exists(target) && (kept == null || File.Exists(kept)))
                    {
                        File.Delete(target);
                    }
                    if (kept != null && File.Exists(kept))
                    {
                        File.Move(kept, target);
                    }
                }
                TryDelete(Previous);
                if (Directory.Exists(before))
                {
                    Directory.Move(before, Previous);
                }
                throw;
            }
            TryDelete(before);
        }

        // --- Going back -------------------------------------------------------------------------

        /// <summary>
        /// Puts the previous version's files back, and takes away the files the update added. Never throws: a failure puts
        /// every file moved back where it was.
        /// </summary>
        public Task GoBack()
        {
            GameVersion back;
            lock (_lock)
            {
                if (!CanGoBack)
                {
                    return Task.CompletedTask;
                }
                back = PreviousVersion.Value;
                Set(UpdateState.GoingBack, UpdateProblem.None);
            }
            return Task.Run(() =>
            {
                string undo = Path.Combine(Staging, "undo");
                var done = new List<(string Target, string Newer, string Kept)>();
                try
                {
                    TryDelete(undo);
                    Directory.CreateDirectory(undo);
                    string addedList = Path.Combine(Previous, AddedFile);
                    IEnumerable<string> added = File.Exists(addedList)
                        ? File.ReadAllLines(addedList).Where(l => l.Length > 0 && ManifestFile.IsSafePath(l))
                        : Enumerable.Empty<string>();
                    var kept = Directory.EnumerateFiles(Previous, "*", SearchOption.AllDirectories)
                        .Select(f => Path.GetRelativePath(Previous, f).Replace('\\', '/'))
                        .Where(p => p != PreviousVersionFile && p != AddedFile).ToList();
                    foreach (string path in kept.Concat(added))
                    {
                        string target = Path.Combine(GameFolder, path);
                        string newer = Path.Combine(undo, path);
                        string old = kept.Contains(path) ? Path.Combine(Previous, path) : null;
                        if (File.Exists(target))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(newer));
                            File.Move(target, newer);
                        }
                        done.Add((target, File.Exists(newer) ? newer : null, old));
                        if (old != null)
                        {
                            File.Move(old, target);
                        }
                    }
                }
                catch (Exception failure)
                {
                    for (int i = done.Count - 1; i >= 0; i--)
                    {
                        (string target, string newer, string old) = done[i];
                        if (old != null && File.Exists(target) && !File.Exists(old))
                        {
                            File.Move(target, old);
                        }
                        if (newer != null && File.Exists(newer))
                        {
                            File.Move(newer, target);
                        }
                    }
                    Fail(Classify(failure, CancellationToken.None));
                    return;
                }
                TryDelete(Previous);
                TryDelete(Staging);
                lock (_lock)
                {
                    Offered = back;
                    Set(UpdateState.WentBack, UpdateProblem.None);
                }
            });
        }

        // --- The rest ---------------------------------------------------------------------------

        private static UpdateProblem Classify(Exception failure, CancellationToken cancel)
        {
            if (failure is OperationCanceledException && cancel.IsCancellationRequested)
            {
                return UpdateProblem.Cancelled;
            }
            return failure switch
            {
                ReleaseUnavailableException { Status: 404 } => UpdateProblem.NoRelease,
                ReleaseUnavailableException => UpdateProblem.NoConnection,
                HttpRequestException => UpdateProblem.NoConnection,
                OperationCanceledException => UpdateProblem.NoConnection, // a stall: nothing arrived in time
                FormatException => UpdateProblem.Damaged,
                InvalidDataException => UpdateProblem.Damaged,
                UnauthorizedAccessException => UpdateProblem.CantWrite,
                IOException => UpdateProblem.CantWrite,
                _ => UpdateProblem.Damaged,
            };
        }

        private void Fail(UpdateProblem problem)
        {
            lock (_lock)
            {
                Set(UpdateState.Failed, problem);
            }
        }

        private void Set(UpdateState state, UpdateProblem problem)
        {
            State = state;
            Problem = problem;
            Version++;
        }

        private void Bump()
        {
            lock (_lock)
            {
                Version++;
            }
        }

        private static void TryDelete(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                // Left for the next update to clear: nothing runs from the staging folder.
            }
        }

        private static void TryDeleteFile(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
            }
        }
    }
}
