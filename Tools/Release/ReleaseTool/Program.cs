using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using GolemFactory.Updates;

namespace GolemFactory.Release
{
    /// <summary>
    /// The release tool's commands (docs/updates-design.md §2). Tools/Release/release.ps1 runs them in order;
    /// each can be run alone too:
    ///
    ///   keygen   --key PATH [--public-file PATH]   a new signing key: the private half to PATH, the public half into the game
    ///   describe --build DIR --platform P --version V [--previous MANIFEST] --out MANIFEST
    ///   sign     --key PATH --file MANIFEST [--public-file PATH]   writes MANIFEST.sig, once the key is the game's
    ///   assets   --build DIR --manifest MANIFEST --out DIR          the files this release uploads, under their release names
    ///   zip      --build DIR --manifest MANIFEST --out ZIP          the whole build, for a first install
    ///   verify   --file MANIFEST [--public-file PATH]               checks MANIFEST.sig as the game would
    /// </summary>
    public static class Program
    {
        private const string DefaultPublicFile = "godot/Core/Updates/ReleaseKey.cs";

        public static int Main(string[] args)
        {
            try
            {
                if (args.Length == 0)
                {
                    throw new ArgumentException("name a command: keygen, describe, sign, assets, zip or verify");
                }
                Dictionary<string, string> options = Options(args);
                switch (args[0])
                {
                    case "keygen": return KeyGen(options);
                    case "describe": return Describe(options);
                    case "sign": return Sign(options);
                    case "assets": return Assets(options);
                    case "zip": return Zip(options);
                    case "verify": return VerifyCommand(options);
                    default: throw new ArgumentException("no command '" + args[0] + "'");
                }
            }
            catch (Exception failure)
            {
                Console.Error.WriteLine("release tool: " + failure.Message);
                return 1;
            }
        }

        private static int KeyGen(Dictionary<string, string> o)
        {
            string key = Need(o, "key");
            if (File.Exists(key))
            {
                throw new IOException(key + " already exists: a new key would make every tester reinstall. Move it away first if that's meant.");
            }
            (string privatePem, string publicPem) = ReleaseSigning.NewKey();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(key)));
            File.WriteAllText(key, privatePem);
            WritePublic(Get(o, "public-file", DefaultPublicFile), publicPem);
            Console.WriteLine("The private key is in " + key + ". Keep a copy somewhere safe and never commit it.");
            Console.WriteLine("Its public half is in " + Get(o, "public-file", DefaultPublicFile) + ".");
            return 0;
        }

        private static int Describe(Dictionary<string, string> o)
        {
            UpdateManifest previous = o.TryGetValue("previous", out string before) && File.Exists(before)
                ? UpdateManifest.FromJson(File.ReadAllText(before)) : null;
            UpdateManifest manifest = ReleaseBuilder.Describe(Need(o, "build"), GameVersion.Parse(Need(o, "version")), Need(o, "platform"), previous);
            File.WriteAllText(Need(o, "out"), manifest.ToJson(), new UTF8Encoding(false));
            List<ManifestFile> fresh = ReleaseBuilder.NewFiles(manifest);
            long freshBytes = 0;
            fresh.ForEach(f => freshBytes += f.size);
            Console.WriteLine($"{manifest.platform}: {manifest.files.Count} files, {Mb(manifest.TotalSize)}; " +
                $"{fresh.Count} new in this release, {Mb(freshBytes)}{(previous == null ? " (no earlier release to share with)" : "")}.");
            return 0;
        }

        private static int Sign(Dictionary<string, string> o)
        {
            string privatePem = File.ReadAllText(Need(o, "key"));
            string publicPem = ReadPublic(Get(o, "public-file", DefaultPublicFile));
            if (!ReleaseSigning.IsPair(privatePem, publicPem))
            {
                throw new InvalidOperationException("the key isn't the one the game holds: a release signed with it would never install");
            }
            string file = Need(o, "file");
            File.WriteAllText(file + ".sig", ReleaseSigning.Sign(File.ReadAllBytes(file), privatePem), new UTF8Encoding(false));
            return 0;
        }

        private static int VerifyCommand(Dictionary<string, string> o)
        {
            string file = Need(o, "file");
            bool good = ReleaseSigning.Verify(File.ReadAllBytes(file), File.ReadAllText(file + ".sig"), ReadPublic(Get(o, "public-file", DefaultPublicFile)));
            Console.WriteLine(good ? "signed by the game's key" : "NOT signed by the game's key");
            return good ? 0 : 1;
        }

        private static int Assets(Dictionary<string, string> o)
        {
            UpdateManifest manifest = UpdateManifest.FromJson(File.ReadAllText(Need(o, "manifest")));
            int copied = ReleaseBuilder.CopyAssets(Need(o, "build"), manifest, Need(o, "out"));
            Console.WriteLine($"{copied} {(copied == 1 ? "file" : "files")} to upload for {manifest.platform}.");
            return 0;
        }

        private static int Zip(Dictionary<string, string> o)
        {
            UpdateManifest manifest = UpdateManifest.FromJson(File.ReadAllText(Need(o, "manifest")));
            string zip = Need(o, "out");
            ReleaseBuilder.Zip(Need(o, "build"), manifest, zip);
            Console.WriteLine($"{Path.GetFileName(zip)}: {Mb(new FileInfo(zip).Length)}.");
            return 0;
        }

        // The public key lives in a C# file the game compiles, as a string constant.
        private static readonly Regex PublicConstant = new Regex("public const string Public = \"(?<pem>[^\"]*)\";");

        private static string ReadPublic(string file)
        {
            Match match = PublicConstant.Match(File.ReadAllText(file));
            if (!match.Success)
            {
                throw new InvalidOperationException("no public key constant in " + file);
            }
            string pem = match.Groups["pem"].Value.Replace("\\n", "\n");
            if (pem.Length == 0)
            {
                throw new InvalidOperationException("the game holds no key yet: run keygen first");
            }
            return pem;
        }

        private static void WritePublic(string file, string publicPem)
        {
            string text = File.ReadAllText(file);
            if (!PublicConstant.IsMatch(text))
            {
                throw new InvalidOperationException("no public key constant in " + file);
            }
            string escaped = publicPem.Replace("\r\n", "\n").Trim().Replace("\n", "\\n");
            File.WriteAllText(file, PublicConstant.Replace(text, "public const string Public = \"" + escaped + "\";"), new UTF8Encoding(false));
        }

        private static string Mb(long bytes) => (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";

        private static Dictionary<string, string> Options(string[] args)
        {
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 1; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
                {
                    throw new ArgumentException("options come as --name value: " + args[i]);
                }
                options[args[i].Substring(2)] = args[++i];
            }
            return options;
        }

        private static string Need(Dictionary<string, string> o, string name) =>
            o.TryGetValue(name, out string value) ? value : throw new ArgumentException("--" + name + " is needed");

        private static string Get(Dictionary<string, string> o, string name, string fallback) => o.TryGetValue(name, out string value) ? value : fallback;
    }
}
