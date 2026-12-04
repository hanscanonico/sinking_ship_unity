using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// A lamp under the deckhead of every room of hers a body can stand in, lit as the pose
    /// has the room's cell lit (ShipPose.LitAt): warm on her generator, a dim red on her
    /// emergency power, dark on nothing. A bulb of 1912 in physical units: a filament's
    /// lumens and colour, a globe's width — so what it shines on has no pin of a highlight —
    /// and a shadow, for the lamps near the eye; one further off than ShadowReach casts none,
    /// and one further than Reach is not lit at all. A lamp lights what is inside her and
    /// nothing in the open air. Each hangs in its fitting where her layout has something to
    /// hang it from (LampPlaces) — the fitting's model set down by the Fittings given, and
    /// what glows of it, the globe or the bulb, as bright as the lamp is —; with no Fittings
    /// it is a small sphere that glows. A great room's lamp is an electrolier of so many bulbs
    /// (LampPlaces.Great): a third of them its globes, lighting every way (Upward), the rest
    /// shaded and thrown down onto the floor of its square, Spread wide — so its deckhead is
    /// not lit as by a score of cabins' lamps — each reaching past the square's far corner.
    /// </summary>
    public sealed class ShipLamps
    {
        /// <summary>A filament lamp of some seventy candlepower in an opal globe, and what colour it burns.</summary>
        public const float Lumens = 900f;
        public const float EmergencyLumens = 80f;
        public const float Kelvin = 2900f;
        /// <summary>
        /// How far a lamp lights, and how far from the eye a lamp is lit at all: HDRP lists the
        /// lights of each tile of the screen, 64 at most, and a lamp whose reach takes in a
        /// visible point is listed in its tile. On the Titanic a 9 m reach took in a hundred
        /// lamps about any point and dropped the rest tile by tile; 6 m takes in some thirty, and
        /// past it a bulb's inverse square has left a cabin almost nothing.
        /// </summary>
        public const float Range = 6f;

        /// <summary>How wide a lamp's globe is: the light's own width, and the sphere drawn for it.</summary>
        public const float Globe = 0.12f;

        /// <summary>How far from the eye a lamp still casts shadows, and how far it is still lit.</summary>
        public const float ShadowReach = 14f;

        /// <summary>
        /// How many lamps cast shadows at once, the nearest the eye within ShadowReach, and
        /// how many pixels square each face of a lamp's shadow is: a lamp's kept shadow is six
        /// faces of the cached atlas, 4096 square, which holds some forty at this size. A lamp
        /// without its shadow lights through her walls, so every lamp near enough to light
        /// what the eye sees keeps one; a globe's shadow is soft, and wants no more pixels.
        /// </summary>
        public const int Shadowed = 32;
        public const int ShadowPixels = 256;

        /// <summary>How many lamps cast shadows now: Shadowed, but while `make bench COSTS=1` weighs what their shadows cost (BenchRun).</summary>
        public static int ShadowedNow = Shadowed;

        /// <summary>
        /// How many shadow maps HDRP is let draw or keep a frame (the HDRP assets' maxShadowRequests,
        /// SceneAuthoring): a lamp's six faces and its downlight's one for each of the Shadowed lamps,
        /// and room over for the sun's cascades and her deck lights. At HDRP's 128 a frame the
        /// Shadowed lamps' 200-odd faces ran past it, and whichever faces HDRP listed past it were
        /// dropped that frame — a lamp near the eye lit through her walls, or not, by the order
        /// HDRP took its lights in.
        /// </summary>
        public const int ShadowRequests = 512;
        public const float Reach = 24f;

        /// <summary>
        /// How far a lamp turns, in degrees, before its shadow is drawn again. Her rooms and
        /// what never moves in them are drawn into a lamp's shadow once and kept (HDRP's cached
        /// shadows): the lamp goes where her rooms go, so the shadow stays true however far she
        /// is carried, and only turning her — a lamp's shadow faces lie along the world's axes —
        /// makes it stale. What moves — a body, a door's leaf, a crate — is drawn into it every
        /// frame.
        /// </summary>
        public const float ShadowTurn = 0.5f;

        /// <summary>
        /// How many of her shadowed lamps a frame draws their kept shadow again as she turns
        /// (TurnShadows), those turned furthest past ShadowTurn first. Her lamps all turn as one,
        /// so left to HDRP (a light's updateUponLightMovement) every shadowed lamp drew its six
        /// faces again in the one frame she passed ShadowTurn: some two hundred faces of her
        /// rooms, a tenth of a second of that frame, over and over as she rolled (#312). A few a
        /// frame, every one of the Shadowed is drawn again within a handful of frames.
        /// </summary>
        public const int TurnedAFrame = 4;

        /// <summary>
        /// How many lamps a frame newly take their kept shadow, the nearest first (Shade): each is
        /// placed in HDRP's cached atlas and drawn whole as it is, six faces of her rooms. Walking
        /// her, the nearest Shadowed change a few at a time; through a door into a saloon, a dozen
        /// at once, near a tenth of a second of that frame's shadows (#312). One waiting its turn
        /// lights a frame or two longer as every lit lamp past the Shadowed does, as it did the
        /// frame before. Where the eye has jumped past JumpMetres since it was last shaded — a
        /// cut, a picture's station — every one is placed at once, as it was.
        /// </summary>
        public const int PlacedAFrame = 4;
        public const double JumpMetres = 2.0;

        /// <summary>Whether her shadowed lamps are drawn again as she turns (TurnShadows): off only while `make bench COSTS=1` weighs what it costs.</summary>
        public static bool RedrawTurned = true;

        /// <summary>How many lamps have drawn their kept shadow again as she turned (TurnShadows) since the game began: `make bench` says how many while it timed.</summary>
        public static int TurnedRedraws { get; private set; }

        /// <summary>How wide an electrolier's shaded bulbs throw their light down, in degrees across, and how far their shadow is held off what it falls on.</summary>
        public const float Spread = 150f;
        public const float ShadedBias = 1.5f;

        /// <summary>
        /// How many of an electrolier's bulbs light every way, its globes, the third of them:
        /// the rest are shaded down onto its floor. All of them down leaves its deckhead dark, and
        /// an eye that meters a room by what it sees opens up until the floor is white.
        /// </summary>
        public static int Upward(int bulbs)
        {
            return System.Math.Max(1, (int)System.Math.Round(bulbs / 3.0));
        }

        /// <summary>
        /// The share of what a lamp sends out that its room's floor gives back up: her rooms see
        /// no sky (MatchSky's indirect lighting, which scales screen-space GI too), so without it
        /// what faces down and away from a lamp — a slung berth's underside, a beam's, a table's —
        /// was black (#181). It is a box of light the size of the room's floor, thrown straight up
        /// from it to the deckhead (GivesBack): as bright, in lux, as the floor's share of the lamp's
        /// lumens over its area, the same everywhere in the room, lighting only what faces down
        /// inside her and nothing past her deckhead or her walls, diffuse, casting no shadow, and
        /// burning as its lamp burns — dim on her emergency power, dark with the room.
        /// </summary>
        public const float Bounce = 0.6f;

        /// <summary>How far over the floor the box of bounced light starts, and how far past the lamp it reaches up: to the deckhead it hangs under.</summary>
        public const double BounceFloor = 0.02;
        public const double BounceOver = 0.4;

        /// <summary>How far past the deckhead the box of bounced light reaches, so the deckhead is not at the very end of it, where HDRP fades a light out.</summary>
        public const double BouncePast = 0.15;

        /// <summary>
        /// The share of what a room's floor gives back up that falls across onto its walls: a
        /// wall sees half the floor under it. Thrown up alone it lit only what faces down, and a
        /// wall that saw none of the lamps — a recess's sides, a cabin's corner past its berth —
        /// stood black beside one lit cream (#225). Four boxes of light, one thrown across the
        /// room at each of its walls, as wide and high as the room and no further past it.
        /// </summary>
        public const float Walls = 0.5f;

        /// <summary>How near the eye, in metres, a room's lamp is for its walls to be given their light: as near as a lamp casts its shadow, so the screen's lists of lights stay short.</summary>
        public const float WallReach = ShadowReach;

        /// <summary>
        /// How many times over the height between the eye and a room counts in how far it is
        /// (Seen), and how many of the lights nearest the eye are lit at once: her lamps, her
        /// rooms' bounced light, and her rooms' walls' (four boxes each). HDRP lists at most 64
        /// lights to a tile of the screen and drops the rest, in squares (#220, #273); these keep
        /// the lights that light what the eye sees under it, with her panes' day (WindowDaylight.Most).
        /// </summary>
        public const double Storey = 4.0;
        public const int MostLamps = 48;
        public const int MostRooms = 24;
        public const int MostWalled = 4;

        /// <summary>
        /// How many times as far a lamp or room behind the eye counts in that ranking, and how
        /// far behind the eye, in metres, it must lie to count so: a lamp just behind still
        /// lights the floor before the eye.
        /// </summary>
        public const double Behind = 3.0;
        public const double Leeway = 4.0;

        /// <summary>How high over its room's floor a lamp hangs.</summary>
        public const double Height = 2.12;

        private static readonly Color Emergency = new Color(1f, 0.16f, 0.08f);
        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");

        private readonly List<Light> _lamps = new List<Light>();
        private readonly List<Renderer?> _globes = new List<Renderer?>();
        private readonly List<float> _widths = new List<float>();
        private readonly List<int> _bulbs = new List<int>();

        /// <summary>Per lamp, its electrolier's shaded downlight, or null for a lamp of one bulb.</summary>
        private readonly List<Light?> _downs = new List<Light?>();

        /// <summary>
        /// Per lamp, the light its room gives back (Bounce): on the first lamp of each room, for
        /// all of them, once made (Make); null on the rest, and until then.
        /// </summary>
        private readonly List<Light?> _bounces = new List<Light?>();

        /// <summary>Per lamp, the light its room's floor throws across onto its four walls (Walls), made with its Bounce; null on the rest.</summary>
        private readonly List<Light[]?> _walls = new List<Light[]?>();

        /// <summary>
        /// Per lamp, the room whose floor gives back its lamps' light on it, where it hangs and
        /// how high her deckhead stands over it: on the first lamp of each room, null on the rest.
        /// A room's boxes of light (GivesBack) are made as it first comes among the MostRooms
        /// nearest the eye (Make, as Shade has found them), and kept: a Titanic's are five to a
        /// room, some twenty-three thousand lights, of which those few rooms' are ever on. Made
        /// all as she was drawn, they were a seventh of the main thread's time on her lamps, and
        /// a quarter of all her nodes, and then lay off (#312).
        /// </summary>
        private readonly List<(ShipRoom Room, Vec3 Place, double Deckhead)?> _givesBack = new List<(ShipRoom Room, Vec3 Place, double Deckhead)?>();

        /// <summary>How many rooms' boxes of light have been made since the game began (Make).</summary>
        public static int RoomsBoxed { get; private set; }

        /// <summary>
        /// Whether she has been shaded for an eye (Shade): until then every lamp counts as in
        /// reach, and Show switches on every lamp her power lights. MatchView shades her before
        /// she is first shown lit, so only the lamps near the eye come on.
        /// </summary>
        public bool Shaded => _wallsNear.Count >= _lamps.Count;

        /// <summary>Per lamp, how many bulbs and lamps its room has in all, which its Bounce gives back.</summary>
        private readonly List<int> _roomBulbs = new List<int>();
        private readonly List<int> _roomLamps = new List<int>();

        /// <summary>Per lamp, whether its room was within Reach, and within WallReach, of the eye when last shaded (Shade); true till then.</summary>
        private readonly List<bool> _roomNear = new List<bool>();
        private readonly List<bool> _wallsNear = new List<bool>();

        /// <summary>Per lamp, its room's floor and how high its deckhead stands, how near the eye its room is measured by.</summary>
        private readonly List<(Rect2 Area, double Floor, double Top)> _rooms = new List<(Rect2 Area, double Floor, double Top)>();

        /// <summary>Per lamp, the area of its room's floor, in square metres.</summary>
        private readonly List<float> _floors = new List<float>();

        /// <summary>The colour of the day let in through her panes, in kelvin: the sky's, not the sun's.</summary>
        public const float DayKelvin = 6500f;

        /// <summary>Per lamp, the light its room's lamps give back now, in lux, and in what colour; and the day's.</summary>
        private readonly List<float> _lampLux = new List<float>();
        private readonly List<Color> _lampColour = new List<Color>();
        private readonly List<float> _dayLux = new List<float>();

        /// <summary>The panes that let the day into a room with lamps, each with the lamp that gives back its room's light.</summary>
        private readonly List<(int Lamp, WindowDaylight.Pane Pane)> _glazing = new List<(int Lamp, WindowDaylight.Pane Pane)>();

        /// <summary>Per room of the layout, the lamp that gives back its light (the room's first), or none.</summary>
        private readonly Dictionary<int, int> _giverOf = new Dictionary<int, int>();
        private readonly RoomIndex _roomIndex;
        private readonly float[] _glass;
        private readonly List<Vec3> _places = new List<Vec3>();
        private readonly List<(double Far, int Lamp)> _near = new List<(double Far, int Lamp)>();
        private readonly List<(double Far, int Lamp)> _lampsBy = new List<(double Far, int Lamp)>();
        private readonly List<(double Far, int Lamp)> _roomsBy = new List<(double Far, int Lamp)>();
        private int[] _rank = System.Array.Empty<int>();
        private readonly HashSet<int> _shadowed = new HashSet<int>();

        /// <summary>Where the eye was when her lamps were last shaded, in her ship space: how far it has gone since (PlacedAFrame).</summary>
        private Vec3 _shadedFrom = Vec3.Inf;

        /// <summary>Whether she had been shown lit (Show) when last shaded: the first shading after is placed whole, as a jump.</summary>
        private bool _shadedLit;

        /// <summary>Per lamp, how it stood when its kept shadow was last drawn: the turn its shadow is true for (TurnShadows).</summary>
        private readonly List<Quaternion> _drawnAt = new List<Quaternion>();
        private readonly List<(float Turned, int Lamp)> _turned = new List<(float Turned, int Lamp)>();
        private readonly MaterialPropertyBlock _glow = new MaterialPropertyBlock();

        /// <summary>
        /// Her hanging globes swinging as she turns (LampSwing): one pendulum for all of them,
        /// as all hang from her one frame; per globe, the node it hangs from, where it hangs,
        /// and which turn of the pendulum it was last drawn at.
        /// </summary>
        private readonly LampSwing _swing = new LampSwing();
        private readonly List<Transform> _hanging = new List<Transform>();
        private readonly List<Vec3> _hangingAt = new List<Vec3>();
        private readonly List<int> _hungAt = new List<int>();
        private int _turns;
        private Quaternion _turn = Quaternion.identity;

        /// <summary>
        /// Where a layout's lamps hang (Plan): per room lit, in her rooms' order, its lamps and
        /// how many bulbs they carry; per lamp, in order, where it hangs and how high her deckhead
        /// stands over it; and her rooms indexed. Worked out from her layout alone, on a worker
        /// beside her body (MatchView.BeginWorkers): every room of a Titanic looked over its
        /// deckhead, its blockers and its cells for where its lamps hang, on the main thread as
        /// they were hung (#312).
        /// </summary>
        public sealed class Planned
        {
            /// <summary>Whether its lamps hang where her fittings' lights are, or Height over the floor, as with no fittings.</summary>
            public readonly bool Fitted;
            public readonly RoomIndex Rooms;
            public readonly List<(int Room, List<LampPlaces.Hung> Hung, int Bulbs)> Lit = new List<(int Room, List<LampPlaces.Hung> Hung, int Bulbs)>();
            public readonly List<(Vec3 Place, double Deckhead)> Lamps = new List<(Vec3 Place, double Deckhead)>();

            public Planned(bool fitted, RoomIndex rooms)
            {
                Fitted = fitted;
                Rooms = rooms;
            }
        }

        /// <summary>Where a layout's lamps hang (Planned), for fittings or with none: her layout alone read, so on any thread.</summary>
        public static Planned Plan(ShipLayout layout, bool fitted)
        {
            CellMap? cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            RoomKind[] kinds = RoomKinds.Of(layout);

            // Her platforms and blockers indexed, so each lamp looks only at those near it (LampPlaces.Overhead).
            LampPlaces.Overhead overhead = new LampPlaces.Overhead(layout);
            Planned plan = new Planned(fitted, new RoomIndex(layout));
            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                ShipRoom room = layout.Rooms[index];
                if (room.CrawlSpace)
                {
                    continue;
                }

                List<LampPlaces.Hung> hung = LampPlaces.All(layout, room, cells, kinds[index], overhead);
                int bulbs = 0;
                foreach (LampPlaces.Hung one in hung)
                {
                    bulbs += one.Bulbs;
                }

                plan.Lit.Add((index, hung, bulbs));
                foreach (LampPlaces.Hung one in hung)
                {
                    // With no fittings, a lamp hangs Height over the floor: over the middle where it is the room's only one.
                    Vec2 over = hung.Count == 1 ? room.Area.GetCenter() : new Vec2(one.Light.X, one.Light.Z);
                    Vec3 place = fitted ? one.Light : new Vec3(over.X, room.FloorHeight + Height, over.Y);
                    plan.Lamps.Add((place, Deckhead(cells, room, place)));
                }
            }

            return plan;
        }

        public ShipLamps(ShipLayout layout, Transform ship, Material globe, Material excluder, Fittings? fittings = null)
            : this(layout, Plan(layout, fittings != null), ship, globe, excluder, fittings)
        {
        }

        /// <summary>
        /// Hangs a layout's lamps where they were planned (Plan, worked out ahead where it may
        /// be) under her node, their fittings set down by the Fittings given; planned again here
        /// if planned with fittings and given none, or the other way.
        /// </summary>
        public ShipLamps(ShipLayout layout, Planned plan, Transform ship, Material globe, Material excluder, Fittings? fittings)
        {
            if (plan.Fitted != (fittings != null))
            {
                plan = Plan(layout, fittings != null);
            }

            Mesh sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            _roomIndex = plan.Rooms;
            int planned = 0;
            foreach ((int index, List<LampPlaces.Hung> hung, int bulbs) in plan.Lit)
            {
                ShipRoom room = layout.Rooms[index];
                for (int at = 0; at < hung.Count; at++)
                {
                    (Vec3 place, double deckhead) = plan.Lamps[planned++];
                    Hang(room, hung[at], place, ship, globe, excluder, fittings, sphere);

                    // The room's first lamp carries what its floor gives back of all of them,
                    // its boxes of light made as the room first comes near the eye (Make).
                    int lamp = _lamps.Count - 1;
                    _bounces.Add(null);
                    _walls.Add(null);
                    _givesBack.Add(at == 0 ? ((ShipRoom Room, Vec3 Place, double Deckhead)?)(room, place, deckhead) : null);
                    if (at == 0)
                    {
                        _giverOf[index] = lamp;
                    }

                    _rooms.Add((room.Area, room.FloorHeight, deckhead));
                    _roomBulbs.Add(bulbs);
                    _roomLamps.Add(hung.Count);
                    _floors.Add((float)(room.Area.Size.X * room.Area.Size.Y));
                    _lampLux.Add(0f);
                    _lampColour.Add(Color.white);
                    _dayLux.Add(0f);
                }
            }

            _glass = new float[_lamps.Count];
            _rank = new int[_lamps.Count];
        }

        /// <summary>How far into her room from a pane a point is asked which room the pane lets the day into, in metres.</summary>
        private const double PaneInto = 0.3;

        /// <summary>Takes the panes that let the day in (WindowDaylight), each given to the lamp that gives back its room's light; a pane into a room with no lamp gives none back.</summary>
        public void Glaze(IReadOnlyList<WindowDaylight.Pane> panes)
        {
            _glazing.Clear();
            foreach (WindowDaylight.Pane pane in panes)
            {
                int room = _roomIndex.RoomAround(Axes.ToSim(pane.At + (pane.Inward * (float)PaneInto)), PaneInto);
                if (room >= 0 && _giverOf.TryGetValue(room, out int lamp))
                {
                    _glazing.Add((lamp, pane));
                }
            }
        }

        /// <summary>How many panes let the day into a room whose floor gives it back.</summary>
        public int Glazed => _glazing.Count;

        /// <summary>
        /// How bright, in lux, a room's floor gives back the day let in through so many square
        /// metres of glass so many nits bright, over so many square metres of floor: what the day
        /// lights on its floor — the glass's luminance times pi over its area, spread over the
        /// floor — of which the floor gives back its Bounce, up and across (Walls), as it gives
        /// back its lamps'. Laid only on the panes, the day lit a windowed room's floor and walls
        /// and grazed its deckhead, which stood dim by day under its lamps (#225, the gymnasium).
        /// It rides the room's own boxes of light: no light more, so no tile's list longer (#220).
        /// </summary>
        public static float DayLux(float nits, float glass, float floor)
        {
            return Bounce * Mathf.PI * nits * glass / Mathf.Max(1f, floor);
        }

        /// <summary>Gives back the day let in through each room's dry panes (WindowDaylight.Dry) under a pose, the day so many nits bright through them.</summary>
        public void Day(ShipPose pose, float nits)
        {
            System.Array.Clear(_glass, 0, _glass.Length);
            if (nits > 0f)
            {
                foreach ((int lamp, WindowDaylight.Pane pane) in _glazing)
                {
                    if (WindowDaylight.Dry(pose, pane))
                    {
                        _glass[lamp] += pane.Wide * pane.High;
                    }
                }
            }

            for (int index = 0; index < _lamps.Count; index++)
            {
                if (_givesBack[index] == null)
                {
                    continue;
                }

                float day = DayLux(nits, _glass[index], _floors[index]);
                if (Mathf.Abs(day - _dayLux[index]) > 0.01f * Mathf.Max(1f, day))
                {
                    _dayLux[index] = day;
                    Give(index);
                }
            }
        }

        /// <summary>
        /// Sets what a room gives back on its first lamp's boxes of light: its lamps' and the
        /// day's, in lux, each in its colour; on while either is and the room is near the eye.
        /// </summary>
        private void Give(int index)
        {
            if (_givesBack[index] == null)
            {
                return;
            }

            SetGiven(index);
            Switch(index);
        }

        /// <summary>Sets a room's boxes of light, where they are made, to what its floor gives back: its lamps' and the day's, in lux, each in its colour.</summary>
        private void SetGiven(int index)
        {
            Light? back = _bounces[index];
            if (back == null)
            {
                return;
            }

            float lamps = _lampLux[index];
            float day = _dayLux[index];
            float given = lamps + day;
            Color colour = given > 0f
                ? ((_lampColour[index] * lamps) + (Mathf.CorrelatedColorTemperatureToRGB(DayKelvin) * day)) / given
                : Color.white;
            back.intensity = given;
            back.color = colour;
            foreach (Light wall in _walls[index]!)
            {
                wall.intensity = given * Walls;
                wall.color = colour;
            }
        }

        /// <summary>Makes a room's boxes of light under its first lamp (GivesBack), off, and sets them to what its floor gives back now.</summary>
        private void Make(int index)
        {
            (ShipRoom room, Vec3 place, double deckhead) = _givesBack[index]!.Value;
            GivesBack(index, room, place, deckhead);
            SetGiven(index);
            RoomsBoxed++;
        }

        /// <summary>How far a lamp hung so high over its room's floor lights: Range, and as much again as it hangs over Height — a lamp under the deckhead of a boiler room reaches her floor.</summary>
        public static float Reaching(double overFloor)
        {
            return Range + Mathf.Max(0f, (float)(overFloor - Height));
        }

        /// <summary>One lamp of a room, hung at a place: its light, and its fitting or a sphere that glows.</summary>
        private void Hang(ShipRoom room, LampPlaces.Hung hung, Vec3 place, Transform ship, Material globe, Material excluder, Fittings? fittings, Mesh sphere)
        {
            GameObject made = new GameObject("Lamp · " + room.Name);
            made.transform.SetParent(ship, false);
            made.transform.localPosition = Axes.Point(place);
            float range = Mathf.Max(Reaching(place.Y - room.FloorHeight), (float)hung.Reach);
            Light lamp = Lit(made, LightType.Point, range);
            _lamps.Add(lamp);
            _places.Add(place);
            _bulbs.Add(hung.Bulbs);

            // An electrolier's shaded bulbs: thrown down onto the floor of its square, Spread
            // wide, rather than all onto the deckhead it hangs under.
            Light? down = null;
            if (hung.Bulbs > Upward(hung.Bulbs))
            {
                GameObject shaded = new GameObject("Electrolier");
                shaded.transform.SetParent(made.transform, false);
                shaded.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                down = Lit(shaded, LightType.Spot, range);
                down.spotAngle = Spread;
                down.innerSpotAngle = Spread * 0.5f;
                HDAdditionalLightData spot = shaded.GetComponent<HDAdditionalLightData>();
                spot.enableSpotReflector = true;

                // A wide cone's shadow lies at a slant across her walls: held off them, or it stripes them.
                spot.normalBias = ShadedBias;
                spot.slopeBias = ShadedBias;
            }

            _downs.Add(down);

            if (fittings != null)
            {
                // Its fitting, and what glows of it: as wide as the model's globe or bulb. A globe
                // hangs whole from its mounting face, to swing.
                if (hung.Globe)
                {
                    _globes.Add(LampFittings.Swinging(fittings, hung, made.transform, out Transform? hanger));
                    if (hanger != null)
                    {
                        _hanging.Add(hanger);
                        _hangingAt.Add(place);
                        _hungAt.Add(-1);
                    }
                }
                else
                {
                    _globes.Add(LampFittings.Hang(fittings, hung, made.transform));
                }

                _widths.Add((float)hung.Radius * 2f);
                return;
            }

            _widths.Add(Globe);
            GameObject drawn = MeshNode.Made("Globe");
            drawn.transform.SetParent(made.transform, false);
            drawn.transform.localScale = Vector3.one * Globe;
            drawn.GetComponent<MeshFilter>().sharedMesh = sphere;
            MeshRenderer renderer = drawn.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = globe;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.renderingLayerMask = MatchView.Indoors;
            _globes.Add(renderer);

            // The sea is not drawn over a globe inside her.
            GameObject unsea = MeshNode.Made("Sea excluder");
            unsea.transform.SetParent(drawn.transform, false);
            unsea.transform.localScale = Vector3.one * 1.05f;
            unsea.GetComponent<MeshFilter>().sharedMesh = sphere;
            MeshRenderer kept = unsea.GetComponent<MeshRenderer>();
            kept.sharedMaterial = excluder;
            kept.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>A lamp's light of a type on a node, reaching so far: in lumens at a filament's colour, lighting only what is inside her; its shadow kept, and cast only near the eye (Shade).</summary>
        private static Light Lit(GameObject made, LightType type, float range)
        {
            Light lamp = made.AddComponent<Light>();
            HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
            lamp.type = type;
            lamp.lightUnit = LightUnit.Lumen;
            lamp.range = range;
            lamp.useColorTemperature = true;
            lamp.shadows = LightShadows.None;
            lamp.shapeRadius = Globe * 0.5f;
            data.SetShadowResolutionOverride(true);
            data.SetShadowResolution(ShadowPixels);
            data.shadowNearPlane = Globe;
            data.shadowFadeDistance = ShadowReach;
            data.shadowUpdateMode = ShadowUpdateMode.OnDemand;
            data.onDemandShadowRenderOnPlacement = true;
            data.alwaysDrawDynamicShadows = true;

            // Drawn again as she turns a few lamps a frame (TurnShadows), not by HDRP all at once.
            data.updateUponLightMovement = false;
            data.fadeDistance = Reach;
            data.affectsVolumetric = false;
            data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;

            // Off till Show and Shade switch it on near the eye: made on, every lamp of hers was
            // held by HDRP as she was shown, and switched off again the same frame (#312).
            LightSwitch.Turn(lamp, false);
            return lamp;
        }

        /// <summary>
        /// How high her deckhead stands over a lamp of a room: the top of the cell it hangs in,
        /// so the light its floor gives back reaches all that hangs under it — a tall room's
        /// deckhead, and what of the rooms over it stands down into it —; with no cells, BounceOver
        /// over the lamp.
        /// </summary>
        private static double Deckhead(CellMap? cells, ShipRoom room, Vec3 place)
        {
            int cell = cells != null ? cells.CellAt(place) : CellMap.None;
            if (cell == CellMap.None)
            {
                return place.Y + BounceOver;
            }

            return System.Math.Max(place.Y + BounceOver, cells!.Structure.Cells[cell].High.Y);
        }

        /// <summary>
        /// What a room's floor gives back of all its lamps send out, on the node of its first
        /// lamp, hung at a place under a deckhead so high: a box of light thrown up from its
        /// floor to that deckhead (Bounce), and four thrown across it, one onto each of its walls
        /// (Walls), each as wide and high as the room and reaching past its far wall.
        /// </summary>
        private void GivesBack(int lamp, ShipRoom room, Vec3 place, double deckhead)
        {
            Transform made = _lamps[lamp].transform;
            Vec2 middle = room.Area.GetCenter();
            Vec2 size = room.Area.Size;
            double high = deckhead - room.FloorHeight;

            GameObject back = new GameObject("Bounce");
            back.transform.SetParent(made, false);
            back.transform.localPosition = Axes.Point(new Vec3(middle.X - place.X, room.FloorHeight + BounceFloor - place.Y, middle.Y - place.Z));
            back.transform.localRotation = Quaternion.LookRotation(Vector3.up, Axes.Point(new Vec3(1.0, 0.0, 0.0)));
            _bounces[lamp] = Boxed(back, new Vector2((float)size.Y, (float)size.X), (float)(high - BounceFloor + BouncePast));

            // Across: from past one end of the room to past the other, along her and across her,
            // each way, lighting the wall it is thrown at; its box as wide as the room the other
            // way, and from its floor to its deckhead.
            Light[] walls = new Light[4];
            double mid = room.FloorHeight + (high * 0.5) - place.Y;
            for (int way = 0; way < 4; way++)
            {
                bool along = way < 2;
                double sign = way % 2 == 0 ? 1.0 : -1.0;
                double length = along ? size.X : size.Y;
                Vec3 from = along
                    ? new Vec3(middle.X - (sign * ((length * 0.5) + BouncePast)) - place.X, mid, middle.Y - place.Z)
                    : new Vec3(middle.X - place.X, mid, middle.Y - (sign * ((length * 0.5) + BouncePast)) - place.Z);
                Vec3 toward = along ? new Vec3(sign, 0.0, 0.0) : new Vec3(0.0, 0.0, sign);
                GameObject across = new GameObject("Wall");
                across.transform.SetParent(made, false);
                across.transform.localPosition = Axes.Point(from);
                across.transform.localRotation = Quaternion.LookRotation(Axes.Point(toward), Vector3.up);
                double wide = along ? size.Y : size.X;
                walls[way] = Boxed(across, new Vector2((float)wide, (float)high), (float)(length + (2.0 * BouncePast)));
            }

            _walls[lamp] = walls;
        }

        /// <summary>
        /// A box of light on a node, facing along it, so wide and high across it and reaching so
        /// far: diffuse, casting no shadow, lighting only what is inside her, off till shown.
        /// </summary>
        private static Light Boxed(GameObject made, Vector2 size, float range)
        {
            Light light = made.AddComponent<Light>();
            HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
            light.type = LightType.Box;
            light.lightUnit = LightUnit.Lux;
            light.areaSize = size;
            light.range = range;
            light.useColorTemperature = false;
            light.color = Mathf.CorrelatedColorTemperatureToRGB(Kelvin);
            light.shadows = LightShadows.None;
            data.affectSpecular = false;
            data.fadeDistance = Reach;
            data.affectsVolumetric = false;
            data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;
            LightSwitch.Turn(light, false);
            return light;
        }

        /// <summary>How far a point is from a room's box, its floor to its deckhead: none inside it.</summary>
        public static double Away((Rect2 Area, double Floor, double Top) room, Vec3 point)
        {
            Vec2 low = room.Area.Position;
            Vec2 high = room.Area.Position + room.Area.Size;
            double x = System.Math.Max(0.0, System.Math.Max(low.X - point.X, point.X - high.X));
            double y = System.Math.Max(0.0, System.Math.Max(room.Floor - point.Y, point.Y - room.Top));
            double z = System.Math.Max(0.0, System.Math.Max(low.Y - point.Z, point.Z - high.Y));
            return System.Math.Sqrt((x * x) + (y * y) + (z * z));
        }

        /// <summary>
        /// How far a room is from the eye as the eye sees her (#273): Away, the height between
        /// them counted Storey times over. Her decks lie between the eye and a room over or under
        /// its own, which it sees only down a stair or a hatch; counted as near as one along its
        /// deck, a Titanic's lit rooms within Reach on every deck came to some fifteen hundred
        /// lights, and the screen's tiles, each listing at most 64, dropped them in squares.
        /// </summary>
        public static double Seen((Rect2 Area, double Floor, double Top) room, Vec3 point)
        {
            Vec2 low = room.Area.Position;
            Vec2 high = room.Area.Position + room.Area.Size;
            double x = System.Math.Max(0.0, System.Math.Max(low.X - point.X, point.X - high.X));
            double y = Storey * System.Math.Max(0.0, System.Math.Max(room.Floor - point.Y, point.Y - room.Top));
            double z = System.Math.Max(0.0, System.Math.Max(low.Y - point.Z, point.Z - high.Y));
            return System.Math.Sqrt((x * x) + (y * y) + (z * z));
        }

        /// <summary>How far a lamp in a room is from the eye as the eye sees her: along her deck to the lamp, and Storey times the height between the eye and its room.</summary>
        public static double Seen((Rect2 Area, double Floor, double Top) room, Vec3 lamp, Vec3 point)
        {
            double x = lamp.X - point.X;
            double z = lamp.Z - point.Z;
            double y = Storey * System.Math.Max(0.0, System.Math.Max(room.Floor - point.Y, point.Y - room.Top));
            return System.Math.Sqrt((x * x) + (y * y) + (z * z));
        }

        /// <summary>How far before the eye, in metres along the way it looks (ahead, a unit vector; zero for every way), a point lies: below zero, behind it.</summary>
        public static double Ahead(Vec3 point, Vec3 eye, Vec3 ahead) => (point - eye).Dot(ahead);

        /// <summary>How far before the eye the furthest of a room's floor corners lies: a room is behind the eye only if all of it is.</summary>
        public static double Ahead((Rect2 Area, double Floor, double Top) room, Vec3 eye, Vec3 ahead)
        {
            Vec2 low = room.Area.Position;
            Vec2 high = room.Area.Position + room.Area.Size;
            double a = Ahead(new Vec3(low.X, room.Floor, low.Y), eye, ahead);
            double b = Ahead(new Vec3(low.X, room.Floor, high.Y), eye, ahead);
            double c = Ahead(new Vec3(high.X, room.Floor, low.Y), eye, ahead);
            double d = Ahead(new Vec3(high.X, room.Floor, high.Y), eye, ahead);
            return System.Math.Max(System.Math.Max(a, b), System.Math.Max(c, d));
        }

        /// <summary>How bright, in lux, a room's floor throws back up what so many lumens of its lamp bring down onto so many square metres of it.</summary>
        public static float BounceLux(float lumens, float floor)
        {
            return Bounce * lumens / Mathf.Max(1f, floor);
        }

        /// <summary>How many globes hang to swing.</summary>
        public int Hanging => _hanging.Count;

        /// <summary>How far the globes are drawn turned off her deckhead's square now, in degrees.</summary>
        public float Tilt => Quaternion.Angle(Quaternion.identity, _turn);

        /// <summary>
        /// Swings her globes by so many seconds as the ship node they hang from now stands, and
        /// turns those within Reach of the eye (a point in this ship space) to where the swing
        /// has them — one further off is turned once it comes within reach.
        /// </summary>
        public void Swing(Transform ship, float seconds, Vec3 eye)
        {
            if (_hanging.Count == 0)
            {
                return;
            }

            if (_swing.Step(ship.InverseTransformDirection(Vector3.down), seconds))
            {
                Quaternion turn = _swing.Turn();
                if (Quaternion.Angle(turn, _turn) > 0.01f || _swing.Resting)
                {
                    _turn = turn;
                    _turns++;
                }
            }

            Turn(eye);
        }

        /// <summary>Hangs her globes still and plumb again: a replay sought.</summary>
        public void Settle()
        {
            _swing.Reset();
        }

        /// <summary>Holds her globes turned so off her deckhead's square, those within Reach of the eye, the swing let go: for a picture (MatchView.StagedSwing).</summary>
        public void Hold(Quaternion turn, Vec3 eye)
        {
            _swing.Reset();
            if (Quaternion.Angle(turn, _turn) > 0.01f)
            {
                _turn = turn;
                _turns++;
            }

            Turn(eye);
        }

        /// <summary>Turns the globes within Reach of the eye to the turn last worked out, each once.</summary>
        private void Turn(Vec3 eye)
        {
            for (int index = 0; index < _hanging.Count; index++)
            {
                if (_hungAt[index] != _turns && (_hangingAt[index] - eye).Length() < Reach)
                {
                    _hanging[index].localRotation = _turn;
                    _hungAt[index] = _turns;
                }
            }
        }

        /// <summary>
        /// Shadows the lit lamps nearest the eye, a point in this ship space, and no others:
        /// every frame, as the eye goes, so a lamp near enough to be seen never lights
        /// through a wall for want of its shadow.
        /// </summary>
        public void Shade(Vec3 eye) => Shade(eye, default);

        /// <summary>
        /// Shade, with the way the eye looks (this ship space, any length; zero for every way):
        /// a lamp or room behind the eye lights nothing on the screen, so it counts Behind times
        /// as far in the ranking of the lit, and the lights before the eye down a long room are
        /// not left dark for those at its back (#273).
        /// </summary>
        public void Shade(Vec3 eye, Vec3 facing)
        {
            Vec3 ahead = facing.Length() > 0.0 ? facing / facing.Length() : default;

            // Shaded the first time, every lamp is switched as it now stands: until now every room
            // counted as near the eye, and none had its boxes of light made (Switch).
            bool first = _wallsNear.Count < _lamps.Count;
            _near.Clear();
            _lampsBy.Clear();
            _roomsBy.Clear();
            for (int index = 0; index < _lamps.Count; index++)
            {
                while (_inReach.Count <= index)
                {
                    _inReach.Add(true);
                }

                while (_wallsNear.Count <= index)
                {
                    _roomNear.Add(true);
                    _wallsNear.Add(true);
                }

                bool on = index < _set.Count && _set[index] > (int)ShipPower.Power.Dark;
                double lamp = Seen(_rooms[index], _places[index], eye);
                if (lamp < Reach)
                {
                    _lampsBy.Add((lamp * (Ahead(_places[index], eye, ahead) < -Leeway ? Behind : 1.0), index));
                    if (on && lamp < ShadowReach)
                    {
                        _near.Add((lamp, index));
                    }
                }

                // What a room gives back is lit by how near its room is, not its first lamp.
                if (_givesBack[index] != null)
                {
                    double room = Seen(_rooms[index], eye);
                    if (room < Reach)
                    {
                        _roomsBy.Add((room * (Ahead(_rooms[index], eye, ahead) < -Leeway ? Behind : 1.0), index));
                    }
                }
            }

            // The nearest, as the eye sees her: of her lamps the MostLamps, of her rooms the
            // MostRooms give back their light and the MostWalled their walls theirs.
            _lampsBy.Sort((a, b) => a.Far.CompareTo(b.Far));
            _roomsBy.Sort((a, b) => a.Far.CompareTo(b.Far));
            System.Array.Clear(_rank, 0, _rank.Length);
            for (int at = 0; at < _lampsBy.Count && at < MostLamps; at++)
            {
                _rank[_lampsBy[at].Lamp] |= 1;
            }

            for (int at = 0; at < _roomsBy.Count && at < MostRooms; at++)
            {
                _rank[_roomsBy[at].Lamp] |= at < MostWalled && _roomsBy[at].Far < WallReach ? 6 : 2;
            }

            for (int index = 0; index < _lamps.Count; index++)
            {
                bool reached = (_rank[index] & 1) != 0;
                bool roomNear = (_rank[index] & 2) != 0;
                bool near = (_rank[index] & 4) != 0;
                if (first || _inReach[index] != reached || _roomNear[index] != roomNear || _wallsNear[index] != near)
                {
                    _inReach[index] = reached;
                    _roomNear[index] = roomNear;
                    _wallsNear[index] = near;
                    Switch(index);
                }
            }

            _near.Sort((a, b) => a.Far != b.Far ? a.Far.CompareTo(b.Far) : a.Lamp.CompareTo(b.Lamp));
            _shadowed.Clear();
            // A jump, or the first shading since she was shown lit (MatchView shades her once before).
            bool jumped = _shadedFrom == Vec3.Inf || _shadedFrom.DistanceTo(eye) > JumpMetres || !_shadedLit;
            _shadedFrom = eye;
            _shadedLit = _set.Count > 0;
            int placing = 0;
            for (int at = 0; at < _near.Count && at < ShadowedNow; at++)
            {
                int lamp = _near[at].Lamp;
                if (!jumped && _lamps[lamp].shadows == LightShadows.None)
                {
                    // Newly shadowed: PlacedAFrame a frame, the nearest first.
                    if (placing >= PlacedAFrame)
                    {
                        continue;
                    }

                    placing++;
                }

                _shadowed.Add(lamp);
            }

            while (_drawnAt.Count < _lamps.Count)
            {
                _drawnAt.Add(Quaternion.identity);
            }

            for (int index = 0; index < _lamps.Count; index++)
            {
                bool wanted = _shadowed.Contains(index);
                if (wanted && _lamps[index].shadows == LightShadows.None)
                {
                    // Drawn as it is placed: true for how it stands now.
                    _drawnAt[index] = _lamps[index].transform.rotation;
                }

                Shadow(_lamps[index], wanted);

                // An electrolier's downlight is shadowed with its globe: one face of the atlas more.
                Light? down = _downs[index];
                if (down != null)
                {
                    Shadow(down, wanted);
                }
            }

            TurnShadows();
        }

        /// <summary>
        /// Draws again the kept shadows of the shadowed lamps turned past ShadowTurn since theirs
        /// were drawn, the furthest turned first, TurnedAFrame of them a frame; the rest wait their
        /// turn, a frame or two behind.
        /// </summary>
        private void TurnShadows()
        {
            if (!RedrawTurned)
            {
                return;
            }

            _turned.Clear();
            foreach (int index in _shadowed)
            {
                float turned = Quaternion.Angle(_drawnAt[index], _lamps[index].transform.rotation);
                if (turned >= ShadowTurn)
                {
                    _turned.Add((turned, index));
                }
            }

            _turned.Sort((a, b) => a.Turned != b.Turned ? b.Turned.CompareTo(a.Turned) : a.Lamp.CompareTo(b.Lamp));
            for (int at = 0; at < _turned.Count && at < TurnedAFrame; at++)
            {
                int index = _turned[at].Lamp;
                Recache(_lamps[index]);
                Recache(_downs[index]);
                _drawnAt[index] = _lamps[index].transform.rotation;
                TurnedRedraws++;
            }
        }

        /// <summary>
        /// Has a lamp cast its shadow or not, and its kept shadow placed in HDRP's cached atlas
        /// or taken out of it to match: HDRP does neither as a light's shadows are turned on or
        /// off, only as it is enabled or its update mode changes. A lamp turned on was placed
        /// only once something else asked for its shadow to be drawn again (Recache, as a prop
        /// came to rest or a far group was shown), and until then cast none and lit through her
        /// walls; one turned off kept its place, so the atlas filled with lamps gone by and a
        /// near one found no room. Which lamps of a room were placed when a picture was taken
        /// came down to the frame times of the run: the first-class dining saloon's far wall
        /// was lit by a lamp's spot in one run and in its shadow in the next.
        /// </summary>
        public static void Shadow(Light lamp, bool cast)
        {
            LightShadows wanted = cast ? LightShadows.Soft : LightShadows.None;
            if (lamp.shadows == wanted)
            {
                return;
            }

            lamp.shadows = wanted;
            HDAdditionalLightData data = lamp.GetComponent<HDAdditionalLightData>();
            if (cast)
            {
                // Placed and drawn, or drawn again where it still has its place.
                LightSwitch.Hold(lamp);
                data.RequestShadowMapRendering();
            }
            else
            {
                // Evicted while HDRP holds it, then let go if it is off (LightSwitch). Never
                // evicted once let go: going off took it out of the atlas, and HDRP evicts an
                // evicted point light's six faces from slot -1, others' places among them.
                if (data.isActiveAndEnabled)
                {
                    HDCachedShadowManager.instance.ForceEvictLight(data);
                }

                LightSwitch.Hold(lamp);
            }
        }

        /// <summary>
        /// The lamps within ShadowReach of the eye, nearest first, a line each: how far, whether
        /// it casts its shadow, whether HDRP has placed and drawn its kept shadow, and where its
        /// light stands in her (CaptureRun's captures.txt: why a room is lit one way or another).
        /// </summary>
        public void Tell(System.Text.StringBuilder into, Vec3 eye)
        {
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
            List<(double Far, int Lamp)> near = new List<(double Far, int Lamp)>();
            for (int index = 0; index < _lamps.Count; index++)
            {
                double far = (_places[index] - eye).Length();
                if (far < ShadowReach)
                {
                    near.Add((far, index));
                }
            }

            near.Sort((a, b) => a.Far != b.Far ? a.Far.CompareTo(b.Far) : a.Lamp.CompareTo(b.Lamp));
            into.Append("    swing tilt ").Append(Tilt.ToString("F3", plain)).Append("°, lamps within ").Append(ShadowReach.ToString(plain)).Append(" m: ").Append(near.Count.ToString(plain)).Append((char)10);
            foreach ((double far, int index) in near)
            {
                Light lamp = _lamps[index];
                HDAdditionalLightData data = lamp.GetComponent<HDAdditionalLightData>();
                Vector3 at = lamp.transform.position;
                into.Append("      lamp ").Append(index.ToString(plain)).Append(' ').Append(lamp.gameObject.name)
                    .Append(" · ").Append(far.ToString("F2", plain)).Append(" m · ").Append(lamp.enabled ? "on" : "off")
                    .Append(" · shadows ").Append(lamp.shadows.ToString())
                    .Append(" · placed ").Append(HDCachedShadowManager.instance.LightHasBeenPlacedInAtlas(data) ? "yes" : "no")
                    .Append(" · drawn ").Append(HDCachedShadowManager.instance.LightHasBeenPlaceAndRenderedAtLeastOnce(data) ? "yes" : "no")
                    .Append(" · at ").Append(at.x.ToString("F3", plain)).Append(' ').Append(at.y.ToString("F3", plain)).Append(' ').Append(at.z.ToString("F3", plain));
                Light? down = _downs[index];
                if (down != null)
                {
                    HDAdditionalLightData downData = down.GetComponent<HDAdditionalLightData>();
                    into.Append(" · down ").Append(down.shadows.ToString())
                        .Append(HDCachedShadowManager.instance.LightHasBeenPlacedInAtlas(downData) ? " placed" : " unplaced");
                }

                into.Append((char)10);
            }
        }

        /// <summary>What of her lamps glows: each lamp's globe or bulb (FarCull leaves it drawn).</summary>
        public HashSet<Renderer> Glowing()
        {
            HashSet<Renderer> glowing = new HashSet<Renderer>();
            foreach (Renderer? globe in _globes)
            {
                if (globe != null)
                {
                    glowing.Add(globe);
                }
            }

            return glowing;
        }

        /// <summary>
        /// Each lamp casting a shadow now has its kept shadow drawn again: what was kept in it
        /// has moved or gone (MatchView's railings inside her, a capture's shot).
        /// </summary>
        public void Recache()
        {
            for (int index = 0; index < _lamps.Count; index++)
            {
                Recache(_lamps[index]);
                Recache(_downs[index]);
            }
        }

        /// <summary>
        /// Each lamp casting a shadow now whose light reaches into one of so many boxes of the
        /// world has its kept shadow drawn again: what it kept there has started moving, come to
        /// rest or been drawn anew (MatchView: a run of her props, a group FarCull draws again).
        /// Every other keeps its shadow as it is. Drawing every lamp's again for each group drawn
        /// anew — one or another of her thousands crossing FarCull.Metres of an eye that moves,
        /// nearly every frame — drew every face of every lamp casting its shadow every frame,
        /// most of a frame's triangles, for groups out of reach of all of them (#312).
        /// </summary>
        /// <returns>How many lamps' kept shadows were asked drawn again.</returns>
        public int Recache(IReadOnlyList<Bounds> near)
        {
            int asked = 0;
            if (near.Count == 0)
            {
                return asked;
            }

            foreach (int index in _shadowed)
            {
                asked += Reaches(_lamps[index], near) ? Recache(_lamps[index]) : 0;
                Light? down = _downs[index];
                asked += down != null && Reaches(down, near) ? Recache(down) : 0;
            }

            return asked;
        }

        /// <summary>Whether a light reaches into any of so many boxes of the world: one is within its range of it.</summary>
        public static bool Reaches(Light light, IReadOnlyList<Bounds> near)
        {
            Vector3 at = light.transform.position;
            float range = light.range * light.range;
            for (int index = 0; index < near.Count; index++)
            {
                if (near[index].SqrDistance(at) <= range)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// How many lamps' kept shadows have been asked drawn again since the game began: `make
        /// bench` says how many while it timed, a frame whose shadowed lamps all draw theirs
        /// again drawing most of her triangles.
        /// </summary>
        public static int Redraws { get; private set; }

        private static int Recache(Light? lamp)
        {
            if (lamp != null && lamp.shadows != LightShadows.None && lamp.TryGetComponent(out HDAdditionalLightData data))
            {
                Redraws++;
                data.RequestShadowMapRendering();
                return 1;
            }

            return 0;
        }

        /// <summary>
        /// How many times a second a failing lamp may change its mind, and for how many seconds
        /// after its power drops it flickers between the two (the Godot game's ShipLamp).
        /// </summary>
        public const double FlickerRate = 9.0;
        public const double Failing = 0.8;

        // Per lamp: the power it was last shown on, the power before a drop, and the moment of the drop.
        private readonly List<ShipPower.Power> _shown = new List<ShipPower.Power>();

        /// <summary>What each lamp and globe was last set to show; -1 for never. A lamp is written only when it changes: a large ship has thousands.</summary>
        private readonly List<int> _set = new List<int>();

        /// <summary>How many lamps the last Show wrote to.</summary>
        public int Written { get; private set; }
        private readonly List<ShipPower.Power> _was = new List<ShipPower.Power>();
        private readonly List<double> _dropped = new List<double>();

        /// <summary>
        /// The power a lamp burns on, now on one, so many seconds after it dropped from another,
        /// at a moment of the match: for Failing seconds it flickers between the two, holding the
        /// old less of the time as they pass — FlickerRate times a second it may change its mind,
        /// the same at the same moment every time —; a lamp coming up comes up at once.
        /// </summary>
        public static ShipPower.Power Glow(ShipPower.Power now, ShipPower.Power was, double since, double clock)
        {
            if (since < 0.0 || since >= Failing || Brightness(was) <= Brightness(now))
            {
                return now;
            }

            double moment = System.Math.Floor(clock * FlickerRate);
            double roll = System.Math.Sin((moment * 12.9898) + 78.233) * 43758.5453;
            roll -= System.Math.Floor(roll);
            return roll > since / Failing ? was : now;
        }

        /// <summary>Per lamp, whether it was within Reach of the eye when last shaded (Shade); true till then.</summary>
        private readonly List<bool> _inReach = new List<bool>();

        /// <summary>
        /// Turns a lamp and its downlight on or off as it is now shown (Show) and reached
        /// (Shade): on where its room has power and it is within Reach of the eye, its
        /// electrolier's shaded bulbs on her generator alone.
        /// </summary>
        private void Switch(int index)
        {
            int shown = index < _set.Count ? _set[index] : -1;
            bool reached = index >= _inReach.Count || _inReach[index];
            bool on = shown > (int)ShipPower.Power.Dark && reached;
            if (_lamps[index].enabled != on)
            {
                LightSwitch.Turn(_lamps[index], on);
            }

            Light? down = _downs[index];
            bool downOn = on && shown == (int)ShipPower.Power.Main;
            if (down != null && down.enabled != downOn)
            {
                LightSwitch.Turn(down, downOn);
            }

            bool lit = shown > (int)ShipPower.Power.Dark || (index < _dayLux.Count && _dayLux[index] > 0f);
            bool given = lit && (index >= _roomNear.Count || _roomNear[index]);

            // Its room's boxes of light made as it first comes near the eye, once Shade has found
            // which rooms are; until then every room counts as near, and none is made.
            if (given && _bounces[index] == null && _givesBack[index] != null && index < _roomNear.Count)
            {
                Make(index);
            }

            Light? back = _bounces[index];
            if (back != null && back.enabled != given)
            {
                LightSwitch.Turn(back, given);
            }

            Light[]? walls = _walls[index];
            bool wallsOn = lit && (index >= _wallsNear.Count || _wallsNear[index]);
            if (walls != null && walls[0].enabled != wallsOn)
            {
                foreach (Light wall in walls)
                {
                    LightSwitch.Turn(wall, wallsOn);
                }
            }
        }

        /// <summary>Per lamp, the cell of hers it hangs in, found once (ShipPose.CellAt); -2 for not yet.</summary>
        private readonly List<int> _cellOf = new List<int>();

        /// <summary>The power a lamp burns on as a pose has it: ShipPose.LitAt, its cell looked up once rather than every tick.</summary>
        private ShipPower.Power LitAt(ShipPose pose, int index)
        {
            while (_cellOf.Count < _lamps.Count)
            {
                _cellOf.Add(-2);
            }

            if (pose.Levels.Length == 0 || pose.Lit.Length == 0)
            {
                return (ShipPower.Power)pose.LitAt(_places[index]);
            }

            if (_cellOf[index] == -2)
            {
                _cellOf[index] = pose.CellAt(_places[index]);
            }

            int cell = _cellOf[index];
            return cell == CellMap.None ? ShipPower.Power.Main : (ShipPower.Power)pose.Lit[cell];
        }

        private static int Brightness(ShipPower.Power power)
        {
            return power == ShipPower.Power.Dark ? 0 : power == ShipPower.Power.Emergency ? 1 : 2;
        }

        /// <summary>Lights each lamp as the pose has its room, at a moment of the match, in seconds: a lamp whose power has just dropped flickers a moment (Glow).</summary>
        public void Show(ShipPose pose, double seconds = double.NaN)
        {
            while (_shown.Count < _lamps.Count)
            {
                _shown.Add(ShipPower.Power.Dark);
                _was.Add(ShipPower.Power.Dark);
                _dropped.Add(double.NegativeInfinity);
                _set.Add(-1);
            }

            Written = 0;

            for (int index = 0; index < _lamps.Count; index++)
            {
                ShipPower.Power lit = LitAt(pose, index);
                if (lit != _shown[index])
                {
                    if (Brightness(lit) < Brightness(_shown[index]) && !double.IsNaN(seconds))
                    {
                        _was[index] = _shown[index];
                        _dropped[index] = seconds;
                    }

                    _shown[index] = lit;
                }

                lit = double.IsNaN(seconds) ? lit : Glow(lit, _was[index], seconds - _dropped[index], seconds + (index * 0.37));
                if (_set[index] == (int)lit)
                {
                    continue;
                }

                _set[index] = (int)lit;
                Written++;
                Light lamp = _lamps[index];
                float lumens = lit == ShipPower.Power.Emergency ? EmergencyLumens : Lumens;
                Switch(index);

                lamp.intensity = lit == ShipPower.Power.Emergency ? lumens : lumens * Upward(_bulbs[index]);

                // An electrolier's shaded bulbs burn on her generator alone.
                Light? down = _downs[index];
                if (down != null)
                {
                    down.intensity = Lumens * (_bulbs[index] - Upward(_bulbs[index]));
                    down.colorTemperature = Kelvin;
                }
                lamp.colorTemperature = Kelvin;
                lamp.color = lit == ShipPower.Power.Emergency ? Emergency : Color.white;

                // What its room gives back of all its lamps send out, in their colour: up from its
                // floor, and across onto its walls.
                if (_givesBack[index] != null)
                {
                    _lampLux[index] = lit == ShipPower.Power.Dark ? 0f
                        : BounceLux(lit == ShipPower.Power.Emergency ? lumens * _roomLamps[index] : Lumens * _roomBulbs[index], _floors[index]);
                    _lampColour[index] = Mathf.CorrelatedColorTemperatureToRGB(Kelvin) * lamp.color;
                    Give(index);
                }

                // A globe that sends so many lumens every way is this bright to look at: its
                // candelas over the disc it shows, in nits — an electrolier's each as bright as one.
                float nits = lit == ShipPower.Power.Dark
                    ? 0f
                    : lumens / (4f * Mathf.PI) / (Mathf.PI * _widths[index] * _widths[index] * 0.25f);
                Color colour = lit == ShipPower.Power.Emergency ? Emergency : Mathf.CorrelatedColorTemperatureToRGB(Kelvin);
                _glow.SetColor(EmissiveColor, colour * nits);
                _globes[index]?.SetPropertyBlock(_glow);
            }
        }
    }
}
