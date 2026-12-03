using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The water pouring through her openings as drawn (the Godot game's InnerWater pours,
    /// WaterSheet and InnerWaterSheets.keep): where PourPlan has an opening pouring, a sheet
    /// hung across it falling along the world's down and arcing out (Pour.shadergraph), a
    /// second across a hole in a deck or edge-on to a porthole's jet, and froth where it lands;
    /// and the air a cell blows out through an opening as its water reaches the top, a burst of
    /// bubbles on its water; and her pockets' air (PocketPlan): bubbles over each pocket that
    /// leaks, a wider burst where one goes free, and the sea's light cast up into the pocket the
    /// eye is in. Each sheet is a shared unit mesh under a piece of her, placed,
    /// stretched and told how hard it pours and the room it is kept in through its own
    /// material: nothing is built on a frame, a sheet is made the first time its opening pours
    /// and kept, and a frame sets only what changed — the Titanic draws about 50 at once.
    /// Transparent and writing no depth, a sheet needs no copy in the sea's excluder: the
    /// faces behind it keep the sea off it.
    /// </summary>
    public sealed class InnerPours
    {
        /// <summary>How many bursts of air break the water at once at most, and how long one takes, in seconds.</summary>
        public const int Bursts = 4;
        public const float BurstSeconds = 2.2f;

        /// <summary>How many rows a sheet is cut into down its fall, so it can arc.</summary>
        public const int Rows = 10;

        /// <summary>How far any sheet's corners may be thrown from its unit square, in its own units: what the renderer culls it by.</summary>
        public const float Reach = 6f;

        private static readonly int Kind = Shader.PropertyToID("_Kind");
        private static readonly int Extent = Shader.PropertyToID("_Extent");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int Thrown = Shader.PropertyToID("_Thrown");
        private static readonly int BurstId = Shader.PropertyToID("_Burst");
        private static readonly int RoomLow = Shader.PropertyToID("_RoomLow");
        private static readonly int RoomHigh = Shader.PropertyToID("_RoomHigh");
        private static readonly int ToShip0 = Shader.PropertyToID("_ToShip0");
        private static readonly int ToShip1 = Shader.PropertyToID("_ToShip1");
        private static readonly int ToShip2 = Shader.PropertyToID("_ToShip2");

        /// <summary>The light the sea gives up through the water into a pocket: its colour (the Godot game's POCKET_LIGHT) and how bright, in lumens.</summary>
        public static readonly Color PocketColour = new Color(0.42f, 0.78f, 0.82f);
        public const float PocketLumens = 160f;

        private static Mesh? _fall;
        private static Mesh? _patch;

        private readonly PourPlan _plan;
        private readonly Transform _holder;
        private readonly Material _material;
        private readonly Sheet?[] _pours;
        private readonly Sheet?[] _crossings;
        private readonly Sheet?[] _landings;

        /// <summary>The openings shown pouring the frame before, and this frame.</summary>
        private List<int> _showing = new List<int>();
        private List<int> _shown = new List<int>();
        private readonly bool[] _pouring;
        private readonly List<PourPlan.Burst> _blown = new List<PourPlan.Burst>();
        private readonly Sheet[] _bursts = new Sheet[Bursts];
        private readonly PourPlan.Burst[] _burstAt = new PourPlan.Burst[Bursts];
        private readonly float[] _burstAges = new float[Bursts];
        private int _nextBurst;

        private readonly PocketPlan? _pockets;
        private readonly List<PocketPlan.Bubbles> _bubbles = new List<PocketPlan.Bubbles>();
        private readonly Sheet?[] _leaks = new Sheet?[PocketPlan.Leaks];
        private Light? _pocketLight;

        /// <summary>The pose and the cells' water last drawn, and the ship as drawn: what the pocket's light is worked out from.</summary>
        private ShipPose? _drawnPose;
        private double[] _drawnLevels = System.Array.Empty<double>();
        private Vec3 _drawnUp = Vec3.Up;
        private double _drawnRise;

        /// <summary>The pours of a piece of her by its plan, hung under its node, each sheet in its own copy of the pour's material.</summary>
        public InnerPours(PourPlan plan, Transform holder, Material material, PocketPlan? pockets = null)
        {
            _plan = plan;
            _pockets = pockets;
            _holder = holder;
            _material = material;
            int count = plan.Openings.Count;
            _pours = new Sheet?[count];
            _crossings = new Sheet?[count];
            _landings = new Sheet?[count];
            _pouring = new bool[count];
            for (int burst = 0; burst < Bursts; burst++)
            {
                _bursts[burst] = Make("Burst of air", Patch(), 1f);
                _bursts[burst].Keep(PourPlan.Anywhere);
                _burstAges[burst] = -1f;
            }
        }

        /// <summary>The plan it draws.</summary>
        public PourPlan Plan => _plan;

        /// <summary>How many sheets are shown now: pours, crossings, landings and bursts.</summary>
        public int Showing()
        {
            int shown = 0;
            foreach (int index in _showing)
            {
                shown += 2 + (_crossings[index] != null && _crossings[index]!.Shown ? 1 : 0);
            }

            for (int burst = 0; burst < Bursts; burst++)
            {
                shown += _burstAges[burst] >= 0f ? 1 : 0;
            }

            foreach (Sheet? leak in _leaks)
            {
                shown += leak != null && leak.Shown ? 1 : 0;
            }

            return shown;
        }

        /// <summary>The pour sheet of an opening, its crossing and its landing, as drawn now: null for one never made.</summary>
        public (Transform? Pour, Transform? Crossing, Transform? Landing) Drawn(int index)
        {
            return (Shown(_pours[index]), Shown(_crossings[index]), Shown(_landings[index]));
        }

        private static Transform? Shown(Sheet? sheet)
        {
            return sheet != null && sheet.Shown ? sheet.Placed : null;
        }

        /// <summary>
        /// Draws her pours a share of the way between two poses: the cells' water at the world
        /// heights levels has, the piece standing at a place and turn in the world, a frame's
        /// seconds on from the last.
        /// </summary>
        public void Show(double[] levels, ShipPose then, ShipPose now, Vector3 at, Quaternion turn, float seconds)
        {
            Vec3 up = Axes.ToSim(Quaternion.Inverse(turn) * Vector3.up);
            double rise = at.y;
            _blown.Clear();
            _plan.Find(then, now, levels, up, rise, _blown);
            _shown.Clear();
            foreach (int index in _plan.Wet)
            {
                if (!_plan.Plan(index, levels, now, up, rise, _blown, out PourPlan.Sheet sheet))
                {
                    continue;
                }

                Hang(index, sheet);
                _shown.Add(index);
                _pouring[index] = true;
            }

            foreach (int index in _showing)
            {
                if (!_shown.Contains(index))
                {
                    _pouring[index] = false;
                    _pours[index]!.Hide();
                    _crossings[index]?.Hide();
                    _landings[index]!.Hide();
                }
            }

            List<int> swap = _showing;
            _showing = _shown;
            _shown = swap;

            _drawnPose = now;
            _drawnLevels = levels;
            _drawnUp = up;
            _drawnRise = rise;
            if (_pockets != null)
            {
                _bubbles.Clear();
                _pockets.Find(now, levels, up, rise, _bubbles, _blown);
                Leak(up);
            }

            foreach (PourPlan.Burst burst in _blown)
            {
                Blow(burst);
            }

            Age(levels, up, rise, seconds);
        }

        /// <summary>Hangs opening index's pour, its crossing and its landing as the sheet has them.</summary>
        private void Hang(int index, PourPlan.Sheet sheet)
        {
            Sheet pour = _pours[index] ??= Make("Pour", Fall(), 0f);
            Sheet landing = _landings[index] ??= Make("Pour's froth", Patch(), 1f);
            Vector3 normal = Axes.Point(sheet.Normal);
            Vector3 up = Axes.Point(sheet.Up);
            Vector3 across = Axes.Point(sheet.Across);
            Vector3 middle = Axes.Point(sheet.Middle);
            float strength = (float)sheet.Strength;
            pour.Place(middle, Quaternion.LookRotation(normal, up), new Vector3((float)sheet.Width, (float)sheet.Tall, 1f));
            pour.Pour(new Vector2((float)sheet.Width, (float)sheet.Tall), strength, new Vector3(0f, 0f, (float)sheet.Thrown));
            pour.Keep(sheet.Room);
            if (sheet.Crossing != PourPlan.Crossing.None)
            {
                Sheet crossing = _crossings[index] ??= Make("Pour across", Fall(), 0f);
                Quaternion turned = Quaternion.LookRotation(across, up);
                float wide = (float)sheet.CrossWidth;
                crossing.Place(middle, turned, new Vector3(wide, (float)sheet.Tall, 1f));
                Vector3 thrown = Vector3.zero;
                if (sheet.Crossing == PourPlan.Crossing.Round)
                {
                    // Arcing out as the jet does: along its own x, which is out of the opening or into it.
                    float outward = Vector3.Dot(turned * Vector3.right, normal) >= 0f ? 1f : -1f;
                    thrown = new Vector3(outward * (float)(sheet.Thrown / System.Math.Max(sheet.CrossWidth, 0.05)), 0f, 0f);
                }

                crossing.Pour(new Vector2(wide, (float)sheet.Tall), strength, thrown);
                crossing.Keep(sheet.Room);
            }
            else
            {
                _crossings[index]?.Hide();
            }

            landing.Place(
                Axes.Point(sheet.Lands), Quaternion.LookRotation(normal, up), new Vector3((float)sheet.LandingAcross, 1f, (float)sheet.LandingAlong));
            landing.Lay(new Vector2((float)sheet.LandingAcross, (float)sheet.LandingAlong), strength, -1f);
            landing.Keep(sheet.Room);
        }

        /// <summary>Bursts the air out of a cell on its water, in the next of the bursts.</summary>
        private void Blow(PourPlan.Burst burst)
        {
            int at = _nextBurst;
            _nextBurst = (_nextBurst + 1) % Bursts;
            _burstAt[at] = burst;
            _burstAges[at] = 0f;
        }

        /// <summary>Ages the bursts of air on the water by a frame, each gone once broken, and keeps each on its water.</summary>
        private void Age(double[] levels, Vec3 up, double rise, float seconds)
        {
            Quaternion level = Quaternion.FromToRotation(Vector3.up, Axes.Point(up));
            for (int burst = 0; burst < Bursts; burst++)
            {
                if (_burstAges[burst] < 0f)
                {
                    continue;
                }

                _burstAges[burst] += seconds;
                if (_burstAges[burst] >= BurstSeconds)
                {
                    _burstAges[burst] = -1f;
                    _bursts[burst].Hide();
                    continue;
                }

                PourPlan.Burst blown = _burstAt[burst];
                double height = (blown.Cell >= 0 && blown.Cell < levels.Length ? levels[blown.Cell] : blown.Level) + PourPlan.FrothLift;
                Vec3 on = blown.At + (up * (height - (up.Dot(blown.At) + rise)));
                float wide = (float)blown.Width;
                _bursts[burst].Place(Axes.Point(on), level, new Vector3(wide, 1f, wide));
                _bursts[burst].Lay(new Vector2(wide, wide), 1f, _burstAges[burst] / BurstSeconds);
            }
        }

        /// <summary>The bubbles over each pocket that leaks, laid flat on its water, and the rest hidden.</summary>
        private void Leak(Vec3 up)
        {
            Quaternion level = Quaternion.FromToRotation(Vector3.up, Axes.Point(up));
            float wide = (float)PocketPlan.Leak;
            for (int index = 0; index < _leaks.Length; index++)
            {
                if (index >= _bubbles.Count)
                {
                    _leaks[index]?.Hide();
                    continue;
                }

                PocketPlan.Bubbles bubbles = _bubbles[index];
                Sheet leak = _leaks[index] ??= Make("Pocket's bubbles", Patch(), 1f);
                leak.Place(Axes.Point(bubbles.At), level, new Vector3(wide, 1f, wide));
                leak.Lay(new Vector2(wide, wide), (float)PocketPlan.LeakStrength, -1f);
                leak.Keep(bubbles.Room);
            }
        }

        /// <summary>
        /// Lights the pocket a point of hers is in from under its water, as the sea's light comes
        /// up through it, and puts the light out anywhere else (PocketPlan.Lit).
        /// </summary>
        public void LightPocket(Vec3 eye)
        {
            if (_pockets == null || _drawnPose == null)
            {
                return;
            }

            bool lit = _pockets.Lit(_drawnPose, _drawnLevels, _drawnUp, _drawnRise, eye, out Vec3 at, out double reach);
            if (!lit)
            {
                if (_pocketLight != null && _pocketLight.enabled)
                {
                    LightSwitch.Turn(_pocketLight, false);
                }

                return;
            }

            if (_pocketLight == null)
            {
                GameObject made = new GameObject("Pocket's light");
                made.transform.SetParent(_holder, false);
                _pocketLight = made.AddComponent<Light>();
                HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
                _pocketLight.type = LightType.Point;
                _pocketLight.lightUnit = LightUnit.Lumen;
                _pocketLight.intensity = PocketLumens;
                _pocketLight.color = PocketColour;
                _pocketLight.useColorTemperature = false;
                _pocketLight.shadows = LightShadows.None;
                data.affectsVolumetric = false;
                data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;
            }

            _pocketLight.transform.localPosition = Axes.Point(at);
            _pocketLight.range = (float)reach;
            if (!_pocketLight.enabled)
            {
                LightSwitch.Turn(_pocketLight, true);
            }
        }

        /// <summary>Whether the pocket's light is lit now.</summary>
        public bool PocketLit => _pocketLight != null && _pocketLight.enabled;

        private Sheet Make(string named, Mesh mesh, float kind)
        {
            GameObject made = new GameObject(named, typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(_holder, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            Material own = new Material(_material) { name = named };
            own.SetFloat(Kind, kind);
            drawn.sharedMaterial = own;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.renderingLayerMask = MatchView.Indoors;
            drawn.enabled = false;
            return new Sheet(made.transform, drawn, own);
        }

        /// <summary>A pour's sheet: a unit square upright in its x and y, its top edge v 0, cut into Rows down its fall so it can arc.</summary>
        public static Mesh Fall()
        {
            if (_fall != null)
            {
                return _fall;
            }

            Vector3[] corners = new Vector3[(Rows + 1) * 2];
            Vector2[] uv = new Vector2[corners.Length];
            Vector3[] normals = new Vector3[corners.Length];
            Vector4[] tangents = new Vector4[corners.Length];
            int[] triangles = new int[Rows * 6];
            for (int row = 0; row <= Rows; row++)
            {
                float down = row / (float)Rows;
                for (int side = 0; side < 2; side++)
                {
                    int at = (row * 2) + side;
                    corners[at] = new Vector3(side - 0.5f, 0.5f - down, 0f);
                    uv[at] = new Vector2(side, down);
                    normals[at] = Vector3.back;
                    tangents[at] = new Vector4(1f, 0f, 0f, 1f);
                }

                if (row < Rows)
                {
                    int first = row * 2;
                    triangles[(row * 6) + 0] = first;
                    triangles[(row * 6) + 1] = first + 1;
                    triangles[(row * 6) + 2] = first + 2;
                    triangles[(row * 6) + 3] = first + 1;
                    triangles[(row * 6) + 4] = first + 3;
                    triangles[(row * 6) + 5] = first + 2;
                }
            }

            _fall = new Mesh { name = "pour", vertices = corners, uv = uv, normals = normals, tangents = tangents, triangles = triangles };
            _fall.bounds = new Bounds(Vector3.zero, Vector3.one * (Reach * 2f));
            return _fall;
        }

        /// <summary>A patch of froth: a unit square flat in its x and z, facing up.</summary>
        public static Mesh Patch()
        {
            if (_patch != null)
            {
                return _patch;
            }

            _patch = new Mesh
            {
                name = "froth",
                vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                tangents = new[] { new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            return _patch;
        }

        /// <summary>
        /// A sheet as drawn: its node, its renderer and its own material, and what it was last
        /// told, so a frame tells it only what changed (the Godot game's WaterSheet).
        /// </summary>
        private sealed class Sheet
        {
            public readonly Transform Placed;
            private readonly MeshRenderer _drawn;
            private readonly Material _material;
            private Vector3 _at = new Vector3(float.NaN, 0f, 0f);
            private Quaternion _turn;
            private Vector3 _size;
            private Vector2 _extent = new Vector2(float.NaN, 0f);
            private float _strength = float.NaN;
            private Vector3 _thrown = new Vector3(float.NaN, 0f, 0f);
            private float _burst = float.NaN;
            private Aabb _room = new Aabb(new Vec3(double.NaN, 0.0, 0.0), Vec3.Zero);
            private bool _moved = true;

            public Sheet(Transform placed, MeshRenderer drawn, Material material)
            {
                Placed = placed;
                _drawn = drawn;
                _material = material;
            }

            public bool Shown => _drawn.enabled;

            public void Place(Vector3 at, Quaternion turn, Vector3 size)
            {
                if (at != _at || turn != _turn)
                {
                    _at = at;
                    _turn = turn;
                    Placed.SetLocalPositionAndRotation(at, turn);
                    _moved = true;
                }

                if (size != _size)
                {
                    _size = size;
                    Placed.localScale = size;
                    _moved = true;
                }

                if (!_drawn.enabled)
                {
                    _drawn.enabled = true;
                }
            }

            /// <summary>A pour: its size in metres, how hard it pours, how far it is thrown by its foot in its own units.</summary>
            public void Pour(Vector2 extent, float strength, Vector3 thrown)
            {
                Extent(extent);
                Strength(strength);
                if (thrown != _thrown)
                {
                    _thrown = thrown;
                    _material.SetVector(InnerPours.Thrown, thrown);
                }
            }

            /// <summary>Froth: its size in metres, how hard it boils, how far through its burst, or below 0 for a pour's landing.</summary>
            public void Lay(Vector2 extent, float strength, float burst)
            {
                Extent(extent);
                Strength(strength);
                if (burst != _burst)
                {
                    _burst = burst;
                    _material.SetFloat(BurstId, burst);
                }
            }

            /// <summary>Keeps it inside a room of her ship space, where it is drawn and nowhere else, its own space told how to reach hers.</summary>
            public void Keep(Aabb room)
            {
                if (room != _room)
                {
                    _room = room;
                    _material.SetVector(RoomLow, new Vector4((float)room.Position.X, (float)room.Position.Y, (float)room.Position.Z, 0f));
                    _material.SetVector(RoomHigh, new Vector4((float)room.End.X, (float)room.End.Y, (float)room.End.Z, 0f));
                }

                if (_moved && room != PourPlan.Anywhere)
                {
                    // Its own space to her ship space on the sim's axes: Unity's z her x, its x her z.
                    _moved = false;
                    Matrix4x4 local = Matrix4x4.TRS(_at, _turn, _size);
                    _material.SetVector(ToShip0, local.GetRow(2));
                    _material.SetVector(ToShip1, local.GetRow(1));
                    _material.SetVector(ToShip2, local.GetRow(0));
                }
            }

            public void Hide()
            {
                if (_drawn.enabled)
                {
                    _drawn.enabled = false;
                }
            }

            private void Extent(Vector2 extent)
            {
                if (extent != _extent)
                {
                    _extent = extent;
                    _material.SetVector(InnerPours.Extent, extent);
                }
            }

            private void Strength(float strength)
            {
                if (strength != _strength)
                {
                    _strength = strength;
                    _material.SetFloat(StrengthId, strength);
                }
            }
        }
    }
}
