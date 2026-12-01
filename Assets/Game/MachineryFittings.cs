using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her machinery spaces dressed (Machinery says what is where), in the models of
    /// tools/models/machinery.py: an engine's box in so many cylinders' bays along it (Machinery.
    /// Bays), each scaled along its axes to its share of the box, its driver's controls on its
    /// after face; a condenser's or a pump's box in its model scaled to the box; a boiler's box
    /// as a Scotch boiler lying along it, its shell as high as the box is broad, the uptake
    /// over it to the box's top, and a furnace front on each fired end; a boiler set in a
    /// bulkhead as the end of its shell standing Stub out of the bulkhead on its saddles, its
    /// front on it, drawn to its radius — a front's fire, its Fire finish,
    /// left to FurnaceFires, which puts it out as the water comes; a turbine's box as a
    /// low-pressure turbine, its shaft along her. On their walls: a pipe along each
    /// side her shell is beyond over a head's height, clear of her stairs; a gauge board and
    /// fire buckets on the after bulkhead; and in a boiler room the coal heaped against its
    /// forward bulkhead, the cross bunker's, up to CoalHeap but in its doorways, a shovel and a
    /// rake hung on it. Everything stands inside its box or no deeper on its wall than a wall
    /// fitting: the box is what a body is held off; the model only dresses it (D6). And nothing
    /// stands out through her drawn shell: where her data's box reaches past it — the Titanic's
    /// wing boilers at the turn of her bilge — what dresses it is brought in onto her plating,
    /// a plate's thickness inside it (ShipDrawing.Fitted), as her decks and walls are.
    /// </summary>
    public static class MachineryFittings
    {
        public const string EngineBay = "engine_bay";
        public const string Controls = "engine_controls";
        public const string Auxiliary = "aux_machine";
        public const string Condenser = "condenser";
        public const string Shell = "boiler_shell";
        public const string Front = "boiler_front";
        public const string Uptake = "boiler_uptake";
        public const string SidePipe = "side_pipe";
        public const string Bracket = "pipe_bracket";
        public const string Flange = "pipe_flange";
        public const string GaugeBoard = "gauge_board";
        public const string Buckets = "fire_buckets";
        public const string Coal = "coal_face";
        public const string Tools = "stoking_tools";
        public const string Turbine = "lp_turbine";

        private static readonly string[] Parts =
        {
            EngineBay, Controls, Auxiliary, Condenser, Shell, Front, Uptake, SidePipe, Bracket, Flange, GaugeBoard, Buckets, Coal, Tools, Turbine,
        };

        /// <summary>The box each part is made to: long (its X), deep (its Y) and high (tools/models/machinery.py).</summary>
        public static readonly Vector3 BayBox = new Vector3(2.0f, 2.0f, 3.0f);
        public static readonly Vector3 AuxiliaryBox = new Vector3(1.0f, 1.0f, 1.5f);
        public static readonly Vector3 CondenserBox = new Vector3(4.0f, 1.2f, 2.0f);
        public static readonly Vector3 ShellBox = new Vector3(6.0f, 4.8f, 4.8f);
        public static readonly Vector3 UptakeBox = new Vector3(6.0f, 4.8f, 1.0f);

        /// <summary>The turbine is made along her (its X), its exhaust trunk out to both sides.</summary>
        public static readonly Vector3 TurbineBox = new Vector3(5.6f, 7.6f, 6.6f);

        /// <summary>A front: as wide and as high as its shell is (ShellBox), its circle FrontCircle across, standing FrontDepth out of the shell's end.</summary>
        public const float FrontDepth = 0.12f;
        public const float FrontCircle = 4.7f;

        /// <summary>
        /// How far a boiler set in a bulkhead stands out of it before its front, in metres: the
        /// end of its shell, on the ends of its saddles, the shell model drawn that short (its
        /// length as made between its flat ends). Its front's back within a wall fitting's depth
        /// of the bulkhead, and front and all shallower than a body's radius, so no body standing
        /// at the bulkhead stands in it.
        /// </summary>
        public const float Stub = 0.09f;
        public const float ShellMade = 5.76f;

        /// <summary>How far a boiler set in a bulkhead stands out of it, front and all, at a radius.</summary>
        public static double SetInDepth(double radius)
        {
            return Stub + (radius * FrontDepth * 2.0 / FrontCircle);
        }

        /// <summary>The controls are made for an engine this broad and this high, and drawn smaller on a smaller one; they stand on its after face over its crankcase.</summary>
        public const float ControlsBreadth = 1.4f;
        public const float ControlsDeep = 0.1f;
        public const float CaseShare = 0.24f;

        /// <summary>The pipe along a side her shell is beyond: its height over the floor at most, clear of the deck over it, a bracket every BracketSpan, a flange every FlangeSpan.</summary>
        public const double PipeHeight = 2.1;
        public const double PipeClear = 0.04;
        public const double BracketSpan = 1.5;
        public const double FlangeSpan = 4.0;

        /// <summary>The coal heaped against a bunker's face: how high, in tiles of CoalTile, and the stoking tools' width.</summary>
        public const double CoalHeap = 2.6;
        public const double CoalTile = 1.0;
        public const double ToolsWidth = 0.6;

        /// <summary>One part set down: which, where, and the room it dresses.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipRoom Room = null!;

            /// <summary>The box it dresses, or null for one on a wall.</summary>
            public ShipBlocker? Blocker;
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

            ShipStructure? structure = fittings.Layout.Structure;
            HullShape? shell = structure != null && structure.Sections.Count > 1 ? HullShape.Of(fittings.Layout) : null;
            fittings.Fit = shell != null ? point => ShipDrawing.Fitted(shell, point) : (Func<Vector3, Vector3>?)null;
            try
            {
                foreach (Placed placed in Placements(fittings.Layout))
                {
                    Vec2 middle = placed.Room.Area.GetCenter();
                    Vector3 probe = Axes.Point(middle.X, placed.Room.FloorHeight + 1.0, middle.Y);
                    // A front's fire is FurnaceFires', to burn and to go out.
                    fittings.Add(placed.Part, placed.Place, fittings.Inside(probe), placed.Part == Front ? Finish.Fire : (Finish?)null);
                }
            }
            finally
            {
                fittings.Fit = null;
            }
        }

        /// <summary>Every part her machinery spaces are dressed in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            foreach (Machinery.Space space in Machinery.Of(layout))
            {
                foreach (Machinery.Found found in space.Machines)
                {
                    Machine(found, placed);
                }

                foreach (Machinery.SetIn boiler in space.Boilers)
                {
                    float scale = (float)(boiler.Radius * 2.0 / FrontCircle);
                    float stub = Stub;

                    // The shell's end, its axis out of the bulkhead: across the shell model is the way out.
                    Vec2 into = -boiler.Side.Outward;
                    Vec3 shell = boiler.Side.At(boiler.Along, 0.0, stub * 0.5);
                    Put(placed, space.Room, null, Shell, new Vec2(shell.X, shell.Z), shell.Y, new Vec2(into.Y, -into.X), new Vector3(stub / ShellMade, scale, scale));
                    Vec3 foot = boiler.Side.At(boiler.Along, 0.0, stub);
                    Put(placed, space.Room, null, Front, new Vec2(foot.X, foot.Z), foot.Y, into, Vector3.one * scale);
                }

                Walls(layout, space, placed);
            }

            return placed;
        }

        private static void Machine(Machinery.Found found, List<Placed> placed)
        {
            ShipBlocker box = found.Blocker;
            Rect2 area = box.Area;
            bool alongX = area.Size.X >= area.Size.Y;
            Vec2 along = alongX ? new Vec2(1.0, 0.0) : new Vec2(0.0, 1.0);
            Vec2 facing = alongX ? new Vec2(0.0, -1.0) : new Vec2(1.0, 0.0);
            float length = (float)Math.Max(area.Size.X, area.Size.Y);
            float breadth = (float)Math.Min(area.Size.X, area.Size.Y);
            float height = (float)(box.Top - box.Bottom);
            Vec2 middle = area.GetCenter();
            switch (found.Piece)
            {
                case Machinery.Piece.Engine:
                    {
                        int bays = Machinery.Bays(box);
                        float bay = length / bays;
                        for (int index = 0; index < bays; index++)
                        {
                            Vec2 at = middle + (along * (((index + 0.5) * bay) - (length * 0.5)));
                            Put(placed, found.Room, box, EngineBay, at, box.Bottom, facing, Scale(new Vector3(bay, breadth, height), BayBox));
                        }

                        // The driver's station on its after face, inside the box.
                        float size = Mathf.Min(1f, breadth / ControlsBreadth, height / BayBox.z);
                        Vec2 after = middle - (along * ((length * 0.5) - (ControlsDeep * size)));
                        Put(placed, found.Room, box, Controls, after, box.Bottom + (height * CaseShare), -along, Vector3.one * size);
                        break;
                    }

                case Machinery.Piece.Condenser:
                    Put(placed, found.Room, box, Condenser, middle, box.Bottom, facing, Scale(new Vector3(length, breadth, height), CondenserBox));
                    break;
                case Machinery.Piece.Turbine:
                    // Its shaft along her, whichever way the box is the longer.
                    Put(placed, found.Room, box, Turbine, middle, box.Bottom, new Vec2(0.0, -1.0), Scale(new Vector3((float)area.Size.X, (float)area.Size.Y, height), TurbineBox));
                    break;
                case Machinery.Piece.Auxiliary:
                    Put(placed, found.Room, box, Auxiliary, middle, box.Bottom, facing, Scale(new Vector3(length, breadth, height), AuxiliaryBox));
                    break;
                case Machinery.Piece.Boiler:
                    {
                        float shell = Mathf.Min(height, breadth);
                        Vector3 scale = Scale(new Vector3(length, breadth, shell), ShellBox);
                        Put(placed, found.Room, box, Shell, middle, box.Bottom, facing, scale);
                        if (height - shell > 0.05f)
                        {
                            Put(placed, found.Room, box, Uptake, middle, box.Bottom + shell, facing, Scale(new Vector3(length, breadth, height - shell), UptakeBox));
                        }

                        foreach (Vec2 end in found.Fired)
                        {
                            Vec2 at = middle + (end * ((length * 0.5) - (FrontDepth * scale.x)));
                            Put(placed, found.Room, box, Front, at, box.Bottom, end, new Vector3(breadth / ShellBox.y, scale.x, shell / ShellBox.z));
                        }

                        break;
                    }
            }
        }

        /// <summary>What hangs on a machinery space's walls.</summary>
        private static void Walls(ShipLayout layout, Machinery.Space space, List<Placed> placed)
        {
            ShipRoom room = space.Room;
            bool boilers = space.Machines.Count > 0 && space.Machines[0].Piece == Machinery.Piece.Boiler;
            foreach (RoomSides.Side side in space.Sides)
            {
                if (side.Length < 1.0)
                {
                    continue;
                }

                Vec2 inward = -side.Outward;
                if (side.Hull)
                {
                    Vec3 foot = side.At(side.Middle, 0.0);
                    double deckhead = Machinery.Deckhead(layout, new Vec2(foot.X, foot.Z), room.FloorHeight);
                    double height = Math.Min(PipeHeight, (double.IsNaN(deckhead) ? double.PositiveInfinity : deckhead - room.FloorHeight) - Machinery.Beams - PipeClear - 0.05);
                    if (height >= RoomSides.Headroom)
                    {
                        foreach ((double from, double to) in side.ClearOfStairs(layout, side.From + 0.05, side.To - 0.05, height, 1.0))
                        {
                            Pipe(placed, room, side, from, to, height);
                        }
                    }
                }
                else if (side.Outward.X < 0.0)
                {
                    // The after bulkhead: a gauge board and the fire buckets by its middle, where a wall stands behind them.
                    double board = side.Middle - 0.6;
                    double buckets = side.Middle + 0.6;
                    if (side.Backed(board - 0.4, board + 0.4, 1.2, 1.7))
                    {
                        Vec3 at = side.At(board, 0.0);
                        Put(placed, room, null, GaugeBoard, new Vec2(at.X, at.Z), at.Y, inward, Vector3.one);
                    }

                    if (side.Backed(buckets - 0.45, buckets + 0.45, 0.8, 1.3))
                    {
                        Vec3 at = side.At(buckets, 0.0);
                        Put(placed, room, null, Buckets, new Vec2(at.X, at.Z), at.Y, inward, Vector3.one);
                    }
                }
                else if (boilers && side.Outward.X > 0.0)
                {
                    CoalFace(placed, room, side);
                }
            }
        }

        /// <summary>A pipe along a side from one distance along it to another, at a height over the floor: in lengths between flanges, on its brackets.</summary>
        private static void Pipe(List<Placed> placed, ShipRoom room, RoomSides.Side side, double from, double to, double height)
        {
            Vec2 inward = -side.Outward;
            int lengths = Math.Max(1, (int)Math.Ceiling((to - from) / FlangeSpan));
            double each = (to - from) / lengths;
            for (int index = 0; index < lengths; index++)
            {
                double middle = from + ((index + 0.5) * each);
                Vec3 at = side.At(middle, height);
                Put(placed, room, null, SidePipe, new Vec2(at.X, at.Z), at.Y, inward, new Vector3((float)each, 1f, 1f));
                if (index > 0)
                {
                    Vec3 joint = side.At(from + (index * each), height, 0.08);
                    Put(placed, room, null, Flange, new Vec2(joint.X, joint.Z), joint.Y, inward, Vector3.one);
                }
            }

            int brackets = Math.Max(1, (int)Math.Floor((to - from) / BracketSpan));
            for (int index = 0; index <= brackets; index++)
            {
                double along = from + 0.1 + ((to - from - 0.2) * index / brackets);
                Vec3 at = side.At(along, height);
                Put(placed, room, null, Bracket, new Vec2(at.X, at.Z), at.Y, inward, Vector3.one);
            }
        }

        /// <summary>Coal heaped against a bunker's face up to CoalHeap but in its doorways, its stoking tools hung on it where a wall stands behind them.</summary>
        private static void CoalFace(List<Placed> placed, ShipRoom room, RoomSides.Side side)
        {
            Vec2 inward = -side.Outward;
            int columns = Math.Max(1, (int)Math.Floor(side.Length / CoalTile));
            int rows = Math.Max(1, (int)Math.Round(CoalHeap / CoalTile));
            float wide = (float)(side.Length / columns);
            float high = (float)(CoalHeap / rows);
            for (int column = 0; column < columns; column++)
            {
                double along = side.From + ((column + 0.5) * wide);
                for (int row = 0; row < rows; row++)
                {
                    if (!side.Backed(along - (wide * 0.5), along + (wide * 0.5), row * high, (row + 1) * high))
                    {
                        continue;
                    }

                    Vec3 at = side.At(along, row * high);
                    Put(placed, room, null, Coal, new Vec2(at.X, at.Z), at.Y, inward, new Vector3(wide / (float)CoalTile, 1f, high / (float)CoalTile));
                }
            }

            for (double along = side.From + 0.5; along < side.To - ToolsWidth; along += 0.5)
            {
                if (side.Backed(along - (ToolsWidth * 0.5), along + (ToolsWidth * 0.5), 0.0, 2.0))
                {
                    Vec3 at = side.At(along, 0.0, 0.05);
                    Put(placed, room, null, Tools, new Vec2(at.X, at.Z), at.Y, inward, Vector3.one);
                    break;
                }
            }
        }

        private static Vector3 Scale(Vector3 size, Vector3 made)
        {
            return new Vector3(size.x / made.x, size.y / made.y, size.z / made.z);
        }

        /// <summary>A part set down at a point of her plan and a height, its front facing a way of her plan, scaled along its own axes.</summary>
        private static void Put(List<Placed> placed, ShipRoom room, ShipBlocker? box, string part, Vec2 at, double bottom, Vec2 facing, Vector3 scale)
        {
            Vec2 across = new Vec2(-facing.Y, facing.X);
            Vector3 foot = Axes.Point(new Vec3(at.X, bottom, at.Y));
            Matrix4x4 place = Fittings.Stand(foot, Way(across), Way(facing), Vector3.up, scale);
            placed.Add(new Placed { Part = part, Place = place, Room = room, Blocker = box });
        }

        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }
    }
}
