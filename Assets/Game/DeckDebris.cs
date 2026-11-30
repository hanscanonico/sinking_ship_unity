using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Bits of wreckage on her decks (the Godot game's DeckDebris): splinters of plank a deck
    /// giving way throws up to rain down on the open decks round it — and on the deck before
    /// the eye, so a player looking away still sees them land and skitter on across the
    /// planks —, bouncing and coming to rest; loose gear a lurch or the plunge sends sliding
    /// down a deck from ahead of the eye till it fetches up against what stands in its way;
    /// and the deck's own wreckage falling to the floor beneath it (Chunks). Each lies a
    /// moment, then shrinks away. Small and low, gone in a few seconds, and nothing here is a
    /// surface (D6): drawn only. In ship space — it hangs under what follows her pose as
    /// drawn —, its decks her layout's, her cells saying what is under the open sky. At most
    /// Cap pieces; once every one is out, the one out longest goes again. It goes by the
    /// match's clock (Advance), as the sinking's grains do.
    /// </summary>
    public sealed class DeckDebris : MonoBehaviour
    {
        public const int Cap = 24;

        /// <summary>Pieces a collapse rains round it, and how many of them come down before the eye, this far ahead of it at least and at most, in metres, spread so far round its way, in radians.</summary>
        public const int Rain = 12;
        public const int RainOnEye = 8;
        public const double BeforeEyeLeast = 2.0;
        public const double BeforeEyeMost = 6.0;
        public const double EyeSpread = 0.7;

        /// <summary>Pieces a slide sends down the deck, how far ahead of the eye they start at least and at most, how far they slide at most and at least, in steps of how far, and for how long.</summary>
        public const int Slides = 6;
        public const double SlideAheadLeast = 1.5;
        public const double SlideAheadMost = 7.0;
        public const double SlideReach = 2.2;
        public const double SlideLeast = 0.5;
        public const double SlideStep = 0.25;
        public const double SlideSeconds = 1.3;

        /// <summary>A piece come down before the eye skitters on the way it flew, this far at most, slowing from this fast, in metres and m/s, until it stops.</summary>
        public const double Skitter = 1.8;
        public const double SkitterSpeed = 3.0;

        /// <summary>How high over its start a thrown piece climbs, at least and at most, in metres.</summary>
        public const double ApexLeast = 1.2;
        public const double ApexMost = 3.0;

        /// <summary>
        /// A landing piece keeps this share of its fall speed as it bounces, this many times, in
        /// place where it was aimed: the Godot game's kept a twentieth of its speed across the
        /// deck too, which could bounce it off the edge of the deck it was aimed at, or skitter it
        /// on from there over no deck at all.
        /// </summary>
        public const double Bounce = 0.3;
        public const int Bounces = 2;

        /// <summary>A piece comes down only where the deck it lands on reaches this far round it.</summary>
        public const double Footing = 0.4;

        /// <summary>Seconds a piece lies still, then takes to shrink away.</summary>
        public const double Rest = 1.8;
        public const double Shrink = 0.5;

        /// <summary>A splinter of plank (ship axes: along her, up, across), and how fast it tumbles in the air, radians a second.</summary>
        public static readonly Vec3 Piece = new Vec3(0.3, 0.05, 0.11);
        public const double Tumble = 9.0;

        /// <summary>Tries at finding a clear place for a piece before giving it up.</summary>
        public const int Tries = 6;

        /// <summary>
        /// A deck's own wreckage falling to the floor beneath it (the Godot game's CHUNKS, there
        /// a particle burst): ChunkCount planks of Chunk thrown up off the deck at ChunkSpeed
        /// least to most, gone as they reach the floor, at most ChunkSeconds in the air.
        /// </summary>
        public const int ChunkCount = 20;
        public static readonly Vec3 Chunk = new Vec3(1.2, 0.1, 0.22);
        public const double ChunkSpeedLeast = 0.4;
        public const double ChunkSpeedMost = 2.0;
        public const double ChunkSeconds = 1.6;

        /// <summary>A hair's height, as the layout's decks are compared, in metres.</summary>
        public const double Sliver = 0.01;

        private enum State
        {
            Idle,
            Flying,
            Sliding,
            Resting,
        }

        private ShipLayout? _layout;
        private CellMap? _cells;

        /// <summary>The decks that have given way: nothing lands or slides on one.</summary>
        private readonly HashSet<string> _gone = new HashSet<string>();

        private readonly Transform[] _drawn = new Transform[Cap];
        private readonly State[] _state = new State[Cap];

        /// <summary>Ship-local: where each piece is, how fast it goes, the deck it comes down on; its turn in the drawn ship's space and its tumble axis; seconds in its state; bounces left.</summary>
        private readonly Vec3[] _at = new Vec3[Cap];
        private readonly Vec3[] _velocity = new Vec3[Cap];
        private readonly double[] _floor = new double[Cap];
        private readonly Vec3[] _target = new Vec3[Cap];
        private readonly Quaternion[] _turn = new Quaternion[Cap];
        private readonly Vector3[] _axis = new Vector3[Cap];
        private readonly double[] _age = new double[Cap];
        private readonly int[] _bounces = new int[Cap];

        /// <summary>How fast a sliding piece gathers speed down the deck, m/s², and for how long it slides, in seconds.</summary>
        private readonly Vec3[] _pull = new Vec3[Cap];
        private readonly double[] _slidingFor = new double[Cap];

        /// <summary>Ship plane: the run a piece skitters once down, the way and how far; zero for none.</summary>
        private readonly Vec3[] _skid = new Vec3[Cap];

        private readonly Transform[] _chunks = new Transform[ChunkCount];
        private readonly Vec3[] _chunkAt = new Vec3[ChunkCount];
        private readonly Vec3[] _chunkVelocity = new Vec3[ChunkCount];
        private readonly double[] _chunkFloor = new double[ChunkCount];
        private readonly double[] _chunkLeft = new double[ChunkCount];
        private readonly Quaternion[] _chunkTurn = new Quaternion[ChunkCount];
        private readonly Vector3[] _chunkAxis = new Vector3[ChunkCount];
        private readonly float[] _chunkSpin = new float[ChunkCount];
        private int _nextChunk;

        private int _out;
        private System.Random _random = new System.Random(1912);

        /// <summary>Its pieces, made under a parent that follows her pose as drawn (her ship space in Unity's axes), painted in her planks' paint, landing and sliding on a layout's decks.</summary>
        public static DeckDebris Make(Transform parent, Material? planks, ShipLayout layout)
        {
            GameObject made = new GameObject("Debris");
            made.transform.SetParent(parent, false);
            DeckDebris debris = made.AddComponent<DeckDebris>();
            Material[] wood = planks != null ? new[] { planks } : System.Array.Empty<Material>();
            Mesh splinter = BoxMesh("splinter", Piece);
            Mesh chunk = BoxMesh("chunk", Chunk);
            for (int index = 0; index < Cap; index++)
            {
                debris._drawn[index] = MakePiece(made.transform, "Piece " + index, splinter, wood);
            }

            for (int index = 0; index < ChunkCount; index++)
            {
                debris._chunks[index] = MakePiece(made.transform, "Chunk " + index, chunk, wood);
            }

            debris.Setup(layout);
            return debris;
        }

        /// <summary>Lands and slides pieces on a layout's decks; every piece gone.</summary>
        public void Setup(ShipLayout layout)
        {
            _layout = layout;
            _cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            Clear();
        }

        /// <summary>The decks that have given way, as a pose has them: none is landed or slid on.</summary>
        public void Fallen(IEnumerable<string> collapsed)
        {
            _gone.Clear();
            foreach (string name in collapsed)
            {
                _gone.Add(name);
            }
        }

        /// <summary>Every piece gone: a replay sought.</summary>
        public void Clear()
        {
            for (int index = 0; index < Cap; index++)
            {
                _state[index] = State.Idle;
                _age[index] = 0.0;
                if (_drawn[index] != null)
                {
                    _drawn[index].gameObject.SetActive(false);
                }
            }

            for (int index = 0; index < ChunkCount; index++)
            {
                _chunkLeft[index] = 0.0;
                if (_chunks[index] != null)
                {
                    _chunks[index].gameObject.SetActive(false);
                }
            }

            _out = 0;
        }

        /// <summary>How many pieces are out.</summary>
        public int Count => _out;

        /// <summary>How many of a deck's own planks are falling.</summary>
        public int Falling
        {
            get
            {
                int count = 0;
                foreach (double left in _chunkLeft)
                {
                    count += left > 0.0 ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Where every piece lying still on the planks is, ship-local.</summary>
        public List<Vec3> Lying()
        {
            List<Vec3> found = new List<Vec3>();
            for (int index = 0; index < Cap; index++)
            {
                if (_state[index] == State.Resting)
                {
                    found.Add(_at[index]);
                }
            }

            return found;
        }

        /// <summary>How big each piece out is drawn, 0…1, ship-local where it is: for its tests.</summary>
        public List<(Vec3 At, float Scale)> Shown()
        {
            List<(Vec3, float)> found = new List<(Vec3, float)>();
            for (int index = 0; index < Cap; index++)
            {
                if (_state[index] != State.Idle)
                {
                    found.Add((_at[index], _drawn[index] != null ? _drawn[index].localScale.x : 1f));
                }
            }

            return found;
        }

        /// <summary>
        /// Bits of a deck giving way at a ship point thrown up to rain on the open decks within
        /// a reach round it, and some on the deck before an eye at a ship point, so high over
        /// its feet, looking along a way (ship plane, unit; x along her, y across); no eye for
        /// none. Ship-local throughout.
        /// </summary>
        public void RainFrom(Vec3 from, double reach, Vec3? eye, Vec2 looking, double eyeHeight = MatchView.EyeHeight)
        {
            if (_layout == null)
            {
                return;
            }

            for (int index = 0; index < Rain; index++)
            {
                for (int attempt = 0; attempt < Tries; attempt++)
                {
                    bool beforeEye = index < RainOnEye && eye != null;
                    Vec3 target;
                    if (beforeEye)
                    {
                        Vec3 seen = eye!.Value;
                        Vec2 ahead = looking.Rotated(Range(-EyeSpread, EyeSpread));
                        Vec2 spot = new Vec2(seen.X, seen.Z) + (ahead * Range(BeforeEyeLeast, BeforeEyeMost));
                        target = OpenDeck(spot, seen.Y - eyeHeight + 0.3);
                    }
                    else
                    {
                        Vec2 turn = Vec2.FromAngle(Next() * System.Math.PI * 2.0) * Range(1.0, reach);
                        target = OpenDeck(new Vec2(from.X, from.Z) + turn, from.Y);
                    }

                    if (double.IsNaN(target.Y))
                    {
                        continue;
                    }

                    Vec3 skid = Vec3.Zero;
                    if (beforeEye)
                    {
                        Vec2 spot = new Vec2(target.X, target.Z);
                        Vec2 way = (spot - new Vec2(from.X, from.Z)).Normalized();
                        Rect2 room = new Rect2(spot, Vec2.Zero).Grow(Skitter);
                        double run = Reach(spot, way, room, target.Y, Skitter);
                        skid = new Vec3(way.X, 0.0, way.Y) * System.Math.Max(run, 0.0);
                    }

                    Throw(from, target, skid);
                    break;
                }
            }
        }

        /// <summary>
        /// Loose gear sliding down a way (ship plane, unit) of the deck at a height over an area,
        /// from ahead of an eye at a ship point looking along a way, until it fetches up against
        /// whatever stands in its way, SlideReach at most: the longest clear run it found, where
        /// it starts in the ship plane (x, y) and how long it is (z), 0 long for none.
        /// </summary>
        public Vec3 Slide(Rect2 area, double height, Vec2 downhill, Vec3 eye, Vec2 looking)
        {
            Vec3 longest = Vec3.Zero;
            if (_layout == null || (downhill.X == 0.0 && downhill.Y == 0.0))
            {
                return longest;
            }

            for (int slid = 0; slid < Slides; slid++)
            {
                Vec3 run = Runway(area, height, downhill, eye, looking);
                if (run.Z < SlideLeast)
                {
                    continue;
                }

                if (run.Z > longest.Z)
                {
                    longest = run;
                }

                int index = Free();
                _at[index] = new Vec3(run.X, height + (Piece.Y * 0.5), run.Y);
                _floor[index] = height;
                _turn[index] = Quaternion.AngleAxis((float)(Next() * 360.0), Vector3.up);
                _axis[index] = Vector3.up;

                // Gathering speed down the deck from a slow start.
                SetSliding(index, new Vec3(downhill.X, 0.0, downhill.Y) * run.Z, SlideSeconds, 0.4);
                Draw(index, 1f);
            }

            return longest;
        }

        /// <summary>
        /// A deck's own planks falling from it, its middle at a ship point and its half-extent
        /// along her and across, so far down to the floor beneath: thrown up off it and gone as
        /// they come down there, where the deck itself lies wrecked.
        /// </summary>
        public void Fall(Vec3 top, Vec3 half, double drop)
        {
            double seconds = SimMath.Clamp(System.Math.Sqrt(2.0 * System.Math.Max(drop, 0.2) / Flotsam.Gravity) + 0.15, 0.35, ChunkSeconds);
            for (int count = 0; count < ChunkCount / 2; count++)
            {
                int index = _nextChunk;
                _nextChunk = (_nextChunk + 1) % ChunkCount;
                Vec3 way = new Vec3(Range(-0.6, 0.6), 1.0, Range(-0.6, 0.6)).Normalized();
                _chunkAt[index] = top + new Vec3(Range(-half.X, half.X), 0.0, Range(-half.Z, half.Z));
                _chunkVelocity[index] = way * Range(ChunkSpeedLeast, ChunkSpeedMost);
                _chunkFloor[index] = top.Y - drop;
                _chunkLeft[index] = seconds;
                _chunkTurn[index] = Quaternion.AngleAxis((float)(Next() * 360.0), Vector3.up);
                _chunkAxis[index] = new Vector3((float)Range(-1.0, 1.0), (float)Range(-0.3, 0.3), 1f).normalized;
                _chunkSpin[index] = (float)Range(90.0, 360.0);
                _chunks[index].localPosition = Axes.Point(_chunkAt[index]);
                _chunks[index].localRotation = _chunkTurn[index];
                _chunks[index].gameObject.SetActive(true);
            }
        }

        /// <summary>Moves every piece on by so many seconds of the match.</summary>
        public void Advance(float seconds)
        {
            double delta = seconds;
            if (_out > 0)
            {
                for (int index = 0; index < Cap; index++)
                {
                    switch (_state[index])
                    {
                        case State.Flying:
                            Fly(index, delta);
                            break;
                        case State.Sliding:
                            Sliding(index, delta);
                            break;
                        case State.Resting:
                            Resting(index, delta);
                            break;
                    }
                }
            }

            for (int index = 0; index < ChunkCount; index++)
            {
                if (_chunkLeft[index] > 0.0)
                {
                    Plunging(index, delta);
                }
            }
        }

        /// <summary>A clear run down the deck, SlideReach long at most, starting ahead of the eye — before it first, then further round it; under SlideLeast long where none was found.</summary>
        private Vec3 Runway(Rect2 area, double height, Vec2 downhill, Vec3 eye, Vec2 looking)
        {
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                double spread = EyeSpread * (attempt + 1);
                Vec2 ahead = looking.Rotated(Range(-spread, spread));
                Vec2 start = new Vec2(eye.X, eye.Z) + (ahead * Range(SlideAheadLeast, SlideAheadMost));
                double reach = Reach(start, downhill, area, height, SlideReach);
                if (reach >= SlideLeast)
                {
                    return new Vec3(start.X, start.Y, reach);
                }
            }

            return Vec3.Zero;
        }

        /// <summary>How far from a ship-plane start along a way a piece may go over the deck at a height within an area, in SlideSteps and so far at most, before something stands in its way: negative if it may not lie at the start.</summary>
        private double Reach(Vec2 start, Vec2 way, Rect2 area, double height, double most)
        {
            double reach = 0.0;
            while (reach < most && ClearAt(start + (way * reach), area, height))
            {
                reach += SlideStep;
            }

            return reach - SlideStep;
        }

        /// <summary>Sets a piece sliding a run (ship plane) in so many seconds, starting at a share of the run's mean speed: under 1 it gathers speed, at 2 it slows to a stop at the run's end.</summary>
        private void SetSliding(int index, Vec3 run, double seconds, double startShare)
        {
            double reach = run.Length();
            Vec3 way = run / reach;
            double speed = reach / seconds * startShare;
            _state[index] = State.Sliding;
            _velocity[index] = way * speed;
            _pull[index] = way * (2.0 * (reach - (speed * seconds)) / (seconds * seconds));
            _slidingFor[index] = seconds;
            _age[index] = 0.0;
        }

        /// <summary>Whether a piece may lie at a ship-plane spot on the deck at a height over an area: on it, under the open sky, nothing standing there, no step down, and the sea not over it.</summary>
        private bool ClearAt(Vec2 spot, Rect2 area, double height)
        {
            Rect2 room = new Rect2(spot, Vec2.Zero).Grow(Piece.X * 0.5);
            if (!area.Encloses(room) || !Clear(room, height, height + 0.5))
            {
                return false;
            }

            // No deck there at all is a step down too.
            if (!(System.Math.Abs(DeckUnder(spot, height + 0.05) - height) <= 0.02))
            {
                return false;
            }

            Vec3 on = new Vec3(spot.X, height, spot.Y);
            return !UnderSea(on) && Outdoors(on + new Vec3(0.0, 0.3, 0.0));
        }

        /// <summary>Throws a piece from a ship point to come down at another, then skitter on a run (ship plane; zero for none).</summary>
        private void Throw(Vec3 from, Vec3 target, Vec3 skid)
        {
            int index = Free();
            double apex = System.Math.Max(from.Y, target.Y) + Range(ApexLeast, ApexMost);
            double up = System.Math.Sqrt(2.0 * Flotsam.Gravity * (apex - from.Y));
            double flight = (up + System.Math.Sqrt(2.0 * Flotsam.Gravity * (apex - target.Y))) / Flotsam.Gravity;
            Vec3 across = new Vec3(target.X - from.X, 0.0, target.Z - from.Z) / flight;
            _state[index] = State.Flying;
            _at[index] = from;
            _velocity[index] = across + new Vec3(0.0, up, 0.0);
            _floor[index] = target.Y;
            _target[index] = target;
            _bounces[index] = Bounces;
            _skid[index] = skid;
            _turn[index] = Quaternion.AngleAxis((float)(Next() * 360.0), Vector3.up);
            _axis[index] = new Vector3((float)Range(-1.0, 1.0), (float)Range(-0.3, 0.3), 1f).normalized;
            _age[index] = 0.0;
            Draw(index, 1f);
        }

        private void Fly(int index, double delta)
        {
            _age[index] += delta;
            Vec3 velocity = _velocity[index];
            velocity = new Vec3(velocity.X, velocity.Y - (Flotsam.Gravity * delta), velocity.Z);
            Vec3 at = _at[index] + (velocity * delta);
            double lying = _floor[index] + (Piece.Y * 0.5);
            _turn[index] = Quaternion.AngleAxis((float)(Tumble * delta * Mathf.Rad2Deg), _axis[index]) * _turn[index];
            if (at.Y <= lying && velocity.Y < 0.0)
            {
                at = new Vec3(_target[index].X, lying, _target[index].Z);
                if (_bounces[index] > 0)
                {
                    _bounces[index] -= 1;
                    velocity = new Vec3(0.0, -velocity.Y * Bounce, 0.0);
                }
                else
                {
                    Land(index, at);
                    return;
                }
            }

            _velocity[index] = velocity;
            _at[index] = at;
            Draw(index, 1f);
        }

        /// <summary>A piece down flat on the planks, skittering on if it came down before the eye.</summary>
        private void Land(int index, Vec3 at)
        {
            _at[index] = at;
            _state[index] = State.Resting;
            _age[index] = 0.0;
            _turn[index] = Quaternion.AngleAxis(_turn[index].eulerAngles.y, Vector3.up);
            Vec3 skid = _skid[index];
            if (skid.Length() >= SlideLeast)
            {
                SetSliding(index, skid, 2.0 * skid.Length() / SkitterSpeed, 2.0);
            }

            Draw(index, 1f);
        }

        private void Sliding(int index, double delta)
        {
            _age[index] += delta;
            _velocity[index] += _pull[index] * delta;
            _at[index] += _velocity[index] * delta;
            _turn[index] = Quaternion.AngleAxis((float)(1.5 * delta * Mathf.Rad2Deg), Vector3.up) * _turn[index];
            if (_age[index] >= _slidingFor[index])
            {
                _state[index] = State.Resting;
                _age[index] = 0.0;
            }

            Draw(index, 1f);
        }

        private void Resting(int index, double delta)
        {
            _age[index] += delta;
            double left = 1.0 - ((_age[index] - Rest) / Shrink);
            if (left <= 0.0)
            {
                _state[index] = State.Idle;
                _out -= 1;
                _drawn[index].gameObject.SetActive(false);
                return;
            }

            Draw(index, (float)System.Math.Min(left, 1.0));
        }

        /// <summary>A deck's plank falling on, gone once it reaches the floor beneath or its time is up.</summary>
        private void Plunging(int index, double delta)
        {
            _chunkLeft[index] -= delta;
            Vec3 velocity = _chunkVelocity[index];
            velocity = new Vec3(velocity.X, velocity.Y - (Flotsam.Gravity * delta), velocity.Z);
            _chunkVelocity[index] = velocity;
            _chunkAt[index] += velocity * delta;
            if (_chunkLeft[index] <= 0.0 || (_chunkAt[index].Y <= _chunkFloor[index] && velocity.Y < 0.0))
            {
                _chunkLeft[index] = 0.0;
                _chunks[index].gameObject.SetActive(false);
                return;
            }

            _chunkTurn[index] = Quaternion.AngleAxis((float)(_chunkSpin[index] * delta), _chunkAxis[index]) * _chunkTurn[index];
            _chunks[index].localPosition = Axes.Point(_chunkAt[index]);
            _chunks[index].localRotation = _chunkTurn[index];
        }

        private void Draw(int index, float scale)
        {
            Transform drawn = _drawn[index];
            if (drawn == null)
            {
                return;
            }

            drawn.localPosition = Axes.Point(_at[index]);
            drawn.localRotation = _turn[index];
            drawn.localScale = Vector3.one * scale;
            drawn.gameObject.SetActive(true);
        }

        /// <summary>The open deck under a ship-plane spot at a height or lower, as a ship point on its planks; NaN height when there is none, it is roofed, it ends within Footing, or the sea is over it.</summary>
        private Vec3 OpenDeck(Vec2 spot, double below)
        {
            double deck = DeckUnder(spot, below);
            Vec3 none = new Vec3(spot.X, double.NaN, spot.Y);
            if (double.IsNaN(deck))
            {
                return none;
            }

            Vec3 on = new Vec3(spot.X, deck, spot.Y);
            if (!Outdoors(on + new Vec3(0.0, 0.3, 0.0)))
            {
                return none;
            }

            Rect2 footing = new Rect2(spot - new Vec2(Footing, Footing), new Vec2(Footing * 2.0, Footing * 2.0));
            if (!Clear(footing, deck, deck + 0.3) || UnderSea(on))
            {
                return none;
            }

            return on;
        }

        /// <summary>Whether a ship point is under the sea as she is drawn: what its parent follows.</summary>
        private bool UnderSea(Vec3 on)
        {
            return transform.TransformPoint(Axes.Point(on)).y < 0.05f;
        }

        /// <summary>Whether a ship point stands out under the open sky: in none of her cells.</summary>
        private bool Outdoors(Vec3 point)
        {
            return _cells == null || _cells.CellAt(point) < 0;
        }

        /// <summary>The highest deck still standing at or below a height under a ship-plane point (ShipSpace.deck_under); NaN when none.</summary>
        private double DeckUnder(Vec2 point, double height)
        {
            double reach = height + Sliver;
            double found = double.NaN;
            foreach (ShipPlatform platform in _layout!.Platforms)
            {
                if (platform.Height <= reach && (double.IsNaN(found) || platform.Height > found) && platform.Contains(point.X, point.Y) && !_gone.Contains(platform.Name))
                {
                    found = platform.Height;
                }
            }

            return found;
        }

        /// <summary>Whether nothing stands in an area of the ship plane between two heights, no ramp crosses it, and the deck at the lower runs under all of it (ShipSpace.clear).</summary>
        private bool Clear(Rect2 area, double bottom, double top)
        {
            foreach (ShipBlocker blocker in _layout!.Blockers)
            {
                if (blocker.Top <= bottom + Sliver || blocker.Bottom >= top - Sliver)
                {
                    continue;
                }

                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    if (area.Grow(-Sliver).Intersects(blocker.Area))
                    {
                        return false;
                    }
                }
                else
                {
                    Vec2 nearest = new Vec2(
                        SimMath.Clamp(blocker.Centre.X, area.Position.X, area.End.X),
                        SimMath.Clamp(blocker.Centre.Y, area.Position.Y, area.End.Y));
                    if ((nearest - blocker.Centre).Length() < blocker.Radius)
                    {
                        return false;
                    }
                }
            }

            foreach (ShipRamp ramp in _layout.Ramps)
            {
                if (area.Intersects(ramp.Area))
                {
                    return false;
                }
            }

            Vec2[] corners =
            {
                area.Position,
                area.End,
                area.GetCenter(),
                new Vec2(area.Position.X, area.End.Y),
                new Vec2(area.End.X, area.Position.Y),
            };
            foreach (Vec2 corner in corners)
            {
                if (!(System.Math.Abs(DeckUnder(corner, bottom) - bottom) < 1e-5))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A piece not out, or else the one out longest.</summary>
        private int Free()
        {
            int oldest = 0;
            for (int index = 0; index < Cap; index++)
            {
                if (_state[index] == State.Idle)
                {
                    _out += 1;
                    return index;
                }

                if (_age[index] > _age[oldest])
                {
                    oldest = index;
                }
            }

            return oldest;
        }

        private double Next()
        {
            return _random.NextDouble();
        }

        private double Range(double least, double most)
        {
            return least + ((most - least) * _random.NextDouble());
        }

        /// <summary>A box of a size given in ship axes, centred on its pivot.</summary>
        private static Mesh BoxMesh(string name, Vec3 size)
        {
            MeshBuilder built = new MeshBuilder(1);
            Vector3 half = Axes.Point(size) * 0.5f;
            built.Box(0, -half, half);
            return built.ToMesh(name);
        }

        private static Transform MakePiece(Transform parent, string name, Mesh mesh, Material[] paints)
        {
            GameObject piece = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            piece.transform.SetParent(parent, false);
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = piece.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = paints;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.renderingLayerMask = MatchView.OpenAir;
            piece.SetActive(false);
            return piece.transform;
        }
    }
}
