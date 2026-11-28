using UnityEditor;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// How the models of Assets/Art/Models are imported, each the .fbx tools/export_model.py
    /// writes from its .blend: a metre a unit and Blender's axes turned into the vertices
    /// themselves, so a mesh is read as it lies with no node's scale or turn to apply; its
    /// normals as modelled, its tangents worked out; readable, since Fittings gathers the
    /// meshes it places into one at load; and nothing else of the file — no material (a part
    /// is drawn in the finish its name ends on, ModelKit), no rig, no camera, no light.
    /// </summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Art/Models/";

        public override uint GetVersion()
        {
            return 1;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshVertices = true;
            importer.optimizeMeshPolygons = true;
            importer.weldVertices = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.generateSecondaryUV = false;
        }
    }
}
