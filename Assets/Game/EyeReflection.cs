using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a smooth face in the eye's room mirrors (#224): one reflection probe of a piece of
    /// hers, laid over the room the eye stands in and box-projected to it, rendered once as the
    /// eye comes into the room and again every Again seconds while it stays, as her lamps there
    /// go. Inside her the sky is held off what a face mirrors (SceneAuthoring.IndoorReflection),
    /// and screen-space reflection sees only what is on the screen: without a probe a mirror, a
    /// pane's glass or a varnished leaf shows black where its reflection leaves the screen. The
    /// probe lights only faces on MatchView.Inside, scaled up by the same share the sky is held
    /// down by, so the room mirrors itself at its own brightness. Out of every room it is off.
    /// A render is HDRP's time-sliced one, a face of its cube a frame and its mirror changed on
    /// the seventh: all six faces drawn in one frame — six views of the whole of her, with
    /// their own shadows — held the frame the eye came into a room for half a second (#312).
    /// Presentation only (D5).
    /// </summary>
    public sealed class EyeReflection
    {
        /// <summary>
        /// How much of the sky a smooth face inside her mirrors: next to nothing, as a room sees no
        /// sky (SceneAuthoring sets the indoor volume's reflection to it; this probe undoes it).
        /// </summary>
        public const float Sky = 0.0003f;

        /// <summary>Seconds between renders while the eye stays in one room, for her lamps there going out or dimming.</summary>
        public const float Again = 4f;

        /// <summary>How high over the room's floor the probe sees from: an eye's.</summary>
        public const float EyeHeight = 1.6f;

        /// <summary>How far in from its walls the probe's reflection fades out, in metres.</summary>
        public const float Blend = 0.25f;

        /// <summary>
        /// How far past the room's walls, deckhead and floor the probe's box reaches, so its
        /// fade (Blend) lies outside them. Laid on them, a mirror on a wall stood in the fade, at
        /// next to none of the probe's weight, and showed the room black, while a chair in its
        /// middle took the whole of it (#224).
        /// </summary>
        public const float Over = Blend + 0.05f;

        /// <summary>How tall a room is taken to be where no cell of hers says.</summary>
        public const float Headroom = 2.6f;

        /// <summary>How far under a room's floor a point may stand and still be in it (RoomIndex.RoomAround), in metres.</summary>
        private const double Step = 0.3;

        private readonly ShipLayout _layout;
        private readonly RoomIndex _rooms;
        private readonly CellMap? _cells;
        private readonly GameObject _node;
        private readonly ReflectionProbe _unity;
        private readonly HDAdditionalReflectionData _probe;
        private int _room = -1;
        private Bounds _box;
        private float _rendered = float.NegativeInfinity;

        /// <summary>
        /// A probe for the rooms of a layout of hers, under the node of the piece it dresses. It
        /// is woken once as it is made, as her load goes on, and put to sleep at once: HDRP's
        /// waking of a probe, four milliseconds, was the frame the eye first came into a room's
        /// (#312). Asleep before anything is drawn, and asked for no render, it lit nothing.
        /// </summary>
        public EyeReflection(ShipLayout layout, CellMap? cells, Transform ship)
        {
            _layout = layout;
            _rooms = new RoomIndex(layout);
            _cells = cells;
            _node = new GameObject("the eye's room mirrored");
            _unity = _node.AddComponent<ReflectionProbe>();
            _probe = _node.AddComponent<HDAdditionalReflectionData>();
            Configure(_unity, _probe);
            _node.SetActive(false);
            _node.transform.SetParent(ship, false);
        }

        /// <summary>
        /// Sets a probe as hers are wanted. Done again each time one is woken: HDRP takes a
        /// probe's settings over from Unity's ReflectionProbe as it first wakes, and with them a
        /// multiplier of one, which left her mirrors black under IndoorReflection.
        /// </summary>
        private static void Configure(ReflectionProbe unity, HDAdditionalReflectionData probe)
        {
            unity.mode = ReflectionProbeMode.Realtime;
            unity.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            unity.intensity = Multiplier;
            probe.mode = ProbeSettings.Mode.Realtime;
            probe.realtimeMode = ProbeSettings.RealtimeMode.OnDemand;
            probe.timeSlicing = true;
            probe.lightLayers = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;
            probe.multiplier = Multiplier;
            probe.settingsRaw.proxySettings.useInfluenceVolumeAsProxyVolume = true;
            probe.influenceVolume.shape = InfluenceShape.Box;
            probe.influenceVolume.boxBlendDistancePositive = Vector3.one * Blend;
            probe.influenceVolume.boxBlendDistanceNegative = Vector3.one * Blend;
        }

        /// <summary>How far ahead of the eyes a warmed probe is laid (Warm): inside their view, so HDRP renders it.</summary>
        public const float WarmAhead = 2f;

        /// <summary>Whether a probe has been warmed in this run of the game (Warm): what it made, HDRP keeps.</summary>
        private static bool _warmed;

        /// <summary>
        /// A throwaway probe set as hers are, rendered whole in one frame while she is still
        /// hidden. HDRP's first render of a realtime probe makes what every later one reuses —
        /// the cameras its faces are drawn from, which HDRP keeps between renders, and the
        /// program of the final pass for a probe's target, a 23 ms wait of its own — and the
        /// frame the eye first came into one of her rooms paid for all of it (#312). Laid ahead
        /// of the eyes, where they see it to be rendered, it lights only faces of her rooms
        /// (MatchView.Inside), none of them shown yet; the caller lets it go once it has rendered
        /// (Warmed). Null where one has been warmed already.
        /// </summary>
        public static HDAdditionalReflectionData? Warm(Transform eyes)
        {
            if (_warmed)
            {
                return null;
            }

            _warmed = true;
            GameObject made = new GameObject("a probe warmed");
            made.transform.SetPositionAndRotation(eyes.position + (eyes.forward * WarmAhead), Quaternion.identity);
            ReflectionProbe unity = made.AddComponent<ReflectionProbe>();
            HDAdditionalReflectionData probe = made.AddComponent<HDAdditionalReflectionData>();
            Configure(unity, probe);
            probe.timeSlicing = false;
            probe.influenceVolume.boxSize = Vector3.one;
            probe.RequestRenderNextUpdate();
            return probe;
        }

        /// <summary>Whether a warmed probe has been rendered: its texture is made as its render begins, and the whole of its cube is drawn in that frame (Warm).</summary>
        public static bool Warmed(HDAdditionalReflectionData probe) => probe.realtimeTexture != null;

        /// <summary>
        /// The share of the room as the probe saw it that a face reflects. One probe stands for
        /// the whole room seen from its middle: its windows full of the day, and its lamps' light
        /// as the middle has it, where what stands along its walls is lit less. Seen whole, every
        /// varnished chair and sofa was a pale sheen of window over its wood.
        /// </summary>
        public const float Seen = 0.5f;

        /// <summary>How much brighter than as rendered the probe lights a face inside her: what the sky's share there took off, by Seen.</summary>
        public static float Multiplier => Seen / Sky;

        /// <summary>
        /// How many renders every probe has been asked for: a bench says which of its frames
        /// had one begun (BenchRun).
        /// </summary>
        public static int Renders { get; private set; }

        /// <summary>The room the probe lies over, or -1 when the eye is in none.</summary>
        public int Room => _room;

        /// <summary>
        /// A room's box in this ship space, in Unity's axes: its area across, its floor to the
        /// deckhead of the cell over its middle, and at least Headroom over its floor.
        /// </summary>
        public static Bounds Box(ShipRoom room, CellMap? cells)
        {
            Vec2 middle = room.Area.GetCenter();
            double floor = room.FloorHeight;
            double top = floor + Headroom;
            Vec3 inside = new Vec3(middle.X, floor + 1.0, middle.Y);
            int cell = cells != null ? cells.CellAt(inside) : CellMap.None;
            if (cell != CellMap.None)
            {
                top = System.Math.Max(top, cells!.Structure.Cells[cell].High.Y);
            }

            Vector3 low = Axes.Point(new Vec3(room.Area.Position.X, floor, room.Area.Position.Y));
            Vector3 high = Axes.Point(new Vec3(room.Area.Position.X + room.Area.Size.X, top, room.Area.Position.Y + room.Area.Size.Y));
            Bounds box = new Bounds((low + high) * 0.5f, Vector3.zero);
            box.Encapsulate(low);
            box.Encapsulate(high);
            return box;
        }

        /// <summary>
        /// Lays the probe over the room the eye stands in, the eye a point in this ship space —
        /// over its floor and under its deckhead —, and renders it as it comes in and every Again
        /// seconds after; off out of every room.
        /// </summary>
        public void Show(Vec3 eye, float now)
        {
            int room = _rooms.RoomAround(eye, Step);
            if (room >= 0 && room != _room)
            {
                _box = Box(_layout.Rooms[room], _cells);
            }

            if (room < 0 || Axes.Point(eye).y > _box.max.y)
            {
                _room = -1;
                _node.SetActive(false);
                return;
            }

            if (room == _room && now - _rendered < Again)
            {
                return;
            }

            if (room != _room)
            {
                _room = room;
                Bounds box = _box;
                float seen = Mathf.Min(box.max.y - 0.1f, box.min.y + EyeHeight);
                _node.transform.localPosition = box.center;
                _node.transform.localRotation = Quaternion.identity;
                _node.SetActive(true);
                Configure(_unity, _probe);
                _probe.influenceVolume.boxSize = box.size + (Vector3.one * (2f * Over));
                _probe.settingsRaw.proxySettings.capturePositionProxySpace = new Vector3(0f, seen - box.center.y, 0f);
            }

            _rendered = now;
            Renders++;
            _probe.RequestRenderNextUpdate();
        }
    }
}
