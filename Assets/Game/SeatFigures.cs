using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The seats as people: one figure a seat (SeatFigure), stood by MatchView where the two
    /// snapshots have the seat between them and posed from its two entries and nothing else
    /// (D5) — on its feet, in the air, in the sea, on all fours in a crawl space —, each
    /// dressed as its seat's look has it (FigureLook), a shove coming and the bonuses it has
    /// drawn on it (SeatCharge). And the figures a picture is staged with: people stood at
    /// places of hers in a move — holding a charge so full, wearing bonuses — for the capture
    /// sweep to shoot.
    /// </summary>
    public sealed class SeatFigures
    {
        /// <summary>
        /// A figure stood for a picture: where in ship space, facing where, in what move and how
        /// far through it; holding a charge so full (none under 0), going at a share of a
        /// charge's walk; wearing the bonuses of those kinds.
        /// </summary>
        public readonly struct Staged
        {
            public readonly Vec3 Feet;
            public readonly double FacingDeg;
            public readonly FigureMove Move;
            public readonly float Share;
            public readonly int Look;
            public readonly float Charge;
            public readonly float Moving;
            public readonly int[] Bonuses;

            public Staged(Vec3 feet, double facingDeg, FigureMove move, float share, int look, float charge = -1f, float moving = 0f, int[]? bonuses = null)
            {
                Feet = feet;
                FacingDeg = facingDeg;
                Move = move;
                Share = share;
                Look = look;
                Charge = charge;
                Moving = moving;
                Bonuses = bonuses ?? System.Array.Empty<int>();
            }

            /// <summary>The action its seat would be in: a charge held, else the shove's part its move draws.</summary>
            public PlayerState.PlayerAction Action => Charge >= 0f
                ? PlayerState.PlayerAction.Charge
                : Move == FigureMove.Windup ? PlayerState.PlayerAction.Windup
                : Move == FigureMove.Shove ? PlayerState.PlayerAction.Active
                : PlayerState.PlayerAction.Idle;
        }

        private readonly FigureKit _kit;
        private readonly BrawlRules _rules;
        private readonly IReadOnlyList<BonusKind> _kinds;
        private readonly Transform _parent;
        private readonly SeatFigure[] _seats;
        private readonly bool[] _aloft;
        private readonly float[] _landed;
        private readonly List<SeatFigure> _staged = new List<SeatFigure>();
        private readonly List<int> _stagedLooks = new List<int>();
        private readonly Material? _excluder;

        public SeatFigures(FigureKit kit, Transform parent, int seats, BrawlRules rules, IReadOnlyList<BonusKind> kinds, Material? excluder = null)
        {
            _kit = kit;
            _excluder = excluder;
            _rules = rules;
            _kinds = kinds;
            _parent = parent;
            _seats = new SeatFigure[seats];
            _aloft = new bool[seats];
            _landed = new float[seats];
            for (int seat = 0; seat < seats; seat++)
            {
                _seats[seat] = new SeatFigure(kit, new FigureLook(seat), parent, "Figure " + seat, seat, excluder);
                _landed[seat] = float.MaxValue;
            }
        }

        /// <summary>Draws a seat's figure, or not: one that is out, or the one looked out of, is not drawn.</summary>
        public void Hide(int seat)
        {
            _seats[seat].Shown(false);
        }

        /// <summary>
        /// A seat's figure with its feet at a place in the world, standing as given, on the
        /// rendering layers of where it is, in the move its entry between two snapshots has
        /// it in: crawling in a crawl space, the sea's face that far over a swimmer's feet.
        /// </summary>
        public void Show(
            int seat, Vector3 feet, Quaternion stands, uint layers, Dictionary<string, object> entry, bool crawling, float sea, float seconds, bool keepsSeaOff = false)
        {
            _seats[seat].KeepSeaOff(keepsSeaOff);
            Vec3 velocity = (Vec3)entry["vel"];
            float speed = (float)System.Math.Sqrt((velocity.X * velocity.X) + (velocity.Z * velocity.Z));
            FigureMove move = FigureMoves.Of(entry, speed, crawling);

            // A body that comes down on its feet gives at the knees for a moment before it stands or goes on.
            bool aloft = move == FigureMove.Jump || move == FigureMove.Fall;
            if (_aloft[seat] && !aloft && move == FigureMove.Idle)
            {
                _landed[seat] = 0f;
            }

            _aloft[seat] = aloft;
            if (move == FigureMove.Idle && _landed[seat] < FigureMoves.LandSeconds && speed < (float)FigureMoves.WalkFrom)
            {
                move = FigureMove.Land;
            }

            _landed[seat] = move == FigureMove.Land || move == FigureMove.Idle ? _landed[seat] + seconds : float.MaxValue;
            _seats[seat].Show(feet, stands, layers, move, speed, sea, seconds);
            PlayerState.PlayerAction action = ChargeLook.Action(entry);
            _seats[seat].Charge(
                action, (int)entry["charge"], ChargeLook.Filled(entry, _rules), ChargeLook.Moving(action, speed, _rules.ChargeWalk), seconds);
            _seats[seat].Wear((List<int>)entry["bonuses"], _kinds);
        }

        /// <summary>
        /// Stands figures for a picture at places of hers, under her node, each a still of a
        /// move; none, and the stage is cleared. within says whether a point of hers is inside her.
        /// </summary>
        public void Stage(Transform ship, IReadOnlyList<Staged> staged, System.Func<Vec3, bool> within, float sea, System.Func<Vec3, bool>? keepsSeaOff = null)
        {
            for (int at = 0; at < staged.Count; at++)
            {
                Staged one = staged[at];
                if (at < _staged.Count && _stagedLooks[at] != one.Look)
                {
                    _staged[at].Destroy();
                    _staged[at] = new SeatFigure(_kit, new FigureLook(one.Look), _parent, "Staged " + at, at, _excluder);
                    _stagedLooks[at] = one.Look;
                }
                else if (at >= _staged.Count)
                {
                    _staged.Add(new SeatFigure(_kit, new FigureLook(one.Look), _parent, "Staged " + at, at, _excluder));
                    _stagedLooks.Add(one.Look);
                }

                Quaternion stands = ship.rotation * Axes.Rotation(new Basis(Vec3.Up, -SimMath.DegToRad(one.FacingDeg)));
                bool inside = within(one.Feet + new Vec3(0.0, 0.9, 0.0));
                _staged[at].Pose(
                    ship.TransformPoint(Axes.Point(one.Feet)), stands, inside ? MatchView.Indoors : MatchView.OpenAir, one.Move, one.Share, sea);
                int full = Ticks.FromSeconds(_rules.ChargeFull);
                _staged[at].Charge(one.Action, one.Charge >= 0f ? full : 0, Mathf.Max(one.Charge, 0f), one.Moving, Time.deltaTime);
                _staged[at].Wear(one.Bonuses, _kinds);
                _staged[at].KeepSeaOff(keepsSeaOff != null && keepsSeaOff(one.Feet));
            }

            for (int at = staged.Count; at < _staged.Count; at++)
            {
                _staged[at].Shown(false);
            }
        }
    }
}
