using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her furnaces' fires drawn (Furnaces says where each is and how it burns): each boiler
    /// front's glowing slots and ashpits — its model's Fire finish, which MachineryFittings
    /// leaves out of what it gathers — a mesh of its own, and one warm light thrown out of the
    /// front into its stokehold, the light of all three furnaces of it together: a spot so it
    /// never lights through the boiler behind it, with no shadow, lit only near the eye; and a
    /// second, smaller, thrown back onto the front from before it, so the front stands in its
    /// own fire's light and not black round its slots (#231). All three
    /// waver as a fire does, and dim and go out as the water in its cell comes up to the grate,
    /// as the pose has it. Presentation only.
    /// </summary>
    public sealed class FurnaceFires
    {
        /// <summary>
        /// A front's light: three furnaces' fire through their doors' slots and their ashpits'
        /// grates, thrown into a cone before it, in lumens, at a coal fire's colour (the Godot
        /// game's ArtPalette.FIRE_LIGHT); how wide the cone is, and how far it reaches.
        /// </summary>
        public const float Lumens = 2400f;
        public static readonly Color Colour = new Color(1f, 0.549f, 0.235f);
        public const float Angle = 130f;
        public const float Range = 9f;

        /// <summary>
        /// How bright the slots and ashpits glow at full fire, in nits: a coal fire's orange in a
        /// dark stokehold whose exposure opens to it, where 50 clipped white (#231).
        /// </summary>
        public const float Nits = 8f;

        /// <summary>The light a front's fire throws back onto it: in lumens, how far before its mouth and under it it stands, how wide its cone and how far it reaches.</summary>
        public const float WashLumens = 450f;
        public const double WashOut = 1.2;
        public const double WashDown = 0.3;
        public const float WashAngle = 120f;
        public const float WashRange = 3f;

        /// <summary>How far from the eye a fire still wavers and is lit at all: as far as her lamps (ShipLamps.Reach).</summary>
        public const float Reach = ShipLamps.Reach;

        private static readonly Color Glow = new Color(1f, 0.3f, 0.04f);
        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");

        private readonly List<Furnaces.Fire> _fires;
        private readonly List<Light> _lights = new List<Light>();
        private readonly List<Light> _washes = new List<Light>();
        private readonly List<Renderer?> _glows = new List<Renderer?>();
        private readonly MaterialPropertyBlock _glow = new MaterialPropertyBlock();

        /// <summary>Per fire, how much of its light it gives as the pose last shown has it, and what it was last drawn at; -1 for never.</summary>
        private double[] _burning;
        private float[] _drawn;

        public FurnaceFires(ShipLayout layout, Transform ship, ModelKit? kit)
        {
            _fires = Furnaces.Of(layout);
            _burning = new double[_fires.Count];
            _drawn = new float[_fires.Count];
            for (int index = 0; index < _fires.Count; index++)
            {
                _burning[index] = 1.0;
                _drawn[index] = -1f;
                Furnaces.Fire fire = _fires[index];
                GameObject made = new GameObject("Furnace fire · " + fire.Room.Name);
                made.transform.SetParent(ship, false);
                made.transform.localPosition = Axes.Point(fire.Mouth);
                made.transform.localRotation = Quaternion.LookRotation(Axes.Point(fire.Out), Vector3.up);
                _lights.Add(Spot(made, Lumens, Angle, Range));
                GameObject wash = new GameObject("Furnace wash · " + fire.Room.Name);
                wash.transform.SetParent(ship, false);
                wash.transform.localPosition = Axes.Point(Washes(fire));
                wash.transform.localRotation = Quaternion.LookRotation(-Axes.Point(fire.Out), Vector3.up);
                _washes.Add(Spot(wash, WashLumens, WashAngle, WashRange));
                _glows.Add(kit != null ? Glowing(kit, fire.Place, ship, made.name) : null);
            }
        }

        /// <summary>Where the light a fire throws back onto its front stands: before its mouth and a little under it, ship space, the sim's axes.</summary>
        public static Vec3 Washes(Furnaces.Fire fire)
        {
            return fire.Mouth + (fire.Out * WashOut) - new Vec3(0.0, WashDown, 0.0);
        }

        /// <summary>The light a fire throws onto its own front.</summary>
        public Light Wash(int fire) => _washes[fire];

        /// <summary>A warm, shadowless spot of a fire's on a made object, lit only on what is inside her and only near the eye.</summary>
        private static Light Spot(GameObject made, float lumens, float angle, float range)
        {
            Light light = made.AddComponent<Light>();
            HDAdditionalLightData data = made.AddComponent<HDAdditionalLightData>();
            light.type = LightType.Spot;
            light.lightUnit = LightUnit.Lumen;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.2f;
            light.range = range;
            light.useColorTemperature = false;
            light.color = Colour;
            light.shadows = LightShadows.None;
            light.intensity = lumens;
            data.enableSpotReflector = true;
            data.fadeDistance = Reach;
            data.affectsVolumetric = false;
            data.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside;
            return light;
        }

        /// <summary>How many fires she has, and how much of its light one gives as last shown.</summary>
        public int Count => _fires.Count;

        public double Burning(int fire) => _burning[fire];

        /// <summary>Each fire as the pose — of the piece of her they are on — has its cell's water.</summary>
        public void Show(ShipPose pose)
        {
            for (int index = 0; index < _fires.Count; index++)
            {
                _burning[index] = Furnaces.Burning(pose, _fires[index].Grate);
            }
        }

        /// <summary>Each fire within Reach of the eye, a point of this ship space, drawn as it burns at a moment of the match, in seconds; one further off is put out of the lights' list.</summary>
        public void Waver(double seconds, Vec3 eye)
        {
            for (int index = 0; index < _fires.Count; index++)
            {
                bool near = (_fires[index].Mouth - eye).Length() < Reach;
                float level = near ? (float)(_burning[index] * Furnaces.Flame(seconds + (index * 0.61))) : (float)_burning[index];
                if (Mathf.Abs(level - _drawn[index]) < 0.005f)
                {
                    continue;
                }

                _drawn[index] = level;
                Light light = _lights[index];
                LightSwitch.Turn(light, near && level > 0f);
                light.intensity = Lumens * level;
                LightSwitch.Turn(_washes[index], light.enabled);
                _washes[index].intensity = WashLumens * level;
                _glow.SetColor(EmissiveColor, Glow.linear * (Nits * level));
                _glows[index]?.SetPropertyBlock(_glow);
            }
        }

        /// <summary>A front's Fire finish as a renderer of its own under her, at its place, with its copy in the sea's excluder.</summary>
        private static Renderer? Glowing(ModelKit kit, Matrix4x4 place, Transform ship, string named)
        {
            List<Vector3> points = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<int> corners = new List<int>();
            bool mirrored = place.determinant < 0f;
            Matrix4x4 turned = place.inverse.transpose;
            foreach (ModelKit.Piece piece in kit.Part(MachineryFittings.Front))
            {
                if (piece.Finish != Finish.Fire)
                {
                    continue;
                }

                int first = points.Count;
                for (int index = 0; index < piece.Points.Length; index++)
                {
                    points.Add(place.MultiplyPoint3x4(piece.Points[index]));
                    normals.Add(turned.MultiplyVector(piece.Normals[index]).normalized);
                }

                for (int index = 0; index < piece.Corners.Length; index += 3)
                {
                    corners.Add(first + piece.Corners[index]);
                    corners.Add(first + piece.Corners[index + (mirrored ? 2 : 1)]);
                    corners.Add(first + piece.Corners[index + (mirrored ? 1 : 2)]);
                }
            }

            if (corners.Count == 0)
            {
                return null;
            }

            Mesh mesh = new Mesh { name = named };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            GameObject made = new GameObject(named + " glow", typeof(MeshFilter), typeof(MeshRenderer));
            made.transform.SetParent(ship, false);
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = made.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = kit.Of(Finish.Fire);
            drawn.renderingLayerMask = MatchView.Indoors;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            StructureView.Twin(drawn, kit.Excluder).enabled = true;
            return drawn;
        }
    }
}
