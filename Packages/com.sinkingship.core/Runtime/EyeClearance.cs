using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// Where a seat's eye stands over its feet, ducked under what is low over it (the Rust
    /// game's ADR 0079): the numbers and the reckoning EyeRoom asks of her solids, and what the
    /// game's eye (MatchView, EyeDuck) and the tests hold it to. The eye meets her as drawn: a
    /// solid within Near of it is seen through. Nothing of the match reads it: it only places
    /// the eye a scene draws from, and moves no digest.
    /// </summary>
    public static class EyeClearance
    {
        /// <summary>How high over its feet a seat's eye stands where it has the room, in metres (MatchView.EyeHeight).</summary>
        public const double EyeHeight = 1.6;

        /// <summary>The eye's near plane, in metres: what is nearer the camera than this is not drawn, and what is behind it shows through.</summary>
        public const double Near = 0.05;

        /// <summary>How deep under its treads a stair is drawn: its stringers' depth.</summary>
        public const double StairDepth = 0.25;

        /// <summary>The headroom an eye needs over the feet: its height, and its near plane over it.</summary>
        public const double Needed = EyeHeight + Near;

        /// <summary>How far under what is low over it a ducked eye is kept, past its near plane.</summary>
        public const double DuckClear = 0.05;

        /// <summary>
        /// How near the edge of what is low over it the eye is ducked all the way: the near plane
        /// and a tick's walk, so the way drawn between two ticks is ducked where it passes under
        /// the edge.
        /// </summary>
        public const double DuckFull = 0.22;

        /// <summary>How near that edge the eye starts to duck. Under a body's radius: a body a solid holds back never ducks for it.</summary>
        public const double DuckReach = 0.38;

        /// <summary>
        /// The lowest an eye ducks, and where a crawler's stands over its feet: clear in the
        /// lowest space the sim lets a body into, 0.8 m under a deck drawn 0.2 m deep.
        /// </summary>
        public const double CrawlEye = 0.5;

        /// <summary>
        /// The lowest a body standing has its eye ducked: under less the sim has it crawl, or
        /// holds it back. What an eye would stand lower under, it does not duck for before it
        /// is under it.
        /// </summary>
        public const double Stoop = 1.3;

        /// <summary>How far ahead along its going an eye looks for what it will duck under, in seconds.</summary>
        public const double LookAhead = 0.25;

        /// <summary>The farthest ahead it looks, in metres, however fast it goes.</summary>
        public const double Looked = 1.76;

        /// <summary>What a solid of her layout is.</summary>
        public enum SolidKind
        {
            /// <summary>A deck's slab.</summary>
            Platform,

            /// <summary>A stair.</summary>
            Ramp,
            Blocker,
        }

        /// <summary>A solid of her layout, by its kind and its index among those of its kind there.</summary>
        public readonly struct Solid : System.IEquatable<Solid>
        {
            public readonly SolidKind Kind;
            public readonly int Index;

            public Solid(SolidKind kind, int index)
            {
                Kind = kind;
                Index = index;
            }

            public static bool operator ==(Solid a, Solid b) => a.Equals(b);

            public static bool operator !=(Solid a, Solid b) => !a.Equals(b);

            public bool Equals(Solid other) => Kind == other.Kind && Index == other.Index;

            public override bool Equals(object? obj) => obj is Solid other && Equals(other);

            public override int GetHashCode() => ((int)Kind * 1000003) + Index;

            /// <summary>Its kind and index, and a deck's or a blocker's name where it has one: platform 46 "cabin floor", ramp 20, blocker 3.</summary>
            public string Name(ShipLayout layout)
            {
                switch (Kind)
                {
                    case SolidKind.Platform:
                        return Named("platform", Index < layout.Platforms.Count ? layout.Platforms[Index].Name : "");
                    case SolidKind.Ramp:
                        return "ramp " + Index;
                    default:
                        return Named("blocker", Index < layout.Blockers.Count ? layout.Blockers[Index].Name : "");
                }
            }

            public override string ToString() => Kind + " " + Index;

            private string Named(string kind, string name)
            {
                return name.Length == 0 ? kind + " " + Index : kind + " " + Index + " \"" + name + "\"";
            }
        }

        /// <summary>A blocker's top as her layout has it: every one standing whole.</summary>
        public static double AsLaid(int blocker, double top)
        {
            return top;
        }

        /// <summary>
        /// Where the eye of a body with its feet at a point stands: on its own upright, as high as
        /// the world's up (up, unit, in the feet's space) carries it EyeHeight, and no higher than
        /// height (EyeRoom.EyeHeightAt).
        /// </summary>
        public static Vec3 EyeOver(Vec3 feet, Vec3 up, double height)
        {
            return new Vec3(feet.X, feet.Y + Rise(up.Y, height), feet.Z);
        }

        /// <summary>How far up its body's upright an eye stands: as far as the world's up, upY of it along the upright, carries it EyeHeight, at most height.</summary>
        public static double Rise(double upY, double height)
        {
            return SimMath.Min(upY * EyeHeight, height);
        }

        /// <summary>How far along the world's up an eye stands over its feet for that rise: EyeHeight, or only as far as carries it height up its body's upright.</summary>
        public static double Reach(double upY, double height)
        {
            return upY * EyeHeight <= height ? EyeHeight : height / upY;
        }

        /// <summary>Where an eye settles under room (EyeRoom.EyeHeightAt): as high as that, a crawler's no higher than CrawlEye. The eye follows the body down where the sim makes it crawl.</summary>
        public static double Settled(double room, bool crawling)
        {
            return crawling ? SimMath.Min(room, CrawlEye) : room;
        }

        /// <summary>Every solid of a layout, in its order: decks, stairs, blockers.</summary>
        public static IEnumerable<Solid> Solids(ShipLayout layout)
        {
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                yield return new Solid(SolidKind.Platform, index);
            }

            for (int index = 0; index < layout.Ramps.Count; index++)
            {
                yield return new Solid(SolidKind.Ramp, index);
            }

            for (int index = 0; index < layout.Blockers.Count; index++)
            {
                yield return new Solid(SolidKind.Blocker, index);
            }
        }

        /// <summary>A solid's footprint as a rectangle in the ship's x/z plane: a round blocker's square.</summary>
        public static Rect2 Footprint(ShipLayout layout, Solid solid)
        {
            switch (solid.Kind)
            {
                case SolidKind.Platform:
                    return layout.Platforms[solid.Index].Area;
                case SolidKind.Ramp:
                    return layout.Ramps[solid.Index].Area;
                default:
                    ShipBlocker blocker = layout.Blockers[solid.Index];
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                    {
                        return blocker.Area;
                    }

                    return new Rect2(
                        blocker.Centre - new Vec2(blocker.Radius, blocker.Radius),
                        new Vec2(blocker.Radius, blocker.Radius) * 2.0);
            }
        }
    }
}
