using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// The models that dress one layout of hers — the whole ship, or a piece of her —, placed
    /// by code from that layout and nothing else (LampPlaces, DoorFittings, StairFittings,
    /// PortFittings): a part of the kit is set down at a place in her ship space, in Unity's
    /// axes, and everything that never moves is gathered into a few meshes — what stands in
    /// the open air, what stands inside her, and the glass of each, which casts no shadow —
    /// that Into hangs under the node given. What is inside her is on the layer her lamps
    /// light and has its copy in the sea's excluder, as her body's faces have (MeshBuilder).
    ///
    /// A part drawn to a size its model does not have — a jamb as long as its doorway is
    /// high, a tread as wide as its stair — is scaled along its own axes, and its faces are
    /// then laid out on their paint again from where their corners come to lie, in metres,
    /// so no paint is stretched with it. Drawn only: the match reads none of it (D6).
    /// </summary>
    public sealed class Fittings
    {
        /// <summary>How far in front of a part's place the point asked whether it is indoors lies.</summary>
        public const float Probe = 0.05f;

        private sealed class Gathered
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector4> Tangents = new List<Vector4>();
            public readonly List<Vector2> Places = new List<Vector2>();
            public readonly List<int>[] Corners = new List<int>[ModelKit.Finishes];

            public Gathered()
            {
                for (int finish = 0; finish < Corners.Length; finish++)
                {
                    Corners[finish] = new List<int>();
                }
            }

            /// <summary>Its share key worked out ahead (KeyAhead), or null; held to what it holds when taken (Shared).</summary>
            public MeshShare.Key? Keyed;

            /// <summary>What another gathered added after all this has, its corners' numbers moved past this one's, as if gathered here in turn.</summary>
            public void Append(Gathered other)
            {
                int first = Points.Count;
                Points.AddRange(other.Points);
                Normals.AddRange(other.Normals);
                Tangents.AddRange(other.Tangents);
                Places.AddRange(other.Places);
                for (int finish = 0; finish < Corners.Length; finish++)
                {
                    List<int> into = Corners[finish];
                    List<int> from = other.Corners[finish];
                    if (first == 0)
                    {
                        into.AddRange(from);
                        continue;
                    }

                    if (into.Capacity < into.Count + from.Count)
                    {
                        into.Capacity = into.Count + from.Count;
                    }

                    for (int at = 0; at < from.Count; at++)
                    {
                        into.Add(first + from[at]);
                    }
                }
            }

            /// <summary>Its share key: the one worked out ahead where nothing was gathered into it since, else worked out now (Key).</summary>
            public MeshShare.Key Shared()
            {
                if (Keyed is MeshShare.Key kept && kept.Corners == Points.Count && kept.Indices == Indices())
                {
                    return kept;
                }

                return Key();
            }

            private int Indices()
            {
                int indices = 0;
                foreach (List<int> corners in Corners)
                {
                    indices += corners.Count;
                }

                return indices;
            }

            /// <summary>What is gathered, told apart from all else gathered (MeshShare.Key): every number of it, in order.</summary>
            public MeshShare.Key Key()
            {
                MeshShare.Hasher hash = MeshShare.Hasher.Start();
                for (int at = 0; at < Points.Count; at++)
                {
                    Vector3 point = Points[at];
                    Vector3 normal = Normals[at];
                    Vector4 tangent = Tangents[at];
                    Vector2 place = Places[at];
                    hash.Add(point.x);
                    hash.Add(point.y);
                    hash.Add(point.z);
                    hash.Add(normal.x);
                    hash.Add(normal.y);
                    hash.Add(normal.z);
                    hash.Add(tangent.x);
                    hash.Add(tangent.y);
                    hash.Add(tangent.z);
                    hash.Add(tangent.w);
                    hash.Add(place.x);
                    hash.Add(place.y);
                }

                int indices = 0;
                for (int finish = 0; finish < Corners.Length; finish++)
                {
                    List<int> corners = Corners[finish];
                    hash.Add(finish);
                    hash.Add(corners.Count);
                    for (int at = 0; at < corners.Count; at++)
                    {
                        hash.Add(corners[at]);
                    }

                    indices += corners.Count;
                }

                return hash.Done(Points.Count, indices);
            }

            /// <summary>The mesh it is drawn with, made here or shared (Fittings.Begin), and its materials; whether it is made here.</summary>
            public Mesh? Mesh;
            public Material[] Materials = Array.Empty<Material>();
            public bool Fresh;

            /// <summary>
            /// Its mesh begun in a batch (MeshBatch): a submesh to each finish it has and no more
            /// — a renderer's every material is a draw the engine prepares, empty or not —, with
            /// those finishes' materials in order.
            /// </summary>
            public void Begin(MeshBatch batch, string name, Material[] kit)
            {
                List<List<int>> subs = new List<List<int>>();
                List<Material> materials = new List<Material>();
                for (int finish = 0; finish < Corners.Length; finish++)
                {
                    if (Corners[finish].Count != 0)
                    {
                        subs.Add(Corners[finish]);
                        materials.Add(kit[finish]);
                    }
                }

                Mesh = new Mesh { name = name };
                Materials = materials.ToArray();
                Fresh = true;
                batch.Add(Mesh, Points, Normals, Tangents, Places, null, subs);
            }
        }

        private readonly ModelKit _kit;
        private readonly Func<Vector3, bool>? _indoors;
        private readonly MeshShare? _share;

        /// <summary>
        /// What is gathered, a mesh to each stretch of her (Along of her length by Deck of
        /// her height) and to each way of drawing it — indoors or out, glass or not, casting
        /// a shadow or not —, so what is out of sight or out of a lamp's reach is not drawn.
        /// </summary>
        private readonly SortedDictionary<(bool Inside, bool Glass, bool Casts, int Along, int Up), Gathered> _gathered
            = new SortedDictionary<(bool Inside, bool Glass, bool Casts, int Along, int Up), Gathered>();

        public const float Along = 6f;
        public const float Deck = 2.6f;

        /// <summary>
        /// The parts big enough for their shadow to be seen: a stair's treads and stringers, a
        /// door's leaf. A rim, a hinge, a rail or a lamp's guard casts none.
        /// </summary>
        private static readonly HashSet<string> Casting = new HashSet<string>
        {
            "stair_tread", "stair_plate_tread", "stair_riser", "stair_stringer", "steel_leaf", "wood_leaf",
            BoatFittings.Boat, BoatFittings.Davit, VentFittings.Cowl, VentFittings.Mushroom,
            FurnitureFittings.Cloth, FurnitureFittings.CardTable, FurnitureFittings.Desk, FurnitureFittings.Mess,
            FurnitureFittings.Seat, FurnitureFittings.Settee, FurnitureFittings.Armchair, FurnitureFittings.Counter,
            FurnitureFittings.Range, FurnitureFittings.Crate, FurnitureFittings.Apparatus, FurnitureFittings.Berth,
            GearFittings.CapstanBarrel, GearFittings.WindlassCase, GearFittings.WinchFrame, GearFittings.SteamCylinder,
            GearFittings.ElectricWinch, GearFittings.CranePedestal, GearFittings.CraneHouse, GearFittings.CraneJib,
            GearFittings.CrutchPost, GearFittings.Wildcat, GearFittings.DockingWheel,
            DeckFittings.SkylightBay, DeckFittings.LockerBay, DeckFittings.Bench, DeckFittings.Hatch, DeckFittings.Post,
            MachineryFittings.EngineBay, MachineryFittings.Auxiliary, MachineryFittings.Condenser, MachineryFittings.Shell,
            MachineryFittings.Uptake, HoldFittings.Rack, LowerFittings.Plummer, LowerFittings.Steering, LowerFittings.Bin,
            LowerFittings.Tank,
            CabinFittings.Locker, CabinFittings.Washstand, CabinFittings.Folded,
            PublicFittings.Bookcase, PublicFittings.Sideboard, ServiceFittings.Wheel, ServiceFittings.Dresser,
        };

        /// <summary>
        /// The fittings of a layout of hers; what they gather drawn with a mesh some other
        /// layout of hers gathered alike, when a share is given (MeshShare).
        /// </summary>
        public Fittings(ModelKit kit, ShipLayout layout, MeshShare? share = null)
            : this(kit, layout, ShipDrawing.Indoors(layout), share)
        {
        }

        private Fittings(ModelKit kit, ShipLayout layout, Func<Vector3, bool>? indoors, MeshShare? share)
        {
            _kit = kit;
            Layout = layout;
            _indoors = indoors;
            _share = share;
        }

        /// <summary>What is set down apart, by name: each gathered on its own and hung hidden (Apart).</summary>
        private readonly SortedDictionary<string, Fittings> _apart = new SortedDictionary<string, Fittings>();
        private readonly Dictionary<string, GameObject> _aparts = new Dictionary<string, GameObject>();

        /// <summary>
        /// What is set down under a name, gathered on its own and hung by Into as a node of its
        /// own, hidden, for its owner to show: a pane's broken look (BrokenGlass).
        /// </summary>
        public Fittings Apart(string name)
        {
            if (!_apart.TryGetValue(name, out Fittings? apart))
            {
                apart = new Fittings(_kit, Layout, _indoors, _share);
                _apart[name] = apart;
            }

            return apart;
        }

        /// <summary>
        /// What other fittings of the same layout set down, appended after all these set down,
        /// as if set down here in turn — gathered, apart, the leaves and panes kept, the counts:
        /// a piece's fittings dressed on a worker while its lamps were hung here (MatchView, #312).
        /// The other is spent: what it gathered that nothing here was gathered with is taken, not copied.
        /// </summary>
        public void Append(Fittings other)
        {
            foreach (KeyValuePair<(bool Inside, bool Glass, bool Casts, int Along, int Up), Gathered> pair in other._gathered)
            {
                // What nothing was gathered into here is taken whole, not copied: other is spent.
                if (_gathered.TryGetValue(pair.Key, out Gathered? into))
                {
                    into.Append(pair.Value);
                }
                else
                {
                    _gathered[pair.Key] = pair.Value;
                }
            }

            foreach (KeyValuePair<string, Fittings> apart in other._apart)
            {
                Apart(apart.Key).Append(apart.Value);
            }

            Leaves.AddRange(other.Leaves);
            LeavesAt.AddRange(other.LeavesAt);
            Daylit.AddRange(other.Daylit);
            Triangles += other.Triangles;
            foreach (KeyValuePair<string, int> count in other._counts)
            {
                _counts[count.Key] = (_counts.TryGetValue(count.Key, out int was) ? was : 0) + count.Value;
            }

            foreach (KeyValuePair<string, int> cost in other._costs)
            {
                _costs[cost.Key] = (_costs.TryGetValue(cost.Key, out int was) ? was : 0) + cost.Value;
            }
        }

        /// <summary>
        /// A digest of everything set down so far — each gathering's place among them and every
        /// number of it (Gathered.Key), what is set down apart under each name, the leaves and
        /// the panes kept — and how many triangles: what dressing them on a worker leaves as it
        /// was (FittingsTests).
        /// </summary>
        public string Digest()
        {
            MeshShare.Hasher hash = MeshShare.Hasher.Start();
            Mix(ref hash);
            MeshShare.Key key = hash.Done(Triangles, _gathered.Count);
            return Triangles + " triangles, " + key.First.ToString("x16", System.Globalization.CultureInfo.InvariantCulture)
                + key.Second.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void Mix(ref MeshShare.Hasher hash)
        {
            void Long(ref MeshShare.Hasher into, ulong value)
            {
                into.Add((int)value);
                into.Add((int)(value >> 32));
            }

            void Double(ref MeshShare.Hasher into, double value)
            {
                Long(ref into, (ulong)BitConverter.DoubleToInt64Bits(value));
            }

            foreach (KeyValuePair<(bool Inside, bool Glass, bool Casts, int Along, int Up), Gathered> pair in _gathered)
            {
                hash.Add(pair.Key.Inside ? 1 : 0);
                hash.Add(pair.Key.Glass ? 1 : 0);
                hash.Add(pair.Key.Casts ? 1 : 0);
                hash.Add(pair.Key.Along);
                hash.Add(pair.Key.Up);
                MeshShare.Key made = pair.Value.Key();
                Long(ref hash, made.First);
                Long(ref hash, made.Second);
                hash.Add(made.Corners);
                hash.Add(made.Indices);
            }

            foreach (KeyValuePair<string, Fittings> apart in _apart)
            {
                foreach (char letter in apart.Key)
                {
                    hash.Add(letter);
                }

                apart.Value.Mix(ref hash);
            }

            foreach (Rect2 leaf in Leaves)
            {
                Double(ref hash, leaf.Position.X);
                Double(ref hash, leaf.Position.Y);
                Double(ref hash, leaf.Size.X);
                Double(ref hash, leaf.Size.Y);
            }

            foreach (double at in LeavesAt)
            {
                Double(ref hash, at);
            }

            foreach (WindowDaylight.Pane pane in Daylit)
            {
                hash.Add(pane.At.x);
                hash.Add(pane.At.y);
                hash.Add(pane.At.z);
                hash.Add(pane.Inward.x);
                hash.Add(pane.Inward.y);
                hash.Add(pane.Inward.z);
                hash.Add(pane.Wide);
                hash.Add(pane.High);
            }

            hash.Add(Triangles);
        }

        /// <summary>The nodes Into hung what was set down apart under, by its name: empty before it.</summary>
        public IReadOnlyDictionary<string, GameObject> Aparts => _aparts;

        public ShipLayout Layout { get; }

        /// <summary>
        /// While set, what is set down is cut off under the first height and over the second,
        /// in her ship space: a stair's stringer ends on the floor it stands on and at the
        /// deck it reaches. NaN for no cut.
        /// </summary>
        public float CutUnder { get; set; } = float.NaN;

        public float CutOver { get; set; } = float.NaN;

        /// <summary>
        /// While set, each corner of what is set down is brought where it gives, in her ship
        /// space in Unity's axes: her machinery brought in onto her drawn shell where her
        /// data's boxes stand past it (MachineryFittings). Null for none.
        /// </summary>
        public Func<Vector3, Vector3>? Fit { get; set; }

        /// <summary>
        /// Where a door's leaf lies open against a wall, each a rectangle of her plan and the
        /// height of its sill: what stands on a wall there is behind a door (PortFittings).
        /// </summary>
        public List<Rect2> Leaves { get; } = new List<Rect2>();

        public List<double> LeavesAt { get; } = new List<double>();

        /// <summary>
        /// Each pane of hers that shows the day from inside her (Finish.Daylight): where its glass
        /// is in her ship space, in Unity's axes, the way into her room from it, and how wide and
        /// high its glass is — what WindowDaylight lets the day in through.
        /// </summary>
        public List<WindowDaylight.Pane> Daylit { get; } = new List<WindowDaylight.Pane>();

        public ModelKit Kit => _kit;

        /// <summary>How many triangles have been gathered: what the models add to her.</summary>
        public int Triangles { get; private set; }

        private readonly SortedDictionary<string, int> _counts = new SortedDictionary<string, int>();

        /// <summary>How many triangles each part's copies came to, by its name.</summary>
        private readonly Dictionary<string, int> _costs = new Dictionary<string, int>();

        /// <summary>
        /// What was set down, in a line: how many of each part, and how many triangles in all;
        /// then the parts whose copies came to the most triangles, the costliest first.
        /// </summary>
        public string Told()
        {
            System.Text.StringBuilder told = new System.Text.StringBuilder("models: ");
            foreach (KeyValuePair<string, int> count in _counts)
            {
                told.Append(count.Value).Append(' ').Append(count.Key).Append(", ");
            }

            told.Append(Triangles).Append(" triangles").Append((char)10).Append("costliest models:");
            List<KeyValuePair<string, int>> costs = new List<KeyValuePair<string, int>>(_costs);
            costs.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            for (int index = 0; index < costs.Count && index < 24; index++)
            {
                told.Append(index == 0 ? " " : ", ").Append(costs[index].Key).Append(' ').Append(costs[index].Value / 1000).Append('k');
            }

            return told.ToString();
        }

        /// <summary>Whether a point of her ship space, in Unity's axes, is in one of her cells.</summary>
        public bool Inside(Vector3 point)
        {
            return _indoors != null && _indoors(point);
        }

        /// <summary>
        /// <summary>
        /// A place for a part by the axes it was modelled along (tools/models/kit.py), each a
        /// way in her ship space, in Unity's axes: its across (Blender's +X), its way out of
        /// the wall it stands on (-Y) and its up (+Z), scaled along each. The three need not
        /// be a turn of the model's own: a part set down mirrored is drawn mirrored.
        /// </summary>
        public static Matrix4x4 Stand(Vector3 at, Vector3 across, Vector3 outward, Vector3 up, Vector3 scale)
        {
            Matrix4x4 place = Matrix4x4.identity;
            place.SetColumn(0, across * scale.x);
            place.SetColumn(1, up * scale.z);
            place.SetColumn(2, -outward * scale.y);
            place.SetColumn(3, new Vector4(at.x, at.y, at.z, 1f));
            return place;
        }

        public static Matrix4x4 Stand(Vector3 at, Vector3 across, Vector3 outward, Vector3 up)
        {
            return Stand(at, across, outward, up, Vector3.one);
        }

        /// <summary>A part set down for good, but its meshes of one finish if told: sorted indoors or out by the point given.</summary>
        public void Add(string part, Matrix4x4 place, Vector3 probe, Finish? but = null)
        {
            Add(part, place, Inside(probe), but);
        }

        /// <summary>
        /// A part set down for good, indoors or out as told: but its meshes of one finish, and
        /// with its paint — what the model has in White, Wood or Tread — in another finish if given,
        /// and its covering — what it has in Upholstery — in another if given: a smoking room's leather;
        /// and its pane — what it has in Dark — in another if given: a porthole's daylight; and
        /// any finish recoated in another, as told: a hatch's canvas tarred, a mess table's cloth
        /// scrubbed deal.
        /// </summary>
        public void Add(string part, Matrix4x4 place, bool inside, Finish? but = null, Finish? painted = null, Finish? covered = null, Finish? glazed = null, IReadOnlyList<(Finish From, Finish To)>? recoated = null, Finish? only = null)
        {
            IReadOnlyList<ModelKit.Piece> pieces = _kit.Part(part);
            if (pieces.Count == 0)
            {
                Debug.LogWarning("models: no part " + part);
                return;
            }

            _counts[part] = (_counts.TryGetValue(part, out int counted) ? counted : 0) + 1;
            Vector3 scale = new Vector3(
                ((Vector3)place.GetColumn(0)).magnitude,
                ((Vector3)place.GetColumn(1)).magnitude,
                ((Vector3)place.GetColumn(2)).magnitude);
            float largest = Mathf.Max(scale.x, scale.y, scale.z);
            float smallest = Mathf.Min(scale.x, scale.y, scale.z);
            bool cut = !float.IsNaN(CutUnder) || !float.IsNaN(CutOver);
            bool stretched = cut || largest > smallest * 1.001f;
            bool mirrored = place.determinant < 0f;
            Matrix4x4 turned = place.inverse.transpose;
            bool casts = Casting.Contains(part);
            Vector4 at = place.GetColumn(3);
            int before = Triangles;
            int stretch = Mathf.FloorToInt(at.z / Along);
            int level = Mathf.FloorToInt(at.y / Deck);
            foreach (ModelKit.Piece piece in pieces)
            {
                if (piece.Finish == but || (only != null && piece.Finish != only))
                {
                    continue;
                }

                Finish finish = painted != null
                    && (piece.Finish == Finish.White || piece.Finish == Finish.Wood || piece.Finish == Finish.Tread)
                    ? painted.Value
                    : (covered != null && piece.Finish == Finish.Upholstery ? covered.Value
                        : (glazed != null && piece.Finish == Finish.Dark ? glazed.Value : piece.Finish));
                if (recoated != null)
                {
                    foreach ((Finish from, Finish to) in recoated)
                    {
                        finish = piece.Finish == from ? to : finish;
                    }
                }

                bool glass = finish == Finish.Glass || finish == Finish.Shard;
                var key = (inside, glass, casts && !glass, stretch, level);
                Gathered into = _gathered.TryGetValue(key, out Gathered? found) ? found : (_gathered[key] = new Gathered());

                List<int> corners = into.Corners[(int)finish];
                Triangles += piece.Corners.Length / 3;
                if (stretched)
                {
                    Triangles -= piece.Corners.Length / 3;
                    Triangles += Stretched(into, corners, piece, place, turned, scale, mirrored, CutUnder, CutOver, Fit);
                    continue;
                }

                int first = into.Points.Count;
                for (int index = 0; index < piece.Points.Length; index++)
                {
                    Vector3 point = place.MultiplyPoint3x4(piece.Points[index]);
                    into.Points.Add(Fit != null ? Fit(point) : point);
                    into.Normals.Add(turned.MultiplyVector(piece.Normals[index]).normalized);
                    Vector4 tangent = piece.Tangents[index];
                    Vector3 along = place.MultiplyVector(tangent).normalized;
                    into.Tangents.Add(new Vector4(along.x, along.y, along.z, mirrored ? -tangent.w : tangent.w));
                    into.Places.Add(piece.Places[index] * largest);
                }

                for (int index = 0; index < piece.Corners.Length; index += 3)
                {
                    corners.Add(first + piece.Corners[index]);
                    corners.Add(first + piece.Corners[index + (mirrored ? 2 : 1)]);
                    corners.Add(first + piece.Corners[index + (mirrored ? 1 : 2)]);
                }
            }

            _costs[part] = (_costs.TryGetValue(part, out int cost) ? cost : 0) + Triangles - before;
        }

        /// <summary>
        /// A flat quad of a finish's own picture, its corners in her ship space in Unity's axes,
        /// in order round it, each with its place on that picture, facing the way given: a
        /// sign's letter (CorridorFittings). Gathered with the rest, indoors or out as told,
        /// casting no shadow.
        /// </summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 normal, bool inside, Finish finish)
        {
            int stretch = Mathf.FloorToInt(a.z / Along);
            int level = Mathf.FloorToInt(a.y / Deck);
            var key = (inside, false, false, stretch, level);
            Gathered into = _gathered.TryGetValue(key, out Gathered? found) ? found : (_gathered[key] = new Gathered());
            Vector3 along = (b - a).normalized;
            Vector4 tangent = new Vector4(along.x, along.y, along.z, 1f);
            int first = into.Points.Count;
            foreach ((Vector3 point, Vector2 place) in new[] { (a, ua), (b, ub), (c, uc), (d, ud) })
            {
                into.Points.Add(point);
                into.Normals.Add(normal);
                into.Tangents.Add(tangent);
                into.Places.Add(place);
            }

            // Unity draws the face whose corners turn clockwise to the eye: the one whose cross looks out.
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            List<int> corners = into.Corners[(int)finish];
            foreach (int corner in turned ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 })
            {
                corners.Add(first + corner);
            }

            Triangles += 2;
        }

        /// <summary>
        /// A piece scaled along its own axes: each face laid out again along the two of the
        /// part's axes it lies nearest once scaled, a metre to a unit, as the model's own
        /// layout is at its own size (kit.py's box_uv).
        /// </summary>
        private static int Stretched(
            Gathered into,
            List<int> corners,
            ModelKit.Piece piece,
            Matrix4x4 place,
            Matrix4x4 turned,
            Vector3 scale,
            bool mirrored,
            float under,
            float over,
            Func<Vector3, Vector3>? fit)
        {
            int drawn = 0;
            List<Corner> face = new List<Corner>(8);
            List<Corner> kept = new List<Corner>(8);
            for (int index = 0; index < piece.Corners.Length; index += 3)
            {
                int a = piece.Corners[index];
                int b = piece.Corners[index + 1];
                int c = piece.Corners[index + 2];
                Vector3 pa = Vector3.Scale(piece.Points[a], scale);
                Vector3 pb = Vector3.Scale(piece.Points[b], scale);
                Vector3 pc = Vector3.Scale(piece.Points[c], scale);
                Vector3 looks = Vector3.Cross(pb - pa, pc - pa);
                int axis = Mathf.Abs(looks.x) >= Mathf.Abs(looks.y) && Mathf.Abs(looks.x) >= Mathf.Abs(looks.z)
                    ? 0
                    : (Mathf.Abs(looks.y) >= Mathf.Abs(looks.z) ? 1 : 2);

                // The model's own layout (kit.py) in Blender's axes, which are (x, z, y) of these:
                // across a wall and up it, or across and out for a face that looks up or down.
                int u = axis == 0 ? 2 : 0;
                int v = axis == 1 ? 2 : 1;
                Vector3 alongU = Vector3.zero;
                alongU[u] = 1f;
                Vector3 alongV = Vector3.zero;
                alongV[v] = 1f;
                Vector3 tangent = place.MultiplyVector(alongU).normalized;
                Vector3 other = place.MultiplyVector(alongV).normalized;
                face.Clear();
                foreach (int corner in new[] { a, mirrored ? c : b, mirrored ? b : c })
                {
                    Vector3 point = Vector3.Scale(piece.Points[corner], scale);
                    Vector3 normal = turned.MultiplyVector(piece.Normals[corner]).normalized;
                    Vector3 across = (tangent - (normal * Vector3.Dot(normal, tangent))).normalized;
                    float hand = Vector3.Dot(Vector3.Cross(normal, across), other) < 0f ? -1f : 1f;
                    face.Add(new Corner
                    {
                        Point = place.MultiplyPoint3x4(piece.Points[corner]),
                        Normal = normal,
                        Tangent = new Vector4(across.x, across.y, across.z, hand),
                        Place = new Vector2(point[u], point[v]),
                    });
                }

                if (!float.IsNaN(under))
                {
                    Cut(face, kept, under, 1f);
                }

                if (!float.IsNaN(over))
                {
                    Cut(face, kept, over, -1f);
                }

                int first = into.Points.Count;
                foreach (Corner corner in face)
                {
                    into.Points.Add(fit != null ? fit(corner.Point) : corner.Point);
                    into.Normals.Add(corner.Normal);
                    into.Tangents.Add(corner.Tangent);
                    into.Places.Add(corner.Place);
                }

                for (int fan = 2; fan < face.Count; fan++)
                {
                    corners.Add(first);
                    corners.Add(first + fan - 1);
                    corners.Add(first + fan);
                    drawn++;
                }
            }

            return drawn;
        }

        private struct Corner
        {
            public Vector3 Point;
            public Vector3 Normal;
            public Vector4 Tangent;
            public Vector2 Place;
        }

        /// <summary>What of a flat face lies on the side of a height a way (1 over it, -1 under it) points to.</summary>
        private static void Cut(List<Corner> face, List<Corner> spare, float height, float way)
        {
            spare.Clear();
            for (int index = 0; index < face.Count; index++)
            {
                Corner from = face[index];
                Corner to = face[(index + 1) % face.Count];
                float before = (from.Point.y - height) * way;
                float after = (to.Point.y - height) * way;
                if (before >= 0f)
                {
                    spare.Add(from);
                }

                if ((before >= 0f) != (after >= 0f))
                {
                    float share = before / (before - after);
                    spare.Add(new Corner
                    {
                        Point = Vector3.Lerp(from.Point, to.Point, share),
                        Normal = Vector3.Lerp(from.Normal, to.Normal, share).normalized,
                        Tangent = from.Tangent,
                        Place = Vector2.Lerp(from.Place, to.Place, share),
                    });
                }
            }

            face.Clear();
            face.AddRange(spare);
        }

        /// <summary>
        /// A part, or its meshes of one finish, as a thing of its own under a parent, to move
        /// or to light apart from the rest: a door's leaf, a lamp's globe. Each mesh has its
        /// copy in the sea's excluder under it, off until its owner says it is inside her
        /// (StructureView.Twin).
        /// </summary>
        public GameObject Loose(string part, Transform parent, string named, Finish? only = null)
        {
            return Loose(_kit, part, parent, named, only);
        }

        public static GameObject Loose(ModelKit kit, string part, Transform parent, string named, Finish? only = null)
        {
            GameObject made = new GameObject(named);
            made.transform.SetParent(parent, false);
            foreach (ModelKit.Piece piece in kit.Part(part))
            {
                if (only != null && piece.Finish != only)
                {
                    continue;
                }

                GameObject drawn = MeshNode.Made(piece.Mesh.name);
                drawn.transform.SetParent(made.transform, false);
                drawn.GetComponent<MeshFilter>().sharedMesh = piece.Mesh;
                MeshRenderer renderer = drawn.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = kit.Of(piece.Finish);
                renderer.renderingLayerMask = MatchView.Indoors;
                StructureView.Twin(renderer, kit.Excluder);
            }

            return made;
        }

        /// <summary>What was gathered, as renderers under a node of hers: nothing is gathered after it.</summary>
        /// <summary>
        /// Works out ahead, on as many workers as are free, the key each mesh gathered here is
        /// shared between her pieces by (MeshShare.Key) — every number of it hashed in order,
        /// some twelve million points a piece of a Titanic, half a second of the main thread
        /// a piece where Into worked them out (#312) —, for Into to take; touching no Unity
        /// object. Nothing where her pieces share none; asked again of what is gathered into
        /// after, Into works its key out anew.
        /// </summary>
        public void KeyAhead()
        {
            if (_share == null)
            {
                return;
            }

            List<Gathered> all = new List<Gathered>();
            Gather(all);
            Parallel.For(0, all.Count, at => all[at].Keyed = all[at].Key());
        }

        private void Gather(List<Gathered> all)
        {
            all.AddRange(_gathered.Values);
            foreach (Fittings apart in _apart.Values)
            {
                apart.Gather(all);
            }
        }

        /// <summary>
        /// Every mesh gathered here and apart that is not shared made at once (Begin,
        /// MeshBatch), and all of them hung in turn (Hang).
        /// </summary>
        public void Into(Transform parent)
        {
            MeshBatch meshes = new MeshBatch();
            Begin(meshes);
            meshes.Make();
            Hang(parent);
        }

        /// <summary>
        /// Begins its meshes and those of what is set down apart in a batch, in the order Hang
        /// hangs them: what another layout of hers gathered alike drawn with its mesh, not a copy
        /// (MeshShare) — the batch awaiting that mesh's, where it is still being made —, the rest
        /// added to the batch and shared in turn, as if each were made as it is hung. Hung (Hang)
        /// once the batch is ended.
        /// </summary>
        public void Begin(MeshBatch meshes)
        {
            foreach (KeyValuePair<(bool Inside, bool Glass, bool Casts, int Along, int Up), Gathered> held in _gathered)
            {
                Gathered gathered = held.Value;
                if (gathered.Points.Count == 0)
                {
                    continue;
                }

                MeshShare.Key key = _share != null ? gathered.Shared() : default;
                if (_share != null && _share.TryGet(key, out Mesh mesh, out Material[] materials))
                {
                    gathered.Mesh = mesh;
                    gathered.Materials = materials;
                    gathered.Fresh = false;
                    MeshBatch? making = MeshBatch.Making(mesh);
                    if (making != null)
                    {
                        meshes.Await(making);
                    }

                    continue;
                }

                gathered.Begin(meshes, Named(held.Key), _kit.Materials);
                _share?.Add(key, gathered.Mesh!, gathered.Materials);
            }

            foreach (Fittings apart in _apart.Values)
            {
                apart.Begin(meshes);
            }
        }

        private static string Named((bool Inside, bool Glass, bool Casts, int Along, int Up) key)
        {
            return "Fittings" + (key.Glass ? "' glass" : string.Empty) + (key.Inside ? " indoors" : string.Empty) + " " + key.Along + " " + key.Up;
        }

        /// <summary>
        /// What was gathered hung under a node of hers, its meshes begun (Begin) and their batch
        /// ended: each mesh made here let go of in memory once on the card.
        /// </summary>
        public void Hang(Transform parent)
        {
            GameObject holder = new GameObject("Fittings");
            holder.transform.SetParent(parent, false);
            foreach (KeyValuePair<(bool Inside, bool Glass, bool Casts, int Along, int Up), Gathered> held in _gathered)
            {
                Draw(holder.transform, Named(held.Key), held.Value, held.Key.Inside ? MatchView.Indoors : MatchView.OpenAir, held.Key.Casts, held.Key.Inside);
            }

            foreach (KeyValuePair<string, Fittings> apart in _apart)
            {
                GameObject node = new GameObject("Apart " + apart.Key);
                node.transform.SetParent(holder.transform, false);
                apart.Value.Hang(node.transform);
                node.SetActive(false);
                _aparts[apart.Key] = node;
            }
        }

        private void Draw(Transform parent, string named, Gathered gathered, uint layers, bool shadows, bool inside)
        {
            Mesh? mesh = gathered.Mesh;
            if (mesh == null)
            {
                return;
            }

            GameObject made = MeshNode.Made(named);
            made.transform.SetParent(parent, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterials = gathered.Materials;
            drawn.renderingLayerMask = layers;
            drawn.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            // What is gathered here never moves within her: a lamp's shadow keeps it (ShipLamps.ShadowTurn).
            drawn.staticShadowCaster = true;
            if (inside)
            {
                StructureView.Twin(drawn, _kit.Excluder).enabled = true;
            }

            // Nothing in a match reads it again: its copy in memory is let go once it is on the
            // card. The edit-mode tests read what was drawn, so out of play it is kept.
            if (gathered.Fresh && Application.isPlaying)
            {
                mesh.UploadMeshData(true);
            }
        }
    }
}
