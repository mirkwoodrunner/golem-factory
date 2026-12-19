using System.Collections.Generic;
using System.Linq;
using Godot;
using GolemFactory.Audio;
using GolemFactory.Buildings;
using GolemFactory.Diagnostics;
using GolemFactory.Economy;
using GolemFactory.Golems;
using GolemFactory.PunchCards;
using GolemFactory.UI;
using GolemFactory.World;
using CoreVector2Int = GolemFactory.Compat.Vector2Int;

namespace GolemFactory.Nodes.Scenarios
{
    /// <summary>
    /// The sound, end to end (docs/audio-design.md §7), on the dummy audio driver and with the
    /// Master bus muted: it checks what was asked to play, never what was heard. Every slot in
    /// <c>audio.json</c> loads and the buses exist; the <c>golem-motion</c> row, run as its
    /// fixture, asks for each chassis's work sound, and nothing once the clock is paused; and
    /// the Workbench's card snap, Engage and Patent, a Claim, placing, demolishing and
    /// collecting each ask for theirs. The music (docs/music-design.md): a piece is playing, its
    /// layers' volumes change while it plays (the Music bus falls silent with none, and comes back),
    /// a rest follows its end, and with the tower's first stage built in the rest, the next piece is
    /// the one that joined with it, heard from its top. Every piece's files load.
    /// </summary>
    public sealed class AudioScenario : IScenario
    {
        private const int PausedFrames = 90;

        private readonly GolemMotionScenario _row = new GolemMotionScenario();
        private readonly List<string> _problems = new List<string>();
        private SandboxWorld _world;
        private AudioNode _audio;
        private int _phase;
        private int _pausedFrames;
        private int _workBeforePause;
        private string _rowVerdict;
        private int _music;
        private int _musicFrames;
        private ulong _musicSince;
        private float _musicPosition;
        private float _musicPeak = -200f;
        private string _musicVerdict;

        /// <summary>The piece that joins with the tower's first stage (<c>joinsAtStage</c> in audio.json).</summary>
        private const string JoinsWithStageOne = "music.belts";

        /// <summary>Real milliseconds to listen for: the mix runs on the wall clock, and a headless frame takes less.</summary>
        private const ulong ListenMsec = 400;

        private static readonly string[] WorkSlots =
            { "work.stamp", "work.fast-stamp", "work.tug", "work.heave", "work.lunge", "work.launch" };

        public void Begin(ScenarioRunner runner)
        {
            _world = runner.World.Sandbox;
            _audio = AudioNode.Find(runner);
            CheckLoaded();
            _row.Begin(runner);
        }

        public ScenarioResult? Step(double delta)
        {
            switch (_phase)
            {
                case 0:
                {
                    // The golem-motion row, as the fixture: every chassis at its signature verb.
                    ScenarioResult? row = _row.Step(delta);
                    if (row == null)
                    {
                        return null;
                    }
                    if (!row.Value.Passed)
                    {
                        return new ScenarioResult(false, "the golem-motion fixture failed: " + row.Value.Report);
                    }
                    _rowVerdict = string.Join(", ", WorkSlots.Select(s => $"{s} x{_world.Audio.Requested(s)}"));
                    foreach (string slot in WorkSlots.Where(s => _world.Audio.Requested(s) == 0))
                    {
                        _problems.Add($"no {slot} while its golem worked");
                    }
                    _phase = 3;
                    return null;
                }
                case 3:
                    if (!StepMusic())
                    {
                        return null;
                    }
                    _workBeforePause = WorkSlots.Sum(_world.Audio.Requested);
                    _world.Clock.Pause();
                    _phase = 1;
                    return null;
                case 1:
                    // Paused: the golems hold still, and so does their sound (invariant 3).
                    if (++_pausedFrames < PausedFrames)
                    {
                        return null;
                    }
                    int paused = WorkSlots.Sum(_world.Audio.Requested) - _workBeforePause;
                    if (paused != 0)
                    {
                        _problems.Add($"{paused} work sounds while paused");
                    }
                    _world.Clock.Play();
                    CheckPlayerSounds();
                    _phase = 2;
                    return null;
                default:
                    return _problems.Count > 0
                        ? new ScenarioResult(false, string.Join("; ", _problems))
                        : new ScenarioResult(true, $"{_audio.LoadedSlots} slots loaded; {_rowVerdict}; {_musicVerdict}; " +
                            "none while paused; snap, engage, patent, claim, place, demolish, collect each asked for");
            }
        }

