using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// A document's own words in the language in use (Language), as the Godot game's Controls
    /// word themselves: every label's and button's text, every tooltip and every text field's
    /// placeholder as its .uxml writes them, kept in English the first time they are seen and
    /// looked up again each time the language changes. Only what the document had when it was
    /// remembered: what the code writes into it later is the code's to word.
    /// </summary>
    public sealed class UiWords
    {
        private readonly List<(TextElement Element, string Text)> _texts = new List<(TextElement, string)>();
        private readonly List<(VisualElement Element, string Tip)> _tips = new List<(VisualElement, string)>();
        private readonly List<(TextField Field, string Placeholder)> _placeholders = new List<(TextField, string)>();

        /// <summary>Remembers a document's words as they stand, in English, and words them in the language in use.</summary>
        public UiWords(VisualElement root)
        {
            root.Query<VisualElement>().ForEach(element =>
            {
                if ((element is Label || element is Button) && element is TextElement text && text.text.Length != 0)
                {
                    _texts.Add((text, text.text));
                }

                if (!string.IsNullOrEmpty(element.tooltip))
                {
                    _tips.Add((element, element.tooltip));
                }

                if (element is TextField field && !string.IsNullOrEmpty(field.textEdition.placeholder))
                {
                    _placeholders.Add((field, field.textEdition.placeholder));
                }
            });
            Reword();
        }

        /// <summary>Words everything remembered again, in the language in use.</summary>
        public void Reword()
        {
            foreach ((TextElement element, string text) in _texts)
            {
                element.text = Language.T(text);
            }

            foreach ((VisualElement element, string tip) in _tips)
            {
                element.tooltip = Language.T(tip);
            }

            foreach ((TextField field, string placeholder) in _placeholders)
            {
                field.textEdition.placeholder = Language.T(placeholder);
            }
        }
    }
}
