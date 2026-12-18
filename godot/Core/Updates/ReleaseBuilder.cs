using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace GolemFactory.Updates
{
    /// <summary>
    /// What the release tool does with an exported build (docs/updates-design.md §2): describe its files in a manifest,
    /// pick the ones no earlier release holds, and zip the whole build for a first install. Plain files only, so tests run
    /// it on a folder of their own.
    /// </summary>
    public static class ReleaseBuilder
    {
        /// <summary>The export script's own logs, which aren't part of the game.</summary>
        public static readonly IReadOnlyList<string> Skipped = new[] { "export.log", "export.log.err" };

        /// <summary>The Linux binary's suffix: the file marked executable.</summary>
        public const string LinuxBinarySuffix = ".x86_64";

        /// <summary>
        /// The manifest of the build in <paramref name="buildFolder"/> as release <paramref name="version"/>. A file with the
        /// same path and bytes as in <paramref name="previous"/> keeps the release that holds it; every other is this one's.
        /// </summary>
        public static UpdateManifest Describe(string buildFolder, GameVersion version, string platform, UpdateManifest previous = null)
        {
            if (!Directory.Exists(buildFolder))
            {
                throw new DirectoryNotFoundException("no build at " + buildFolder);
            }
            var manifest = new UpdateManifest { version = version.ToString(), platform = platform, tag = version.Tag };
            foreach (string file in Directory.EnumerateFiles(buildFolder, "*", SearchOption.AllDirectories))
            {
                string path = Path.GetRelativePath(buildFolder, file).Replace('\\', '/');
                if (!path.Contains("/") && Skipped.Contains(path))
                {
                    continue;
                }
                string sha = ManifestFile.Checksum(file);
                ManifestFile before = previous?.Find(path);
                manifest.files.Add(new ManifestFile
                {
                    path = path,
                    size = new FileInfo(file).Length,
                    sha256 = sha,
                    exec = platform == UpdateManifest.Linux && !path.Contains("/") && path.EndsWith(LinuxBinarySuffix, StringComparison.Ordinal),
                    release = before != null && before.sha256 == sha ? before.release : version.Tag,
                });
            }
            manifest.files.Sort((a, b) => string.CompareOrdinal(a.path, b.path));
            if (manifest.files.Count == 0)
            {
                throw new InvalidOperationException("the build at " + buildFolder + " has no files");
            }
            return manifest;
        }

        /// <summary>The files this release uploads: those no earlier release holds, one for each content.</summary>
        public static List<ManifestFile> NewFiles(UpdateManifest manifest)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            return manifest.files.Where(f => f.release == manifest.tag && seen.Add(f.Asset)).ToList();
        }

        /// <summary>Copies the new files into <paramref name="assetFolder"/> under their release names; returns how many.</summary>
        public static int CopyAssets(string buildFolder, UpdateManifest manifest, string assetFolder)
        {
            Directory.CreateDirectory(assetFolder);
            List<ManifestFile> fresh = NewFiles(manifest);
            foreach (ManifestFile file in fresh)
            {
                File.Copy(Path.Combine(buildFolder, file.path), Path.Combine(assetFolder, file.Asset), overwrite: true);
            }
            return fresh.Count;
        }

        /// <summary>
        /// The whole build in a zip for a first install, inside a folder named <paramref name="topFolder"/>. The Linux
        /// binary keeps its executable mode, so it starts after unzipping on the Deck.
        /// </summary>
        public static void Zip(string buildFolder, UpdateManifest manifest, string zipPath, string topFolder = "GolemFactory")
        {
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }
            using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (ManifestFile file in manifest.files)
                {
                    ZipArchiveEntry entry = zip.CreateEntryFromFile(Path.Combine(buildFolder, file.path), topFolder + "/" + file.path,
                        CompressionLevel.Optimal);
                    // The high 16 bits are the Unix mode: a regular file, rwxr-xr-x or rw-r--r--.
                    entry.ExternalAttributes = (file.exec ? 0x81ED : 0x81A4) << 16;
                }
            }
            MarkMadeOnUnix(zipPath);
        }

        /// <summary>The host byte of "version made by" for Unix, in the zip format (APPNOTE 4.4.2).</summary>
        public const byte UnixHost = 3;

        /// <summary>
        /// Marks every entry of the zip as made on Unix. .NET on Windows marks them made on Windows, and libarchive (the
        /// Deck's file manager) and unzip then ignore the Unix mode, so the binary would unzip without its executable bit.
        /// Rewrites one byte of each central directory header in place; the data and its checksums are untouched.
        /// </summary>
        public static void MarkMadeOnUnix(string zipPath)
        {
            using FileStream stream = new FileStream(zipPath, FileMode.Open, FileAccess.ReadWrite);
            (long directory, int entries) = CentralDirectory(stream);
            var header = new byte[46];
            long at = directory;
            for (int i = 0; i < entries; i++)
            {
                stream.Position = at;
                stream.ReadExactly(header, 0, header.Length);
                if (BitConverter.ToUInt32(header, 0) != 0x02014b50)
                {
                    throw new InvalidDataException("no central directory header where one should be in " + zipPath);
                }
                stream.Position = at + 5;
                stream.WriteByte(UnixHost);
                at += 46 + BitConverter.ToUInt16(header, 28) + BitConverter.ToUInt16(header, 30) + BitConverter.ToUInt16(header, 32);
            }
        }

        /// <summary>The host byte of each entry's "version made by", read from the zip's central directory.</summary>
        public static List<byte> MadeOnHosts(string zipPath)
        {
            using FileStream stream = File.OpenRead(zipPath);
            (long directory, int entries) = CentralDirectory(stream);
            var hosts = new List<byte>();
            var header = new byte[46];
            long at = directory;
            for (int i = 0; i < entries; i++)
            {
                stream.Position = at;
                stream.ReadExactly(header, 0, header.Length);
                hosts.Add(header[5]);
                at += 46 + BitConverter.ToUInt16(header, 28) + BitConverter.ToUInt16(header, 30) + BitConverter.ToUInt16(header, 32);
            }
            return hosts;
        }

        // The end of central directory record: the last 22 bytes when the zip has no comment, as ours never does.
        private static (long Directory, int Entries) CentralDirectory(FileStream stream)
        {
            var end = new byte[22];
            stream.Position = stream.Length - end.Length;
            stream.ReadExactly(end, 0, end.Length);
            if (BitConverter.ToUInt32(end, 0) != 0x06054b50)
            {
                throw new InvalidDataException("the zip has a comment or isn't one");
            }
            uint directory = BitConverter.ToUInt32(end, 16);
            ushort entries = BitConverter.ToUInt16(end, 10);
            if (directory == 0xFFFFFFFF || entries == 0xFFFF)
            {
                throw new InvalidDataException("a zip64 archive: more than a build should ever hold");
            }
            return (directory, entries);
        }
    }
}
