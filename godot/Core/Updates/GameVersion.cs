using System;
using System.Globalization;

namespace GolemFactory.Updates
{
    /// <summary>
    /// A build's version (docs/updates-design.md §1): three numbers, "0.4.1", compared as numbers, so
    /// 0.10.0 is newer than 0.9.3. Only the release script raises it, in <c>project.godot</c>.
    /// </summary>
    public readonly struct GameVersion : IComparable<GameVersion>, IEquatable<GameVersion>
    {
        public GameVersion(int major, int minor, int patch)
        {
            if (major < 0 || minor < 0 || patch < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(major), "a version's numbers are never negative");
            }
            Major = major;
            Minor = minor;
            Patch = patch;
        }

        public int Major { get; }
        public int Minor { get; }
        public int Patch { get; }

        /// <summary>"0.4.1", or a leading "v" as a release's tag has it: "v0.4.1".</summary>
        public static bool TryParse(string text, out GameVersion version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string trimmed = text.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(1);
            }
            string[] parts = trimmed.Split('.');
            if (parts.Length != 3)
            {
                return false;
            }
            var numbers = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (parts[i].Length == 0 || parts[i].Length > 9
                    || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return false;
                }
            }
            version = new GameVersion(numbers[0], numbers[1], numbers[2]);
            return true;
        }

        public static GameVersion Parse(string text) =>
            TryParse(text, out GameVersion version) ? version : throw new FormatException($"'{text}' isn't a version such as 0.4.1");

        /// <summary>A release's tag on GitHub: "v0.4.1".</summary>
        public string Tag => "v" + ToString();

        public int CompareTo(GameVersion other)
        {
            int major = Major.CompareTo(other.Major);
            if (major != 0)
            {
                return major;
            }
            int minor = Minor.CompareTo(other.Minor);
            return minor != 0 ? minor : Patch.CompareTo(other.Patch);
        }

        public bool Equals(GameVersion other) => CompareTo(other) == 0;
        public override bool Equals(object obj) => obj is GameVersion other && Equals(other);
        public override int GetHashCode() => (Major * 397 ^ Minor) * 397 ^ Patch;

        public static bool operator <(GameVersion a, GameVersion b) => a.CompareTo(b) < 0;
        public static bool operator >(GameVersion a, GameVersion b) => a.CompareTo(b) > 0;
        public static bool operator <=(GameVersion a, GameVersion b) => a.CompareTo(b) <= 0;
        public static bool operator >=(GameVersion a, GameVersion b) => a.CompareTo(b) >= 0;
        public static bool operator ==(GameVersion a, GameVersion b) => a.Equals(b);
        public static bool operator !=(GameVersion a, GameVersion b) => !a.Equals(b);

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", Major, Minor, Patch);
    }
}
