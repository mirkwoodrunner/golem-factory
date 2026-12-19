using System.Collections.Generic;

namespace GolemFactory.Audio
{
    /// <summary>The mixer bus a slot plays on (docs/audio-design.md §5).</summary>
    public enum AudioBus
    {
        Music,
        Ambience,
        Effects,
        UI,
    }

    /// <summary>
    /// One sound the game can make, from <c>data/audio.json</c> (docs/audio-design.md §3). Code
    /// plays a slot by its name, never a file path, so a final asset replaces a placeholder by a
    /// new file at <see cref="path"/> (invariant 1).
    /// </summary>
    public sealed class AudioSlotDefinition
    {
        public string name;

        /// <summary>The file, <c>res://audio/&lt;name&gt;.wav</c>.</summary>
        public string path;

        public AudioBus bus = AudioBus.Effects;

        /// <summary>The slot's level in the mix, in dB (0 = the file as it is).</summary>
        public float volumeDb;

        /// <summary>At most this many copies at once; a request over the cap is dropped (§5).</summary>
        public int maxCopies = 1;

        /// <summary>Played where its golem or building stands, panned and quieted by the camera.</summary>
        public bool positional;

        /// <summary>A loop that plays all the time (ambience) rather than on request.</summary>
        public bool loop;

        /// <summary>
        /// A piece of music (docs/music-design.md §0.2): its four layer files, quietest first, each
        /// <c>res://audio/&lt;name&gt;.&lt;n&gt;.mp3</c>, played in step. A piece has no <see cref="path"/>;
        /// <see cref="MusicPlan"/> says when it plays.
        /// </summary>
        public List<string> layers = new List<string>();

        /// <summary>
        /// A piece plays once this many of the Clock Tower's stages are built (docs/music-design.md §2,
        /// decision 3): 0 from the start. Creative has every piece.
        /// </summary>
        public int joinsAtStage;

        /// <summary>
        /// A night piece: it plays while the street's lamps are lit, and a day piece doesn't
        /// (docs/music-design.md §2, decision 4).
        /// </summary>
        public bool night;

        /// <summary>Whether this slot is a piece of music rather than one file.</summary>
        public bool IsPiece => layers != null && layers.Count > 0;
    }
}
