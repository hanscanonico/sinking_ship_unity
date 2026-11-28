using System;
using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// Where the ship stands in the world at one tick, and the water in and around her, as
    /// SinkSchedule answers it. The sea outside is the world plane y = 0; the water inside
    /// her is each cell's own, level with the world at its own height (D7). Transform
    /// takes a ship-local point to the world; a point is wet below the water it
    /// is in — its cell's, or the sea's outside every cell.
    ///
    /// A value: nothing changes a pose once SinkSchedule has handed it out. The schedule
    /// builds a tick's pose once and hands that one to everyone who asks for the tick
    /// (SinkSchedule.PoseAt) — the sim, the planners, the display — so a reader that wants
    /// other values makes a pose of its own (Pieces, Faces), never edits the one it holds.
    /// </summary>
    public sealed class ShipPose
    {
        public double Sink;
        public double TrimDeg;
        public double HeelDeg;
        public Transform3D Transform;

        /// <summary>
        /// Per cell of Cells, in her cells' order, the world height its water stands
        /// at — over its ceiling once it is full, as the push of the water behind it does
        /// (§5b.1). Empty for a ship without cells or an authored fixture: inside her the water
        /// is then the sea's.
        /// </summary>
        public double[] Levels = Array.Empty<double>();

        /// <summary>
        /// Per cell, as Levels is, the pressure of the air trapped in it — its pocket
        /// (SinkAir) — in metres of sea over nothing, or 0 where its air is free. Empty where
        /// Levels is.
        /// </summary>
        public double[] Pockets = Array.Empty<double>();
        public CellMap? Cells;

        /// <summary>
        /// Per cell, as Levels is, what lights it (ShipPower.Power): 2 her generator,
        /// 1 her emergency power, 0 nothing — dark. Empty where Levels is: lit
        /// throughout, as before the physics (SH31).
        /// </summary>
        public byte[] Lit = Array.Empty<byte>();

        /// <summary>
        /// How fast water passes each opening the physics moves it through at this tick, in m³ a
        /// second, either way, as the bake found it (SinkTimeline.Flow), in the order of
        /// Passages, their names — the whole ship's, every piece's pose sharing them.
        /// Empty before the hit and without a physical sinking: a pour is then read off the water
        /// either side of it. Presentation reads it, and the match the currents it drives
        /// (Currents, #616); never in a snapshot or the digest, as it is the timeline's, which the
        /// match already has (D5, D11).
        /// </summary>
        public List<string> Passages = new List<string>();
        public double[] Flows = Array.Empty<double>();

        /// <summary>
        /// The watertight doors the ship is shutting or has shut, by name: how far shut, 0…1.
        /// A door not here stands open.
        /// </summary>
        public Dictionary<string, double> DoorsShut = new Dictionary<string, double>();

        /// <summary>
        /// What has failed (SinkFailures), by name — an opening, or a watertight wall's panel:
        /// 1 leaking, 2 given way, for good. One not here holds as it was built.
        /// </summary>
        public Dictionary<string, int> Opened = new Dictionary<string, int>();

        /// <summary>
        /// Her funnels' falls (FunnelFall) by this tick: those warned of — creaking, falling or
        /// down — never one still to come (D10); and of them those that have landed, lying where
        /// they fell (FallenFunnels).
        /// </summary>
        public List<FunnelFall> Falls = new List<FunnelFall>();
        public List<FunnelFall> Felled = new List<FunnelFall>();

        /// <summary>
        /// What an authored fixture's events have done by this tick, and what they telegraph
        /// now — derived from (scenario, tick) like the rest of the pose, never stored (D5).
        /// The platforms, by name, that have collapsed: no longer surfaces.
        /// </summary>
        public List<string> Collapsed = new List<string>();

        /// <summary>The platforms, by name, whose collapse is telegraphed now: standing, not for long.</summary>
        public List<string> Collapsing = new List<string>();

        /// <summary>The layout's railings, by index, that have failed.</summary>
        public List<int> BrokenRailings = new List<int>();

        /// <summary>The heel the lurch telegraphed now will swing by, signed as HeelDeg; 0 for none.</summary>
        public double LurchWarning;

        /// <summary>
        /// The heel the lurch under way swings by at its height, signed; 0 for none. Its
        /// part of the swing is already in HeelDeg.
        /// </summary>
        public double Lurch;

        /// <summary>
        /// A hull that breaks (SH33): per piece of her (SinkTimeline.Spans) its own pose — where
        /// it stands in the world, its own cells' water and air; this pose itself the whole
        /// ship's, the first — and the pieces she is in at this tick, aft to fore. Empty, and
        /// the whole ship alone, for a hull that never breaks.
        /// </summary>
        public List<ShipPose> Pieces = new List<ShipPose>();
        public int[] Standing = { 0 };

        /// <summary>
        /// Where each cell's first water has run to (WaterFronts, #642): per cell, 1 while it is
        /// spreading — beyond every one of its fronts its floor holds no water (Reached) — and per
        /// front how far it has run, -1 before it starts; empty, with no fronts, while no cell is
        /// spreading; and the cells spreading, ascending. Of the timeline, never in a snapshot or
        /// the digest (D5). FrontFrame takes this pose's points to the ship space the fronts are
        /// in (Faces.Framed).
        /// </summary>
        public WaterFronts? Fronts;
        public byte[] Spreading = Array.Empty<byte>();
        public List<int> SpreadCells = new List<int>();
        public double[] Reaches = Array.Empty<double>();
        public Basis FrontFrame = Basis.Identity;

        /// <summary>The highest water, worked out on first asking (HighestWater).</summary>
        private double _highest = double.NaN;

        public ShipPose(double poseSink, double poseTrimDeg, double poseHeelDeg, Transform3D shipToWorld)
        {
            Sink = poseSink;
            TrimDeg = poseTrimDeg;
            HeelDeg = poseHeelDeg;
            Transform = shipToWorld;
        }

        /// <summary>The pose of a piece of her: this one, while she is whole.</summary>
        public ShipPose OfPiece(int piece)
        {
            return Pieces.Count == 0 ? this : Pieces[piece];
        }

        /// <summary>
        /// Hands every piece's pose what is the whole ship's at this tick: what has failed and
        /// fallen, the doors shut, the platforms collapsed and collapsing, the railings failed —
        /// numbered as her layout numbers them, which a piece's own layout does not
        /// (Pieces.Honour) — and the lurch.
        /// </summary>
        public void ShareWithPieces()
        {
            foreach (ShipPose piece in Pieces)
            {
                if (ReferenceEquals(piece, this))
                {
                    continue;
                }

                piece.DoorsShut = DoorsShut;
                piece.Opened = Opened;
                piece.Falls = Falls;
                piece.Felled = Felled;
                piece.Collapsed = Collapsed;
                piece.Collapsing = Collapsing;
                piece.BrokenRailings = BrokenRailings;
                piece.LurchWarning = LurchWarning;
                piece.Lurch = Lurch;
                piece.Standing = Standing;
                piece.Passages = Passages;
                piece.Flows = Flows;
            }
        }

        /// <summary>Hands a pose of a reader's own, made from this one, where the fronts stand.</summary>
        public void ShareFronts(ShipPose made)
        {
            made.Fronts = Fronts;
            made.Spreading = Spreading;
            made.SpreadCells = SpreadCells;
            made.Reaches = Reaches;
            made.FrontFrame = FrontFrame;
        }

        /// <summary>
        /// Whether the water of a cell has run to a point's x/z: true but while the cell is
        /// spreading and the point lies beyond every one of its fronts (WaterFronts).
        /// </summary>
        public bool Reached(int cell, Vec3 shipPoint)
        {
            if (Spreading.Length == 0 || Spreading[cell] == 0)
            {
                return true;
            }

            Vec3 at = FrontFrame * shipPoint;
            return Fronts!.Within(cell, at.X, at.Z, Reaches);
        }

        public double WorldHeight(Vec3 shipPoint)
        {
            return (Transform * shipPoint).Y;
        }

        /// <summary>
        /// The cell a point lies in, or CellMap.None outside her — or for a pose that keeps no
        /// cells.
        /// </summary>
        public int CellAt(Vec3 shipPoint)
        {
            if (Levels.Length == 0)
            {
                return CellMap.None;
            }

            return Cells!.CellAt(shipPoint);
        }

        /// <summary>The highest any water in or around her stands in the world: no point over it is wet.</summary>
        public double HighestWater()
        {
            if (double.IsNaN(_highest))
            {
                _highest = 0.0;
                foreach (double level in Levels)
                {
                    _highest = SimMath.Max(_highest, level);
                }
            }

            return _highest;
        }

        /// <summary>
        /// Whether a point is in trapped air: over the water of a cell whose air is a pocket
        /// (Q22: a head there is in a pocket, and the cold comes slower). The helper behind
        /// Surfaces' answers on the water, as WaterLevel is (D13).
        /// </summary>
        public bool InPocket(Vec3 shipPoint)
        {
            int cell = CellAt(shipPoint);
            if (cell == CellMap.None || Pockets.Length == 0 || Pockets[cell] <= 0.0)
            {
                return false;
            }

            return WorldHeight(shipPoint) > Levels[cell];
        }

        /// <summary>
        /// What lights a point (ShipPower.Power): its cell's lamps' power, or — outside her, on
        /// her open decks — the sky's, as her generator's.
        /// </summary>
        public int LitAt(Vec3 shipPoint)
        {
            int cell = CellAt(shipPoint);
            if (cell == CellMap.None || Lit.Length == 0)
            {
                return (int)ShipPower.Power.Main;
            }

            return Lit[cell];
        }

        /// <summary>The world height of the water a point is in: its cell's, or the sea's.</summary>
        public double WaterLevel(Vec3 shipPoint)
        {
            int cell = CellAt(shipPoint);
            return cell == CellMap.None ? 0.0 : Levels[cell];
        }

        /// <summary>
        /// The ship-local height the water a point is in stands at over its x/z: a point there
        /// is wet below it — its cell's floor where that cell's first water has not yet run to
        /// it (Reached). Its free surface: in a cell that is full, the surface over its ceiling
        /// — the water of the cell over it, so a swimmer under a flooded hold's open top rises
        /// into the pocket over it (SH29) — or the sea's, where no cell is. Never under the
        /// ceiling of a full cell it is over, though: where the cell over that one is dry at
        /// this x/z — its water standing lower than its own floor here, as a trimmed ship's
        /// does at her high end — or the sea stands lower than her topmost cell's ceiling, the
        /// water tops at that ceiling. An answer at every attitude, for the sea outside her and
        /// the water in each of her cells alike.
        /// </summary>
        public double WaterHeight(Vec3 shipPoint)
        {
            Vec3 at = shipPoint;
            int cell = CellAt(at);

            // The ceiling of the last full cell walked up through: -INF before any, which
            // leaves every answer as it is.
            double fullTo = double.NegativeInfinity;
            while (cell != CellMap.None)
            {
                at = at.WithY(Cells!.CeilingOf(cell));
                if (Levels[cell] < WorldHeight(at))
                {
                    if (!Reached(cell, shipPoint))
                    {
                        return SimMath.Max(Cells.FloorOf(cell), fullTo);
                    }

                    return SimMath.Max(HeightOf(Levels[cell], shipPoint), fullTo);
                }

                fullTo = at.Y;
                cell = Cells.CellAt(at);
            }

            return SimMath.Max(HeightOf(0.0, shipPoint), fullTo);
        }

        /// <summary>
        /// The ship-local height over a point's x/z of water standing at a world height — a
        /// cell's from Levels, or the sea's 0.
        /// </summary>
        public double HeightOf(double level, Vec3 shipPoint)
        {
            Basis basis = Transform.Basis;
            double x = shipPoint.X;
            double z = shipPoint.Z;
            return -((basis.X.Y * x) + (basis.Z.Y * z) + Transform.Origin.Y - level) / basis.Y.Y;
        }

        /// <summary>
        /// How far a point stands above the water under it, in world metres — its cell's, or,
        /// while that cell holds none, the water of the cell under its floor, and so on down to
        /// the sea outside her; below 0, under water. What a body sees coming for the floor it
        /// stands on.
        /// </summary>
        public double AboveWater(Vec3 shipPoint)
        {
            Vec3 under = shipPoint;
            int cell = CellAt(under);
            while (cell != CellMap.None)
            {
                under = under.WithY(Cells!.FloorOf(cell));
                if (Levels[cell] > WorldHeight(under) + CellMap.Dry)
                {
                    return WorldHeight(shipPoint) - Levels[cell];
                }

                under = under.WithY(under.Y - CellMap.Dry);
                cell = Cells.CellAt(under);
            }

            return WorldHeight(shipPoint);
        }

        /// <summary>
        /// How far a point stands above the water there is in her now, in world metres: its
        /// cell's, or, while that cell holds none, the water of the first cell under it that
        /// holds some — infinity while every cell down to her hull is dry, the sea outside her
        /// not yet in her. Outside every cell, the sea's, as AboveWater. What a bot weighs a room
        /// by before it goes in (BotBonuses), where AboveWater is what is coming for the floor.
        /// </summary>
        public double AboveWaterHeld(Vec3 shipPoint)
        {
            Vec3 under = shipPoint;
            int cell = CellAt(under);
            if (cell == CellMap.None)
            {
                return WorldHeight(shipPoint);
            }

            while (cell != CellMap.None)
            {
                under = under.WithY(Cells!.FloorOf(cell));
                if (Levels[cell] > WorldHeight(under) + CellMap.Dry)
                {
                    return WorldHeight(shipPoint) - Levels[cell];
                }

                under = under.WithY(under.Y - CellMap.Dry);
                cell = Cells.CellAt(under);
            }

            return double.PositiveInfinity;
        }

        /// <summary>
        /// AboveWater() of a point so high up in the world (WorldHeight), every height it reads
        /// found already (StillPoints): the cells under it down to the sea are cellsDown from
        /// one place to another (CellMap.CellsUnder), and the points of their floors under it as
        /// this pose sets them in the world floorsUp.
        /// </summary>
        public double AboveWaterSeen(double height, IReadOnlyList<int> cellsDown, IReadOnlyList<Vec3> floorsUp, int from, int to)
        {
            if (Levels.Length == 0)
            {
                return height;
            }

            for (int at = from; at < to; at++)
            {
                int cell = cellsDown[at];
                if (Levels[cell] > floorsUp[at].Y + CellMap.Dry)
                {
                    return height - Levels[cell];
                }
            }

            return height;
        }

        /// <summary>
        /// Whether a point, so high up in the world (WorldHeight) in a cell of this pose's
        /// CellMap (CellMap.CellAt), is below the water there — its cell's, or the sea's outside
        /// her — that cell holding more than CellMap.Dry over its floor: a dry cell's water
        /// stands at its floor, and a point on it is not wet by its height's last bit — nor
        /// beyond every front of a cell its water is still running out over (Reached). The
        /// helper behind Surfaces.Wet (D13), for a point whose height and cell are found already.
        /// </summary>
        public bool WetAt(Vec3 shipPoint, double height, int mapCell)
        {
            if (height >= HighestWater())
            {
                return false;
            }

            // A pose that keeps no cells has her inside the sea's water, as CellAt says.
            int cell = Levels.Length == 0 ? CellMap.None : mapCell;
            double level = cell == CellMap.None ? 0.0 : Levels[cell];
            if (height >= level)
            {
                return false;
            }

            if (cell == CellMap.None)
            {
                return true;
            }

            return level > WorldHeight(new Vec3(shipPoint.X, Cells!.FloorOf(cell), shipPoint.Z)) + CellMap.Dry
                && Reached(cell, shipPoint);
        }

        /// <summary>
        /// The world's downward pull of a strength, in ship space: its x/z part is the deck's
        /// downhill, whichever way the ship leans.
        /// </summary>
        public Vec3 ShipGravity(double strength)
        {
            return Transform.Basis.Inverse() * new Vec3(0.0, -strength, 0.0);
        }

        /// <summary>
        /// The way, in the ship plane, a heel puts the deck down: toward starboard (+z) for a
        /// positive one.
        /// </summary>
        public static Vec2 LowSide(double heel)
        {
            return new Vec2(0.0, SimMath.Sign(heel));
        }

        /// <summary>The deck's combined slope, trim and heel together, in degrees.</summary>
        public double SlopeDeg()
        {
            return SimMath.RadToDeg(Vec3.Up.AngleTo(Transform.Basis * Vec3.Up));
        }
    }
}
