using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The free camera (the Godot game's FreeCamera): the one detached view (D14) — a local
    /// seat's once it is out, and a watcher's — in place of a seat's eyes: detached from every
    /// seat, turned by the mouse and the right stick as the first-person look is, flown level
    /// along where it looks by the move, up by the jump and down by the brace, frame by frame.
    /// Following, it trails the seat watched at the offset it stood from it as it locked on,
    /// until flown by hand or let go. It never touches the ship, and keeps inside a box round
    /// her decks, from under the sea to its ceiling: it dives under her keel and follows her
    /// down, its floor under the deepest her hull goes (ReachOf), or over a shallower sea's
    /// bottom (SinkScenario.SeaDepth). Presentation only: no rule reads it. Its state is in the
    /// world, on the sim's axes — x toward her bow as she lies at rest, y up, z to starboard —,
    /// its yaw from her bow toward starboard and its pitch above the horizon, as a seat's look
    /// is; MatchView draws from it through Axes. Pure, so the edit-mode tests hold it.
    /// </summary>
    public sealed class FreeCamera
    {
        /// <summary>How fast it flies level and climbs, in metres per second.</summary>
        public const double Speed = 8.0;
        public const double ClimbSpeed = 6.0;

        /// <summary>How far it may look up or down, short of straight.</summary>
        public const double PitchLimitDeg = 80.0;

        /// <summary>
        /// How far past the decks' edges, and under the deepest her hull goes, it may fly; how
        /// high over the sea; and how far over a sea's bottom it keeps, in metres.
        /// </summary>
        public const double Margin = 20.0;
        public const double Ceiling = 40.0;
        public const double BedClearance = 1.0;

        /// <summary>How far over the sea it opens (Start), whatever the seat it opens at.</summary>
        public const double SeaClearance = 1.0;

        /// <summary>Where it starts: this far behind and over the seat it was watching, looking at it.</summary>
        public const double StartBack = 6.0;
        public const double StartRise = 4.0;

        /// <summary>
        /// How it frames the whole ship (FrameShip), as the observer camera does: looking this far
        /// down at the middle of her decks from her starboard side, this far off a short hull and
        /// a share of a long one's length (ObserverCamera.LongHull).
        /// </summary>
        public const double FramePitchDeg = 50.0;
        public const double FrameDistance = 24.0;

        /// <summary>How quickly following closes on where it trails the seat, per second.</summary>
        public const double FollowRate = 6.0;

        private const double Epsilon = 1e-5;

        /// <summary>Whether the view is the free camera rather than a seat's eyes.</summary>
        public bool Active;

        /// <summary>Whether it trails the seat watched (ToggleFollow).</summary>
        public bool Following;

        /// <summary>Where it is in the world, on the sim's axes, and its yaw and pitch, in radians.</summary>
        public Vec3 Position;
        public double Yaw;
        public double Pitch;

        /// <summary>The world box it keeps inside: over the sea and nowhere else until SetBounds.</summary>
        public Vec3 Low = new Vec3(-1e6, SeaClearance, -1e6);
        public Vec3 High = new Vec3(1e6, 1e6, 1e6);

        /// <summary>Where it stands from the seat it follows, in the world.</summary>
        private Vec3 _offset;

        /// <summary>Switches between the free camera and a seat's eyes while it may fly — the local seat out, or the match only watched, and the match going on —; never otherwise.</summary>
        public void Toggle(bool canFly)
        {
            Active = canFly && !Active;
            Following = Following && Active;
        }

        /// <summary>Back to a seat's eyes once it may no longer fly.</summary>
        public void Keep(bool canFly)
        {
            Active = Active && canFly;
            Following = Following && Active;
        }

        /// <summary>Back to a seat's eyes, the view cycled to another seat — unless it follows, when it goes on to trail the seat cycled to.</summary>
        public void Leave()
        {
            Active = Following;
        }

        /// <summary>
        /// Keeps it within Margin of a deck — every platform's area in the ship plane, x along
        /// her and y across, taken as the world's x and z — between a floor in the world
        /// (FloorOf) and the ceiling.
        /// </summary>
        public void SetBounds(Rect2 deck, double bottom = SeaClearance)
        {
            Rect2 area = deck.Grow(Margin);
            Low = new Vec3(area.Position.X, bottom, area.Position.Y);
            High = new Vec3(area.End.X, Ceiling, area.End.Y);
        }

        /// <summary>Its floor in the world round a ship sinking in a scenario's sea: under her hull's reach as the sea's physics follows her (ReachOf), over the scenario's bottom.</summary>
        public static double FloorOf(ShipLayout ship, SeaPhysics sea, SinkScenario? scenario)
        {
            double reach = ReachOf(ship.Structure, sea.GoneDepth);
            return FloorUnder(reach, scenario == null ? 0.0 : scenario.SeaDepth);
        }

        /// <summary>
        /// How low it may go, in the world, round a hull that goes so many metres under the sea
        /// (ReachOf) where the sea is so deep: Margin under the deepest she goes, or BedClearance
        /// over a shallower bottom — never over the surface. A depth of 0 or less is no bottom.
        /// </summary>
        public static double FloorUnder(double reach, double seaDepth)
        {
            double deepest = -(reach + Margin);
            if (!(seaDepth > 0.0))
            {
                return deepest;
            }

            return Math.Min(Math.Max(deepest, BedClearance - seaDepth), 0.0);
        }

        /// <summary>
        /// How far under the sea the lowest point of a structure's hull can stand while the
        /// physics follows her sinking: the depth her highest point is let go at
        /// (SeaPhysics.GoneDepth) and, under it, no more than the diagonal of the box her
        /// sections fill, however she trims and heels. 0 for a ship without a structure.
        /// </summary>
        public static double ReachOf(ShipStructure? structure, double goneDepth)
        {
            if (structure == null || structure.Sections.Count == 0)
            {
                return 0.0;
            }

            Vec3 low = new Vec3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
            Vec3 high = new Vec3(double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity);
            foreach (HullSection section in structure.Sections)
            {
                low = new Vec3(Math.Min(low.X, section.X - (section.Length * 0.5)), low.Y, low.Z);
                high = new Vec3(Math.Max(high.X, section.X + (section.Length * 0.5)), high.Y, high.Z);
                foreach (Vec2 point in section.Outline)
                {
                    low = new Vec3(low.X, Math.Min(low.Y, point.Y), Math.Min(low.Z, point.X));
                    high = new Vec3(high.X, Math.Max(high.Y, point.Y), Math.Max(high.Z, point.X));
                }
            }

            return goneDepth + (high - low).Length();
        }

        /// <summary>
        /// Stands it behind and over a target — whose view looks along a direction in the world
        /// — looking at it, so the switch out of its eyes keeps the bearings; at least
        /// SeaClearance over the sea, however deep the seat went down.
        /// </summary>
        public void Start(Vec3 target, Vec3 ahead)
        {
            Vec3 level = new Vec3(ahead.X, 0.0, ahead.Z);
            level = level.Length() < Epsilon ? new Vec3(0.0, 0.0, -1.0) : level.Normalized();
            Vec3 at = target - (level * StartBack) + new Vec3(0.0, StartRise, 0.0);
            at = new Vec3(at.X, Math.Max(at.Y, SeaClearance), at.Z);
            Position = Clamped(at, Low, High);
            Vec3 to = target - Position;
            if (to.Length() >= Epsilon)
            {
                Yaw = Math.Atan2(to.Z, to.X);
                Pitch = Limit(Math.Atan2(to.Y, Math.Sqrt((to.X * to.X) + (to.Z * to.Z))));
            }
        }

        /// <summary>
        /// Stands it over the sea off her starboard side, looking down at the middle of a deck
        /// (as SetBounds takes it) from far enough off to frame her whole, its box grown to hold
        /// it there: where a watcher's free camera opens.
        /// </summary>
        public void FrameShip(Rect2 deck)
        {
            bool longHull = deck.Size.X > FrameDistance * ObserverCamera.LongHull;
            double distance = longHull ? deck.Size.X * ObserverCamera.LongHullDistance : FrameDistance;
            double down = FramePitchDeg * Math.PI / 180.0;
            Vec2 middle = deck.GetCenter();
            Position = new Vec3(middle.X, Math.Sin(down) * distance, middle.Y + (Math.Cos(down) * distance));
            Low = Low.Min(Position);
            High = High.Max(Position);
            Yaw = -Math.PI * 0.5;
            Pitch = -down;
            Following = false;
        }

        /// <summary>Starts trailing a target — the seat watched, in the world — at the offset it stands from it now; or, following already, lets go. Only the free camera follows.</summary>
        public void ToggleFollow(Vec3 target)
        {
            Following = Active && !Following;
            _offset = Position - target;
        }

        /// <summary>Drawn toward where it keeps its offset from a target while it follows, at FollowRate over so many seconds, inside its box.</summary>
        public void Trail(Vec3 target, double delta)
        {
            if (Following)
            {
                double weight = Math.Max(0.0, Math.Min(1.0, FollowRate * delta));
                Position = Clamped(Position.Lerp(target + _offset, weight), Low, High);
            }
        }

        /// <summary>Turns it by so many radians right — toward starboard looking at her bow — and up.</summary>
        public void Turn(double right, double up)
        {
            Yaw = Math.IEEERemainder(Yaw + right, 2.0 * Math.PI);
            Pitch = Limit(Pitch + up);
        }

        /// <summary>
        /// Flies it by a move — right and back positive, as a stick — and a rise, up positive,
        /// held for so many seconds: flown at all, it lets go of the seat it follows. Turning it never does.
        /// </summary>
        public void Fly(Vec2 move, double rise, double delta)
        {
            if (move.Length() >= Epsilon || Math.Abs(rise) >= Epsilon)
            {
                Following = false;
            }

            Position = Clamped(Position + Step(Yaw, move, rise, delta), Low, High);
        }

        /// <summary>How far a move and a rise carry it in so many seconds looking along a yaw: level whatever its pitch, so looking down never dives.</summary>
        public static Vec3 Step(double yaw, Vec2 move, double rise, double delta)
        {
            Vec2 held = move.LimitLength(1.0);
            Vec3 ahead = Axes.Ahead(yaw);
            Vec3 right = new Vec3(-ahead.Z, 0.0, ahead.X);
            Vec3 level = (right * held.X) - (ahead * held.Y);
            return ((level * Speed) + new Vec3(0.0, Math.Max(-1.0, Math.Min(1.0, rise)) * ClimbSpeed, 0.0)) * delta;
        }

        /// <summary>A point held inside a box.</summary>
        public static Vec3 Clamped(Vec3 at, Vec3 low, Vec3 high)
        {
            return at.Max(low).Min(high);
        }

        private static double Limit(double angle)
        {
            double limit = PitchLimitDeg * Math.PI / 180.0;
            return Math.Max(-limit, Math.Min(limit, angle));
        }
    }
}
