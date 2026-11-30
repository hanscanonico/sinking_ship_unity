using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The match as heard (the Godot game's MatchAudio, D12). Every step MatchLoop takes,
    /// CuePlanner turns the two snapshots, the step's events and her pose into cues, and they
    /// play — in the head for the seat whose eyes the view is in, from where they happen for
    /// everyone and everything else —; each bonus aboard hums where it lies, and the finder
    /// pings from the one nearest the seat heard through (BonusSeeker). Under them the sea,
    /// the wind, the sea rushing in and the water lapping in the listener's cell follow the
    /// ears' height over the water, her pace and whether they stand in a room (AmbienceMix):
    /// the room's reverb and the hull's muffling ease across a doorway, and with the ears
    /// under, everything is heard through the water. The ears are the camera's (its
    /// AudioListener). On the menu only the sea and the wind sound, and the menu's tune; in a
    /// match the match's. Reads snapshots, events and the pose only (D5); nothing it does
    /// reaches the sim. Silent over a capture.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class MatchAudio : MonoBehaviour
    {
        /// <summary>How many cues may sound at once from places, and in the head.</summary>
        public const int PlacedVoices = 32;
        public const int HeadVoices = 8;

        public const string Sea = "beds/sea";
        public const string Wind = "beds/wind";
        public const string Rush = "beds/rush";

        /// <summary>The water lapping in a part-flooded room: the sea's bed, pitched up.</summary>
        public const float LapPitch = 1.4f;

        /// <summary>Seconds the mix takes from open deck to enclosed, and the cues to go muffled as the ears go under.</summary>
        public const float EncloseSeconds = 0.25f;
        public const float UnderSeconds = 0.15f;

        /// <summary>A sound's level and pitch vary this much either way, so no two alike sound the same.</summary>
        public const float PitchGive = 0.08f;
        public const float LevelGiveDb = 1.5f;

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        [SerializeField]
        private SoundKit kit = null!;

        private readonly List<Voice> _placed = new List<Voice>();
        private readonly List<AudioSource> _head = new List<AudioSource>();
        private readonly Dictionary<Vec3, AudioSource> _hums = new Dictionary<Vec3, AudioSource>();
        private readonly Dictionary<string, int> _lastPick = new Dictionary<string, int>();
        private readonly BonusSeeker _seeker = new BonusSeeker();
        private CuePlanner? _planner;
        private RoomIndex? _rooms;
        private AudioSource? _sea;
        private AudioSource? _wind;
        private AudioSource? _rush;
        private AudioSource? _lap;
        private AudioLowPassFilter? _seaFilter;
        private AudioLowPassFilter? _windFilter;
        private Voice? _seek;
        private int _nextPlaced;
        private int _nextHead;
        private float _enclosure;
        private double _cueHz = AmbienceMix.OpenHz;
        private int _mixedTick = -1;
        private double _sinkRate;
        private double _cellRise;
        private double _cellDepth = double.NegativeInfinity;

        private void Start()
        {
            if (loop.Arguments.Capture.Length != 0)
            {
                return;
            }

            MusicPlayer.Play(kit, loop.InMenu ? MusicPlayer.Menu : MusicPlayer.Match, loop.InMenu ? MusicPlayer.MenuDb : MusicPlayer.MatchDb);
            _sea = Bed(Sea, 1f, out _seaFilter);
            _wind = Bed(Wind, 1f, out _windFilter);
            MatchSim? sim = loop.Sim;
            if (sim == null || loop.InMenu)
            {
                return;
            }

            for (int voice = 0; voice < PlacedVoices; voice++)
            {
                _placed.Add(new Voice(gameObject, true));
            }

            for (int voice = 0; voice < HeadVoices; voice++)
            {
                AudioSource head = Source(new GameObject("Head"), false);
                _head.Add(head);
            }

            _seek = new Voice(gameObject, true);
            _seek.Carry(AudioCue.CueKind.Seek);
            _seek.Source.clip = kit.Clip(SoundBank.Files(AudioCue.CueKind.Seek)[0]);
            _rush = Bed(Rush, 1f, out _);
            _lap = Bed(Sea, LapPitch, out _);
            _rooms = new RoomIndex(sim.Config.Ship);
            _planner = new CuePlanner(sim.Config, sim.Surfaces, sim.Schedule, loop.LocalSeat);
            loop.Stepped += OnStepped;
        }

        private void OnDestroy()
        {
            loop.Stepped -= OnStepped;
        }

        private void OnStepped(Dictionary<string, object> previous, Dictionary<string, object> current, List<SimEvent> events)
        {
            if (_planner == null)
            {
                return;
            }

            _planner.ListenerSeat = view.EyeSeatShown;
            foreach (AudioCue cue in _planner.Plan(previous, current, events))
            {
                Play(cue, current);
            }
        }

        private void LateUpdate()
        {
            MatchSim? sim = loop.Sim;
            Camera? camera = Camera.main;
            if (sim == null || camera == null || _sea == null)
            {
                return;
            }

            Vector3 eye = camera.transform.position;
            double aboveSea = eye.y - MatchView.EyeHeight;
            int tick = loop.Tick();
            int piece = EyePiece();
            ShipPose pose = sim.Schedule.PoseAt(tick).OfPiece(piece);
            Vec3 inShip = pose.Transform.AffineInverse() * Axes.ToSim(eye);
            bool under = pose.WaterLevel(inShip) > Axes.ToSim(eye).Y;
            if (tick != _mixedTick)
            {
                _mixedTick = tick;
                ReadSinking(sim, tick, piece, inShip);
            }

            _enclosure = Mathf.MoveTowards(_enclosure, Enclosed(), Time.deltaTime / EncloseSeconds);
            _sea.volume = Linear(AmbienceMix.SeaDb(aboveSea));
            _seaFilter!.cutoffFrequency = (float)AmbienceMix.SeaCutoffHz(aboveSea);
            _wind!.volume = Linear(AmbienceMix.WindDb(aboveSea, _enclosure, under));
            _windFilter!.cutoffFrequency = (float)AmbienceMix.OutsideCutoffHz(_enclosure, under);
            if (_planner == null)
            {
                return;
            }

            _rush!.volume = Linear(Math.Max(AmbienceMix.RushDb(_sinkRate, aboveSea), AmbienceMix.CellRushDb(_cellRise, under)));
            _lap!.volume = Linear(AmbienceMix.LapLevelDb(_cellDepth, under));

            // The cues' cutoff moves evenly in octaves, as the ear hears a cutoff move.
            double goal = Math.Log(AmbienceMix.CueCutoffHz(under), 2.0);
            double octaves = Math.Log(AmbienceMix.OpenHz / AmbienceMix.UnderCueHz, 2.0);
            double now = Math.Log(_cueHz, 2.0);
            now = goal > now ? Math.Min(goal, now + (octaves * Time.deltaTime / UnderSeconds)) : Math.Max(goal, now - (octaves * Time.deltaTime / UnderSeconds));
            _cueHz = Math.Pow(2.0, now);
            foreach (Voice voice in _placed)
            {
                voice.Room(_enclosure, (float)_cueHz);
            }

            // A bonus hums and pings from the piece of her it lies on, not the listener's.
            ShipPose whole = sim.Schedule.PoseAt(tick);
            KeepHumming(sim, whole);
            KeepSeeking(sim, whole);
        }

        /// <summary>
        /// Her pace, and the listener's own cell — the water climbing it and how deep it stands
        /// —, read once a tick; once she has parted, the cell of the piece of her the listener
        /// stands on, in that piece's own cells.
        /// </summary>
        private void ReadSinking(MatchSim sim, int tick, int piece, Vec3 inShip)
        {
            SinkSchedule schedule = sim.Schedule;
            ShipPose whole = schedule.PoseAt(tick);
            ShipPose wholeBefore = schedule.PoseAt(Math.Max(0, tick - Ticks.Rate));
            _sinkRate = whole.Sink - wholeBefore.Sink;
            _cellRise = 0.0;
            _cellDepth = double.NegativeInfinity;
            ShipPose pose = whole.OfPiece(piece);
            ShipPose before = wholeBefore.Pieces.Count == whole.Pieces.Count ? wholeBefore.OfPiece(piece) : pose;
            if (pose.Cells == null)
            {
                return;
            }

            int cell = pose.CellAt(inShip);
            if (cell == CellMap.None || cell >= pose.Levels.Length)
            {
                return;
            }

            if (before.Levels.Length == pose.Levels.Length)
            {
                _cellRise = AmbienceMix.CellRise(pose, before, cell);
            }

            _cellDepth = pose.Levels[cell] - pose.WorldHeight(new Vec3(inShip.X, pose.Cells.FloorOf(cell), inShip.Z));
        }

        /// <summary>The piece of her the eyes the view is in stand on: 0 while she is whole, out, or from no seat's eyes.</summary>
        private int EyePiece()
        {
            int seat = view.EyeSeatShown;
            if (loop.Current.Count == 0)
            {
                return 0;
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)loop.Current["seats"];
            if (seat < 0 || seat >= seats.Count || (bool)seats[seat]["out"])
            {
                return 0;
            }

            int piece = (int)seats[seat]["piece"];
            ShipPose pose = loop.Sim!.Schedule.PoseAt(loop.Tick());
            return piece >= 0 && piece < Math.Max(1, pose.Pieces.Count) ? piece : 0;
        }

        /// <summary>How enclosed the listener's feet are: 1 in one of her rooms, 0 on open deck, out, or from no seat's eyes.</summary>
        private float Enclosed()
        {
            int seat = view.EyeSeatShown;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)loop.Current["seats"];
            if (_rooms == null || seat < 0 || seat >= seats.Count || (bool)seats[seat]["out"])
            {
                return 0f;
            }

            return _rooms.RoomAt((Vec3)seats[seat]["pos"], loop.Sim!.Config.Rules.StepHeight) != -1 ? 1f : 0f;
        }

        private void Play(AudioCue cue, Dictionary<string, object> current)
        {
            AudioClip? clip = Pick(cue);
            if (clip == null)
            {
                return;
            }

            double level = SoundBank.Db(cue.Kind) + AmbienceMix.LinearToDb(cue.Gain) + UnityEngine.Random.Range(-LevelGiveDb, LevelGiveDb);
            double pitch = SoundBank.Pitch(cue.Kind) * (1f + UnityEngine.Random.Range(-PitchGive, PitchGive));
            if (cue.Heavy)
            {
                level += SoundBank.HeavyDb;
                pitch *= SoundBank.HeavyPitch;
            }

            if (cue.Positional)
            {
                int at = Idle(_placed.ConvertAll(voice => voice.Source), _nextPlaced);
                _nextPlaced = (at + 1) % _placed.Count;
                Voice voice = _placed[at];
                voice.Carry(cue.Kind);
                voice.Source.transform.position = World(cue);
                voice.Source.clip = clip;
                voice.Source.volume = Linear(level);
                voice.Source.pitch = (float)pitch;
                voice.Source.Play();
                return;
            }

            int inHead = Idle(_head, _nextHead);
            _nextHead = (inHead + 1) % _head.Count;
            AudioSource head = _head[inHead];
            head.clip = clip;
            head.volume = Linear(level + (cue.Seat >= 0 ? SoundBank.InHeadDb : 0.0));
            head.pitch = (float)pitch;
            head.Play();
        }

        /// <summary>One of a cue's files, never the same one twice running.</summary>
        private AudioClip? Pick(AudioCue cue)
        {
            string[] files = SoundBank.Files(cue.Kind, cue.On);
            string key = cue.Kind + "/" + cue.On;
            _lastPick.TryGetValue(key, out int last);
            int pick = files.Length < 2 ? 0 : (last + UnityEngine.Random.Range(1, files.Length)) % files.Length;
            _lastPick[key] = pick;
            return kit.Clip(files[pick]);
        }

        /// <summary>Where a cue sounds in the world: its point in the space of its piece of her, as her pose stands that piece now.</summary>
        private Vector3 World(AudioCue cue)
        {
            ShipPose pose = loop.Sim!.Schedule.PoseAt(loop.Tick());
            return Axes.Point(pose.OfPiece(cue.Piece).Transform * cue.Position);
        }

        /// <summary>A voice humming at each bonus aboard, the same one for as long as it lies there, on the piece of her it lies along (FxPieces).</summary>
        private void KeepHumming(MatchSim sim, ShipPose pose)
        {
            List<AudioCue> hums = _planner!.Hums(loop.Current);
            HashSet<Vec3> kept = new HashSet<Vec3>();
            foreach (AudioCue hum in hums)
            {
                kept.Add(hum.Position);
                if (!_hums.TryGetValue(hum.Position, out AudioSource voice))
                {
                    Voice made = new Voice(gameObject, true);
                    made.Carry(AudioCue.CueKind.Hum);
                    voice = made.Source;
                    voice.clip = kit.Clip(SoundBank.Files(AudioCue.CueKind.Hum)[0]);
                    voice.loop = true;
                    voice.volume = Linear(SoundBank.Db(AudioCue.CueKind.Hum));
                    voice.Play();
                    _hums[hum.Position] = voice;
                }

                voice.transform.position = Axes.Point(FxPieces.At(sim.Schedule, pose, hum.Position).Transform * hum.Position);
            }

            List<Vec3> gone = new List<Vec3>();
            foreach (KeyValuePair<Vec3, AudioSource> hum in _hums)
            {
                if (!kept.Contains(hum.Key))
                {
                    Destroy(hum.Value.gameObject);
                    gone.Add(hum.Key);
                }
            }

            foreach (Vec3 at in gone)
            {
                _hums.Remove(at);
            }
        }

        /// <summary>Pings from the bonus aboard nearest the seat heard through, quicker and higher the nearer it is.</summary>
        private void KeepSeeking(MatchSim sim, ShipPose pose)
        {
            ShipLayout layout = sim.Config.Ship;
            int seat = view.EyeSeatShown;
            int sought = BonusSeeker.Sought(loop.Current, layout, seat);
            if (sought == -1)
            {
                _seeker.Ping(Time.deltaTime, double.PositiveInfinity);
                return;
            }

            List<Dictionary<string, object>> bonuses = (List<Dictionary<string, object>>)loop.Current["bonuses"];
            Vec3 at = layout.BonusSpots[(int)bonuses[sought]["spot"]].Point;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)loop.Current["seats"];
            double distance = ((Vec3)seats[seat]["pos"]).DistanceTo(at);
            _seek!.Source.transform.position = Axes.Point(FxPieces.At(sim.Schedule, pose, at).Transform * at);
            if (_seeker.Ping(Time.deltaTime, distance))
            {
                _seek.Source.volume = Linear(SoundBank.Db(AudioCue.CueKind.Seek));
                _seek.Source.pitch = (float)BonusSeeker.Pitch(distance);
                _seek.Source.Play();
            }
        }

        /// <summary>The first of the voices from one on that has finished, so a crowd's footfalls do not cut off a groan still sounding; that one when all are busy.</summary>
        private static int Idle(List<AudioSource> voices, int from)
        {
            for (int offset = 0; offset < voices.Count; offset++)
            {
                int index = (from + offset) % voices.Count;
                if (!voices[index].isPlaying)
                {
                    return index;
                }
            }

            return from;
        }

        /// <summary>A bed: a sound looping in the head, silent until the mix gives it a level, with a low-pass to dull it.</summary>
        private AudioSource Bed(string named, float pitch, out AudioLowPassFilter filter)
        {
            GameObject made = new GameObject("Bed " + named);
            made.transform.SetParent(transform, false);
            AudioSource bed = Source(made, false);
            bed.clip = kit.Clip(named);
            bed.loop = true;
            bed.pitch = pitch;
            bed.volume = 0f;
            filter = made.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = (float)AmbienceMix.OpenHz;
            if (bed.clip != null)
            {
                bed.time = UnityEngine.Random.Range(0f, bed.clip.length);
                bed.Play();
            }

            return bed;
        }

        private AudioSource Source(GameObject made, bool placed)
        {
            if (made.transform.parent == null)
            {
                made.transform.SetParent(transform, false);
            }

            AudioSource source = made.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = placed ? 1f : 0f;
            source.dopplerLevel = 0f;
            return source;
        }

        /// <summary>A level as a source's volume, under the effects' setting.</summary>
        private static float Linear(double db) => db <= AmbienceMix.SilentDb ? 0f : (float)AmbienceMix.DbToLinear(db) * GameSettings.Current.effects;

        /// <summary>A voice that sounds from a place: its source, and the room's reverb and the water's muffling on it.</summary>
        private sealed class Voice
        {
            public readonly AudioSource Source;
            private readonly AudioLowPassFilter _muffle;
            private readonly AudioReverbFilter _reverb;

            public Voice(GameObject under, bool placed)
            {
                GameObject made = new GameObject("Voice");
                made.transform.SetParent(under.transform, false);
                Source = made.AddComponent<AudioSource>();
                Source.playOnAwake = false;
                Source.spatialBlend = placed ? 1f : 0f;
                Source.dopplerLevel = 0f;
                Source.rolloffMode = AudioRolloffMode.Custom;
                _muffle = made.AddComponent<AudioLowPassFilter>();
                _muffle.cutoffFrequency = (float)AmbienceMix.OpenHz;
                _reverb = made.AddComponent<AudioReverbFilter>();
                _reverb.reverbPreset = AudioReverbPreset.Room;
                _reverb.enabled = false;
            }

            /// <summary>Carries as a kind does: full at its near distance, falling off as near over distance, silent past its far.</summary>
            public void Carry(AudioCue.CueKind kind)
            {
                float near = (float)SoundBank.Near(kind);
                float far = Mathf.Max(near * 1.5f, (float)SoundBank.Far(kind));
                Source.minDistance = near;
                Source.maxDistance = far;
                Keyframe[] keys = new Keyframe[9];
                for (int at = 0; at < keys.Length - 1; at++)
                {
                    float distance = Mathf.Lerp(near, far, at / (float)(keys.Length - 1));
                    keys[at] = new Keyframe(distance / far, near / distance);
                }

                keys[keys.Length - 1] = new Keyframe(1f, 0f);
                AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 1f));
                foreach (Keyframe key in keys)
                {
                    curve.AddKey(key);
                }

                Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
            }

            /// <summary>The room's reverb as enclosed as the listener is, and the water's muffling.</summary>
            public void Room(float enclosure, float cutoffHz)
            {
                bool wet = enclosure > 0f;
                if (_reverb.enabled != wet)
                {
                    _reverb.enabled = wet;
                }

                if (wet)
                {
                    _reverb.room = Mathf.Lerp(-10000f, -1000f, (float)AmbienceMix.ReverbWet(enclosure) / (float)AmbienceMix.EnclosedWet);
                }

                _muffle.cutoffFrequency = cutoffHz;
            }
        }
    }
}
