using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GolemFactory.Updates
{
    /// <summary>
    /// The list of a build's files that a release publishes (docs/updates-design.md §2): the version, the platform, and
    /// each file with its size and checksum. The game compares it with its own folder to download only what differs, and
    /// trusts it only with its signature (<see cref="ReleaseSigning"/>). Fields, named as the JSON names them.
    /// </summary>
    [Serializable]
    public sealed class UpdateManifest
    {
        public const string Linux = "linux";
        public const string Windows = "windows";

        public string version;
        public string platform;

        /// <summary>The release that published this list: "v0.4.1".</summary>
        public string tag;

        public List<ManifestFile> files = new List<ManifestFile>();

        /// <summary>The manifest's file on a release: "manifest-linux.json".</summary>
        public static string FileName(string platform) => "manifest-" + platform + ".json";

        /// <summary>Its signature's file: "manifest-linux.json.sig".</summary>
        public static string SignatureName(string platform) => FileName(platform) + ".sig";

        // Computed, so never written: a "Version" beside "version" is one key twice to PowerShell's ConvertFrom-Json.
        [JsonIgnore]
        public GameVersion Version => GameVersion.Parse(version);

        [JsonIgnore]
        public long TotalSize
        {
            get
            {
                long total = 0;
                foreach (ManifestFile file in files)
                {
                    total += file.size;
                }
                return total;
            }
        }

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };

        public string ToJson() => JsonSerializer.Serialize(this, Options);

        /// <summary>
        /// Reads a manifest, or throws <see cref="FormatException"/> for one that's not whole: every file needs a safe
        /// relative path, a size, a checksum and the release that holds it.
        /// </summary>
        public static UpdateManifest FromJson(string json)
        {
            UpdateManifest manifest;
            try
            {
                manifest = JsonSerializer.Deserialize<UpdateManifest>(json, Options);
            }
            catch (JsonException failure)
            {
                throw new FormatException("the manifest isn't JSON: " + failure.Message, failure);
            }
            if (manifest == null || !GameVersion.TryParse(manifest.version, out _) || string.IsNullOrEmpty(manifest.platform)
                || manifest.files == null || manifest.files.Count == 0)
            {
                throw new FormatException("the manifest has no version, platform or files");
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ManifestFile file in manifest.files)
            {
                if (file == null || !ManifestFile.IsSafePath(file.path) || file.size < 0 || !ManifestFile.IsChecksum(file.sha256)
                    || !GameVersion.TryParse(file.release, out _) || !seen.Add(file.path))
                {
                    throw new FormatException("a file in the manifest isn't whole: " + file?.path);
                }
            }
            return manifest;
        }

        /// <summary>The file at <paramref name="path"/>, or null.</summary>
        public ManifestFile Find(string path) => files.Find(f => string.Equals(f.path, path, StringComparison.Ordinal));
    }

    /// <summary>One file of a build: where it goes, its size and checksum, and which release holds it.</summary>
    [Serializable]
    public sealed class ManifestFile
    {
        /// <summary>Relative to the game's folder, with forward slashes: "data_GolemFactory.Godot_linuxbsd_x86_64/GolemFactory.Core.dll".</summary>
        public string path;

        public long size;

        /// <summary>SHA-256, as 64 lowercase hex digits.</summary>
        public string sha256;

        /// <summary>Marked executable on Linux: the game's own binary.</summary>
        public bool exec;

        /// <summary>
        /// The tag of the release that uploaded it: the first release with this content. A file that hasn't changed isn't
        /// uploaded again, so each release uploads only what's new.
        /// </summary>
        public string release;

        /// <summary>
        /// Its name on the release, flat and unique to its content: "&lt;sha256&gt;-GolemFactory.pck". Two releases, or two
        /// folders, with the same bytes share one.
        /// </summary>
        [JsonIgnore]
        public string Asset => sha256 + "-" + Path.GetFileName(path);

        /// <summary>A relative path that stays in the game's folder: no rooted path, no "..", no empty part, no backslash.</summary>
        public static bool IsSafePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.StartsWith("/", StringComparison.Ordinal) || path.Contains("\\") || path.Contains(":"))
            {
                return false;
            }
            foreach (string part in path.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == "..")
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsChecksum(string hex)
        {
            if (hex == null || hex.Length != 64)
            {
                return false;
            }
            foreach (char c in hex)
            {
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f'))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>A file's SHA-256, as 64 lowercase hex digits.</summary>
        public static string Checksum(string file)
        {
            using FileStream stream = File.OpenRead(file);
            using SHA256 sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
        }
    }
}
