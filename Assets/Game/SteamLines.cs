using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her main steam pipes, from her boilers to her engines (Machinery says where each is),
    /// in the models of tools/models/machinery.py: lagged lengths of pipe between bolted
    /// flanges, a cast bend at each turn, a stop valve on each line, and the hangers it hangs
    /// from under the deckhead. Two kinds of route:
    /// - Where boilers are set in an engine room's bulkhead (the Godot game's EngineRoom.
    ///   steam_routes): from each boiler's front up its bulkhead SmallOff off it, under the
    ///   deckhead's beams along the bulkhead to beside the engine, aft along its side and over
    ///   into its first cylinder from above.
    /// - Where she has boiler rooms of her own (new: the Godot game draws none): a main line
    ///   fore and aft over her boilers, MainRise over the tallest, to each of her largest
    ///   engines in the engine room abaft them, through every bulkhead between, flanged at each
    ///   and a stop valve before the engine room's; each boiler's branch up from the stop
    ///   valve on its top and across to the nearer line.
    /// A route is drawn only where every level leg of it stands a head's height or more over
    /// every deck and stair under it within OverheadReach (the Godot game's _over_a_stair, and
    /// the decks too), keeps a globe's breadth off every lamp of her machinery spaces, and fits under
    /// the deckhead's beams: what runs lower stands on a bulkhead no deeper than a wall fitting.
    /// Drawn only; no body is held off a pipe (D6).
    /// </summary>
    public static class SteamLines
    {
        public const string Pipe = "steam_pipe";
        public const string Flange = "steam_flange";
        public const string Bend = "steam_bend";
        public const string Valve = "steam_valve";
        public const string Clip = "steam_clip";
        public const string Rod = "hanger_rod";

        private static readonly string[] Parts = { Pipe, Flange, Bend, Valve, Clip, Rod };

        /// <summary>The radius the pipe parts are made to (machinery.py's STEAM_RADIUS), a ship's own engine room's line, and a liner's mains.</summary>
        public const double MadeRadius = 0.1;
        public const double SmallRadius = 0.07;
        public const double MainRadius = 0.16;

        /// <summary>A valve is made this long along its line and stands this high over its axis (machinery.py).</summary>
        public const double ValveLength = 0.6;

        /// <summary>A pipe up a bulkhead stands this far off it, to its axis: with its radius, no deeper than a wall fitting.</summary>
        public const double SmallOff = 0.12;

        /// <summary>A liner's mains run this far over her tallest boiler's top.</summary>
        public const double MainRise = 1.2;

        /// <summary>Flanges this far apart at most along a leg, a hanger every HangerSpan of a level one.</summary>
        public const double FlangeSpan = 4.0;
        public const double HangerSpan = 3.0;

        /// <summary>A pipe this near a stair or a deck in plan stands over a body on it (EngineRoom.OVERHEAD_REACH).</summary>
        public const double OverheadReach = 0.35;

        /// <summary>A pipe keeps this far off a lamp's light past its flanges' reach (Flare times its radius): a globe's own.</summary>
        public const double LampClear = 0.15;
        public const double Flare = 1.6;

        /// <summary>A liner's main is looked for this far each way of its engine's middle, in steps of SearchStep, and keeps LinesApart off the other.</summary>
        public const int Search = 40;
        public const double SearchStep = 0.25;
        public const double LinesApart = 1.5;

        /// <summary>A boiler's branch to a liner's main is this thick.</summary>
        public const double BranchRadius = 0.1;

        /// <summary>A route: its bends, its pipe's radius, the room it is drawn in, whether it starts on a boiler's stop valve and ends into an engine's top or face.</summary>
        public sealed class Route
        {
            public readonly List<Vec3> Points = new List<Vec3>();
            public double Radius;
            public ShipRoom Room = null!;

            /// <summary>The way a part's up turns to on a leg that is not level: into the room, or along the bulkhead it runs up.</summary>
            public Vec3 Side = new Vec3(1.0, 0.0, 0.0);

            /// <summary>Where along the route (a leg's index) a stop valve stands, and how far along that leg; NaN for none.</summary>
            public int ValveLeg = -1;
            public double ValveAt = double.NaN;

            /// <summary>Whether it is a main line, flanged at each of these distances along her (the bulkheads it passes).</summary>
            public bool Main;
            public readonly List<double> Bulkheads = new List<double>();

            /// <summary>Whether its first point is capped with a bend (a main's forward end) and its last is a flange (into an engine).</summary>
            public bool Capped;
            public bool Flanged = true;
        }

        /// <summary>One part set down: which, where, in which room.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;
        }

        public static bool Has(ModelKit? kit)
        {
            if (kit == null)
            {
                return false;
            }

            foreach (string part in Parts)
            {
                if (!kit.Has(part))
                {
                    return false;
                }
            }

            return true;
        }

        public static void Dress(Fittings fittings)
        {
            if (!Has(fittings.Kit))
            {
                return;
            }

            foreach (Placed placed in Placements(fittings.Layout))
            {
                Vec2 middle = placed.Room.Area.GetCenter();
                fittings.Add(placed.Part, placed.Place, fittings.Inside(Axes.Point(middle.X, placed.Room.FloorHeight + 1.0, middle.Y)));
            }
        }

        /// <summary>Every route of her steam pipes that is drawn.</summary>
        public static List<Route> Routes(ShipLayout layout)
        {
            List<Machinery.Space> spaces = Machinery.Of(layout);
            List<Route> routes = new List<Route>();
            List<Vec3> lamps = new List<Vec3>();
            LampPlaces.Overhead? overhead = spaces.Count > 0 ? new LampPlaces.Overhead(layout) : null;
            foreach (Machinery.Space space in spaces)
            {
                foreach (LampPlaces.Hung hung in LampPlaces.All(layout, space.Room, null, overhead))
                {
                    lamps.Add(hung.Light);
                }
            }

            foreach (Machinery.Space space in spaces)
            {
                foreach (Route route in FromBulkhead(layout, space))
                {
                    if (Clear(layout, route, lamps))
                    {
                        routes.Add(route);
                    }
                }
            }

            foreach (Route route in Mains(layout, spaces, lamps))
            {
                if (Clear(layout, route, lamps))
                {
                    routes.Add(route);
                }
            }

            return routes;
        }

        /// <summary>Every part her steam pipes are drawn in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            foreach (Route route in Routes(layout))
            {
                Draw(layout, route, placed);
            }

            return placed;
        }

        /// <summary>The routes from the boilers set in a room's bulkhead into its engine (EngineRoom.steam_routes).</summary>
        private static List<Route> FromBulkhead(ShipLayout layout, Machinery.Space space)
        {
            List<Route> routes = new List<Route>();
            Machinery.Found? engine = space.Machines.Find(found => found.Piece == Machinery.Piece.Engine);
            if (engine == null || space.Boilers.Count == 0)
            {
                return routes;
            }

            ShipBlocker box = engine.Blocker;
            Rect2 area = box.Area;
            bool alongX = area.Size.X >= area.Size.Y;
            double bay = Math.Max(area.Size.X, area.Size.Y) / Machinery.Bays(box);
            Vec2 inlet = alongX ? new Vec2(area.Position.X + (bay * 0.5), area.GetCenter().Y) : new Vec2(area.GetCenter().X, area.Position.Y + (bay * 0.5));
            double r = SmallRadius;
            double deck = Machinery.Deckhead(layout, inlet, box.Top - 0.49);
            if (double.IsNaN(deck))
            {
                return routes;
            }

            double height = deck - Machinery.Beams - r - 0.03;
            if (height - r < box.Top + 0.05)
            {
                return routes;
            }

            Rect2 beside = area.Grow(0.25);
            foreach (Machinery.SetIn boiler in space.Boilers)
            {
                double scale = boiler.Radius * 2.0 / MachineryFittings.FrontCircle;
                Vec3 start = boiler.Side.At(boiler.Along, (MachineryFittings.ShellBox.z * scale) + 0.02, SmallOff);
                double over = Machinery.Deckhead(layout, new Vec2(start.X, start.Z), start.Y - 0.49);
                if (height - start.Y < ValveLength + (r * 4.0) || (!double.IsNaN(over) && over - Machinery.Beams < height + (r * Flare)))
                {
                    continue;
                }

                Vec3 up = start.WithY(height);
                bool athwart = Math.Abs(boiler.Side.Outward.X) > 0.5;
                Vec3 along = athwart
                    ? new Vec3(start.X, height, Clamp(start.Z, beside.Position.Y, beside.End.Y))
                    : new Vec3(Clamp(start.X, beside.Position.X, beside.End.X), height, start.Z);
                Vec3 aft = athwart ? new Vec3(inlet.X, height, along.Z) : new Vec3(along.X, height, inlet.Y);
                Route route = new Route { Radius = r, Room = space.Room, Side = new Vec3(boiler.Side.Along.X, 0.0, boiler.Side.Along.Y) };
                foreach (Vec3 point in new[] { start, up, along, aft, new Vec3(inlet.X, height, inlet.Y), new Vec3(inlet.X, box.Top, inlet.Y) })
                {
                    Add(route.Points, point);
                }

                // The stop valve at the head of the pipe up the bulkhead, over a head's height.
                route.ValveLeg = 0;
                route.ValveAt = (height - start.Y) - (ValveLength * r / MadeRadius * 0.5) - (r * 2.0);
                routes.Add(route);
            }

            return routes;
        }

        /// <summary>A liner's main lines: over her boilers fore and aft to her largest engines abaft them, and each boiler's branch.</summary>
        private static List<Route> Mains(ShipLayout layout, List<Machinery.Space> spaces, List<Vec3> lamps)
        {
            List<Route> routes = new List<Route>();
            List<Machinery.Space> boilerRooms = spaces.FindAll(space => space.Kind == RoomKind.Boiler && space.Machines.Exists(found => found.Piece == Machinery.Piece.Boiler));
            if (boilerRooms.Count == 0)
            {
                return routes;
            }

            double aftmost = double.PositiveInfinity;
            double reach = double.NegativeInfinity;
            double top = double.NegativeInfinity;
            foreach (Machinery.Space room in boilerRooms)
            {
                aftmost = Math.Min(aftmost, room.Room.Area.Position.X);
                reach = Math.Max(reach, room.Room.Area.End.X);
                foreach (Machinery.Found boiler in room.Machines)
                {
                    top = Math.Max(top, boiler.Blocker.Top);
                }
            }

            // The engine room next abaft her boiler rooms, and its largest engines.
            Machinery.Space? engines = null;
            foreach (Machinery.Space space in spaces)
            {
                if (space.Kind == RoomKind.Engine && space.Room.Area.End.X <= aftmost + 0.5 && space.Machines.Exists(found => found.Piece == Machinery.Piece.Engine)
                    && (engines == null || space.Room.Area.End.X > engines.Room.Area.End.X))
                {
                    engines = space;
                }
            }

            if (engines == null)
            {
                return routes;
            }

            Machinery.Found? largest = null;
            foreach (Machinery.Found found in engines.Machines)
            {
                largest = found.Piece == Machinery.Piece.Engine && (largest == null || found.Blocker.Area.GetArea() > largest.Blocker.Area.GetArea()) ? found : largest;
            }

            double r = MainRadius;
            double height = top + MainRise;
            foreach (Machinery.Space room in boilerRooms)
            {
                Vec2 middle = room.Room.Area.GetCenter();
                double deck = Machinery.Deckhead(layout, middle, room.Room.FloorHeight);
                if (!double.IsNaN(deck))
                {
                    height = Math.Min(height, deck - Machinery.Beams - r - 0.05);
                }
            }

            List<Machinery.Found> served = engines.Machines.FindAll(found => found.Piece == Machinery.Piece.Engine && Machinery.Alike(found.Blocker, largest!.Blocker));
            served.Sort((a, b) => a.Blocker.Area.GetCenter().Y.CompareTo(b.Blocker.Area.GetCenter().Y));
            List<double> lines = new List<double>();
            foreach (Machinery.Found engine in served)
            {
                // Each line runs into its engine's forward face over a head's height, clear over her boilers.
                if (height - r <= top || height + r >= engine.Blocker.Top - 0.1 || height - r <= engine.Blocker.Bottom + RoomSides.Headroom)
                {
                    return routes;
                }

                lines.Add(engine.Blocker.Area.GetCenter().Y);
            }

            if (lines.Count == 0)
            {
                return routes;
            }

            // Under every deck over a line, and under every lamp hung over it, by its flanges and a globe.
            foreach (double y in lines)
            {
                Rect2 plan = new Rect2(served[0].Blocker.Area.End.X, y, 0.0, 0.0).Expand(new Vec2(reach, y)).Grow(r * Flare);
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (platform.Height > top + 0.1 && platform.Area.Intersects(plan))
                    {
                        height = Math.Min(height, platform.Height - Machinery.Beams - (r * Flare) - 0.03);
                    }
                }

                foreach (Vec3 lamp in lamps)
                {
                    if (lamp.Y > height && Math.Abs(lamp.Z - y) < r + 0.3 && lamp.X > served[0].Blocker.Area.End.X - 0.3 && lamp.X < reach)
                    {
                        height = Math.Min(height, lamp.Y - LampClear - (r * Flare) - 0.01);
                    }
                }
            }

            if (height - top < ValveLength + (BranchRadius * 2.0))
            {
                return new List<Route>();
            }

            // Each line as near its engine's middle as it is clear, jogged over to it inside the engine room's forward bulkhead.
            double fore = double.NegativeInfinity;
            foreach (Machinery.Space room in boilerRooms)
            {
                foreach (Machinery.Found boiler in room.Machines)
                {
                    fore = Math.Max(fore, boiler.Blocker.Area.GetCenter().X);
                }
            }

            double bulkhead = engines.Room.Area.End.X;
            List<double> chosen = new List<double>();
            List<Route> mains = new List<Route>();
            for (int index = 0; index < lines.Count; index++)
            {
                double face = served[index].Blocker.Area.End.X;
                Route? found = null;
                for (int step = 0; step <= 2 * Search && found == null; step++)
                {
                    double y = lines[index] + (((step + 1) / 2) * SearchStep * (step % 2 == 1 ? 1.0 : -1.0));
                    if (chosen.Exists(other => Math.Abs(other - y) < LinesApart))
                    {
                        continue;
                    }

                    Route main = new Route { Radius = r, Room = engines.Room, Main = true, Capped = true, Side = new Vec3(0.0, 0.0, 1.0) };
                    double jog = (bulkhead + face) * 0.5;
                    Add(main.Points, new Vec3(fore, height, y));
                    Add(main.Points, new Vec3(jog, height, y));
                    Add(main.Points, new Vec3(jog, height, lines[index]));
                    Add(main.Points, new Vec3(face, height, lines[index]));
                    if (Clear(layout, main, lamps))
                    {
                        found = main;
                        chosen.Add(y);
                    }
                }

                if (found == null)
                {
                    return routes;
                }

                mains.Add(found);
            }

            double[] forward = new double[mains.Count];
            for (int index = 0; index < forward.Length; index++)
            {
                forward[index] = double.NegativeInfinity;
            }

            foreach (Machinery.Space room in boilerRooms)
            {
                foreach (Machinery.Found boiler in room.Machines)
                {
                    Vec2 at = boiler.Blocker.Area.GetCenter();
                    int line = Nearest(chosen, at.Y);
                    double y = Math.Abs(at.Y - chosen[line]) <= 0.3 ? chosen[line] : at.Y;
                    Route branch = new Route { Radius = BranchRadius, Room = room.Room, Side = new Vec3(1.0, 0.0, 0.0), Flanged = false };
                    Add(branch.Points, new Vec3(at.X, boiler.Blocker.Top, y));
                    Add(branch.Points, new Vec3(at.X, height, y));
                    Add(branch.Points, new Vec3(at.X, height, chosen[line]));
                    branch.ValveLeg = 0;
                    branch.ValveAt = ValveLength * branch.Radius / MadeRadius * 0.5;
                    routes.Add(branch);
                    forward[line] = Math.Max(forward[line], at.X);
                }
            }

            for (int index = 0; index < mains.Count; index++)
            {
                Route main = mains[index];
                if (double.IsNegativeInfinity(forward[index]))
                {
                    continue;
                }

                // From its forward boiler's branch, flanged at every bulkhead it passes, a stop valve before the engine room's.
                main.Points[0] = main.Points[0].WithX(forward[index]);
                double jog = main.Points[1].X;
                foreach (Machinery.Space room in boilerRooms)
                {
                    foreach (double wall in new[] { room.Room.Area.Position.X, room.Room.Area.End.X })
                    {
                        if (wall < forward[index] - 0.5 && wall > jog + 0.3 && !main.Bulkheads.Exists(each => Math.Abs(each - wall) < 0.3))
                        {
                            main.Bulkheads.Add(wall);
                        }
                    }
                }

                double valve = bulkhead + 1.0;
                if (valve < forward[index] - (ValveLength * r / MadeRadius))
                {
                    main.ValveLeg = 0;
                    main.ValveAt = forward[index] - valve;
                }

                routes.Add(main);
            }

            return routes;
        }

        /// <summary>Whether a route is drawn: each level leg a head's height over every deck and stair under it, every leg clear of the lamps, every point under the deckhead's beams.</summary>
        public static bool Clear(ShipLayout layout, Route route, List<Vec3> lamps)
        {
            double r = route.Radius;
            for (int index = 0; index + 1 < route.Points.Count; index++)
            {
                Vec3 from = route.Points[index];
                Vec3 to = route.Points[index + 1];
                foreach (Vec3 lamp in lamps)
                {
                    if (Distance(lamp, from, to) < LampClear + (r * Flare))
                    {
                        return false;
                    }
                }

                if (Math.Abs(from.Y - to.Y) > 0.01)
                {
                    // A leg up or down passes through no deck.
                    foreach (ShipPlatform platform in layout.Platforms)
                    {
                        if (platform.Area.Grow(r).HasPoint(new Vec2(from.X, from.Z)) && platform.Height > Math.Min(from.Y, to.Y) + 0.05 && platform.Height - Machinery.Beams < Math.Max(from.Y, to.Y) + r)
                        {
                            return false;
                        }
                    }

                    continue;
                }

                double bottom = from.Y - r;
                Rect2 plan = new Rect2(new Vec2(Math.Min(from.X, to.X), Math.Min(from.Z, to.Z)), Vec2.Zero).Expand(new Vec2(Math.Max(from.X, to.X), Math.Max(from.Z, to.Z)));
                Rect2 near = plan.Grow(OverheadReach);
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (platform.Area.Intersects(near) && platform.Height < bottom && bottom - platform.Height < RoomSides.Headroom)
                    {
                        return false;
                    }

                    // A deck the pipe runs into, under its beams, is one it may not.
                    if (platform.Area.Intersects(plan.Grow(r)) && platform.Height >= bottom && platform.Height - Machinery.Beams < from.Y + (r * Flare))
                    {
                        return false;
                    }
                }

                foreach (ShipRamp ramp in layout.Ramps)
                {
                    if (!ramp.Area.Intersects(near))
                    {
                        continue;
                    }

                    Rect2 under = Intersection(ramp.Area, near);
                    double one = ramp.HeightAt(under.Position.X, under.Position.Y);
                    double other = ramp.HeightAt(under.End.X, under.End.Y);
                    if (Math.Min(one, other) < bottom && Math.Max(one, other) > bottom - RoomSides.Headroom)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>A route's parts: lengths of pipe between flanges, a bend at each turn, its valve, its hangers.</summary>
        private static void Draw(ShipLayout layout, Route route, List<Placed> placed)
        {
            double r = route.Radius;
            float s = (float)(r / MadeRadius);
            double bendTrim = r * 1.0;
            double valveHalf = ValveLength * s * 0.5;
            List<Vec3> points = route.Points;
            if (route.Capped)
            {
                Put(placed, route, Bend, points[0], points[1] - points[0], s, s);
            }

            for (int index = 0; index + 1 < points.Count; index++)
            {
                Vec3 from = points[index];
                Vec3 to = points[index + 1];
                Vec3 way = to - from;
                double length = way.Length();
                Vec3 unit = way / length;
                if (index > 0)
                {
                    Put(placed, route, Bend, from, unit, s, s);
                }

                // The stretches of pipe: cut at the valve, and at each bulkhead a main passes.
                List<double> cuts = new List<double>();
                double start = index > 0 || route.Capped ? bendTrim : 0.0;
                double end = index + 2 < points.Count ? length - bendTrim : length;
                if (index == route.ValveLeg && !double.IsNaN(route.ValveAt))
                {
                    Put(placed, route, Valve, from + (unit * route.ValveAt), unit, s, s);
                    cuts.Add(route.ValveAt - valveHalf);
                    cuts.Add(route.ValveAt + valveHalf);
                }

                List<double> flanges = new List<double>();
                if (route.Main)
                {
                    foreach (double bulkhead in route.Bulkheads)
                    {
                        flanges.Add(Math.Abs(bulkhead - from.X));
                    }
                }

                List<(double, double)> runs = new List<(double, double)>();
                if (cuts.Count == 2)
                {
                    runs.Add((start, cuts[0]));
                    runs.Add((cuts[1], end));
                }
                else
                {
                    runs.Add((start, end));
                }

                foreach ((double a, double b) in runs)
                {
                    List<double> joints = new List<double> { a };
                    foreach (double flange in flanges)
                    {
                        if (flange > a + 0.3 && flange < b - 0.3)
                        {
                            joints.Add(flange);
                        }
                    }

                    joints.Add(b);
                    joints.Sort();
                    for (int joint = 0; joint + 1 < joints.Count; joint++)
                    {
                        double low = joints[joint];
                        double high = joints[joint + 1];
                        if (high - low < 0.05)
                        {
                            continue;
                        }

                        int lengths = Math.Max(1, (int)Math.Ceiling((high - low) / FlangeSpan));
                        double each = (high - low) / lengths;
                        for (int piece = 0; piece < lengths; piece++)
                        {
                            double middle = low + ((piece + 0.5) * each);
                            Put(placed, route, Pipe, from + (unit * middle), unit, (float)each, s);
                            if (piece > 0 || joint > 0)
                            {
                                Put(placed, route, Flange, from + (unit * (low + (piece * each))), unit, s, s);
                            }
                        }
                    }
                }

                if (index + 2 == points.Count)
                {
                    // Into an engine at a flange, or into its main at a tee.
                    Put(placed, route, route.Flanged ? Flange : Bend, route.Flanged ? to - (unit * 0.02) : to, unit, s, s);
                }

                // Its hangers, on a level leg, up to the deckhead's beams.
                if (Math.Abs(way.Y) < 0.01 && length > HangerSpan * 0.5)
                {
                    int hangers = Math.Max(1, (int)Math.Floor(length / HangerSpan));
                    for (int hanger = 0; hanger < hangers; hanger++)
                    {
                        Vec3 at = from + (unit * (length * (hanger + 0.5) / hangers));
                        double deck = Machinery.Deckhead(layout, new Vec2(at.X, at.Z), at.Y - 0.49);
                        double foot = at.Y + r + (0.05 * s);
                        double reach = deck - Machinery.Beams - foot;
                        if (double.IsNaN(deck) || reach < 0.05)
                        {
                            continue;
                        }

                        Put(placed, route, Clip, at, unit, s, s);
                        Vector3 place = Axes.Point(new Vec3(at.X, foot, at.Z));
                        Vector3 along = Axes.Point(unit);
                        placed.Add(new Placed { Part = Rod, Room = route.Room, Place = Fittings.Stand(place, along, -Vector3.Cross(along, Vector3.up), Vector3.up, new Vector3(1f, 1f, (float)reach)) });
                    }
                }
            }
        }

        /// <summary>A part laid along a way through a point, drawn long along it and thick across it; its up is the world's on a level leg, else the route's side.</summary>
        private static void Put(List<Placed> placed, Route route, string part, Vec3 at, Vec3 way, float along, float across)
        {
            Vector3 x = Axes.Point(way).normalized;
            Vector3 up = Mathf.Abs(x.y) < 0.7f ? Vector3.up : Axes.Point(route.Side).normalized;
            up = (up - (x * Vector3.Dot(up, x))).normalized;
            Vector3 forward = Vector3.Cross(x, up);
            placed.Add(new Placed { Part = part, Room = route.Room, Place = Fittings.Stand(Axes.Point(at), x, -forward, up, new Vector3(along, across, across)) });
        }

        private static void Add(List<Vec3> points, Vec3 point)
        {
            if (points.Count > 0 && points[points.Count - 1].DistanceTo(point) < 0.05)
            {
                return;
            }

            // A point in line with the two before it only lengthens the leg.
            if (points.Count > 1)
            {
                Vec3 a = points[points.Count - 2];
                Vec3 b = points[points.Count - 1];
                Vec3 first = (b - a) / (b - a).Length();
                Vec3 second = (point - b) / (point - b).Length();
                if (first.Dot(second) > 0.9999)
                {
                    points[points.Count - 1] = point;
                    return;
                }
            }

            points.Add(point);
        }

        private static int Nearest(List<double> lines, double y)
        {
            int best = 0;
            for (int index = 1; index < lines.Count; index++)
            {
                if (Math.Abs(lines[index] - y) < Math.Abs(lines[best] - y) - 1e-6)
                {
                    best = index;
                }
            }

            return best;
        }

        private static double Clamp(double value, double low, double high)
        {
            return Math.Max(low, Math.Min(high, value));
        }

        private static Rect2 Intersection(Rect2 a, Rect2 b)
        {
            Vec2 low = new Vec2(Math.Max(a.Position.X, b.Position.X), Math.Max(a.Position.Y, b.Position.Y));
            Vec2 high = new Vec2(Math.Min(a.End.X, b.End.X), Math.Min(a.End.Y, b.End.Y));
            return new Rect2(low, new Vec2(Math.Max(0.0, high.X - low.X), Math.Max(0.0, high.Y - low.Y)));
        }

        /// <summary>How far a point is from a segment.</summary>
        private static double Distance(Vec3 point, Vec3 from, Vec3 to)
        {
            Vec3 way = to - from;
            double t = Clamp((point - from).Dot(way) / Math.Max(way.LengthSquared(), 1e-9), 0.0, 1.0);
            return point.DistanceTo(from + (way * t));
        }
    }
}
