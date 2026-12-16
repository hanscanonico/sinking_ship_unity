using System;
using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// Breaking (§5b.1, "Bending and breaking"; §5b.3, "Pieces"; SH33): the physics' last
    /// stage, over the pieces SinkStepper steps — a whole ship is one. A piece's bending at
    /// each of its weak spots (WeakSpot; HullGirder.ShareAt) is measured against the share of
    /// her strength the spot keeps, and at 1 a hinge starts there: the first spot to reach it,
    /// the most overloaded of those that reach it in one step. Over hinge_seconds the hinge
    /// loses all but hinge_keeps of that strength; overloaded still against what it keeps
    /// then, or once it is, the piece parts there into two, each its own stepper over its own
    /// cut of her structure (PieceStructure) — its own sections, cells, mass, attitude and
    /// bending check — carrying on from the piece's state: the same second, attitude and
    /// motion; each cell's water, a cell cut in two sharing it by the volume each half holds at
    /// its level; its air the same way; what had given way and what had fallen. The piece away
    /// from her generator is dark from then on: the break cuts the cables. The watertight walls
    /// the weak spot wrecks (WeakSpot.Wrecks) give way as she parts there. Never more than
    /// most_pieces pieces, none shorter than shortest_piece of her length (SeaPhysics, est.).
    /// Every threshold is a gap the bake lands a step on (Gaps), never a draw (D4). Only +, −,
    /// ×, ÷ on 64-bit floats run here (R21).
    /// </summary>
    public sealed class HullBreak
    {
        /// <summary>
        /// A share this close to 1, or a second this close to its time, has reached it: the
        /// bake's millimetre (SinkBake.Reached).
        /// </summary>
        public const double Reached = 1e-3;

        private readonly ShipStructure _structure;
        private readonly HitDamage _damage;
        private readonly SeaPhysics _sea;
        private readonly List<WeakSpot> _spots;

        /// <summary>Where her hull starts and ends along her, and the shortest a piece may be, in metres.</summary>
        private readonly Vec2 _ends;
        private readonly double _shortest;

        /// <summary>
        /// The breaking of a structure after the hit that did some damage under
        /// the sea, or null where she cannot break: the stage off, or no weak spot to part at,
        /// or nothing measuring her bending.
        /// </summary>
        public static HullBreak? Of(ShipStructure structure, HitDamage damage, SeaPhysics sea)
        {
            bool measured = sea.Attitude && sea.Failures && sea.Bending && structure.Strength != null;
            if (!sea.Breaking || !measured || structure.Strength!.Weak.Count == 0)
            {
                return null;
            }

            return new HullBreak(structure, damage, sea);
        }

        public HullBreak(ShipStructure structure, HitDamage damage, SeaPhysics sea)
        {
            _structure = structure;
            _damage = damage;
            _sea = sea;
            _spots = structure.Strength!.Weak;
            _ends = PieceStructure.SpanOf(structure);
            _shortest = sea.ShortestPiece * (_ends.Y - _ends.X);
        }

        /// <summary>Where her hull starts and ends along her: the whole ship's span.</summary>
        public Vec2 Ends()
        {
            return _ends;
        }

        /// <summary>Where along her a weak spot stands.</summary>
        public double At(int spot)
        {
            return _spots[spot].X;
        }

        /// <summary>
        /// How many gaps it adds after each piece's own (BakePiece.GapsOf): one per weak spot of
        /// hers, then the hinge's time and its hold.
        /// </summary>
        public int Count()
        {
            return _spots.Count + 2;
        }

        /// <summary>
        /// How far a state of a piece spanning a span while she is in
        /// so many pieces stands from each threshold of the break — per weak spot, its
        /// bending reaching the spot's strength, while no hinge is forming and the spot may part;
        /// then the hinge's time running out, in seconds; then, once it has, the bending reaching
        /// what the hinge keeps — under 0 past it, infinity for none to come, nor for a hinge that
        /// may not part. It measures the state's bending into it.
        /// </summary>
        public double[] Gaps(BakePiece piece, Vec2 span, FloodState at, int pieces)
        {
            HullGirder girder = piece.Stepper.Failures()!.Girder()!;
            girder.Measure(at);
            double[] found = new double[_spots.Count + 2];
            for (int spot = 0; spot < _spots.Count; spot++)
            {
                if (piece.Hinge == -1 && Parts(span, spot, pieces))
                {
                    found[spot] = 1.0 - SimMath.Abs(girder.ShareAt(_spots[spot].X, _spots[spot].Share));
                }
                else
                {
                    found[spot] = double.PositiveInfinity;
                }
            }

            if (piece.Hinge == -1 || !Parts(span, piece.Hinge, pieces))
            {
                found[_spots.Count] = double.PositiveInfinity;
                found[_spots.Count + 1] = double.PositiveInfinity;
                return found;
            }

            double left = _sea.HingeSeconds - (at.Seconds - piece.HingedAt);
            found[_spots.Count] = left;
            found[_spots.Count + 1] = left > Reached ? double.PositiveInfinity : 1.0 - HingeShare(girder, piece.Hinge);
            return found;
        }

        /// <summary>
        /// Follows a piece, spanning a span while she is in so many pieces, to
        /// its state now — its bending measured there (SinkFailures.Measure): starts a hinge at
        /// the weak spot first overloaded, the event added to the piece; or, its hinge run and
        /// still overloaded, gives the weak spot it parts at — while it may part there still
        /// (Parts): a hinge that would make one piece too many holds. -1 while it holds.
        /// </summary>
        public int Follow(BakePiece piece, Vec2 span, int pieces)
        {
            FloodState at = piece.State;
            HullGirder girder = piece.Stepper.Failures()!.Girder()!;
            if (piece.Hinge == -1)
            {
                double worst = 0.0;
                for (int spot = 0; spot < _spots.Count; spot++)
                {
                    if (!Parts(span, spot, pieces))
                    {
                        continue;
                    }

                    double share = girder.ShareAt(_spots[spot].X, _spots[spot].Share);
                    if (1.0 - SimMath.Abs(share) <= Reached && SimMath.Abs(share) > SimMath.Abs(worst))
                    {
                        worst = share;
                        piece.Hinge = spot;
                    }
                }

                if (piece.Hinge != -1)
                {
                    piece.HingedAt = at.Seconds;
                    SinkTimeline.Event hinging = new SinkTimeline.Event(
                        at.Seconds, SinkTimeline.EventKind.Hinging, _spots[piece.Hinge].Name, worst);
                    hinging.Lasts = _sea.HingeSeconds;
                    piece.Add(hinging);
                }

                return -1;
            }

            if (!Parts(span, piece.Hinge, pieces))
            {
                return -1;
            }

            if (_sea.HingeSeconds - (at.Seconds - piece.HingedAt) > Reached)
            {
                return -1;
            }

            return 1.0 - HingeShare(girder, piece.Hinge) <= Reached ? piece.Hinge : -1;
        }

        /// <summary>
        /// A piece, spanning a span, parted at the weak spot it hinged at: the piece
        /// aft of it, then the piece fore of it, numbered from an id on.
        /// The PARTED event goes to the piece; each wall the spot wrecks gives way in the
        /// piece that has it, its GAVE_WAY events that piece's, at the parting's second.
        /// </summary>
        public List<BakePiece> Split(BakePiece piece, Vec2 span, int aftId)
        {
            WeakSpot spot = _spots[piece.Hinge];
            SinkTimeline.Event parted = new SinkTimeline.Event(
                piece.State.Seconds,
                SinkTimeline.EventKind.Parted,
                spot.Name,
                HingeShare(piece.Stepper.Failures()!.Girder()!, piece.Hinge));
            piece.Add(parted);
            List<BakePiece> made = new List<BakePiece>();
            for (int side = 0; side < 2; side++)
            {
                double from = side == 0 ? span.X : spot.X;
                double to = side == 0 ? spot.X : span.Y;
                ShipStructure structure = PieceStructure.Cut(_structure, from, to);
                HitDamage damaged = PieceStructure.Damaged(_damage, structure, from, to);
                SinkStepper stepper;
                if (piece.Stepper is WatchedStepper watchedParent)
                {
                    // Watched as the piece it broke from was (FloodWatch).
                    WatchedStepper watched = new WatchedStepper(structure, damaged, _sea);
                    watched.Watch = watchedParent.Watch;
                    stepper = watched;
                }
                else
                {
                    stepper = new SinkStepper(structure, damaged, _sea);
                }

                FloodState state = Carried(piece, structure, stepper);
                List<int> wrecked = new List<int>();
                foreach (int index in Wrecked(structure, stepper, spot.Wrecks))
                {
                    if (state.Opened[index] < SinkFailures.GaveWay)
                    {
                        state.Opened[index] = SinkFailures.GaveWay;
                        wrecked.Add(index);
                    }
                }

                double[] more = new double[Count()];
                Array.Fill(more, double.PositiveInfinity);
                BakePiece child = new BakePiece(stepper, _sea, state, aftId + side, more);
                child.CarryNews(piece);
                List<string> names = stepper.OpeningNames();
                foreach (int index in wrecked)
                {
                    child.Add(new SinkTimeline.Event(state.Seconds, SinkTimeline.EventKind.GaveWay, names[index]));
                }

                made.Add(child);
            }

            return made;
        }

        /// <summary>
        /// Whether a weak spot may part a piece spanning a span while she is in
        /// so many pieces: one more is allowed, it stands inside the span, and neither
        /// part would be shorter than the shortest.
        /// </summary>
        private bool Parts(Vec2 span, int spot, int pieces)
        {
            double x = _spots[spot].X;
            return pieces < _sea.MostPieces && x - span.X >= _shortest && span.Y - x >= _shortest;
        }

        /// <summary>
        /// The bending at a weak spot measured last by a girder against what
        /// its hinge keeps of its strength.
        /// </summary>
        private double HingeShare(HullGirder girder, int spot)
        {
            return SimMath.Abs(girder.ShareAt(_spots[spot].X, _spots[spot].Share * _sea.HingeKeeps));
        }

        /// <summary>
        /// The state the piece of her of a structure stepped by a stepper starts in, from
        /// its parent's now: see the class's note.
        /// </summary>
        private FloodState Carried(BakePiece parent, ShipStructure structure, SinkStepper stepper)
        {
            FloodState before = parent.State;
            FloodState state = new FloodState();
            state.Seconds = before.Seconds;
            state.Steps = before.Steps;
            state.Sea = before.Sea;
            state.Rotation = (double[])before.Rotation.Clone();
            state.HeaveRate = before.HeaveRate;
            state.PitchRate = before.PitchRate;
            state.RollRate = before.RollRate;
            state.RollStiffness = before.RollStiffness;
            state.NextStep = before.NextStep;

            // The last cell of a name, as a Godot Dictionary written over keeps it.
            Dictionary<string, int> cells = new Dictionary<string, int>();
            for (int cell = 0; cell < before.Water.Length; cell++)
            {
                cells[parent.Stepper.CellName(cell)] = cell;
            }

            double[] up = Attitude.Up(before.Rotation);
            int count = structure.Cells.Count;
            state.Water = new double[count];
            state.Heads = new double[count];
            state.Air = new double[count];
            state.Shorted = new byte[count];
            state.Lit = new byte[count];
            for (int index = 0; index < count; index++)
            {
                FloodCell cell = structure.Cells[index];
                int from = cells[cell.Name];
                double head = before.Heads[from];
                double whole = parent.Stepper.VolumeAt(from, head);
                TiltedBox box = TiltedBox.Of(cell, _sea);
                double capacity = box.Capacity();
                box.Turn(up[0], up[1], up[2]);
                double water = whole > 0.0 ? before.Water[from] * box.Volume(head) / whole : 0.0;
                state.Water[index] = water;
                state.Heads[index] = head;
                double room = parent.Stepper.CapacityOf(from) - before.Water[from];
                double air = before.Air[from];
                state.Air[index] = air < 0.0 || room <= 0.0 ? air : air * (capacity - water) / room;
                state.Shorted[index] = before.Shorted[from];
                state.Lit[index] = before.Lit[from];
                state.SeaGiven += water;
            }

            List<string> names = parent.Stepper.OpeningNames();
            List<string> own = stepper.OpeningNames();
            state.Opened = new double[own.Count];
            for (int opening = 0; opening < own.Count; opening++)
            {
                int index = names.IndexOf(own[opening]);
                state.Opened[opening] = index != -1 ? before.Opened[index] : 0.0;
            }

            state.Moved = new double[state.Opened.Length];
            List<string> funnels = new List<string>();
            foreach (ShipFitting funnel in parent.Stepper.Failures()!.Funnels().Fittings())
            {
                funnels.Add(funnel.Name);
            }

            List<ShipFitting> standing = stepper.Failures()!.Funnels().Fittings();
            state.Fallen = new byte[standing.Count];
            for (int funnel = 0; funnel < standing.Count; funnel++)
            {
                state.Fallen[funnel] = before.Fallen[funnels.IndexOf(standing[funnel].Name)];
            }

            bool powered = stepper.Failures()!.Power().Generator() != null;
            bool spent = powered && _sea.PartingSpendsEmergency;
            state.Power = !powered || (spent && before.Power == (int)ShipPower.Power.Emergency) ? (int)ShipPower.Power.Dark : before.Power;
            state.Drowned = powered ? before.Drowned : false;
            state.Battery = spent ? 0.0 : powered ? before.Battery : -1.0;
            stepper.Pressures(state);
            for (int cell = 0; cell < state.Water.Length; cell++)
            {
                state.Heads[cell] = stepper.Head(cell, state.Water[cell]);
            }

            state.Above = stepper.Above(state);
            return state;
        }

        /// <summary>
        /// The indices among a stepper's openings of every panel of, and opening in, a wall
        /// of a structure named in some walls (SinkFailures.InWall), in their order.
        /// </summary>
        private static List<int> Wrecked(ShipStructure structure, SinkStepper stepper, List<string> walls)
        {
            List<int> found = new List<int>();
            if (walls.Count == 0)
            {
                return found;
            }

            List<ShipOpening> openings = new List<ShipOpening>(structure.Openings);
            openings.AddRange(SinkFailures.Panels(structure));
            Dictionary<string, ShipOpening> named = new Dictionary<string, ShipOpening>();
            foreach (ShipOpening opening in openings)
            {
                named[opening.Name] = opening;
            }

            List<string> names = stepper.OpeningNames();
            for (int index = 0; index < names.Count; index++)
            {
                if (!named.TryGetValue(names[index], out ShipOpening? opening))
                {
                    continue;
                }

                foreach (ShipWall wall in structure.Walls)
                {
                    if (walls.Contains(wall.Name) && SinkFailures.InWall(wall, opening))
                    {
                        found.Add(index);
                        break;
                    }
                }
            }

            return found;
        }
    }
}
