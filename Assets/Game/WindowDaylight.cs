using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The day let in through her windows and portholes (#176): her rooms see none of the sky
    /// (MatchSky's indirect lighting), so a wheelhouse glazed all round was as dark by day as a
    /// hold. Each pane that shows the day from inside her (PortFittings, Fittings.Daylit) is a
    /// rectangle of light as wide and high as its glass, facing into her room, as bright as the
    /// sky it looks out at through the glass — DayNits with the sun high, less as the sun goes
    /// down (Nits) —, lighting only what is inside her and casting no shadow. A pool of Most
    /// lights is laid each frame on the panes nearest the eye within Reach; a pane under the sea
    /// or under its room's water lets no day in. Presentation only (D5): it reads the pose.
    /// </summary>
    public sealed class WindowDaylight
    {
        /// <summary>A pane that shows the day: its glass in her ship space in Unity's axes, the way into her room, and its glass's width and height.</summary>
        public readonly struct Pane
        {
            public readonly Vector3 At;
            public readonly Vector3 Inward;
            public readonly float Wide;
            public readonly float High;

            public Pane(Vector3 at, Vector3 inward, float wide, float high)
            {
                At = at;
                Inward = inward.normalized;
                Wide = wide;
                High = high;
            }
        }

        /// <summary>How bright the sky a pane looks out at is, in nits, with the sun high, and how much of it the glass lets through.</summary>
        public const float DayNits = 1500f;
        public const float Through = 0.8f;

        /// <summary>The sun's height, in degrees, at which the sky is DayNits: the afternoon's (SceneAuthoring).</summary>
        public const float HighSun = 38f;

        /// <summary>How many panes let the day in at once, how far from the eye one still does, and how far into her room its light reaches.</summary>
        public const int Most = 24;
        public const float Reach = 14f;
        public const float Range = 6f;

        private readonly List<Pane> _panes;
        private readonly List<Light> _pool = new List<Light>();
        private readonly List<(float Far, int Pane)> _near = new List<(float Far, int Pane)>();

        public WindowDaylight(List<Pane> panes, Transform ship)
        {
            _panes = panes;
            int pool = Mathf.Min(Most, panes.Count);
            for (int index = 0; index < pool; index++)
            {
                GameObject made = new GameObject("Daylight");
                made.transform.SetParent(ship, false);
                Light light = made.AddComponent<Light>();
                HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
                light.type = LightType.Rectangle;
                light.lightUnit = LightUnit.Nits;
                light.range = Range;
                light.shadows = LightShadows.None;
                light.useColorTemperature = false;
                light.color = Color.white;
                data.affectsVolumetric = false;
                data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;
                LightSwitch.Turn(light, false);
                _pool.Add(light);
            }
        }

        /// <summary>How many panes let the day in, and how many lights are lit now.</summary>
        public int Count => _panes.Count;

        public int Lit
        {
            get
            {
                int lit = 0;
                foreach (Light light in _pool)
                {
                    lit += light.enabled ? 1 : 0;
                }

                return lit;
            }
        }

        /// <summary>How bright, in nits, the day through a pane is with the sun so many degrees up: DayNits through the glass at HighSun, as the sine of its height falls below, none under the horizon.</summary>
        public static float Nits(float sunDegrees)
        {
            float share = Mathf.Clamp01(Mathf.Sin(sunDegrees * Mathf.Deg2Rad) / Mathf.Sin(HighSun * Mathf.Deg2Rad));
            return DayNits * Through * share;
        }

        /// <summary>The sun's height over the horizon, in degrees, from the way its light goes.</summary>
        public static float SunDegrees(Vector3 sunForward)
        {
            return Mathf.Asin(Mathf.Clamp(-sunForward.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>Whether a pane lets the day in under a pose: over the sea, and over its room's water.</summary>
        public static bool Dry(ShipPose pose, Pane pane)
        {
            Vec3 glass = Axes.ToSim(pane.At);
            if (pose.WorldHeight(glass) <= 0.0)
            {
                return false;
            }

            int cell = pose.CellAt(Axes.ToSim(pane.At + (pane.Inward * 0.1f)));
            return cell == CellMap.None || cell >= pose.Levels.Length || pose.Levels[cell] < pose.WorldHeight(glass);
        }

        /// <summary>Lays the pool on the dry panes nearest the eye, a point in this ship space, within Reach, each as bright as the day is (Nits).</summary>
        public void Show(ShipPose pose, Vec3 eye, float nits)
        {
            _near.Clear();
            if (nits > 0f)
            {
                Vector3 at = Axes.Point(eye);
                for (int index = 0; index < _panes.Count; index++)
                {
                    float far = (_panes[index].At - at).sqrMagnitude;
                    if (far < Reach * Reach)
                    {
                        _near.Add((far, index));
                    }
                }

                _near.Sort((a, b) => a.Far.CompareTo(b.Far));
            }

            int used = 0;
            for (int at = 0; at < _near.Count && used < _pool.Count; at++)
            {
                Pane pane = _panes[_near[at].Pane];
                if (!Dry(pose, pane))
                {
                    continue;
                }

                Light light = _pool[used++];
                light.transform.localPosition = pane.At;
                light.transform.localRotation = Quaternion.LookRotation(pane.Inward, Vector3.up);
                light.areaSize = new Vector2(pane.Wide, pane.High);
                light.intensity = nits;
                if (!light.enabled)
                {
                    LightSwitch.Turn(light, true);
                }
            }

            for (int index = used; index < _pool.Count; index++)
            {
                if (_pool[index].enabled)
                {
                    LightSwitch.Turn(_pool[index], false);
                }
            }
        }
    }
}
