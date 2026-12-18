using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using GolemFactory.Updates;

namespace GolemFactory.Tests.Updates
{
    /// <summary>Versions, manifests, signatures and the release's zip (docs/updates-design.md §1, §2).</summary>
    public class ReleaseTests
    {
        private string _folder;

        [SetUp]
        public void MakeFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "gf-release-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        // --- Versions ---------------------------------------------------------------------------

        [Test]
        public void Versions_CompareAsNumbers()
        {
            Assert.IsTrue(GameVersion.Parse("0.10.0") > GameVersion.Parse("0.9.3"), "not as text");
            Assert.IsTrue(GameVersion.Parse("1.0.0") > GameVersion.Parse("0.99.99"));
            Assert.IsTrue(GameVersion.Parse("0.4.2") > GameVersion.Parse("0.4.1"));
            Assert.IsFalse(GameVersion.Parse("0.4.1") > GameVersion.Parse("0.4.1"));
            Assert.AreEqual(GameVersion.Parse("v0.4.1"), GameVersion.Parse("0.4.1"), "a tag reads as its version");
            Assert.AreEqual("v0.4.1", GameVersion.Parse("0.4.1").Tag);
            Assert.AreEqual("0.4.1", GameVersion.Parse(" 0.4.1 ").ToString());
        }

        [Test]
        public void WhatIsntAVersion_IsRefused()
        {
            foreach (string text in new[] { null, "", "0.4", "0.4.1.2", "0.-1.2", "a.b.c", "0.4.x", "1..2", "+1.2.3", "0.4.1-beta", "1234567890.0.0" })
            {
                Assert.IsFalse(GameVersion.TryParse(text, out _), $"'{text}'");
            }
            Assert.Throws<FormatException>(() => GameVersion.Parse("0.4"));
        }

        // --- The manifest -----------------------------------------------------------------------

        [Test]
        public void ABuild_IsDescribed_EveryFileWithItsSizeAndChecksum_ButTheExportsLogs()
        {
            Write("GolemFactory.x86_64", "engine");
            Write("GolemFactory.pck", "pack");
            Write("data_GolemFactory.Godot_linuxbsd_x86_64/GolemFactory.Core.dll", "core");
            Write("export.log", "a log");
            Write("export.log.err", "");

            UpdateManifest manifest = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.0"), UpdateManifest.Linux);
            CollectionAssert.AreEqual(new[] { "GolemFactory.pck", "GolemFactory.x86_64", "data_GolemFactory.Godot_linuxbsd_x86_64/GolemFactory.Core.dll" },
                manifest.files.Select(f => f.path), "sorted, with forward slashes, and no logs");
            ManifestFile pack = manifest.Find("GolemFactory.pck");
            Assert.AreEqual(4, pack.size);
            Assert.AreEqual("8f4cf4d12a2c4b5f5ec43462ffb6ff5f6e3b98d0c6f2ff2eb0b04e2d5e2fe0da".Length, pack.sha256.Length);
            Assert.AreEqual(ManifestFile.Checksum(Path.Combine(_folder, "GolemFactory.pck")), pack.sha256);
            Assert.IsTrue(manifest.Find("GolemFactory.x86_64").exec, "the Linux binary");
            Assert.IsFalse(pack.exec);
            Assert.IsTrue(manifest.files.All(f => f.release == "v0.1.0"), "a first release holds every file");
            Assert.AreEqual("0.1.0", manifest.version);
            Assert.AreEqual(4 + 6 + 4, manifest.TotalSize);

            UpdateManifest windows = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.0"), UpdateManifest.Windows);
            Assert.IsFalse(windows.files.Any(f => f.exec), "Windows has no executable mode");
        }

