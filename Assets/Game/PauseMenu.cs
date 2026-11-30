using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The pause over an offline match (the Godot game's PauseMenu): while MatchLoop is
    /// Paused — Escape or Start — the match stands still under a scrim, with the controls
    /// of play, and resume, leave for the menu, or quit. Only what it shows: MatchLoop is
    /// what stops the match. Online it is the Godot game's OnlinePause: the match goes on
    /// under it, the seat standing still, and Leave match hangs up for the Online screen, the
    /// server handing the seat to a bot.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private VisualElement? _pause;
        private bool _shown;
        private UiWords? _words;
        private Label? _controls;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _pause = root.Q<VisualElement>("pause");
            root.Q<Button>("resume").clicked += Resume;
            root.Q<Button>("menu").clicked += () => loop.ToMenu();
            Button settings = root.Q<Button>("settings");
            settings.clicked += () => FindAnyObjectByType<SettingsMenu>()?.Open(() => settings.Focus());
            root.Q<Button>("quit").clicked += Quit;
            _words = new UiWords(root);
            _controls = root.Q<Label>("controls");
            Language.Changed += Reword;
            InputPrompts.Changed += Reword;
            Reword();
            _shown = false;
        }

        private void OnDisable()
        {
            Language.Changed -= Reword;
            InputPrompts.Changed -= Reword;
        }

        /// <summary>The pause said again in the language now in use.</summary>
        private void Reword()
        {
            _words?.Reword();
            if (_controls != null)
            {
                _controls.text = HudText.Controls() + "\n" + HudText.SwitchOnceOut();
            }
        }

        private void Update()
        {
            if (_pause == null)
            {
                return;
            }

            bool shown = loop.Paused && !loop.InMenu && view.Station == null;
            if (shown == _shown)
            {
                return;
            }

            _shown = shown;
            _pause.EnableInClassList("hidden", !shown);
            if (shown)
            {
                // Online nothing pauses: the match goes on under it, and Menu leaves the room (the Godot game's OnlinePause).
                bool online = loop.Online != null;
                _pause.Q<Label>(className: "plate-title").text = Language.T(online ? (loop.LocalSeat < 0 ? "Still watching" : "Still playing") : "Paused");
                _pause.Q<Button>("menu").text = Language.T(online ? "Leave match" : "Menu");
                _pause.Q<Button>("resume").Focus();
            }
        }

        private void Resume()
        {
            loop.Paused = false;
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
