using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// A room code entered with any hand (the Godot game's CodePicker, SH12): a button to each
    /// of the code's letters (CodeSlots). Typed, a letter fills the slot with the focus and moves
    /// on — past the last slot to what follows the row, the Join button — Backspace clears back,
    /// there too, and Ctrl+V pastes a code. With a pad or the mouse alone: pressing a slot takes
    /// it up, and up and down — the d-pad, the stick, the arrows or the wheel — turn its letter
    /// until it is pressed again, left (left and right take up the slot beside it) or let go
    /// with Back (Drop). With no slot taken up, left and right move between the slots and up
    /// and down leave the row, as anywhere on the screen.
    /// </summary>
    public sealed class CodePicker
    {
        /// <summary>The class a slot is drawn by, and the one a slot taken up wears besides.</summary>
        public const string SlotClass = "code-slot";
        public const string UpClass = "code-slot-up";

        private readonly CodeSlots _slots = new CodeSlots();
        private readonly Button[] _buttons;
        private readonly Button _after;
        private int _up = -1;
        private bool _enabled = true;

        /// <summary>The player changed the letters — typed, turned, erased or pasted; SetCode never says.</summary>
        public event Action? Edited;

        /// <summary>A row of slots made in a container, the focus going on to a button after the last.</summary>
        public CodePicker(VisualElement row, Button after)
        {
            _after = after;
            _buttons = new Button[_slots.Count];
            for (int index = 0; index < _slots.Count; index++)
            {
                int at = index;
                Button slot = new Button { name = "codeSlot" + index, text = string.Empty };
                slot.AddToClassList("button");
                slot.AddToClassList(SlotClass);
                slot.clicked += () => TakeUp(_up == at ? -1 : at);
                slot.RegisterCallback<KeyDownEvent>(typed => OnKey(at, typed), TrickleDown.TrickleDown);
                slot.RegisterCallback<NavigationMoveEvent>(moved => OnMove(at, moved), TrickleDown.TrickleDown);
                slot.RegisterCallback<WheelEvent>(wheel => OnWheel(at, wheel));
                slot.RegisterCallback<FocusOutEvent>(_ =>
                {
                    if (_up == at)
                    {
                        TakeUp(-1);
                    }
                });
                row.Add(slot);
                _buttons[index] = slot;
            }

            after.RegisterCallback<KeyDownEvent>(OnAfterKey, TrickleDown.TrickleDown);
        }

        /// <summary>The letters filled in, in order: short of the code's length while a slot is empty.</summary>
        public string Code => _slots.Code;

        /// <summary>Whether a slot is taken up, its letter turning.</summary>
        public bool TakenUp => _up >= 0;

        public Button First => _buttons[0];

        /// <summary>Fills the slots from a text's code letters, saying nothing (Edited).</summary>
        public void SetCode(string typed)
        {
            _slots.Set(typed);
            Show();
        }

        /// <summary>Whether the slots take presses: not while a session connects.</summary>
        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (!enabled)
            {
                TakeUp(-1);
            }

            foreach (Button slot in _buttons)
            {
                slot.SetEnabled(enabled);
            }
        }

        /// <summary>Lets go of the slot taken up — Back's, before it leaves the screen —; whether one was.</summary>
        public bool Drop()
        {
            if (_up < 0)
            {
                return false;
            }

            TakeUp(-1);
            return true;
        }

        private void OnKey(int index, KeyDownEvent typed)
        {
            if (!_enabled)
            {
                return;
            }

            string before = _slots.Code;
            if ((typed.ctrlKey || typed.commandKey) && typed.keyCode == KeyCode.V)
            {
                _slots.Set(GUIUtility.systemCopyBuffer ?? string.Empty);
                Focus(_slots.Code.Length);
            }
            else if (typed.keyCode == KeyCode.Backspace)
            {
                Focus(_slots.Erase(index));
            }
            else if (typed.ctrlKey || typed.commandKey || typed.character == '\0')
            {
                return;
            }
            else
            {
                int next = _slots.Type(index, typed.character);
                if (next < 0)
                {
                    return;
                }

                Focus(next);
            }

            typed.StopPropagation();
            Said(before);
        }

        private void OnAfterKey(KeyDownEvent typed)
        {
            if (!_enabled || typed.keyCode != KeyCode.Backspace)
            {
                return;
            }

            string before = _slots.Code;
            Focus(_slots.Erase(_slots.Count - 1));
            typed.StopPropagation();
            Said(before);
        }

        private void OnMove(int index, NavigationMoveEvent moved)
        {
            if (_up != index)
            {
                return;
            }

            string before = _slots.Code;
            switch (moved.direction)
            {
                case NavigationMoveEvent.Direction.Up:
                    _slots.Turn(index, 1);
                    break;
                case NavigationMoveEvent.Direction.Down:
                    _slots.Turn(index, -1);
                    break;
                case NavigationMoveEvent.Direction.Left:
                    TakeUpBeside(index - 1);
                    break;
                case NavigationMoveEvent.Direction.Right:
                    TakeUpBeside(index + 1);
                    break;
                default:
                    return;
            }

            moved.StopPropagation();
            Said(before);
        }

        private void OnWheel(int index, WheelEvent wheel)
        {
            if (!_enabled || wheel.delta.y == 0f)
            {
                return;
            }

            string before = _slots.Code;
            _slots.Turn(index, wheel.delta.y < 0f ? 1 : -1);
            wheel.StopPropagation();
            Said(before);
        }

        /// <summary>The focus, and the taking up, to the slot beside, when there is one.</summary>
        private void TakeUpBeside(int index)
        {
            if (index < 0 || index >= _buttons.Length)
            {
                return;
            }

            _up = -1;
            _buttons[index].Focus();
            TakeUp(index);
        }

        private void TakeUp(int index)
        {
            _up = _enabled ? index : -1;
            for (int each = 0; each < _buttons.Length; each++)
            {
                _buttons[each].EnableInClassList(UpClass, each == _up);
            }
        }

        /// <summary>The focus to a slot, or past the last to the button after the row.</summary>
        private void Focus(int index)
        {
            if (index < _buttons.Length)
            {
                _buttons[index].Focus();
            }
            else
            {
                _after.Focus();
            }
        }

        private void Said(string before)
        {
            Show();
            if (_slots.Code != before)
            {
                Edited?.Invoke();
            }
        }

        private void Show()
        {
            for (int index = 0; index < _buttons.Length; index++)
            {
                char letter = _slots[index];
                _buttons[index].text = letter == CodeSlots.Empty ? string.Empty : letter.ToString();
            }
        }
    }
}
