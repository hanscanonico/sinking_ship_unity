using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her layout sorted along her into slices Slice long, so what stands within a reach of a
    /// room — its decks, stairs, boxes and rooms — is found among the few in its slices and
    /// not the thousands of a liner (DeckheadBeams, Cornices): a layout of those alone answers
    /// a question asked of one room as hers does.
    /// </summary>
    public sealed class Neighbourhood
    {
        /// <summary>How long a slice of her is, along her.</summary>
        public const double Slice = 2.0;

        private readonly ShipLayout _layout;
        private readonly double _aft;
        private readonly List<int>[] _platforms;
        private readonly List<int>[] _ramps;
        private readonly List<int>[] _blockers;
        private readonly List<int>[] _rooms;

        public Neighbourhood(ShipLayout layout)
        {
            _layout = layout;
            double aft = double.PositiveInfinity;
            double fore = double.NegativeInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                aft = Math.Min(aft, platform.Area.Position.X);
                fore = Math.Max(fore, platform.Area.Position.X + platform.Area.Size.X);
            }

            foreach (ShipRoom room in layout.Rooms)
            {
                aft = Math.Min(aft, room.Area.Position.X);
                fore = Math.Max(fore, room.Area.Position.X + room.Area.Size.X);
            }

            if (double.IsInfinity(aft))
            {
                aft = 0.0;
                fore = 0.0;
            }

            _aft = aft - Slice;
            int slices = (int)Math.Ceiling((fore - _aft) / Slice) + 2;
            _platforms = Slices(slices);
            _ramps = Slices(slices);
            _blockers = Slices(slices);
            _rooms = Slices(slices);
            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                Sort(_platforms, index, Span(layout.Platforms[index].Area));
            }

            for (int index = 0; index < layout.Ramps.Count; index++)
            {
                Sort(_ramps, index, Span(layout.Ramps[index].Area));
            }

            for (int index = 0; index < layout.Blockers.Count; index++)
            {
                Sort(_blockers, index, Span(Box(layout.Blockers[index])));
            }

            for (int index = 0; index < layout.Rooms.Count; index++)
            {
                Sort(_rooms, index, Span(layout.Rooms[index].Area));
            }
        }

        /// <summary>A layout of what of hers stands within a reach of an area of her plan, in her own order, her structure hers.</summary>
        public ShipLayout Near(Rect2 area, double reach)
        {
            double x0 = area.Position.X - reach;
            double z0 = area.Position.Y - reach;
            double x1 = area.Position.X + area.Size.X + reach;
            double z1 = area.Position.Y + area.Size.Y + reach;
            (int first, int last) = Span(x0, x1);
            ShipLayout near = new ShipLayout { Structure = _layout.Structure };
            foreach (int index in Found(_platforms, first, last))
            {
                if (Meets(_layout.Platforms[index].Area, x0, z0, x1, z1))
                {
                    near.Platforms.Add(_layout.Platforms[index]);
                }
            }

            foreach (int index in Found(_ramps, first, last))
            {
                if (Meets(_layout.Ramps[index].Area, x0, z0, x1, z1))
                {
                    near.Ramps.Add(_layout.Ramps[index]);
                }
            }

            foreach (int index in Found(_blockers, first, last))
            {
                if (Meets(Box(_layout.Blockers[index]), x0, z0, x1, z1))
                {
                    near.Blockers.Add(_layout.Blockers[index]);
                }
            }

            foreach (int index in Found(_rooms, first, last))
            {
                if (Meets(_layout.Rooms[index].Area, x0, z0, x1, z1))
                {
                    near.Rooms.Add(_layout.Rooms[index]);
                }
            }

            return near;
        }

        /// <summary>A blocker's footprint: its box, or the square about its circle.</summary>
        private static Rect2 Box(ShipBlocker blocker)
        {
            return blocker.Shape == ShipBlocker.BlockerShape.Box
                ? blocker.Area
                : new Rect2(blocker.Centre.X - blocker.Radius, blocker.Centre.Y - blocker.Radius, blocker.Radius * 2.0, blocker.Radius * 2.0);
        }

        private static bool Meets(Rect2 area, double x0, double z0, double x1, double z1)
        {
            return area.Position.X <= x1 && area.Position.X + area.Size.X >= x0 && area.Position.Y <= z1 && area.Position.Y + area.Size.Y >= z0;
        }

        private static List<int>[] Slices(int count)
        {
            List<int>[] slices = new List<int>[count];
            for (int index = 0; index < count; index++)
            {
                slices[index] = new List<int>();
            }

            return slices;
        }

        private (int First, int Last) Span(Rect2 area)
        {
            return Span(area.Position.X, area.Position.X + area.Size.X);
        }

        private (int First, int Last) Span(double from, double to)
        {
            int last = _platforms.Length - 1;
            int first = Math.Max(0, Math.Min(last, (int)Math.Floor((from - _aft) / Slice)));
            return (first, Math.Max(first, Math.Min(last, (int)Math.Floor((to - _aft) / Slice))));
        }

        private static void Sort(List<int>[] slices, int index, (int First, int Last) span)
        {
            for (int slice = span.First; slice <= span.Last; slice++)
            {
                slices[slice].Add(index);
            }
        }

        /// <summary>Each index in the slices from one to another once, in order.</summary>
        private static List<int> Found(List<int>[] slices, int first, int last)
        {
            List<int> found = new List<int>(slices[first]);
            if (last > first)
            {
                for (int slice = first + 1; slice <= last; slice++)
                {
                    found.AddRange(slices[slice]);
                }

                found.Sort();
                int kept = 0;
                for (int index = 0; index < found.Count; index++)
                {
                    if (index == 0 || found[index] != found[kept - 1])
                    {
                        found[kept++] = found[index];
                    }
                }

                found.RemoveRange(kept, found.Count - kept);
            }

            return found;
        }
    }
}
