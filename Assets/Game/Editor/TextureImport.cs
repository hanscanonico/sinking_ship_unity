using UnityEditor;
using UnityEngine;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// How the maps of Assets/Art/Textures are imported, by the name tools/fetch_textures.py
    /// gives each: NAME_base is colour, NAME_normal a normal map, NAME_mask and NAME_detail
    /// plain numbers and not colour. All of them repeat, keep their mips, and are filtered
    /// along the eye's line — a deck is looked along, not down at.
    /// </summary>
    public sealed class TextureImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Art/Textures/";
        public const int Anisotropy = 8;

        public override uint GetVersion()
        {
            return 2;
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
            importer.anisoLevel = Anisotropy;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
