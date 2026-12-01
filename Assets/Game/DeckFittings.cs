using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What stands on her open decks, on every box DeckFurniture says is a piece of it: the
    /// model of its kind (tools/models/deck.py) set down on the box's foot and scaled along
    /// each of its axes to the box, so its sides stand where the box's do and its top is the
    /// box's (D6) — but a bench's back and arms, which stand over its seat under a step, as
    /// the Godot game's. A skylight's box taller than Raised is a raised skylight: a steel
    /// casing in so many bays, painted white as her houses, up to a skylight of its own
    /// height on it (the Godot game stretches the skylight's teak coaming up the box). A skylight is so many bays along its longer side between its two
    /// ends, a seat locker so many bays, so neither is stretched past its look; a hatch's
    /// coaming under its tarpaulin is drawn CleatOut inside its box all round, in bays of its
    /// boards along it, its tarpaulin tarred and its coaming painted as her houses (Tarred),
    /// and its cleats
    /// stand in that margin at their own size, CleatSpan apart at most, over its battens. A
    /// bench and a locker face away from what stands at their backs (DeckFurniture.BackOf).
    /// The box is what a body is held off; the model only dresses it.
    /// </summary>
    public static class DeckFittings
    {
        public const string SkylightBay = "skylight_bay";
        public const string SkylightEnd = "skylight_end";
        public const string LockerBay = "locker_bay";
        public const string Bench = "deck_bench";
        public const string Hatch = "hatch_cover";
        public const string Cleat = "hatch_cleat";
        public const string Post = "towing_post";
        public const string Casing = "skylight_casing";

        private static readonly string[] Parts = { SkylightBay, SkylightEnd, LockerBay, Bench, Hatch, Cleat, Post, Casing };

        /// <summary>The box each part is made to: long (its X), deep (its Y) and high (tools/models/deck.py).</summary>
        public static readonly Vector3 SkylightBox = new Vector3(1.0f, 1.0f, 0.6f);
        public static readonly Vector3 EndBox = new Vector3(0.06f, 1.0f, 0.6f);
        public static readonly Vector3 LockerBox = new Vector3(0.9f, 0.5f, 0.45f);
        public static readonly Vector3 BenchBox = new Vector3(1.8f, 0.55f, 0.45f);
        public static readonly Vector3 HatchBox = new Vector3(2.0f, 2.0f, 0.6f);
        public static readonly Vector3 PostBox = new Vector3(0.6f, 0.6f, 1.0f);
        public static readonly Vector3 CasingBox = new Vector3(1.0f, 1.0f, 0.5f);

        /// <summary>A skylight's box taller than this is a raised skylight: a casing up to its skylight, SkylightBox's height under the box's top.</summary>
        public const float Raised = 0.8f;

        /// <summary>How far a hatch's cleats stand out of its coaming, how far apart they are at most and how far in from its corners.</summary>
        public const float CleatOut = 0.05f;
        public const float CleatSpan = 0.8f;
        public const float CleatIn = 0.25f;

        /// <summary>How far a hatch's bay runs on under the next, at a join.</summary>
        public const float BayLap = 0.05f;

        /// <summary>How far under the coaming's top its battens' foot is, on the model's coaming (deck.py's BATTEN_DOWN and its bar).</summary>
        public const float BattenFoot = 0.175f;

        /// <summary>A hatch's canvas in tarred tarpaulin, its coaming and battens painted white as her houses; its cleats left dark.</summary>
        public static readonly (Finish From, Finish To)[] Tarred = { (Finish.Canvas, Finish.Tarpaulin), (Finish.Iron, Finish.White) };

        /// <summary>One part set down: which, where, for which box.</summary>
        public sealed class Placed
        {
            public string Part = string.Empty;
            public Matrix4x4 Place;
            public ShipBlocker Blocker = null!;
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
                fittings.Add(placed.Part, placed.Place, false, recoated: placed.Part == Hatch ? Tarred : null);
            }
        }

        /// <summary>The boxes drawn as what stands on her open decks, added to those given: what ShipDrawing leaves to these models.</summary>
        public static void Drawn(ShipLayout layout, ISet<ShipBlocker> into)
        {
            foreach (DeckFurniture.Found found in DeckFurniture.Of(layout))
            {
                into.Add(found.Blocker);
            }
        }

        /// <summary>Every part what stands on her open decks is drawn in, each with its place.</summary>
        public static List<Placed> Placements(ShipLayout layout)
        {
            List<Placed> placed = new List<Placed>();
            foreach (DeckFurniture.Found found in DeckFurniture.Of(layout))
            {
                Place(found, placed);
            }

            return placed;
        }

        private static void Place(DeckFurniture.Found found, List<Placed> placed)
        {
            ShipBlocker blocker = found.Blocker;
            Rect2 area = blocker.Area;
            Vec2 middle = area.GetCenter();
            float height = (float)(blocker.Top - blocker.Bottom);

            // The way its front faces, and its length across that.
            Vec2 outward = found.Facing;
            if (found.Piece != DeckFurniture.Piece.Bench && found.Piece != DeckFurniture.Piece.Locker)
            {
                outward = area.Size.X >= area.Size.Y ? new Vec2(0.0, -1.0) : new Vec2(1.0, 0.0);
            }

            Vec2 along = new Vec2(-outward.Y, outward.X);
            float length = (float)Math.Abs(along.Dot(area.Size));
            float depth = (float)Math.Abs(outward.Dot(area.Size));

            void Put(string part, Vec2 at, Vec2 facing, Vector3 size, Vector3 made, double lift)
            {
                Vec2 across = new Vec2(-facing.Y, facing.X);
                Vector3 scale = new Vector3(size.x / made.x, size.y / made.y, size.z / made.z);
                Vector3 foot = Axes.Point(new Vec3(at.X, blocker.Bottom + lift, at.Y));
                Matrix4x4 place = Fittings.Stand(foot, Way(across), Way(facing), Vector3.up, scale);
                placed.Add(new Placed { Part = part, Place = place, Blocker = blocker });
            }

            switch (found.Piece)
            {
                case DeckFurniture.Piece.Bench:
                    Put(Bench, middle, outward, new Vector3(length, depth, height), BenchBox, 0.0);
                    break;
                case DeckFurniture.Piece.Post:
                    Put(Post, middle, new Vec2(0.0, -1.0), new Vector3((float)area.Size.X, (float)area.Size.Y, height), PostBox, 0.0);
                    break;
                case DeckFurniture.Piece.Locker:
                    Bays(LockerBay, LockerBox, length, depth, height, middle, along, outward, Put);
                    break;
                case DeckFurniture.Piece.Skylight:
                    {
                        // A tall box is a raised skylight: its casing, painted as her houses, up to a skylight of its own height.
                        float casing = height > Raised ? height - SkylightBox.z : 0f;
                        float light = height - casing;
                        if (casing > 0f)
                        {
                            Bays(Casing, CasingBox, length, depth, casing, middle, along, outward, Put);
                        }

                        float end = Math.Min(EndBox.x, length * 0.1f);
                        Bays(SkylightBay, SkylightBox, length - (2f * end), depth, light, middle, along, outward, Put, casing);
                        foreach (double side in new[] { -1.0, 1.0 })
                        {
                            Vec2 at = middle + (along * (side * ((length - end) * 0.5)));
                            Put(SkylightEnd, at, outward, new Vector3(end, depth, light), EndBox, casing);
                        }

                        break;
                    }

                case DeckFurniture.Piece.Hatch:
                    Hatches(length, depth, height, middle, along, outward, Put);
                    break;
            }
        }

        /// <summary>A long piece as so many bays of its made length along it, each drawn to its share.</summary>
        private static void Bays(string part, Vector3 made, float length, float depth, float height, Vec2 middle, Vec2 along, Vec2 outward, Putter put, double lift = 0.0)
        {
            int count = Math.Max(1, (int)Math.Round(length / made.x));
            float bay = length / count;
            for (int index = 0; index < count; index++)
            {
                double offset = ((index + 0.5) * bay) - (length * 0.5);
                put(part, middle + (along * offset), outward, new Vector3(bay, depth, height), made, lift);
            }
        }

        /// <summary>A hatch's coaming under its tarpaulin inside its box by CleatOut, and its cleats round it.</summary>
        private static void Hatches(float length, float depth, float height, Vec2 middle, Vec2 along, Vec2 outward, Putter put)
        {
            float inner = Math.Max(length - (2f * CleatOut), 0.1f);
            float wide = Math.Max(depth - (2f * CleatOut), 0.1f);

            // In bays of its made length, so its boards' seams under the tarpaulin keep their pitch however long it is,
            // each drawn BayLap longer at either end, so the next bay's tarpaulin closes over the join and no coaming shows through it.
            int bays = Math.Max(1, (int)Math.Round(inner / HatchBox.x));
            float bay = inner / bays;
            float lap = bays > 1 ? BayLap : 0f;
            for (int each = 0; each < bays; each++)
            {
                float from = (each * bay) - (each > 0 ? lap : 0f);
                float to = ((each + 1) * bay) + (each < bays - 1 ? lap : 0f);
                double offset = ((from + to) * 0.5) - (inner * 0.5);
                put(Hatch, middle + (along * offset), outward, new Vector3(to - from, wide, height), HatchBox, 0.0);
            }

            float batten = Math.Max(0f, height - (BattenFoot * height / HatchBox.z));
            foreach ((Vec2 face, float span, float off) in new[] { (outward, inner, wide * 0.5f), (-outward, inner, wide * 0.5f), (along, wide, inner * 0.5f), (-along, wide, inner * 0.5f) })
            {
                Vec2 run = new Vec2(-face.Y, face.X);
                float reach = span - (2f * CleatIn);
                int count = reach <= 0f ? 1 : Math.Max(2, (int)Math.Ceiling(reach / CleatSpan) + 1);
                for (int index = 0; index < count; index++)
                {
                    double t = count == 1 ? 0.0 : (-reach * 0.5) + (reach * index / (count - 1));
                    Vec2 at = middle + (face * off) + (run * t);
                    put(Cleat, at, face, Vector3.one, Vector3.one, batten);
                }
            }
        }

        /// <summary>A part set down at a point of her plan facing a way, drawn to a size against the one it is made to, lifted off the box's foot.</summary>
        private delegate void Putter(string part, Vec2 at, Vec2 facing, Vector3 size, Vector3 made, double lift);

        /// <summary>A way of her plan as a way in Unity's axes.</summary>
        private static Vector3 Way(Vec2 way)
        {
            return Axes.Point(new Vec3(way.X, 0.0, way.Y));
        }
    }
}
