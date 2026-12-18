using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GolemFactory.Updates
{
    /// <summary>
    /// Where releases are read from (docs/updates-design.md §3): the latest release's manifest and signature, and any
    /// release's file by its tag and name. The game reads GitHub; tests and scenarios read a folder, so they never reach
    /// the network (§0.5).
    /// </summary>
    public interface IReleaseSource
    {
        /// <summary>A small file of the latest release, such as its manifest. Throws on a failure.</summary>
        Task<byte[]> ReadLatestAsync(string name, CancellationToken cancel);

        /// <summary>
        /// Writes the release <paramref name="tag"/>'s file <paramref name="asset"/> into <paramref name="into"/>, calling
        /// <paramref name="read"/> with each chunk's size. Throws on a failure.
        /// </summary>
        Task DownloadAsync(string tag, string asset, Stream into, Action<long> read, CancellationToken cancel);
    }

    /// <summary>
    /// The repo's GitHub Releases, over HTTPS. The User-Agent is the game's own generic name: nothing about the player is sent.
    /// </summary>
    public sealed class GitHubReleases : IReleaseSource
    {
        public const string Repo = "mirkwoodrunner/golem-factory";
        public const string UserAgent = "GolemFactory-Updater";

        /// <summary>A manifest larger than this isn't one: it isn't read whole into memory.</summary>
        public const int MaxSmallFile = 1 << 20;

        /// <summary>How long a read may wait with nothing arriving before the connection counts as lost.</summary>
        public static readonly TimeSpan Stall = TimeSpan.FromSeconds(30);

        private static readonly HttpClient Http = MakeClient();

        private static HttpClient MakeClient()
        {
            // The timeout is per read (Stall), not per file: a large file on a slow line still arrives.
            var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 })
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
            return client;
        }

        public static string LatestUrl(string name) => $"https://github.com/{Repo}/releases/latest/download/{name}";

        public static string FileUrl(string tag, string asset) => $"https://github.com/{Repo}/releases/download/{tag}/{asset}";

        public async Task<byte[]> ReadLatestAsync(string name, CancellationToken cancel)
        {
            using var memory = new MemoryStream();
            await Fetch(LatestUrl(name), memory, null, MaxSmallFile, cancel).ConfigureAwait(false);
            return memory.ToArray();
        }

        public Task DownloadAsync(string tag, string asset, Stream into, Action<long> read, CancellationToken cancel) =>
            Fetch(FileUrl(tag, asset), into, read, long.MaxValue, cancel);

        private static async Task Fetch(string url, Stream into, Action<long> read, long limit, CancellationToken cancel)
        {
            using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            stalled.CancelAfter(Stall);
            using HttpResponseMessage response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stalled.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new ReleaseUnavailableException((int)response.StatusCode);
            }
            using Stream body = await response.Content.ReadAsStreamAsync(stalled.Token).ConfigureAwait(false);
            await ReleaseCopy.Copy(body, into, read, limit, stalled, cancel).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Releases in a folder, as tests and the <c>updates</c> scenario lay them out: one folder for each tag, named by it
    /// ("v0.2.0"), holding what its release uploaded. The latest is the newest tag. <see cref="ChunkDelay"/> slows a
    /// download, so a scenario sees it under way.
    /// </summary>
    public sealed class FolderReleases : IReleaseSource
    {
        public FolderReleases(string root)
        {
            Root = root;
        }

        public string Root { get; }

        /// <summary>A pause after each 64 KB, to slow a download down.</summary>
        public TimeSpan ChunkDelay { get; set; } = TimeSpan.Zero;

        /// <summary>Set, every read fails as a lost connection does.</summary>
        public bool Offline { get; set; }

        public string LatestTag =>
            Directory.Exists(Root)
                ? Directory.GetDirectories(Root).Select(Path.GetFileName)
                    .Where(name => GameVersion.TryParse(name, out _)).OrderByDescending(GameVersion.Parse).FirstOrDefault()
                : null;

        public async Task<byte[]> ReadLatestAsync(string name, CancellationToken cancel)
        {
            Refuse();
            string tag = LatestTag ?? throw new ReleaseUnavailableException(404);
            string file = Path.Combine(Root, tag, name);
            if (!File.Exists(file))
            {
                throw new ReleaseUnavailableException(404);
            }
            return await File.ReadAllBytesAsync(file, cancel).ConfigureAwait(false);
        }

        public async Task DownloadAsync(string tag, string asset, Stream into, Action<long> read, CancellationToken cancel)
        {
            Refuse();
            string file = Path.Combine(Root, tag, asset);
            if (!File.Exists(file))
            {
                throw new ReleaseUnavailableException(404);
            }
            using FileStream body = File.OpenRead(file);
            var buffer = new byte[64 * 1024];
            int got;
            while ((got = await body.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
            {
                await into.WriteAsync(buffer.AsMemory(0, got), cancel).ConfigureAwait(false);
                read?.Invoke(got);
                if (ChunkDelay > TimeSpan.Zero)
                {
                    await Task.Delay(ChunkDelay, cancel).ConfigureAwait(false);
                }
                Refuse();
            }
        }

        private void Refuse()
        {
            if (Offline)
            {
                throw new HttpRequestException("offline");
            }
        }
    }

    /// <summary>A release or file that the source answered for with an error, such as 404 for no release yet.</summary>
    public sealed class ReleaseUnavailableException : Exception
    {
        public ReleaseUnavailableException(int status) : base("the release answered " + status)
        {
            Status = status;
        }

        public int Status { get; }
    }

    internal static class ReleaseCopy
    {
        /// <summary>Copies with a stall timer that restarts on each chunk, and refuses more than <paramref name="limit"/> bytes.</summary>
        public static async Task Copy(Stream from, Stream into, Action<long> read, long limit, CancellationTokenSource stalled, CancellationToken cancel)
        {
            var buffer = new byte[64 * 1024];
            long total = 0;
            while (true)
            {
                stalled.CancelAfter(GitHubReleases.Stall);
                int got = await from.ReadAsync(buffer, stalled.Token).ConfigureAwait(false);
                if (got == 0)
                {
                    return;
                }
                total += got;
                if (total > limit)
                {
                    throw new InvalidDataException("more arrived than the file can be");
                }
                await into.WriteAsync(buffer.AsMemory(0, got), cancel).ConfigureAwait(false);
                read?.Invoke(got);
            }
        }
    }
}
