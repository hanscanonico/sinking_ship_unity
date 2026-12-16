using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Rust game's game/sim/tests/titanic_decks/house_tops.rs (its #162): her
    /// houses roofed, no room on A deck or above open to the sky. Her A-deck house's forward
    /// staterooms stood out past the boat deck over them at its corners, open overhead, till
    /// two patches of boat deck roofed them.
    /// </summary>
    public class TitanicHouseTopsTests
    {
        private const double ADeck = 5.5;

        /// <summary>What stands this far over a floor is its deckhead, not a step.</summary>
        private const double Over = 0.5;

        /// <summary>The thickest box that is a roof slab and not a solid.</summary>
        private const double Slab = 0.3;

        /// <summary>Metres in from a room's walls, and between the points tried.</summary>
        private const double Inset = 0.25;

        private const double Step = 0.5;

        [Test]
        public void EveryRoomInHerHousesHasADeckOrARoofOverIt()
        {
            ShipLayout layout = TestData.Layout("titanic");
            List<string> open = new List<string>();
            foreach (ShipRoom room in layout.Rooms)
            {
                Vec2? at = room.FloorHeight >= ADeck ? OpenPoint(layout, room) : null;
                if (at != null)
                {
                    open.Add(room.Name + ": " + at.Value.X.ToString("F2", CultureInfo.InvariantCulture) + ", " + at.Value.Y.ToString("F2", CultureInfo.InvariantCulture));
                }
            }

            Assert.That(open, Is.Empty, string.Join("\n", open));
        }

        [Test]
        public void ARoomOutFromUnderItsDeckIsFound()
        {
            ShipLayout layout = TestData.Layout("titanic");
            Vec2 corner = new Vec2(68.4, -8.2);
            int over = layout.Platforms.FindIndex(platform => platform.Area.HasPoint(corner) && platform.Height > ADeck);
            Assert.That(over, Is.GreaterThanOrEqualTo(0), "a deck over her house's forward port corner");
            layout.Platforms.RemoveAt(over);
            ShipRoom? room = layout.Rooms.Find(each => each.Area.HasPoint(corner) && each.FloorHeight == ADeck);
            Assert.That(room, Is.Not.Null, "her forward port stateroom");
            Assert.That(OpenPoint(layout, room!), Is.Not.Null);
        }

        private static Vec2? OpenPoint(ShipLayout layout, ShipRoom room)
        {
            Rect2 area = room.Area.Grow(-Inset);
            int across = System.Math.Max(SimMath.CeilToInt(area.Size.X / Step), 1);
            int along = System.Math.Max(SimMath.CeilToInt(area.Size.Y / Step), 1);
            for (int i = 0; i <= across; i++)
            {
                for (int j = 0; j <= along; j++)
                {
                    Vec2 point = new Vec2(area.Position.X + (area.Size.X * i / across), area.Position.Y + (area.Size.Y * j / along));
                    if (!Roofed(layout, room.FloorHeight, point))
                    {
                        return point;
                    }
                }
            }

            return null;
        }

        private static bool Roofed(ShipLayout layout, double floor, Vec2 point)
        {
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > floor + Over && platform.Area.HasPoint(point))
                {
                    return true;
                }
            }

            foreach (ShipBlocker slab in layout.Blockers)
            {
                if (slab.Shape == ShipBlocker.BlockerShape.Box
                    && slab.Top - slab.Bottom <= Slab
                    && SimMath.Min(slab.Area.Size.X, slab.Area.Size.Y) > Slab
                    && slab.Bottom > floor
                    && slab.Area.Grow(0.02).HasPoint(point))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
