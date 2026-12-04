using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The cornice where the walls of a fine room meet its deckhead: a coved band, a fillet
    /// and a fascia under it, along every wall of hers that rises to the deckhead round a
    /// dining saloon, a public room, a landing, a first-class corridor or a wheelhouse, in
    /// the paint of its deckhead. The Godot game draws none — its fine rooms' ceilings meet
    /// their panelling square —; a room panelled in 1912 had one, and it hides the seam.
    /// Not along her shell, whose plating leans and curves under the deck. From her data
    /// alone (RoomSides), ship space, the sim's axes, until Draw turns each corner (Axes).
    /// </summary>
    public static class Cornices
    {
        /// <summary>How far apart along a wall its height and its backing are looked at.</summary>
        public const double Step = 0.1;

        /// <summary>A cornice runs no shorter than this.</summary>
        public const double Shortest = 0.3;

        /// <summary>How far down the wall a cornice reaches: what of the wall must stand behind it.</summary>
        public const double Drop = 0.16;

        /// <summary>
        /// Its profile, from the wall under it round to the deckhead, as (how far out of the
        /// wall, how far over the deckhead's underside): a fillet, a fascia, a step, the cove in
        /// four facets, and a lip on the deckhead. 160 mm down the wall, 165 mm out along the deckhead.
        /// </summary>
        public static readonly Vector2[] Profile =
        {
            new Vector2(0f, -0.16f), new Vector2(0.02f, -0.16f), new Vector2(0.02f, -0.13f), new Vector2(0.035f, -0.12f),
            new Vector2(0.0504f, -0.0625f), new Vector2(0.0687f, -0.0387f), new Vector2(0.0925f, -0.0204f),
            new Vector2(0.15f, -0.005f), new Vector2(0.165f, -0.005f), new Vector2(0.165f, 0f),
        };

        /// <summary>One run of cornice along a wall: its ends at the deckhead's underside on the wall's face, the way into the room from it, its paint.</summary>
        public readonly struct Run
        {
            public readonly Vec3 From;
            public readonly Vec3 To;
            public readonly Vec2 Inward;
            public readonly ShipPaint Paint;
            public readonly int Room;

            public Run(Vec3 from, Vec3 to, Vec2 inward, ShipPaint paint, int room)
            {
                From = from;
                To = to;
                Inward = inward;
                Paint = paint;
                Room = room;
            }
        }

        /// <summary>Whether a room of a kind has a cornice.</summary>
        public static bool Has(RoomKind kind)
        {
            return kind == RoomKind.Dining || kind == RoomKind.Public || kind == RoomKind.Staircase
                || kind == RoomKind.FirstCorridor || kind == RoomKind.Helm;
        }

        /// <summary>
        /// Every run of cornice of her rooms, room by room in her layout's order; given two
        /// numbers, only those of the rooms from the one and short of the other (BodyRun).
        /// </summary>
        public static List<Run> Of(ShipLayout layout, RoomLining linings, CellMap cells, Func<Vector3, bool>? indoors, DrawnApart? apart = null, int fromRoom = 0, int toRoom = int.MaxValue)
        {
            return Of(layout, linings, cells, indoors, apart, fromRoom, toRoom, null);
        }

        /// <summary>Her rooms' cornices (Of), what stands near each room found in a neighbourhood given — one thread's, as a worker drawing her body keeps one (ShipDrawing.Sorting, #312) — or made for it.</summary>
        public static List<Run> Of(ShipLayout layout, RoomLining linings, CellMap cells, Func<Vector3, bool>? indoors, DrawnApart? apart, int fromRoom, int toRoom, Neighbourhood? neighbourhood)
        {
            List<Run> runs = new List<Run>();
            neighbourhood ??= new Neighbourhood(layout);
            for (int index = Math.Max(0, fromRoom); index < Math.Min(toRoom, layout.Rooms.Count); index++)
            {
                if (!Has(linings.Kinds[index]))
                {
                    continue;
                }

                ShipRoom room = layout.Rooms[index];
                ShipPaint paint = DeckheadBeams.Paint(linings.OfRoom(index, cells).Overhead);
                ShipLayout near = neighbourhood.Near(room.Area, 1.0);
                foreach (RoomSides.Side side in RoomSides.Of(near, room, indoors))
                {
                    if (side.Hull || side.Walls.Count == 0)
                    {
                        continue;
                    }

                    Along(near, side, apart, point => !DeckheadBeams.Between(near, room, point.X, point.Z, point.Y + Drop + 0.05 + ShipDrawing.DeckThickness), (from, to, under) =>
                    {
                        double up = under - room.FloorHeight;
                        runs.Add(new Run(side.At(from, up), side.At(to, up), -side.Outward, paint, index));
                    });
                }
            }

            return runs;
        }

        /// <summary>The stretches of a side under one deckhead of its own room's with a wall behind them up to it, each with that deckhead's underside.</summary>
        private static void Along(ShipLayout layout, RoomSides.Side side, DrawnApart? apart, Func<Vec3, bool> mine, Action<double, double, double> found)
        {
            ShipRoom room = side.Room;
            int count = Math.Max(1, (int)Math.Ceiling(side.Length / Step));
            double start = double.NaN;
            double head = double.NaN;
            double last = double.NaN;
            for (int index = 0; index <= count + 1; index++)
            {
                double under = double.NaN;
                double along = side.From + (side.Length * index / count);
                if (index <= count)
                {
                    Vec3 at = side.At(along, 0.0, 0.05);
                    ShipPlatform? over = DeckheadBeams.Over(layout, new Vec2(at.X, at.Z), room.FloorHeight);
                    if (over != null && !over.Slab && (apart == null || !apart.Platforms.Contains(over))
                        && mine(new Vec3(at.X, over.Height - ShipDrawing.DeckThickness - Drop - 0.05, at.Z)))
                    {
                        under = over.Height - ShipDrawing.DeckThickness;
                        double top = under - room.FloorHeight;
                        double half = Step * 0.5;
                        if (!side.Backed(Math.Max(side.From, along - half), Math.Min(side.To, along + half), top - Drop - 0.02, top - 0.01))
                        {
                            under = double.NaN;
                        }
                    }
                }

                if (!double.IsNaN(start) && (double.IsNaN(under) || Math.Abs(under - head) > 0.005))
                {
                    if (last - start >= Shortest)
                    {
                        found(start, last, head);
                    }

                    start = double.NaN;
                }

                if (!double.IsNaN(under) && double.IsNaN(start))
                {
                    start = along;
                    head = under;
                }

                last = along;
            }
        }

        /// <summary>Runs of cornice into a builder, each in its own paint whatever the room's coat would make of it, never cut at a dado.</summary>
        public static void Draw(MeshBuilder mesh, IEnumerable<Run> runs)
        {
            Func<Vector3, Vector3, int, float, int>? coat = mesh.Coat;
            mesh.Coat = null;
            foreach (Run run in runs)
            {
                mesh.Moulding((int)run.Paint, Axes.Point(run.From), Axes.Point(run.To), Axes.Point(new Vec3(run.Inward.X, 0.0, run.Inward.Y)), Profile, Vector2.zero, true);
            }

            mesh.Coat = coat;
        }
    }
}
