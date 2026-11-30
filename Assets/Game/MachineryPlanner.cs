using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her machinery and her funnel as she sinks (the Godot game's FxPlanner._machinery,
    /// _funnel_going and its belches, with RoomOutlets and MachineryWater): steam up out of
    /// the skylights over a machinery room as the sea first reaches its floor, and harder as it
    /// drowns its machine, the funnel steaming then too; soot belched from her funnel as the
    /// plunge begins, as it is torn loose and as its top comes down near the sea; and a hiss of
    /// steam on the sea as it goes under; and a puff of steam out of a boiler front as the water
    /// puts its fire out (Furnaces.Burning). Never from a funnel that has fallen (the Godot game
    /// belches from where it stood). Once her hull has parted, each machinery room is read as
    /// the piece of her its middle lies on stands, and her funnel as the piece it stands on
    /// (FxPieces). Presentation
    /// state only: nothing it does reaches the sim.
    /// </summary>
    public sealed class MachineryPlanner
    {
        /// <summary>Steam from a machinery room: as the sea first reaches its floor, and as it drowns the machine, in seconds at full.</summary>
        public const double SteamFirst = 4.0;
        public const double SteamDrowned = 6.0;

        /// <summary>The funnel belches as its top comes down to this height over the sea, in metres.</summary>
        public const double FunnelDip = 6.0;

        /// <summary>How many vents a machinery room breathes through, at most.</summary>
        public const int Vents = 2;

        /// <summary>The puff of steam out of a boiler front as its fire goes out: for how many seconds, how hard.</summary>
        public const double FireOut = 2.5;
        public const double FireOutStrength = 0.5;

        /// <summary>Where a machinery room's machine is taken to stand to when no box of her data stands in it, over its floor, in metres.</summary>
        public const double MachineHeight = 1.5;

        private readonly SinkSchedule _schedule;

        /// <summary>Her funnel's top, the last of them, ship space; and the fitting it is, to know when it falls. Null for none.</summary>
        private readonly Vec3? _funnel;
        private readonly ShipFitting? _funnelFitting;

        /// <summary>The machinery rooms' floor corners then machine tops, five points a room, read wet together.</summary>
        private readonly StillPoints? _points;

        /// <summary>Per machinery room, the x along her of its middle; and per piece of her, the same points read under its own cells (a piece's pose numbers its cells its own way).</summary>
        private readonly List<double> _middles = new List<double>();
        private readonly Dictionary<int, StillPoints> _pieces = new Dictionary<int, StillPoints>();

        /// <summary>Per machinery room, the vents its steam comes up through, ship space.</summary>
        private readonly List<Vec3[]> _vents = new List<Vec3[]>();

        /// <summary>What each point read under the pose at _tick; -1 before any.</summary>
        private byte[] _wet = Array.Empty<byte>();
        private int _tick = -1;

        /// <summary>Her boiler fronts' fires, whose going out steams.</summary>
        private readonly List<Furnaces.Fire> _fires;

        public MachineryPlanner(ShipLayout layout, SinkSchedule schedule)
        {
            _schedule = schedule;
            ShipStructure? structure = layout.Structure;
            CellMap? cells = structure != null ? new CellMap(structure) : null;
            if (structure != null)
            {
                foreach (ShipFitting fitting in structure.Fittings)
                {
                    if (fitting.Kind != ShipFitting.FittingKind.Funnel)
                    {
                        continue;
                    }

                    foreach (ShipBlocker blocker in layout.Blockers)
                    {
                        if (FallenFunnels.StandsOn(fitting, blocker))
                        {
                            _funnel = new Vec3(blocker.Centre.X, blocker.Top, blocker.Centre.Y);
                            _funnelFitting = fitting;
                            break;
                        }
                    }
                }
            }

            HashSet<string> machinery = new HashSet<string>();
            if (structure != null)
            {
                foreach (FloodCell cell in structure.Cells)
                {
                    if (cell.Kind == FloodCell.CellKind.Machinery)
                    {
                        machinery.UnionWith(cell.Rooms);
                    }
                }
            }

            List<Vec3> points = new List<Vec3>();
            foreach (ShipRoom room in layout.Rooms)
            {
                if (!machinery.Contains(room.Name))
                {
                    continue;
                }

                Rect2 area = room.Area;
                List<Vec3> found = new List<Vec3>();
                for (int share = 0; share < Vents; share++)
                {
                    Vec2 at = new Vec2(area.Position.X + (area.Size.X * (share + 1.0) / (Vents + 1.0)), area.GetCenter().Y);
                    double deck = DeckOver(layout, at, room.FloorHeight);
                    Vec3 vent = new Vec3(at.X, deck, at.Y);
                    if (!double.IsNaN(deck) && !cells.Covered(vent + new Vec3(0.0, 0.5, 0.0)))
                    {
                        found.Add(vent);
                    }
                }

                _vents.Add(found.ToArray());
                _middles.Add(area.GetCenter().X);
                points.Add(new Vec3(area.Position.X, room.FloorHeight, area.Position.Y));
                points.Add(new Vec3(area.Position.X + area.Size.X, room.FloorHeight, area.Position.Y));
                points.Add(new Vec3(area.Position.X + area.Size.X, room.FloorHeight, area.Position.Y + area.Size.Y));
                points.Add(new Vec3(area.Position.X, room.FloorHeight, area.Position.Y + area.Size.Y));
                points.Add(Machine(layout, room));
            }

            _points = points.Count != 0 ? new StillPoints(points.ToArray()) : null;
            _fires = Furnaces.Of(layout);
        }

        /// <summary>How many boiler fronts' fires she has.</summary>
        public int Fires => _fires.Count;

        /// <summary>How many machinery rooms she has, and the vents of one.</summary>
        public int Rooms => _vents.Count;

        public IReadOnlyList<Vec3> VentsOf(int room) => _vents[room];

        /// <summary>Her funnel's top, ship space; null where she has none.</summary>
        public Vec3? Funnel => _funnel;

        /// <summary>The funnel whose machinery steams and which coughs as it is torn loose (FailurePlanner leaves it be then); null for none.</summary>
        public ShipFitting? FunnelFitting => _funnelFitting;

        /// <summary>The cues of the step from one tick to another, whose events that step raised.</summary>
        public void Plan(int fromTick, int tick, IReadOnlyList<SimEvent> events, List<FxCue> cues)
        {
            ShipPose now = _schedule.PoseAt(tick);
            ShipPose then = _schedule.PoseAt(fromTick);
            bool standing = Standing(now, tick);
            foreach (SimEvent told in events)
            {
                if (told.Kind == SimEvent.EventKind.PlungeBegan && standing)
                {
                    cues.Add(new FxCue(FxCue.Kind.Belch, tick, _funnel!.Value) { Strength = 1.0 });
                }

            }

            // Torn loose, her funnel coughs out the soot in it as it goes.
            foreach (FunnelFall fall in now.Falls)
            {
                if (fall.Fitting == _funnelFitting && fall.FallsAt > fromTick && fall.FallsAt <= tick)
                {
                    cues.Add(new FxCue(FxCue.Kind.Belch, tick, _funnel!.Value) { Strength = 0.8 });
                }
            }

            Machinery(then, now, fromTick, tick, standing, cues);
            FiresOut(then, now, tick, cues);
            if (standing)
            {
                FunnelGoing(then, now, tick, cues);
            }
        }

        /// <summary>Whether her funnel stands under a pose at a tick: she has one, and it has not begun to fall.</summary>
        public bool Standing(ShipPose pose, int tick)
        {
            if (_funnel == null)
            {
                return false;
            }

            foreach (FunnelFall fall in pose.Falls)
            {
                if (fall.Fitting == _funnelFitting && tick >= fall.FallsAt)
                {
                    return false;
                }
            }

            return true;
        }

        private void Machinery(ShipPose then, ShipPose now, int fromTick, int tick, bool standing, List<FxCue> cues)
        {
            if (_points == null)
            {
                return;
            }

            byte[] before = _tick >= 0 && _tick == fromTick ? _wet : Read(then);
            byte[] after = Read(now);
            _wet = after;
            _tick = tick;
            for (int slot = 0; slot < _vents.Count; slot++)
            {
                int first = slot * 5;
                bool reached = after[first] + after[first + 1] + after[first + 2] + after[first + 3] > 0;
                bool was = before[first] + before[first + 1] + before[first + 2] + before[first + 3] > 0;
                if (reached && !was)
                {
                    Steam(_vents[slot], SteamFirst, 0.6, tick, cues);
                }

                if (after[first + 4] == 1 && before[first + 4] == 0)
                {
                    Steam(_vents[slot], SteamDrowned, 1.0, tick, cues);
                    if (standing)
                    {
                        Steam(new[] { _funnel!.Value }, SteamDrowned, 1.0, tick, cues);
                    }
                }
            }
        }

        /// <summary>What each point reads under a pose: once she has parted, each room's as the piece its middle lies on stands.</summary>
        private byte[] Read(ShipPose pose)
        {
            if (SinkingFx.Whole(pose))
            {
                _points!.Read(pose);
                return (byte[])_points.WetAll().Clone();
            }

            byte[] wet = new byte[_points!.Size()];
            foreach (int piece in pose.Standing)
            {
                if (!_pieces.TryGetValue(piece, out StillPoints? points))
                {
                    Vec3[] all = new Vec3[_points.Size()];
                    for (int index = 0; index < all.Length; index++)
                    {
                        all[index] = _points.Point(index);
                    }

                    points = new StillPoints(all);
                    _pieces[piece] = points;
                }

                points.Read(pose.OfPiece(piece));
                byte[] read = points.WetAll();
                for (int slot = 0; slot < _middles.Count; slot++)
                {
                    if (FxPieces.Along(pose.Standing, _schedule, _middles[slot]) == piece)
                    {
                        System.Array.Copy(read, slot * 5, wet, slot * 5, 5);
                    }
                }
            }

            return wet;
        }

        /// <summary>A puff of steam out of each boiler front whose fire the water has put out in the step.</summary>
        private void FiresOut(ShipPose then, ShipPose now, int tick, List<FxCue> cues)
        {
            foreach (Furnaces.Fire fire in _fires)
            {
                if (Furnaces.Burning(FxPieces.At(_schedule, now, fire.Grate), fire.Grate) <= 0.0
                    && Furnaces.Burning(FxPieces.At(_schedule, then, fire.Grate), fire.Grate) > 0.0)
                {
                    cues.Add(new FxCue(FxCue.Kind.Steam, tick, fire.Mouth) { Inside = true, Seconds = FireOut, Strength = FireOutStrength });
                }
            }
        }

        /// <summary>The funnel belches as its top comes down near the sea, and hisses as it goes under.</summary>
        private void FunnelGoing(ShipPose then, ShipPose now, int tick, List<FxCue> cues)
        {
            Vec3 top = _funnel!.Value;
            double was = FxPieces.At(_schedule, then, top).WorldHeight(top);
            double is_ = FxPieces.At(_schedule, now, top).WorldHeight(top);
            if (is_ < FunnelDip && was >= FunnelDip)
            {
                cues.Add(new FxCue(FxCue.Kind.Belch, tick, top) { Strength = 1.0 });
            }

            if (is_ < 0.0 && was >= 0.0)
            {
                cues.Add(new FxCue(FxCue.Kind.Steam, tick, top) { OnSea = true, Seconds = SteamFirst, Strength = 1.0 });
            }
        }

        private static void Steam(IReadOnlyList<Vec3> vents, double seconds, double strength, int tick, List<FxCue> cues)
        {
            foreach (Vec3 vent in vents)
            {
                cues.Add(new FxCue(FxCue.Kind.Steam, tick, vent) { Seconds = seconds, Strength = strength });
            }
        }

        /// <summary>The top of the machine standing in a room: the tallest box of her data standing on its floor inside it, or MachineHeight over its floor.</summary>
        private static Vec3 Machine(ShipLayout layout, ShipRoom room)
        {
            Vec2 middle = room.Area.GetCenter();
            Vec3 machine = new Vec3(middle.X, room.FloorHeight + MachineHeight, middle.Y);
            double tallest = double.NegativeInfinity;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape != ShipBlocker.BlockerShape.Box || !room.Area.HasPoint(blocker.Centre)
                    || blocker.Bottom > room.FloorHeight + 0.3 || blocker.Bottom < room.FloorHeight - 0.3)
                {
                    continue;
                }

                // A wall runs the room's length or breadth; a machine stands in it.
                if (blocker.Area.Size.X >= room.Area.Size.X * 0.9 || blocker.Area.Size.Y >= room.Area.Size.Y * 0.9)
                {
                    continue;
                }

                if (blocker.Top > tallest)
                {
                    tallest = blocker.Top;
                    machine = new Vec3(blocker.Centre.X, blocker.Top, blocker.Centre.Y);
                }
            }

            return machine;
        }

        /// <summary>The highest deck standing over a point of her plane above a height: NaN for none.</summary>
        private static double DeckOver(ShipLayout layout, Vec2 at, double above)
        {
            double deck = double.NaN;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > above && platform.Area.HasPoint(at) && (double.IsNaN(deck) || platform.Height > deck))
                {
                    deck = platform.Height;
                }
            }

            return deck;
        }
    }
}
