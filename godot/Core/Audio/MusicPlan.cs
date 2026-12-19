using System;
using System.Collections.Generic;

namespace GolemFactory.Audio
{
    /// <summary>
    /// Which piece of music plays, and when (docs/music-design.md §2): pieces one after another, a
    /// rest of the factory alone between them, in a shuffled order, from the pieces that have joined
    /// with the Clock Tower's stages, the night's while the lamps are lit. Owned by <see cref="AudioDirector"/>.
    /// It counts wall-clock seconds, never ticks, so the music doesn't speed up at 4x and goes on while
    /// the game is paused (§0.4). No rule reads it (§0.1).
    /// </summary>
    public sealed class MusicPlan
    {
        /// <summary>How long a new game or a load is quiet before its first piece (§2: within two seconds).</summary>
        public const float FirstPieceAfterSeconds = 1f;

        /// <summary>The shortest and longest rest between pieces, in seconds (decision 2).</summary>
        public const float ShortestRestSeconds = 60f;
        public const float LongestRestSeconds = 150f;

        /// <summary>A piece's length when the player hasn't said, as in a test that never sets one.</summary>
        public const float DefaultPieceSeconds = 150f;

        private readonly List<string> _pieces;
        private readonly Func<string, float> _lengthOf;
        private readonly Random _random;
        private readonly Func<string, int> _joinsAt;
        private readonly Func<string, bool> _isNight;
        private readonly HashSet<string> _played = new HashSet<string>();
        private readonly HashSet<string> _joinedBefore = new HashSet<string>();
        private bool _chosen;
        private float _left = FirstPieceAfterSeconds;
        private bool _held;

        /// <param name="pieces">The pieces that may play, as slot names.</param>
        /// <param name="lengthOf">A piece's length in seconds, or 0 when not known.</param>
        /// <param name="seed">The session's seed for the order and the rests.</param>
        /// <param name="joinsAt">How many of the tower's stages a piece waits for; none waits when not given.</param>
        /// <param name="isNight">Whether a piece is the night's; none is when not given.</param>
        public MusicPlan(IEnumerable<string> pieces, Func<string, float> lengthOf, int seed, Func<string, int> joinsAt = null,
            Func<string, bool> isNight = null)
        {
            _isNight = isNight ?? (_ => false);
            _pieces = new List<string>(pieces ?? Array.Empty<string>());
            _lengthOf = lengthOf ?? (_ => 0f);
            _random = new Random(seed);
            _joinsAt = joinsAt ?? (_ => 0);
        }

        /// <summary>Every piece there is, joined or not.</summary>
        public IReadOnlyList<string> Pieces => _pieces;

        /// <summary>How many of the Clock Tower's stages are built, read when a piece is chosen; none when not set.</summary>
        public Func<int> Stages { get; set; }

        /// <summary>Whether the street's lamps are lit, read when a piece is chosen: the next is a night piece then.</summary>
        public Func<bool> Night { get; set; }

        /// <summary>Creative: every piece has joined from the start (docs/music-design.md §2).</summary>
        public bool EveryPiece { get; set; }

        /// <summary>Whether <paramref name="piece"/> may play yet: it joins with the tower's stages (decision 3).</summary>
        public bool HasJoined(string piece) => EveryPiece || _joinsAt(piece) <= (Stages?.Invoke() ?? 0);

        /// <summary>The piece playing now, or null in a rest, before the first piece, or while the finale has the music.</summary>
        public string Playing { get; private set; }

        /// <summary>The last piece begun, which the next isn't, when there is another to play.</summary>
        public string Last { get; private set; }

        /// <summary>How many pieces have begun: each one starts its files from the top.</summary>
        public int Started { get; private set; }

        /// <summary>Seconds until the piece ends or the rest does.</summary>
        public float Left => _left;

        /// <summary>Whether this is a rest between pieces (not the short wait before the first).</summary>
        public bool Resting => Playing == null && !_held && Started > 0;

        /// <summary>
        /// Moves the plan on by <paramref name="seconds"/> of real time. While <paramref name="held"/>
        /// (the finale has the music, §4) no piece plays: one playing stops at once, for the player to
        /// fade, and a rest begins when the hold ends.
        /// </summary>
        public void Advance(float seconds, bool held)
        {
            if (held)
            {
                _held = true;
                Playing = null;
                return;
            }
            if (_held)
            {
                _held = false;
                Rest();
            }
            if (_pieces.Count == 0)
            {
                return;
            }
            _left -= seconds;
            while (_left <= 0f)
            {
                if (Playing != null)
                {
                    Playing = null;
                    _left += RestSeconds();
                }
                else
                {
                    string next = Next();
                    if (next == null)
                    {
                        // No piece has joined: look again in a moment.
                        _left = FirstPieceAfterSeconds;
                        break;
                    }
                    Begin(next);
                }
            }
        }

        /// <summary>
        /// A save was loaded into this world (docs/music-design.md §2): a rest, or the wait before the
        /// first piece, ends within <see cref="FirstPieceAfterSeconds"/>. A piece playing plays on.
        /// </summary>
        public void Loaded()
        {
            if (Playing == null && !_held)
            {
                _left = Math.Min(_left, FirstPieceAfterSeconds);
            }
        }

        private void Rest()
        {
            Playing = null;
            _left = RestSeconds();
        }

        private void Begin(string piece)
        {
            Playing = piece;
            Last = piece;
            Started++;
            float length = _lengthOf(piece);
            // The time a frame ran past the rest counts against the piece, so a long frame keeps the plan's time.
            _left += length > 0f ? length : DefaultPieceSeconds;
        }

        /// <summary>
        /// The next piece, from those that have joined. A piece that joined since the last choice plays
        /// now, day or night: the tower's piece first after the finale. Otherwise the night's pieces
        /// while the lamps are lit and the day's when not, each playing once before any plays again,
        /// and never the same piece twice in a row when there is another. A piece already playing when
        /// the lamps change plays to its end. Null when none has joined. Runs once a piece, not once a frame.
        /// </summary>
        private string Next()
        {
            var joined = new List<string>();
            foreach (string piece in _pieces)
            {
                if (HasJoined(piece))
                {
                    joined.Add(piece);
                }
            }
            if (joined.Count == 0)
            {
                return null;
            }
            List<string> pool = _chosen ? joined.FindAll(piece => !_joinedBefore.Contains(piece)) : new List<string>();
            _joinedBefore.Clear();
            _joinedBefore.UnionWith(joined);
            _chosen = true;
            if (pool.Count == 0)
            {
                bool night = Night?.Invoke() == true;
                pool = joined.FindAll(piece => _isNight(piece) == night);
                if (pool.Count == 0)
                {
                    pool = joined;
                }
            }
            List<string> fresh = pool.FindAll(piece => !_played.Contains(piece));
            if (fresh.Count == 0)
            {
                _played.ExceptWith(pool);
                fresh = pool;
            }
            if (fresh.Count > 1)
            {
                fresh.Remove(Last);
            }
            string next = fresh[_random.Next(fresh.Count)];
            _played.Add(next);
            return next;
        }

        /// <summary>A rest's length: from <see cref="ShortestRestSeconds"/> to <see cref="LongestRestSeconds"/>, a different one each time.</summary>
        private float RestSeconds() =>
            ShortestRestSeconds + (float)_random.NextDouble() * (LongestRestSeconds - ShortestRestSeconds);
    }
}