        [Test]
        public void AFileThatHasntChanged_StaysWithTheReleaseThatHoldsIt()
        {
            Write("GolemFactory.x86_64", "engine");
            Write("GolemFactory.pck", "pack 1");
            UpdateManifest first = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.0"), UpdateManifest.Linux);
            Write("GolemFactory.pck", "pack 2");
            UpdateManifest second = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.1"), UpdateManifest.Linux, first);
            Assert.AreEqual("v0.1.0", second.Find("GolemFactory.x86_64").release, "the engine is the first release's");
            Assert.AreEqual("v0.1.1", second.Find("GolemFactory.pck").release);
            CollectionAssert.AreEqual(new[] { "GolemFactory.pck" }, ReleaseBuilder.NewFiles(second).Select(f => f.path), "only the pack is uploaded again");

            Write("GolemFactory.pck", "pack 1");
            UpdateManifest third = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.2"), UpdateManifest.Linux, second);
            Assert.AreEqual("v0.1.2", third.Find("GolemFactory.pck").release, "only the last release is asked: bytes from further back are uploaded again");
        }

        [Test]
        public void TheFilesUploaded_AreNamedByTheirContent_OneForEach()
        {
            Write("a/same.dll", "the same");
            Write("b/same.dll", "the same");
            Write("other.dll", "different");
            UpdateManifest manifest = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.0"), UpdateManifest.Windows);
            Assert.AreEqual(2, ReleaseBuilder.NewFiles(manifest).Count, "two folders with the same bytes share an upload");
            string assets = Path.Combine(_folder, "..", Path.GetFileName(_folder) + "-assets");
            try
            {
                Assert.AreEqual(2, ReleaseBuilder.CopyAssets(_folder, manifest, assets));
                ManifestFile other = manifest.Find("other.dll");
                Assert.AreEqual(other.sha256 + "-other.dll", other.Asset);
                Assert.AreEqual("different", File.ReadAllText(Path.Combine(assets, other.Asset)));
            }
            finally
            {
                Directory.Delete(assets, true);
            }
        }

        [Test]
        public void AManifest_GoesThroughJson_AndOneThatIsntWhole_IsRefused()
        {
            Write("GolemFactory.pck", "pack");
            UpdateManifest manifest = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.2.0"), UpdateManifest.Linux);
            UpdateManifest read = UpdateManifest.FromJson(manifest.ToJson());
            Assert.AreEqual(manifest.ToJson(), read.ToJson());
            using (var json = System.Text.Json.JsonDocument.Parse(manifest.ToJson()))
            {
                CollectionAssert.AreEqual(new[] { "version", "platform", "tag", "files" }, json.RootElement.EnumerateObject().Select(p => p.Name),
                    "only the fields: a computed Version beside version is one key twice to PowerShell");
                CollectionAssert.AreEqual(new[] { "path", "size", "sha256", "exec", "release" },
                    json.RootElement.GetProperty("files")[0].EnumerateObject().Select(p => p.Name));
            }

            foreach (string path in new[] { "../GolemFactory.pck", "/etc/passwd", "a\\b.dll", "C:/x.dll", "a//b", "a/./b", "" })
            {
                UpdateManifest bad = UpdateManifest.FromJson(manifest.ToJson());
                bad.files[0].path = path;
                Assert.Throws<FormatException>(() => UpdateManifest.FromJson(bad.ToJson()), $"path '{path}'");
            }
            UpdateManifest badSum = UpdateManifest.FromJson(manifest.ToJson());
            badSum.files[0].sha256 = badSum.files[0].sha256.ToUpperInvariant();
            Assert.Throws<FormatException>(() => UpdateManifest.FromJson(badSum.ToJson()), "a checksum in capitals isn't ours");
            UpdateManifest twice = UpdateManifest.FromJson(manifest.ToJson());
            twice.files.Add(twice.files[0]);
            Assert.Throws<FormatException>(() => UpdateManifest.FromJson(twice.ToJson()), "a path twice");
            UpdateManifest noRelease = UpdateManifest.FromJson(manifest.ToJson());
            noRelease.files[0].release = null;
            Assert.Throws<FormatException>(() => UpdateManifest.FromJson(noRelease.ToJson()));
            Assert.Throws<FormatException>(() => UpdateManifest.FromJson("{ not json"));
            Assert.Throws<FormatException>(() => UpdateManifest.FromJson("{\"version\":\"0.1.0\",\"platform\":\"linux\",\"files\":[]}"), "no files");
        }

        // --- The signature ----------------------------------------------------------------------

