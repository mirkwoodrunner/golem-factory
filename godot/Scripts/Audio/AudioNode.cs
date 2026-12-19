using System;
using System.Collections.Generic;
using Godot;
using GolemFactory.Audio;

namespace GolemFactory.Nodes
{
    /// <summary>
    /// Plays what Core's <see cref="AudioDirector"/> decided (docs/audio-design.md §0 invariant 2):
    /// it makes the buses, loads every slot in <c>data/audio.json</c>, keeps the loops running at
    /// the levels the director reads, plays the piece of music its <see cref="MusicPlan"/> names,
    /// and each frame starts the sounds it queued. It decides nothing itself. <see cref="WorldNode"/>
    /// adds it, so every scene with a world has one.
    ///
    /// <para>
    /// Under <c>--scenario</c> (and <c>--demo</c>) the Master bus is muted and the player's
    /// settings file is neither read nor written (invariant 6): a scenario checks what was asked
    /// to play, through the director, never what was heard.
    /// </para>
    /// </summary>
    public partial class AudioNode : Node
    {
        public const string GroupName = "golem_audio";

        /// <summary>The player's volume settings: <c>user://settings.cfg</c>, kept apart from the save.</summary>
        public const string SettingsPath = "user://settings.cfg";

        private const string Section = "audio";

        /// <summary>How fast the hiss follows the boilers' load, in full swings per second.</summary>
        private const float HissFollowRate = 0.8f;

        private readonly Dictionary<string, AudioStream> _streams = new Dictionary<string, AudioStream>();
        private readonly Dictionary<string, AudioStreamPlayer> _flat = new Dictionary<string, AudioStreamPlayer>();
        private readonly Dictionary<string, AudioStreamPlayer> _loops = new Dictionary<string, AudioStreamPlayer>();

        // The players of positional sounds that have finished, used again, and each bus's name as the engine
        // takes it: made for every sound, they were engine objects .NET had to stop the game to clear away.
        private readonly Stack<AudioStreamPlayer2D> _spare = new Stack<AudioStreamPlayer2D>();
        private readonly Dictionary<AudioBus, StringName> _busNames = new Dictionary<AudioBus, StringName>();
        private readonly List<string> _missing = new List<string>();
        private readonly float[] _layerLevels = new float[AudioRules.MusicLayerCount];
        // The sounds on their way out, and how loud each still is, 0 to 1.
        private readonly Dictionary<string, float> _fading = new Dictionary<string, float>();
        private AudioDirector _director;

        // The music (docs/music-design.md §5): one player, and each piece its four layers in step.
        private readonly Dictionary<string, AudioStreamSynchronized> _pieces = new Dictionary<string, AudioStreamSynchronized>();
        private readonly List<AudioStream> _layerStreams = new List<AudioStream>();
        private readonly float[] _layerDb = new float[AudioRules.MusicLayerCount];
        private AudioStreamPlayer _music;
        private string _musicPiece;
        private int _musicStarted;
        private float _musicFade;

        /// <summary>How loud a music layer is, 0 to 1, and whether an unplaced sound is playing. For scenarios.</summary>
        public float LayerLevel(int layer) => _layerLevels[layer - 1];

        /// <summary>
        /// For the <c>audio</c> scenario only: how many layers play, in place of the factory's count, so
        /// it can hear a layer's volume change while a piece plays. Null is the factory's.
        /// </summary>
        internal int? LayersForCheck { get; set; }

        /// <summary>The piece the music player is playing, or null. For scenarios.</summary>
        public string MusicPlaying => _music != null && _music.Playing ? _musicPiece : null;

        /// <summary>How far into its piece the music player is, in seconds. For scenarios.</summary>
        public float MusicPosition => _music != null && _music.Playing ? (float)_music.GetPlaybackPosition() : 0f;

