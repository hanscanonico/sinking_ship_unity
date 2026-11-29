using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// A tick when a control is pointed at or reached with the keys or the pad, and a click
    /// when it is pressed (the Godot game's UiSounds): every button, toggle and list of every
    /// screen of the scene's UI.
    /// </summary>
    public sealed class UiSounds : MonoBehaviour
    {
        public const string Select = "ui/select";
        public const string Click = "ui/click";
        public const float LevelDb = -10f;

        [SerializeField]
        private SoundKit kit = null!;

        private AudioSource? _voice;
        private AudioClip? _select;
        private AudioClip? _click;

        private void Start()
        {
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;
            _voice.volume = (float)AmbienceMix.DbToLinear(LevelDb);
            _select = kit.Clip(Select);
            _click = kit.Clip(Click);
            foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))
            {
                VisualElement root = document.rootVisualElement;
                root.Query<Button>().ForEach(button =>
                {
                    Hook(button);
                    button.clicked += () => Play(_click);
                });
                root.Query<Toggle>().ForEach(toggle =>
                {
                    Hook(toggle);
                    toggle.RegisterValueChangedCallback(_ => Play(_click));
                });
                root.Query<DropdownField>().ForEach(list =>
                {
                    Hook(list);
                    list.RegisterValueChangedCallback(_ => Play(_click));
                });
            }
        }

        private void Hook(VisualElement control)
        {
            control.RegisterCallback<PointerEnterEvent>(_ => Play(_select));
            control.RegisterCallback<FocusInEvent>(_ => Play(_select));
        }

        private void Play(AudioClip? clip)
        {
            if (_voice != null && clip != null)
            {
                _voice.PlayOneShot(clip, GameSettings.Current.effects);
            }
        }
    }
}
