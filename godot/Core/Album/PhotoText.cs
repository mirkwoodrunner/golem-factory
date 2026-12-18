using System;
using System.Globalization;
using GolemFactory.Settings;

namespace GolemFactory.Album
{
    /// <summary>Photo mode's words (docs/photo-milestones-design.md §1): the keys along the foot, the note after a picture, and the file's name.</summary>
    public static class PhotoText
    {
        /// <summary>
        /// The fixed keys: the hour's two and the badges'. Not reserved, so no player's keys were taken: one the player
        /// bound to an action photo mode uses keeps that action (<see cref="MeansItself"/>).
        /// </summary>
        public const string HourBackKey = "Bracketleft";
        public const string HourOnKey = "Bracketright";
        public const string BadgesKey = "B";
        public const string HangKey = "H";

        /// <summary>The actions photo mode reads from the player's keys: looking around, taking the picture and leaving.</summary>
        private static readonly string[] Used =
        {
            "move_left", "move_right", "move_up", "move_down", KeyNames.InteractAction, KeyNames.PhotoAction,
        };

        /// <summary>Whether a fixed key (Godot's <c>Key</c> name) means its own thing in photo mode: not when the player bound it to one it uses.</summary>
        public static bool MeansItself(string key) =>
            !(KeyNames.Bindings.ActionWith(key) is string action && Array.IndexOf(Used, action) >= 0);

        public const string Failed = "The photo couldn't be saved";

        /// <summary>The note after hanging a photo on the workshop's wall.</summary>
        public const string Hung = "Hung on the workshop's wall";

        /// <summary>The note when the wall's free places are all kept for the milestones to come.</summary>
        public const string NoRoom = "The wall's free places are kept for the milestones to come";

        public const string HangFailed = "The photo couldn't be hung";

        /// <summary>The key that hangs the last photo, by the device in the player's hands: H, or X on a pad.</summary>
        public static string Hang => KeyNames.Pad ? KeyNames.PadX : HangKey;

        /// <summary>
        /// The keys along the foot, by the device in the player's hands, with the hour the picture shows:
        /// "WASD look around · Wheel zoom · [ ] 8:12 PM · B badges · E take · Space pause · Escape back".
        /// </summary>
        public static string Keys(float hour) => KeyNames.Pad
            ? $"{KeyNames.PadLeftStick} look around · Up and Down zoom · {KeyNames.PadL1} {KeyNames.PadR1} {HourName(hour)} · " +
              $"{KeyNames.PadY} badges · {KeyNames.PadA} take · {KeyNames.PadView} pause · {KeyNames.PadB} back"
            : $"{KeyNames.Move} look around · Wheel zoom · [ ] {HourName(hour)} · {BadgesKey} badges · " +
              $"{KeyNames.Interact} take · Space pause · {KeyNames.Cancel} back";

        /// <summary>"8:12 PM", from an hour 0 up to 24.</summary>
        public static string HourName(float hour)
        {
            int minutes = (int)Math.Floor((hour % 24f + 24f) % 24f * 60f) % (24 * 60);
            int h = minutes / 60;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00} {2}", (h + 11) % 12 + 1, minutes % 60, h < 12 ? "AM" : "PM");
        }

        /// <summary>"Taken · photo 7 · in Pictures/Golem Factory".</summary>
        public static string Taken(int number, string where) =>
            string.Format(CultureInfo.InvariantCulture, "Taken · photo {0:N0} · in {1}", number, where);

        /// <summary>"Taken · photo 7 · in Pictures/Golem Factory · H hang it on the wall".</summary>
        public static string TakenToHang(int number, string where) => Taken(number, where) + " · " + Hang + " hang it on the wall";

        /// <summary>The file a picture is saved as: "Golem Factory 2026-12-17 20.12.33.png", by the computer's clock.</summary>
        public static string FileName(DateTime now) =>
            "Golem Factory " + now.ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture) + ".png";

        /// <summary>The file's name, with " (2)" and on if a picture was already taken that second.</summary>
        public static string UniqueFileName(DateTime now, Func<string, bool> exists)
        {
            string name = FileName(now);
            for (int n = 2; exists(name); n++)
            {
                name = FileName(now).Replace(".png", " (" + n.ToString(CultureInfo.InvariantCulture) + ").png");
            }
            return name;
        }

        /// <summary>Whether a file in the folder is one of the game's photos, for the count.</summary>
        public static bool IsPhoto(string fileName) =>
            fileName.StartsWith("Golem Factory ", StringComparison.Ordinal) && fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
    }
}
