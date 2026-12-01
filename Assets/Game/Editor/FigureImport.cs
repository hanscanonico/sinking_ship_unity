using UnityEditor;
using UnityEngine;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// How the figures of Assets/Art/Figures are imported: a person as tools/export_figure.py
    /// writes it — a metre a unit, its rig made a humanoid from its own rest pose, a T-pose,
    /// so the moves of any other humanoid play on it; its material slots kept by name, which
    /// is how FigureAuthoring gives each its material — and the animation library, a humanoid
    /// of its own whose clips are kept in place: the sim owns where a body is, so nothing of
    /// a clip moves the figure's root, and what a clip does to the hips stays in its pose.
    /// </summary>
    public sealed class FigureImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Art/Figures/";

        /// <summary>The library's file: its clips are the only thing read of it.</summary>
        public const string Moves = Folder + "moves/";

        public override uint GetVersion()
        {
            return 3;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }

            ModelImporter importer = (ModelImporter)assetImporter;
            bool library = assetPath.StartsWith(Moves);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshVertices = true;
            importer.optimizeMeshPolygons = true;
            importer.weldVertices = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            // A figure's face takes its blend shapes (FigureLook.Faces); the library's moves have none.
            importer.importBlendShapes = !library;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.generateSecondaryUV = false;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.materialImportMode = library ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            if (library)
            {
                importer.motionNodeName = "Rig/root";
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }

            ModelImporter importer = (ModelImporter)assetImporter;
            bool library = assetPath.StartsWith(Moves);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                // A take is named RIG|MOVE by Blender; the game finds a clip by its move's name.
                int bar = clip.name.LastIndexOf('|');
                if (bar >= 0)
                {
                    clip.name = clip.name.Substring(bar + 1);
                }

                clip.loopTime = clip.name.EndsWith("_Loop") || clip.name == "Crawl" || clip.name == "Climb";
                clip.loopPose = false;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;

                // The person's own takes come out of the file facing away from the library's:
                // turned round, a shove lunges the way its seat faces, as a walk goes.
                clip.rotationOffset = library ? 0f : 180f;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }

            TextureImporter importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            importer.textureType = name.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = name.EndsWith("_base");
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            // Hair and brows are cut out by their alpha: a mip keeps as much of them as the map has.
            importer.mipMapsPreserveCoverage = importer.DoesSourceTextureHaveAlpha() && name.EndsWith("_base");
            importer.alphaTestReferenceValue = 0.4f;
        }
    }
}
