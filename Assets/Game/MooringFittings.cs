using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What she is anchored and moored by, on the open deck at her ends (EndDeck), placed by
    /// rules on her data as the Godot game places it (ShipFittings' ground tackle,
    /// MooringGear): at her bow her anchor cable, led along the deck from each cable holder's
    /// forward face to its hawse pipe — or, where she has none, from a hawse pipe each side
    /// of her stem aft to a spurling pipe —, every link of it laid (tools/models/mooring.py's
    /// chain_cable, a fathom at a time); at each end, either side, a pair of mooring bitts as
    /// near the end as fits, and a coil of line flaked down beside it, its end led toward
    /// them. None of it is in her data's blockers, so all of it lies under a step over its
    /// deck, where bodies walk: wholly on the deck, outdoors, clear of every blocker and stair
    /// (EndDeck.Bare), of the cable, of each other, and ClearOf where a seat starts or a
    /// boarding ladder comes over her side. Drawn only (D6).
    /// </summary>
    public static class MooringFittings
    {
        public const string Bitts = "mooring_bitts";
        public const string Coil = "rope_coil";
        public const string Pipe = "deck_pipe";
        public const string Chain = "chain_cable";

        private static readonly string[] Parts = { Bitts, Coil, Pipe, Chain };

        /// <summary>The bitts' and the coil's boxes over all about their pivots, in her plan: along her (x) and across her.</summary>
        public static readonly Rect2 BittsBox = new Rect2(-0.42, -0.15, 0.84, 0.3);
        public const double BittsTall = 0.3;
        public static readonly Rect2 CoilBox = new Rect2(-0.29, -0.3, 0.81, 0.59);
        public const double CoilTall = 0.14;

        /// <summary>How far in from the deck's end a pair of bitts stands, and in from her side; tried BittsStep further in each time, BittsTries times.</summary>
        public const double BittsFromEnd = 1.6;
        public const double BittsIn = 0.3;
        public const double BittsStep = 0.4;
        public const int BittsTries = 11;

        /// <summary>How much further from the end, and in from her side, a pair's coil lies.</summary>
        public const double CoilAlong = 1.0;
        public const double CoilIn = 0.5;

        /// <summary>How near where a seat starts, or a boarding ladder comes aboard, none of it lies.</summary>
        public const double ClearOf = 1.0;

        /// <summary>The model's fathom of cable, and its pipe's flange: a hawse pipe's, a spurling pipe's smaller.</summary>
        public const double Fathom = 1.0;
        public const double HawseRadius = 0.2;
        public const double SpurlingRadius = 0.13;
        public const double PipeRise = 0.07;

        /// <summary>How far either side of its line, and how high, a cable's links reach (mooring.py's links: on edge, the stud between).</summary>
        public const double ChainHalf = 0.11;
        public const double ChainTall = 0.22;

        /// <summary>The least a fore deck takes ground tackle on, along her and across her; how far round the cable the deck has to be bare.</summary>
        public const double TackleLong = 5.0;
        public const double TackleWide = 4.0;
        public const double Laid = 0.2;

        /// <summary>
        /// How far short of the deck's end a hawse pipe stands; how much of the deck a cable
        /// holder's hawse pipe keeps outboard of it; how far from the end a spurling pipe may
        /// stand, the furthest first.
        /// </summary>
        public const double HawseIn = 0.8;
        public const double HawseSide = 2.15;
        public static readonly double[] SpurlingIn = { 3.6, 3.0, 2.4, 1.8, 1.2 };

        /// <summary>Her data's name for a cable holder, whose cable is led to its hawse pipe.</summary>
        public const string CableHolder = "cable holder";

        /// <summary>One part set down: which and where.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;

            /// <summary>What it covers of her plan, and how high over its deck.</summary>
            public Rect2 Footprint;
            public double Height;
            public double Tall;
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
                fittings.Add(placed.Part, placed.Place, false);
            }
        }

        /// <summary>Everything placed on her end decks, the ground tackle first.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            Func<Vector3, bool>? indoors = ShipDrawing.Indoors(layout);
            List<Rect2> kept = new List<Rect2>();
            EndDeck? fore = EndDeck.Of(layout, indoors, 1.0);
            if (fore != null)
            {
                Tackle(layout, indoors, fore, placed, kept);
            }

            foreach (double toward in new[] { 1.0, -1.0 })
            {
                EndDeck? deck = toward > 0.0 ? fore : EndDeck.Of(layout, indoors, toward);
                if (deck != null)
                {
                    Moorings(layout, indoors, deck, toward, placed, kept);
                }
            }

            return placed;
        }

        private static void Tackle(ShipLayout layout, Func<Vector3, bool>? indoors, EndDeck fore, List<Placed> placed, List<Rect2> kept)
        {
            Rect2 area = fore.Spread;
            double end = area.End.X;
            if (area.Size.X < TackleLong || area.Size.Y < TackleWide)
            {
                return;
            }

            (double Port, double Starboard)? bow = fore.Across(end - HawseIn);
            if (bow == null)
            {
                return;
            }

            bool held = false;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Name != CableHolder || Math.Abs(blocker.Bottom - fore.Height) > 1e-6 || !fore.Holds(blocker.Area.GetCenter()))
                {
                    continue;
                }

                held = true;
                double line = blocker.Area.GetCenter().Y;
                Vec2 face = new Vec2(blocker.Area.End.X, line);
                Vec2 hawse = new Vec2(Reach(fore, face) - HawseIn, line);
                Vec2 clear = face + new Vec2(Laid, 0.0);
                if (hawse.X <= clear.X || !Lies(layout, indoors, fore, clear, hawse))
                {
                    continue;
                }

                PipeAt(placed, hawse, fore.Height, HawseRadius);
                Cable(placed, hawse, face, fore.Height);
                kept.Add(Box(face, hawse).Grow(Laid));
            }

            if (held)
            {
                return;
            }

            double middle = (bow.Value.Port + bow.Value.Starboard) * 0.5;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Vec2 hawse = new Vec2(end - HawseIn, middle + (side * (bow.Value.Starboard - bow.Value.Port) * 0.33));
                foreach (double spurling in SpurlingIn)
                {
                    Vec2 pipe = new Vec2(end - spurling, middle + (side * 0.45));
                    if (!Lies(layout, indoors, fore, hawse, pipe))
                    {
                        continue;
                    }

                    PipeAt(placed, hawse, fore.Height, HawseRadius);
                    PipeAt(placed, pipe, fore.Height, SpurlingRadius);
                    Cable(placed, hawse, pipe, fore.Height);
                    kept.Add(Box(hawse, pipe).Grow(Laid));
                    break;
                }
            }
        }

        /// <summary>How far forward the deck's pieces carry her line along through a point, each HawseSide outboard of it.</summary>
        private static double Reach(EndDeck deck, Vec2 from)
        {
            double reach = from.X;
            bool carried = true;
            while (carried)
            {
                carried = false;
                foreach (ShipPlatform piece in deck.Pieces)
                {
                    Rect2 area = piece.Area;
                    double outboard = from.Y >= 0.0 ? area.End.Y - from.Y : from.Y - area.Position.Y;
                    if (area.Position.X <= reach + 0.001 && area.End.X > reach + 0.001 && area.Position.Y <= from.Y && from.Y <= area.End.Y
                        && outboard >= HawseSide)
                    {
                        reach = area.End.X;
                        carried = true;
                    }
                }
            }

            return reach;
        }

        /// <summary>Whether a cable between two points of her plan, and the pipes at its ends, lies all along on the deck, outdoors and bare.</summary>
        private static bool Lies(ShipLayout layout, Func<Vector3, bool>? indoors, EndDeck deck, Vec2 from, Vec2 to)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(from.DistanceTo(to) / 0.25));
            for (int step = 0; step <= steps; step++)
            {
                Vec2 at = from + ((to - from) * ((double)step / steps));
                Rect2 about = new Rect2(at.X - Laid, at.Y - Laid, Laid * 2.0, Laid * 2.0);
                if (!deck.Bare(layout, about, PipeRise))
                {
                    return false;
                }

                if (indoors != null && indoors(Axes.Point(at.X, deck.Height + 0.5, at.Y)))
                {
                    return false;
                }
            }

            return true;
        }

        private static void PipeAt(List<Placed> placed, Vec2 at, double deck, double radius)
        {
            float across = (float)(radius / HawseRadius);
            Matrix4x4 place = Fittings.Stand(Axes.Point(at.X, deck, at.Y), Way(new Vec2(0.0, 1.0)), Way(new Vec2(1.0, 0.0)), Vector3.up, new Vector3(across, across, 1f));
            placed.Add(new Placed { Part = Pipe, Place = place, Footprint = new Rect2(at.X - radius, at.Y - radius, radius * 2.0, radius * 2.0), Height = deck, Tall = PipeRise });
        }

        /// <summary>A cable laid on the deck between two points of her plan, a fathom at a time, the last drawn short.</summary>
        private static void Cable(List<Placed> placed, Vec2 from, Vec2 to, double deck)
        {
            double length = from.DistanceTo(to);
            if (length <= 1e-6)
            {
                return;
            }

            Vec2 along = (to - from) / length;
            Vec2 outward = new Vec2(along.Y, -along.X);
            int whole = (int)Math.Floor(length / Fathom);
            double rest = length - (whole * Fathom);
            for (int index = 0; index <= whole; index++)
            {
                double reach = index < whole ? Fathom : rest;
                if (reach < 0.05)
                {
                    continue;
                }

                Vec2 at = from + (along * (index * Fathom));
                Matrix4x4 place = Fittings.Stand(Axes.Point(at.X, deck, at.Y), Way(along), Way(outward), Vector3.up, new Vector3((float)(reach / Fathom), 1f, 1f));
                placed.Add(new Placed { Part = Chain, Place = place, Footprint = Box(at, at + (along * reach)).Grow(ChainHalf), Height = deck, Tall = ChainTall });
            }
        }

        private static void Moorings(ShipLayout layout, Func<Vector3, bool>? indoors, EndDeck deck, double toward, List<Placed> placed, List<Rect2> kept)
        {
            double end = toward > 0.0 ? deck.Spread.End.X : deck.Spread.Position.X;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                for (int step = 0; step < BittsTries; step++)
                {
                    double x = end - (toward * (BittsFromEnd + (BittsStep * step)));
                    double edge = Edge(deck, x, side);
                    if (double.IsNaN(edge))
                    {
                        continue;
                    }

                    Vec2 bitts = new Vec2(x, edge - (side * BittsIn));
                    Rect2 footprint = Moved(BittsBox, bitts, 1.0);
                    if (!Fits(layout, indoors, deck, footprint, BittsTall, placed, kept))
                    {
                        continue;
                    }

                    Vec2 forward = new Vec2(1.0, 0.0);
                    placed.Add(new Placed { Part = Bitts, Place = Fittings.Stand(Axes.Point(bitts.X, deck.Height, bitts.Y), Way(forward), Way(new Vec2(0.0, -1.0)), Vector3.up), Footprint = footprint, Height = deck.Height, Tall = BittsTall });

                    // Its end led toward the bitts: forward at her bow, aft at her stern.
                    Vec2 coil = new Vec2(x - (toward * CoilAlong), edge - (side * CoilIn));
                    Rect2 coiled = Moved(CoilBox, coil, toward);
                    if (Fits(layout, indoors, deck, coiled, CoilTall, placed, kept))
                    {
                        Vec2 lead = new Vec2(toward, 0.0);
                        Matrix4x4 place = Fittings.Stand(Axes.Point(coil.X, deck.Height, coil.Y), Way(lead), Way(new Vec2(lead.Y, -lead.X)), Vector3.up);
                        placed.Add(new Placed { Part = Coil, Place = place, Footprint = coiled, Height = deck.Height, Tall = CoilTall });
                    }

                    break;
                }
            }
        }

        /// <summary>Her side's line on a side along a pair of bitts at x: the furthest in the deck reaches over its length; NaN where it does not.</summary>
        private static double Edge(EndDeck deck, double x, double side)
        {
            (double Port, double Starboard)? fore = deck.Across(x + BittsBox.End.X);
            (double Port, double Starboard)? aft = deck.Across(x + BittsBox.Position.X);
            if (fore == null || aft == null)
            {
                return double.NaN;
            }

            return side > 0.0 ? Math.Min(fore.Value.Starboard, aft.Value.Starboard) : Math.Max(fore.Value.Port, aft.Value.Port);
        }

        private static bool Fits(ShipLayout layout, Func<Vector3, bool>? indoors, EndDeck deck, Rect2 area, double tall, List<Placed> placed, List<Rect2> kept)
        {
            Vec2 middle = area.GetCenter();
            if (!deck.Bare(layout, area, tall) || (indoors != null && indoors(Axes.Point(middle.X, deck.Height + tall, middle.Y))))
            {
                return false;
            }

            foreach (Rect2 rect in kept)
            {
                if (rect.Intersects(area))
                {
                    return false;
                }
            }

            foreach (Placed other in placed)
            {
                if (other.Part != Pipe && other.Part != Chain && other.Footprint.Intersects(area))
                {
                    return false;
                }
            }

            Rect2 room = area.Grow(ClearOf);
            foreach (Vec3 spawn in layout.Spawns)
            {
                if (Math.Abs(spawn.Y - deck.Height) < 1e-4 && room.HasPoint(new Vec2(spawn.X, spawn.Z)))
                {
                    return false;
                }
            }

            foreach (ShipLadder ladder in layout.Ladders)
            {
                Rect2 rungs = Box(ladder.From, ladder.To).Grow(EndDeck.Sliver);
                if (Math.Abs(layout.Platforms[ladder.Platform].Height - deck.Height) < 1e-4 && room.Intersects(rungs))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A box about a pivot moved to a point of her plan, turned half round where toward is aft.</summary>
        private static Rect2 Moved(Rect2 box, Vec2 at, double toward)
        {
            Rect2 turned = toward > 0.0 ? box : new Rect2(-box.End.X, -box.End.Y, box.Size.X, box.Size.Y);
            return new Rect2(at.X + turned.Position.X, at.Y + turned.Position.Y, turned.Size.X, turned.Size.Y);
        }

        private static Rect2 Box(Vec2 a, Vec2 b)
        {
            return new Rect2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        /// <summary>A way of her plan as a way in Unity's axes.</summary>
        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }
    }
}