        /// <summary>The volume, in dB, the playing piece's layer is at. For scenarios.</summary>
        public float MusicLayerDb(int layer) =>
            _musicPiece != null && _pieces.TryGetValue(_musicPiece, out AudioStreamSynchronized piece) ? piece.GetSyncStreamVolume(layer - 1) : -80f;
        /// <summary>How long a piece is, from its first layer's file, or 0 if it didn't load. For scenarios.</summary>
        public float PieceSeconds(string piece) =>
            _pieces.TryGetValue(piece, out AudioStreamSynchronized stream) ? (float)stream.GetSyncStream(0).GetLength() : 0f;

        public bool IsPlaying(string slot) => _flat.TryGetValue(slot, out AudioStreamPlayer player) && player.Playing;
        private float _hiss;

        /// <summary>Master, Music and Effects, 0 to 1 (§5, decision 4). Effects covers ambience and UI too.</summary>
        public float MasterVolume { get; private set; } = 1f;
        public float MusicVolume { get; private set; } = 0.7f;
        public float EffectsVolume { get; private set; } = 1f;
        public bool Muted { get; private set; }

        /// <summary>True under a scenario or demo: silent, and the settings file untouched.</summary>
        public bool Silent { get; private set; }

        /// <summary>Slots whose file is missing; empty when every slot loaded.</summary>
        public IReadOnlyList<string> MissingSlots => _missing;

        /// <summary>How many slots loaded a file.</summary>
        public int LoadedSlots => _streams.Count;

        /// <summary>The bus names, Master's children first: Music, Ambience, Effects, UI.</summary>
        public static readonly string[] Buses = { "Music", "Effects", "Ambience", "UI" };

        public static AudioNode Find(Node from) => from.GetTree().GetFirstNodeInGroup(GroupName) as AudioNode;

        public override void _EnterTree() => AddToGroup(GroupName);

        /// <summary>
        /// Quits the game with every sound stopped first (2026-11-26). Godot counts what is still
        /// held at exit, and a playback is let go by the audio thread on its next mix, so a quit in
        /// the same frame as the stop still read as "resources still in use" on some runs. The
        /// short wait lets that mix happen. Every quit goes through here.
        /// </summary>
        public static void Quit(Node from, int exitCode = 0)
        {
            AudioNode audio = Find(from);
            if (audio != null)
            {
                audio.Silence();
                OS.DelayMsec(QuitSilenceMsec);
            }
            // Every engine object C# no longer uses is let go now, while the engine can still take it
            // back: a pad's input events left for .NET to collect during shutdown crashed the exit
            // ("Leaked unsafe reference", 10 of 20 `gamepad` runs, 2026-12-15).
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            from.GetTree().Quit(exitCode);
        }

        /// <summary>How long a quit waits after stopping every sound, in real milliseconds.</summary>
        public const int QuitSilenceMsec = 100;

        /// <summary>Stops every player under this node, loops, flat and positional, and lets go of its sound.</summary>
        public void Silence()
        {
            foreach (Node child in GetChildren())
            {
                if (child is AudioStreamPlayer flat)
                {
                    flat.Stop();
                    flat.Stream = null;
                }
                else if (child is AudioStreamPlayer2D placed)
                {
                    placed.Stop();
                    placed.Stream = null;
                }
            }
        }

        /// <summary>
        /// Stops and lets go of every sound as the node leaves, so nothing holds them at exit: a
        /// loop still playing, and C#'s references to the loaded sounds, kept them alive, Godot's
        /// "7 resources still in use at exit" on every run (traced 2026-11-26).
        /// </summary>
        public override void _ExitTree()
        {
            Silence();
            _loops.Clear();
            _flat.Clear();
            _music = null;
            foreach (AudioStream layer in _layerStreams)
            {
                layer.Dispose();
            }
            _layerStreams.Clear();
            _pieces.Clear();
            // Let go of C#'s own hold on each sound now: Godot counts what is still held before
            // .NET disposes its wrappers, so a wrapper the collector hadn't reached yet still read
            // as a leak on some runs and not others.
            foreach (AudioStream stream in _streams.Values)
            {
                stream.Dispose();
            }
            _streams.Clear();
        }

