using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// A choice of the menu shown whole, a tile to each of its names (the Rust game's fleet,
    /// its PR 6): every ship of the fleet, or every bot tier, each one click from any other,
    /// the one picked in boot red. Only the picked tile takes the focus, so the keys' and a
    /// pad's up and down pass the whole choice in one stop, while left and right step the pick
    /// and the focus follows it. Its tiles are Buttons, so a play driver's click presses them
    /// by their words.
    /// </summary>
    public sealed class TilePicker
    {
        /// <summary>The class a tile wears, and the picked one besides.</summary>
        public const string Tile = "tile";
        public const string On = "tile-on";

        private readonly VisualElement _holder;
        private readonly List<string> _names = new List<string>();
        private readonly List<Button> _tiles = new List<Button>();

        /// <summary>Which of its names is picked; -1 while it offers none.</summary>
        public int Index { get; private set; } = -1;

        /// <summary>The name picked, as the data has it; empty while none is.</summary>
        public string Value => Index >= 0 && Index < _names.Count ? _names[Index] : string.Empty;

        /// <summary>A pick the player made (a click, or a step of left or right); never one Offer sets.</summary>
        public event Action? Picked;

        public TilePicker(VisualElement holder)
        {
            _holder = holder;
        }

        /// <summary>A tile to each name out of the data, said as a list shows it (MenuText.Shown), one picked.</summary>
        public void Offer(IReadOnlyList<string> names, int picked)
        {
            _holder.Clear();
            _names.Clear();
            _tiles.Clear();
            for (int at = 0; at < names.Count; at++)
            {
                int index = at;
                Button tile = new Button(() => Pick(index, true)) { text = MenuText.Shown(names[at]) };
                tile.AddToClassList("button");
                tile.AddToClassList(Tile);
                tile.RegisterCallback<NavigationMoveEvent>(Step);
                _holder.Add(tile);
                _names.Add(names[at]);
                _tiles.Add(tile);
            }

            Pick(picked, false);
        }

        /// <summary>Every tile said again in the language now in use, the pick kept.</summary>
        public void Reword()
        {
            for (int at = 0; at < _tiles.Count; at++)
            {
                _tiles[at].text = MenuText.Shown(_names[at]);
            }
        }

        /// <summary>The focus on the picked tile.</summary>
        public void Focus()
        {
            if (Index >= 0)
            {
                _tiles[Index].Focus();
            }
        }

        /// <summary>The tile at an index picked (held to the names), told as the player's own where it was; the focus goes with it if a tile had it.</summary>
        public void Pick(int index, bool told)
        {
            if (_names.Count == 0)
            {
                Index = -1;
                return;
            }

            int was = Index;
            bool focused = was >= 0 && was < _tiles.Count && _tiles[was].focusController?.focusedElement == _tiles[was];
            Index = Math.Max(0, Math.Min(_names.Count - 1, index));
            for (int at = 0; at < _tiles.Count; at++)
            {
                _tiles[at].EnableInClassList(On, at == Index);
                _tiles[at].focusable = at == Index;
            }

            if (focused)
            {
                _tiles[Index].Focus();
            }

            if (told && Index != was)
            {
                Picked?.Invoke();
            }
        }

        /// <summary>Left or right on the picked tile steps the pick, the focus with it; up and down go on to the next of the menu.</summary>
        private void Step(NavigationMoveEvent move)
        {
            int by = move.direction == NavigationMoveEvent.Direction.Left ? -1
                : move.direction == NavigationMoveEvent.Direction.Right ? 1 : 0;
            if (by == 0)
            {
                return;
            }

            Pick(Index + by, true);
            _tiles[Index].Focus();
            _holder.focusController?.IgnoreEvent(move);
            move.StopPropagation();
        }
    }
}
