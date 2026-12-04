using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The lights on her open decks (the Godot game's DeckLights), where DeckLightPlaces puts
    /// them: a door's lamp in the caged well-glass fitting her working spaces have
    /// (LampFittings.Caged), the sidelights and the stern light lanterns of plain boxes —
    /// a screen board in its light's colour, a dark body and cap, a pane of coloured glass.
    /// Each is a light of its own in physical units, lighting the open air and nothing inside
    /// her (MatchView.OpenAir): a door's lamp a filament's lumens at its colour, a lantern's
    /// what comes through its coloured glass; and its glass is as bright as its lamp, in nits.
    /// Each burns as the pose has the cell behind it lit — on her generator, dim on her
    /// emergency power, out on nothing, flickering a moment as its power drops
    /// (ShipLamps.Glow) — and goes out once that cell's water reaches its glass. The Godot
    /// game's deck lights glowed and lit nothing, her open decks being on a layer no lamp lit;
    /// here a door's lamp lights the deck before it.
    /// </summary>
    public sealed class DeckLights
    {
        /// <summary>A door's lamp: some thirty candlepower in a well glass, as warm as her rooms'.</summary>
        public const float DoorLumens = 380f;

        /// <summary>A lantern's lamp, and the share of its light its coloured glass lets through: some eight candelas out of its pane, which a sidelight of 1912 showed two miles off.</summary>
        public const float LanternLumens = 300f;
        public const float Through = 0.35f;

        /// <summary>How far a door's lamp lights, and a lantern's.</summary>
        public const float DoorRange = 6f;
        public const float LanternRange = 3f;

        /// <summary>How far from the eye a deck light is still lit.</summary>
        public const float Reach = 40f;

        /// <summary>The colour each light's glass shows (the Godot game's ArtPalette): a sidelight's red and green, the stern light's white.</summary>
        public static readonly Color PortLight = new Color(1f, 0.227f, 0.165f);
        public static readonly Color StarboardLight = new Color(0.235f, 1f, 0.541f);
        public static readonly Color SternLight = new Color(1f, 0.957f, 0.878f);

        /// <summary>How much darker than its light's colour a sidelight's screen board is painted.</summary>
        public const float BoardShade = 0.45f;

        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private readonly List<DeckLightPlaces.Light> _placed;
        private readonly List<Light> _lights = new List<Light>();
        private readonly List<Renderer?> _glows = new List<Renderer?>();
        private readonly List<Color?> _tints = new List<Color?>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<ShipPower.Power> _shown = new List<ShipPower.Power>();
        private readonly List<ShipPower.Power> _was = new List<ShipPower.Power>();
        private readonly List<double> _dropped = new List<double>();
        private readonly List<int> _set = new List<int>();

        /// <summary>Hangs the lights of a layout's open decks under a node that follows its pose, its fittings set down by the Fittings given (before they are gathered).</summary>
        public DeckLights(ShipLayout layout, double railingHeight, Transform ship, Fittings fittings)
            : this(DeckLightPlaces.All(layout, railingHeight), ship, fittings)
        {
        }

        /// <summary>Hangs lights placed on a layout's open decks (DeckLightPlaces.All, worked out ahead on a worker) under a node that follows its pose, its fittings set down by the Fittings given.</summary>
        public DeckLights(List<DeckLightPlaces.Light> places, Transform ship, Fittings fittings)
        {
            _placed = places;
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (DeckLightPlaces.Light placed in _placed)
            {
                GameObject made = new GameObject("Deck light · " + placed.Kind);
                made.transform.SetParent(ship, false);
                made.transform.localPosition = Axes.Point(placed.Glass);
                Renderer? glow = placed.Kind == DeckLightPlaces.Kind.Door
                    ? LampFittings.Hang(fittings, new LampPlaces.Hung(placed.Glass, placed.Mount, placed.Out, false, true), made.transform)
                    : Lantern(placed, made.transform, fittings.Kit, cube);
                _glows.Add(glow);
                _tints.Add(placed.Kind == DeckLightPlaces.Kind.Door ? (Color?)null : GlassTint(placed.Kind));
                _lights.Add(MakeLight(made, placed));
                _shown.Add(ShipPower.Power.Dark);
                _was.Add(ShipPower.Power.Dark);
                _dropped.Add(double.NegativeInfinity);
                _set.Add(-1);
            }
        }

        /// <summary>The lights hung, as DeckLightPlaces placed them.</summary>
        public IReadOnlyList<DeckLightPlaces.Light> Placed => _placed;

        /// <summary>The colour a light's glass shows.</summary>
        public static Color ColourOf(DeckLightPlaces.Kind kind)
        {
            switch (kind)
            {
                case DeckLightPlaces.Kind.Port:
                    return PortLight;
                case DeckLightPlaces.Kind.Starboard:
                    return StarboardLight;
                case DeckLightPlaces.Kind.Stern:
                    return SternLight;
                default:
                    return Mathf.CorrelatedColorTemperatureToRGB(ShipLamps.Kelvin);
            }
        }

        /// <summary>
        /// The power a light burns on under a pose: its cell's (ShipPose.LitAt) at the point it
        /// is wired from, and none once that cell's water stands at its glass — nor once the sea
        /// does, outside her: a door's lamp burned on under the sea while the house behind it
        /// was still dry (#234). The Godot game puts it out by its cell's water alone.
        /// </summary>
        public static ShipPower.Power PowerOf(DeckLightPlaces.Light light, ShipPose pose)
        {
            int cell = pose.CellAt(light.Behind);
            double glass = pose.WorldHeight(light.Glass);
            if (glass < 0.0 || (cell != CellMap.None && cell < pose.Levels.Length && pose.Levels[cell] >= glass))
            {
                return ShipPower.Power.Dark;
            }

            return (ShipPower.Power)pose.LitAt(light.Behind);
        }

        /// <summary>Lights each as the pose has it, at a moment of the match, in seconds: one whose power has just dropped flickers a moment (ShipLamps.Glow).</summary>
        public void Show(ShipPose pose, double seconds = double.NaN)
        {
            for (int index = 0; index < _placed.Count; index++)
            {
                ShipPower.Power lit = PowerOf(_placed[index], pose);
                if (lit != _shown[index])
                {
                    if (lit < _shown[index] && !double.IsNaN(seconds))
                    {
                        _was[index] = _shown[index];
                        _dropped[index] = seconds;
                    }

                    _shown[index] = lit;
                }

                lit = double.IsNaN(seconds) ? lit : ShipLamps.Glow(lit, _was[index], seconds - _dropped[index], seconds + (index * 0.53));
                if (_set[index] == (int)lit)
                {
                    continue;
                }

                _set[index] = (int)lit;
                bool door = _placed[index].Kind == DeckLightPlaces.Kind.Door;
                float lumens = door ? DoorLumens : LanternLumens * Through;
                float share = lit == ShipPower.Power.Emergency ? ShipLamps.EmergencyLumens / ShipLamps.Lumens : 1f;
                Light light = _lights[index];
                LightSwitch.Turn(light, lit != ShipPower.Power.Dark);
                light.intensity = lumens * share;

                // What glows is as bright as its lamp: a bulb its candelas over the disc it
                // shows, a lantern's pane what comes through it over its face, in nits.
                float area = door
                    ? Mathf.PI * (float)(LampPlaces.BulbRadius * LampPlaces.BulbRadius)
                    : (float)(DeckLightPlaces.LanternGlass.X * DeckLightPlaces.LanternGlass.Y);
                float nits = lit == ShipPower.Power.Dark ? 0f : lumens * share / (4f * Mathf.PI) / area;
                _block.Clear();
                _block.SetColor(EmissiveColor, ColourOf(_placed[index].Kind) * nits);
                if (_tints[index] is Color tint)
                {
                    _block.SetColor(BaseColor, tint);
                }

                _glows[index]?.SetPropertyBlock(_block);
            }
        }

        /// <summary>
        /// How wide a lantern shows its light, in degrees, and which way, in her ship space: a
        /// sidelight from right ahead to two points abaft its beam, its screen board hiding it
        /// across her bow and its lantern from abaft; her stern light across the six points either
        /// side of right astern (the rules of 1912). A door's lamp shows every way.
        /// </summary>
        public const float SideArc = 112.5f;
        public const float SternArc = 135f;

        /// <summary>The way a light's lantern faces and throws its light: a sidelight's the middle of its arc, forward of its beam; the stern light's right astern; a door's lamp out of its wall.</summary>
        public static Vec3 Facing(DeckLightPlaces.Light placed)
        {
            if (placed.Kind != DeckLightPlaces.Kind.Port && placed.Kind != DeckLightPlaces.Kind.Starboard)
            {
                return placed.Out;
            }

            double forward = (90.0 - (SideArc * 0.5)) * System.Math.PI / 180.0;
            Vec3 beam = new Vec3(0.0, 0.0, placed.Kind == DeckLightPlaces.Kind.Starboard ? 1.0 : -1.0);
            return (beam * System.Math.Cos(forward)) + (new Vec3(1.0, 0.0, 0.0) * System.Math.Sin(forward));
        }

        /// <summary>
        /// A light at a light's glass, lighting the open air: a door's lamp every way, a
        /// lantern's only across its arc (SideArc, SternArc) — a sidelight's green was thrown
        /// back over the deckhouse it stands on and through her wheelhouse's walls (#235).
        /// </summary>
        private static Light MakeLight(GameObject light, DeckLightPlaces.Light placed)
        {
            DeckLightPlaces.Kind kind = placed.Kind;
            bool door = kind == DeckLightPlaces.Kind.Door;
            GameObject made = light;
            if (!door)
            {
                // Turned on a node of its own: the lantern's boxes hang off the light's node unturned.
                made = new GameObject("Beam");
                made.transform.SetParent(light.transform, false);
                made.transform.localRotation = Quaternion.LookRotation(Axes.Point(Facing(placed)), Vector3.up);
            }

            Light lamp = made.AddComponent<Light>();
            HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
            lamp.type = door ? LightType.Point : LightType.Spot;
            if (!door)
            {
                lamp.spotAngle = kind == DeckLightPlaces.Kind.Stern ? SternArc : SideArc;
                lamp.innerSpotAngle = lamp.spotAngle * 0.9f;
            }

            return Lit(lamp, data, kind);
        }

        private static Light Lit(Light light, HDAdditionalLightData data, DeckLightPlaces.Kind kind)
        {
            bool door = kind == DeckLightPlaces.Kind.Door;
            light.lightUnit = LightUnit.Lumen;
            light.range = door ? DoorRange : LanternRange;
            light.shadows = LightShadows.None;
            light.shapeRadius = (float)(door ? LampPlaces.BulbRadius : DeckLightPlaces.LanternGlass.X * 0.5);
            if (door)
            {
                light.useColorTemperature = true;
                light.colorTemperature = ShipLamps.Kelvin;
                light.color = Color.white;
            }
            else
            {
                light.useColorTemperature = false;
                light.color = ColourOf(kind);
            }

            data.fadeDistance = Reach;
            data.affectsVolumetric = false;
            data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.OpenAir;
            LightSwitch.Turn(light, false);
            return light;
        }

        /// <summary>
        /// A lantern of boxes under a light's node, which stands at its glass: a sidelight's
        /// screen board in its colour, darkened, and its lantern on it; the stern light's
        /// lantern on its plinth on the rail. Its pane is what glows.
        /// </summary>
        private Renderer Lantern(DeckLightPlaces.Light placed, Transform light, ModelKit kit, Mesh cube)
        {
            Vec3 outward = placed.Out;
            Vec3 facing = Facing(placed);
            bool stern = placed.Kind == DeckLightPlaces.Kind.Stern;
            Material dark = kit.Of(Finish.Iron);
            Vec3 lantern = DeckLightPlaces.Lantern;
            Vec3 body;
            if (stern)
            {
                body = placed.Mount + new Vec3(0.0, DeckLightPlaces.SternPlinth + (lantern.Y * 0.5), 0.0);
                Vec3 cap = DeckLightPlaces.LanternCap;
                Box(light, placed, "Plinth", placed.Mount + new Vec3(0.0, DeckLightPlaces.SternPlinth * 0.5, 0.0), outward, new Vec3(cap.X, DeckLightPlaces.SternPlinth, cap.Z), dark, cube, null);
            }
            else
            {
                // Its lantern turned to the middle of its arc, stood off its board as far as its turned corner reaches back.
                double turned = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - (facing.Dot(outward) * facing.Dot(outward))));
                double off = (lantern.X * 0.5 * turned) + (lantern.Z * 0.5 * facing.Dot(outward));
                body = placed.Mount + new Vec3(0.0, DeckLightPlaces.LanternLift, 0.0) + (outward * (DeckLightPlaces.ScreenDepth + off));
                Color board = Color.Lerp(ColourOf(placed.Kind), Color.black, BoardShade);
                Box(light, placed, "Screen", placed.Mount + (outward * (DeckLightPlaces.ScreenDepth * 0.5)), outward, new Vec3(DeckLightPlaces.Screen.X, DeckLightPlaces.Screen.Y, DeckLightPlaces.ScreenDepth), kit.Of(Finish.White), cube, board);
            }

            Box(light, placed, "Body", body, facing, lantern, dark, cube, null);
            Vec3 capSize = DeckLightPlaces.LanternCap;
            Box(light, placed, "Cap", body + new Vec3(0.0, (lantern.Y + capSize.Y) * 0.5, 0.0), facing, capSize, dark, cube, null);
            Vec3 pane = stern ? placed.Glass : body + (facing * ((lantern.Z + DeckLightPlaces.LanternGlass.Z) * 0.5));
            return Box(light, placed, "Glass", pane, facing, DeckLightPlaces.LanternGlass, kit.Of(Finish.Glow), cube, GlassTint(placed.Kind));
        }

        /// <summary>A lantern's glass unlit: its colour, darkened.</summary>
        private static Color GlassTint(DeckLightPlaces.Kind kind)
        {
            return Color.Lerp(ColourOf(kind), Color.black, 0.4f);
        }

        /// <summary>A box of a lantern: its middle in ship space, its size across, up and out, painted a material, tinted where a colour is given.</summary>
        private Renderer Box(Transform light, DeckLightPlaces.Light placed, string named, Vec3 middle, Vec3 outward, Vec3 size, Material paint, Mesh cube, Color? tint)
        {
            GameObject box = MeshNode.Made(named);
            box.transform.SetParent(light, false);
            box.transform.localPosition = Axes.Point(middle - placed.Glass);
            Vector3 forward = Axes.Point(outward);
            box.transform.localRotation = Quaternion.LookRotation(forward, Vector3.up);
            box.transform.localScale = new Vector3((float)size.X, (float)size.Y, (float)size.Z);
            box.GetComponent<MeshFilter>().sharedMesh = cube;
            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.renderingLayerMask = MatchView.OpenAir;
            if (tint is Color colour)
            {
                _block.Clear();
                _block.SetColor(BaseColor, colour);
                renderer.SetPropertyBlock(_block);
            }

            return renderer;
        }
    }
}