        public override void _Ready()
        {
            string[] args = OS.GetCmdlineUserArgs();
            Silent = Array.IndexOf(args, "--scenario") >= 0 || Array.IndexOf(args, "--demo") >= 0
                || Array.IndexOf(args, "--spike-demo") >= 0;

            _director = WorldNode.Find(this)?.Sandbox?.Audio;
            EnsureBuses();
            if (!Silent)
            {
                LoadSettings();
            }
            ApplyVolumes();
            if (_director == null)
            {
                return;
            }

            foreach (AudioSlotDefinition slot in _director.Slots.Values)
            {
                Load(slot);
            }
        }

        /// <summary>
        /// The buses, made in code like the input actions (§5): Music and Effects under Master,
        /// Ambience and UI under Effects, so the Effects slider covers every sound but the music.
        /// </summary>
        public static void EnsureBuses()
        {
            foreach (string name in Buses)
            {
                if (AudioServer.GetBusIndex(name) < 0)
                {
                    AudioServer.AddBus();
                    AudioServer.SetBusName(AudioServer.BusCount - 1, name);
                }
            }
            AudioServer.SetBusSend(AudioServer.GetBusIndex("Music"), "Master");
            AudioServer.SetBusSend(AudioServer.GetBusIndex("Effects"), "Master");
            AudioServer.SetBusSend(AudioServer.GetBusIndex("Ambience"), "Effects");
            AudioServer.SetBusSend(AudioServer.GetBusIndex("UI"), "Effects");
        }

        private void Load(AudioSlotDefinition slot)
        {
            if (slot.IsPiece)
            {
                LoadPiece(slot);
                return;
            }
            if (string.IsNullOrEmpty(slot.path) || !ResourceLoader.Exists(slot.path))
            {
                _missing.Add(slot.name);
                GD.PushError($"audio.json: {slot.name} has no file at {slot.path}");
                return;
            }
            var stream = GD.Load<AudioStream>(slot.path);
            if (slot.loop && stream is AudioStreamWav wav)
            {
                wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopBegin = 0;
                wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
            }
            _streams[slot.name] = stream;
            _director.SetLength(slot.name, (float)stream.GetLength());

            if (slot.loop)
            {
                // A loop plays from the start and never stops; its level is all that changes.
                var player = new AudioStreamPlayer { Name = "Loop" + _loops.Count, Stream = stream, Bus = slot.bus.ToString() };
                AddChild(player);
                player.VolumeDb = -80f;
                player.Play();
                _loops[slot.name] = player;
            }
            else if (!slot.positional)
            {
                var player = new AudioStreamPlayer
                {
                    Name = "Flat" + _flat.Count,
                    Stream = stream,
                    Bus = slot.bus.ToString(),
                    VolumeDb = slot.volumeDb,
                    MaxPolyphony = Math.Max(1, slot.maxCopies),
                };
                AddChild(player);
                _flat[slot.name] = player;
            }
        }

        /// <summary>
        /// A piece of music: its layers as one <see cref="AudioStreamSynchronized"/>, which keeps them in
        /// step to the sample and lets each layer's volume change while it plays (docs/music-design.md §5).
        /// </summary>
        private void LoadPiece(AudioSlotDefinition slot)
        {
            var piece = new AudioStreamSynchronized { StreamCount = slot.layers.Count };
            for (int i = 0; i < slot.layers.Count; i++)
            {
                string path = slot.layers[i];
                if (!ResourceLoader.Exists(path))
                {
                    _missing.Add(slot.name);
                    GD.PushError($"audio.json: {slot.name} has no layer at {path}");
                    piece.Dispose();
                    return;
                }
                var layer = GD.Load<AudioStream>(path);
                _layerStreams.Add(layer);
                piece.SetSyncStream(i, layer);
                piece.SetSyncStreamVolume(i, -80f);
            }
            _streams[slot.name] = piece;
            _pieces[slot.name] = piece;
            // The plan times a piece by its first layer: every layer is the same length (§0.3).
            _director.SetLength(slot.name, (float)piece.GetSyncStream(0).GetLength());
            if (_music == null)
            {
                _music = new AudioStreamPlayer { Name = "Music", Bus = slot.bus.ToString() };
                AddChild(_music);
            }
        }

