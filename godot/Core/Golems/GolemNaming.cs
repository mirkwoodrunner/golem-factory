using System;
using System.Collections.Generic;
using System.Text;

namespace GolemFactory.Golems
{
    /// <summary>What the player may call a golem, and the die's names (docs/golem-character-design.md §4).</summary>
    public static class GolemNaming
    {
        /// <summary>The most letters a name has: "Overclocker" has 11, so no line gets longer than it can be without names.</summary>
        public const int Length = 12;

        /// <summary>What the die picks from.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "Rusty", "Bramble", "Pip", "Cogsworth", "Tinker", "Nutmeg", "Bolt", "Clank", "Sprocket", "Ember",
            "Pebble", "Thimble", "Widget", "Copper", "Gusset", "Rivet", "Whistle", "Puddle", "Cinder", "Bellows",
            "Ratchet", "Dottie", "Marigold", "Barnaby", "Hazel", "Fennel", "Juniper", "Olive", "Basil", "Clover",
            "Mabel", "Otto", "Percy", "Quill", "Rosie", "Sage", "Tobias", "Ursula", "Violet", "Wendell",
            "Ada", "Bertie", "Clem", "Dora", "Elsie", "Felix", "Gus", "Hattie", "Ivo", "Jasper",
            "Kit", "Lottie", "Mungo", "Nell", "Oscar", "Poppy", "Ruby", "Smudge", "Tuppence", "Winnie",
        };

        /// <summary>
        /// What the player typed, as a name: what the game's font draws (printable Latin-1), runs of spaces as one, no '#' (the
        /// number after it is the golem's), and <see cref="Length"/> letters at most. "" gives the chassis's name back.
        /// </summary>
        public static string Clean(string typed)
        {
            var name = new StringBuilder();
            foreach (char c in typed ?? "")
            {
                bool space = char.IsWhiteSpace(c);
                bool drawn = (c > 0x20 && c < 0x7F && c != '#') || (c > 0xA0 && c <= 0xFF && c != 0xAD);
                if (space ? name.Length > 0 && name[name.Length - 1] != ' ' : drawn)
                {
                    name.Append(space ? ' ' : c);
                }
            }
            string cut = name.Length > Length ? name.ToString(0, Length) : name.ToString();
            return cut.Trim();
        }

        /// <summary>A name from the die, never the one it has.</summary>
        public static string Roll(string current, Random random)
        {
            int at = random.Next(Names.Count - 1);
            int now = IndexOf(current);
            return Names[now >= 0 && at >= now ? at + 1 : at];
        }

        private static int IndexOf(string name)
        {
            for (int i = 0; i < Names.Count; i++)
            {
                if (Names[i] == name)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
