using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SinkingShip.Game
{
    /// <summary>
    /// One key or one mouse button a key of play can be bound to (KeyBindings): a key by where
    /// it sits on the keyboard (the Input System's Key, as the Godot game's physical keycode),
    /// either shift, ctrl, alt or meta as the one key the Godot game's KEY_SHIFT and the like
    /// are, or a mouse button. A wheel's turn is no button, and a pad never binds here.
    /// </summary>
    public readonly struct KeyInput : IEquatable<KeyInput>
    {
        /// <summary>The Input System's IME-selected state, numbered among the keys but none (Key.IMESelected, obsolete by name).</summary>
        private const Key ImeSelected = (Key)111;

        /// <summary>The key, or Key.None for a mouse button.</summary>
        public readonly Key Key;

        /// <summary>The mouse button, when it is one.</summary>
        public readonly MouseButton Button;

        /// <summary>Whether it is a mouse button rather than a key.</summary>
        public readonly bool IsMouse;

        private KeyInput(Key key, MouseButton button, bool mouse)
        {
            Key = key;
            Button = button;
            IsMouse = mouse;
        }

        /// <summary>A key, either of a pair (the right shift) as its pair's one (the left's).</summary>
        public static KeyInput Of(Key key)
        {
            return new KeyInput(Paired(key), MouseButton.Left, false);
        }

        public static KeyInput Click(MouseButton button)
        {
            return new KeyInput(Key.None, button, true);
        }

        /// <summary>Whether a key can be a binding: a real key, none of the Input System's pseudo-keys.</summary>
        public static bool Bindable(Key key)
        {
            return key != Key.None && key != ImeSelected && Enum.IsDefined(typeof(Key), key);
        }

        /// <summary>Whether a mouse button can be a binding: one of the five a mouse has.</summary>
        public static bool Bindable(MouseButton button)
        {
            return Enum.IsDefined(typeof(MouseButton), button);
        }

        /// <summary>The left of a pair of shifts, ctrls, alts or metas for either; any other key itself.</summary>
        public static Key Paired(Key key)
        {
            return key switch
            {
                Key.RightShift => Key.LeftShift,
                Key.RightCtrl => Key.LeftCtrl,
                Key.RightAlt => Key.LeftAlt,
                Key.RightMeta => Key.LeftMeta,
                _ => key,
            };
        }

        public bool Equals(KeyInput other) => IsMouse == other.IsMouse && (IsMouse ? Button == other.Button : Key == other.Key);

        public override bool Equals(object? other) => other is KeyInput input && Equals(input);

        public override int GetHashCode() => IsMouse ? 1000 + (int)Button : (int)Key;

        public static bool operator ==(KeyInput a, KeyInput b) => a.Equals(b);

        public static bool operator !=(KeyInput a, KeyInput b) => !a.Equals(b);

        public override string ToString() => IsMouse ? "Mouse " + Button : Key.ToString();
    }
}
