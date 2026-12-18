using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GolemFactory.Buildings;
using GolemFactory.PunchCards;
using GolemFactory.Save;

namespace GolemFactory.Layouts
{
    /// <summary>A layout the player kept, under a name of their own.</summary>
    public sealed class SavedLayout
    {
        internal SavedLayout(string name, FactoryLayout layout)
        {
            Name = name;
            Layout = layout;
        }

        public string Name { get; internal set; }
        public FactoryLayout Layout { get; }
    }

    /// <summary>
    /// The layouts the player kept (docs/layouts-design.md §5), in the order they kept them. Each has
    /// a name no other has, so a list of them reads without numbers.
    /// </summary>
    public sealed class SavedLayouts
    {
        /// <summary>The most letters a name has: what fits on the plate and in the list.</summary>
        public const int NameLength = 24;

        private readonly List<SavedLayout> _all = new List<SavedLayout>();
        private FactoryLayout _asked;
        private SavedLayout _answer;
        private int _askedAt = -1;

        public IReadOnlyList<SavedLayout> All => _all;

        /// <summary>Goes up when a layout is kept, renamed or deleted.</summary>
        public int Version { get; private set; }

        /// <summary>The kept layout that is <paramref name="layout"/>, whichever way it's turned, or null.</summary>
        public SavedLayout Find(FactoryLayout layout)
        {
            if (_asked != layout || _askedAt != Version) // the plate asks several times a second
            {
                (_asked, _askedAt) = (layout, Version);
                _answer = layout == null ? null : _all.FirstOrDefault(s => s.Layout.IsSameAs(layout));
            }
            return _answer;
        }

        /// <summary>Keeps <paramref name="layout"/> under a plain name, "Layout 1". One that's kept already isn't kept twice.</summary>
        public SavedLayout Save(FactoryLayout layout)
        {
            if (Find(layout) is SavedLayout kept)
            {
                return kept;
            }
            int number = 1;
            while (IsTaken("Layout " + number, null))
            {
                number++;
            }
            var saved = new SavedLayout("Layout " + number, layout);
            _all.Add(saved);
            Version++;
            return saved;
        }

        /// <summary>
        /// Calls <paramref name="saved"/> what the player typed, as far as it can be drawn. With nothing
        /// left of it, the name stays. One another layout has gets a number after it.
        /// </summary>
        public void Rename(SavedLayout saved, string typed)
        {
            string name = Drawable(typed);
            if (name.Length == 0 || name == saved.Name)
            {
                return;
            }
            string free = name;
            for (int number = 2; IsTaken(free, saved); number++)
            {
                string end = " " + number;
                free = Cut(name, NameLength - end.Length) + end;
            }
            saved.Name = free;
            Version++;
        }

        public void Delete(SavedLayout saved)
        {
            if (_all.Remove(saved))
            {
                Version++;
            }
        }

        private bool IsTaken(string name, SavedLayout by) =>
            _all.Any(s => s != by && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        // The game's font has printable Latin-1. Runs of spaces read as one.
        private static string Drawable(string typed)
        {
            var name = new StringBuilder();
            foreach (char c in typed ?? "")
            {
                bool space = char.IsWhiteSpace(c);
                if (space ? name.Length > 0 && name[name.Length - 1] != ' ' : (c > 0x20 && c < 0x7F) || (c > 0xA0 && c <= 0xFF && c != 0xAD))
                {
                    name.Append(space ? ' ' : c);
                }
            }
            return Cut(name.ToString(), NameLength);
        }

        private static string Cut(string name, int length) => (name.Length > length ? name.Substring(0, length) : name).TrimEnd();

        // --- The save ------------------------------------------------------------------------------------

        /// <summary>An entry for each, or null with none.</summary>
        internal List<SavedLayoutEntry> Capture() => _all.Count == 0 ? null : _all
            .Select(s => new SavedLayoutEntry { name = s.Name, layout = LayoutEntries.Of(s.Layout.Buildings, s.Layout.Golems) }).ToList();

        /// <summary>
        /// The layouts a save holds; none from a save before them. What this build can't name any more is
        /// left out, and a layout with nothing else in it goes.
        /// </summary>
        internal void Restore(List<SavedLayoutEntry> entries, DefinitionCatalog catalog, Func<string, PlaceableBuilding> prefabs)
        {
            _all.Clear();
            foreach (SavedLayoutEntry entry in entries ?? new List<SavedLayoutEntry>())
            {
                LayoutEntries.Read(entry.layout ?? new LayoutEntry(), catalog, prefabs, out List<BuildingCopy> buildings, out List<GolemCopy> golems);
                FactoryLayout layout = FactoryLayout.Of(buildings, golems, prefabs);
                if (layout.Count > 0)
                {
                    _all.Add(new SavedLayout(entry.name, layout));
                }
            }
            Version++;
        }
    }
}