        public override void _Process(double delta)
        {
            using var perf = NodePerf.Measure("node.audio");
            if (_director == null)
            {
                return;
            }
            float seconds = (float)delta;
            UpdateView();
            UpdateLoops(seconds);
            foreach (string slot in _director.DrainFading())
            {
                if (_flat.TryGetValue(slot, out AudioStreamPlayer player) && player.Playing)
                {
                    _fading[slot] = 1f;
                }
            }
            FadeOut(seconds);
            foreach (AudioRequest request in _director.Drain())
            {
                Start(request);
            }
        }

        /// <summary>Tells the director what the camera sees, in cells, for the off-screen cut.</summary>
        private void UpdateView()
        {
            Camera2D camera = GetViewport()?.GetCamera2D();
            if (camera == null)
            {
                return;
            }
            Vector2 half = GetViewport().GetVisibleRect().Size / camera.Zoom / 2f;
            _director.SetView(
                GridConversions.WorldToPoint(camera.GetScreenCenterPosition()),
                new Compat.Vector2(half.X / GridConversions.CellPixels, half.Y / GridConversions.CellPixels));
        }

        private void UpdateLoops(float seconds)
        {
            _hiss = Mathf.MoveToward(_hiss, _director.SteamHiss, HissFollowRate * seconds);
            float fade = seconds / (_director.LayersRest ? AudioRules.RestFadeSeconds : AudioRules.LayerFadeSeconds);
            int layers = LayersForCheck ?? _director.MusicLayers;
            for (int i = 0; i < _layerLevels.Length; i++)
            {
                _layerLevels[i] = Mathf.MoveToward(_layerLevels[i], i < layers && !_director.LayersRest ? 1f : 0f, fade);
            }

            foreach (KeyValuePair<string, AudioStreamPlayer> entry in _loops)
            {
                AudioSlotDefinition slot = _director.Slots[entry.Key];
                float level = entry.Key == AudioRules.Steam ? _hiss : 1f;
                entry.Value.VolumeDb = slot.volumeDb + AudioRules.SliderToDb(level);
            }
            UpdateMusic(seconds);
        }

        /// <summary>
        /// Starts the piece the plan has begun from its top, fades one the plan has stopped (the
        /// finale's, §4: a piece that ends by itself is silent by then), and sets each layer's volume.
        /// </summary>
        private void UpdateMusic(float seconds)
        {
            MusicPlan plan = _director.Music;
            if (_music == null)
            {
                return;
            }
            if (plan.Started != _musicStarted && plan.Playing != null && _pieces.TryGetValue(plan.Playing, out AudioStreamSynchronized next))
            {
                _musicStarted = plan.Started;
                _musicPiece = plan.Playing;
                // A piece starts with as many layers as the factory has then (§3), rather than fading them in.
                for (int i = 0; i < _layerLevels.Length; i++)
                {
                    _layerLevels[i] = i < _director.MusicLayers && !_director.LayersRest ? 1f : 0f;
                    _layerDb[i] = float.NaN;
                }
                _musicFade = 1f;
                _music.Stream = next;
                _music.VolumeDb = _director.Slots[_musicPiece].volumeDb;
                _music.Play();
            }
            if (_musicPiece == null)
            {
                return;
            }
            if (plan.Playing == null && _music.Playing)
            {
                _musicFade = Mathf.MoveToward(_musicFade, 0f, seconds / AudioRules.RestFadeSeconds);
                _music.VolumeDb = _director.Slots[_musicPiece].volumeDb + AudioRules.SliderToDb(_musicFade);
                if (_musicFade <= 0f)
                {
                    _music.Stop();
                }
            }
            // Set only when a level moves: the stream's volumes are read by the mix as it plays.
            AudioStreamSynchronized piece = _pieces[_musicPiece];
            for (int i = 0; i < _layerLevels.Length; i++)
            {
                float db = AudioRules.SliderToDb(_layerLevels[i]);
                if (!(Mathf.Abs(db - _layerDb[i]) < 0.01f))
                {
                    piece.SetSyncStreamVolume(i, db);
                    _layerDb[i] = db;
                }
            }
        }

