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
    /// higher and thicker all of it. The Godot game's GashPlanner, its strike and its bursts;
    /// the sea coming in through it inside her (its breach) is not yet ported. Presentation
    /// state only: nothing it does reaches the sim.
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

        private readonly SinkSchedule _schedule;
        private readonly ShipStructure? _structure;

        /// <summary>How big the gash is, 0…1 (Size).</summary>
        private readonly double _size;

        /// <summary>The tick the iceberg struck, as its Holed event told it, or -1 before it.</summary>
        private int _struck = -1;

        public GashPlanner(SinkSchedule schedule, ShipStructure? structure)
        {
            _schedule = schedule;
            _structure = structure;
            HitDamage? damage = schedule.Damage();
            if (damage != null && structure != null)
            {
                _size = Size(damage.Area());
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

        /// <summary>Forgets the strike: a replay sought back past it plays it again.</summary>
        public void Reset()
        {
            _struck = -1;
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
