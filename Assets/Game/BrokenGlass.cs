using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The glass the sinking can break (SH31; the Godot game's BrokenGlass): every porthole and
    /// window of hers that starts shut and can give way (SinkFailures) has its broken look set
    /// down apart over each of its fittings (PortFittings), and it is shown once the pose has
    /// the opening given way (ShipPose.Opened at 2) — the glass gone but for jagged shards round
    /// its rim, the dark of the bore where the pane was. On both faces of a window's wall and on
    /// her side as well as inside her, where the Godot game broke only the inside. The water
    /// pouring in through it is InnerPours'. Presentation only (D5): it reads the pose.
    /// </summary>
    public sealed class BrokenGlass
    {
        /// <summary>What ShipPose.Opened has for an opening given way: 1 is only leaking.</summary>
        public const int GivenWay = 2;

        private readonly IReadOnlyDictionary<string, GameObject> _panes;

        /// <summary>The openings shown broken, as the pose last shown had them.</summary>
        private readonly HashSet<string> _broken = new HashSet<string>();
        private readonly List<string> _mended = new List<string>();

        /// <summary>Over the broken looks of her panes by their openings' names (Fittings.Aparts), each hidden till shown.</summary>
        public BrokenGlass(IReadOnlyDictionary<string, GameObject> panes)
        {
            _panes = panes;
        }

        /// <summary>How many openings have a broken look, and how many are shown broken now.</summary>
        public int Count => _panes.Count;

        public int Broken => _staged ? _panes.Count : _broken.Count;

        /// <summary>Whether the sinking can break an opening's glass: a porthole or a window, shut as she is built, that can leak or give way.</summary>
        public static bool Breaks(ShipOpening opening)
        {
            return (opening.Kind == ShipOpening.OpeningKind.Porthole || opening.Kind == ShipOpening.OpeningKind.Window)
                && opening.Starts == ShipOpening.OpeningStart.Shut
                && opening.CanFail();
        }

        /// <summary>
        /// While set, every pane of hers that can break is shown broken whatever the pose has
        /// (CaptureRun's pictures of them); once let go, every pane is shown whole until the
        /// next pose shown.
        /// </summary>
        public bool Staged
        {
            get => _staged;
            set
            {
                if (value == _staged)
                {
                    return;
                }

                _staged = value;
                _broken.Clear();
                foreach (GameObject pane in _panes.Values)
                {
                    pane.SetActive(value);
                }
            }
        }

        private bool _staged;

        /// <summary>Whether an opening is shown broken now.</summary>
        public bool IsBroken(string opening)
        {
            return _broken.Contains(opening);
        }

        /// <summary>
        /// Shows each pane a pose has given way broken, and every other whole: a pose earlier
        /// than the last shown — a replay sought back — mends what it had not yet broken.
        /// </summary>
        public void Show(ShipPose pose)
        {
            if (_staged)
            {
                return;
            }

            _mended.Clear();
            foreach (string opening in _broken)
            {
                if (!(pose.Opened.TryGetValue(opening, out int failed) && failed >= GivenWay))
                {
                    _mended.Add(opening);
                }
            }

            foreach (string opening in _mended)
            {
                _broken.Remove(opening);
                _panes[opening].SetActive(false);
            }

            foreach (KeyValuePair<string, int> failed in pose.Opened)
            {
                if (failed.Value >= GivenWay && !_broken.Contains(failed.Key) && _panes.TryGetValue(failed.Key, out GameObject? pane))
                {
                    _broken.Add(failed.Key);
                    pane.SetActive(true);
                }
            }
        }
    }
}
