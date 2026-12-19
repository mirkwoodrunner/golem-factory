using System;
using System.Collections.Generic;

namespace GolemFactory.Audio
{
    /// <summary>
    /// Which piece of music plays, and when (docs/music-design.md §2): pieces one after another, a
    /// rest of the factory alone between them, in a shuffled order. Owned by <see cref="AudioDirector"/>.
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
        private readonly List<string> _bag = new List<string>();
        private float _left = FirstPieceAfterSeconds;
        private bool _held;

        /// <param name="pieces">The pieces that may play, as slot names.</param>
        /// <param name="lengthOf">A piece's length in seconds, or 0 when not known.</param>
        /// <param name="seed">The session's seed for the order and the rests.</param>
        public MusicPlan(IEnumerable<string> pieces, Func<string, float> lengthOf, int seed)
        {
            _pieces = new List<string>(pieces ?? Array.Empty<string>());
            _lengthOf = lengthOf ?? (_ => 0f);
            _random = new Random(seed);
        }

        /// <summary>Every piece that may play.</summary>
        public IReadOnlyList<string> Pieces => _pieces;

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
                    Begin(Next());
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
        /// The next piece: every piece plays once before any plays again, and never the same piece
        /// twice in a row when there is another.
        /// </summary>
        private string Next()
        {
            if (_bag.Count == 0)
            {
                _bag.AddRange(_pieces);
            }
            // The bag holds the last piece only just after it's refilled, and then holds every piece.
            int pick = _random.Next(_bag.Count);
            if (_bag.Count > 1 && _bag[pick] == Last)
            {
                pick = (pick + 1 + _random.Next(_bag.Count - 1)) % _bag.Count;
            }
            string next = _bag[pick];
            _bag.RemoveAt(pick);
            return next;
        }

        /// <summary>A rest's length: from <see cref="ShortestRestSeconds"/> to <see cref="LongestRestSeconds"/>, a different one each time.</summary>
        private float RestSeconds() =>
            ShortestRestSeconds + (float)_random.NextDouble() * (LongestRestSeconds - ShortestRestSeconds);
    }
}
