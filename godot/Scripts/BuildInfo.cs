using Godot;
using GolemFactory.Updates;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Which build this is (docs/updates-design.md §1): the version the release script wrote into <c>project.godot</c>, and
    /// whether it runs from the project rather than an export, where it's the last release's number plus whatever came since.
    /// </summary>
    public static class BuildInfo
    {
        private static readonly StringName VersionSetting = "application/config/version";

        /// <summary>The version, or 0.0.0 for a project that has none.</summary>
        public static GameVersion Version =>
            GameVersion.TryParse(ProjectSettings.GetSetting(VersionSetting, "").AsString(), out GameVersion version) ? version : default;

        /// <summary>Run from the project in the editor's engine, not an exported build.</summary>
        public static bool FromProject => OS.HasFeature("editor");

        /// <summary>As the title's corner and a report say it: "Version 0.4.1", and "· from the project" when it isn't an export.</summary>
        public static string Line => "Version " + Version + (FromProject ? " · from the project" : "");
    }
}