        private void FadeOut(float seconds)
        {
            if (_fading.Count == 0)
            {
                return;
            }
            foreach (string slot in new List<string>(_fading.Keys))
            {
                float level = _fading[slot] -= seconds / AudioRules.FadeOutSeconds;
                AudioStreamPlayer player = _flat[slot];
                if (level > 0f)
                {
                    player.VolumeDb = _director.Slots[slot].volumeDb + AudioRules.SliderToDb(level);
                    continue;
                }
                player.Stop();
                player.VolumeDb = _director.Slots[slot].volumeDb;
                _fading.Remove(slot);
            }
        }

        private void Start(AudioRequest request)
        {
            if (!_streams.TryGetValue(request.Slot, out AudioStream stream))
            {
                return;
            }
            if (!request.HasPosition)
            {
                if (_flat.TryGetValue(request.Slot, out AudioStreamPlayer flat))
                {
                    if (_fading.Remove(request.Slot))
                    {
                        flat.VolumeDb = _director.Slots[request.Slot].volumeDb;
                    }
                    flat.Play();
                }
                return;
            }

            // A positional sound stands where its golem does; the camera is the listener, so
            // Godot pans and quiets it toward the screen's edge.
            AudioSlotDefinition slot = _director.Slots[request.Slot];
            Vector2 view = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1280f, 720f);
            float zoom = GetViewport()?.GetCamera2D()?.Zoom.X ?? 1f;
            if (!_spare.TryPop(out AudioStreamPlayer2D player))
            {
                AudioStreamPlayer2D made = player = new AudioStreamPlayer2D { Attenuation = 1.5f };
                AddChild(player);
                player.Finished += () => _spare.Push(made);
            }
            if (!_busNames.TryGetValue(slot.bus, out StringName bus))
            {
                _busNames[slot.bus] = bus = slot.bus.ToString();
            }
            player.Stream = stream;
            player.Bus = bus;
            player.VolumeDb = slot.volumeDb;
            player.PitchScale = request.Pitch; // set every time: the player is one used before
            player.MaxDistance = view.X / Mathf.Max(0.01f, zoom) * 0.9f;
            // This node isn't a Node2D, so a child's position is its world position.
            player.Position = GridConversions.PointToWorld(request.Position);
            player.Play();
        }

        // --- Volume controls (decision 4) --------------------------------------------------

        public void SetVolumes(float master, float music, float effects, bool muted)
        {
            MasterVolume = Mathf.Clamp(master, 0f, 1f);
            MusicVolume = Mathf.Clamp(music, 0f, 1f);
            EffectsVolume = Mathf.Clamp(effects, 0f, 1f);
            Muted = muted;
            ApplyVolumes();
            if (!Silent)
            {
                SaveSettings();
            }
        }

        private void ApplyVolumes()
        {
            int master = AudioServer.GetBusIndex("Master");
            AudioServer.SetBusVolumeDb(master, AudioRules.SliderToDb(MasterVolume));
            AudioServer.SetBusMute(master, Muted || Silent);
            AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Music"), AudioRules.SliderToDb(MusicVolume));
            AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Effects"), AudioRules.SliderToDb(EffectsVolume));
        }

        private void LoadSettings()
        {
            var config = new ConfigFile();
            if (config.Load(SettingsPath) != Error.Ok)
            {
                return;
            }
            MasterVolume = Mathf.Clamp((float)config.GetValue(Section, "master", MasterVolume), 0f, 1f);
            MusicVolume = Mathf.Clamp((float)config.GetValue(Section, "music", MusicVolume), 0f, 1f);
            EffectsVolume = Mathf.Clamp((float)config.GetValue(Section, "effects", EffectsVolume), 0f, 1f);
            Muted = (bool)config.GetValue(Section, "muted", Muted);
        }

        private void SaveSettings()
        {
            var config = new ConfigFile();
            config.Load(SettingsPath); // keep any other section
            config.SetValue(Section, "master", MasterVolume);
            config.SetValue(Section, "music", MusicVolume);
            config.SetValue(Section, "effects", EffectsVolume);
            config.SetValue(Section, "muted", Muted);
            config.Save(SettingsPath);
        }
    }
}
