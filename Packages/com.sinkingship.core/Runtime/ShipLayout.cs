using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// The ship as data, in ship-local metres (D6): x toward the bow, z to starboard,
    /// y up, origin on the main deck amidships. Collision never comes from a mesh; the
    /// greybox is generated from this. Nothing here assumes a size or a deck count.
    /// </summary>
    public sealed class ShipLayout
    {
        /// <summary>
        /// A ladder whose outward normal stands this near square to her centreline faces her
        /// side (LadderAt).
        /// </summary>
        public const double SideFacing = 0.999;

        /// <summary>
        /// The file she was loaded from, by its name without its ending: what the Godot game
        /// reads off her resource_path (Fleet.NameOf). Empty for one made in code.
        /// </summary>
        [Unsaved]
        public string ResourceName = "";

        /// <summary>Height of the main deck above the sea when the ship is level and unsunk.</summary>
        public double Freeboard;

        /// <summary>
        /// How far under its top a deck's underside stands: the floor of a ship upside down
        /// (§5b.3, SH32).
        /// </summary>
        public double DeckThickness;
        public List<ShipPlatform> Platforms = new List<ShipPlatform>();

        /// <summary>The stairs between platforms; which platforms a ramp joins is where its ends lie.</summary>
        public List<ShipRamp> Ramps = new List<ShipRamp>();
        public List<ShipBlocker> Blockers = new List<ShipBlocker>();

        /// <summary>Railing spans along platform edges; an edge with no span is open.</summary>
        public List<ShipRailing> Railings = new List<ShipRailing>();

        /// <summary>Boarding ladders: where a swimmer climbs up the side from the sea.</summary>
        public List<ShipLadder> Ladders = new List<ShipLadder>();

        /// <summary>Where seats start, ship-local; the match stream shuffles who gets which.</summary>
        public List<Vec3> Spawns = new List<Vec3>();

        /// <summary>
        /// The seats a match on her takes, fewest to most: the menu offers these (SH30, the
        /// start of SH21's bounds).
        /// </summary>
        public int MinSeats;
        public int MaxSeats;

        /// <summary>The loose cargo (SH10), where each crate starts; the match moves them.</summary>
        public List<ShipProp> Props = new List<ShipProp>();

        /// <summary>
        /// Rooms by name, for the lint, the walk graph, the HUD and the greybox; one rule reads
        /// a room's floor: a bonus comes to its spot only while that is dry (SH37, #311).
        /// </summary>
        public List<ShipRoom> Rooms = new List<ShipRoom>();

        /// <summary>
        /// Where bonuses can come aboard (#307): a point on a floor in each room below her main
        /// deck, naming its room — the spots the bonus plan brings them to (BonusPlan).
        /// </summary>
        public List<ShipBonusSpot> BonusSpots = new List<ShipBonusSpot>();

        /// <summary>
        /// Whether the dressed art (ShipArt) lofts her hull as ShipHull does: her generator cut
        /// her sections from that loft, and the art lint holds the two together. A ship
        /// lofted any other way is dressed all the same, her hull the shell her sections
        /// enclose (SectionHull, SH23). No rule reads it.
        /// </summary>
        public bool Dressed = true;

        /// <summary>
        /// Where her shell's paint turns from her hull's to her superstructure's white, in metres
        /// up ship space: over it wherever her shell stands a deck higher still (SectionHull) —
        /// the Titanic's B deck. Infinity, the default, paints her shell hull to its top. No rule
        /// reads it.
        /// </summary>
        public double WhiteAbove = double.PositiveInfinity;

        /// <summary>
        /// The physics' view of the same hull (§5b.2): sections, cells, walls, openings and
        /// mass; null on a ship the physics does not float. No rule reads it yet (D13).
        /// </summary>
        public ShipStructure? Structure;

        /// <summary>
        /// The index of the first room holding feet at a point (ShipRoom.Holds), or -1 when it
        /// stands in none.
        /// </summary>
        public int RoomAt(Vec3 shipPoint, double step)
        {
            for (int index = 0; index < Rooms.Count; index++)
            {
                if (Rooms[index].Holds(shipPoint, step))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// The heights, ship space, over which an opening — a stretch of a gash — opens a
        /// place people can be: its part between the lowest floor of the rooms in its cell
        /// along it and the cell's top. A part of it wholly under every such floor opens none.
        /// An empty span (x past y) where it opens none. The breach drawn inside her and the
        /// hits report both read it (#148).
        /// </summary>
        public Vec2 OpenedPlace(ShipOpening opening)
        {
            Vec2 none = new Vec2(double.PositiveInfinity, double.NegativeInfinity);
            int cell = Structure != null ? Structure.CellNamed(opening.Joins[0]) : -1;
            if (cell < 0)
            {
                return none;
            }

            FloodCell box = Structure!.Cells[cell];
            double fromX = opening.Centre.X - (opening.Size.X * 0.5);
            double toX = opening.Centre.X + (opening.Size.X * 0.5);
            double floorY = double.PositiveInfinity;
            foreach (ShipRoom room in Rooms)
            {
                if (box.Rooms.Contains(room.Name) && room.Area.Position.X < toX && room.Area.End.X > fromX)
                {
                    floorY = SimMath.Min(floorY, room.FloorHeight);
                }
            }

            double low = SimMath.Max(opening.Centre.Y - (opening.Size.Y * 0.5), floorY);
            double high = SimMath.Min(opening.Centre.Y + (opening.Size.Y * 0.5), box.High.Y);
            return low < high ? new Vec2(low, high) : none;
        }

        /// <summary>Whether an opening, a stretch of a gash, opens a place people can be (OpenedPlace).</summary>
        public bool OpensPlace(ShipOpening opening)
        {
            Vec2 span = OpenedPlace(opening);
            return span.X < span.Y;
        }

        /// <summary>The middle of a railing, so far above its deck.</summary>
        public Vec3 RailingMiddle(int railing, double above)
        {
            ShipRailing span = Railings[railing];
            Vec2 middle = (span.From + span.To) * 0.5;
            return new Vec3(middle.X, Platforms[span.Platform].Height + above, middle.Y);
        }

        /// <summary>
        /// The unit normal, x/z, of a railing's span pointing off its platform: the way a
        /// lifebuoy hung on it faces (#273).
        /// </summary>
        public Vec2 RailingOutward(int railing)
        {
            ShipRailing span = Railings[railing];
            Vec2 outward = (span.To - span.From).Normalized().Orthogonal();
            if ((Platforms[span.Platform].Area.GetCenter() - span.From).Dot(outward) > 0.0)
            {
                outward = -outward;
            }

            return outward;
        }

        /// <summary>
        /// The unit normal, x/z, of a ladder's stretch of edge pointing off its platform: the
        /// way it hangs outboard.
        /// </summary>
        public Vec2 LadderOutward(ShipLadder ladder)
        {
            Vec2 outward = (ladder.To - ladder.From).Normalized().Orthogonal();
            if ((Platforms[ladder.Platform].Area.GetCenter() - ladder.From).Dot(outward) > 0.0)
            {
                outward = -outward;
            }

            return outward;
        }

        /// <summary>
        /// Where a ladder hangs at a height (D6): its two ends, x/z — from, then to. A ladder
        /// down her side lies on her shell's side there, her structure's half breadth at each
        /// end's x (ShipStructure.HalfBreadth), so it follows her flare and her bilge from its
        /// deck down into the sea, never through her plating; on its deck's edge where her
        /// shell does not reach that height, on a ship with no structure, and for a ladder not
        /// down her side.
        /// </summary>
        public Vec2[] LadderAt(ShipLadder ladder, double height)
        {
            Vec2[] ends = { ladder.From, ladder.To };
            Vec2 outward = LadderOutward(ladder);
            if (Structure == null || SimMath.Abs(outward.Y) < SideFacing)
            {
                return ends;
            }

            int way = outward.Y > 0.0 ? 1 : -1;
            for (int index = 0; index < ends.Length; index++)
            {
                double shell = Structure.HalfBreadth(ends[index].X, height, way);
                if (shell > 0.0)
                {
                    ends[index] = new Vec2(ends[index].X, shell * way);
                }
            }

            return ends;
        }

        /// <summary>
        /// The point of a ladder nearest a point, x/z, where it hangs at a height (LadderAt):
        /// where a swimmer there takes hold of it.
        /// </summary>
        public Vec2 LadderHold(ShipLadder ladder, Vec2 point, double height)
        {
            Vec2[] hangs = LadderAt(ladder, height);
            return Geometry2D.GetClosestPointToSegment(point, hangs[0], hangs[1]);
        }

        /// <summary>
        /// Where a swimmer taking hold of a ladder at a hold (LadderHold) swims for to climb
        /// it and stand at a point: there — on the way it passes the hold — unless that lies
        /// short of the hold, her deck flaring out over the ladder's foot; then a reach past
        /// the hold, in toward her, at the stand's height.
        /// </summary>
        public Vec3 LadderAim(ShipLadder ladder, Vec2 hold, Vec3 stand, double reach)
        {
            Vec2 inward = -LadderOutward(ladder);
            Vec2 edge = Geometry2D.GetClosestPointToSegment(hold, ladder.From, ladder.To);
            if ((edge - hold).Dot(inward) >= -reach)
            {
                return stand;
            }

            Vec2 past = hold + (inward * reach);
            return new Vec3(past.X, stand.Y, past.Y);
        }

        /// <summary>That many seats when she takes that many, else the nearest count she does.</summary>
        public int SeatsNear(int seats)
        {
            return SimMath.Clamp(seats, MinSeats, MaxSeats);
        }

        /// <summary>Every reason this layout cannot host so many seats; empty when it can.</summary>
        public List<string> Problems(int seats)
        {
            List<string> found = new List<string>();
            if (Freeboard <= 0.0)
            {
                found.Add("ship: freeboard must be positive");
            }

            if (Platforms.Count == 0)
            {
                found.Add("ship: no platforms");
            }

            foreach (ShipPlatform platform in Platforms)
            {
                if (platform == null || platform.Area.Size.X <= 0.0 || platform.Area.Size.Y <= 0.0)
                {
                    found.Add("ship: a platform has no area");
                }
            }

            foreach (ShipRamp ramp in Ramps)
            {
                if (ramp == null || ramp.Area.Size.X <= 0.0 || ramp.Area.Size.Y <= 0.0)
                {
                    found.Add("ship: a ramp has no area");
                }
                else if (SimMath.IsEqualApprox(ramp.StartHeight, ramp.EndHeight))
                {
                    found.Add("ship: a ramp does not rise");
                }
            }

            foreach (ShipBlocker blocker in Blockers)
            {
                if (blocker == null || blocker.Top <= blocker.Bottom)
                {
                    found.Add("ship: a blocker has no height");
                }
                else if (blocker.Shape == ShipBlocker.BlockerShape.Box
                    && (blocker.Area.Size.X <= 0.0 || blocker.Area.Size.Y <= 0.0))
                {
                    found.Add("ship: a box blocker has no area");
                }
                else if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder && blocker.Radius <= 0.0)
                {
                    found.Add("ship: a cylinder blocker has no radius");
                }
            }

            foreach (ShipRailing railing in Railings)
            {
                if (railing == null || railing.From.IsEqualApprox(railing.To))
                {
                    found.Add("ship: a railing has no length");
                }
                else if (railing.Platform < 0 || railing.Platform >= Platforms.Count)
                {
                    found.Add("ship: a railing names platform " + railing.Platform);
                }
                else if (Platforms[railing.Platform] != null
                    && !Platforms[railing.Platform].EdgeHolds(railing.From, railing.To))
                {
                    found.Add("ship: a railing does not run along its platform's edge");
                }
            }

            foreach (ShipLadder ladder in Ladders)
            {
                if (ladder == null || ladder.From.IsEqualApprox(ladder.To))
                {
                    found.Add("ship: a ladder has no width");
                }
                else if (ladder.Platform < 0 || ladder.Platform >= Platforms.Count)
                {
                    found.Add("ship: a ladder names platform " + ladder.Platform);
                }
                else if (Platforms[ladder.Platform] != null
                    && !Platforms[ladder.Platform].EdgeHolds(ladder.From, ladder.To))
                {
                    found.Add("ship: a ladder does not run along its platform's edge");
                }
            }

            foreach (ShipRoom room in Rooms)
            {
                if (room == null || room.Area.Size.X <= 0.0 || room.Area.Size.Y <= 0.0)
                {
                    found.Add("ship: a room has no area");
                }
            }

            foreach (ShipProp prop in Props)
            {
                if (prop == null)
                {
                    found.Add("ship: a prop is missing");
                }
                else
                {
                    found.AddRange(prop.Problems());
                    if (prop.Railing < -1 || prop.Railing >= Railings.Count)
                    {
                        found.Add("ship: a prop hangs on railing " + prop.Railing);
                    }
                }
            }

            foreach (ShipBonusSpot spot in BonusSpots)
            {
                if (spot == null)
                {
                    found.Add("ship: a bonus spot is missing");
                }
                else if (spot.Room < 0 || spot.Room >= Rooms.Count)
                {
                    found.Add("ship: a bonus spot names room " + spot.Room);
                }
            }

            if (MinSeats < 1 || MaxSeats < MinSeats)
            {
                found.Add("ship: min_seats must be at least 1 and at most max_seats");
            }
            else if (seats < MinSeats || seats > MaxSeats)
            {
                found.Add("ship: " + seats + " seats, where she takes " + MinSeats + " to " + MaxSeats);
            }

            if (Spawns.Count < seats)
            {
                found.Add("ship: " + Spawns.Count + " spawns for " + seats + " seats");
            }

            if (Structure != null)
            {
                found.AddRange(Structure.Problems());
            }

            return found;
        }
    }
}
