using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The iceberg's strike as seen from outside her: the gash SinkSchedule has her struck with
    /// — its line on her shell and the sea it lets in — read against her waterline and turned
    /// into cues (FxCue). As Holed strikes, white water bursts up and out of all of the gash at
    /// once, spray mist billows up her side over it, foam spreads on the sea along it and the
    /// sea boils over it where it runs deep; then, for GashSeconds and dying down, white water
    /// bursts up somewhere new along it every GashTicks. The bigger the gash, the harder,
    /// higher and thicker all of it. Inside her, the sea jets in through it across the rooms it
    /// opens, dying into a boil on their water (Breach). The Godot game's GashPlanner; the rent
    /// it tears in her plating, and her linings, are not yet read. Presentation state only:
    /// nothing it does reaches the sim.
    /// </summary>
    public sealed class GashPlanner
    {
        /// <summary>How long the gash goes on showing after the strike, in seconds, and how often a burst comes up along it, in ticks.</summary>
        public const double GashSeconds = 7.0;
        public const int GashTicks = 15;

        /// <summary>How big a gash is (Size) is read off the area it lets the sea in through, evenly on a log scale between these, in m².</summary>
        public const double LeastArea = 0.005;
        public const double MostArea = 3.0;

        /// <summary>
        /// The strike's white water, from the least gash to the most: how hard it is thrown, how
        /// high over the sea it climbs, in metres, and how long a sheet of it is along the gash —
        /// shorter, so more of them, the bigger it is —, each thrown up GashOff outboard of her shell.
        /// </summary>
        public const double LeastStrength = 0.45;
        public const double MostStrength = 1.0;
        public const double LeastRise = 2.4;
        public const double MostRise = 6.0;
        public const double LeastSheet = 4.0;
        public const double MostSheet = 1.4;
        public const double GashOff = 0.25;

        /// <summary>A stretch of the gash GashDeep or more under the sea throws DeepShare as hard and as high as one at the sea.</summary>
        public const double GashDeep = 1.2;
        public const double DeepShare = 0.75;

        /// <summary>Spray mist billows up as high as these, from the least gash to the most, leaning MistLean out from her for every metre it climbs.</summary>
        public const double LeastMist = 6.0;
        public const double MostMist = 7.5;
        public const double MistLean = 0.55;

        /// <summary>Foam lies on the sea along the gash in stretches FrothStretch long, as thick as these, from the least gash to the most.</summary>
        public const double FrothStretch = 4.0;
        public const double LeastFroth = 0.6;
        public const double MostFroth = 1.0;

        /// <summary>
        /// A burst after the strike climbs FollowUp as high as the strike did there; over a
        /// stretch GashDeep under, the boil spits between LeastSpit and MostSpit high instead.
        /// The sea boils over the gash where it runs deeper than GashBoils, in up to BoilsAlong places.
        /// </summary>
        public const double FollowUp = 0.6;
        public const double LeastSpit = 0.5;
        public const double MostSpit = 1.4;
        public const double GashBoils = 0.3;
        public const int BoilsAlong = 3;

        /// <summary>
        /// Inside her, every BreachTicks from the strike, the sea comes in through each stretch
        /// of the gash that opens a place people can be — never under a room's floor, never into
        /// a void — so long as the sea outside stands LeastHead or more over the room's water
        /// there. It jets in while that head stays over JetShare of the head it came in with,
        /// as hard as the root of the head over FullHead, in a sheet from LeastJet to MostJet
        /// thick by the stretch's size, thrown at least JetLeast across; under that it boils up
        /// on the room's water BoilIn in from her shell. Where her lining stands is not read
        /// here (the Godot game's walls): the sea comes in OffShell inboard of her shell.
        /// </summary>
        public const int BreachTicks = 6;
        public const double LeastHead = 0.05;
        public const double JetShare = 0.5;
        public const double FullHead = 1.5;
        public const double LeastJet = 0.06;
        public const double MostJet = 0.7;
        public const double JetLeast = 1.5;
        public const double BoilIn = 0.3;
        public const double OffShell = 0.4;

        /// <summary>
        /// The rent in her plating along each stretch of the gash (the Godot game's): on the
        /// room's lining — RentProud in front of the wall between the room and her shell, or
        /// RentIn in from her shell where none stands — and on her hull RentOut out from it,
        /// and never less than RentLeast tall: a slit of a gash still tears a wound you can find.
        /// A wall is a box no thicker than WallMost (the Godot game's ShipSpace.is_wall).
        /// </summary>
        public const double RentIn = 0.3;
        public const double RentProud = 0.02;
        public const double RentOut = 0.03;
        public const double RentLeast = 0.4;
        public const double WallMost = 0.3;

        private readonly SinkSchedule _schedule;
        private readonly ShipStructure? _structure;

        /// <summary>Per stretch of the gash, how far across her the room's lining stands in front of it: the inboard face of the wall between the room and her shell there, or NaN for none.</summary>
        private readonly double[] _linings = Array.Empty<double>();

        /// <summary>Whether the rent along the gash has been told.</summary>
        private bool _torn;

        /// <summary>Per stretch of the gash, the heights over which it opens a place people can be (ShipLayout.OpenedPlace), ship space: empty where it opens none.</summary>
        private readonly Vec2[] _places = Array.Empty<Vec2>();

        /// <summary>Per stretch of the gash, the head the sea came in with through it as she was struck, in metres.</summary>
        private double[] _started = Array.Empty<double>();

        /// <summary>The atmosphere's pressure as metres of sea: what a pocket's air squeezes past.</summary>
        private readonly double _atmosphere;

        /// <summary>How big the gash is, 0…1 (Size).</summary>
        private readonly double _size;

        /// <summary>The tick the iceberg struck, as its Holed event told it, or -1 before it.</summary>
        private int _struck = -1;

        public GashPlanner(SinkSchedule schedule, ShipStructure? structure, ShipLayout? layout = null, double atmosphere = 10.0)
        {
            _schedule = schedule;
            _structure = structure;
            _atmosphere = atmosphere;
            HitDamage? damage = schedule.Damage();
            if (damage != null && structure != null)
            {
                _size = Size(damage.Area());
                _places = new Vec2[damage.Openings.Count];
                _linings = new double[damage.Openings.Count];
                List<ShipBlocker> walls = new List<ShipBlocker>();
                foreach (ShipBlocker blocker in layout != null ? layout.Blockers : (IReadOnlyList<ShipBlocker>)Array.Empty<ShipBlocker>())
                {
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box && Math.Min(blocker.Area.Size.X, blocker.Area.Size.Y) <= WallMost)
                    {
                        walls.Add(blocker);
                    }
                }

                for (int index = 0; index < damage.Openings.Count; index++)
                {
                    _places[index] = layout != null ? layout.OpenedPlace(damage.Openings[index]) : new Vec2(double.PositiveInfinity, double.NegativeInfinity);
                    _linings[index] = Lining(damage.Openings[index], walls);
                }
            }
        }

        /// <summary>
        /// Inside her, over the step through the sim's ticks from one to another, with her
        /// standing as a pose has her at the second: on every BreachTicks from the strike until
        /// she has gone, the sea coming in through each stretch of the gash that opens a room
        /// people walk in. Once her hull has parted, each stretch as the piece it lies along
        /// stands and played on that piece (FxPieces; the Godot game's PieceViews).
        /// </summary>
        public void Breach(int fromTick, int tick, ShipPose pose, List<FxCue> cues)
        {
            HitDamage? damage = _schedule.Damage();
            int struck = _schedule.HitTick();
            if (damage == null || _structure == null || struck < 0 || tick <= struck)
            {
                return;
            }

            if (_started.Length != damage.Openings.Count)
            {
                HeadsAt(_schedule.PoseAt(struck), damage);
            }

            if (!_torn)
            {
                _torn = true;
                Rents(damage, struck, cues);
            }

            int beat = struck + ((tick - 1 - struck) / BreachTicks * BreachTicks);
            int gone = _schedule.GoneTick();
            if (beat < fromTick || (gone >= 0 && tick >= gone))
            {
                return;
            }

            bool whole = SinkingFx.Whole(pose);
            for (int index = 0; index < damage.Openings.Count; index++)
            {
                ShipOpening opening = damage.Openings[index];
                int piece = whole ? -1 : FxPieces.Along(pose.Standing, _schedule, opening.Centre.X);
                ShipPose view = whole ? pose : pose.OfPiece(piece);
                ShipStructure cells = whole || piece == 0 ? _structure : _schedule.StructureOf(piece);
                if (view.Levels.Length == cells.Cells.Count)
                {
                    // Its room as that piece has it: the piece's own cells, by name.
                    int before = cues.Count;
                    Inrush(index, opening, view, cells, tick, cues);
                    for (int added = before; added < cues.Count; added++)
                    {
                        cues[added].On = piece;
                    }
                }
            }
        }

        /// <summary>The world height the water in a cell pushes back from under a pose: its level, and over it the squeeze of the air trapped in it.</summary>
        public double Pushing(ShipPose pose, int cell)
        {
            double level = pose.Levels[cell];
            if (cell < pose.Pockets.Length && pose.Pockets[cell] > 0.0)
            {
                level += Math.Max(pose.Pockets[cell] - _atmosphere, 0.0);
            }

            return level;
        }

        private void Inrush(int index, ShipOpening opening, ShipPose pose, ShipStructure structure, int tick, List<FxCue> cues)
        {
            Vec2 place = _places[index];
            int cell = opening.Joins.Count != 0 ? structure.CellNamed(opening.Joins[0]) : -1;
            if (place.X >= place.Y || cell < 0)
            {
                return;
            }

            double low = pose.WorldHeight(new Vec3(opening.Centre.X, place.X, opening.Centre.Z));
            double high = pose.WorldHeight(new Vec3(opening.Centre.X, place.Y, opening.Centre.Z));
            double inside = pose.Levels[cell];
            double head = -Math.Max(Pushing(pose, cell), low);
            if (head < LeastHead)
            {
                return;
            }

            double side = _schedule.Hit()!.Side;
            FloodCell room = structure.Cells[cell];
            double inner = side > 0.0 ? room.Low.Z : room.High.Z;
            double z = opening.Centre.Z - (side * Math.Min(OffShell, Math.Abs(opening.Centre.Z - inner) * 0.5));
            Vec3 a = new Vec3(opening.Centre.X - (opening.Size.X * 0.5), 0.0, z);
            Vec3 b = a + new Vec3(opening.Size.X, 0.0, 0.0);
            double strength = Clamp01(Math.Sqrt(head / FullHead));
            double started = _started[index] >= LeastHead ? _started[index] : -low;
            FxCue cue;
            if (head > JetShare * started)
            {
                // Out of the part of it over the room's water, or off that water once it tops it.
                double from = inside < high ? (Math.Max(inside, low) + Math.Min(0.0, high)) * 0.5 : inside;
                // Within what the stretch opens of the room, however she lies: a level in the
                // world runs up her length as she trims.
                a = a.WithY(Math.Max(place.X, Math.Min(place.Y, pose.HeightOf(from, a))));
                b = b.WithY(Math.Max(place.X, Math.Min(place.Y, pose.HeightOf(from, b))));
                Vec3 middle = (a + b) * 0.5;
                double floorAt = pose.WorldHeight(new Vec3(middle.X, place.X, middle.Z));
                double fall = Math.Max(from - Math.Max(inside, floorAt), 0.0);
                double across = room.High.Z - room.Low.Z - OffShell;
                double reach = 2.0 * Math.Sqrt(head * Math.Max(fall, 0.05));
                cue = new FxCue(FxCue.Kind.Jet, tick, a)
                {
                    Toward = new Vec3(0.0, 0.0, -side),
                    Radius = Lerp(LeastJet, MostJet, Size(opening.Area)),
                    Rise = Math.Max(JetLeast, Math.Min(reach, Math.Max(across, JetLeast))),
                    Drop = fall,
                };
            }
            else
            {
                a = new Vec3(a.X, Math.Max(place.X, Math.Min(place.Y, pose.HeightOf(inside, a))), a.Z - (side * BoilIn));
                b = new Vec3(b.X, Math.Max(place.X, Math.Min(place.Y, pose.HeightOf(inside, b))), a.Z);
                cue = new FxCue(FxCue.Kind.Boil, tick, a);
            }

            cue.End = b;
            cue.Inside = true;
            cue.Strength = strength;
            cue.Source = index;
            cues.Add(cue);
        }

        /// <summary>The head the sea came in with through each stretch of the gash under a pose, as she was struck: the sea over the foot of its open part.</summary>
        private void HeadsAt(ShipPose pose, HitDamage damage)
        {
            _started = new double[damage.Openings.Count];
            for (int index = 0; index < damage.Openings.Count; index++)
            {
                ShipOpening opening = damage.Openings[index];
                Vec3 foot = new Vec3(opening.Centre.X, _places[index].X, opening.Centre.Z);
                _started[index] = _places[index].X < double.PositiveInfinity ? -pose.WorldHeight(foot) : 0.0;
            }
        }

        /// <summary>How big the gash looks, 0…1 (Size).</summary>
        public double Big => _size;

        /// <summary>How big a gash letting the sea in through so many m² looks: 0 for a scrape, LeastArea or less, to 1 for MostArea or more, evenly on a log scale.</summary>
        public static double Size(double area)
        {
            if (area <= LeastArea)
            {
                return 0.0;
            }

            return Clamp01(Math.Log(area / LeastArea) / Math.Log(MostArea / LeastArea));
        }

        /// <summary>
        /// The iceberg striking: along the gash, sheets of white water thrown up and out of it,
        /// spray mist billowing up over it, foam spreading on the sea along it, and the sea
        /// boiling over it where it runs deep.
        /// </summary>
        public void Strike(int tick, List<FxCue> cues)
        {
            HitDamage? damage = _schedule.Damage();
            if (damage == null || damage.Trace.Length < 2 || _structure == null)
            {
                return;
            }

            _struck = tick;
            Vec3[] trace = damage.Trace;
            double length = Length(trace);
            double sheetLength = Lerp(LeastSheet, MostSheet, _size);
            int sheets = Math.Max(1, Math.Min((int)Math.Ceiling(length / sheetLength), GashFx.Strikes));
            for (int index = 0; index < sheets; index++)
            {
                Vec3 a = Along(trace, (double)index / sheets);
                Vec3 b = Along(trace, (double)(index + 1) / sheets);
                Vec3 middle = (a + b) * 0.5;

                // Uneven, as the gash is: no two sheets alike.
                double wobble = 0.85 + (0.15 * Math.Sin((index + a.X) * 2.3));
                FxCue sheet = Spray(FxCue.Kind.Strike, middle, Hardness(middle) * wobble, tick);
                sheet.Rise = Rise(middle) * wobble;
                sheet.Position = Out(a, sheet.OnSea);
                sheet.End = Out(b, sheet.OnSea);
                cues.Add(sheet);
            }

            Mist(trace, Math.Min(sheets, GashFx.Mists), tick, cues);
            Froth(trace, Math.Max(1, Math.Min((int)Math.Ceiling(length / FrothStretch), GashFx.Froths)), tick, cues);
            Boils(trace, length, tick, cues);
        }

        /// <summary>
        /// For GashSeconds after the strike, dying down: every GashTicks a burst somewhere new
        /// along the gash — white water thrown up where it runs shallow, the boil spitting where
        /// it runs deep.
        /// </summary>
        public void Bursts(int tick, List<FxCue> cues)
        {
            int since = tick - _struck;
            HitDamage? damage = _schedule.Damage();
            if (_struck < 0 || since <= 0 || damage == null)
            {
                return;
            }

            if (since > Ticks.FromSeconds(GashSeconds))
            {
                _struck = -1;
                return;
            }

            if (since % GashTicks != 0)
            {
                return;
            }

            double fading = 1.0 - ((double)since / Ticks.FromSeconds(GashSeconds));
            int turn = since / GashTicks;
            Vec3 at = Along(damage.Trace, PosMod((turn * 0.618034) + 0.15, 1.0));
            FxCue burst = Spray(FxCue.Kind.Spurt, at, Hardness(at) * fading, tick);
            burst.Rise = Rise(at) * FollowUp * fading;
            if (Shallow(at) <= 0.0)
            {
                // Air bursting up through the boil: spits on the sea.
                burst.Rise = Lerp(LeastSpit, MostSpit, PosMod(turn * 0.382, 1.0)) * fading;
                burst.Toward = Vec3.Up;
            }

            cues.Add(burst);
        }

        /// <summary>Forgets the strike: a replay sought back past it plays it again, its rent told again.</summary>
        public void Reset()
        {
            _struck = -1;
            _torn = false;
        }

        /// <summary>
        /// The rent the iceberg tore along every stretch of the gash as she was struck: on the
        /// room's lining wherever a stretch opens a room people walk in — round its part over
        /// the floor, never under it —, and on her hull wherever one to the sea stood over it.
        /// </summary>
        private void Rents(HitDamage damage, int struck, List<FxCue> cues)
        {
            ShipPose pose = _schedule.PoseAt(struck);
            double side = _schedule.Hit()!.Side;
            for (int index = 0; index < damage.Openings.Count; index++)
            {
                ShipOpening opening = damage.Openings[index];
                Vec3 half = opening.Size * 0.5;
                Vec3 a = opening.Centre - new Vec3(half.X, 0.0, 0.0);
                Vec3 b = opening.Centre + new Vec3(half.X, 0.0, 0.0);
                Vec2 place = _places[index];
                if (place.X < place.Y)
                {
                    double lining = _linings[index];
                    double inboard = double.IsNaN(lining) ? RentIn : (side * (opening.Centre.Z - lining)) + RentProud;
                    double tall = Math.Max((place.Y - place.X) * 0.5, RentLeast * 0.5);
                    double middle = (place.X + place.Y) * 0.5;
                    if (place.X > opening.Centre.Y - half.Y + 0.001)
                    {
                        middle = Math.Max(middle, place.X + tall);
                    }

                    Vec3 over = new Vec3(0.0, middle - opening.Centre.Y, 0.0);
                    FxCue onLining = Rent(a + over, b + over, tall, -side * inboard, struck);
                    onLining.Inside = true;
                    cues.Add(onLining);
                }

                if (opening.Joins.Count < 2 || opening.Joins[1] != ShipOpening.Sea)
                {
                    continue;
                }

                double top = opening.Centre.Y + half.Y;
                double sea = pose.HeightOf(0.0, opening.Centre);
                if (sea >= top)
                {
                    continue;
                }

                double bottom = Math.Max(opening.Centre.Y - half.Y, sea);
                a = a.WithY((top + bottom) * 0.5);
                b = b.WithY(a.Y);
                cues.Add(Rent(a, b, (top - bottom) * 0.5, side * RentOut, struck));
            }
        }

        /// <summary>A rent from a to b on her shell, half as tall either side of them, moved off across her — in, onto a room's lining, or out, onto her hull — and facing that way.</summary>
        private static FxCue Rent(Vec3 a, Vec3 b, double half, double off, int tick)
        {
            Vec3 across = new Vec3(0.0, 0.0, off);
            return new FxCue(FxCue.Kind.Rent, tick, a + across)
            {
                End = b + across,
                Radius = Math.Max(half, RentLeast * 0.5),
                Toward = new Vec3(0.0, 0.0, Math.Sign(off)),
            };
        }

        /// <summary>
        /// The room's lining in front of a stretch of the gash: the inboard face of the
        /// outermost wall standing between the middle of its cell and her shell, at its middle
        /// and its height, or NaN where none does.
        /// </summary>
        private double Lining(ShipOpening opening, List<ShipBlocker> walls)
        {
            int cell = opening.Joins.Count != 0 ? _structure!.CellNamed(opening.Joins[0]) : -1;
            if (cell < 0 || _schedule.Hit() == null)
            {
                return double.NaN;
            }

            double side = _schedule.Hit()!.Side;
            double middle = (_structure!.Cells[cell].Low.Z + _structure.Cells[cell].High.Z) * 0.5;
            double found = double.NaN;
            foreach (ShipBlocker wall in walls)
            {
                Rect2 area = wall.Area;
                if (wall.Bottom > opening.Centre.Y || wall.Top < opening.Centre.Y)
                {
                    continue;
                }

                if (opening.Centre.X < area.Position.X || opening.Centre.X > area.End.X)
                {
                    continue;
                }

                double inner = side > 0.0 ? area.Position.Y : area.End.Y;
                bool between = side * (inner - middle) > 0.0 && side * (inner - opening.Centre.Z) <= 0.0;
                if (between && (double.IsNaN(found) || side * inner > side * found))
                {
                    found = inner;
                }
            }

            return found;
        }

        private void Mist(Vec3[] trace, int stretches, int tick, List<FxCue> cues)
        {
            for (int index = 0; index < stretches; index++)
            {
                Vec3 a = Along(trace, (double)index / stretches);
                Vec3 b = Along(trace, (double)(index + 1) / stretches);
                FxCue mist = new FxCue(FxCue.Kind.Mist, tick, AtWaterline(a, GashOff))
                {
                    End = AtWaterline(b, GashOff),
                    OnSea = true,
                    Strength = Lerp(LeastStrength, MostStrength, _size),
                    Rise = Lerp(LeastMist, MostMist, _size),
                    Toward = new Vec3(0.0, 1.0, Math.Sign(a.Z) * MistLean).Normalized(),
                };
                cues.Add(mist);
            }
        }

        private void Froth(Vec3[] trace, int stretches, int tick, List<FxCue> cues)
        {
            for (int index = 0; index < stretches; index++)
            {
                Vec3 a = Along(trace, (double)index / stretches);
                Vec3 b = Along(trace, (double)(index + 1) / stretches);
                FxCue froth = new FxCue(FxCue.Kind.Froth, tick, AtWaterline(a, GashOff))
                {
                    End = AtWaterline(b, GashOff),
                    OnSea = true,
                    Strength = Lerp(LeastFroth, MostFroth, _size),
                    Seconds = GashSeconds,
                    Toward = new Vec3(0.0, 0.0, Math.Sign(a.Z)),
                };
                cues.Add(froth);
            }
        }

        private void Boils(Vec3[] trace, double length, int tick, List<FxCue> cues)
        {
            for (int place = 0; place < BoilsAlong; place++)
            {
                Vec3 at = Along(trace, (place + 0.5) / BoilsAlong);
                double depth = _structure!.WaterlineY - at.Y;
                if (depth < GashBoils || (length < LeastSheet && place != BoilsAlong / 2))
                {
                    continue;
                }

                FxCue boil = new FxCue(FxCue.Kind.Bubbles, tick, AtWaterline(at, 0.6))
                {
                    OnSea = true,
                    Radius = Math.Max(0.8, Math.Min(length / BoilsAlong * 0.5, 2.5)),
                    Seconds = GashSeconds * Math.Max(0.5, Math.Min(depth / GashDeep, 1.0)),
                    Strength = 1.0,
                };
                cues.Add(boil);
            }
        }

        /// <summary>How near the sea the gash runs at a point on it: 1 at the sea or over it, nothing GashDeep under.</summary>
        private double Shallow(Vec3 point)
        {
            return Clamp01(1.0 - ((_structure!.WaterlineY - point.Y) / GashDeep));
        }

        private double Hardness(Vec3 point)
        {
            return Lerp(LeastStrength, MostStrength, _size) * Lerp(DeepShare, 1.0, Shallow(point));
        }

        private double Rise(Vec3 point)
        {
            return Lerp(LeastRise, MostRise, _size) * Lerp(DeepShare, 1.0, Shallow(point));
        }

        /// <summary>White water thrown up and out of the gash at a point on it: from her shell where it runs over the sea, from the sea outboard of her where it runs under.</summary>
        private FxCue Spray(FxCue.Kind kind, Vec3 point, double strength, int tick)
        {
            bool under = point.Y < _structure!.WaterlineY;
            return new FxCue(kind, tick, Out(point, under))
            {
                OnSea = under,
                Strength = Clamp01(strength),
                Toward = new Vec3(0.0, 2.0, Math.Sign(point.Z)).Normalized(),
            };
        }

        private Vec3 Out(Vec3 point, bool under)
        {
            if (under || point.Y < _structure!.WaterlineY)
            {
                return AtWaterline(point, GashOff);
            }

            return point + new Vec3(0.0, 0.0, Math.Sign(point.Z) * GashOff);
        }

        /// <summary>The sea against her shell over a point of the gash, so far outboard of it.</summary>
        private Vec3 AtWaterline(Vec3 point, double off)
        {
            int side = Math.Sign(point.Z);
            double waterline = _structure!.WaterlineY;
            HullSection? section = _structure.SectionAt(point.X);
            double shell = section != null ? section.ShellAt(waterline, side) : double.NaN;
            double z = double.IsNaN(shell) ? point.Z : shell;
            return new Vec3(point.X, waterline, z + (side * off));
        }

        /// <summary>How long the line through the points is.</summary>
        public static double Length(Vec3[] points)
        {
            double total = 0.0;
            for (int index = 0; index < points.Length - 1; index++)
            {
                total += points[index].DistanceTo(points[index + 1]);
            }

            return total;
        }

        /// <summary>The point a share of the way along the line through the points.</summary>
        public static Vec3 Along(Vec3[] points, double share)
        {
            double left = Length(points) * share;
            for (int index = 0; index < points.Length - 1; index++)
            {
                double step = points[index].DistanceTo(points[index + 1]);
                if (left <= step && step > 0.0)
                {
                    return points[index].Lerp(points[index + 1], left / step);
                }

                left -= step;
            }

            return points[points.Length - 1];
        }

        private static double Lerp(double from, double to, double weight)
        {
            return from + ((to - from) * weight);
        }

        private static double Clamp01(double value)
        {
            return Math.Max(0.0, Math.Min(value, 1.0));
        }

        private static double PosMod(double value, double modulus)
        {
            double kept = value % modulus;
            return kept < 0.0 ? kept + modulus : kept;
        }
    }
}
