using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// A lamp under the ceiling of every room of hers a body can stand in, lit as the pose
    /// has the room's cell lit (ShipPose.LitAt): warm on her generator, a dim red on her
    /// emergency power, dark on nothing. In physical units — a bulb's lumens — and without
    /// shadows, so a lamp shines through a wall onto the next room's far side: crude.
    /// </summary>
    public sealed class ShipLamps
    {
        public const float Lumens = 1800f;
        public const float EmergencyLumens = 120f;
        public const float Kelvin = 3400f;
        public const float Range = 9f;

        /// <summary>How high over its room's floor a lamp hangs.</summary>
        public const double Height = 2.0;

        private static readonly Color Emergency = new Color(1f, 0.16f, 0.08f);

        private readonly List<Light> _lamps = new List<Light>();
        private readonly List<Vec3> _places = new List<Vec3>();

        public ShipLamps(ShipLayout layout, Transform ship)
        {
            foreach (ShipRoom room in layout.Rooms)
            {
                if (room.CrawlSpace)
                {
                    continue;
                }

                Vec2 middle = room.Area.GetCenter();
                Vec3 place = new Vec3(middle.X, room.FloorHeight + Height, middle.Y);
                GameObject made = new GameObject("Lamp · " + room.Name);
                made.transform.SetParent(ship, false);
                made.transform.localPosition = Axes.Point(place);
                Light lamp = made.AddComponent<Light>();
                made.AddComponent<HDAdditionalLightData>();
                lamp.type = LightType.Point;
                lamp.lightUnit = LightUnit.Lumen;
                lamp.range = Range;
                lamp.shadows = LightShadows.None;
                lamp.useColorTemperature = true;
                _lamps.Add(lamp);
                _places.Add(place);
            }
        }

        public void Show(ShipPose pose)
        {
            for (int index = 0; index < _lamps.Count; index++)
            {
                ShipPower.Power lit = (ShipPower.Power)pose.LitAt(_places[index]);
                Light lamp = _lamps[index];
                lamp.enabled = lit != ShipPower.Power.Dark;
                lamp.intensity = lit == ShipPower.Power.Emergency ? EmergencyLumens : Lumens;
                lamp.colorTemperature = Kelvin;
                lamp.color = lit == ShipPower.Power.Emergency ? Emergency : Color.white;
            }
        }
    }
}
