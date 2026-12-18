using System;
using System.Collections.Generic;
using System.Linq;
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
    /// The game's album (docs/photo-milestones-design.md §2 to §5): the milestones passed, in order,
    /// the pictures still to take, and the wall they hang on. Looks only: no rule reads it (§0.1). Its
    /// game's id names the folder its pictures are in, so two games never share one.
    ///
    /// <para>
    /// The wall (§3): a milestone hangs in the westmost free place when it passes, and a photo the
    /// player hangs does the same. The places that milestones still to come will need are kept for
    /// them, so a milestone never takes a photo down: with the rest full, a new photo takes the place
    /// of one of the player's that they choose (<see cref="ReplacePhoto"/>).
    /// </para>
    /// </summary>
    public sealed class MilestoneAlbum
    {
        /// <summary>How often the facts are read, in real seconds: a milestone needn't be caught the frame it passes.</summary>
        public const float CheckSeconds = 0.5f;

        private readonly List<Milestone> _passed = new List<Milestone>();
        private readonly HashSet<string> _known = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _before = new List<string>();
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<WallFrame> _wall = new List<WallFrame>();
        private float _sinceCheck = CheckSeconds;
        private int _photos;

        // The tower's stages, as the last check read them: which tower-stage milestones are still to come.
        private int _towerStages = DefaultTowerStages;

        /// <summary>The tower's stages before a check has read them: four, as <c>data/</c> has it.</summary>
        public const int DefaultTowerStages = 4;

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

        /// <summary>The frames on the wall, westmost first.</summary>
        public IReadOnlyList<WallFrame> Wall => _wall;

        /// <summary>The photos hung so far, taken down or not: the next is numbered one more.</summary>
        public int PhotosHung => _photos;

        /// <summary>The next photo's copy in the album folder, "photo-4.png": the node writes it there before <see cref="HangPhoto"/>.</summary>
        public string NextPhotoFile => AlbumWall.PhotoFile(_photos + 1);

        /// <summary>The milestones not yet passed, each of which will need a place on the wall.</summary>
        public int StillToCome => Milestones.Ids(_towerStages).Count(id => !_known.Contains(id));

        /// <summary>How many more photos the wall can take without taking one down: the free places milestones won't need.</summary>
        public int PhotoRoom => Math.Max(0, FreePlaces - StillToCome);

        /// <summary>Whether a photo of the player's is on the wall, which a new one could take the place of.</summary>
        public bool HasPhotos => _wall.Any(f => f.IsPhoto);

        private int FreePlaces => AlbumWall.Places - _wall.Count(f => AlbumWall.IsPlace(f.Place));

        /// <summary>Goes up with every milestone passed, picture taken and frame hung, so a view rebuilds only then.</summary>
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
            _towerStages = facts.TowerStages;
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
                Hang(milestone);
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

        /// <summary>
        /// Hangs the player's photo, already copied to the album folder as <see cref="NextPhotoFile"/>, in the westmost
        /// free place. Null, with nothing hung, when the wall has no <see cref="PhotoRoom"/>.
        /// </summary>
        public WallFrame HangPhoto(string detail)
        {
            int place = PhotoRoom > 0 ? FreePlace() : -1;
            if (place < 0)
            {
                return null;
            }
            var frame = new WallFrame(place, ++_photos, detail, AlbumWall.PhotoFile(_photos));
            Put(frame);
            return frame;
        }

        /// <summary>
        /// Takes <paramref name="down"/>, a photo of the player's, off the wall and hangs the new one, already copied as
        /// <see cref="NextPhotoFile"/>, in its place. Null, with nothing changed, for a milestone's frame or one not hung.
        /// The photo taken down keeps its file: an older save of the game still hangs it.
        /// </summary>
        public WallFrame ReplacePhoto(WallFrame down, string detail)
        {
            if (down == null || !down.IsPhoto || !_wall.Contains(down))
            {
                return null;
            }
            _wall.Remove(down);
            var frame = new WallFrame(down.Place, ++_photos, detail, AlbumWall.PhotoFile(_photos));
            Put(frame);
            return frame;
        }

        // A milestone's frame, in the westmost free place. The places kept for the milestones to come
        // mean there is one; if there isn't (an album from a build with more milestones), it isn't hung.
        private void Hang(Milestone milestone)
        {
            int place = FreePlace();
            if (place >= 0)
            {
                Put(new WallFrame(place, milestone));
            }
        }

        private void Put(WallFrame frame)
        {
            int at = _wall.FindIndex(f => f.Place > frame.Place);
            _wall.Insert(at < 0 ? _wall.Count : at, frame);
            Version++;
        }

        private int FreePlace()
        {
            for (int place = 0; place < AlbumWall.Places; place++)
            {
                if (!_wall.Exists(f => f.Place == place))
                {
                    return place;
                }
            }
            return -1;
        }

        public AlbumEntry Capture()
        {
            var entry = new AlbumEntry { gameId = GameId, started = Started, photos = _photos, wall = new List<WallEntry>() };
            entry.before.AddRange(_before);
            foreach (Milestone m in _passed)
            {
                entry.passed.Add(new MilestoneEntry { id = m.Id, title = m.Title, detail = m.Detail, picture = m.Picture });
            }
            foreach (WallFrame f in _wall)
            {
                entry.wall.Add(f.IsPhoto
                    ? new WallEntry { place = f.Place, number = f.Number, detail = f.Detail, picture = f.Picture }
                    : new WallEntry { place = f.Place, milestone = f.Milestone.Id });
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
            _wall.Clear();
            _photos = 0;
            _towerStages = DefaultTowerStages;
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
            _photos = Math.Max(0, entry.photos);
            foreach (WallEntry w in entry.wall ?? new List<WallEntry>())
            {
                if (w == null || _wall.Exists(f => f.Place == w.place))
                {
                    continue;
                }
                if (string.IsNullOrEmpty(w.milestone))
                {
                    if (!string.IsNullOrEmpty(w.picture))
                    {
                        Put(new WallFrame(w.place, w.number, w.detail, w.picture));
                        _photos = Math.Max(_photos, w.number);
                    }
                }
                else if (_passed.Find(m => m.Id == w.milestone) is Milestone hung && !_wall.Exists(f => f.Milestone == hung))
                {
                    Put(new WallFrame(w.place, hung));
                }
            }
            // A save from before the wall (wall null) hangs its milestones in the order they passed.
            foreach (Milestone m in _passed)
            {
                if (!_wall.Exists(f => f.Milestone == m))
                {
                    Hang(m);
                }
            }
        }

        /// <summary>A new game's id: letters and digits only, so it's a folder's name anywhere.</summary>
        public static string NewGameId() => Guid.NewGuid().ToString("N");
    }
}
