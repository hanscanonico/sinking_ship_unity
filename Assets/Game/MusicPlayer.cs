using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The menu's tune and the match's, each looping, crossfading as the game moves between
    /// them (the Godot game's MusicPlayer). It lives across the scene's loads, so the menu's
    /// tune carries on into a rematch's menu and fades into the match's rather than starting
    /// over. Not adaptive: the sea and the ship carry the drama.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        public const string Menu = "music/sailors_chant";
        public const string Match = "music/iridescent_deep";

        /// <summary>The match's tune sits under the sea and the brawl; the menu's has the room.</summary>
        public const float MenuDb = -8f;
        public const float MatchDb = -16f;
        public const float FadeSeconds = 1.5f;

        private static MusicPlayer? _playing;

        private readonly AudioSource[] _players = new AudioSource[2];
        private readonly float[] _targets = new float[2];
        private int _current;

        /// <summary>Plays a tune of a kit at a level, crossfading from the one playing; the same tune already playing carries on.</summary>
        public static void Play(SoundKit kit, string tune, float levelDb)
        {
            if (_playing == null)
            {
                GameObject made = new GameObject("Music");
                DontDestroyOnLoad(made);
                _playing = made.AddComponent<MusicPlayer>();
            }

            _playing.Fade(kit.Clip(tune), levelDb);
        }

        private void Awake()
        {
            for (int index = 0; index < _players.Length; index++)
            {
                AudioSource player = gameObject.AddComponent<AudioSource>();
                player.loop = true;
                player.playOnAwake = false;
                player.spatialBlend = 0f;
                player.volume = 0f;
                _players[index] = player;
            }
        }

        private void Fade(AudioClip? clip, float levelDb)
        {
            if (clip == null)
            {
                return;
            }

            AudioSource playing = _players[_current];
            if (playing.isPlaying && playing.clip == clip)
            {
                _targets[_current] = (float)AmbienceMix.DbToLinear(levelDb);
                return;
            }

            _targets[_current] = 0f;
            _current = 1 - _current;
            AudioSource next = _players[_current];
            next.clip = clip;
            next.volume = 0f;
            next.Play();
            _targets[_current] = (float)AmbienceMix.DbToLinear(levelDb);
        }

        private void Update()
        {
            for (int index = 0; index < _players.Length; index++)
            {
                AudioSource player = _players[index];
                if (!player.isPlaying)
                {
                    continue;
                }

                player.volume = Mathf.MoveTowards(player.volume, _targets[index] * GameSettings.Current.music, Time.unscaledDeltaTime / FadeSeconds);
                if (player.volume <= 0f && _targets[index] <= 0f)
                {
                    player.Stop();
                }
            }
        }
    }
}
