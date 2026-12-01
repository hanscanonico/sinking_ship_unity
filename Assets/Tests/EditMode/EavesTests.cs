using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// What looks out of her is drawn in the open air (ShipDrawing.Indoors, Eaves): a cell's box
    /// reaches out to its roof's edge, past its walls, and a wall's outside face once asked about
    /// a point in that strip and went indoors, where the sky does not light it — black with the
    /// sun behind it (#153). Her body's faces and her models' parts are sorted by the same question.
    /// </summary>
    public class EavesTests
    {
        /// <summary>How far apart the points a wall is tried at stand, in metres.</summary>
        private const double Spacing = 0.5;

        private static ShipLayout Ship(string name)
        {
            ShipLayout? layout = new Fleet(DataRoot()).Layout(name);
            Assert.That(layout, Is.Not.Null, "no ship " + name);
            return layout!;
        }

        private static string DataRoot()
        {
            return Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Data");
        }

        [Test]
        public void TheAftWallOfHerSecondClassHouseLooksAtTheOpenAir()
        {
            ShipLayout layout = Ship("titanic");
            Func<Vector3, bool> indoors = ShipDrawing.Indoors(layout)!;

            // The house's aft wall stands at x -74.875 under a roof, and a cell, out to -74.975.
            Assert.That(indoors(Axes.Point(-74.875 - MeshBuilder.Probe, 9.5, 0.0)), Is.False, "before its aft wall");
            Assert.That(indoors(Axes.Point(-74.95, 10.75, 0.0)), Is.False, "under its eaves");
            Assert.That(indoors(Axes.Point(-73.875 + MeshBuilder.Probe, 9.5, 0.0)), Is.True, "behind its aft wall, in the house");
            Assert.That(indoors(Axes.Point(-70.0, 9.5, 0.0)), Is.True, "in the house");
        }

        /// <summary>
        /// Her A deck's house stands most of a metre in from the side of its cell, and past that
        /// side lies her promenade, roofed by her boat deck and open at its side to the sea: the
        /// house's outside walls look out at it and are drawn in the open air, not black on the
        /// indoor layer (#187); inside the house is still indoors.
        /// </summary>
        [Test]
        public void HerPromenadeUnderHerBoatDeckLooksAtTheOpenAir()
        {
            Func<Vector3, bool> indoors = ShipDrawing.Indoors(Ship("titanic"))!;
            foreach (double x in new[] { -10.0, -0.4, 2.5 })
            {
                Assert.That(indoors(Axes.Point(x, 6.9, 8.9125 + MeshBuilder.Probe)), Is.False, "her starboard promenade at x " + x);
                Assert.That(indoors(Axes.Point(x, 6.9, -9.5375 - MeshBuilder.Probe)), Is.False, "her port promenade at x " + x);
            }

            Assert.That(indoors(Axes.Point(-0.4, 6.9, 8.5)), Is.True, "in the house");
        }

        /// <summary>
        /// Forward of her lounge her A deck's house steps in to her corridor's wall, five metres
        /// inside her A deck's cell, and before it, as far forward as its screen, lies her
        /// promenade, which no room holds: its
        /// face is drawn in the open air, as the Godot game draws it (her rooms, not her cells,
        /// say what is indoors over her weather deck; #204); her corridor behind it is indoors.
        /// </summary>
        [Test]
        public void WhatNoRoomHoldsOnHerPromenadeIsTheOpenAir()
        {
            Func<Vector3, bool> indoors = ShipDrawing.Indoors(Ship("titanic"))!;
            foreach (double x in new[] { 5.0, 9.0, 13.0 })
            {
                Assert.That(indoors(Axes.Point(x, 6.9, 4.725 + MeshBuilder.Probe)), Is.False, "her starboard promenade at x " + x);
                Assert.That(indoors(Axes.Point(x, 6.9, 3.5)), Is.True, "her A deck corridor at x " + x);
                Assert.That(indoors(Axes.Point(x, 5.5 + MeshBuilder.Probe, 7.0)), Is.False, "her promenade's deck at x " + x);
                Assert.That(indoors(Axes.Point(x, 8.375 - MeshBuilder.Probe, 7.0)), Is.False, "her promenade's deckhead at x " + x);
                Assert.That(indoors(Axes.Point(x, 5.5 + MeshBuilder.Probe, 9.6)), Is.False, "her promenade's deck by her cell's side at x " + x);
            }
        }

        /// <summary>
        /// Every wall of every ship, tried every half metre along it and up it: where what stands
        /// before it within Eaves.Reach is the open air (Outside), the face there is drawn in the
        /// open air; where a metre before it is one cell of hers and nothing else, it is drawn indoors.
        /// </summary>
        [Test]
        public void EveryWallLooksIntoWhatStandsBeforeIt()
        {
            List<string> wrong = new List<string>();
            int outward = 0;
            int inward = 0;
            foreach (string name in new Fleet(DataRoot()).Names())
            {
                ShipLayout layout = Ship(name);
                Func<Vector3, bool>? indoors = ShipDrawing.Indoors(layout);
                if (indoors == null)
                {
                    continue;
                }

                Outside outside = new Outside(layout);
                int shown = 0;
                foreach (ShipBlocker wall in layout.Blockers)
                {
                    if (wall.Shape != ShipBlocker.BlockerShape.Box || wall.Top - wall.Bottom < ShipDrawing.GearHeight)
                    {
                        continue;
                    }

                    Vec2 low = wall.Area.Position;
                    Vec2 high = wall.Area.End;
                    foreach ((Vec3 from, Vec3 along, Vec3 normal, double length) in new[]
                        {
                            (new Vec3(low.X, 0.0, low.Y), new Vec3(0.0, 0.0, 1.0), new Vec3(-1.0, 0.0, 0.0), high.Y - low.Y),
                            (new Vec3(high.X, 0.0, low.Y), new Vec3(0.0, 0.0, 1.0), new Vec3(1.0, 0.0, 0.0), high.Y - low.Y),
                            (new Vec3(low.X, 0.0, low.Y), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, -1.0), high.X - low.X),
                            (new Vec3(low.X, 0.0, high.Y), new Vec3(1.0, 0.0, 0.0), new Vec3(0.0, 0.0, 1.0), high.X - low.X),
                        })
                    {
                        for (double across = Spacing * 0.5; across < length; across += Spacing)
                        {
                            for (double up = wall.Bottom + (Spacing * 0.5); up < wall.Top - ShipDrawing.BlockerShort; up += Spacing)
                            {
                                Vec3 on = from + (along * across) + new Vec3(0.0, up, 0.0);
                                Vec3 probe = on + (normal * MeshBuilder.Probe);
                                bool looksOut = outside.Seen(on, normal, Eaves.Reach);
                                bool looksIn = !looksOut && outside.InOneCell(on, normal, 1.0);
                                if (!looksOut && !looksIn)
                                {
                                    continue;
                                }

                                outward += looksOut ? 1 : 0;
                                inward += looksIn ? 1 : 0;
                                if (indoors(Axes.Point(probe)) == looksOut && shown++ < 20)
                                {
                                    wrong.Add(name + ": the wall at " + on + " looking " + normal + (looksOut ? " at the open air is drawn indoors" : " into her is drawn in the open air"));
                                }
                            }
                        }
                    }
                }

                if (shown > 20)
                {
                    wrong.Add(name + ": " + shown + " in all");
                }
            }

            Assert.That(outward, Is.GreaterThan(1000), "walls tried facing the open air");
            Assert.That(inward, Is.GreaterThan(1000), "walls tried facing into her");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        /// <summary>
        /// Where the open air is, worked out on its own: a point in none of her cells and over her
        /// sheer (Eaves.OpenAir) for a hand's breadth on, with no deck and no blocker of hers over
        /// it; and what a wall sees before it, a step at a time, as far as it stands clear of her blockers.
        /// </summary>
        private sealed class Outside
        {
            private const double Step = 0.025;

            private readonly CellMap _cells;
            private readonly HullShape _shell;
            private readonly RoomSpace _rooms;

            /// <summary>Her blockers and decks by the square metre of her plan they reach into.</summary>
            private readonly Dictionary<(int, int), List<ShipBlocker>> _blockers = new Dictionary<(int, int), List<ShipBlocker>>();
            private readonly Dictionary<(int, int), List<ShipPlatform>> _platforms = new Dictionary<(int, int), List<ShipPlatform>>();

            public Outside(ShipLayout layout)
            {
                _rooms = new RoomSpace(layout);
                _cells = new CellMap(layout.Structure!);
                _shell = new HullShape(layout.Structure!);
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    bool box = blocker.Shape == ShipBlocker.BlockerShape.Box;
                    Vec2 radius = new Vec2(blocker.Radius, blocker.Radius);
                    File(_blockers, blocker, box ? blocker.Area.Position : blocker.Centre - radius, box ? blocker.Area.End : blocker.Centre + radius);
                }

                foreach (ShipPlatform platform in layout.Platforms)
                {
                    File(_platforms, platform, platform.Area.Position, platform.Area.End);
                }
            }

            private static void File<T>(Dictionary<(int, int), List<T>> index, T item, Vec2 low, Vec2 high)
            {
                for (int x = (int)Math.Floor(low.X); x <= (int)Math.Floor(high.X); x++)
                {
                    for (int z = (int)Math.Floor(low.Y); z <= (int)Math.Floor(high.Y); z++)
                    {
                        if (!index.TryGetValue((x, z), out List<T>? list))
                        {
                            list = new List<T>();
                            index[(x, z)] = list;
                        }

                        list.Add(item);
                    }
                }
            }

            private static List<T> Near<T>(Dictionary<(int, int), List<T>> index, Vec3 at)
            {
                return index.TryGetValue(((int)Math.Floor(at.X), (int)Math.Floor(at.Z)), out List<T>? list) ? list : new List<T>();
            }

            /// <summary>Whether the open air stands before a point within a reach, no blocker between.</summary>
            public bool Seen(Vec3 on, Vec3 normal, double reach)
            {
                for (double far = Step; far <= reach + 1e-9; far += Step)
                {
                    Vec3 at = on + (normal * far);
                    if (InBlocker(at, false))
                    {
                        return false;
                    }

                    if (!_cells.Covered(at))
                    {
                        // Open from the last step under cover to a hand's breadth past this one.
                        Vec3 beyond = at + (normal * (Eaves.Clear + Step));
                        if (!Eaves.OpenAir(_cells, _shell, at) || !Eaves.OpenAir(_cells, _shell, beyond))
                        {
                            return false;
                        }

                        for (double over = far - Step; over <= far + Eaves.Clear + Step + 1e-9; over += 0.005)
                        {
                            Vec3 above = on + (normal * over);
                            if (InBlocker(above, true) || UnderDeck(above))
                            {
                                return false;
                            }
                        }

                        return true;
                    }
                }

                return false;
            }

            /// <summary>Whether all that stands before a point for a reach is one cell of hers, under cover, and in her rooms where over her sheer.</summary>
            public bool InOneCell(Vec3 on, Vec3 normal, double reach)
            {
                int cell = _cells.CellAt(on + (normal * Step));
                if (cell == CellMap.None || !_cells.Covered(on + (normal * Step)))
                {
                    return false;
                }

                for (double far = Step; far <= reach + 1e-9; far += Step)
                {
                    Vec3 at = on + (normal * far);
                    if (_cells.CellAt(at) != cell || InBlocker(at, false) || !ShipDrawing.Within(_shell, Axes.Point(at), 0f))
                    {
                        return false;
                    }

                    // Over her sheer what no room of hers holds is the open air, as the Godot
                    // game sorts it by her rooms: a promenade inside a cell's box (#204).
                    if (Eaves.OverSheer(_shell, at) && !_rooms.Holds(at))
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>Whether a point is in one of her blockers, or, asked over, under one.</summary>
            private bool InBlocker(Vec3 at, bool over)
            {
                foreach (ShipBlocker blocker in Near(_blockers, at))
                {
                    bool beside = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? at.X >= blocker.Area.Position.X && at.X < blocker.Area.End.X && at.Z >= blocker.Area.Position.Y && at.Z < blocker.Area.End.Y
                        : new Vec2(at.X - blocker.Centre.X, at.Z - blocker.Centre.Y).Length() < blocker.Radius;
                    if (beside && (over ? blocker.Top > at.Y : at.Y >= blocker.Bottom && at.Y < blocker.Top))
                    {
                        return true;
                    }
                }

                return false;
            }

            private bool UnderDeck(Vec3 at)
            {
                foreach (ShipPlatform platform in Near(_platforms, at))
                {
                    Rect2 area = platform.Area;
                    if (platform.Height > at.Y && at.X >= area.Position.X && at.X < area.End.X && at.Z >= area.Position.Y && at.Z < area.End.Y)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}