        /// <summary>The music, one step a frame; true when it's done (problems are noted, not fatal here).</summary>
        private bool StepMusic()
        {
            MusicPlan plan = _world.Audio.Music;
            const string piece = "music.workshop";
            int bus = AudioServer.GetBusIndex("Music");
            float peak = Mathf.Max(AudioServer.GetBusPeakVolumeLeftDb(bus, 0), AudioServer.GetBusPeakVolumeRightDb(bus, 0));
            bool Listened() => Time.GetTicksMsec() - _musicSince >= ListenMsec;
            void Listen()
            {
                _musicSince = Time.GetTicksMsec();
                _musicPeak = -200f;
            }
            // The second half of a listen only: the mix's buffer still holds what played before a change.
            if (Time.GetTicksMsec() - _musicSince >= ListenMsec / 2)
            {
                _musicPeak = Mathf.Max(_musicPeak, peak);
            }
            _musicFrames++;
            switch (_music)
            {
                case 0:
                    // The row ran for longer than the wait before the first piece.
                    if (plan.Playing != piece || _audio.MusicPlaying != piece)
                    {
                        _problems.Add($"the plan plays {plan.Playing ?? "nothing"} and the player {_audio.MusicPlaying ?? "nothing"}, not {piece}");
                        return true;
                    }
                    for (int layer = 1; layer <= AudioRules.MusicLayerCount; layer++)
                    {
                        float want = AudioRules.SliderToDb(_audio.LayerLevel(layer));
                        if (Mathf.Abs(_audio.MusicLayerDb(layer) - want) > 0.05f)
                        {
                            _problems.Add($"layer {layer} is at {_audio.MusicLayerDb(layer):F1} dB, not {want:F1}");
                        }
                    }
                    _musicPosition = _audio.MusicPosition;
                    Listen();
                    _music = 1;
                    return false;
                case 1:
                    // It plays: the file moves on, and the Music bus is heard.
                    if (!Listened())
                    {
                        return false;
                    }
                    float loud = _musicPeak;
                    if (_audio.MusicPosition <= _musicPosition)
                    {
                        _problems.Add($"the piece stands at {_audio.MusicPosition:F2} s");
                    }
                    if (loud < -60f)
                    {
                        _problems.Add($"the Music bus peaks at {loud:F0} dB while the piece plays");
                    }
                    _musicVerdict = $"{piece} heard at {loud:F0} dB";
                    _audio.LayersForCheck = 0;
                    _musicFrames = 0;
                    _music = 2;
                    return false;
                case 2:
                    // No layer: the piece plays on, silent, so the layers' volumes reach the mix as it plays.
                    if (_musicFrames == (int)(AudioRules.LayerFadeSeconds * 60f) + 10)
                    {
                        Listen();
                    }
                    if (_musicFrames < (int)(AudioRules.LayerFadeSeconds * 60f) + 10 || !Listened())
                    {
                        return false;
                    }
                    if (_audio.MusicPlaying != piece)
                    {
                        _problems.Add("the piece stopped when its layers did");
                    }
                    if (_musicPeak > -70f)
                    {
                        _problems.Add($"with no layer the Music bus still peaks at {_musicPeak:F0} dB");
                    }
                    _musicVerdict += $", {_musicPeak:F0} dB with no layer";
                    _audio.LayersForCheck = null;
                    _musicFrames = 0;
                    _music = 3;
                    return false;
                case 3:
                    if (_musicFrames == (int)(AudioRules.LayerFadeSeconds * 60f) + 10)
                    {
                        Listen();
                    }
                    if (_musicFrames < (int)(AudioRules.LayerFadeSeconds * 60f) + 10 || !Listened())
                    {
                        return false;
                    }
                    if (_musicPeak < -60f)
                    {
                        _problems.Add($"the layers came back but the Music bus peaks at {_musicPeak:F0} dB");
                    }
                    _musicVerdict += $", {_musicPeak:F0} dB back";
                    // To the piece's end, on the director's clock as a long frame would: a rest.
                    _world.Audio.Update(plan.Left + 0.01f, null, null, 0);
                    if (!plan.Resting)
                    {
                        _problems.Add("no rest after the piece");
                    }
                    _musicFrames = 0;
                    _music = 4;
                    return false;
                case 4:
                    if (_musicFrames < (int)(AudioRules.RestFadeSeconds * 60f) + 10)
                    {
                        return false;
                    }
                    if (_audio.MusicPlaying != null)
                    {
                        _problems.Add("the player still plays in the rest");
                    }
                    float rest = plan.Left;
                    // The tower's first stage is built in the rest: its piece joins and comes next (docs/music-design.md §2).
                    _world.ClockTower.Site.RestoreProgress(1, 0L, false);
                    _world.Audio.Update(plan.Left + 0.01f, null, null, 0);
                    _musicVerdict += $", a {rest:F0} s rest";
                    _music = 5;
                    return false;
                case 5:
                    // The next piece, from its top.
                    if (plan.Started != 2 || plan.Playing != JoinsWithStageOne || _audio.MusicPlaying != JoinsWithStageOne)
                    {
                        _problems.Add($"after the rest and stage 1 the plan plays {plan.Playing ?? "nothing"} (piece {plan.Started}), the player {_audio.MusicPlaying ?? "nothing"}");
                        return true;
                    }
                    if (_audio.MusicPosition > 1f)
                    {
                        _problems.Add($"the next piece began {_audio.MusicPosition:F1} s in");
                    }
                    _musicPosition = _audio.MusicPosition;
                    Listen();
                    _music = 6;
                    return false;
                default:
                    if (!Listened())
                    {
                        return false;
                    }
                    if (_audio.MusicPosition <= _musicPosition || _musicPeak < -60f)
                    {
                        _problems.Add($"{JoinsWithStageOne} stands at {_audio.MusicPosition:F2} s, the Music bus at {_musicPeak:F0} dB");
                    }
                    _world.ClockTower.Site.RestoreProgress(0, 0L, false);
                    _musicVerdict += $", then stage 1's {JoinsWithStageOne} from its top at {_musicPeak:F0} dB";
                    return true;
            }
        }

