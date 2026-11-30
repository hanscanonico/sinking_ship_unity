using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a broken railing span leaves (the Godot game's RailingRemains): at each of its
    /// ends the top rail's stub drooping from the post it hung on, torn ragged at its tip,
    /// and the middle rails' ends hanging out over the side — or, where no span still standing
    /// shares that post, the post snapped off low, torn at its top — and near one end a
    /// stanchion bent out over the side from its foot. Her railings are painted iron
    /// (ShipPaint.Rail), so its broken ends are torn shreds of iron where the Godot game's
    /// teak cap rail splintered. Nothing reaches more than Stub into the span or stands
    /// inboard of its line, so nothing drawn seems to bar the gap the rules leave open. Drawn
    /// only, in her ship space, in the sim's axes until Axes turns each point.
    /// </summary>
    public static class RailingRemains
    {
        /// <summary>How far into the span a stub reaches, at most, and at most this share of it.</summary>
        public const double Stub = 0.35;
        public const double StubShare = 0.2;

        /// <summary>How far the top rail's stub droops, and a middle rail's end hangs, from level, in radians; how long the upper and the lower middle rail's ends hang.</summary>
        public const double Droop = 0.35;
        public const double Hang = 1.1;
        public const double HangLength = 0.45;
        public const double LowHangLength = 0.3;

        /// <summary>A post's stump, and the bent stanchion: how far it leans out past upright, and the share of the railing's height left of it.</summary>
        public const double Stump = 0.28;
        public const double BentLean = 0.95;
        public const double BentShare = 0.8;

        /// <summary>The shreds torn at a broken end: how many, how long, how thick, how far they fan, in radians.</summary>
        public const int Shreds = 3;
        public const double Shred = 0.1;
        public const float ShredThickness = 0.012f;
        public const double ShredFan = 0.45;

        /// <summary>How near two railings' ends lie to share a post, in metres.</summary>
        public const double Sliver = 1e-4;

        /// <summary>
        /// Which ends of a railing span — bit 0 its From, bit 1 its To — hang on a post still
        /// standing: another span at the same height, none of those gone, ends there too.
        /// </summary>
        public static int Held(ShipLayout layout, int index, ICollection<int> gone)
        {
            ShipRailing railing = layout.Railings[index];
            double height = layout.Platforms[railing.Platform].Height;
            Dictionary<(long, long), List<int>> filed = Filed(layout);
            int ends = 0;
            for (int end = 0; end < 2; end++)
            {
                Vec2 at = end == 0 ? railing.From : railing.To;
                (long x, long y) square = Square(at);
                for (long dx = -1; dx <= 1; dx++)
                {
                    for (long dy = -1; dy <= 1; dy++)
                    {
                        if (!filed.TryGetValue((square.x + dx, square.y + dy), out List<int>? near))
                        {
                            continue;
                        }

                        foreach (int other in near)
                        {
                            ShipRailing beside = layout.Railings[other];
                            if (other != index && !gone.Contains(other)
                                && Math.Abs(layout.Platforms[beside.Platform].Height - height) <= Sliver
                                && (Near(beside.From, at) || Near(beside.To, at)))
                            {
                                ends |= 1 << end;
                            }
                        }
                    }
                }
            }

            return ends;
        }

        /// <summary>Per layout, its railings by the metre square each end lies in: filed once.</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ShipLayout, Dictionary<(long, long), List<int>>> Ends
            = new System.Runtime.CompilerServices.ConditionalWeakTable<ShipLayout, Dictionary<(long, long), List<int>>>();

        private static Dictionary<(long, long), List<int>> Filed(ShipLayout layout)
        {
            lock (Ends)
            {
                if (Ends.TryGetValue(layout, out Dictionary<(long, long), List<int>>? filed))
                {
                    return filed;
                }

                filed = new Dictionary<(long, long), List<int>>();
                for (int index = 0; index < layout.Railings.Count; index++)
                {
                    foreach (Vec2 end in new[] { layout.Railings[index].From, layout.Railings[index].To })
                    {
                        (long, long) square = Square(end);
                        if (!filed.TryGetValue(square, out List<int>? list))
                        {
                            filed[square] = list = new List<int>();
                        }

                        if (list.Count == 0 || list[list.Count - 1] != index)
                        {
                            list.Add(index);
                        }
                    }
                }

                Ends.Add(layout, filed);
                return filed;
            }
        }

        private static (long, long) Square(Vec2 point)
        {
            return ((long)Math.Floor(point.X), (long)Math.Floor(point.Y));
        }

        /// <summary>The way out over the side from a railing span, in her ship plane: away from the middle of the deck it stands on.</summary>
        public static Vec2 Outward(ShipLayout layout, ShipRailing railing)
        {
            Vec2 along = (railing.To - railing.From).Normalized();
            Vec2 outward = along.Orthogonal();
            if ((layout.Platforms[railing.Platform].Area.GetCenter() - railing.From).Dot(outward) > 0.0)
            {
                outward = outward * -1.0;
            }

            return outward;
        }

        /// <summary>How far into its span a railing's remains reach from either end.</summary>
        public static double Reach(ShipRailing railing)
        {
            return Math.Min(Stub, (railing.To - railing.From).Length() * StubShare);
        }

        /// <summary>The remains of a railing span into a mesh, its ends held as Held has them, as high as the rules have a railing stand.</summary>
        public static void Draw(MeshBuilder mesh, ShipLayout layout, int index, int held, double railingHeight)
        {
            ShipRailing railing = layout.Railings[index];
            double deck = layout.Platforms[railing.Platform].Height;
            Vec2 span = railing.To - railing.From;
            if (span.LengthSquared() < 1e-8)
            {
                return;
            }

            Vec2 along = span.Normalized();
            Vec2 outward = Outward(layout, railing);
            double reach = Reach(railing);
            Vec3 outwards = new Vec3(outward.X, 0.0, outward.Y);
            for (int end = 0; end < 2; end++)
            {
                Vec2 at = end == 0 ? railing.From : railing.To;
                Vec2 inward = end == 0 ? along : along * -1.0;
                Vec3 into = new Vec3(inward.X, 0.0, inward.Y);
                Vec3 foot = new Vec3(at.X, deck, at.Y);

                // A little twist per end, so no two breaks look stamped from one die.
                double twist = Math.Sin((index * 2.3) + (end * 1.7));
                if ((held & (1 << end)) != 0)
                {
                    Stubs(mesh, foot, into, outwards, reach, twist, railingHeight);
                }
                else
                {
                    Snapped(mesh, foot, into, twist);
                }
            }

            Vec2 bent = railing.From + (along * reach);
            Bent(mesh, new Vec3(bent.X, deck, bent.Y), outwards, railingHeight);
        }

        /// <summary>
        /// The top rail's stub drooping from the post at a foot into the span, torn at its tip,
        /// and the middle rails' ends hanging out over the side.
        /// </summary>
        private static void Stubs(MeshBuilder mesh, Vec3 foot, Vec3 into, Vec3 outward, double reach, double twist, double height)
        {
            int paint = (int)ShipPaint.Rail;
            Basis droop = new Basis(into.Cross(Vec3.Up).Normalized(), -Droop * (1.0 + (twist * 0.3)));
            Vec3 direction = (droop * into).Normalized();
            Vec3 root = foot + (Vec3.Up * (height - (ShipDrawing.RailThickness * 0.5)));
            Vec3 tip = root + (direction * reach);
            mesh.Rod(paint, Axes.Point(root), Axes.Point(tip), ShipDrawing.RailThickness);
            Torn(mesh, tip, direction, twist);

            // The upper middle rail's end hangs out and down; the lower one's, shorter, more in.
            double top = height - (ShipDrawing.RailThickness * 0.5);
            Vec3 hang = ((into * (Math.Cos(Hang) * 0.4)) + (outward * 0.5) + (Vec3.Down * Math.Sin(Hang))).Normalized();
            Vec3 upper = foot + (Vec3.Up * (top * 0.66));
            mesh.Rod(paint, Axes.Point(upper), Axes.Point(upper + (hang * HangLength)), ShipDrawing.RailThickness * 0.5f);
            Vec3 sags = ((into * 0.3) + (outward * 0.3) + (Vec3.Down * (0.9 + (twist * 0.1)))).Normalized();
            Vec3 lower = foot + (Vec3.Up * (top * 0.33));
            mesh.Rod(paint, Axes.Point(lower), Axes.Point(lower + (sags * LowHangLength)), ShipDrawing.RailThickness * 0.5f);
        }

        /// <summary>A post snapped off at a foot, torn at its top.</summary>
        private static void Snapped(MeshBuilder mesh, Vec3 foot, Vec3 into, double twist)
        {
            Vec3 top = foot + (Vec3.Up * (Stump * (1.0 + (twist * 0.2))));
            mesh.Rod((int)ShipPaint.Rail, Axes.Point(foot), Axes.Point(top), ShipDrawing.RailThickness * 0.8f);
            Torn(mesh, top, (Vec3.Up + (into * 0.3)).Normalized(), twist);
        }

        /// <summary>A stanchion standing at a base bent out over the side.</summary>
        private static void Bent(MeshBuilder mesh, Vec3 foot, Vec3 outward, double height)
        {
            Vec3 knee = foot + (Vec3.Up * 0.12);
            Vec3 lean = ((Vec3.Up * Math.Cos(BentLean)) + (outward * Math.Sin(BentLean))).Normalized();
            float thickness = ShipDrawing.RailThickness * 0.8f;
            mesh.Rod((int)ShipPaint.Rail, Axes.Point(foot), Axes.Point(knee), thickness);
            mesh.Rod((int)ShipPaint.Rail, Axes.Point(knee), Axes.Point(knee + (lean * height * BentShare)), thickness);
        }

        /// <summary>Shreds of iron fanning out of a broken end at a tip along a way.</summary>
        private static void Torn(MeshBuilder mesh, Vec3 tip, Vec3 direction, double twist)
        {
            Vec3 side = direction.Cross(Vec3.Up);
            if (side.LengthSquared() < 0.01)
            {
                side = direction.Cross(Vec3.Right);
            }

            side = side.Normalized();
            for (int index = 0; index < Shreds; index++)
            {
                double fan = ((index - ((Shreds - 1) * 0.5)) * ShredFan) + (twist * 0.2);
                // Fanned up and down the rail's own plane, never in over her deck.
                Basis bend = new Basis(side, fan);
                Vec3 way = (bend * direction).Normalized();
                double length = Shred * (0.7 + (0.3 * Math.Abs(Math.Sin((index * 1.9) + (twist * 3.0)))));
                Vec3 from = tip - (direction * 0.02) + (direction.Cross(side).Normalized() * ((index - 1) * ShredThickness));
                mesh.Rod((int)ShipPaint.Rail, Axes.Point(from), Axes.Point(from + (way * length)), ShredThickness, 4);
            }
        }

        private static bool Near(Vec2 a, Vec2 b)
        {
            return Math.Abs(a.X - b.X) <= Sliver && Math.Abs(a.Y - b.Y) <= Sliver;
        }
    }
}
