using UnityEditor;
using UnityEngine;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// How the sounds of Assets/Audio are imported. Decompressed on load, as Unity imports a
    /// sound, a long one was decoded whole on the main thread the first time it played and held
    /// whole after: the tunes and the beds, which start as her match does, were 0.4 s of her
    /// load's main thread (#312). So a tune of Assets/Audio/music is streamed, read and decoded
    /// a little at a time as it plays, and a bed of Assets/Audio/beds, looped from a point drawn
    /// at random, is held compressed and decoded as it plays. Every other sound is short, and
    /// imported as Unity imports it.
    /// </summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        public const string Music = "Assets/Audio/music/";

        public const string Beds = "Assets/Audio/beds/";

        public override uint GetVersion()
        {
            return 2;
        }

        private void OnPreprocessAudio()
        {
            bool music = assetPath.StartsWith(Music);
            if (!music && !assetPath.StartsWith(Beds))
            {
                return;
            }

            AudioImporter importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            importer.defaultSampleSettings = settings;
        }
    }
}
