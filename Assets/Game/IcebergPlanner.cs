using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The iceberg she strikes, as seen (Iceberg draws it): one of the bergs of
    /// tools/models/icebergs.py, picked by the seed and scaled to her, and where it stands at
    /// any tick. From the match's start it looms off the struck side, ahead of her, and closes
    /// in; as HOLED strikes, its spur grinds aft along the gash, fore end to aft end, through
    /// GashSeconds; then it falls astern and away from her, and stays in sight. Every pose is
    /// a pure function of (hit, ship, seed, tick), never of frame time, so a restored match
    /// shows it where it was (D5). Presentation only: nothing it does reaches the sim. Growlers
    /// it has shed float round its foot, on its side away from her, and go where it goes,
    /// rocking on the swell. The Godot game's IcebergPlanner.
    ///
    /// Poses are in the sea's frame: her ship-local x and z as she lies before the hit, level,
    /// and y over the sea, as the sim names its axes. The berg's own frame has the sea at
    /// y = 0 and its spur pointing along +z, toward her.
    /// </summary>
    public sealed class IcebergPlanner
    {
        /// <summary>How long the spur grinds along the gash, in seconds: the Godot game's GashPlanner.GASH_SECONDS.</summary>
        public const double GashSeconds = 7.0;

        /// <summary>How far off the gash's fore end it first looms, at least and in her lengths, in metres; and how far off her bow line it bears as it closes in, in degrees.</summary>
        public const double LoomLeast = 150.0;
        public const double LoomLengths = 1.4;
        public const double LoomBearingDeg = 22.0;

        /// <summary>How far astern of the gash's aft end it drifts off to, at least and in her lengths; its bearing off her stern line; the least speed it gathers toward, in metres a second; and how far it turns as it goes, in degrees.</summary>
        public const double DriftLeast = 110.0;
        public const double DriftLengths = 1.0;
        public const double DriftBearingDeg = 18.0;
        public const double DriftSpeed = 2.5;
        public const double DriftTurnDeg = 35.0;

        /// <summary>How high it towers over the sea, as a share of her top deck's height over it, at least and at most; how deep it goes under, as a share of its height, never deeper than SeaShare of the sea there; and how far its foot stands under that depth.</summary>
        public const double TowersLeast = 1.4;
        public const double TowersMost = 1.8;
        public const double Draught = 2.0;
        public const double SeaShare = 0.9;
        public const double Foot = 1.05;

        /// <summary>The least height of her top deck over the sea it is measured against, in metres.</summary>
        public const double DeckLeast = 3.0;

        /// <summary>The bergs, one picked a match, each modelled BergHeight metres over the sea, its spur toward her.</summary>
        public static readonly string[] Bergs = { "berg_tabular", "berg_drydock", "berg_wedge" };
        public const double BergHeight = 10.0;

        /// <summary>How near two of a model's points along +z stand to be its spur's blade, in metres.</summary>
        public const double BladeNear = 0.01;

        /// <summary>The spur: how far over the gash's shallowest point and under its deepest its blade runs, how close it lies to the sea at most, and how far its body stands off her shell.</summary>
        public const double BladeOver = 0.4;
        public const double BladeUnder = 1.0;
        public const double BladeTop = -0.3;
        public const double Clear = 0.4;

        /// <summary>The growlers: their models, the span of one at most at BergHeight's measure, how much bigger or smaller than the berg's scale, how many, how far out as a share of the most a berg spreads, and how far round from straight away from her, either way, in degrees.</summary>
        public static readonly string[] Growlers = { "growler_a", "growler_b", "growler_c" };
        public const double GrowlerSpan = 2.4;
        public const double GrowlerSizeLeast = 0.6;
        public const double GrowlerSizeMost = 1.5;
        public const int GrowlerCountLeast = 5;
        public const int GrowlerCountMost = 8;
        public const double GrowlerOutLeast = 1.45;
        public const double GrowlerOutMost = 2.4;
        public const double GrowlerArcDeg = 80.0;
        public const double SpreadMost = 0.85;

        /// <summary>How much of a growler's height stands over the sea: ice floats with nearly all of itself under, a growler a low hump awash (#232).</summary>
        public const double GrowlerFreeboard = 0.2;

        /// <summary>How far a growler rocks on the swell, in degrees, how often, in hertz, and how much faster or slower one rocks than the next, at most, as a share.</summary>
        public const double GrowlerRockDeg = 4.0;
        public const double GrowlerRockHz = 0.2;
        public const double GrowlerRockSpread = 0.25;

        /// <summary>
        /// A berg or a growler as modelled: its faces, three corners each, in its own frame at
        /// BergHeight's measure; each corner's normal; and its bounds.
        /// </summary>
        public sealed class Model
        {
            public Vec3[] Corners = Array.Empty<Vec3>();
            public Vec3[] Normals = Array.Empty<Vec3>();
            public Vec3 Least;
            public Vec3 Most;

            public Model(Vec3[] corners, Vec3[] normals)
            {
                Corners = corners;
                Normals = normals;
                Least = new Vec3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
                Most = -Least;
                foreach (Vec3 corner in corners)
                {
                    Least = Least.Min(corner);
                    Most = Most.Max(corner);
                }
            }

            /// <summary>Its spur's blade: the corners furthest along +z, and halfway up between them.</summary>
            public double BladeZ => Most.Z;

            public double BladeMiddle
            {
                get
                {
                    double low = double.PositiveInfinity;
                    double high = double.NegativeInfinity;
                    foreach (Vec3 corner in Corners)
                    {
                        if (corner.Z > BladeZ - BladeNear)
                        {
                            low = Math.Min(low, corner.Y);
                            high = Math.Max(high, corner.Y);
                        }
                    }

                    return (low + high) * 0.5;
                }
            }
        }

        /// <summary>A growler: its model, where it floats in the berg's frame, its turn, its size, its rocking's phase about x and z, and its pace.</summary>
        public sealed class Growler
        {
            public string Model = "";
            public Vec3 At;
            public double Yaw;
            public double Size = 1.0;
            public double PhaseX;
            public double PhaseZ;
            public double Pace = 1.0;
        }

        /// <summary>Ticks: the strike, and the end of the scrape.</summary>
        public readonly int HitTick;
        public readonly int ScrapeEnd;

        /// <summary>The model it is drawn from, of Bergs; how high it towers, how wide it stands out from its middle at most, and how deep it goes, in metres.</summary>
        public readonly string Berg;
        public readonly double Height;
        public readonly double Radius;
        public readonly double Depth;

        private readonly int _side;
        private readonly List<Vec3> _line = new List<Vec3>();
        private readonly double _lineLength;
        private readonly double _loom;
        private readonly double _drift;
        private readonly double _scrapeSpeed;
        private double _reach;
        private readonly double _bladeLow;
        private readonly double _bladeHigh;
        private readonly List<Vec3> _shape = new List<Vec3>();
        private Vec3[] _normals = Array.Empty<Vec3>();
        private readonly List<Growler> _growlers = new List<Growler>();

        /// <summary>
        /// The berg a hit, struck at a tick, makes on her layout in the match of a seed: its spur
        /// running along the trace — the gash on her shell, aft to fore, ship-local — or, without
        /// one, along the hit's own line on her shell; under at most a sea that deep. The models
        /// are asked for by name, of Bergs and Growlers.
        /// </summary>
        public IcebergPlanner(
            IcebergHit hit,
            int struck,
            ShipLayout layout,
            long matchSeed,
            Func<string, Model> models,
            Vec3[]? trace = null,
            double seaDepth = double.PositiveInfinity)
        {
            ShipStructure structure = layout.Structure!;
            HitTick = struck;
            ScrapeEnd = struck + Ticks.FromSeconds(GashSeconds);
            _side = hit.Side >= 0 ? 1 : -1;
            IReadOnlyList<Vec3> line = trace != null && trace.Length >= 2 ? trace : HitLine(hit, structure);
            for (int index = line.Count - 1; index >= 0; index--)
            {
                Vec3 point = line[index];
                _line.Add(new Vec3(point.X, point.Y - structure.WaterlineY, point.Z));
            }

            _lineLength = Length(_line);
            Span(structure, out double aft, out double fore);
            double shipLength = fore - aft;
            _loom = Math.Max(LoomLeast, shipLength * LoomLengths);
            _drift = Math.Max(DriftLeast, shipLength * DriftLengths);
            _scrapeSpeed = _lineLength / Math.Max(ScrapeEnd - HitTick, 1);
            SimRng rng = SeedStreams.Derive(matchSeed, "iceberg");
            double deck = Math.Max(TopDeck(layout) - structure.WaterlineY, DeckLeast);
            Height = deck * rng.RandfRange(TowersLeast, TowersMost);
            Berg = Bergs[rng.RandiRange(0, Bergs.Length - 1)];
            Model model = models(Berg);
            Radius = (model.Most.X - model.Least.X) * 0.5 * Height / BergHeight;
            Depth = Height * Draught;
            if (!double.IsInfinity(seaDepth) && seaDepth > 0.0)
            {
                Depth = Math.Min(Depth, seaDepth * SeaShare);
            }

            double shallowest = double.NegativeInfinity;
            double deepest = double.PositiveInfinity;
            double standoff = 0.0;
            foreach (Vec3 point in _line)
            {
                shallowest = Math.Max(shallowest, point.Y);
                deepest = Math.Min(deepest, point.Y);
                standoff = Math.Max(standoff, BeamAt(structure, point.X) - (point.Z * _side));
            }

            _bladeLow = Math.Max(deepest - BladeUnder, -Depth * 0.85);
            _bladeHigh = Math.Max(Math.Min(shallowest + BladeOver, BladeTop), _bladeLow + 0.2);
            Build(model, standoff + Clear);
            FloatGrowlers(matchSeed, models);
        }

        /// <summary>The berg of a schedule's hit on her layout in the match of a seed, along the gash it struck; null when nothing strikes her.</summary>
        public static IcebergPlanner? ForMatch(SinkSchedule schedule, ShipLayout layout, long matchSeed, Func<string, Model> models)
        {
            IcebergHit? hit = schedule.Hit();
            if (hit == null || layout.Structure == null)
            {
                return null;
            }

            HitDamage? damage = schedule.Damage();
            return new IcebergPlanner(
                hit,
                schedule.HitTick(),
                layout,
                matchSeed,
                models,
                damage?.Trace,
                damage?.SeaDepth ?? double.PositiveInfinity);
        }

        /// <summary>Its faces, three corners each, in its own frame (spur along +z, the sea at y = 0).</summary>
        public IReadOnlyList<Vec3> Shape => _shape;

        /// <summary>Each corner's normal, in Shape's order: as modelled, but flat across a face the spur's blade was drawn out on.</summary>
        public IReadOnlyList<Vec3> Normals => _normals;

        /// <summary>The growlers floating round it, as the seed has them.</summary>
        public IReadOnlyList<Growler> Floating => _growlers;

        /// <summary>The struck side: 1 starboard, -1 port.</summary>
        public int Side => _side;

        /// <summary>The spur's blade, in its own frame: the point of it at a height over the sea.</summary>
        public Vec3 Spur(double y)
        {
            return new Vec3(0.0, Math.Min(Math.Max(y, _bladeLow), _bladeHigh), _reach);
        }

        /// <summary>
        /// Where a growler floats at a tick — a fraction between two for a frame drawn between
        /// them — in the berg's frame, on the sea, and how it is turned: its yaw and its rocking.
        /// </summary>
        public void GrowlerAt(int index, double tick, out Vec3 at, out Basis turn)
        {
            Growler growler = _growlers[index];
            double swing = 2.0 * Math.PI * GrowlerRockHz * growler.Pace * tick / Ticks.Rate;
            double rock = GrowlerRockDeg * Math.PI / 180.0;
            Basis tilt = new Basis(new Vec3(1.0, 0.0, 0.0), rock * Math.Sin(swing + growler.PhaseX))
                * new Basis(new Vec3(0.0, 0.0, 1.0), rock * Math.Sin((swing * 1.3) + growler.PhaseZ));
            turn = tilt * new Basis(Vec3.Up, growler.Yaw);
            at = growler.At;
        }

        /// <summary>Where it stands at a tick — a fraction between two for a frame drawn between them — in the sea's frame: on the sea, its spur's blade wherever the spur is then.</summary>
        public Transform3D PoseAt(double tick)
        {
            Vec3 at = SpurAt(tick);
            Basis basis = new Basis(Vec3.Up, Yaw(tick));
            Vec3 origin = at - (basis * new Vec3(0.0, 0.0, _reach));
            return new Transform3D(basis, new Vec3(origin.X, 0.0, origin.Z));
        }

        /// <summary>Where the point of its spur is at a tick, in the sea's frame: on the gash as it scrapes along it, at the gash's height there.</summary>
        public Vec3 SpurAt(double tick)
        {
            if (tick < HitTick)
            {
                double share = Clamp01((HitTick - tick) / Math.Max(HitTick, 1.0));

                // Closing in at the speed it scrapes at when it strikes, and faster further off.
                double even = Clamp01(_scrapeSpeed * Math.Max(HitTick, 1.0) / _loom);
                double off = _loom * ((even * share) + ((1.0 - even) * share * share));
                double bearing = LoomBearingDeg * Math.PI / 180.0;
                return _line[0] + (new Vec3(Math.Cos(bearing), 0.0, _side * Math.Sin(bearing)) * off);
            }

            if (tick <= ScrapeEnd)
            {
                return Along(_line, (tick - HitTick) / Math.Max(ScrapeEnd - HitTick, 1.0));
            }

            double gone = _drift * Gone(tick);
            double away = DriftBearingDeg * Math.PI / 180.0;
            return _line[_line.Count - 1] + (new Vec3(-Math.Cos(away), 0.0, _side * Math.Sin(away)) * gone);
        }

        /// <summary>How far it has gone of its drift at a tick after the scrape, 0…1: going off as fast as it scraped, gathering way toward DriftSpeed, and slowing: 1 − e^(−kt)·(1 + (k − a)t).</summary>
        private double Gone(double tick)
        {
            double since = tick - ScrapeEnd;
            double scraped = _scrapeSpeed / _drift;
            double pace = Math.Max(_scrapeSpeed, DriftSpeed / Ticks.Rate) / _drift;
            return 1.0 - (Math.Exp(-pace * since) * (1.0 + ((pace - scraped) * since)));
        }

        /// <summary>Which way it faces at a tick: its spur toward her, turning as it drifts off.</summary>
        private double Yaw(double tick)
        {
            double yaw = _side == 1 ? Math.PI : 0.0;
            if (tick > ScrapeEnd)
            {
                yaw += _side * DriftTurnDeg * Math.PI / 180.0 * Gone(tick);
            }

            return yaw;
        }

        /// <summary>Builds its faces from a model: scaled to its height, nothing under its foot, and the spur's blade standing a standoff out past the rest over the sea toward her, as deep as the gash is.</summary>
        private void Build(Model model, double standoff)
        {
            double scale = Height / BergHeight;
            double inboard = double.NegativeInfinity;
            foreach (Vec3 corner in model.Corners)
            {
                if (corner.Y >= 0.0)
                {
                    inboard = Math.Max(inboard, corner.Z * scale);
                }
            }

            _reach = inboard + standoff;
            double foot = -Depth * Foot;
            double bladeZ = model.BladeZ;
            double bladeMiddle = model.BladeMiddle;
            HashSet<int> drawnOut = new HashSet<int>();
            for (int index = 0; index < model.Corners.Length; index++)
            {
                Vec3 corner = model.Corners[index];
                Vec3 point = corner * scale;
                if (corner.Z > bladeZ - BladeNear)
                {
                    point = new Vec3(0.0, corner.Y > bladeMiddle ? _bladeHigh : _bladeLow, _reach);
                    drawnOut.Add(index / 3);
                }

                _shape.Add(point.WithY(Math.Max(point.Y, foot)));
            }

            // A face drawn out to the blade lies flat as it now lies, facing the way it was modelled to.
            _normals = (Vec3[])model.Normals.Clone();
            foreach (int face in drawnOut)
            {
                int at = face * 3;
                Vec3 a = _shape[at];
                Vec3 flat = (_shape[at + 1] - a).Cross(_shape[at + 2] - a);
                if (flat.LengthSquared() < 1e-12)
                {
                    continue;
                }

                flat = flat.Normalized();
                Vec3 was = model.Normals[at] + model.Normals[at + 1] + model.Normals[at + 2];
                if (flat.Dot(was) < 0.0)
                {
                    flat = -flat;
                }

                for (int corner = 0; corner < 3; corner++)
                {
                    _normals[at + corner] = flat;
                }
            }
        }

        /// <summary>Floats its growlers round its foot as the seed has them, each on its side away from her, out past the most a berg spreads, and none crowding another: a stream of their own.</summary>
        private void FloatGrowlers(long matchSeed, Func<string, Model> models)
        {
            SimRng rng = SeedStreams.Derive(matchSeed, "growlers");
            int count = rng.RandiRange(GrowlerCountLeast, GrowlerCountMost);
            double scale = Height / BergHeight;
            double spread = SpreadMost * Height;
            double arc = GrowlerArcDeg * Math.PI / 180.0;
            for (int attempt = 0; attempt < count * 8 && _growlers.Count < count; attempt++)
            {
                Growler growler = new Growler();
                growler.Model = Growlers[rng.RandiRange(0, Growlers.Length - 1)];
                growler.Size = scale * rng.RandfRange(GrowlerSizeLeast, GrowlerSizeMost);
                double bearing = rng.RandfRange(-arc, arc);
                double out_ = spread * rng.RandfRange(GrowlerOutLeast, GrowlerOutMost);
                Model shape = models(growler.Model);
                double tall = (shape.Most.Y - shape.Least.Y) * growler.Size;
                double over = (GrowlerFreeboard * tall) - (shape.Most.Y * growler.Size);
                growler.At = new Vec3(Math.Sin(bearing) * out_, over, -Math.Cos(bearing) * out_);
                growler.Yaw = rng.RandfRange(0.0, 2.0 * Math.PI);
                growler.PhaseX = rng.RandfRange(0.0, 2.0 * Math.PI);
                growler.PhaseZ = rng.RandfRange(0.0, 2.0 * Math.PI);
                growler.Pace = 1.0 + rng.RandfRange(-GrowlerRockSpread, GrowlerRockSpread);
                if (ClearOfTheGrowlers(growler))
                {
                    _growlers.Add(growler);
                }
            }
        }

        private bool ClearOfTheGrowlers(Growler growler)
        {
            foreach (Growler other in _growlers)
            {
                double room = (growler.Size + other.Size) * GrowlerSpan * Math.Sqrt(0.5);
                if (growler.At.DistanceTo(other.At) < room)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Her shell's line where a hit strikes her, aft to fore, ship-local: for a hit without a gash on her.</summary>
        private static List<Vec3> HitLine(IcebergHit hit, ShipStructure structure)
        {
            List<Vec3> line = new List<Vec3>();
            int steps = Math.Max((int)Math.Ceiling(hit.Length / 2.0), 1);
            for (int step = 0; step <= steps; step++)
            {
                double x = hit.StartX + (hit.Length * step / steps);
                double y = structure.WaterlineY - hit.DepthAt(x);
                HullSection? section = structure.SectionAt(x);
                double z = section != null ? section.ShellAt(y, hit.Side) : double.NaN;
                if (double.IsNaN(z))
                {
                    z = HalfBeam(structure) * hit.Side;
                }

                line.Add(new Vec3(x, y, z));
            }

            return line;
        }

        /// <summary>How far out from her middle she stands at an x along her, anywhere up her side.</summary>
        public static double BeamAt(ShipStructure structure, double x)
        {
            HullSection? section = structure.SectionAt(x);
            if (section == null)
            {
                return HalfBeam(structure);
            }

            double widest = 0.0;
            foreach (Vec2 point in section.Outline)
            {
                widest = Math.Max(widest, Math.Abs(point.X));
            }

            return widest;
        }

        private static double HalfBeam(ShipStructure structure)
        {
            double widest = 0.0;
            foreach (HullSection section in structure.Sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    widest = Math.Max(widest, Math.Abs(point.X));
                }
            }

            return widest;
        }

        private static void Span(ShipStructure structure, out double aft, out double fore)
        {
            aft = double.PositiveInfinity;
            fore = double.NegativeInfinity;
            foreach (HullSection section in structure.Sections)
            {
                aft = Math.Min(aft, section.X - (section.Length * 0.5));
                fore = Math.Max(fore, section.X + (section.Length * 0.5));
            }

            if (!(aft < fore))
            {
                aft = 0.0;
                fore = 0.0;
            }
        }

        private static double TopDeck(ShipLayout layout)
        {
            double top = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                top = Math.Max(top, platform.Height);
            }

            return double.IsInfinity(top) ? layout.Structure!.WaterlineY : top;
        }

        private static double Length(List<Vec3> points)
        {
            double total = 0.0;
            for (int index = 0; index + 1 < points.Count; index++)
            {
                total += points[index].DistanceTo(points[index + 1]);
            }

            return total;
        }

        private static Vec3 Along(List<Vec3> points, double share)
        {
            double left = Length(points) * Clamp01(share);
            for (int index = 0; index + 1 < points.Count; index++)
            {
                double step = points[index].DistanceTo(points[index + 1]);
                if (left <= step && step > 0.0)
                {
                    return points[index].Lerp(points[index + 1], left / step);
                }

                left -= step;
            }

            return points[points.Count - 1];
        }

        private static double Clamp01(double value)
        {
            return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
        }
    }
}
