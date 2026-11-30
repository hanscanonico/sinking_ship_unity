using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a deck giving way and her lurches show on her decks (the Godot game's FxPlanner,
    /// its _collapse and _slides), as the other planners plan the rest of the sinking: a deck
    /// collapsing throws a cloud of its dust up over it, splinters, its planks raining on the
    /// open decks round it (Planks, DeckDebris), its wreckage falling to the floor beneath
    /// (Chunks), a few pieces thrown overboard either side, and the shock coughs soot out of
    /// her funnel; a lurch, the plunge's start and every SlideTicks of the plunge send loose
    /// gear sliding down every deck still standing out of the sea (Slide), which DeckDebris
    /// draws where the eye stands on that deck. Presentation only: it reads the events a step
    /// raised and the poses the schedule answers, and moves nothing. Once her hull has parted
    /// it plans on every piece of her as that piece stands (FxPieces; the Godot game's
    /// PieceViews): a deck across a cut slides on each stretch of it as its own piece lies,
    /// each down its own piece's slope in the plunge, where the Godot game slid every deck
    /// down the first piece's.
    /// </summary>
    public sealed class CollapsePlanner
    {
        /// <summary>All through the plunge loose gear slides on down the decks every SlideTicks.</summary>
        public const int SlideTicks = 75;

        /// <summary>The dust a deck giving way throws up billows from this far over it, in metres; the bits of it thrown up rain down this far round it.</summary>
        public const double CloudLift = 0.8;
        public const double DebrisReach = 7.0;

        /// <summary>A deck whose highest corner stands this little over the sea has nothing loose left to slide, in metres.</summary>
        public const double SlideDry = 0.3;

        /// <summary>The wreckage a collapse throws onto the sea, each way.</summary>
        public const int CollapsePieces = 2;

        private readonly ShipLayout _layout;
        private readonly SinkSchedule _schedule;
        private readonly SeaPlanner _sea;
        private readonly MachineryPlanner? _machinery;

        public CollapsePlanner(ShipLayout layout, SinkSchedule schedule, SeaPlanner sea, MachineryPlanner? machinery = null)
        {
            _layout = layout;
            _schedule = schedule;
            _sea = sea;
            _machinery = machinery;
        }

        /// <summary>The cues of the step from one tick to another, whose events that step raised.</summary>
        public void Plan(int fromTick, int tick, IReadOnlyList<SimEvent> events, List<FxCue> cues)
        {
            ShipPose now = _schedule.PoseAt(tick);
            foreach (SimEvent told in events)
            {
                switch (told.Kind)
                {
                    case SimEvent.EventKind.PlatformCollapsed:
                        foreach (ShipPlatform platform in _layout.Platforms)
                        {
                            if (platform.Name == told.Platform)
                            {
                                Collapse(platform, tick, cues);
                            }
                        }

                        // The shock runs through her: the funnel shudders out a cough of soot.
                        if (_machinery?.Funnel is Vec3 funnel && _machinery.Standing(now, tick))
                        {
                            cues.Add(new FxCue(FxCue.Kind.Belch, tick, funnel) { Strength = 0.8 });
                        }

                        break;
                    case SimEvent.EventKind.ShipLurched:
                        Vec2 low = ShipPose.LowSide(told.HeelDeg);
                        if (low.Y != 0.0)
                        {
                            Slides(new Vec3(0.0, 0.0, low.Y), now, tick, cues);
                        }

                        break;
                    case SimEvent.EventKind.PlungeBegan:
                        Slides(null, now, tick, cues);
                        break;
                }
            }

            int plunged = _schedule.PlungeTick();
            for (int at = fromTick + 1; plunged >= 0 && at <= tick; at++)
            {
                int since = at - plunged;
                if (since > 0 && since % SlideTicks == 0)
                {
                    Slides(null, now, tick, cues);
                }
            }
        }

        /// <summary>Down her decks under a pose, in the ship plane, unit.</summary>
        public static Vec3 Downhill(ShipPose pose)
        {
            Vec3 downhill = pose.ShipGravity(1.0);
            return new Vec3(downhill.X, 0.0, downhill.Z).Normalized();
        }

        /// <summary>
        /// Loose gear sliding a way (ship plane, unit) — or, for none, down the slope of the
        /// piece each deck is on — down every deck still standing out of the sea: a cue at the
        /// middle of each stretch of it on a piece standing, its half-extent as End, played on
        /// that piece (On). While she is whole a deck is one stretch.
        /// </summary>
        private void Slides(Vec3? way, ShipPose pose, int tick, List<FxCue> cues)
        {
            bool whole = SinkingFx.Whole(pose);
            int[] standing = pose.Standing;
            for (int place = 0; place < (whole ? 1 : standing.Length); place++)
            {
                ShipPose piece = whole ? pose : pose.OfPiece(standing[place]);
                Vec3 downhill = way ?? Downhill(piece);
                if (downhill.LengthSquared() == 0.0)
                {
                    continue;
                }

                Vec2 stretch = whole ? new Vec2(double.NegativeInfinity, double.PositiveInfinity) : FxPieces.Stretch(standing, _schedule, place);
                foreach (ShipPlatform platform in _layout.Platforms)
                {
                    if (pose.Collapsed.Contains(platform.Name) || !FxPieces.Cut(platform.Area, stretch, out Rect2 area) || Highest(area, platform.Height, piece) < SlideDry)
                    {
                        continue;
                    }

                    Vec2 middle = area.GetCenter();
                    cues.Add(new FxCue(FxCue.Kind.Slide, tick, new Vec3(middle.X, platform.Height, middle.Y))
                    {
                        End = new Vec3(area.Size.X * 0.5, 0.0, area.Size.Y * 0.5),
                        Toward = downhill,
                        On = whole ? -1 : standing[place],
                    });
                }
            }
        }

        /// <summary>A deck giving way: a cloud of its dust over it, splinters, its planks raining round, its wreckage falling to the floor beneath, and pieces thrown overboard either side.</summary>
        private void Collapse(ShipPlatform platform, int tick, List<FxCue> cues)
        {
            Vec2 middle = platform.Area.GetCenter();
            Vec3 at = new Vec3(middle.X, platform.Height, middle.Y);
            cues.Add(new FxCue(FxCue.Kind.Cloud, tick, at + (Vec3.Up * CloudLift)) { Radius = platform.Area.Size.Length() * 0.5 });
            cues.Add(new FxCue(FxCue.Kind.Splinters, tick, at) { Strength = SeaPlanner.LandingSplinters });
            cues.Add(new FxCue(FxCue.Kind.Planks, tick, at) { Radius = DebrisReach });
            cues.Add(new FxCue(FxCue.Kind.Chunks, tick, at)
            {
                End = new Vec3(platform.Area.Size.X * 0.5, 0.0, platform.Area.Size.Y * 0.5),
                Radius = platform.Height - FloorBeneath(platform),
            });
            for (int way = 0; way < 2; way++)
            {
                double side = way == 0 ? -1.0 : 1.0;
                double z = side < 0.0 ? platform.Area.Position.Y : platform.Area.End.Y;
                for (int index = 0; index < CollapsePieces; index++)
                {
                    double x = platform.Area.Position.X + ((platform.Area.End.X - platform.Area.Position.X) * ((index + 0.5) / 2.0));
                    FxCue.Piece piece = index == 0 ? FxCue.Piece.Plank : FxCue.Piece.Chair;
                    _sea.Throw(piece, new Vec3(x, platform.Height, z), new Vec3(0.0, 0.0, side), tick, cues);
                }
            }
        }

        /// <summary>The height of the highest platform under a platform's middle and lower than it — where its deck lands if it gives way — or its own height when none is (ShipSpace.floor_beneath).</summary>
        public double FloorBeneath(ShipPlatform platform)
        {
            Vec2 middle = platform.Area.GetCenter();
            double beneath = double.NegativeInfinity;
            foreach (ShipPlatform other in _layout.Platforms)
            {
                if (other.Height < platform.Height && other.Contains(middle.X, middle.Y))
                {
                    beneath = System.Math.Max(beneath, other.Height);
                }
            }

            return double.IsNegativeInfinity(beneath) ? platform.Height : beneath;
        }

        /// <summary>How high over the sea the highest corner of an area of a deck at a height stands under a pose.</summary>
        private static double Highest(Rect2 area, double height, ShipPose pose)
        {
            double highest = double.NegativeInfinity;
            for (int corner = 0; corner < 4; corner++)
            {
                double x = corner == 1 || corner == 2 ? area.End.X : area.Position.X;
                double z = corner >= 2 ? area.End.Y : area.Position.Y;
                highest = System.Math.Max(highest, pose.WorldHeight(new Vec3(x, height, z)));
            }

            return highest;
        }
    }
}
