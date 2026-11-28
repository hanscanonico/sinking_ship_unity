using System;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The Godot tests' fixture tests/fixtures/titanic_scale.gd. A layout at the Titanic's
    /// scale for the spatial index's bench and tests (SH18): 270 m by 28 m, nine decks 2.8 m
    /// apart, each cut into nine bays. Below the top deck every bay of a deck has a corridor
    /// down her middle between walls with a door into each room, rooms 5 m long either side,
    /// her hull's sides as walls, and a stair up out of the corridor's port half into a hole
    /// in the deck above; the top deck is open, railed along both sides and her ends, with
    /// four funnels. Built the same every time, here — never in the menu or the Fleet — and
    /// floated high and level: nothing of her is ever wet.
    /// </summary>
    public static class TitanicScale
    {
        public const double Length = 270.0;
        public const double Beam = 28.0;
        public const int Decks = 9;

        /// <summary>The deck at height 0, her main deck: those under it stand at negative heights.</summary>
        public const int Main = 5;
        public const double DeckSpacing = 2.8;
        public const int Bays = 9;
        public const double Room = 5.0;
        public const double Corridor = 1.0;
        public const double Wall = 0.2;
        public const double Door = 1.1;

        /// <summary>A stair's run along her from a bay's aft end, and its stretch across the corridor.</summary>
        public const double StairFrom = 2.0;
        public const double StairTo = 6.0;
        public const double FunnelRadius = 3.0;
        public const double FunnelHeight = 15.0;

        private static readonly double[] Funnels = { -55.0, -25.0, 5.0, 35.0 };

        /// <summary>The layout: platforms, ramps, walls, railings and a spawn in every bay of every deck.</summary>
        public static ShipLayout Layout()
        {
            ShipLayout made = new ShipLayout();
            made.Freeboard = (DeckSpacing * Main) + 2.0;
            made.DeckThickness = 0.3;
            made.Dressed = false;
            for (int deck = 0; deck < Decks; deck++)
            {
                for (int bay = 0; bay < Bays; bay++)
                {
                    Bay(made, deck, bay);
                }
            }

            double half = Beam * 0.5;
            for (int deck = 0; deck < Decks - 1; deck++)
            {
                double floorHeight = Height(deck);
                foreach (double end in new[] { -Length * 0.5, (Length * 0.5) - Wall })
                {
                    AddWall(made, new Rect2(end, -half, Wall, Beam), floorHeight);
                }
            }

            double top = Height(Decks - 1);
            foreach (double x in Funnels)
            {
                ShipBlocker funnel = new ShipBlocker();
                funnel.Shape = ShipBlocker.BlockerShape.Cylinder;
                funnel.Centre = new Vec2(x, 0.0);
                funnel.Radius = FunnelRadius;
                funnel.Bottom = top;
                funnel.Top = top + FunnelHeight;
                made.Blockers.Add(funnel);
            }

            made.MinSeats = 1;
            made.MaxSeats = made.Spawns.Count;
            return made;
        }

        /// <summary>A sinking that never comes: she floats level for as long as a match runs.</summary>
        public static SinkScenario Scenario()
        {
            SinkScenario made = new SinkScenario();
            made.Keyframes.Add(new SinkKeyframe());
            return made;
        }

        private static double Height(int deck)
        {
            return (deck - Main) * DeckSpacing;
        }

        /// <summary>
        /// A bay of a deck: its four platforms around the hole over the stair from the deck
        /// under it — on the bottom deck a fifth over the hole — and the rest as the class says.
        /// </summary>
        private static void Bay(ShipLayout made, int deck, int bay)
        {
            double x0 = (-Length * 0.5) + (bay * Length / Bays);
            double bayLength = Length / Bays;
            double half = Beam * 0.5;
            double height = Height(deck);
            int first = made.Platforms.Count;
            foreach (Rect2 area in new[]
            {
                new Rect2(x0, -half, StairFrom, Beam),
                new Rect2(x0 + StairTo, -half, bayLength - StairTo, Beam),
                new Rect2(x0 + StairFrom, -half, StairTo - StairFrom, half - Corridor),
                new Rect2(x0 + StairFrom, 0.0, StairTo - StairFrom, half),
            })
            {
                ShipPlatform platform = new ShipPlatform();
                platform.Name = "d" + deck + "_b" + bay + "_" + (made.Platforms.Count - first);
                platform.Area = area;
                platform.Height = height;
                made.Platforms.Add(platform);
            }

            if (deck == 0)
            {
                ShipPlatform underStair = new ShipPlatform();
                underStair.Name = "d0_b" + bay + "_4";
                underStair.Area = new Rect2(x0 + StairFrom, -Corridor, StairTo - StairFrom, Corridor);
                underStair.Height = height;
                made.Platforms.Add(underStair);
            }

            if (deck == Decks - 1)
            {
                foreach (int index in new[] { 0, 2, 1 })
                {
                    Rect2 area = made.Platforms[first + index].Area;
                    AddRailing(made, first + index, area.Position, new Vec2(area.End.X, area.Position.Y));
                }

                foreach (int index in new[] { 0, 3, 1 })
                {
                    Rect2 area = made.Platforms[first + index].Area;
                    AddRailing(made, first + index, new Vec2(area.Position.X, area.End.Y), area.End);
                }

                if (bay == 0)
                {
                    AddRailing(made, first, new Vec2(x0, -half), new Vec2(x0, half));
                }

                if (bay == Bays - 1)
                {
                    AddRailing(made, first + 1, new Vec2(x0 + bayLength, -half), new Vec2(x0 + bayLength, half));
                }

                made.Spawns.Add(new Vec3(x0 + (bayLength * 0.5), height, half * 0.5).Held());
                return;
            }

            ShipRamp stair = new ShipRamp();
            stair.Area = new Rect2(x0 + StairFrom, -Corridor, StairTo - StairFrom, Corridor);
            stair.Axis = ShipRamp.RampAxis.X;
            stair.StartHeight = height;
            stair.EndHeight = Height(deck + 1);
            made.Ramps.Add(stair);
            int rooms = (int)Math.Round(bayLength / Room, MidpointRounding.AwayFromZero);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double wallZ = side > 0.0 ? Corridor : -Corridor - Wall;
                double from = x0;
                for (int room = 0; room < rooms; room++)
                {
                    double door = x0 + ((room + 0.5) * Room);
                    AddWall(made, new Rect2(from, wallZ, door - (Door * 0.5) - from, Wall), height);
                    from = door + (Door * 0.5);
                }

                AddWall(made, new Rect2(from, wallZ, x0 + bayLength - from, Wall), height);
                double roomZ = side > 0.0 ? Corridor + Wall : -half + Wall;
                double roomWidth = half - Corridor - (Wall * 2.0);
                for (int room = 0; room < rooms; room++)
                {
                    double x = x0 + (room * Room);
                    AddWall(made, new Rect2(x - (Wall * 0.5), roomZ, Wall, roomWidth), height);
                }

                double hullZ = side > 0.0 ? half - Wall : -half;
                AddWall(made, new Rect2(x0, hullZ, bayLength, Wall), height);
            }

            made.Spawns.Add(new Vec3(x0 + (bayLength * 0.5), height, Corridor * 0.5).Held());
        }

        /// <summary>A wall over an area from the deck at a height to the deck above.</summary>
        private static void AddWall(ShipLayout made, Rect2 area, double floorHeight)
        {
            ShipBlocker wall = new ShipBlocker();
            wall.Shape = ShipBlocker.BlockerShape.Box;
            wall.Area = area;
            wall.Bottom = floorHeight;
            wall.Top = floorHeight + DeckSpacing;
            made.Blockers.Add(wall);
        }

        private static void AddRailing(ShipLayout made, int platform, Vec2 from, Vec2 to)
        {
            ShipRailing railing = new ShipRailing();
            railing.Platform = platform;
            railing.From = from.Held();
            railing.To = to.Held();
            made.Railings.Add(railing);
        }
    }
}