        private void CheckLoaded()
        {
            if (_audio == null)
            {
                _problems.Add("no AudioNode in the scene");
                return;
            }
            if (!_audio.Silent)
            {
                _problems.Add("a scenario run isn't silent");
            }
            if (_audio.MissingSlots.Count > 0)
            {
                _problems.Add("no file for " + string.Join(", ", _audio.MissingSlots));
            }
            foreach (string piece in _world.Audio.Music.Pieces)
            {
                if (_audio.PieceSeconds(piece) < 60f)
                {
                    _problems.Add($"{piece} lasts {_audio.PieceSeconds(piece):F0} s");
                }
            }
            if (_audio.LoadedSlots != _world.Audio.Slots.Count)
            {
                _problems.Add($"{_audio.LoadedSlots} of {_world.Audio.Slots.Count} slots loaded");
            }
            foreach (string bus in AudioNode.Buses)
            {
                if (AudioServer.GetBusIndex(bus) < 0)
                {
                    _problems.Add($"no {bus} bus");
                }
            }
            if (AudioServer.GetBusSend(AudioServer.GetBusIndex("UI")) != "Effects")
            {
                _problems.Add("the UI bus doesn't go through Effects");
            }
        }

        /// <summary>Each of the player's moments asks for its sound, once.</summary>
        private void CheckPlayerSounds()
        {
            AudioDirector audio = _world.Audio;
            void Expect(string slot, System.Action act, string what)
            {
                // A long enough wait that the copy cap has freed the slot.
                audio.Update(10f, null, null, 0);
                int before = audio.Requested(slot);
                act();
                if (audio.Requested(slot) != before + 1)
                {
                    _problems.Add($"{what} asked for {audio.Requested(slot) - before} {slot}");
                }
            }

            // Engage first, on a golem's own program, so the draft is one the lever takes.
            WorkbenchSession bench = _world.Workbench;
            bench.RetargetGolem(_world.Golems.First());
            Expect(AudioRules.Engage, () =>
            {
                if (!bench.Engage())
                {
                    _problems.Add("Engage refused: " + bench.StatusText);
                }
            }, "Engage");
            Expect(AudioRules.Patent, () => bench.Patent(), "Patent");
            AppendageActionDefinition card = _world.Definitions.Appendages["PushOutput"];
            Expect(AudioRules.CardSnap, () => bench.HandleDrop(WorkbenchCardRef.FromVault(card), WorkbenchZone.Socket(1)), "a card dropped in a socket");

            GolemFactory.AssemblyLine.DraftableCardDefinition offer = _world.AssemblyLine?.Offers.FirstOrDefault();
            if (offer != null)
            {
                EndgameLoad.Grant(_world, GolemFactory.AssemblyLine.AssemblyLineState.PriceOf(offer));
                Expect(AudioRules.Claim, () =>
                {
                    if (!_world.AssemblyLineBoard.Claim(offer))
                    {
                        _problems.Add("Claim refused: " + _world.AssemblyLineBoard.Status);
                    }
                }, "Claim");
            }
            else
            {
                _problems.Add("no card on the Assembly Line to claim");
            }

            var cell = new CoreVector2Int(-7, -12);
            PlaceableBuilding pipe = _world.Placeables.Single(p => p.Key == "SteamPipePrefab").Prefab;
            EndgameLoad.Grant(_world, pipe.Cost);
            _world.Build.SetActivePrefab(pipe);
            Expect(AudioRules.Place, () => _world.Build.PlaceOrRemove(cell), "placing a pipe");
            Expect(AudioRules.Demolish, () => _world.Build.PlaceOrRemove(cell), "demolishing it");
            _world.Build.CancelPlacement();

            ICrate crate = _world.Build.Buildings.Select(b => b.GetPart<ICrate>()).First(c => c != null);
            crate.Buffer.Deposit(ItemType.Coke, 2);
            Expect(AudioRules.Collect, () => _world.Interactor.TryCollect(crate), "collecting from a crate");
        }
    }
}
