using System;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her stairs, each put together for one ramp of her layout to its own rise, run and
    /// width: treads as wide as the stair between two stringers, each tread's top at the
    /// height the ramp has under its middle — what a body walks is the ramp, and the treads
    /// keep to it within half a step —; a stringer down each side, leant to the stair's pitch
    /// and cut off at the floor it stands on and the deck it reaches; and a handrail on
    /// stanchions up each side. Where people live it is joinery — wooden treads over closed
    /// risers, wooden stringers, brass rails —, in the open air planks on white iron, and in
    /// her working spaces a ladder-way of chequer plate on dark iron. Two ramps of one flight
    /// side by side share no stringer and no rail between them. All of it stands inside the
    /// ramp's own rectangle. The sizes are the models' (tools/models/stairs.py).
    /// </summary>
    public static class StairFittings
    {
        public const string Tread = "stair_tread";
        public const string PlateTread = "stair_plate_tread";

        /// <summary>The highest step, and the going a shallow stair is given steps for.</summary>
        public const double StepRise = 0.2;
        public const double Going = 0.28;

        /// <summary>A tread model's depth with its nosing, how much of a tread lies under the next, and how thick it is.</summary>
        public const float TreadDeep = 0.28f;
        public const float Lap = 0.025f;
        public const float TreadThick = 0.04f;

        /// <summary>How far in from the stair's edge its treads start, and its stanchions and rails stand.</summary>
        public const float Web = 0.06f;
        public const float Post = 0.028f;

        /// <summary>How high over the pitch line the two rails run, how far from each end of the run the first and last stanchions stand, and how far apart at the most.</summary>
        public const float MidRail = 0.45f;
        public const float TopRail = 0.90f;
        public const float EndPost = 0.12f;
        public const float PostSpacing = 1.1f;

        public static void Dress(Fittings fittings)
        {
            ShipLayout layout = fittings.Layout;
            if (!fittings.Kit.Has(Tread) || !fittings.Kit.Has(PlateTread))
            {
                return;
            }

            CellMap? cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            foreach (ShipRamp ramp in layout.Ramps)
            {
                bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
                Rect2 area = ramp.Area;
                float run = (float)(alongX ? area.Size.X : area.Size.Y);
                float wide = (float)(alongX ? area.Size.Y : area.Size.X);
                float rise = (float)Math.Abs(ramp.EndHeight - ramp.StartHeight);
                if (run < 0.3f || rise < 0.05f || wide < (2f * Web) + 0.3f)
                {
                    continue;
                }

                bool climbs = ramp.EndHeight > ramp.StartHeight;
                double low = Math.Min(ramp.StartHeight, ramp.EndHeight);
                double foot = alongX
                    ? (climbs ? area.Position.X : area.End.X)
                    : (climbs ? area.Position.Y : area.End.Y);
                double edge = alongX ? area.Position.Y : area.Position.X;
                Vector3 corner = alongX ? Axes.Point(foot, low, edge) : Axes.Point(edge, low, foot);
                Vector3 up = Vector3.up;
                Vector3 uphill = (alongX ? Axes.Point(1.0, 0.0, 0.0) : Axes.Point(0.0, 0.0, 1.0)) * (climbs ? 1f : -1f);
                Vector3 across = alongX ? Axes.Point(0.0, 0.0, 1.0) : Axes.Point(1.0, 0.0, 0.0);

                // What it is made of, by where its middle is.
                Vec2 middle = area.GetCenter();
                Vec3 probe = new Vec3(middle.X, low + (rise * 0.5) + 1.0, middle.Y);
                int cell = cells == null ? CellMap.None : cells.CellAt(probe);
                bool inside = fittings.Inside(Axes.Point(probe));
                bool lived = cell != CellMap.None && layout.Structure!.Cells[cell].Kind == FloodCell.CellKind.Accommodation;
                bool plate = cell != CellMap.None && !lived;
                Finish? wood = lived ? Finish.Wood : (Finish?)null;
                Finish? iron = lived ? Finish.Brass : (plate ? Finish.Iron : (Finish?)null);
                Finish? side = lived ? Finish.Wood : (plate ? Finish.Iron : (Finish?)null);

                int steps = Mathf.Max(2, Mathf.CeilToInt(rise / (float)StepRise), Mathf.RoundToInt(run / (float)Going));
                float going = run / steps;
                float step = rise / steps;
                float inner = wide - (2f * Web);
                Vector3 treads = corner + (across * Web);
                Vector3 deep = new Vector3(inner, (going + Lap) / TreadDeep, 1f);
                for (int index = 0; index < steps; index++)
                {
                    float top = step * (index + 0.5f);
                    Vector3 at = treads + (uphill * (going * index)) + (up * top);
                    fittings.Add(plate ? PlateTread : Tread, Fittings.Stand(at, across, -uphill, up, deep), inside, null, wood);
                    float under = index == 0 ? 0f : top - step;
                    float closes = top - TreadThick - under;
                    if (lived && closes > 0.01f)
                    {
                        fittings.Add(
                            "stair_riser",
                            Fittings.Stand(
                                treads + (uphill * ((going * index) + 0.012f)) + (up * under),
                                across,
                                -uphill,
                                up,
                                new Vector3(inner, 1f, closes)),
                            inside,
                            null,
                            wood);
                    }
                }

                Vector3 pitch = (uphill * run) + (up * rise);
                float length = pitch.magnitude;
                Vector3 square = ((up * run) - (uphill * rise)).normalized;
                int posts = Mathf.Max(2, Mathf.CeilToInt((run - (2f * EndPost)) / PostSpacing) + 1);
                for (int which = 0; which < 2; which++)
                {
                    if (Shared(layout, ramp, which == 1))
                    {
                        continue;
                    }

                    Vector3 inward = which == 0 ? across : -across;
                    Vector3 edgeFoot = corner + (across * (which == 0 ? 0f : wide));
                    fittings.CutUnder = (float)low;
                    fittings.CutOver = (float)low + rise;
                    fittings.Add(
                        "stair_stringer",
                        Fittings.Stand(edgeFoot, pitch / length, inward, up, new Vector3(length, 1f, 1f)),
                        inside,
                        null,
                        side);
                    fittings.CutOver = float.NaN;
                    for (int post = 0; post < posts; post++)
                    {
                        float along = EndPost + ((run - (2f * EndPost)) * post / (posts - 1));
                        fittings.Add(
                            "stair_stanchion",
                            Fittings.Stand(edgeFoot + (uphill * along) + (up * (rise * along / run)), uphill, inward, up),
                            inside,
                            null,
                            iron);
                    }

                    fittings.CutUnder = float.NaN;
                    float span = length * (run - (2f * EndPost)) / run;
                    Vector3 start = edgeFoot + (inward * Post) + (uphill * EndPost) + (up * (rise * EndPost / run));
                    fittings.Add(
                        "stair_rail",
                        Fittings.Stand(start + (up * TopRail), pitch / length, inward, square, new Vector3(span, 1f, 1f)),
                        inside,
                        null,
                        iron);
                    fittings.Add(
                        "stair_rail",
                        Fittings.Stand(start + (up * MidRail), pitch / length, inward, square, new Vector3(span, 0.7f, 0.7f)),
                        inside,
                        null,
                        iron);
                }
            }
        }

        /// <summary>
        /// Whether a ramp's side — its far one across, or its near one — lies along another
        /// ramp of the same flight: one that runs beside it between the same two heights.
        /// </summary>
        public static bool Shared(ShipLayout layout, ShipRamp ramp, bool far)
        {
            bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
            double edge = alongX
                ? (far ? ramp.Area.End.Y : ramp.Area.Position.Y)
                : (far ? ramp.Area.End.X : ramp.Area.Position.X);
            foreach (ShipRamp other in layout.Ramps)
            {
                if (other == ramp
                    || other.Axis != ramp.Axis
                    || Math.Abs(other.StartHeight - ramp.StartHeight) > 0.01
                    || Math.Abs(other.EndHeight - ramp.EndHeight) > 0.01)
                {
                    continue;
                }

                double theirs = alongX
                    ? (far ? other.Area.Position.Y : other.Area.End.Y)
                    : (far ? other.Area.Position.X : other.Area.End.X);
                double from = alongX ? other.Area.Position.X : other.Area.Position.Y;
                double mine = alongX ? ramp.Area.Position.X : ramp.Area.Position.Y;
                double length = alongX ? other.Area.Size.X : other.Area.Size.Y;
                double own = alongX ? ramp.Area.Size.X : ramp.Area.Size.Y;
                if (Math.Abs(theirs - edge) < 0.02 && Math.Abs(from - mine) < 0.02 && Math.Abs(length - own) < 0.02)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A flight's side rail is no thicker than this, lies this near its ramp's side, and stands this far over the ramp's slope at its middle at the least and the most.</summary>
        public const double RailThick = 0.15;
        public const double RailNear = 0.15;
        public const double RailOverLeast = 0.6;
        public const double RailOverMost = 1.6;

        /// <summary>
        /// How much higher a side rail hung under a deck's edge may stand, raised to that deck
        /// as a screen (the Godot game's tools/flight_rails.py, SCREEN_REACH), and how far over
        /// the floor under it such a one hangs at the least: it never stands on one.
        /// </summary>
        public const double ScreenReach = 1.0;
        public const double ScreenHangs = 0.2;

        /// <summary>
        /// Whether a blocker is one of a flight's side rails (the Godot game's
        /// ShipArt.FLIGHT_SIDE_RAIL, which its data names and this port's does not): a thin box
        /// along a ramp's long side, within its run, its top a rail's height over the ramp's
        /// slope there — the stepped boxes that hold a body on a stair, a step of them to each
        /// stretch of it —, or, hung under a deck's edge, raised to that deck as a screen: its
        /// top the deck's over it, up to ScreenReach higher, and hanging clear of any floor
        /// under it, as a wall never does. The stair's own handrail stands at that side
        /// (Dress), so they are not drawn where her stairs are: a saw of black and white steps
        /// over every deck stair, and the screens boards hanging from the deckhead beside a
        /// hold's stair, ending in nothing (#173).
        /// </summary>
        public static bool IsSideRail(ShipLayout layout, ShipBlocker blocker)
        {
            if (blocker.Shape != ShipBlocker.BlockerShape.Box)
            {
                return false;
            }

            Rect2 area = blocker.Area;
            foreach (ShipRamp ramp in layout.Ramps)
            {
                bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
                Rect2 flight = ramp.Area;
                double thick = alongX ? area.Size.Y : area.Size.X;
                double from = alongX ? area.Position.X : area.Position.Y;
                double to = alongX ? area.End.X : area.End.Y;
                double runFrom = alongX ? flight.Position.X : flight.Position.Y;
                double runTo = alongX ? flight.End.X : flight.End.Y;
                double low = alongX ? area.Position.Y : area.Position.X;
                double high = alongX ? area.End.Y : area.End.X;
                double near = alongX ? flight.Position.Y : flight.Position.X;
                double far = alongX ? flight.End.Y : flight.End.X;
                if (thick > RailThick
                    || from < runFrom - 0.05
                    || to > runTo + 0.05
                    || (Math.Abs(high - near) > RailNear && Math.Abs(low - far) > RailNear))
                {
                    continue;
                }

                Vec2 middle = area.GetCenter();
                double over = blocker.Top - ramp.HeightAt(middle.X, middle.Y);
                if (over >= RailOverLeast
                    && (over <= RailOverMost || (over <= RailOverMost + ScreenReach && Screen(layout, blocker))))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a box's top is the deck over the whole of it, and it hangs ScreenHangs or more over every floor under it.</summary>
        private static bool Screen(ShipLayout layout, ShipBlocker blocker)
        {
            Rect2 area = blocker.Area;
            bool roofed = false;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 deck = platform.Area;
                bool overlaps = deck.Position.X < area.End.X - 1e-3 && area.Position.X < deck.End.X - 1e-3
                    && deck.Position.Y < area.End.Y - 1e-3 && area.Position.Y < deck.End.Y - 1e-3;
                if (overlaps && platform.Height <= blocker.Bottom + 1e-3 && blocker.Bottom - platform.Height < ScreenHangs)
                {
                    return false;
                }

                roofed = roofed || (Math.Abs(platform.Height - blocker.Top) < 1e-3
                    && deck.Position.X <= area.Position.X + 1e-3 && area.End.X <= deck.End.X + 1e-3
                    && deck.Position.Y <= area.Position.Y + 1e-3 && area.End.Y <= deck.End.Y + 1e-3);
            }

            return roofed;
        }
    }
}
