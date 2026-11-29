using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Every sound of Assets/Audio, each named by its path there without its extension
    /// ("steps/wood_0", "beds/sea"): the asset `make scene` writes (SceneAuthoring), so the
    /// game asks for a sound by the name SoundBank gives it.
    /// </summary>
    [CreateAssetMenu(menuName = "Sinking Ship/Sound Kit")]
    public sealed class SoundKit : ScriptableObject
    {
        [SerializeField]
        private string[] names = System.Array.Empty<string>();

        [SerializeField]
        private AudioClip[] clips = System.Array.Empty<AudioClip>();

        private Dictionary<string, AudioClip>? _byName;

        /// <summary>The sound of a name, or null when the kit has none.</summary>
        public AudioClip? Clip(string named)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, AudioClip>();
                for (int index = 0; index < names.Length && index < clips.Length; index++)
                {
                    _byName[names[index]] = clips[index];
                }
            }

            return _byName.TryGetValue(named, out AudioClip clip) ? clip : null;
        }

        /// <summary>Fills the kit: the editor's, as `make scene` writes it.</summary>
        public void Fill(string[] named, AudioClip[] sounds)
        {
            names = named;
            clips = sounds;
            _byName = null;
        }
    }
}
