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
    /// faster the sea climbs; a lurch slapping sheets of it up her low side; in the plunge, the
    /// sea breaking over her sides, boiling up astern, and boiling where she went down. Once her
    /// hull has parted, each on the piece of her it lies on and read as that piece stands
    /// (FxPieces): a deck across a cut is two stretches, each crossed by the sea as its own
    /// piece has it, and its torn end an edge the sea throws spray off. The Godot game's FxPlanner (its splashes and floods) and FxWaterlines,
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

        /// <summary>
        /// The plunge: everything the sea does is PlungeBoost harder; it breaks over her sides
        /// from Swallow under a deck's edge to Swallow over it, every SwallowTicks, PlungeRise
        /// high, leaning PlungeLean back over her; a lurch slaps it LurchRise up her low side.
        /// Sheets of it run her length LurchSpacing apart, SheetClear outside her shell.
        /// </summary>
        public const double PlungeBoost = 1.6;
        public const double Swallow = 0.8;
        public const int SwallowTicks = 24;
        public const double PlungeRise = 4.5;
        public const double PlungeLean = 0.3;
        public const double LurchRise = 2.4;
        public const double LurchSpacing = 6.0;
        public const double SheetClear = 0.3;

        /// <summary>
        /// All through the plunge, every AsternTicks, air blown out of her boils up on the sea
        /// off her stern, from ClearAstern to Astern metres aft or up to Astern along a quarter,
        /// Quarter to Quarter + AsternSpread out from her side, AsternBoil round for
        /// AsternSeconds; once every deck is under, the sea boils where she went for BoilSeconds.
        /// </summary>
        public const int AsternTicks = 50;
        public const double ClearAstern = 3.0;
        public const double Astern = 14.0;
        public const double Quarter = 4.0;
        public const double AsternSpread = 10.0;
        public const double AsternBoil = 2.0;
        public const double AsternSeconds = 3.0;
        public const double BoilSeconds = 14.0;

        /// <summary>
        /// Wreckage: a piece thrown overboard comes down Overboard past the deck's edge; she
        /// leaves Wreckage pieces where she went down. Furniture is not thrown: it stands till
        /// the water takes it.
        /// </summary>
        public const double Overboard = 1.2;

        /// <summary>The seconds of the plunge over which the spray blown over her gathers to its worst.</summary>
        public const double RainGather = 8.0;

        /// <summary>How hard a breaking railing's splinters fly, as the ticks of stagger a landing that hard costs.</summary>
        public const double LandingSplinters = 20.0;
        public const int Wreckage = 6;
        public static readonly HashSet<string> Furniture = new HashSet<string> { "dining_table", "dining_chair" };

        /// <summary>How far past a deck's plane every corner must stand from the sea to be passed over, in metres.</summary>
        public const double ClearOfSea = 0.01;

        private readonly ShipLayout _layout;
        private readonly SinkSchedule _schedule;
        private readonly CellMap? _cells;

        /// <summary>Per platform, whether it stands out in the open air (its middle in none of her cells).</summary>
        private readonly bool[] _open;

        /// <summary>Per piece of her, per platform, per end of its waterline on that piece, how near its next burst of spray is, 0…1.</summary>
        private readonly double[] _spray;

        /// <summary>Every platform's area together, in the ship plane, and the middle of it on the sea.</summary>
        private readonly Rect2 _hull;
        private readonly Vec3 _centre;

        public SeaPlanner(ShipLayout layout, SinkSchedule schedule)
        {
            _layout = layout;
            _schedule = schedule;
            _cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            _open = new bool[layout.Platforms.Count];
            _spray = new double[schedule.PieceCount() * layout.Platforms.Count * 2];
            _hull = layout.Platforms.Count != 0 ? layout.Platforms[0].Area : new Rect2(0, 0, 0, 0);
            foreach (ShipPlatform platform in layout.Platforms)
            {
                _hull = _hull.Merge(platform.Area);
            }

            Vec2 centre = _hull.GetCenter();
            _centre = new Vec3(centre.X, 0.0, centre.Y);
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
            return !_cells.Covered(point);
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

            ShipPose then = _schedule.PoseAt((int)previous["tick"]);
            ShipPose now = _schedule.PoseAt(tick);
            int plunged = _schedule.PlungeTick();
            bool plunging = plunged >= 0 && plunged <= tick;
            foreach (SimEvent told in events)
            {
                if (told.Kind == SimEvent.EventKind.ShipLurched)
                {
                    Lurch(told.HeelDeg, told.Tick, cues);
                }
                else if (told.Kind == SimEvent.EventKind.Landed && told.Seat >= 0)
                {
                    // A puff of dust where a falling body comes down, the harder the more it cost (LandingDust).
                    List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)current["seats"];
                    if (told.Seat < seats.Count)
                    {
                        cues.Add(new FxCue(FxCue.Kind.Dust, told.Tick, (Vec3)seats[told.Seat]["pos"]) { Seat = told.Seat, Strength = told.StaggerTicks });
                    }
                }
                else if (told.Kind == SimEvent.EventKind.RailingBroke && told.Railing >= 0 && told.Railing < _layout.Railings.Count)
                {
                    cues.Add(new FxCue(FxCue.Kind.Splinters, told.Tick, _layout.RailingMiddle(told.Railing, 0.5)) { Strength = LandingSplinters });
                    ShipRailing span = _layout.Railings[told.Railing];
                    Vec3 middle = _layout.RailingMiddle(told.Railing, 0.5);
                    Vec3 outward = EdgeOutward(_layout.Platforms[span.Platform].Area, middle);
                    Vec3 along = new Vec3(span.To.X - span.From.X, 0.0, span.To.Y - span.From.Y) * 0.25;
                    Throw(FxCue.Piece.Plank, middle - along, outward, told.Tick, cues);
                    Throw(FxCue.Piece.Plank, middle + along, outward, told.Tick, cues);
                }
                else if (told.Kind == SimEvent.EventKind.PropLost && told.Prop >= 0 && told.Prop < _layout.Props.Count && !Furniture.Contains(_layout.Props[told.Prop].Kind))
                {
                    Vec3 crate = (Vec3)((List<Dictionary<string, object>>)current["props"])[told.Prop]["pos"];
                    FxCue.Piece piece = _layout.Props[told.Prop].Kind == ShipDrawing.Lifebuoy ? FxCue.Piece.Lifebelt : FxCue.Piece.Crate;
                    Throw(piece, crate, SideOf(crate), told.Tick, cues);
                }
            }

            Floods(then, now, tick, cues);
            Waterlines(then, now, tick, plunging, cues);
            if (plunging)
            {
                Swallowing(now, tick, cues);
                Gone(then, now, tick, cues);
                if (!Sunk(now))
                {
                    // Spray blown over her from where the sea breaks over her, gathering till she is under.
                    double since = (tick - plunged) / (double)Ticks.Rate;
                    cues.Add(new FxCue(FxCue.Kind.Rain, tick, Vec3.Zero) { Strength = Math.Max(0.25, Math.Min(1.0, since / RainGather)) });
                }
                if ((tick - plunged) % AsternTicks == 0)
                {
                    AsternBoils(now, (tick - plunged) / AsternTicks, tick, cues);
                }
            }
        }

        /// <summary>A lurch slaps the sea up her low side in sheets all along it.</summary>
        private void Lurch(double heelDeg, int tick, List<FxCue> cues)
        {
            double side = ShipPose.LowSide(heelDeg).Y;
            if (side == 0.0)
            {
                return;
            }

            int sheets = Sheets();
            double length = _hull.Size.X / sheets;
            for (int index = 0; index < sheets; index++)
            {
                FxCue sheet = SideSheet(_hull.Position.X + (length * (index + 0.5)), length, side, tick);
                sheet.Rise = LurchRise;
                sheet.Toward = new Vec3(0.0, 2.0, side).Normalized();
                cues.Add(sheet);
            }
        }

        /// <summary>In the plunge, every SwallowTicks, the sea breaking over her sides where a deck's edge is going under.</summary>
        private void Swallowing(ShipPose pose, int tick, List<FxCue> cues)
        {
            if (tick % SwallowTicks != 0)
            {
                return;
            }

            int sheets = Sheets();
            double length = _hull.Size.X / sheets;
            for (int index = 0; index < sheets; index++)
            {
                double x = _hull.Position.X + (length * (index + 0.5));
                for (int way = 0; way < 2; way++)
                {
                    double side = (way * 2.0) - 1.0;
                    if (!EdgeAt(x, side, out Vec3 edge))
                    {
                        continue;
                    }

                    double above = FxPieces.At(_schedule, pose, edge).WorldHeight(edge);
                    if (above < -Swallow || above > Swallow)
                    {
                        continue;
                    }

                    FxCue sheet = SideSheet(x, length, side, tick);
                    sheet.Rise = PlungeRise;
                    sheet.Toward = new Vec3(0.0, 2.0, -side * PlungeLean).Normalized();
                    cues.Add(sheet);
                }
            }
        }

        /// <summary>Once every deck still standing is under, the sea boils where she went down.</summary>
        private void Gone(ShipPose then, ShipPose now, int tick, List<FxCue> cues)
        {
            if (!Sunk(now) || Sunk(then))
            {
                return;
            }

            cues.Add(new FxCue(FxCue.Kind.Bubbles, tick, _centre)
            {
                OnSea = true,
                Radius = Math.Min(_hull.Size.X, _hull.Size.Y) * 1.2,
                Seconds = BoilSeconds,
                Strength = 1.0,
            });
            for (int index = 0; index < Wreckage; index++)
            {
                double turn = (2.0 * Math.PI * index / Wreckage) + 0.4;
                Vec3 reach = new Vec3(SimMath.Cos(turn) * _hull.Size.X * 0.35, 0.0, SimMath.Sin(turn) * _hull.Size.Y * 0.5);
                cues.Add(new FxCue(FxCue.Kind.Flotsam, tick, _centre + (reach * 0.5))
                {
                    Wreck = (FxCue.Piece)(index % 4),
                    End = _centre + (reach * 1.6),
                    Toward = reach.Normalized(),
                    OnSea = true,
                });
            }
        }

        /// <summary>A piece of wreckage leaving her at a point (ship space) along a way out (ship plane, unit): over the deck's edge onto the sea.</summary>
        public void Throw(FxCue.Piece piece, Vec3 from, Vec3 outward, int tick, List<FxCue> cues)
        {
            cues.Add(new FxCue(FxCue.Kind.Flotsam, tick, from)
            {
                Wreck = piece,
                End = OverboardFrom(from, outward),
                Toward = outward,
                OnSea = true,
            });
        }

        /// <summary>Where a piece going out a way from a point first clears every deck, and Overboard past, on the sea.</summary>
        private Vec3 OverboardFrom(Vec3 from, Vec3 outward)
        {
            Vec3 at = from;
            Vec3 step = outward * 0.25;
            for (int steps = 0; steps < 200; steps++)
            {
                bool onDeck = false;
                foreach (ShipPlatform platform in _layout.Platforms)
                {
                    if (platform.Area.Grow(0.05).HasPoint(new Vec2(at.X, at.Z)))
                    {
                        onDeck = true;
                        break;
                    }
                }

                if (!onDeck)
                {
                    break;
                }

                at += step;
            }

            return new Vec3(at.X, 0.0, at.Z) + (outward * Overboard);
        }

        /// <summary>Out of her the way a point lies from her middle line: to port or to starboard.</summary>
        private Vec3 SideOf(Vec3 point)
        {
            return new Vec3(0.0, 0.0, point.Z >= _centre.Z ? 1.0 : -1.0);
        }

        /// <summary>The turn'th boil of air off her stern in the plunge: astern, or off a quarter, side by side in turn, spread round.</summary>
        private void AsternBoils(ShipPose pose, int turn, int tick, List<FxCue> cues)
        {
            double side = turn % 2 == 0 ? 1.0 : -1.0;
            double along = (turn * 0.618) % 1.0;
            double out_ = (turn * 0.382) % 1.0;
            double half = _hull.Size.Y * 0.5;
            double stern = _hull.Position.X;
            Vec3 at = along < 0.5
                ? new Vec3(stern - (ClearAstern + ((Astern - ClearAstern) * along * 2.0)), 0.0, side * half * out_)
                : new Vec3(stern + (Astern * ((along * 2.0) - 1.0)), 0.0, side * (half + Quarter + (AsternSpread * out_)));
            at = new Vec3(at.X, 0.0, at.Z + _centre.Z);
            cues.Add(new FxCue(FxCue.Kind.Bubbles, tick, at)
            {
                OnSea = true,
                Radius = AsternBoil,
                Seconds = AsternSeconds,
                Strength = 1.0,
            });
            Vec3 away = new Vec3(at.X - _centre.X, 0.0, at.Z - _centre.Z);
            cues.Add(new FxCue(FxCue.Kind.Flotsam, tick, at)
            {
                Wreck = (FxCue.Piece)(turn % 4),
                End = at,
                Toward = away.Length() > 0.0 ? away.Normalized() : new Vec3(-1.0, 0.0, 0.0),
                OnSea = true,
            });
        }

        /// <summary>Whether every deck still standing is under the sea under a pose: each one's highest corner.</summary>
        public bool Sunk(ShipPose pose)
        {
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                if (pose.Collapsed.Contains(platform.Name))
                {
                    continue;
                }

                Rect2 area = platform.Area;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vec3 point = new Vec3(area.Position.X + ((corner & 1) * area.Size.X), platform.Height, area.Position.Y + ((corner >> 1) * area.Size.Y));
                    if (FxPieces.At(_schedule, pose, point).WorldHeight(point) > 0.0)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>How many sheets of spray run her length.</summary>
        private int Sheets()
        {
            return Math.Max(2, (int)(_hull.Size.X / LurchSpacing));
        }

        /// <summary>A sheet of spray on the sea along one side of her (ship-local z, -1 or 1), so long round x, SheetClear outside the widest her shell stands there.</summary>
        private FxCue SideSheet(double x, double length, double side, int tick)
        {
            double z = 0.0;
            foreach (double at in new[] { x - (length * 0.5), x, x + (length * 0.5) })
            {
                double reach = ShellReach(at, side);
                if (EdgeAt(at, side, out Vec3 edge))
                {
                    reach = side > 0.0 ? Math.Max(reach, edge.Z) : Math.Min(reach, edge.Z);
                }

                z = side > 0.0 ? Math.Max(z, reach) : Math.Min(z, reach);
            }

            z += side * SheetClear;
            return new FxCue(FxCue.Kind.Spray, tick, new Vec3(x - (length * 0.5), 0.0, z))
            {
                End = new Vec3(x + (length * 0.5), 0.0, z),
                OnSea = true,
                Strength = 1.0,
            };
        }

        /// <summary>Where her shell stands out farthest on a side of her section at x, as a z; 0 where she has none.</summary>
        private double ShellReach(double x, double side)
        {
            HullSection? section = _layout.Structure?.SectionAt(x);
            double reach = 0.0;
            if (section != null)
            {
                foreach (Vec2 point in section.Outline)
                {
                    reach = Math.Max(reach, point.X * side);
                }
            }

            return reach * side;
        }

        /// <summary>The outermost deck edge on a side of her at x, at its deck's height: false where no deck stands there.</summary>
        private bool EdgeAt(double x, double side, out Vec3 edge)
        {
            edge = Vec3.Zero;
            bool found = false;
            foreach (ShipPlatform platform in _layout.Platforms)
            {
                Rect2 area = platform.Area;
                if (x < area.Position.X || x > area.Position.X + area.Size.X)
                {
                    continue;
                }

                double z = side > 0.0 ? area.Position.Y + area.Size.Y : area.Position.Y;
                if (!found || (side * z) > (side * edge.Z) || ((side * z) == (side * edge.Z) && platform.Height > edge.Y))
                {
                    edge = new Vec3(x, platform.Height, z);
                    found = true;
                }
            }

            return found;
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
                if (FxPieces.At(_schedule, now, over).WorldHeight(over) >= 0.0 || FxPieces.At(_schedule, then, over).WorldHeight(over) < 0.0
                    || now.Collapsed.Contains(platform.Name))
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

        /// <summary>
        /// Where the sea crosses each open deck still standing: wash along the line, spray at
        /// its ends on the deck's edge. Once she has parted, along each stretch of a deck on a
        /// piece standing, as that piece stands.
        /// </summary>
        private void Waterlines(ShipPose then, ShipPose now, int tick, bool plunging, List<FxCue> cues)
        {
            int platforms = _layout.Platforms.Count;
            bool whole = SinkingFx.Whole(now);
            int[] standing = now.Standing;
            for (int place = 0; place < standing.Length; place++)
            {
                int piece = standing[place];
                ShipPose view = now.OfPiece(piece);
                ShipPose before = then.OfPiece(piece);
                Vec2 stretch = whole ? new Vec2(double.NegativeInfinity, double.PositiveInfinity) : FxPieces.Stretch(standing, _schedule, place);
                Vec3 uphill = Uphill(view);
                for (int index = 0; index < platforms; index++)
                {
                    ShipPlatform platform = _layout.Platforms[index];
                    int slot = ((piece * platforms) + index) * 2;
                    if (!_open[index] || now.Collapsed.Contains(platform.Name) || !FxPieces.Cut(platform.Area, stretch, out Rect2 area)
                        || !Crossing(area, platform.Height, view, out Vec3 a, out Vec3 b))
                    {
                        _spray[slot] = 0.0;
                        _spray[slot + 1] = 0.0;
                        continue;
                    }

                    Vec3 middle = (a + b) * 0.5;
                    double climbing = (before.WorldHeight(middle) - view.WorldHeight(middle)) * Ticks.Rate;
                    double strength = Math.Max(WashLeast, Math.Min(Math.Abs(climbing) / RushSpeed * (plunging ? PlungeBoost : 1.0), 1.0));
                    cues.Add(new FxCue(FxCue.Kind.Wash, tick, a) { End = b, Toward = uphill, Strength = strength, OnSea = true, On = piece });
                    // In the plunge the sea breaking over her sides (Swallowing) is the spray.
                    for (int end = 0; end < (plunging ? 0 : 2); end++)
                    {
                        int at = slot + end;
                        _spray[at] += SprayRate * strength * Ticks.SecondsPerTick;
                        if (_spray[at] < 1.0)
                        {
                            continue;
                        }

                        _spray[at] %= 1.0;
                        Vec3 point = end == 0 ? a : b;
                        if (!AtEdge(platform, area, stretch, point) || !Outdoors(point + Vec3.Up))
                        {
                            continue;
                        }

                        Vec3 outward = EdgeOutward(area, point);
                        cues.Add(new FxCue(FxCue.Kind.Spray, tick, point)
                        {
                            OnSea = true,
                            Strength = strength,
                            Rise = LeastSprayRise + ((MostSprayRise - LeastSprayRise) * strength),
                            Toward = ((Vec3.Up * 2.0) + outward).Normalized(),
                            On = piece,
                        });
                    }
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
            return Crossing(platform.Area, platform.Height, pose, out a, out b);
        }

        /// <summary>Crossing() of an area of a deck at a height: a stretch of it on a piece of her.</summary>
        public static bool Crossing(Rect2 area, double height, ShipPose pose, out Vec3 a, out Vec3 b)
        {
            a = Vec3.Zero;
            b = Vec3.Zero;
            Vec3[] corners =
            {
                new Vec3(area.Position.X, height, area.Position.Y),
                new Vec3(area.Position.X + area.Size.X, height, area.Position.Y),
                new Vec3(area.Position.X + area.Size.X, height, area.Position.Y + area.Size.Y),
                new Vec3(area.Position.X, height, area.Position.Y + area.Size.Y),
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

        /// <summary>
        /// Whether a point on the edge of a stretch of a deck is on the edge of the decks: no
        /// deck of the same height carries on past it — or it is where her hull parted, past
        /// which nothing of its piece carries on.
        /// </summary>
        private bool AtEdge(ShipPlatform platform, Rect2 area, Vec2 stretch, Vec3 point)
        {
            Vec3 past = point + (EdgeOutward(area, point) * 0.3);
            if (past.X < stretch.X || past.X > stretch.Y)
            {
                return true;
            }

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
