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
    /// Assets/Art/Materials, the volume profiles of the look in Assets/Settings — from this
    /// code, so the scene is never laid out by hand and a change to it is a diff here. The
    /// match scene holds a sun in physical units, the volume of the open air's look and the
    /// one of indoors', the sea, the eyes, and the Match object (MatchLoop, MatchView,
    /// LooseView, StructureView, CaptureRun); everything of the ship is made at run time from her data. It also turns
    /// on, in the HDRP assets, what the look needs of them, and makes the scene the build's
    /// only one.
    ///
    /// A paint is HDRP's Lit over one of the scanned sets of Assets/Art/Textures (base
    /// colour, normal, mask), laid a real size to the metre: the mesh's places are metres
    /// (MeshBuilder), so a set's tiling is one over how wide its scan is. Paints stay in code
    /// and not as assets edited by hand because what a paint is — which scan, how wide, what
    /// colour over it — is a line here to read and to change.
    /// </summary>
    public static class SceneAuthoring
    {
        public const string ScenePath = "Assets/Scenes/Match.unity";
        public const string MaterialFolder = "Assets/Art/Materials";
        public const string TextureFolder = "Assets/Art/Textures";
        public const string ProfilePath = "Assets/Settings/MatchSky.asset";
        public const string IndoorsPath = "Assets/Settings/MatchIndoors.asset";
        public const string UnderWaterPath = "Assets/Settings/MatchUnderWater.asset";
        public const string DuskPath = "Assets/Settings/MatchDusk.asset";

        /// <summary>How far through the water in her cells a wall is half lost in its murk, in metres.</summary>
        public const float UnderWaterMetres = 2.5f;
        public const string ModelFolder = "Assets/Art/Models";
        public const string KitPath = "Assets/Art/Models/ModelKit.asset";
        public const string HudLayoutPath = "Assets/UI/MatchHud.uxml";
        public const string ResultsLayoutPath = "Assets/UI/MatchResults.uxml";
        public const string PauseLayoutPath = "Assets/UI/PauseMenu.uxml";
        public const string MenuLayoutPath = "Assets/UI/MainMenu.uxml";
        public const string SettingsLayoutPath = "Assets/UI/SettingsMenu.uxml";
        public const string CreditsLayoutPath = "Assets/UI/CreditsMenu.uxml";
        public const string RegisterPath = "Assets/Art/SOURCES.md";
        public const string AudioFolder = "Assets/Audio";
        public const string SoundKitPath = "Assets/Audio/SoundKit.asset";
        public const string PanelPath = "Assets/UI/MatchHud.asset";

        /// <summary>The HDRP asset the game runs on (the first quality level): the one given SSR, clouds and decal layers.</summary>
        public const string FidelityPath = "Assets/Settings/HDRP High Fidelity.asset";

        /// <summary>The shader of the sea's excluder: HDRP's, its depth drawn a hair toward the eye (#226).</summary>
        public const string ExcluderShader = "Assets/Game/Shaders/SeaExcluder.shader";

        /// <summary>Lux at the top of the atmosphere: the sky dims it on the way down.</summary>
        private const float SunLux = 120000f;

        /// <summary>What the sky has under its horizon, lighting her from below: the open sea, not land.</summary>
        private static readonly Color SeaFromAbove = new Color(0.02f, 0.035f, 0.05f);

        /// <summary>How much of the sky's light reaches a face inside her, and the rendering layer such a face is on.</summary>
        private const float IndoorSky = 0.004f;

        /// <summary>
        /// How much of the sky a smooth face inside her mirrors: next to nothing, as a room sees
        /// no sky. At IndoorSky, a mirror or a pane of hers indoors, under an eye opened for her
        /// lamps, showed the sky's clouds over the sea brighter than the room (#189).
        /// </summary>
        public const float IndoorReflection = EyeReflection.Sky;

        /// <summary>The sun's width in the sky, in degrees.</summary>
        private const float SunDegrees = 0.53f;

        /// <summary>How many metres a tile of the slow blotches over a large surface is: no multiple of a scan's width.</summary>
        private const float MacroMetres = 13.7f;

        /// <summary>
        /// How strong the slow blotches against tiling are on her shell's paint: at 0.7 on her
        /// black and 0.9 on her red they read on a long hull as camouflage, and the red in soft
        /// round discs (#234); a hull's paint weathers evenly, so they are kept faint.
        /// </summary>
        public const float HullBlotches = 0.2f;

        /// <summary>
        /// The most polish the paint of her deckheads and of her plating's inside takes: the
        /// scan's gloss in full made a tug's bulwark, seen along it in the sun, a mirror of the
        /// sea with her rails ghosting in it (#234).
        /// </summary>
        public const float CeilingGloss = 0.35f;

        /// <summary>A surface's polish held under so much at most, whatever its scan's gloss.</summary>
        private static Material Matte(Material material, float most)
        {
            material.SetFloat("_SmoothnessRemapMax", most);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>How many metres a tile of the ice is: its scan of snow laid at the width it was taken (Iceberg lays the ice out in metres).</summary>
        private const float IceMetres = 3.0f;

        /// <summary>
        /// The ice laid on the berg by its own place, not by its corners': blended from the three
        /// planes of its frame (HDRP's triplanar mapping), IceMetres to a tile. Each face laid on
        /// the one plane it lies nearest (Iceberg.Faces) broke the scan off along every edge where
        /// two faces chose two planes, a hard seam with a step across the berg's face (#281).
        /// </summary>
        private static Material Ice(Material material)
        {
            material.SetFloat("_UVBase", 5f); // HDRP's UVBaseMapping.Triplanar, which it keeps internal.
            material.SetFloat("_ObjectSpaceUVMapping", 1f);
            material.SetFloat("_TexWorldScale", 1f / IceMetres);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>How deep the snow scan's relief is drawn on the ice: its prints and dents at full strength read as dark worms on a berg (#232).</summary>
        private const float IceRelief = 0.25f;

        /// <summary>How many metres a tile of the ripples on the water inside her is, and of the second layer over them.</summary>
        private const float RippleMetres = 2.3f;
        private const float RippleOverMetres = 0.9f;

        /// <summary>How many metres a tile of the froth at a spreading front's lip is.</summary>
        private const float FrothMetres = 0.8f;

        private static readonly Color White = new Color(1f, 0.99f, 0.95f);
        private static readonly Color Buff = new Color(0.86f, 0.66f, 0.36f);
        // A tint is sRGB, read as linear albedo times the scan's: black paint is about 0.03 of
        // the light back (0.19 here), dark iron 0.04 (0.22). Darker is no paint there is, and
        // reads as a hole in the picture under any sun.
        private static readonly Color Black = new Color(0.19f, 0.19f, 0.2f);
        private static readonly Color RedOxide = new Color(0.36f, 0.09f, 0.06f);
        private static readonly Color DarkIron = new Color(0.22f, 0.22f, 0.235f);

        public static void Build()
        {
            TurnOn();
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            // One per ShipPaint, in its order.
            Material[] paints =
            {
                Surface("Deck", "deck_planks", 1.4f, Color.white, 1f, 0.9f),
                Matte(Surface("Ceiling", "painted_plate", 2.5f, White, 0.7f, 0.1f), CeilingGloss),
                Surface("House", "painted_plate", 2.5f, White, 0.8f, 0.12f),
                Surface("Hull", "painted_plate", 2.5f, Black, 1f, HullBlotches),
                Surface("HullBottom", "painted_plate", 2.5f, RedOxide, 1f, HullBlotches),
                Surface("Funnel", "painted_plate", 2.5f, Buff, 0.8f, 0.3f),
                Surface("FunnelTop", "painted_plate", 2.5f, Black, 0.8f, 0.6f),
                Surface("Steel", "painted_iron", 1f, DarkIron, 1f, 0f),
                Surface("Tread", "hold_planks", 0.9f, new Color(0.85f, 0.8f, 0.75f), 1f, 0f),
                Surface("Rail", "painted_iron", 1f, White, 1f, 0f),
                Surface("CabinWall", "matchboard", 1.8f, Color.white, 1f, 0.4f),
                Surface("CabinFloor", "cabin_floor", 2f, Color.white, 1f, 0.5f),
                Surface("HoldWall", "worn_steel", 2f, new Color(0.8f, 0.8f, 0.8f), 1f, 0.7f),
                Surface("HoldFloor", "hold_planks", 1.8f, Color.white, 1f, 0.7f),
                Surface("EngineFloor", "chequer_plate", 0.5f, new Color(0.75f, 0.75f, 0.75f), 1f, 0.6f),
                Surface("Panelling", "panelling", 2.1f, new Color(0.46f, 0.27f, 0.17f), 1f, 0.2f),
                Surface("OakPanelling", "panelling", 2.1f, new Color(0.66f, 0.47f, 0.28f), 1f, 0.2f),
                Surface("Pine", "matchboard", 1.8f, new Color(0.86f, 0.7f, 0.47f), 1f, 0.3f),
                Surface("WallTile", "wall_tile", 1.27f, Color.white, 1f, 0.1f),
                Surface("FloorTile", "floor_tile", 2f, Color.white, 1f, 0.3f),
                Surface("QuarryTile", "quarry_tile", 2.08f, Color.white, 1f, 0.4f),
                Surface("Carpet", "carpet", 0.6f, new Color(0.5f, 0.13f, 0.15f), 0.6f, 0.3f),
                Surface("EngineWall", "painted_plate", 2.5f, new Color(0.47f, 0.53f, 0.45f), 0.9f, 0.4f),
                Surface("HoldLining", "hold_planks", 1.8f, new Color(1f, 0.94f, 0.85f), 1f, 0.6f),
            };
            Material body = Paint("Body", new Color(0.5f, 0.5f, 0.5f), 0.3f);
            Material[] water =
            {
                // See-through enough that the floor under her water shows, darkening as it
                // deepens: at 0.86 a cell's water read as a black slab laid on her deck (#227).
                Water("InnerWaterShallow", new Color(0.06f, 0.13f, 0.12f, 0.32f), 0.45f),
                Water("InnerWater", new Color(0.03f, 0.09f, 0.085f, 0.62f), 0.65f),
                Froth(),
                Glowing(Water("InnerWaterPocket", new Color(0.03f, 0.09f, 0.09f, 0.62f), 0.55f)),
            };
            Material globe = Paint("Globe", new Color(0.9f, 0.88f, 0.8f), 0.8f);
            Material rust = Rust();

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
            sunData.useContactShadow.useOverride = true;
            sunData.useContactShadow.@override = true;
            sunData.SetShadowResolutionLevel(3);

            // No slope bias: a deck's or a roof's top lies steep to a low sun, and the slope bias
            // pushed its depth past the tops of the walls and the sides of the beams a hand's
            // breadth under it, which the sun then lit through the deck in a sawtoothed band (#182).
            // The normal bias alone keeps her plating clear of acne.
            sunData.slopeBias = 0f;
            sunData.lightlayersMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Indoors;

            GameObject sky = new GameObject("Sky and Fog");
            Volume volume = sky.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();

            GameObject within = new GameObject("Indoors");
            Volume indoors = within.AddComponent<Volume>();
            indoors.isGlobal = true;
            indoors.priority = 1f;
            indoors.weight = 0f;
            indoors.sharedProfile = IndoorsProfile();

            GameObject evening = new GameObject("Dusk");
            Volume duskVolume = evening.AddComponent<Volume>();
            duskVolume.isGlobal = true;
            duskVolume.priority = 0.5f;
            duskVolume.weight = 0f;
            duskVolume.sharedProfile = DuskProfile();

            GameObject drowned = new GameObject("Under her water");
            Volume underWater = drowned.AddComponent<Volume>();
            underWater.isGlobal = true;
            underWater.priority = 2f;
            underWater.weight = 0f;
            underWater.sharedProfile = UnderWaterProfile();

            GameObject sea = new GameObject("Sea");
            WaterSurface surface = sea.AddComponent<WaterSurface>();
            surface.surfaceType = WaterSurfaceType.OceanSeaLake;
            surface.geometryType = WaterGeometryType.Infinite;

            // A fresh breeze over a long swell: sea state four, white horses here and there.
            surface.repetitionSize = 500f;
            surface.largeWindSpeed = 32f;
            surface.largeChaos = 0.75f;
            surface.largeBand0Multiplier = 0.85f;
            surface.largeBand1Multiplier = 1f;
            surface.ripples = true;
            surface.ripplesWindSpeed = 12f;

            // Its height asked of it where white water lies on it (MatchView.SeaAt): only what is drawn asks.
            surface.scriptInteractions = true;
            surface.foam = true;
            surface.simulationFoamAmount = 0.6f;

            // HDRP has no foam under a fifth of its strongest wind; a fresh breeze has white horses.
            surface.simulationFoamWindCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.07f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 1f));
            surface.foamTextureTiling = 0.12f;
            surface.foamPersistenceMultiplier = 0.6f;

            // The cold, clear water of the open North Atlantic: deep blue, little scattered back.
            surface.refractionColor = new Color(0.08f, 0.32f, 0.38f);
            surface.scatteringColor = new Color(0.0f, 0.17f, 0.21f);
            surface.absorptionDistance = 7f;
            surface.tessellation = true;
            surface.caustics = false;
            surface.underWater = true;

            // The foam where she meets the sea: a patch of it under her, which shows as a rim
            // round her waterline. MatchView keeps it under her and gives it her size.
            GameObject wash = new GameObject("Wash");
            WaterDecal foam = wash.AddComponent<WaterDecal>();
            foam.amplitude = 0f;
            foam.surfaceFoamDimmer = 0.7f;
            foam.deepFoamDimmer = 0.6f;
            foam.regionSize = new Vector2(12f, 46f);

            GameObject eyes = new GameObject("Eyes");
            eyes.tag = "MainCamera";
            Camera camera = eyes.AddComponent<Camera>();
            camera.nearClipPlane = MatchView.Near;
            camera.farClipPlane = 20000f;
            eyes.AddComponent<AudioListener>();
            HDAdditionalCameraData look = eyes.AddComponent<HDAdditionalCameraData>();
            look.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            look.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;
            look.taaSharpenStrength = 0.45f;
            look.taaAntiFlicker = 0.6f;
            look.dithering = true;
            look.stopNaNs = true;
            Frame(look);
            camera.allowDynamicResolution = true;
            eyes.AddComponent<GraphicsLook>();
            eyes.transform.position = new Vector3(0f, 6f, -30f);

            GameObject match = new GameObject("Match");
            MatchLoop loop = match.AddComponent<MatchLoop>();
            MatchView view = match.AddComponent<MatchView>();
            CaptureRun capture = match.AddComponent<CaptureRun>();
            SerializedObject viewFields = new SerializedObject(view);
            viewFields.FindProperty("loop").objectReferenceValue = loop;
            viewFields.FindProperty("eyes").objectReferenceValue = camera;
            viewFields.FindProperty("sea").objectReferenceValue = surface;
            viewFields.FindProperty("spray").objectReferenceValue = Spray("Spray", "smoke", SprayGlow);
            viewFields.FindProperty("drops").objectReferenceValue = Spray("Drops", "drop", DropGlow);
            viewFields.FindProperty("puffs").objectReferenceValue = Spray("Puffs", "smoke", SprayGlow, "trail");
            viewFields.FindProperty("wash").objectReferenceValue = foam;
            viewFields.FindProperty("pour").objectReferenceValue = Pour();
            viewFields.FindProperty("body").objectReferenceValue = body;
            viewFields.FindProperty("waterline").objectReferenceValue = rust;
            viewFields.FindProperty("globe").objectReferenceValue = globe;
            viewFields.FindProperty("indoors").objectReferenceValue = indoors;
            viewFields.FindProperty("underCellWater").objectReferenceValue = underWater;
            viewFields.FindProperty("excluder").objectReferenceValue =
                Excluder();
            viewFields.FindProperty("kit").objectReferenceValue = Kit(paints);
            viewFields.FindProperty("figures").objectReferenceValue = FigureAuthoring.Kit();
            Fill(viewFields.FindProperty("paints"), paints);
            Fill(viewFields.FindProperty("innerWater"), water);
            viewFields.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject captureFields = new SerializedObject(capture);
            captureFields.FindProperty("loop").objectReferenceValue = loop;
            captureFields.FindProperty("view").objectReferenceValue = view;
            captureFields.ApplyModifiedPropertiesWithoutUndo();
            SkyClock clock = evening.AddComponent<SkyClock>();
            SerializedObject clockFields = new SerializedObject(clock);
            clockFields.FindProperty("loop").objectReferenceValue = loop;
            clockFields.FindProperty("sun").objectReferenceValue = light;
            clockFields.FindProperty("dusk").objectReferenceValue = duskVolume;
            clockFields.ApplyModifiedPropertiesWithoutUndo();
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
            looseFields.FindProperty("badge").objectReferenceValue = Badge();
            looseFields.ApplyModifiedPropertiesWithoutUndo();
            StructureView structure = match.AddComponent<StructureView>();
            SerializedObject structureFields = new SerializedObject(structure);
            structureFields.FindProperty("loop").objectReferenceValue = loop;
            structureFields.FindProperty("view").objectReferenceValue = view;
            structureFields.FindProperty("excluder").objectReferenceValue =
                Excluder();
            SerializedProperty structurePaints = structureFields.FindProperty("paints");
            structurePaints.arraySize = paints.Length;
            for (int paint = 0; paint < paints.Length; paint++)
            {
                structurePaints.GetArrayElementAtIndex(paint).objectReferenceValue = paints[paint];
            }

            structureFields.FindProperty("smoke").objectReferenceValue = Smoke();
            structureFields.ApplyModifiedPropertiesWithoutUndo();

            // The HUD: Assets/UI/MatchHud.uxml on a panel scaled from 1080p, read by MatchHud.
            GameObject hudObject = new GameObject("HUD");
            UnityEngine.UIElements.UIDocument document = hudObject.AddComponent<UnityEngine.UIElements.UIDocument>();
            document.panelSettings = Panel();
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(HudLayoutPath);
            MatchHud hud = hudObject.AddComponent<MatchHud>();
            SerializedObject hudFields = new SerializedObject(hud);
            hudFields.FindProperty("loop").objectReferenceValue = loop;
            hudFields.FindProperty("view").objectReferenceValue = view;
            hudFields.ApplyModifiedPropertiesWithoutUndo();

            // What carries the pointer and the keys to the panels: the Input System's, as the
            // project reads its input through nothing else.
            GameObject events = new GameObject("Events");
            events.AddComponent<UnityEngine.EventSystems.EventSystem>();
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            // The results once the match has ended, over the HUD: Assets/UI/MatchResults.uxml.
            GameObject resultsObject = new GameObject("Results");
            UnityEngine.UIElements.UIDocument resultsDocument = resultsObject.AddComponent<UnityEngine.UIElements.UIDocument>();
            resultsDocument.panelSettings = document.panelSettings;
            resultsDocument.sortingOrder = 1f;
            resultsDocument.visualTreeAsset =
                AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(ResultsLayoutPath);
            MatchResults results = resultsObject.AddComponent<MatchResults>();
            SerializedObject resultsFields = new SerializedObject(results);
            resultsFields.FindProperty("loop").objectReferenceValue = loop;
            resultsFields.FindProperty("view").objectReferenceValue = view;
            resultsFields.ApplyModifiedPropertiesWithoutUndo();

            // The pause over an offline match, and the menu the game opens on: Assets/UI/PauseMenu.uxml, MainMenu.uxml.
            Screen<PauseMenu>("Pause", PauseLayoutPath, document.panelSettings, 2f, loop, view);
            Screen<MainMenu>("Menu", MenuLayoutPath, document.panelSettings, 3f, loop, view);
            Screen<SettingsMenu>("Settings", SettingsLayoutPath, document.panelSettings, 4f, loop, view);
            SerializedObject creditsFields = new SerializedObject(
                Screen<CreditsMenu>("Credits", CreditsLayoutPath, document.panelSettings, 4f, loop, view));
            creditsFields.FindProperty("register").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(RegisterPath);
            creditsFields.ApplyModifiedPropertiesWithoutUndo();

            // The match as heard, the music and the UI's ticks, from every sound of Assets/Audio.
            SoundKit sounds = Sounds();
            GameObject audioObject = new GameObject("Audio");
            SerializedObject audioFields = new SerializedObject(audioObject.AddComponent<MatchAudio>());
            audioFields.FindProperty("loop").objectReferenceValue = loop;
            audioFields.FindProperty("view").objectReferenceValue = view;
            audioFields.FindProperty("kit").objectReferenceValue = sounds;
            audioFields.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject uiFields = new SerializedObject(audioObject.AddComponent<UiSounds>());
            uiFields.FindProperty("kit").objectReferenceValue = sounds;
            uiFields.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("scene: wrote " + ScenePath);
        }

        /// <summary>A screen of the UI on the HUD's panel: a layout, read by a component given the loop and the view.</summary>
        private static T Screen<T>(
            string name, string layoutPath, UnityEngine.UIElements.PanelSettings panel, float order, MatchLoop loop, MatchView view)
            where T : MonoBehaviour
        {
            GameObject made = new GameObject(name);
            UnityEngine.UIElements.UIDocument document = made.AddComponent<UnityEngine.UIElements.UIDocument>();
            document.panelSettings = panel;
            document.sortingOrder = order;
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(layoutPath);
            T screen = made.AddComponent<T>();
            SerializedObject fields = new SerializedObject(screen);
            foreach (string field in new[] { "loop", "view" })
            {
                SerializedProperty? given = fields.FindProperty(field);
                if (given != null)
                {
                    given.objectReferenceValue = field == "loop" ? loop : view;
                }
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            return screen;
        }

        /// <summary>
        /// The HUD's panel: drawn over the camera's picture, scaled with the screen from
        /// 1920 by 1080, so its type stands as large on any window, in the runtime theme the
        /// editor writes for a new panel (Assets/UI Toolkit), which gives its labels a face.
        /// </summary>
        private static UnityEngine.UIElements.PanelSettings Panel()
        {
            UnityEngine.UIElements.PanelSettings? panel =
                AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }

            panel.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1f;
            panel.clearColor = false;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        /// <summary>Every sound under Assets/Audio, each named by its path there without its extension (SoundKit).</summary>
        private static SoundKit Sounds()
        {
            SoundKit? kit = AssetDatabase.LoadAssetAtPath<SoundKit>(SoundKitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<SoundKit>();
                AssetDatabase.CreateAsset(kit, SoundKitPath);
            }

            string[] found = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder });
            System.Array.Sort(found, (a, b) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));
            string[] names = new string[found.Length];
            AudioClip[] clips = new AudioClip[found.Length];
            for (int index = 0; index < found.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(found[index]);
                string relative = path.Substring(AudioFolder.Length + 1);
                names[index] = relative.Substring(0, relative.LastIndexOf('.'));
                clips[index] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }

            kit.Fill(names, clips);
            EditorUtility.SetDirty(kit);
            return kit;
        }

        /// <summary>
        /// The models she is dressed with: every mesh of every .fbx under Assets/Art/Models,
        /// and the material of each Finish, in its order — her own paints where a finish is
        /// one of them, so a model's iron is the iron of the rail beside it.
        /// </summary>
        private static ModelKit Kit(Material[] paints)
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<ModelKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            System.Collections.Generic.List<Mesh> meshes = new System.Collections.Generic.List<Mesh>();
            string[] found = AssetDatabase.FindAssets("t:Model", new[] { ModelFolder });
            System.Array.Sort(found, (a, b) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));
            foreach (string guid in found)
            {
                System.Collections.Generic.List<Mesh> ofModel = new System.Collections.Generic.List<Mesh>();
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                {
                    if (asset is Mesh mesh)
                    {
                        ofModel.Add(mesh);
                    }
                }

                ofModel.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                meshes.AddRange(ofModel);
            }

            // One per Finish, in its order.
            Material[] finishes =
            {
                paints[(int)ShipPaint.Steel],
                paints[(int)ShipPaint.Rail],
                Metal("Brass", new Color(0.86f, 0.62f, 0.28f), 0.78f),
                Glass("Glass", new Color(0.82f, 0.92f, 0.88f, 0.10f)),
                Paint("Opal", new Color(0.86f, 0.84f, 0.78f), 0.85f),
                Paint("Bulb", new Color(0.9f, 0.88f, 0.8f), 0.9f),
                Surface("Wood", "joinery", 2.4f, new Color(0.62f, 0.56f, 0.52f), 1f, 0.2f),
                paints[(int)ShipPaint.Tread],
                Paint("Pane", new Color(0.012f, 0.016f, 0.02f), 0.96f),
                paints[(int)ShipPaint.EngineFloor],
                Surface("Canvas", "canvas", 1.0f, new Color(0.86f, 0.82f, 0.70f), 1f, 0.3f),
                Ice(Surface("Ice", "ice", 1f, new Color(0.86f, 0.93f, 1.0f), IceRelief, 0f)),
                Surface("Linen", "canvas", 0.6f, new Color(1f, 0.99f, 0.95f), 0.6f, 0f),
                Surface("Baize", "canvas", 0.4f, new Color(0.13f, 0.36f, 0.17f), 0.5f, 0f),
                Surface("Upholstery", "tweed", 0.25f, new Color(0.42f, 0.07f, 0.08f), 0.7f, 0f),
                Surface("Leather", "canvas", 0.8f, new Color(0.36f, 0.19f, 0.11f), 0.25f, 0.4f),
                Paint("Bore", new Color(0.006f, 0.007f, 0.008f), 0.1f),
                Glass("Shard", new Color(0.66f, 0.84f, 0.78f, 0.62f)),
                Metal("Bright", new Color(0.52f, 0.52f, 0.53f), 0.5f),
                Paint("Coal", new Color(0.018f, 0.018f, 0.02f), 0.45f),
                Fire("Fire", new Color(1f, 0.3f, 0.04f), FireNits),
                Paint("Signal", new Color(0.42f, 0.035f, 0.03f), 0.55f),
                Paint("Lane", new Color(0.78f, 0.64f, 0.06f), 0.35f),
                Silvered(Metal("Mirror", new Color(0.9f, 0.9f, 0.88f), 0.96f)),
                Surface("Serge", "tweed", 0.25f, new Color(0.16f, 0.19f, 0.3f), 0.7f, 0f),
                SignAuthoring.Letters(kit.Letters, out SignFont letters),
                Surface("Faience", "wall_tile", 1.27f, new Color(0.2f, 0.36f, 0.6f), 1f, 0.1f),
                Surface("Celadon", "wall_tile", 1.27f, new Color(0.24f, 0.5f, 0.4f), 1f, 0.1f),
                Daylight(),
                SignAuthoring.Inked("RedLetters", SignAuthoring.Red),
                Surface("Tarpaulin", "canvas", 0.5f, new Color(0.3f, 0.3f, 0.25f), 1.5f, 0.6f),
                Surface("Damask", "damask", 0.28f, new Color(1f, 0.99f, 0.96f), 1.6f, 0f),
                Lamplit(),
            };
            SerializedObject fields = new SerializedObject(kit);
            SerializedProperty list = fields.FindProperty("meshes");
            list.arraySize = meshes.Count;
            for (int index = 0; index < meshes.Count; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = meshes[index];
            }

            Fill(fields.FindProperty("finishes"), finishes);
            fields.FindProperty("excluder").objectReferenceValue = Excluder();
            fields.FindProperty("letters").objectReferenceValue = letters;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(kit);
            return kit;
        }

        /// <summary>The graph a pane seen from the open air with a room of hers behind it shows the room by (Finish.Lamplit; tools/shaders/pane_graph.py writes it).</summary>
        public const string LitPaneGraph = "Assets/Game/Shaders/LitPane.shadergraph";

        /// <summary>
        /// A pane with a room of hers behind it, seen from outside her (Finish.Lamplit):
        /// LitPane.shadergraph, dark glass that mirrors the sky over the room behind it seen in
        /// depth, lit to its _Glow, which LitPanes sets as the room is lit and the day goes.
        /// Laid flat at LitPanes.Nits, a lit pane at dusk was one flat orange (#275).
        /// </summary>
        private static Material Lamplit()
        {
            string path = MaterialFolder + "/Lamplit.mat";
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(LitPaneGraph);
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor(LitPanes.GlowName, Color.black);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>How bright a furnace's fire glows through its door's slots, in nits: FurnaceFires' full fire, which it wavers under.</summary>
        private const float FireNits = FurnaceFires.Nits;

        /// <summary>A dull surface that glows of itself, a colour at so many nits: a furnace's fire.</summary>
        private static Material Fire(string named, Color colour, float nits)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", colour * 0.3f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.1f);
            HDMaterial.SetUseEmissiveIntensity(material, true);
            HDMaterial.SetEmissiveIntensity(material, nits, EmissiveIntensityUnit.Nits);
            HDMaterial.SetEmissiveColor(material, colour);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// How many metres a tile of the tarnish over bare metal is, and how strong it is in its
        /// colour and its polish: the slow blotches laid fine, a few millimetres to a speck, so a
        /// porthole's rim a third of a metre across is dulled all over and never spotted (#168).
        /// </summary>
        public const float TarnishMetres = 0.06f;
        public const float TarnishColour = 0.15f;
        public const float TarnishPolish = 0.1f;

        /// <summary>
        /// A mirror's silvering, which takes no screen-space reflection: inside her what a face
        /// mirrors is held down to IndoorReflection, the screen's own with the sky's, and the
        /// screen's take a smooth face's light before a probe's. A mirror showed its room black
        /// wherever the screen held it, and the eye's room only round its edges (#224); with
        /// none, it shows the eye's room as its probe has it (EyeReflection).
        /// </summary>
        private static Material Silvered(Material material)
        {
            material.SetFloat("_ReceivesSSR", 0f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Bare polished metal of a colour: a fine tarnish over it, so it is not a mirror all over.</summary>
        private static Material Metal(string named, Color colour, float smoothness)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_LinkDetailsWithBase", 0f);
            material.SetTexture("_DetailMap", Map("macro", "detail"));
            material.SetTextureScale("_DetailMap", Vector2.one / TarnishMetres);
            material.SetFloat("_DetailAlbedoScale", TarnishColour);
            material.SetFloat("_DetailNormalScale", 0f);
            material.SetFloat("_DetailSmoothnessScale", TarnishPolish);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Clear glass: seen through, and what it mirrors kept at full strength however
        /// clear it is. Not bent, as the water in her rooms is not (Water).
        /// </summary>
        private static Material Glass(string named, Color colour)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.97f);
            material.SetFloat("_RefractionModel", 0f);
            material.SetFloat("_ReceivesSSRTransparent", 1f);
            material.SetFloat("_EnableBlendModePreserveSpecularLighting", 1f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Fill(SerializedProperty list, Material[] materials)
        {
            list.arraySize = materials.Length;
            for (int index = 0; index < materials.Length; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = materials[index];
            }
        }

        /// <summary>
        /// What the eyes draw with, whatever the project's default frame settings say: the
        /// screen-space lighting of the look, the clouds, the decal of her waterline on its
        /// own layer.
        /// </summary>
        private static void Frame(HDAdditionalCameraData look)
        {
            look.customRenderingSettings = true;
            FrameSettingsField[] on =
            {
                FrameSettingsField.SSR, FrameSettingsField.TransparentSSR, FrameSettingsField.SSGI, FrameSettingsField.SSAO,
                FrameSettingsField.ContactShadows, FrameSettingsField.ShadowMaps, FrameSettingsField.Volumetrics,
                FrameSettingsField.ReprojectionForVolumetrics, FrameSettingsField.VolumetricClouds, FrameSettingsField.Water,
                FrameSettingsField.WaterDecals, FrameSettingsField.WaterExclusion, FrameSettingsField.Decals,
                FrameSettingsField.DecalLayers, FrameSettingsField.LightLayers, FrameSettingsField.Refraction,
                FrameSettingsField.Bloom, FrameSettingsField.Tonemapping, FrameSettingsField.Antialiasing,
            };
            FrameSettingsOverrideMask mask = look.renderingPathCustomFrameSettingsOverrideMask;
            foreach (FrameSettingsField field in on)
            {
                mask.mask[(uint)field] = true;
                look.renderingPathCustomFrameSettings.SetEnabled(field, true);
            }

            mask.mask[(uint)FrameSettingsField.MotionBlur] = true;
            look.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.MotionBlur, false);
            look.renderingPathCustomFrameSettingsOverrideMask = mask;
        }

        /// <summary>A plain painted surface: a colour and how smooth, nothing metal.</summary>
        private static Material Paint(string named, Color colour, float smoothness)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The sea's excluder, every copy of what keeps the sea out of her drawn in it: HDRP's
        /// water exclusion, its depth a hair toward the eye (SeaExcluder.shader), so a copy lies
        /// on the face it copies and passes the depth test there — lifted off its face instead,
        /// the copies of two faces at an outside corner parted and the sea showed between (#226).
        /// </summary>
        private static Material Excluder()
        {
            string path = MaterialFolder + "/SeaExcluder.mat";
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ExcluderShader);
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Lit(string named)
        {
            string path = MaterialFolder + "/" + named + ".mat";
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static Texture2D Map(string set, string map)
        {
            foreach (string extension in new[] { ".jpg", ".png" })
            {
                string path = TextureFolder + "/" + set + "/" + set + "_" + map + extension;
                Texture2D? texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture != null)
                {
                    return texture;
                }
            }

            throw new FileNotFoundException("no " + map + " map of " + set + " in " + TextureFolder + ": make textures");
        }

        /// <summary>
        /// A paint over a scanned set: its base colour under a tint, its normal, its mask
        /// (metal, occlusion, smoothness), a tile of it so many metres wide; and the slow
        /// blotches over it, as strong as told, for a surface large enough to show the tile.
        /// </summary>
        private static Material Surface(string named, string set, float metres, Color tint, float normal, float blotches)
        {
            Material material = Lit(named);
            Vector2 tiling = Vector2.one / metres;
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseColorMap", Map(set, "base"));
            material.SetTextureScale("_BaseColorMap", tiling);
            material.SetTexture("_NormalMap", Map(set, "normal"));
            material.SetFloat("_NormalScale", normal);
            material.SetTexture("_MaskMap", Map(set, "mask"));
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_LinkDetailsWithBase", 0f);
            material.SetTexture("_DetailMap", blotches > 0f ? Map("macro", "detail") : null);
            material.SetTextureScale("_DetailMap", Vector2.one / MacroMetres);
            material.SetFloat("_DetailAlbedoScale", blotches);
            material.SetFloat("_DetailNormalScale", 0f);
            material.SetFloat("_DetailSmoothnessScale", blotches * 0.6f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The water standing in her rooms: as smooth as glass, its ripples two layers of
        /// slopes that drift across each other (MatchView), the room mirrored in it off the
        /// screen, and what is under it seen through it the less the deeper its paint. Not
        /// bent: HDRP's refraction of what is past the edge of the screen falls back on the
        /// sky, which no room of hers has. Two-sided, so an eye under it sees its surface
        /// overhead, its normal turned down to that eye (EyeWater).
        /// </summary>
        private static Material Water(string named, Color colour, float ripples)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", colour);
            material.SetTexture("_NormalMap", Map("ripples", "normal"));
            material.SetTextureScale("_BaseColorMap", Vector2.one / RippleMetres);
            material.SetFloat("_NormalScale", ripples);
            material.SetFloat("_LinkDetailsWithBase", 0f);
            material.SetTexture("_DetailMap", Map("ripples", "detail"));
            material.SetTextureScale("_DetailMap", Vector2.one / RippleOverMetres);
            material.SetFloat("_DetailAlbedoScale", 0f);
            material.SetFloat("_DetailNormalScale", ripples * 0.7f);
            material.SetFloat("_DetailSmoothnessScale", 0f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.96f);
            material.SetFloat("_RefractionModel", 0f);
            material.SetFloat("_ReceivesSSRTransparent", 1f);
            material.SetFloat("_DoubleSidedEnable", 1f);
            material.SetFloat("_DoubleSidedNormalMode", 0f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A cell's water under a pocket of air (InnerWater.PocketPaint): giving off the sea's
        /// shallow light coming up through it (the Godot game's POCKET_GLOW), a few nits.
        /// </summary>
        private static Material Glowing(Material water)
        {
            water.SetColor("_EmissiveColor", new Color(0.42f, 0.78f, 0.82f) * PocketNits);
            HDMaterial.ValidateMaterial(water);
            EditorUtility.SetDirty(water);
            return water;
        }

        /// <summary>How bright the water under a pocket glows, in nits.</summary>
        private const float PocketNits = 1.5f;

        /// <summary>
        /// The lip of white water at a front of her first water running across a floor
        /// (InnerWater.LipPaint): the worked-out froth (tools/fetch_textures.py, FROTH), a tile
        /// FrothMetres wide, as a see-through, matte off-white, its ripples' drift its own
        /// (MatchView), so the froth churns.
        /// </summary>
        private static Material Froth()
        {
            Material material = Lit("InnerWaterLip");
            material.SetTexture("_BaseColorMap", Map("froth", "base"));
            material.SetTextureScale("_BaseColorMap", Vector2.one / FrothMetres);
            // Froth on water, not paper on the floor: the sea's grey in it, half see-through, matte.
            material.SetColor("_BaseColor", new Color(0.7f, 0.76f, 0.76f, 0.5f));
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetTexture("_DetailMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_ReceivesSSRTransparent", 0f);
            material.SetFloat("_TransparentWritingMotionVec", 0f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The graph water pouring through an opening inside her is drawn with (InnerPours; tools/shaders/pour_graph.py writes it).</summary>
        public const string PourGraph = "Assets/Game/Shaders/Pour.shadergraph";

        /// <summary>
        /// Water pouring through an opening inside her and the froth on her water (InnerPours):
        /// Pour.shadergraph in the sea's shallow green and white water's off-white, each sheet
        /// a copy of it told its own shape.
        /// </summary>
        private static Material Pour()
        {
            string path = MaterialFolder + "/Pour.mat";
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(PourGraph);
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_WaterColour", PourWater);
            material.SetColor("_FoamColour", PourFoam);

            // Drawn after the water it pours into, whichever is nearer the eye.
            material.SetFloat("_TransparentSortPriority", 1f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The graph a pane seen from inside her shows the day by (Finish.Daylight; tools/shaders/pane_graph.py writes it).</summary>
        public const string PaneGraph = "Assets/Game/Shaders/Pane.shadergraph";

        /// <summary>
        /// A pane of hers seen from inside with the open air behind it: Pane.shadergraph, dark
        /// smooth glass glowing with the sky's light the way it looks out, or the sea's green
        /// under the sea's face. Nothing to set: what it shows is the frame's.
        /// </summary>
        private static Material Daylight()
        {
            string path = MaterialFolder + "/Daylight.mat";
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(PaneGraph);
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The colours of water pouring inside her: the sea's green where it is clear, white where air is in it.</summary>
        private static readonly Color PourWater = new Color(0.12f, 0.3f, 0.31f);
        private static readonly Color PourFoam = new Color(0.85f, 0.88f, 0.88f);

        /// <summary>Her coal smoke's grey-brown, not near black: lit from behind against the sky its puffs read as a black ball (#276).</summary>
        public static readonly Color SmokeColour = new Color(0.46f, 0.41f, 0.35f);

        /// <summary>How much of its own colour her smoke gives off whatever the light (GashFx.SootGlow): its puffs are cards turned to the eye, black with the sun beyond them.</summary>
        public const float SmokeGlow = 0.5f;

        /// <summary>
        /// A puff of her funnel's coal smoke: the worked-out puff ageing along its trail
        /// (tools/fetch_textures.py, PUFF, TRAIL_SIDE; StructureView.SmokeFrames) as a see-through, matte, coal smoke's grey-brown (SmokeColour) lit by the sky and the sun, fogged with
        /// the air; how strong it is its colour's alpha (StructureView.ShowSmoke).
        /// </summary>
        private static Material Smoke()
        {
            Material material = Lit("Smoke");
            material.SetTexture("_BaseColorMap", Map("smoke", "trail"));
            material.SetTextureScale("_BaseColorMap", Vector2.one);
            material.SetColor("_BaseColor", new Color(SmokeColour.r, SmokeColour.g, SmokeColour.b, 0f));
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetTexture("_DetailMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_EnableFogOnTransparent", 1f);
            material.SetFloat("_ReceivesSSRTransparent", 0f);
            material.SetFloat("_TransparentWritingMotionVec", 0f);
            // Its sheen fades with it: kept specular would draw each clear corner of a puff.
            material.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetColor("_EmissiveColor", SmokeColour * SmokeGlow);
            material.SetColor("_EmissiveColorLDR", SmokeColour * SmokeGlow);
            material.SetFloat("_EmissiveExposureWeight", 0f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// White water, mist and foam (GashFx): a worked-out puff or drop as a see-through,
        /// matte, sea-white lit by the sky and the sun, fogged with the air, and glowing a
        /// little whatever the exposure, as spray lit through stays white; how strong each kind
        /// shows its own copy's alpha.
        /// </summary>
        private static Material Spray(string name, string map, float glow, string picture = "base")
        {
            Material material = Lit(name);
            material.SetTexture("_BaseColorMap", Map(map, picture));
            material.SetTextureScale("_BaseColorMap", Vector2.one);
            material.SetColor("_BaseColor", new Color(0.93f, 0.96f, 0.98f, 1f));
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetTexture("_DetailMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.1f);
            material.SetFloat("_EnableFogOnTransparent", 1f);
            material.SetFloat("_ReceivesSSRTransparent", 0f);
            material.SetFloat("_TransparentWritingMotionVec", 0f);
            material.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetColor("_EmissiveColor", new Color(glow, glow, glow, 1f));
            material.SetColor("_EmissiveColorLDR", new Color(glow, glow, glow, 1f));
            material.SetFloat("_EmissiveExposureWeight", 0f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A bonus's badge (LooseView): a see-through picture of no colour of its own under any
        /// light, giving off its picture the same on the screen whatever the exposure, as a sign
        /// is read; each kind's picture its own (BadgeRaster). The smoke's puff stands in for the
        /// picture here so the material keeps the keyword its emissive map is drawn by.
        /// </summary>
        private static Material Badge()
        {
            Material material = Lit("Badge");
            Texture2D stand = Map("smoke", "base");
            material.SetTexture("_BaseColorMap", stand);
            material.SetTextureScale("_BaseColorMap", Vector2.one);
            material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 1f));
            material.SetTexture("_EmissiveColorMap", stand);
            material.SetColor("_EmissiveColor", Color.white);
            material.SetColor("_EmissiveColorLDR", Color.white);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetFloat("_EmissiveExposureWeight", 0f);
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetTexture("_DetailMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_ReceivesSSRTransparent", 0f);
            material.SetFloat("_TransparentWritingMotionVec", 0f);
            material.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>How white spray glows on the screen whatever the exposure, as a share of white.</summary>
        private const float SprayGlow = 0.22f;

        /// <summary>How white a drop of thrown water glows: a drop is lit through, and at the mist's glow a burst read grey against the sky (#232).</summary>
        private const float DropGlow = 0.55f;

        /// <summary>
        /// How far from the eye the sun casts shadows, in metres: past it her decks and the sea
        /// are seen too small for a shadow map to resolve them, and every caster out there is a
        /// cost to the graphics card each frame. The capture's costs time it against 160 m.
        /// </summary>
        public const float SunShadowMetres = 80f;

        /// <summary>The decal of rust along her waterline: the scan's rust where its alpha has it, rough and matte.</summary>
        private static Material Rust()
        {
            string path = MaterialFolder + "/WaterlineRust.mat";
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Decal"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseColorMap", Map("waterline_rust", "base"));
            material.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f, 1f));
            material.SetFloat("_AffectAlbedo", 1f);
            material.SetFloat("_AffectSmoothness", 1f);
            material.SetFloat("_DecalSmoothness", 0.2f);
            material.SetFloat("_DecalMaskMapBlueScale", 1f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The look of the open air: a clear, cold day on the North Atlantic. A physically
        /// based sky lighting the scene as it changes, fair-weather cloud, the haze of the sea,
        /// exposure from the scene; the light bounced and mirrored off what is on the screen,
        /// shadows where things touch; and the film it is all seen through.
        /// </summary>
        private static VolumeProfile Profile()
        {
            VolumeProfile profile = Fresh(ProfilePath);

            VisualEnvironment environment = Add<VisualEnvironment>(profile);
            Set(environment.skyType, (int)SkyType.PhysicallyBased);
            Set(environment.skyAmbientMode, SkyAmbientMode.Dynamic);
            PhysicallyBasedSky sky = Add<PhysicallyBasedSky>(profile);
            Set(sky.groundTint, SeaFromAbove);

            VolumetricClouds clouds = Add<VolumetricClouds>(profile);
            clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            Set(clouds.enable, true);
            Set(clouds.bottomAltitude, 900f);
            Set(clouds.altitudeRange, 1400f);
            Set(clouds.shadows, true);
            Set(clouds.shadowOpacity, 0.6f);

            // The sky does not light what is inside her (MatchView.Inside): her lamps do, and
            // the sun down a hatch.
            IndirectLightingController indirect = Add<IndirectLightingController>(profile);
            Set(indirect.indirectDiffuseLightingMultiplier, IndoorSky);
            Set(indirect.indirectDiffuseLightingLayers, (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside);
            Set(indirect.reflectionLightingMultiplier, IndoorReflection);
            Set(indirect.reflectionLightingLayers, (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Inside);

            // The eye's own: metered over the whole view, never opened further than a bright
            // overcast needs nor closed past full sun on white paint.
            Exposure exposure = Add<Exposure>(profile);
            Set(exposure.mode, ExposureMode.AutomaticHistogram);
            Set(exposure.meteringMode, MeteringMode.CenterWeighted);
            Set(exposure.histogramPercentages, new Vector2(35f, 92f));
            Set(exposure.limitMin, 11.8f);
            Set(exposure.limitMax, 13.4f);
            Set(exposure.adaptationSpeedDarkToLight, 3.5f);
            Set(exposure.adaptationSpeedLightToDark, 2f);

            Fog fog = Add<Fog>(profile);
            Set(fog.enabled, true);
            Set(fog.meanFreePath, 9000f);
            Set(fog.baseHeight, 0f);
            Set(fog.maximumHeight, 400f);
            Set(fog.enableVolumetricFog, true);
            Set(fog.depthExtent, 96f);

            HDShadowSettings shadows = Add<HDShadowSettings>(profile);
            Set(shadows.maxShadowDistance, SunShadowMetres);
            Set(shadows.cascadeShadowSplitCount, 4);

            // Her rooms are seen from a few metres off: the first three cascades end at 4.8, 12.8
            // and 40 m, not 8, 24 and 48, so a deckhead's shadow is fine where an eye inside sees it;
            // the last runs on to SunShadowMetres.
            Set(shadows.cascadeShadowSplit0, 4.8f / SunShadowMetres);
            Set(shadows.cascadeShadowSplit1, 12.8f / SunShadowMetres);
            Set(shadows.cascadeShadowSplit2, 40f / SunShadowMetres);

            ContactShadows contact = Add<ContactShadows>(profile);
            Set(contact.enable, true);
            Set(contact.length, 0.12f);
            Set(contact.maxDistance, 60f);

            GlobalIllumination bounced = Add<GlobalIllumination>(profile);
            Set(bounced.enable, true);
            Set(bounced.fullResolutionSS, false);

            ScreenSpaceReflection mirrored = Add<ScreenSpaceReflection>(profile);
            Set(mirrored.enabled, true);
            Set(mirrored.enabledTransparent, true);
            Set(mirrored.usedAlgorithm, ScreenSpaceReflectionAlgorithm.PBRAccumulation);

            ScreenSpaceAmbientOcclusion occlusion = Add<ScreenSpaceAmbientOcclusion>(profile);
            Set(occlusion.intensity, 0.8f);
            Set(occlusion.radius, 1.2f);
            Set(occlusion.directLightingStrength, 0.15f);

            Tonemapping film = Add<Tonemapping>(profile);
            Set(film.mode, TonemappingMode.ACES);

            Bloom bloom = Add<Bloom>(profile);
            Set(bloom.threshold, 1f);
            Set(bloom.intensity, 0.08f);
            Set(bloom.scatter, 0.5f);

            WaterRendering water = Add<WaterRendering>(profile);
            Set(water.enable, true);

            EditorUtility.SetDirty(profile);

            // Skin scatters light under it by a profile HDRP must be told of here.
            Set(Add<DiffusionProfileList>(profile).diffusionProfiles, new[] { FigureAuthoring.Scatter() });
            return profile;
        }

        /// <summary>
        /// The look indoors, over the open air's as far as the eye is inside her (MatchView):
        /// the exposure of an eye used to lamplight, which opens as far as a lamp-lit room
        /// needs and no further closed than a room with the sun in it — so a hatch seen from
        /// below is bright and what is under it is not lost.
        /// </summary>
        private static VolumeProfile IndoorsProfile()
        {
            VolumeProfile profile = Fresh(IndoorsPath);
            Exposure exposure = Add<Exposure>(profile);
            Set(exposure.mode, ExposureMode.AutomaticHistogram);
            Set(exposure.meteringMode, MeteringMode.Average);
            Set(exposure.histogramPercentages, new Vector2(45f, 97f));
            Set(exposure.limitMin, 4.4f);
            Set(exposure.limitMax, 11.5f);
            Set(exposure.compensation, -0.3f);

            // An eye used to lamplight sees it less yellow than a film does, and a bare
            // filament's glare is a point, not a haze over the room.
            WhiteBalance balance = Add<WhiteBalance>(profile);
            Set(balance.temperature, -22f);
            Bloom bloom = Add<Bloom>(profile);
            Set(bloom.threshold, 1f);
            Set(bloom.intensity, 0f);

            // The air inside her sees as little of the sky as her faces do (IndoorSky). Lit by
            // the whole sky, the open air's haze stood between the eye and every wall of a room
            // — a few nits over its depth, which the eye opened for lamplight showed as a grey
            // blue fog filling every room gone dark.
            Fog fog = Add<Fog>(profile);
            Set(fog.globalLightProbeDimmer, IndoorSky);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>
        /// The dusk's look over the open air's while the match is played at dusk (SkyClock, which
        /// lowers the sun): an eye let open as far as a sunset's last light needs, so her lamps
        /// and her deck lights tell, and never past it, so the dusk stays one; and a haze lying
        /// low over the sea, its reach set for her length.
        /// </summary>
        private static VolumeProfile DuskProfile()
        {
            VolumeProfile profile = Fresh(DuskPath);
            Exposure exposure = Add<Exposure>(profile);
            Set(exposure.limitMin, 9f);
            Set(exposure.limitMax, 13.4f);
            Fog fog = Add<Fog>(profile);
            Set(fog.meanFreePath, (float)Dusk.HazeMetres);
            Set(fog.maximumHeight, 250f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>
        /// The look under the water in one of her cells, over indoors' while the eye is under it
        /// (EyeWater): a murk that leaves a wall UnderWaterMetres off half seen, everywhere at
        /// whatever height she has sunk to, its colour that of the water as her lamps light it
        /// (MatchView sets it); the light through it filtered toward green and dulled, and the
        /// eye held from opening wide on its dark (EyeWater.CellExposure, EyeWater.SeaExposure).
        /// </summary>
        private static VolumeProfile UnderWaterProfile()
        {
            VolumeProfile profile = Fresh(UnderWaterPath);
            Fog fog = Add<Fog>(profile);
            Set(fog.enabled, true);
            Set(fog.enableVolumetricFog, false);
            Set(fog.meanFreePath, UnderWaterMetres / Mathf.Log(2f));
            Set(fog.baseHeight, 2000f);
            Set(fog.maximumHeight, 4000f);
            Set(fog.colorMode, FogColorMode.ConstantColor);
            Set(fog.color, EyeWater.MainMurk);
            ColorAdjustments filter = Add<ColorAdjustments>(profile);
            Set(filter.colorFilter, EyeWater.Filter);
            Set(filter.saturation, EyeWater.Saturation);

            // The eye held from opening wide on the dark under the water (#280); EyeWater sets
            // how far, in her cells and under the sea.
            Exposure exposure = Add<Exposure>(profile);
            Set(exposure.mode, ExposureMode.AutomaticHistogram);
            Set(exposure.meteringMode, MeteringMode.Average);
            Set(exposure.histogramPercentages, new Vector2(40f, 95f));
            Set(exposure.limitMin, EyeWater.CellExposure);
            Set(exposure.limitMax, 13.4f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static VolumeProfile Fresh(string path)
        {
            AssetDatabase.DeleteAsset(path);
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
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

        /// <summary>
        /// What the look needs of the HDRP assets: the Water System and its exclusion in every
        /// one of them; and in the one the game runs on, reflections off the screen — for
        /// what is see-through too —, volumetric clouds, decals kept to a layer, and the sea
        /// worked out at its finest; and dynamic resolution, by which the graphics settings
        /// draw the 3D at their render scale (GraphicsLook), down to GraphicsQuality.ScaleMin.
        /// </summary>
        private static void TurnOn()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:HDRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                HDRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(path);
                SerializedObject fields = new SerializedObject(asset);
                fields.FindProperty("m_RenderPipelineSettings.supportWater").boolValue = true;
                fields.FindProperty("m_RenderPipelineSettings.supportWaterExclusion").boolValue = true;
                fields.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.enabled").boolValue = true;
                fields.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.minPercentage").floatValue =
                    GraphicsQuality.ScaleMin * 100f;
                fields.FindProperty("m_RenderPipelineSettings.dynamicResolutionSettings.maxPercentage").floatValue = 100f;
                fields.FindProperty("m_RenderPipelineSettings.hdShadowInitParams.maxShadowRequests").intValue = ShipLamps.ShadowRequests;
                if (path == FidelityPath)
                {
                    fields.FindProperty("m_RenderPipelineSettings.supportSSR").boolValue = true;
                    fields.FindProperty("m_RenderPipelineSettings.supportSSRTransparent").boolValue = true;
                    fields.FindProperty("m_RenderPipelineSettings.supportSSGI").boolValue = true;
                    fields.FindProperty("m_RenderPipelineSettings.supportVolumetricClouds").boolValue = true;
                    fields.FindProperty("m_RenderPipelineSettings.supportDecalLayers").boolValue = true;
                    fields.FindProperty("m_RenderPipelineSettings.supportWaterDecals").boolValue = true;
                    fields.FindProperty("m_RenderPipelineSettings.waterSimulationResolution").intValue = 256;
                }

                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }
    }
}
