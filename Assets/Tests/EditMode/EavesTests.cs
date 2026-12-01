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
        /// Forward of that her A deck's promenade is screened, a wall along her side windowed to
        /// the sea, and no room holds it either: the Godot game draws it in the open air as it
        /// draws the rest of her promenade, and so is it drawn here, not black on the indoor
        /// layer (#228) — her corridor's wall and the house's beyond the grand staircase look
        /// out at it, and her corridor and the house are still indoors.
        /// </summary>
        [Test]
        public void HerScreenedPromenadeIsTheOpenAir()
        {
            Func<Vector3, bool> indoors = ShipDrawing.Indoors(Ship("titanic"))!;
            foreach (double x in new[] { 16.0, 20.0, 24.0 })
            {
                Assert.That(indoors(Axes.Point(x, 6.9, 4.725 + MeshBuilder.Probe)), Is.False, "her screened promenade at x " + x);
                Assert.That(indoors(Axes.Point(x, 6.9, 3.5)), Is.True, "her A deck corridor at x " + x);
                Assert.That(indoors(Axes.Point(x, 5.5 + MeshBuilder.Probe, 9.0)), Is.False, "her screened promenade's deck at x " + x);
                Assert.That(indoors(Axes.Point(x, 8.375 - MeshBuilder.Probe, 9.0)), Is.False, "her screened promenade's deckhead at x " + x);
            }

            foreach (double x in new[] { 27.0, 31.0, 35.0 })
            {
                Assert.That(indoors(Axes.Point(x, 6.9, 8.663 + MeshBuilder.Probe)), Is.False, "the house's side on her screened promenade at x " + x);
                Assert.That(indoors(Axes.Point(x, 6.9, 7.0)), Is.True, "in the house at x " + x);
            }
        }

        /// <summary>
        /// Every wall of every ship, tried every half metre along it and up it: where what stands
        /// before it within Eaves.Reach is the open air (Outside), the face there is drawn in the
        /// open air; where a metre before it is one cell of hers and nothing else, it is drawn indoors.
        /// </summary>
        [TestCaseSource(nameof(Ships))]
        public void EveryWallLooksIntoWhatStandsBeforeIt(string name)
        {
            ShipLayout layout = Ship(name);
            Assert.That(ShipDrawing.Indoors(layout), Is.Not.Null, name + " has cells");
            List<ShipBlocker> walls = layout.Blockers.FindAll(
                wall => wall.Shape == ShipBlocker.BlockerShape.Box && wall.Top - wall.Bottom >= ShipDrawing.GearHeight);

            // The walls shared out in turn between workers, each with its own sorting and its own
            // Outside — nothing of either is shared —, and their answers read back in the walls' order.
            Tried[] tried = new Tried[walls.Count];
            int workers = Math.Max(1, Math.Min(Environment.ProcessorCount, Workers));
            System.Threading.Tasks.Parallel.For(0, workers, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = workers }, worker =>
            {
                Func<Vector3, bool> indoors = ShipDrawing.Indoors(layout)!;
                Outside outside = new Outside(layout);
                for (int index = worker; index < walls.Count; index += workers)
                {
                    tried[index] = Try(walls[index], outside, indoors);
                }
            });

            List<string> wrong = new List<string>();
            int outward = 0;
            int inward = 0;
            int shown = 0;
            foreach (Tried one in tried)
            {
                outward += one.Outward;
                inward += one.Inward;
                foreach (string what in one.Wrong)
                {
                    if (shown++ < 20)
                    {
                        wrong.Add(name + ": " + what);
                    }
                }
            }

            if (shown > 20)
            {
                wrong.Add(name + ": " + shown + " in all");
            }

            TestContext.Out.WriteLine(name + ": " + outward + " tried facing the open air, " + inward + " facing into her");
            Assert.That(outward, Is.GreaterThan(Least[name].Outward), "walls tried facing the open air");
            Assert.That(inward, Is.GreaterThan(Least[name].Inward), "walls tried facing into her");
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
        }

        /// <summary>How many threads at the most share a ship's walls out between them.</summary>
        private const int Workers = 8;

        /// <summary>What one wall was tried at: how many of its points look each way, and where it is drawn wrong.</summary>
        private sealed class Tried
        {
            public int Outward;
            public int Inward;
            public readonly List<string> Wrong = new List<string>();
        }

        /// <summary>
        /// One wall tried every half metre along each face and up it: where what stands before it
        /// within Eaves.Reach is the open air (Outside), the face there must be drawn in the open
        /// air; where a metre before it is one cell of hers and nothing else, indoors.
        /// </summary>
        private static Tried Try(ShipBlocker wall, Outside outside, Func<Vector3, bool> indoors)
        {
            Tried tried = new Tried();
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

                        tried.Outward += looksOut ? 1 : 0;
                        tried.Inward += looksIn ? 1 : 0;
                        if (indoors(Axes.Point(probe)) == looksOut)
                        {
                            tried.Wrong.Add("the wall at " + on + " looking " + normal + (looksOut ? " at the open air is drawn indoors" : " into her is drawn in the open air"));
                        }
                    }
                }
            }

            return tried;
        }

        /// <summary>Every ship of the fleet, one case each: the Titanic's alone is most of the time.</summary>
        private static IEnumerable<string> Ships()
        {
            return new Fleet(DataRoot()).Names();
        }

        /// <summary>
        /// How many points of a ship's walls at the least are tried looking each way, so a change
        /// that left the test asking little would fail it: about half of what each is tried at.
        /// </summary>
        private static readonly Dictionary<string, (int Outward, int Inward)> Least = new Dictionary<string, (int Outward, int Inward)>
        {
            { "barque", (40, 1500) },
            { "ferry", (140, 3000) },
            { "freighter", (450, 2700) },
            { "small_titanic", (1100, 80000) },
            { "steamer", (140, 2400) },
            { "titanic", (1800, 160000) },
            { "trawler", (80, 750) },
            { "tug", (35, 700) },
        };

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

            /// <summary>Her blockers and decks by the square metre of her plan they reach into, from the corner of a box round all of them.</summary>
            private readonly List<ShipBlocker>[,] _blockers;
            private readonly List<ShipPlatform>[,] _platforms;
            private readonly int _westmost;
            private readonly int _northmost;

            private static readonly List<ShipBlocker> NoBlockers = new List<ShipBlocker>();
            private static readonly List<ShipPlatform> NoPlatforms = new List<ShipPlatform>();

            public Outside(ShipLayout layout)
            {
                _rooms = new RoomSpace(layout);
                _cells = new CellMap(layout.Structure!);
                _shell = HullShape.Of(layout);
                Vec2 least = new Vec2(double.PositiveInfinity, double.PositiveInfinity);
                Vec2 most = new Vec2(double.NegativeInfinity, double.NegativeInfinity);
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    Vec2 radius = new Vec2(blocker.Radius, blocker.Radius);
                    bool box = blocker.Shape == ShipBlocker.BlockerShape.Box;
                    Hold(ref least, ref most, box ? blocker.Area.Position : blocker.Centre - radius, box ? blocker.Area.End : blocker.Centre + radius);
                }

                foreach (ShipPlatform platform in layout.Platforms)
                {
                    Hold(ref least, ref most, platform.Area.Position, platform.Area.End);
                }

                _westmost = (int)Math.Floor(least.X);
                _northmost = (int)Math.Floor(least.Y);
                int columns = (int)Math.Floor(most.X) - _westmost + 1;
                int rows = (int)Math.Floor(most.Y) - _northmost + 1;
                _blockers = new List<ShipBlocker>[columns, rows];
                _platforms = new List<ShipPlatform>[columns, rows];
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

                // The same index again as numbers into her blockers flattened (InBlocker, asked at every step).
                Dictionary<ShipBlocker, int> numbered = new Dictionary<ShipBlocker, int>();
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (!numbered.ContainsKey(blocker))
                    {
                        numbered[blocker] = _flat.Count;
                        _flat.Add(new Blocker(blocker));
                    }
                }

                _blockerCells = new int[]?[columns * rows];
                for (int x = 0; x < columns; x++)
                {
                    for (int z = 0; z < rows; z++)
                    {
                        _blockerCells[(x * rows) + z] = _blockers[x, z]?.ConvertAll(blocker => numbered[blocker]).ToArray();
                    }
                }
            }

            /// <summary>Grows a box (least, most) to hold another (low, high).</summary>
            private static void Hold(ref Vec2 least, ref Vec2 most, Vec2 low, Vec2 high)
            {
                least = new Vec2(Math.Min(least.X, low.X), Math.Min(least.Y, low.Y));
                most = new Vec2(Math.Max(most.X, high.X), Math.Max(most.Y, high.Y));
            }

            private void File<T>(List<T>[,] index, T item, Vec2 low, Vec2 high)
            {
                for (int x = (int)Math.Floor(low.X); x <= (int)Math.Floor(high.X); x++)
                {
                    for (int z = (int)Math.Floor(low.Y); z <= (int)Math.Floor(high.Y); z++)
                    {
                        List<T>? list = index[x - _westmost, z - _northmost];
                        if (list == null)
                        {
                            list = new List<T>();
                            index[x - _westmost, z - _northmost] = list;
                        }

                        list.Add(item);
                    }
                }
            }

            private List<T> Near<T>(List<T>[,] index, Vec3 at, List<T> none)
            {
                int x = (int)Math.Floor(at.X) - _westmost;
                int z = (int)Math.Floor(at.Z) - _northmost;
                if (x < 0 || z < 0 || x >= index.GetLength(0) || z >= index.GetLength(1))
                {
                    return none;
                }

                return index[x, z] ?? none;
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
                    if (_cells.CellAt(at) != cell || InBlocker(at, false) || !WithinShell(at))
                    {
                        return false;
                    }

                    // Over her sheer what no room of hers holds is the open air, as the Godot
                    // game sorts it by her rooms: a promenade inside a cell's box (#204).
                    if (OverSheer(at) && !_rooms.Holds(at))
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>
            /// ShipDrawing.Within(shell, Axes.Point(at), 0) asked as it asks it, her keel and breadth
            /// kept for the last place they were looked up at: a wall's points looking athwartships
            /// all stand at one place along her and one height, and ask her shell once between them.
            /// </summary>
            private bool WithinShell(Vec3 at)
            {
                Vector3 point = Axes.Point(at);
                if (point.z != _keelAlong || !_keelKnown)
                {
                    _keelAlong = point.z;
                    _keel = _shell.Keel(point.z);
                    _keelKnown = true;
                }

                if (double.IsNaN(_keel) || point.y < _keel)
                {
                    return false;
                }

                double breadth = Breadth(point.z, point.y, point.x >= 0f ? 1 : -1);
                return double.IsNaN(breadth) || Math.Abs(point.x) <= breadth;
            }

            /// <summary>Eaves.OverSheer(shell, at), its breadth kept as WithinShell keeps it.</summary>
            private bool OverSheer(Vec3 at)
            {
                double x = Math.Max(_shell.Stations[0], Math.Min(_shell.Stations[_shell.Stations.Count - 1], at.X));
                return double.IsNaN(Breadth(x, at.Y, at.Z >= 0.0 ? 1 : -1));
            }

            private double Breadth(double x, double y, int way)
            {
                int slot = way > 0 ? 1 : 0;
                if (!_breadthKnown[slot] || _breadthAt[slot].X != x || _breadthAt[slot].Y != y)
                {
                    _breadthAt[slot] = new Vec2(x, y);
                    _breadth[slot] = _shell.Breadth(x, y, way);
                    _breadthKnown[slot] = true;
                }

                return _breadth[slot];
            }

            private float _keelAlong;
            private double _keel;
            private bool _keelKnown;
            private readonly Vec2[] _breadthAt = new Vec2[2];
            private readonly double[] _breadth = new double[2];
            private readonly bool[] _breadthKnown = new bool[2];

            /// <summary>Whether a point is in one of her blockers, or, asked over, under one.</summary>
            private bool InBlocker(Vec3 at, bool over)
            {
                int column = (int)Math.Floor(at.X) - _westmost;
                int row = (int)Math.Floor(at.Z) - _northmost;
                if (column < 0 || row < 0 || column >= _blockers.GetLength(0) || row >= _blockers.GetLength(1))
                {
                    return false;
                }

                int[]? near = _blockerCells[(column * _blockers.GetLength(1)) + row];
                if (near == null)
                {
                    return false;
                }

                foreach (int index in near)
                {
                    Blocker blocker = _flat[index];
                    bool beside = blocker.Box
                        ? at.X >= blocker.LowX && at.X < blocker.HighX && at.Z >= blocker.LowZ && at.Z < blocker.HighZ
                        : new Vec2(at.X - blocker.LowX, at.Z - blocker.LowZ).Length() < blocker.Radius;
                    if (beside && (over ? blocker.Top > at.Y : at.Y >= blocker.Bottom && at.Y < blocker.Top))
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>A blocker's numbers as InBlocker reads them: a box's corners, or a cylinder's centre (as LowX, LowZ) and radius.</summary>
            private readonly struct Blocker
            {
                public readonly bool Box;
                public readonly double LowX;
                public readonly double LowZ;
                public readonly double HighX;
                public readonly double HighZ;
                public readonly double Radius;
                public readonly double Bottom;
                public readonly double Top;

                public Blocker(ShipBlocker blocker)
                {
                    Box = blocker.Shape == ShipBlocker.BlockerShape.Box;
                    LowX = Box ? blocker.Area.Position.X : blocker.Centre.X;
                    LowZ = Box ? blocker.Area.Position.Y : blocker.Centre.Y;
                    HighX = blocker.Area.End.X;
                    HighZ = blocker.Area.End.Y;
                    Radius = blocker.Radius;
                    Bottom = blocker.Bottom;
                    Top = blocker.Top;
                }
            }

            private readonly List<Blocker> _flat = new List<Blocker>();
            private readonly int[]?[] _blockerCells;

            private bool UnderDeck(Vec3 at)
            {
                foreach (ShipPlatform platform in Near(_platforms, at, NoPlatforms))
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
