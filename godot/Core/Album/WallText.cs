using GolemFactory.Settings;

namespace GolemFactory.Album
{
    /// <summary>The wall's view's words (docs/photo-milestones-design.md §3).</summary>
    public static class WallText
    {
        /// <summary>Over the picture while the player chooses which photo a new one takes the place of.</summary>
        public const string Ask = "The wall is full: which of your photos should the new one take the place of?";

        /// <summary>In a milestone's frame whose picture hasn't been taken: it waits until its place is drawn right.</summary>
        public const string StillToTake = "This picture is still to be taken";

        /// <summary>In a frame whose picture file is gone or can't be read.</summary>
        public const string Missing = "This picture can't be found";

        /// <summary>
        /// The keys along the foot, by the device in the player's hands, with where the frame is among them:
        /// "Left and Right another · 3 of 14 · Escape back".
        /// </summary>
        public static string Keys(bool choosing, string position)
        {
            string back = KeyNames.Pad ? KeyNames.PadB : KeyNames.Cancel;
            return choosing
                ? $"{(KeyNames.Pad ? KeyNames.PadA : KeyNames.Interact)} take this one down · Left and Right another · {position} · {back} keep them all"
                : $"Left and Right another · {position} · {back} back";
        }
    }
}
