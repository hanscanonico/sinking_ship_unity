using SinkingShip.Core.Net;

namespace SinkingShip.Game
{
    /// <summary>
    /// A room code's letters, a slot each (the Godot game's CodePicker, without its controls):
    /// only RoomCodec.CodeLetters go in, in upper case. Typed, a letter fills its slot and the
    /// focus moves on; Backspace empties a slot, or the one before it when it is empty already;
    /// a paste fills them all; turned, a slot's letter steps through the code letters, round
    /// from the last to the first, an empty slot starting at either end. Pure, so the edit-mode
    /// tests hold it to the Godot game's; CodePicker is what a player presses.
    /// </summary>
    public sealed class CodeSlots
    {
        /// <summary>What an empty slot holds.</summary>
        public const char Empty = '\0';

        private readonly char[] _letters = new char[RoomCodec.CodeLength];

        public int Count => _letters.Length;

        /// <summary>A slot's letter, or Empty.</summary>
        public char this[int index] => _letters[index];

        /// <summary>The letters filled in, in order: short of CodeLength while a slot is empty.</summary>
        public string Code
        {
            get
            {
                System.Text.StringBuilder code = new System.Text.StringBuilder();
                foreach (char letter in _letters)
                {
                    if (letter != Empty)
                    {
                        code.Append(letter);
                    }
                }

                return code.ToString();
            }
        }

        /// <summary>Fills the slots from a text's code letters, upper-cased, in order — the rest of it left out — and empties the slots past them.</summary>
        public void Set(string typed)
        {
            string letters = Letters(typed);
            for (int index = 0; index < _letters.Length; index++)
            {
                _letters[index] = index < letters.Length ? letters[index] : Empty;
            }
        }

        /// <summary>
        /// A character typed in a slot: a code letter in either case fills it, and the focus
        /// moves to the next slot (Count past the last); a letter of the alphabet that is no code
        /// letter, an I or an O, is taken and left out, the focus staying. -1 for anything else:
        /// not taken.
        /// </summary>
        public int Type(int index, char typed)
        {
            char upper = char.ToUpperInvariant(typed);
            if (upper < 'A' || upper > 'Z')
            {
                return -1;
            }

            if (RoomCodec.CodeLetters.IndexOf(upper) < 0)
            {
                return index;
            }

            _letters[index] = upper;
            return index + 1;
        }

        /// <summary>Empties a slot, or the one before it when it is empty already; the slot emptied, where the focus goes.</summary>
        public int Erase(int index)
        {
            int at = _letters[index] != Empty || index == 0 ? index : index - 1;
            _letters[at] = Empty;
            return at;
        }

        /// <summary>Turns a slot's letter so many places on through the code letters, round from the last to the first; an empty slot starts at either end.</summary>
        public void Turn(int index, int step)
        {
            string letters = RoomCodec.CodeLetters;
            int at = _letters[index] == Empty ? -1 : letters.IndexOf(_letters[index]);
            if (at < 0)
            {
                at = step > 0 ? 0 : letters.Length - 1;
            }
            else
            {
                at = (((at + step) % letters.Length) + letters.Length) % letters.Length;
            }

            _letters[index] = letters[at];
        }

        /// <summary>A text's code letters, upper case, at most CodeLength of them.</summary>
        public static string Letters(string typed)
        {
            System.Text.StringBuilder letters = new System.Text.StringBuilder();
            foreach (char letter in typed.ToUpperInvariant())
            {
                if (RoomCodec.CodeLetters.IndexOf(letter) >= 0 && letters.Length < RoomCodec.CodeLength)
                {
                    letters.Append(letter);
                }
            }

            return letters.ToString();
        }
    }
}
