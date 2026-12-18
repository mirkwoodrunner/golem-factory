using System;
using System.Collections.Generic;
using GolemFactory.Save;

namespace GolemFactory.Album
{
    /// <summary>One milestone passed: what the wall's frame and the picture's caption say.</summary>
    public sealed class Milestone
    {
        public Milestone(string id, string title, string detail, string picture)
        {
            Id = id;
            Title = title;
            Detail = detail;
            Picture = picture;
        }

        public string Id { get; }

        /// <summary>"100 golems at work".</summary>
        public string Title { get; }

        /// <summary>"Day 41 · 8:12 PM · 112 golems at work": when it passed.</summary>
        public string Detail { get; }

        /// <summary>Its picture's file name in the game's album folder, or null until it's taken.</summary>
        public string Picture { get; internal set; }

        public MilestonePlace Place => Milestones.PlaceOf(Id);
    }

    /// <summary>
    /// The game's album (docs/photo-milestones-design.md §2, §4, §5): the milestones passed, in
    /// order, and the pictures still to take. Looks only: no rule reads it (§0.1). Its game's id
    /// names the folder its pictures are in, so two games never share one.
    /// </summary>
    public sealed class MilestoneAlbum
    {
        /// <summary>How often the facts are read, in real seconds: a milestone needn't be caught the frame it passes.</summary>
        public const float CheckSeconds = 0.5f;

        private readonly List<Milestone> _passed = new List<Milestone>();
        private readonly HashSet<string> _known = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _before = new List<string>();
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
        private float _sinceCheck = CheckSeconds;

        public MilestoneAlbum(string gameId = null)
        {
            GameId = gameId ?? NewGameId();
        }

        /// <summary>Names the folder the pictures are in. A save keeps it; an older save is given one when it's loaded.</summary>
        public string GameId { get; private set; }

        /// <summary>The milestones passed, oldest first.</summary>
        public IReadOnlyList<Milestone> Passed => _passed;

        /// <summary>What had passed before the album began (an older save, or a game begun at a later chapter): no picture, no caption.</summary>
        public IReadOnlyList<string> Before => _before;

        /// <summary>
        /// False until the first check: that check marks what's already true as <see cref="Before"/>,
        /// so an older save doesn't take a burst of pictures of things long past (§0.6).
        /// </summary>
        public bool Started { get; private set; }

        /// <summary>Goes up with every milestone passed and picture taken, so a view rebuilds only then.</summary>
        public int Version { get; private set; }

        /// <summary>A milestone passed: the world puts its note in the Overview's alerts.</summary>
        public event Action<Milestone> Reached;

        public bool Has(string id) => _known.Contains(id);

        /// <summary>
        /// One frame, in real seconds: every <see cref="CheckSeconds"/> the facts are read and each
        /// milestone they pass that hadn't is noted. <paramref name="facts"/> is only asked then.
        /// </summary>
        public void Advance(float seconds, Func<MilestoneFacts> facts, long ticks)
        {
            _sinceCheck += seconds;
            if (_sinceCheck < CheckSeconds)
            {
                return;
            }
            _sinceCheck = 0f;
            Check(facts(), ticks);
        }

        /// <summary>Notes each milestone the facts pass that hadn't, at the city's time <paramref name="ticks"/>.</summary>
        public void Check(MilestoneFacts facts, long ticks)
        {
            bool starting = !Started;
            Started = true;
            foreach ((string id, string title) in Milestones.Passed(facts))
            {
                if (!_known.Add(id))
                {
                    continue;
                }
                if (starting)
                {
                    _before.Add(id);
                    continue;
                }
                var milestone = new Milestone(id, title, Milestones.Detail(ticks, facts.Golems), null);
                _passed.Add(milestone);
                Version++;
                Reached?.Invoke(milestone);
            }
        }

        /// <summary>
        /// The oldest milestone whose picture is still to take, of those <paramref name="ready"/> says can
        /// be taken now; null with none. One that failed this session waits for the next.
        /// </summary>
        public Milestone NextPicture(Func<Milestone, bool> ready)
        {
            for (int i = 0; i < _passed.Count; i++)
            {
                Milestone m = _passed[i];
                if (m.Picture == null && !_failed.Contains(m.Id) && ready(m))
                {
                    return m;
                }
            }
            return null;
        }

        /// <summary>Its picture was written as <paramref name="fileName"/>, or couldn't be (null).</summary>
        public void Pictured(Milestone milestone, string fileName)
        {
            if (fileName == null)
            {
                _failed.Add(milestone.Id);
                return;
            }
            milestone.Picture = fileName;
            Version++;
        }

        public AlbumEntry Capture()
        {
            var entry = new AlbumEntry { gameId = GameId, started = Started };
            entry.before.AddRange(_before);
            foreach (Milestone m in _passed)
            {
                entry.passed.Add(new MilestoneEntry { id = m.Id, title = m.Title, detail = m.Detail, picture = m.Picture });
            }
            return entry;
        }

        /// <summary>
        /// The save's album, or, from a save before albums (null), a new one with a new id, which
        /// begins at its first check (§0.6). A load never clamps: an id this build doesn't know is
        /// kept as it was.
        /// </summary>
        public void Restore(AlbumEntry entry)
        {
            _passed.Clear();
            _known.Clear();
            _before.Clear();
            _failed.Clear();
            _sinceCheck = CheckSeconds;
            Version++;
            if (entry == null)
            {
                GameId = NewGameId();
                Started = false;
                return;
            }
            GameId = string.IsNullOrWhiteSpace(entry.gameId) ? NewGameId() : entry.gameId;
            Started = entry.started;
            foreach (string id in entry.before ?? new List<string>())
            {
                if (!string.IsNullOrEmpty(id) && _known.Add(id))
                {
                    _before.Add(id);
                }
            }
            foreach (MilestoneEntry m in entry.passed ?? new List<MilestoneEntry>())
            {
                if (m != null && !string.IsNullOrEmpty(m.id) && _known.Add(m.id))
                {
                    _passed.Add(new Milestone(m.id, m.title ?? "", m.detail ?? "", string.IsNullOrEmpty(m.picture) ? null : m.picture));
                }
            }
        }

        /// <summary>A new game's id: letters and digits only, so it's a folder's name anywhere.</summary>
        public static string NewGameId() => Guid.NewGuid().ToString("N");
    }
}
