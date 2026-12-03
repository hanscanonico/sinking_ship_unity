using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A light is turned on and off with its HDRP data (LightSwitch): HDRP holds it while it is on
    /// or casts a shadow, and lets it go otherwise — her thousands of lights, nearly all off, cost
    /// the main thread near three milliseconds a frame while HDRP held them all (#312).
    /// </summary>
    public class LightSwitchTests
    {
        [Test]
        public void ALightOffIsLetGoAndOneOnIsHeld()
        {
            GameObject made = new GameObject("lamp");
            try
            {
                Light light = made.AddComponent<Light>();
                HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                LightSwitch.Turn(light, false);
                Assert.That(light.enabled, Is.False);
                Assert.That(data.enabled, Is.False, "let go while it is off");
                LightSwitch.Turn(light, true);
                Assert.That(light.enabled, Is.True);
                Assert.That(data.enabled, Is.True, "held while it is on");
            }
            finally
            {
                Object.DestroyImmediate(made);
            }
        }

        /// <summary>A light casting its shadow stays held while it is off — a lamp's kept shadow stays placed through a flicker — and is let go once it casts none.</summary>
        [Test]
        public void ALightCastingItsShadowIsHeldTillItCastsNone()
        {
            GameObject made = new GameObject("lamp");
            try
            {
                Light light = made.AddComponent<Light>();
                HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
                light.type = LightType.Point;
                light.shadows = LightShadows.Soft;
                LightSwitch.Turn(light, false);
                Assert.That(light.enabled, Is.False);
                Assert.That(data.enabled, Is.True, "held: it casts its shadow");
                light.shadows = LightShadows.None;
                LightSwitch.Hold(light);
                Assert.That(data.enabled, Is.False, "let go: off, and casting none");
                Assert.That(LightSwitch.Holds(light), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(made);
            }
        }
    }
}
