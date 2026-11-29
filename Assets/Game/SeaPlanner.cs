using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the sea does round her as she sinks, step by step, as cues (FxCue): a splash where
    /// someone goes into it; bubbles over an open deck as the sea reaches its middle; and where
    /// the sea crosses a deck out in the open air, white water along the line (Wash), climbing
    /// as she settles, and spray bursting where that line meets the deck's edge, the harder the
    /// faster the sea climbs. While she is whole; once she has broken, each piece's decks are
    /// left to come. The Godot game's FxPlanner (its splashes and floods) and FxWaterlines,
    /// without their blocks, which only spare a Titanic's 1,349 decks a reading. Presentation
    /// state only: nothing it does reaches the sim.
    /// </summary>
    public sealed class SeaPlanner
    {
        /// <summary>The sea climbing a deck this fast, in m/s, throws its whitest water; a waterline that hardly moves still shows WashLeast of it.</summary>
        public const double RushSpeed = 0.2;
        public const double WashLeast = 0.3;

        /// <summary>Bursts of spray a second where a waterline meets a deck's edge, at full.</summary>
        public const double SprayRate = 2.5;

        /// <summary>How high spray climbs over the sea, in metres, at least and at most by its strength; a splash, by how hard the body came down.</summary>
        public const double LeastSprayRise = 0.6;
        public const double MostSprayRise = 1.6;
        public const double LeastSplashRise = 0.5;
        public const double MostSplashRise = 1.2;

        /// <summary>How fast a falling body comes down, in m/s, that splashes hardest, and the least a splash is.</summary>
        public const double SplashFall = 6.0;
        public const double SplashLeast = 0.35;

        /// <summary>Seconds of bubbles over a deck that has just gone under.</summary>
        public const double BubblesSeconds = 5.0;

        /// <summary>How far past a deck's plane every corner must stand from the sea to be passed over, in metres.</summary>
        public const double ClearOfSea = 0.01;

        private readonly ShipLayout _layout;
        private readonly SinkSchedule _schedule;
        private readonly CellMap? _cells;

        /// <summary>Per platform, whether it stands out in the open air (its middle in none of her cells).</summary>
        private readonly bool[] _open;

        /// <summary>Per platform end of its waterline, how near its next burst of spray is, 0…1.</summary>
        private readonly double[] _spray;

        public SeaPlanner(ShipLayout layout, SinkSchedule schedule)
        {
            _layout = layout;
            _schedule = schedule;
            _cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            _open = new bool[layout.Platforms.Count];
            _spray = new double[layout.Platforms.Count * 2];
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                ShipPlatform platform = layout.Platforms[index];
                Vec2 middle = platform.Area.GetCenter();
                _open[index] = Outdoors(new Vec3(middle.X, platform.Height + 0.5, middle.Y));
            }
        }

        /// <summary>Whether a ship point stands out in the open air: in none of her cells.</summary>
        public bool Outdoors(Vec3 point)
        {
            return _cells == null || _cells.CellAt(point) < 0;
        }

        /// <summary>The cues of the step from one snapshot to the next, whose events that step raised.</summary>
        public void Plan(Dictionary<string, object> previous, Dictionary<string, object> current, IReadOnlyList<SimEvent> events, List<FxCue> cues)
        {
            int tick = (int)current["tick"];
            foreach (SimEvent told in events)
            {
                if (told.Kind == SimEvent.EventKind.EnteredWater || told.Kind == SimEvent.EventKind.KnockedBackIn)
                {
                    Splash(told, previous, current, cues);
                }
            }

            // Broken, each piece stands as its own: its decks are left to come.
            if (_schedule.PieceCount() > 1 && _schedule.PoseAt(tick).Pieces.Count > 1)
            {
                return;
            }

            ShipPose then = _schedule.PoseAt((int)previous["tick"]);
            ShipPose now = _schedule.PoseAt(tick);
            Floods(then, now, tick, cues);
            Waterlines(then, now, tick, cues);
        }

        private static void Splash(SimEvent told, Dictionary<string, object> previous, Dictionary<string, object> current, List<FxCue> cues)
        {
            int seat = told.Seat;
            List<Dictionary<string, object>> now = (List<Dictionary<string, object>>)current["seats"];
            List<Dictionary<string, object>> before = (List<Dictionary<string, object>>)previous["seats"];
            if (seat < 0 || seat >= now.Count || seat >= before.Count)
            {
                return;
            }

            double falling = -((Vec3)before[seat]["vel"]).Y;
            FxCue splash = new FxCue(FxCue.Kind.Splash, told.Tick, (Vec3)now[seat]["pos"])
            {
                OnSea = true,
                Seat = seat,
                Strength = told.Kind == SimEvent.EventKind.KnockedBackIn ? 1.0 : Math.Max(SplashLeast, Math.Min(falling / SplashFall, 1.0)),
            };
            splash.Rise = LeastSplashRise + ((MostSplashRise - LeastSplashRise) * splash.Strength);
            cues.Add(splash);
        }

        /// <summary>As the sea reaches the middle of a deck out in the open air: bubbles over it.</summary>
        private void Floods(ShipPose then, ShipPose now, int tick, List<FxCue> cues)
        {
            for (int index = 0; index < _layout.Platforms.Count; index++)
            {
                if (!_open[index])
                {
                    continue;
                }

                ShipPlatform platform = _layout.Platforms[index];
                Vec2 middle = platform.Area.GetCenter();
                Vec3 over = new Vec3(middle.X, platform.Height, middle.Y);
                if (now.WorldHeight(over) >= 0.0 || then.WorldHeight(over) < 0.0 || now.Collapsed.Contains(platform.Name))
                {
                    continue;
                }

                cues.Add(new FxCue(FxCue.Kind.Bubbles, tick, over)
                {
                    OnSea = true,
                    Radius = Math.Min(platform.Area.Size.X, platform.Area.Size.Y) * 0.5,
                    Seconds = BubblesSeconds,
                    Strength = 1.0,
                });
            }
        }

        /// <summary>Where the sea crosses each open deck still standing: wash along the line, spray at its ends on the deck's edge.</summary>
        private void Waterlines(ShipPose then, ShipPose now, int tick, List<FxCue> cues)
        {
            Vec3 uphill = Uphill(now);
            for (int index = 0; index < _layout.Platforms.Count; index++)
            {
                ShipPlatform platform = _layout.Platforms[index];
                if (!_open[index] || now.Collapsed.Contains(platform.Name) || !Crossing(platform, now, out Vec3 a, out Vec3 b))
                {
                    _spray[index * 2] = 0.0;
                    _spray[(index * 2) + 1] = 0.0;
                    continue;
                }

                Vec3 middle = (a + b) * 0.5;
                double climbing = (then.WorldHeight(middle) - now.WorldHeight(middle)) * Ticks.Rate;
                double strength = Math.Max(WashLeast, Math.Min(Math.Abs(climbing) / RushSpeed, 1.0));
                cues.Add(new FxCue(FxCue.Kind.Wash, tick, a) { End = b, Toward = uphill, Strength = strength, OnSea = true });
                for (int end = 0; end < 2; end++)
                {
                    int at = (index * 2) + end;
                    _spray[at] += SprayRate * strength * Ticks.SecondsPerTick;
                    if (_spray[at] < 1.0)
                    {
                        continue;
                    }

                    _spray[at] %= 1.0;
                    Vec3 point = end == 0 ? a : b;
                    if (!AtEdge(platform, point) || !Outdoors(point + Vec3.Up))
                    {
                        continue;
                    }

                    Vec3 outward = EdgeOutward(platform.Area, point);
                    cues.Add(new FxCue(FxCue.Kind.Spray, tick, point)
                    {
                        OnSea = true,
                        Strength = strength,
                        Rise = LeastSprayRise + ((MostSprayRise - LeastSprayRise) * strength),
                        Toward = ((Vec3.Up * 2.0) + outward).Normalized(),
                    });
                }
            }
        }

        /// <summary>
        /// Whether the sea crosses a deck under a pose, and if it does the line it crosses along,
        /// its two ends on the deck's edge: where the pose's world height over the deck's plane
        /// changes sign along its edge.
        /// </summary>
        public static bool Crossing(ShipPlatform platform, ShipPose pose, out Vec3 a, out Vec3 b)
        {
            a = Vec3.Zero;
            b = Vec3.Zero;
            Rect2 area = platform.Area;
            Vec3[] corners =
            {
                new Vec3(area.Position.X, platform.Height, area.Position.Y),
                new Vec3(area.Position.X + area.Size.X, platform.Height, area.Position.Y),
                new Vec3(area.Position.X + area.Size.X, platform.Height, area.Position.Y + area.Size.Y),
                new Vec3(area.Position.X, platform.Height, area.Position.Y + area.Size.Y),
            };
            double[] heights = new double[4];
            bool over = false;
            bool under = false;
            for (int index = 0; index < 4; index++)
            {
                heights[index] = pose.WorldHeight(corners[index]);
                over |= heights[index] > ClearOfSea;
                under |= heights[index] < -ClearOfSea;
            }

            if (!over || !under)
            {
                return false;
            }

            int found = 0;
            for (int index = 0; index < 4 && found < 2; index++)
            {
                double aboveA = heights[index];
                double aboveB = heights[(index + 1) % 4];
                if ((aboveA < 0.0) == (aboveB < 0.0))
                {
                    continue;
                }

                Vec3 point = corners[index].Lerp(corners[(index + 1) % 4], aboveA / (aboveA - aboveB));
                if (found == 0)
                {
                    a = point;
                }
                else
                {
                    b = point;
                }

                found++;
            }

            return found == 2;
        }

        /// <summary>Uphill on her decks under a pose, in ship space, level with them: the way the sea climbs.</summary>
        public static Vec3 Uphill(ShipPose pose)
        {
            Basis basis = pose.Transform.Basis;

            // A deck's world height rises along x by basis.X.Y and along z by basis.Z.Y: uphill is that way.
            Vec3 up = new Vec3(basis.X.Y, 0.0, basis.Z.Y);
            return up.LengthSquared() > 1e-12 ? up.Normalized() : Vec3.Zero;
        }

        /// <summary>Whether a point on a deck's edge is on the edge of the decks: no deck of the same height carries on past it.</summary>
        private bool AtEdge(ShipPlatform platform, Vec3 point)
        {
            Vec3 past = point + (EdgeOutward(platform.Area, point) * 0.3);
            foreach (ShipPlatform other in _layout.Platforms)
            {
                if (other != platform && Math.Abs(other.Height - platform.Height) < 0.05 && other.Contains(past.X, past.Z))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The way out of an area across its nearest edge from a point on or in it, level.</summary>
        public static Vec3 EdgeOutward(Rect2 area, Vec3 point)
        {
            double toLow = point.X - area.Position.X;
            double toHigh = area.Position.X + area.Size.X - point.X;
            double toNear = point.Z - area.Position.Y;
            double toFar = area.Position.Y + area.Size.Y - point.Z;
            double least = Math.Min(Math.Min(toLow, toHigh), Math.Min(toNear, toFar));
            if (least == toLow)
            {
                return new Vec3(-1.0, 0.0, 0.0);
            }

            if (least == toHigh)
            {
                return new Vec3(1.0, 0.0, 0.0);
            }

            return least == toNear ? new Vec3(0.0, 0.0, -1.0) : new Vec3(0.0, 0.0, 1.0);
        }
    }
}
