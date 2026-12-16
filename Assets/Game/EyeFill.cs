using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The little light the eye's own sight lends a room whose lamps have failed (the Godot
    /// game's EyeFill): a faint, cool, shadowless lamp behind the eye that draws the frame, so the
    /// walls, the doorways, the stairs and the water of a dark room still read while it stays
    /// dark — the eye's own adaptation to the dark, which the exposure, held to what a
    /// lamp-lit room needs, does not reach. It comes up as what powers the eye's cell goes
    /// (ShipPose.LitAt) — Share of it on her emergency power, whose red lamps still burn, all of
    /// it on nothing —, fading in and out as Fade has it, and lights only what is inside her,
    /// as a lamp does; it puts no highlight on anything and casts no shadow. Unlike the Godot
    /// game's it stays on under the water, where it is all that lights the murk before the
    /// eye of a flooded room gone dark (EyeWater). It hangs Back behind the eye and not at it, so
    /// what is at arm's length — the eye's own hands — takes not much more of it than the walls
    /// across the room (Lux).
    /// </summary>
    public sealed class EyeFill
    {
        /// <summary>
        /// How bright the fill is at its fullest, in lumens, and how far it reaches past the eye:
        /// as bright on a wall Wall metres before the eye as the Godot game's 200 lumens at the
        /// eye were.
        /// </summary>
        public const float Lumens = 340f;
        public const float Range = 6.5f;

        /// <summary>
        /// How far behind the eye the fill hangs. At the eye, a hand half a metre before it took
        /// sixty times the light of a wall 4 m off, and stood glowing white in a dark room (the
        /// exposure held for lamplight); from here, some ten times.
        /// </summary>
        public const float Back = 1.2f;

        /// <summary>How far before the eye a wall of a room stands, as Lumens is weighed: across a cabin or a passage.</summary>
        public const float Wall = 4f;

        /// <summary>Its share on her emergency power, whose dim red lamps still light the room some.</summary>
        public const float EmergencyShare = 0.5f;

        /// <summary>
        /// How much of it is lent under the water: the murk takes most of what the eye could
        /// make out, and at its full share every face before the eye stood flat, saturated cyan
        /// beside black (#280).
        /// </summary>
        public const float UnderShare = 0.35f;

        /// <summary>How many seconds a whole share takes to come up or go down.</summary>
        public const float Fade = 0.8f;

        /// <summary>The cool grey of the fill (the Godot game's ArtPalette.EYE_FILL, #a9b6c8).</summary>
        public static readonly Color Colour = new Color(0.663f, 0.714f, 0.784f);

        private readonly Light _light;
        private float _share;

        public EyeFill(Transform eyes)
        {
            GameObject made = new GameObject("Eye fill");
            made.transform.SetParent(eyes, false);
            made.transform.localPosition = new Vector3(0f, 0f, -Back);
            _light = made.AddComponent<Light>();
            HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
            _light.type = LightType.Point;
            _light.lightUnit = LightUnit.Lumen;
            _light.intensity = 0f;
            _light.range = Range + Back;
            _light.color = Colour;
            _light.useColorTemperature = false;
            _light.shadows = LightShadows.None;
            LightSwitch.Turn(_light, false);
            data.affectSpecular = false;
            data.affectsVolumetric = false;
            data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;
        }

        /// <summary>How much of its light the fill lends, 0…1, an eye whose cell is lit so: none on her generator or outside her, EmergencyShare on her emergency power, all of it on nothing.</summary>
        public static float Share(ShipPower.Power lit)
        {
            return lit == ShipPower.Power.Dark ? 1f : lit == ShipPower.Power.Emergency ? EmergencyShare : 0f;
        }

        /// <summary>The light the whole fill casts, in lux, square on a face so many metres before the eye.</summary>
        public static float Lux(float ahead, float lumens = Lumens, float back = Back)
        {
            float metres = ahead + back;
            return lumens / (4f * Mathf.PI * metres * metres);
        }

        /// <summary>A share stepped so many seconds toward another, a whole share taking Fade seconds.</summary>
        public static float Faded(float from, float to, float seconds)
        {
            return Mathf.MoveTowards(from, to, seconds / Fade);
        }

        /// <summary>How many lumens the fill burns at a share: eased, so it neither snaps on nor off.</summary>
        public static float LumensAt(float share)
        {
            return Lumens * Mathf.SmoothStep(0f, 1f, share);
        }

        /// <summary>Its share now.</summary>
        public float Shown => _share;

        /// <summary>Steps the fill so many seconds toward what an eye in a cell lit so is lent, UnderShare of it under the water.</summary>
        public void Show(ShipPower.Power lit, float seconds, bool underWater = false)
        {
            float target = Share(lit) * (underWater ? UnderShare : 1f);
            if (_share == target)
            {
                return;
            }

            _share = Faded(_share, target, seconds);
            _light.intensity = LumensAt(_share);
            LightSwitch.Turn(_light, _share > 0f);
        }
    }
}
