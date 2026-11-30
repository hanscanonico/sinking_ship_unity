using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Wreckage on the sea (the Godot game's Flotsam): planks, crates, deck chairs and
    /// lifebelts, each thrown from her onto the sea, then floating low in it, rocking, and
    /// drifting slowly away from her. Small and low — a few centimetres of each stand out of
    /// the water — so none reads as a raft; the rules have none, and nothing here is a
    /// surface (D6): drawn only. At most Cap pieces: once every one is out, the one out
    /// longest is thrown again. It goes by the match's clock (Advance), as the sinking's
    /// grains do. A piece rides the drawn sea's face where it is asked for, and the sea's
    /// mean plane where not.
    /// </summary>
    public sealed class Flotsam : MonoBehaviour
    {
        public const int Cap = 18;
        public const float Gravity = 9.8f;

        /// <summary>Seconds a piece is in the air, at least and at most.</summary>
        public const float FlightLeast = 0.45f;
        public const float FlightMost = 1.6f;

        /// <summary>Metres a second a piece drifts away from her as it lands, and at the slowest; the share of the difference it loses each second.</summary>
        public const float Drift = 0.45f;
        public const float DriftLeast = 0.08f;
        public const float DriftEase = 0.12f;

        /// <summary>How far a piece rocks on the swell, in degrees, and how often, in hertz; how fast it turns in the air and on the water, in radians a second.</summary>
        public const float RockDeg = 6f;
        public const float RockHz = 0.3f;
        public const float Tumble = 6f;
        public const float Turn = 0.25f;

        /// <summary>A plank, a crate, a deck chair and a lifebelt, as FxCue.Piece numbers them: their sizes, and how far each stands out of the water.</summary>
        public static readonly Vector3 Plank = new Vector3(0.16f, 0.07f, 1.1f);
        public const float CrateSide = 0.62f;
        public const float CrateAbove = 0.14f;
        public const float Batten = 0.06f;
        public const float BeltRadius = 0.3f;
        public const float BeltThick = 0.075f;

        private enum State
        {
            Idle,
            Flying,
            Afloat,
        }

        private readonly Transform[] _pieces = new Transform[Cap];
        private readonly MeshFilter[] _shapes = new MeshFilter[Cap];
        private readonly MeshRenderer[] _drawn = new MeshRenderer[Cap];
        private readonly State[] _state = new State[Cap];
        private readonly Vector3[] _velocity = new Vector3[Cap];
        private readonly Vector3[] _tumble = new Vector3[Cap];
        private readonly float[] _yaw = new float[Cap];
        private readonly float[] _turn = new float[Cap];
        private readonly Vector2[] _away = new Vector2[Cap];
        private readonly float[] _age = new float[Cap];
        private readonly Quaternion[] _spin = new Quaternion[Cap];
        private Mesh[] _meshes = System.Array.Empty<Mesh>();
        private Material[][] _paints = System.Array.Empty<Material[]>();
        private System.Random _random = new System.Random(1912);
        private System.Func<Vector3, float>? _seaAt;

        /// <summary>Its pieces, made under a parent, painted in her planks' paint and a lifebuoy's two.</summary>
        public static Flotsam Make(Transform parent, Material? planks, Material[] belt, System.Func<Vector3, float>? seaAt)
        {
            GameObject made = new GameObject("Flotsam");
            made.transform.SetParent(parent, false);
            Flotsam flotsam = made.AddComponent<Flotsam>();
            flotsam._seaAt = seaAt;
            flotsam._meshes = new[] { PlankMesh(), CrateMesh(), ChairMesh(), Flat(LooseView.Ring(BeltRadius, BeltThick)) };
            Material[] wood = planks != null ? new[] { planks } : System.Array.Empty<Material>();
            flotsam._paints = new[] { wood, wood, wood, belt.Length != 0 ? belt : wood };
            for (int index = 0; index < Cap; index++)
            {
                GameObject piece = new GameObject("Piece " + index, typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(made.transform, false);
                flotsam._pieces[index] = piece.transform;
                flotsam._shapes[index] = piece.GetComponent<MeshFilter>();
                MeshRenderer drawn = piece.GetComponent<MeshRenderer>();
                drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                drawn.renderingLayerMask = MatchView.OpenAir;
                flotsam._drawn[index] = drawn;
                piece.SetActive(false);
            }

            return flotsam;
        }

        /// <summary>How many pieces are out, flying or afloat.</summary>
        public int Count
        {
            get
            {
                int count = 0;
                foreach (State state in _state)
                {
                    count += state != State.Idle ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Throws a piece from a point of the world to come down on the sea at another and drift on along a way (world x, z).</summary>
        public void Throw(FxCue.Piece piece, Vector3 from, Vector3 to, Vector2 away)
        {
            int index = Free();
            float sea = Sea(to);
            float drop = Mathf.Max(from.y - sea, 0.1f);
            float flight = Mathf.Clamp(Mathf.Sqrt(2f * drop / Gravity) * 1.15f, FlightLeast, FlightMost);
            Vector3 target = new Vector3(to.x, sea, to.z);
            _state[index] = State.Flying;
            _velocity[index] = ((target - from) / flight) + (Vector3.up * (Gravity * flight * 0.5f));
            _tumble[index] = new Vector3(Next(-1f, 1f), Next(-1f, 1f), 1f).normalized;
            _yaw[index] = Next(0f, 360f);
            _turn[index] = Next(-Turn, Turn) * Mathf.Rad2Deg;
            _age[index] = 0f;
            _spin[index] = Quaternion.Euler(0f, _yaw[index], 0f);
            _shapes[index].sharedMesh = _meshes[(int)piece];
            _drawn[index].sharedMaterials = _paints[(int)piece];
            _pieces[index].SetPositionAndRotation(from, _spin[index]);
            _pieces[index].gameObject.SetActive(true);
            _away[index] = away.sqrMagnitude > 0f ? away.normalized : Vector2.right;
        }

        /// <summary>Every piece gone: a replay sought.</summary>
        public void Clear()
        {
            for (int index = 0; index < Cap; index++)
            {
                _state[index] = State.Idle;
                _pieces[index].gameObject.SetActive(false);
            }
        }

        /// <summary>Moves every piece on by so many seconds of the match.</summary>
        public void Advance(float seconds)
        {
            for (int index = 0; index < Cap; index++)
            {
                if (_state[index] == State.Flying)
                {
                    Fly(index, seconds);
                }
                else if (_state[index] == State.Afloat)
                {
                    Float(index, seconds);
                }
            }
        }

        /// <summary>
        /// Every piece afloat kept on the drawn sea's face as it moves, every frame: the sea
        /// runs on while the match stands still — paused, or held for a picture.
        /// </summary>
        private void LateUpdate()
        {
            if (_seaAt == null)
            {
                return;
            }

            for (int index = 0; index < Cap; index++)
            {
                if (_state[index] == State.Afloat)
                {
                    Vector3 on = _pieces[index].position;
                    on.y = Sea(on);
                    _pieces[index].position = on;
                }
            }
        }

        private void Fly(int index, float seconds)
        {
            _age[index] += seconds;
            Transform drawn = _pieces[index];
            Vector3 velocity = _velocity[index];
            Vector3 was = drawn.position;
            Vector3 at = was + (velocity * seconds) + (Vector3.down * (Gravity * seconds * seconds * 0.5f));
            velocity.y -= Gravity * seconds;
            _velocity[index] = velocity;
            float sea = Sea(at);
            if (at.y > sea || velocity.y > 0f)
            {
                _spin[index] = Quaternion.AngleAxis(Tumble * Mathf.Rad2Deg * seconds, _tumble[index]) * _spin[index];
                drawn.SetPositionAndRotation(at, _spin[index]);
                return;
            }

            _state[index] = State.Afloat;
            _age[index] = 0f;
            _velocity[index] = new Vector3(_away[index].x, 0f, _away[index].y) * Drift;
            drawn.position = new Vector3(at.x, sea, at.z);
        }

        private void Float(int index, float seconds)
        {
            _age[index] += seconds;
            Vector3 least = new Vector3(_away[index].x, 0f, _away[index].y) * DriftLeast;
            Vector3 drift = least + ((_velocity[index] - least) * (1f - (DriftEase * seconds)));
            _velocity[index] = drift;
            _yaw[index] += _turn[index] * seconds;
            float phase = (_age[index] * RockHz * Mathf.PI * 2f) + (index * 1.7f);
            Quaternion tilt = Quaternion.AngleAxis(Mathf.Sin(phase) * RockDeg, Vector3.right) * Quaternion.AngleAxis(Mathf.Cos(phase * 0.8f) * RockDeg, Vector3.forward);
            Vector3 on = _pieces[index].position + (drift * seconds);
            on.y = Sea(on);
            _pieces[index].SetPositionAndRotation(on, Quaternion.Euler(0f, _yaw[index], 0f) * tilt);
        }

        /// <summary>A piece not out, or else the one afloat longest.</summary>
        private int Free()
        {
            int oldest = 0;
            for (int index = 0; index < Cap; index++)
            {
                if (_state[index] == State.Idle)
                {
                    return index;
                }

                if (_state[index] == State.Afloat && (_state[oldest] != State.Afloat || _age[index] > _age[oldest]))
                {
                    oldest = index;
                }
            }

            return oldest;
        }

        private float Sea(Vector3 at)
        {
            return _seaAt != null ? _seaAt(at) : 0f;
        }

        private float Next(float least, float most)
        {
            return Mathf.Lerp(least, most, (float)_random.NextDouble());
        }

        /// <summary>A ring laid flat: turned from standing round its own z to lying round the up.</summary>
        public static Mesh Flat(Mesh ring)
        {
            Quaternion down = Quaternion.Euler(90f, 0f, 0f);
            Vector3[] points = ring.vertices;
            Vector3[] normals = ring.normals;
            for (int index = 0; index < points.Length; index++)
            {
                points[index] = down * points[index];
                normals[index] = down * normals[index];
            }

            ring.vertices = points;
            ring.normals = normals;
            ring.RecalculateBounds();
            ring.name = "lifebelt";
            return ring;
        }

        /// <summary>A loose plank, riding a few centimetres out of the water.</summary>
        public static Mesh PlankMesh()
        {
            MeshBuilder built = new MeshBuilder(1);
            Vector3 half = Plank * 0.5f;
            built.Box(0, new Vector3(-half.x, -0.04f, -half.z), new Vector3(half.x, Plank.y - 0.04f, half.z));
            return built.ToMesh("plank");
        }

        /// <summary>A crate riding low, its lid and a batten round it showing.</summary>
        public static Mesh CrateMesh()
        {
            MeshBuilder built = new MeshBuilder(1);
            float half = CrateSide * 0.5f;
            built.Box(0, new Vector3(-half, CrateAbove - CrateSide, -half), new Vector3(half, CrateAbove, half));
            float batten = half + 0.015f;
            built.Box(0, new Vector3(-batten, CrateAbove - 0.2f, -batten), new Vector3(batten, CrateAbove - 0.2f + Batten, batten));
            return built.ToMesh("crate");
        }

        /// <summary>A deck chair adrift on its back: its seat and back slats in one, its two legs across under it.</summary>
        public static Mesh ChairMesh()
        {
            MeshBuilder built = new MeshBuilder(1);
            built.Box(0, new Vector3(-0.28f, -0.03f, -0.7f), new Vector3(0.28f, 0.03f, 0.7f));
            built.Box(0, new Vector3(-0.3f, 0.03f, -0.5f), new Vector3(0.3f, 0.07f, -0.44f));
            built.Box(0, new Vector3(-0.3f, 0.03f, 0.3f), new Vector3(0.3f, 0.07f, 0.36f));
            return built.ToMesh("chair");
        }
    }
}
