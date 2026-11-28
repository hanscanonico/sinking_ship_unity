using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// `make scene`: writes Assets/Scenes/Match.unity and what it stands on — the paints in
    /// Assets/Art/Materials, the sky's volume profile in Assets/Settings — from this code, so
    /// the scene is never laid out by hand and a change to it is a diff here. The match scene
    /// holds a sun in physical units, a sky and fog volume, the sea, the eyes, and the Match
    /// object (MatchLoop, MatchView, LooseView, StructureView, CaptureRun); everything of the ship is made at run time
    /// from her data. It also turns the Water System and its exclusion on in every HDRP
    /// quality asset, and makes the scene the build's only one.
    /// </summary>
    public static class SceneAuthoring
    {
        public const string ScenePath = "Assets/Scenes/Match.unity";
        public const string MaterialFolder = "Assets/Art/Materials";
        public const string ProfilePath = "Assets/Settings/MatchSky.asset";

        private const string ExcluderMaterial =
            "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/Material/MaterialWaterExclusion.mat";

        /// <summary>Lux at the top of the atmosphere: the sky dims it on the way down.</summary>
        private const float SunLux = 120000f;

        /// <summary>What the sky has under its horizon, lighting her from below: the open sea, not land.</summary>
        private static readonly Color SeaFromAbove = new Color(0.02f, 0.035f, 0.05f);

        /// <summary>How much of the sky's light reaches a face inside her, and the rendering layer such a face is on.</summary>
        private const float IndoorSky = 0.003f;
        private const uint IndoorLayer = MatchView.Indoors & ~MatchView.OpenAir;

        /// <summary>The sun's width in the sky, in degrees.</summary>
        private const float SunDegrees = 0.53f;

        public static void Build()
        {
            TurnWaterOn();
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            Material[] paints =
            {
                Paint("Deck", new Color(0.50f, 0.39f, 0.27f), 0.25f),
                Paint("Ceiling", new Color(0.80f, 0.80f, 0.76f), 0.4f),
                Paint("House", new Color(0.84f, 0.83f, 0.78f), 0.5f),
                Paint("Hull", new Color(0.05f, 0.05f, 0.06f), 0.45f),
                Paint("HullBottom", new Color(0.40f, 0.12f, 0.09f), 0.3f),
                Paint("Funnel", new Color(0.72f, 0.52f, 0.24f), 0.45f),
                Paint("Steel", new Color(0.16f, 0.17f, 0.18f), 0.5f),
                Paint("Tread", new Color(0.33f, 0.25f, 0.17f), 0.3f),
            };
            Material body = Paint("Body", new Color(0.5f, 0.5f, 0.5f), 0.3f);
            Material water = Paint("InnerWater", new Color(0.03f, 0.10f, 0.11f, 0.86f), 0.93f);
            HDMaterial.SetSurfaceType(water, true);
            HDMaterial.ValidateMaterial(water);
            EditorUtility.SetDirty(water);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject sun = new GameObject("Sun");
            sun.transform.rotation = Quaternion.Euler(38f, 35f, 0f);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.lightUnit = LightUnit.Lux;
            light.intensity = SunLux;
            light.shadows = LightShadows.Soft;
            HDAdditionalLightData sunData = sun.AddComponent<HDAdditionalLightData>();
            sunData.angularDiameter = SunDegrees;

            GameObject sky = new GameObject("Sky and Fog");
            Volume volume = sky.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();

            GameObject sea = new GameObject("Sea");
            WaterSurface surface = sea.AddComponent<WaterSurface>();
            surface.surfaceType = WaterSurfaceType.OceanSeaLake;
            surface.geometryType = WaterGeometryType.Infinite;
            surface.largeWindSpeed = 22f;
            surface.ripplesWindSpeed = 8f;
            surface.underWater = true;

            GameObject eyes = new GameObject("Eyes");
            eyes.tag = "MainCamera";
            Camera camera = eyes.AddComponent<Camera>();
            camera.nearClipPlane = MatchView.Near;
            camera.farClipPlane = 20000f;
            eyes.AddComponent<AudioListener>();
            eyes.AddComponent<HDAdditionalCameraData>();
            eyes.transform.position = new Vector3(0f, 6f, -30f);

            GameObject match = new GameObject("Match");
            MatchLoop loop = match.AddComponent<MatchLoop>();
            MatchView view = match.AddComponent<MatchView>();
            CaptureRun capture = match.AddComponent<CaptureRun>();
            SerializedObject viewFields = new SerializedObject(view);
            viewFields.FindProperty("loop").objectReferenceValue = loop;
            viewFields.FindProperty("eyes").objectReferenceValue = camera;
            viewFields.FindProperty("sea").objectReferenceValue = surface;
            viewFields.FindProperty("innerWater").objectReferenceValue = water;
            viewFields.FindProperty("body").objectReferenceValue = body;
            viewFields.FindProperty("excluder").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>(ExcluderMaterial);
            SerializedProperty paintFields = viewFields.FindProperty("paints");
            paintFields.arraySize = paints.Length;
            for (int paint = 0; paint < paints.Length; paint++)
            {
                paintFields.GetArrayElementAtIndex(paint).objectReferenceValue = paints[paint];
            }

            viewFields.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject captureFields = new SerializedObject(capture);
            captureFields.FindProperty("loop").objectReferenceValue = loop;
            captureFields.FindProperty("view").objectReferenceValue = view;
            captureFields.ApplyModifiedPropertiesWithoutUndo();
            LooseView loose = match.AddComponent<LooseView>();
            SerializedObject looseFields = new SerializedObject(loose);
            looseFields.FindProperty("loop").objectReferenceValue = loop;
            looseFields.FindProperty("view").objectReferenceValue = view;
            SerializedProperty ringFields = looseFields.FindProperty("ring");
            ringFields.arraySize = 2;
            ringFields.GetArrayElementAtIndex(0).objectReferenceValue =
                Paint("Lifebuoy", new Color(0.86f, 0.85f, 0.80f), 0.35f);
            ringFields.GetArrayElementAtIndex(1).objectReferenceValue =
                Paint("LifebuoyBand", new Color(0.70f, 0.10f, 0.07f), 0.35f);
            looseFields.FindProperty("glow").objectReferenceValue = Paint("Glow", Color.white, 0.5f);
            looseFields.ApplyModifiedPropertiesWithoutUndo();
            StructureView structure = match.AddComponent<StructureView>();
            SerializedObject structureFields = new SerializedObject(structure);
            structureFields.FindProperty("loop").objectReferenceValue = loop;
            structureFields.FindProperty("view").objectReferenceValue = view;
            structureFields.FindProperty("excluder").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>(ExcluderMaterial);
            SerializedProperty structurePaints = structureFields.FindProperty("paints");
            structurePaints.arraySize = paints.Length;
            for (int paint = 0; paint < paints.Length; paint++)
            {
                structurePaints.GetArrayElementAtIndex(paint).objectReferenceValue = paints[paint];
            }

            structureFields.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("scene: wrote " + ScenePath);
        }

        /// <summary>A plain painted surface: a colour and how smooth, nothing metal.</summary>
        private static Material Paint(string named, Color colour, float smoothness)
        {
            string path = MaterialFolder + "/" + named + ".mat";
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The sky's volume profile: a physically based sky lighting the scene as it changes,
        /// automatic exposure, a light volumetric fog, and the Water System on.
        /// </summary>
        private static VolumeProfile Profile()
        {
            AssetDatabase.DeleteAsset(ProfilePath);
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            VisualEnvironment environment = Add<VisualEnvironment>(profile);
            Set(environment.skyType, (int)SkyType.PhysicallyBased);
            Set(environment.skyAmbientMode, SkyAmbientMode.Dynamic);
            PhysicallyBasedSky sky = Add<PhysicallyBasedSky>(profile);
            Set(sky.groundTint, SeaFromAbove);

            // The sky does not light what is inside her (MatchView.Indoors): her lamps do.
            IndirectLightingController indirect = Add<IndirectLightingController>(profile);
            Set(indirect.indirectDiffuseLightingMultiplier, IndoorSky);
            Set(indirect.indirectDiffuseLightingLayers, (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)IndoorLayer);
            Set(indirect.reflectionLightingMultiplier, IndoorSky);
            Set(indirect.reflectionLightingLayers, (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)IndoorLayer);

            Exposure exposure = Add<Exposure>(profile);
            Set(exposure.mode, ExposureMode.Automatic);
            Set(exposure.limitMin, 3f);
            Set(exposure.limitMax, 15f);
            Set(exposure.adaptationSpeedDarkToLight, 4f);
            Set(exposure.adaptationSpeedLightToDark, 2.5f);

            Fog fog = Add<Fog>(profile);
            Set(fog.enabled, true);
            Set(fog.meanFreePath, 3000f);
            Set(fog.baseHeight, 0f);
            Set(fog.maximumHeight, 300f);
            Set(fog.enableVolumetricFog, true);

            WaterRendering water = Add<WaterRendering>(profile);
            Set(water.enable, true);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile)
            where T : VolumeComponent
        {
            T component = profile.Add<T>(false);
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void Set<T>(VolumeParameter<T> parameter, T value)
        {
            parameter.overrideState = true;
            parameter.value = value;
        }

        /// <summary>The Water System and its exclusion, supported by every HDRP asset the project has.</summary>
        private static void TurnWaterOn()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:HDRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                HDRenderPipelineAsset asset =
                    AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                SerializedObject fields = new SerializedObject(asset);
                fields.FindProperty("m_RenderPipelineSettings.supportWater").boolValue = true;
                fields.FindProperty("m_RenderPipelineSettings.supportWaterExclusion").boolValue = true;
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }
    }
}
