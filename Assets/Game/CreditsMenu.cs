using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The credits (the Godot game's CreditsMenu): on a plate where the menu's stands, the
    /// game's name and its asset register — Assets/Art/SOURCES.md, carried into the build as
    /// a TextAsset — read as plain lines (CreditsText), scrolled with the wheel, the arrows or
    /// the stick. Back, or Escape, returns to the menu.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CreditsMenu : MonoBehaviour
    {
        public const string Name = "Last One Dry";

        [SerializeField]
        private TextAsset? register;

        private VisualElement? _root;
        private Action? _closed;
        private bool _filled;
        private UiWords? _words;

        public bool Shown { get; private set; }

        /// <summary>Shows the credits, the one that opened them told when they close.</summary>
        public void Open(Action closed)
        {
            _closed = closed;
            if (!_filled)
            {
                Fill();
            }

            _root!.RemoveFromClassList("hidden");
            Shown = true;
            _root.Q<ScrollView>("register").scrollOffset = Vector2.zero;
            _root.Q<Button>("back").Focus();
        }

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("credits");
            _root.Q<Button>("back").clicked += Close;
            _words = new UiWords(_root);
            Language.Changed += Reword;
        }

        private void OnDisable()
        {
            Language.Changed -= Reword;
        }

        /// <summary>The credits said again in the language now in use: the register itself is English, as its sources write it.</summary>
        private void Reword()
        {
            _words?.Reword();
            if (_filled)
            {
                _root!.Q<ScrollView>("register").Clear();
                Fill();
            }
        }

        private void Update()
        {
            if (Shown && LocalInputSource.BackPressed())
            {
                Close();
            }
        }

        private void Fill()
        {
            ScrollView lines = _root!.Q<ScrollView>("register");
            lines.Add(Line(CreditsText.Kind.Heading, Name));
            lines.Add(Line(
                CreditsText.Kind.Paragraph,
                Language.T("A brawl aboard a sinking steamer, made with Unity. Every texture, model, figure, sound and typeface in it, and where it came from:")));
            foreach (KeyValuePair<CreditsText.Kind, string> line in CreditsText.From(register != null ? register.text : string.Empty))
            {
                lines.Add(Line(line.Key, line.Value));
            }

            _filled = true;
        }

        private static Label Line(CreditsText.Kind kind, string text)
        {
            Label line = new Label(kind == CreditsText.Kind.Item ? "•  " + text : text);
            line.AddToClassList("credit");
            line.AddToClassList("credit-" + kind.ToString().ToLowerInvariant());
            return line;
        }

        private void Close()
        {
            if (!Shown)
            {
                return;
            }

            _root!.AddToClassList("hidden");
            Shown = false;
            Action? closed = _closed;
            _closed = null;
            closed?.Invoke();
        }
    }
}
