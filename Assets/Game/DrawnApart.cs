using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// The parts of her that move as she sinks, and so are drawn apart from her one body
    /// mesh (StructureView): every deck the schedule collapses, and every blocker a funnel of
    /// hers stands on (FallenFunnels.StandsOn), the funnels that never fall among them. A
    /// function of her layout and her schedule, the same at every tick.
    /// </summary>
    public sealed class DrawnApart
    {
        public readonly HashSet<ShipPlatform> Platforms = new HashSet<ShipPlatform>();

        public readonly HashSet<ShipBlocker> Blockers = new HashSet<ShipBlocker>();

        /// <summary>Per funnel blocker drawn apart, the funnel standing on it.</summary>
        public readonly Dictionary<ShipBlocker, ShipFitting> Funnels = new Dictionary<ShipBlocker, ShipFitting>();

        /// <summary>Per deck drawn apart, its collapse as the schedule has it.</summary>
        public readonly Dictionary<ShipPlatform, SinkSchedule.Scheduled> Collapses =
            new Dictionary<ShipPlatform, SinkSchedule.Scheduled>();

        public static DrawnApart Of(ShipLayout layout, SinkSchedule? schedule)
        {
            DrawnApart apart = new DrawnApart();
            if (layout.Structure == null)
            {
                return apart;
            }

            foreach (ShipFitting fitting in layout.Structure.Fittings)
            {
                if (fitting.Kind != ShipFitting.FittingKind.Funnel)
                {
                    continue;
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                        && !apart.Blockers.Contains(blocker)
                        && FallenFunnels.StandsOn(fitting, blocker))
                    {
                        apart.Blockers.Add(blocker);
                        apart.Funnels[blocker] = fitting;
                        break;
                    }
                }
            }

            if (schedule == null)
            {
                return apart;
            }

            foreach (SinkSchedule.Scheduled scheduled in schedule.ScheduledEvents())
            {
                if (scheduled.Event.Kind != SinkEvent.EventKind.Collapse)
                {
                    continue;
                }

                ShipPlatform? platform = layout.Platforms.Find(each => each.Name == scheduled.Event.Platform);
                if (platform != null && !apart.Collapses.ContainsKey(platform))
                {
                    apart.Platforms.Add(platform);
                    apart.Collapses[platform] = scheduled;
                }
            }

            return apart;
        }
    }
}
