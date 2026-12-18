using System;
using System.Collections.Generic;
using System.IO;
using GolemFactory.Menus;
using GolemFactory.Save;

namespace GolemFactory.Album
{
    /// <summary>
    /// Where a game's milestone pictures are (docs/photo-milestones-design.md §4): a folder for
    /// each game, beside the saves. A folder goes only when no save of its game is left (§0.5).
    /// </summary>
    public static class AlbumFolders
    {
        public const string Name = "album";

        /// <summary>The game's folder: "&lt;saves&gt;/album/&lt;game id&gt;".</summary>
        public static string For(string saveFolder, string gameId) => Path.Combine(saveFolder, Name, gameId);

        /// <summary>
        /// Removes the folder of every game no save in <paramref name="saveFolder"/> names, but
        /// <paramref name="keep"/>'s, the game being played. If any save can't be read, nothing is
        /// removed: it might be the one that names a folder. Returns how many went.
        /// </summary>
        public static int Sweep(string saveFolder, string keep)
        {
            string albums = Path.Combine(saveFolder ?? "", Name);
            if (string.IsNullOrEmpty(saveFolder) || !Directory.Exists(albums))
            {
                return 0;
            }
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(keep))
            {
                named.Add(keep);
            }
            foreach (string key in SaveSlots.Keys)
            {
                string path = SaveSlots.PathIn(saveFolder, key);
                if (!File.Exists(path))
                {
                    continue;
                }
                try
                {
                    string id = SaveFileIO.ReadFromFile(path)?.album?.gameId;
                    if (!string.IsNullOrEmpty(id))
                    {
                        named.Add(id);
                    }
                }
                catch (Exception)
                {
                    return 0;
                }
            }
            int removed = 0;
            foreach (string folder in Directory.GetDirectories(albums))
            {
                if (!named.Contains(Path.GetFileName(folder)))
                {
                    Directory.Delete(folder, recursive: true);
                    removed++;
                }
            }
            return removed;
        }
    }
}
