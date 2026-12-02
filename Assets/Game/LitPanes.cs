using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her portholes and windows seen from the open air with a room of hers behind them: each
    /// pane glows warm as the cell behind it is lit (#195), so at dusk a liner reads by her lit
    /// ports. PortFittings sets each such pane down apart again, a hair proud of its dark glass,
    /// gathered by the cell behind it (Key); this shows a cell's while the pose has that cell lit
    /// (ShipPose.Lit) — dimmed on her emergency power — and its water and the sea under its
    /// lowest pane, and hides it otherwise. By day a room's lamps are lost in the daylight that
    /// fills it (#217): the lamps' glow comes up as the day goes (Glow), and by day the pane shows
    /// the room as the day lights it, dim behind the sky the glass mirrors (DayGlow) — as dark
    /// glass alone her deckhouse windows were black from her deck (#275). The pane draws the room
    /// in depth (LitPane.shadergraph) by the light of its walls, _Glow. Presentation only (D5):
    /// it reads the pose and the scene's sun.
    /// </summary>
    public sealed class LitPanes
    {
        /// <summary>What a lit pane's apart name begins with, the cell's number after it.</summary>
        public const string Prefix = "lit panes of cell ";

        /// <summary>How far out of its dark pane a lit one stands, so the two are never one face.</summary>
        public const float Proud = 0.002f;

        /// <summary>
        /// How bright a pane with a lit room behind it is, in nits, once the day has gone: the
        /// room's cream lining (about 0.7) under the 150 lux or so its lamps (ShipLamps.Lumens)
        /// throw on it, E·ρ/π, as the eye outside sees it through the glass.
        /// </summary>
        public const float Nits = 35f;

        /// <summary>
        /// What the eye outside sees of a lit room through its glass: her lamps' light off the
        /// cream and timber it is lined with, warm but not the filament's own orange.
        /// </summary>
        public static readonly Color Lining = new Color(0.95f, 0.88f, 0.76f);

        /// <summary>
        /// How bright the walls of a room are by day against the day through its panes
        /// (WindowDaylight.Nits): a room lit by its own windows has a hundredth or two of the open
        /// day on its walls, which the eye on her deck sees through the glass, dim under the sky
        /// the glass mirrors. At 0.08 a deckhouse's panes stood brighter than its shaded white
        /// walls, as paper lit from behind.
        /// </summary>
        public const float DayShare = 0.015f;

        /// <summary>A change of the glow, in nits, small enough not to light the panes again for.</summary>
        private const float Settled = 0.1f;

        /// <summary>The lit pane's property: the light of the walls of the room behind it, in nits (LitPane.hlsl).</summary>
        public const string GlowName = "_Glow";

        private static readonly int GlowId = Shader.PropertyToID(GlowName);

        private readonly List<int> _cells = new List<int>();
        private readonly List<GameObject> _groups = new List<GameObject>();
        private readonly List<Renderer[]> _renderers = new List<Renderer[]>();

        /// <summary>Per group, the lowest of its panes in ship space: under the cell's water, none of it glows.</summary>
        private readonly List<Vec3> _lowest = new List<Vec3>();
        private readonly List<int> _shown = new List<int>();
        private float _glow = -1f;
        private float _day = -1f;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        /// <summary>The apart name of the lit panes of a cell of hers.</summary>
        public static string Key(int cell)
        {
            return Prefix + cell.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Whether an apart name is a cell's lit panes, not a pane's broken look.</summary>
        public static bool Is(string name)
        {
            return name.StartsWith(Prefix, System.StringComparison.Ordinal);
        }

        /// <summary>What is set down apart that is no cell's lit panes: the broken looks BrokenGlass shows.</summary>
        public static Dictionary<string, GameObject> Others(IReadOnlyDictionary<string, GameObject> aparts)
        {
            Dictionary<string, GameObject> others = new Dictionary<string, GameObject>();
            foreach (KeyValuePair<string, GameObject> apart in aparts)
            {
                if (!Is(apart.Key))
                {
                    others[apart.Key] = apart.Value;
                }
            }

            return others;
        }

        /// <summary>Over the lit panes among what Fittings hung apart (Fittings.Aparts), each hidden till shown.</summary>
        public LitPanes(IReadOnlyDictionary<string, GameObject> aparts, Transform ship)
        {
            foreach (KeyValuePair<string, GameObject> apart in aparts)
            {
                if (!Is(apart.Key) || !int.TryParse(apart.Key.Substring(Prefix.Length), out int cell))
                {
                    continue;
                }

                Renderer[] renderers = apart.Value.GetComponentsInChildren<Renderer>(true);
                float low = float.PositiveInfinity;
                Vector3 at = Vector3.zero;
                foreach (MeshFilter drawn in apart.Value.GetComponentsInChildren<MeshFilter>(true))
                {
                    Bounds bounds = drawn.sharedMesh.bounds;
                    Vector3 min = ship.InverseTransformPoint(drawn.transform.TransformPoint(bounds.min));
                    if (min.y < low)
                    {
                        low = min.y;
                        at = ship.InverseTransformPoint(drawn.transform.TransformPoint(bounds.center));
                        at.y = low;
                    }
                }

                _cells.Add(cell);
                _groups.Add(apart.Value);
                _renderers.Add(renderers);
                _lowest.Add(Axes.ToSim(at));
                _shown.Add(-1);
            }
        }

        /// <summary>How many cells have lit panes, and how many are shown lit now.</summary>
        public int Count => _groups.Count;

        public int Shown
        {
            get
            {
                int shown = 0;
                foreach (int power in _shown)
                {
                    shown += power > (int)ShipPower.Power.Dark ? 1 : 0;
                }

                return shown;
            }
        }

        /// <summary>
        /// How bright a lit room's panes glow, in nits, with the day through a pane so bright
        /// (WindowDaylight.Nits): Nits once the sun is down, none in the afternoon's full day,
        /// where the room's lamps are lost in the daylight that fills it and in the sky the glass
        /// mirrors.
        /// </summary>
        public static float Glow(float dayNits)
        {
            float day = Mathf.Clamp01(dayNits / (WindowDaylight.DayNits * WindowDaylight.Through));
            return Nits * (1f - day);
        }

        /// <summary>How bright the walls of a room behind a pane are by the day alone, in nits, with the day through a pane so bright (WindowDaylight.Nits): DayShare of it.</summary>
        public static float DayGlow(float dayNits)
        {
            return DayShare * Mathf.Max(0f, dayNits);
        }

        /// <summary>
        /// The light of the walls of a room behind a pane, in nits and its colour: its lamps' glow
        /// (Glow) in their colour off its lining, dimmed on her emergency power and none without
        /// power, over the day's (DayGlow) off its lining; none at all where its water or the sea
        /// stands at the pane (flooded).
        /// </summary>
        public static Color Light(ShipPower.Power power, bool flooded, float glow, float day)
        {
            if (flooded)
            {
                return Color.black;
            }

            float share = power == ShipPower.Power.Main ? 1f : power == ShipPower.Power.Emergency ? ShipLamps.EmergencyLumens / ShipLamps.Lumens : 0f;
            Color lamps = Mathf.CorrelatedColorTemperatureToRGB(ShipLamps.Kelvin) * Lining * (glow * share);
            return lamps + (Lining * day);
        }

        /// <summary>
        /// The power a cell's panes glow on under a pose: its lamps' (ShipPose.Lit), and none
        /// once its water or the sea stands at its lowest pane.
        /// </summary>
        public static ShipPower.Power PowerOf(ShipPose pose, int cell, Vec3 lowest)
        {
            double height = pose.WorldHeight(lowest);
            if (height <= 0.0 || (cell < pose.Levels.Length && pose.Levels[cell] >= height))
            {
                return ShipPower.Power.Dark;
            }

            return cell < pose.Lit.Length ? (ShipPower.Power)pose.Lit[cell] : ShipPower.Power.Main;
        }

        /// <summary>
        /// Shows each cell's panes as the pose has the cell lit, dimmed on her emergency power,
        /// as bright as the day lets them show (Glow of dayNits, WindowDaylight.Nits), over the
        /// day's own light in the room (DayGlow); hidden where they show nothing.
        /// </summary>
        public void Show(ShipPose pose, float dayNits)
        {
            float glow = Glow(dayNits);
            float day = DayGlow(dayNits);
            bool again = Mathf.Abs(glow - _glow) > Settled || Mathf.Abs(day - _day) > Settled;
            if (again)
            {
                _glow = glow;
                _day = day;
            }

            for (int index = 0; index < _groups.Count; index++)
            {
                ShipPower.Power power = PowerOf(pose, _cells[index], _lowest[index]);
                bool flooded = power == ShipPower.Power.Dark && Flooded(pose, _cells[index], _lowest[index]);
                if (_glow <= Settled)
                {
                    power = ShipPower.Power.Dark;
                }

                // Shown as: its power, or -2 where it is flooded.
                int state = flooded ? -2 : (int)power;
                if (state == _shown[index] && !again)
                {
                    continue;
                }

                _shown[index] = state;
                Color light = Light(power, flooded, _glow, _day);
                _groups[index].SetActive(light.maxColorComponent > 0f);
                _block.Clear();
                _block.SetColor(GlowId, light);
                foreach (Renderer drawn in _renderers[index])
                {
                    drawn.SetPropertyBlock(_block);
                }
            }
        }

        /// <summary>Whether a cell's lowest pane is under the sea or under the cell's water, as a pose has them.</summary>
        public static bool Flooded(ShipPose pose, int cell, Vec3 lowest)
        {
            double height = pose.WorldHeight(lowest);
            return height <= 0.0 || (cell < pose.Levels.Length && pose.Levels[cell] >= height);
        }
    }
}