        [Test]
        public void ASignature_IsTheKeysOnExactlyThoseBytes()
        {
            (string privatePem, string publicPem) = ReleaseSigning.NewKey();
            byte[] manifest = Encoding.UTF8.GetBytes("{\"version\":\"0.1.0\"}");
            string signature = ReleaseSigning.Sign(manifest, privatePem);
            Assert.IsTrue(ReleaseSigning.Verify(manifest, signature, publicPem));
            Assert.IsTrue(ReleaseSigning.IsPair(privatePem, publicPem));

            byte[] changed = Encoding.UTF8.GetBytes("{\"version\":\"0.1.1\"}");
            Assert.IsFalse(ReleaseSigning.Verify(changed, signature, publicPem), "a changed manifest");
            (string otherPrivate, string otherPublic) = ReleaseSigning.NewKey();
            Assert.IsFalse(ReleaseSigning.Verify(manifest, signature, otherPublic), "another key");
            Assert.IsFalse(ReleaseSigning.Verify(manifest, ReleaseSigning.Sign(manifest, otherPrivate), publicPem), "signed by another key");
            Assert.IsFalse(ReleaseSigning.IsPair(otherPrivate, publicPem));
            Assert.IsFalse(ReleaseSigning.Verify(manifest, signature, ""), "a game with no key trusts nothing");
            Assert.IsFalse(ReleaseSigning.Verify(manifest, "not base64!", publicPem));
            Assert.IsFalse(ReleaseSigning.Verify(manifest, Convert.ToBase64String(new byte[64]), publicPem));
            Assert.IsFalse(ReleaseSigning.Verify(manifest, signature, "-----BEGIN PUBLIC KEY-----\nAAAA\n-----END PUBLIC KEY-----"));
        }

        [Test]
        public void TheGamesKey_IsEmptyOrAPublicKey()
        {
            if (ReleaseKey.Public.Length == 0)
            {
                Assert.Pass("no key yet: the game installs no update");
            }
            StringAssert.StartsWith("-----BEGIN PUBLIC KEY-----", ReleaseKey.Public);
            StringAssert.DoesNotContain("PRIVATE", ReleaseKey.Public, "only the public half is in the game");
            using var key = System.Security.Cryptography.ECDsa.Create();
            key.ImportFromPem(ReleaseKey.Public);
            Assert.AreEqual(256, key.KeySize);
        }

        // --- The zip ----------------------------------------------------------------------------

        [Test]
        public void TheZip_HoldsTheWholeBuildInOneFolder_TheBinaryExecutable()
        {
            Write("GolemFactory.x86_64", "engine");
            Write("data_GolemFactory.Godot_linuxbsd_x86_64/GolemFactory.Core.dll", "core");
            UpdateManifest manifest = ReleaseBuilder.Describe(_folder, GameVersion.Parse("0.1.0"), UpdateManifest.Linux);
            string zip = _folder + ".zip";
            try
            {
                ReleaseBuilder.Zip(_folder, manifest, zip);
                using ZipArchive archive = ZipFile.OpenRead(zip);
                CollectionAssert.AreEquivalent(new[] { "GolemFactory/GolemFactory.x86_64", "GolemFactory/data_GolemFactory.Godot_linuxbsd_x86_64/GolemFactory.Core.dll" },
                    archive.Entries.Select(e => e.FullName));
                CollectionAssert.AreEqual(new byte[] { ReleaseBuilder.UnixHost, ReleaseBuilder.UnixHost }, ReleaseBuilder.MadeOnHosts(zip),
                    "made on Unix, or libarchive and unzip ignore the mode");
                ZipArchiveEntry binary = archive.GetEntry("GolemFactory/GolemFactory.x86_64");
                Assert.AreEqual(Convert.ToInt32("100755", 8), (binary.ExternalAttributes >> 16) & 0xFFFF, "rwxr-xr-x");
                Assert.AreEqual(Convert.ToInt32("100644", 8), (archive.GetEntry("GolemFactory/data_GolemFactory.Godot_linuxbsd_x86_64/GolemFactory.Core.dll").ExternalAttributes >> 16) & 0xFFFF);
                using var reader = new StreamReader(binary.Open());
                Assert.AreEqual("engine", reader.ReadToEnd());
            }
            finally
            {
                File.Delete(zip);
            }
        }

        private void Write(string path, string text)
        {
            string file = Path.Combine(_folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }
    }
}
