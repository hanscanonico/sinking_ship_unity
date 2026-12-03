using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her lights turned on and off, each with its HDRP data: HDRP holds every light whose
    /// HDAdditionalLightData is enabled in its lists, whether its Light is on or not, and goes
    /// over every one of them each frame as her node carries them. Her thousands of lamps and
    /// the lights her rooms' floors and walls give back, a few score of them on at once near the
    /// eye, cost the main thread near three milliseconds a frame while their data stayed on
    /// (#312). HDRP holds a light while it is on, or while it casts a shadow: a lamp's kept
    /// shadow stays placed through a flicker, and is let go of by ShipLamps.Shadow, not by its
    /// data going off.
    /// </summary>
    public static class LightSwitch
    {
        /// <summary>Turns a light on or off, and has HDRP hold it or let it go to match (Hold).</summary>
        public static void Turn(Light light, bool on)
        {
            if (light.enabled != on)
            {
                light.enabled = on;
            }

            Hold(light);
        }

        /// <summary>Has HDRP hold a light while it is on or casts a shadow, and let it go otherwise.</summary>
        public static void Hold(Light light)
        {
            bool held = Holds(light);
            if (light.TryGetComponent(out HDAdditionalLightData data) && data.enabled != held)
            {
                data.enabled = held;
            }
        }

        /// <summary>Whether HDRP should hold a light: it is on, or it casts a shadow.</summary>
        public static bool Holds(Light light)
        {
            return light.enabled || light.shadows != LightShadows.None;
        }
    }
}
