using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using SinkingShip.Core.Ai;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/ship_walks.gd: bodies walked off a ship's floors' and
    /// flights' sides (#573, #574, #587), shared by the suites that hold where a walk may end:
    /// every walk a body sets out on along her — off each side of each of her floors a metre
    /// apart, off each side of each of her flights at its quarters, half a metre in from the
    /// edge, straight out of it — from where the walk graph reaches from her first spawn, held
    /// at her floating draught, every compartment dry.
    /// </summary>
    public sealed class ShipWalks
    {
        /// <summary>How far in from an edge a walk sets out, in metres.</summary>
        public const double InFrom = 0.5;

        /// <summary>How long a body walks, then how long it is given to land, in seconds.</summary>
        public const double WalkFor = 1.5;
        public const double Settle = 3.0;

        /// <summary>The ticks a body stands still for before its walk is over.</summary>
        public const int Stood = 3;

        /// <summary>
        /// Bodies walk side by side, each set out this far from every other one (metres): further
        /// than two walks and their falls carry them, so no two meet.
        /// </summary>
        public const double Apart = 16.0;

        /// <summary>What a walk off a flight's side set out within a body's breadth of its end is told by.</summary>
        public const string ByAnEnd = " by its end";

        private readonly BrawlRules _rules = TestData.Rules();

        private sealed class Walk
        {
            public Vec3 Start;
            public Vec2 Move;
            public string What = "";
        }

        /// <summary>The lines of what was found starting with a word that tell of an ending.</summary>
        public static List<string> Ending(List<string> found, string what, string endingWith)
        {
            List<string> lines = new List<string>();
            foreach (string line in found)
            {
                if (line.StartsWith(what, StringComparison.Ordinal) && line.Contains(endingWith))
                {
                    lines.Add(line);
                }
            }

            return lines;
        }

        /// <summary>
        /// The walks found off a flight's side, set out beyond a body's breadth of its
        /// ends, that fall further than a step.
        /// </summary>
        public static List<string> OffSidesPastAStep(List<string> found)
        {
            List<string> falls = new List<string>();
            foreach (string line in Ending(found, "ramp ", " falls "))
            {
                if (!line.Contains(ByAnEnd))
                {
                    falls.Add(line);
                }
            }

            return falls;
        }

        /// <summary>The walks found off a flight's side, its ends too, that fall more than a metre.</summary>
        public static List<string> OffSidesPastAMetre(List<string> found)
        {
            List<string> falls = new List<string>();
            foreach (string line in Ending(found, "ramp ", " falls "))
            {
                string after = line.Substring(line.IndexOf(" falls ", StringComparison.Ordinal) + " falls ".Length);
                string number = after.Substring(0, after.IndexOf(' '));
                if (double.Parse(number, CultureInfo.InvariantCulture) > 1.0)
                {
                    falls.Add(line);
                }
            }

            return falls;
        }

        /// <summary>
        /// Every walk on a layout that ends in the sea or falls further than a step on its
        /// way, with where it set out and ended: off her floors' sides too where floors says so.
        /// </summary>
        public List<string> GoneWrong(ShipLayout layout, bool floors = true)
        {
            Surfaces surfaces = TestData.Surfaces(layout);
            ShipPose pose = HeldPose.Flooded(layout, -layout.Freeboard, new Dictionary<string, double[]>());
            WalkGraph graph = new WalkGraph(layout, surfaces, _rules);
            Vec3 spawn = layout.Spawns[0];
            double[] costs = graph.Search(spawn, surfaces.Under(spawn, _rules.StepHeight), pose).Costs();
            List<Walk> walks = new List<Walk>();
            int count = floors ? layout.Platforms.Count : 0;
            for (int index = 0; index < count; index++)
            {
                ShipPlatform platform = layout.Platforms[index];
                Rect2 area = platform.Area;
                double x = Math.Ceiling(area.Position.X);
                List<double> along = new List<double>();
                while (x <= area.End.X)
                {
                    along.Add(x);
                    x += 1.0;
                }

                if (along.Count == 0)
                {
                    along.Add(area.GetCenter().X);
                }

                foreach (double at in along)
                {
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        double edge = side < 0.0 ? area.Position.Y : area.End.Y;
                        Vec3 start = new Vec3(at, platform.Height, edge - (side * InFrom)).Held();
                        if (area.HasPoint(new Vec2(start.X, start.Z)))
                        {
                            string what = platform.Name + " (platform " + index + ")";
                            Add(walks, graph, costs, start, new Vec2(0.0, side), what);
                        }
                    }
                }
            }

            for (int index = 0; index < layout.Ramps.Count; index++)
            {
                ShipRamp ramp = layout.Ramps[index];
                Rect2 area = ramp.Area;
                foreach (double share in new[] { 0.25, 0.5, 0.75 })
                {
                    foreach (double side in new[] { -1.0, 1.0 })
                    {
                        Vec2 point = area.GetCenter();
                        Vec2 move = new Vec2(side, 0.0);
                        if (ramp.Axis == ShipRamp.RampAxis.X)
                        {
                            point = new Vec2(area.Position.X + (area.Size.X * share), point.Y).Held();
                            move = new Vec2(0.0, side);
                        }
                        else
                        {
                            point = new Vec2(point.X, area.Position.Y + (area.Size.Y * share)).Held();
                        }

                        Vec3 start = new Vec3(point.X, ramp.HeightAt(point.X, point.Y), point.Y).Held();
                        double length = ramp.Axis == ShipRamp.RampAxis.X ? area.Size.X : area.Size.Y;
                        string what = "ramp " + index;
                        if (Math.Min(share, 1.0 - share) * length <= _rules.BodyRadius * 2.0)
                        {
                            what += ByAnEnd;
                        }

                        Add(walks, graph, costs, start, move, what);
                    }
                }
            }

            int seats = Math.Min(layout.MaxSeats, layout.Spawns.Count);
            MatchSim sim = Sims.Sim(seats, null, layout);
            HeldPose.Hold(sim, pose);
            return Walked(sim, walks);
        }

        /// <summary>
        /// The walks given one more: from a start, along a move, if a body stands
        /// there clear of every blocker on floor the graph reaches.
        /// </summary>
        private void Add(List<Walk> walks, WalkGraph graph, double[] costs, Vec3 start, Vec2 move, string what)
        {
            Surfaces surfaces = graph.Surfaces();
            int surface = surfaces.Under(start, _rules.StepHeight);
            if (surface == Surfaces.None)
            {
                return;
            }

            start = start.WithY(surfaces.HeightAt(surface, start)).Held();
            double radius = _rules.BodyRadius;
            if (surfaces.ObstacleContacts(start, radius, _rules.BodyHeight, _rules.StepHeight).Count != 0)
            {
                return;
            }

            int zone = graph.ZoneAt(start, surface);
            if (zone != WalkGraph.None && costs[zone] < double.PositiveInfinity)
            {
                walks.Add(new Walk { Start = start, Move = move, What = what });
            }
        }

        /// <summary>
        /// The walks that end in the sea or fall further than a step, walked by a sim's seats
        /// side by side, in an order of its own that sets bodies out apart.
        /// </summary>
        private List<string> Walked(MatchSim sim, List<Walk> walks)
        {
            SimRng rng = new SimRng(573);
            List<Walk> pending = new List<Walk>(walks);
            for (int k = pending.Count - 1; k > 0; k--)
            {
                int other = rng.RandiRange(0, k);
                Walk swap = pending[k];
                pending[k] = pending[other];
                pending[other] = swap;
            }

            int seats = sim.Config.Seats;
            List<string> found = new List<string>();
            while (pending.Count != 0)
            {
                List<Walk> batch = new List<Walk>();
                List<Walk> rest = new List<Walk>();
                int k = 0;
                while (k < pending.Count && batch.Count < seats)
                {
                    Walk walk = pending[k];
                    Vec3 at = walk.Start;
                    bool clear = true;
                    foreach (Walk other in batch)
                    {
                        Vec3 from = other.Start;
                        clear = clear && new Vec2(at.X - from.X, at.Z - from.Z).Length() >= Apart;
                    }

                    if (clear)
                    {
                        batch.Add(walk);
                    }
                    else
                    {
                        rest.Add(walk);
                    }

                    k += 1;
                }

                rest.AddRange(pending.GetRange(k, pending.Count - k));
                pending = rest;
                found.AddRange(WalkBatch(sim, batch));
            }

            found.Sort(string.CompareOrdinal);
            return found;
        }

        /// <summary>
        /// The walks of a batch that end in the sea or fall further than a step on the way:
        /// each a fresh body of one seat's, in turn. A fall is from where the body last stood to
        /// where it lands.
        /// </summary>
        private List<string> WalkBatch(MatchSim sim, List<Walk> batch)
        {
            Dictionary<int, InputFrame> moving = new Dictionary<int, InputFrame>();
            Dictionary<int, InputFrame> still = new Dictionary<int, InputFrame>();
            for (int seat = 0; seat < sim.Config.Seats; seat++)
            {
                still[seat] = Sims.Frame(seat);
            }

            int size = batch.Count;
            Vec3[] last = new Vec3[size];
            int[] stood = new int[size];
            bool[] going = new bool[size];
            double[] ground = new double[size];
            double[] airFrom = new double[size];
            double[] worst = new double[size];
            for (int seat = 0; seat < size; seat++)
            {
                Fresh(sim, seat);
                Sims.Place(sim, seat, batch[seat].Start);
                moving[seat] = Sims.Frame(seat, batch[seat].Move);
                last[seat] = batch[seat].Start;
                going[seat] = true;
                ground[seat] = batch[seat].Start.Y;
                airFrom[seat] = double.NaN;
            }

            List<string> found = new List<string>();
            int walking = Ticks.FromSeconds(WalkFor);
            int left = size;
            int tick = 0;
            while (left > 0 && tick < walking + Ticks.FromSeconds(Settle))
            {
                Dictionary<int, InputFrame> frames = new Dictionary<int, InputFrame>(still);
                for (int seat = 0; seat < size; seat++)
                {
                    if (going[seat] && tick < walking)
                    {
                        frames[seat] = moving[seat];
                    }
                }

                Sims.Step(sim, frames);
                for (int seat = 0; seat < size; seat++)
                {
                    PlayerState player = sim.State.Seats[seat];
                    if (!going[seat])
                    {
                        continue;
                    }

                    Vec3 start = batch[seat].Start;
                    if (player.Body == PlayerState.PlayerBody.Swimming)
                    {
                        found.Add(
                            batch[seat].What + ": from " + start + " walking " + batch[seat].Move
                            + " ends swimming at " + player.Pos);
                        going[seat] = false;
                        left -= 1;
                    }
                    else if (player.Body == PlayerState.PlayerBody.Airborne)
                    {
                        if (double.IsNaN(airFrom[seat]))
                        {
                            airFrom[seat] = ground[seat];
                        }
                    }
                    else
                    {
                        if (!double.IsNaN(airFrom[seat]))
                        {
                            worst[seat] = Math.Max(worst[seat], airFrom[seat] - player.Pos.Y);
                            airFrom[seat] = double.NaN;
                        }

                        ground[seat] = player.Pos.Y;
                    }

                    if (going[seat] && player.Body == PlayerState.PlayerBody.Grounded)
                    {
                        stood[seat] = player.Pos.DistanceTo(last[seat]) < 0.001 ? stood[seat] + 1 : 0;
                        if (stood[seat] >= Stood || tick >= walking)
                        {
                            going[seat] = false;
                            left -= 1;
                            if (worst[seat] > _rules.StepHeight)
                            {
                                found.Add(
                                    batch[seat].What + ": from " + start + " walking " + batch[seat].Move + " falls "
                                    + worst[seat].ToString("0.00", CultureInfo.InvariantCulture) + " m, ends at "
                                    + player.Pos + " on surface " + player.Surface);
                            }
                        }
                    }

                    last[seat] = player.Pos;
                }

                tick += 1;
            }

            return found;
        }

        /// <summary>A seat's body as a match starts it: no stagger, cold or spent stamina of a walk before.</summary>
        private void Fresh(MatchSim sim, int seat)
        {
            PlayerState player = sim.State.Seats[seat];
            PlayerState fresh = new PlayerState(seat);
            BindingFlags every = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in typeof(PlayerState).GetFields(every))
            {
                field.SetValue(player, field.GetValue(fresh));
            }

            player.Stamina = _rules.StaminaMax;
            player.Cold = _rules.ColdMeter;
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_fleet_flight_sides.gd: no body walks off a
    /// flight's open side and falls further than a step, on every ship of the fleet (#587), as
    /// on the Titanic (#574): every walk off each side of each of her flights at its quarters
    /// (ShipWalks), from where the walk graph reaches from her first spawn. The Titanic and her
    /// sisters are walked by TitanicShellLineTests, floors and all. A ship whose flights' sides
    /// are railed has none; the rest are held to what they had before theirs were (Falls), so
    /// none gets more while they wait.
    /// </summary>
    [NUnit.Framework.Category("Stairs")]
    public class FleetFlightSidesTests
    {
        /// <summary>
        /// Per ship with a flight: the most walks off a flight's side, set out beyond
        /// a body's breadth of its ends, that fall further than a step; and the most walks off one,
        /// its ends too, that fall more than a metre.
        /// </summary>
        private static readonly (string Ship, int PastAStep, int PastAMetre)[] Falls =
        {
            ("small_titanic", 0, 0),
            ("barque", 0, 0),
            ("ferry", 0, 0),
            ("freighter", 0, 0),
            ("steamer", 0, 0),
            ("trawler", 0, 0),
            ("tug", 0, 0),
        };

        /// <summary>Per ship of Falls: what went wrong on its flights' walks.</summary>
        private readonly Dictionary<string, List<string>> _walkedOn = new Dictionary<string, List<string>>();

        [NUnit.Framework.OneTimeSetUp]
        public void BeforeAll()
        {
            ShipWalks walks = new ShipWalks();
            foreach ((string ship, int _, int _) in Falls)
            {
                _walkedOn[ship] = walks.GoneWrong(TestData.Layout(ship), false);
            }
        }

        [NUnit.Framework.Test]
        public void NoShipHasMoreWalksOffHerFlightsSidesPastAStep()
        {
            foreach ((string ship, int pastAStep, int _) in Falls)
            {
                List<string> falls = ShipWalks.OffSidesPastAStep(_walkedOn[ship]);
                NUnit.Framework.TestContext.Out.WriteLine(ship + ": " + falls.Count + " past a step");
                NUnit.Framework.Assert.That(
                    falls.Count, NUnit.Framework.Is.LessThanOrEqualTo(pastAStep), ship + "\n" + string.Join("\n", falls));
            }
        }

        [NUnit.Framework.Test]
        public void NoShipHasMoreWalksOffHerFlightsSidesPastAMetre()
        {
            foreach ((string ship, int _, int pastAMetre) in Falls)
            {
                List<string> falls = ShipWalks.OffSidesPastAMetre(_walkedOn[ship]);
                NUnit.Framework.TestContext.Out.WriteLine(ship + ": " + falls.Count + " past a metre");
                NUnit.Framework.Assert.That(
                    falls.Count, NUnit.Framework.Is.LessThanOrEqualTo(pastAMetre), ship + "\n" + string.Join("\n", falls));
            }
        }

        [NUnit.Framework.Test]
        public void EveryShipOfTheFleetIsWalked()
        {
            string ships = System.IO.Path.Combine(TestData.Root, "ships");
            foreach (string file in System.IO.Directory.GetFiles(ships, "*.json"))
            {
                string ship = System.IO.Path.GetFileNameWithoutExtension(file);
                if (ship == "titanic")
                {
                    continue;
                }

                bool held = false;
                foreach ((string name, int _, int _) in Falls)
                {
                    held = held || name == ship;
                }

                NUnit.Framework.Assert.That(held || TestData.Layout(ship).Ramps.Count == 0, NUnit.Framework.Is.True, ship);
            }
        }
    }

    /// <summary>
    /// Ported from the Godot tests/unit/ai/test_titanic_shell_line.gd: no body walks out through
    /// the line of the Titanic's shell (#573), and none walks off a flight's side further down
    /// than a step (#574). Every walk a body sets out on along her — off each side of each of
    /// her floors a metre apart, off each side of each of her flights at its quarters, half a
    /// metre in from the edge, straight out of it — from where the walk graph reaches from her
    /// first spawn ends out of the sea, and none off a flight falls further than a step: on her
    /// and on her sisters. Within a body's breadth of a flight's end, where it meets a floor or
    /// another flight, the way off it there stays a body wide: a walk off its side there may
    /// come down further than a step, never further than a metre.
    /// </summary>
    [NUnit.Framework.Category("Walks")]
    public class TitanicShellLineTests
    {
        private static readonly string[] Ships = { "titanic", "titanic_britannic", "titanic_olympic_1913" };

        /// <summary>Per ship of Ships: what went wrong on its walks (ShipWalks.GoneWrong).</summary>
        private readonly Dictionary<string, List<string>> _walkedOn = new Dictionary<string, List<string>>();
        private readonly ShipWalks _walks = new ShipWalks();

        [NUnit.Framework.OneTimeSetUp]
        public void BeforeAll()
        {
            foreach (string ship in Ships)
            {
                ShipLayout layout = ship == "titanic" ? TestData.Layout(ship) : TestData.FixtureLayout(ship);
                _walkedOn[ship] = _walks.GoneWrong(layout);
            }
        }

        [NUnit.Framework.Test]
        public void NoWalkOnHerLeavesHerShell()
        {
            foreach (string ship in Ships)
            {
                NUnit.Framework.Assert.That(
                    ShipWalks.Ending(_walkedOn[ship], "", " ends swimming "), NUnit.Framework.Is.Empty, ship);
            }
        }

        [NUnit.Framework.Test]
        public void NoWalkOffHerFlightsSidesFallsPastAStep()
        {
            foreach (string ship in Ships)
            {
                NUnit.Framework.Assert.That(ShipWalks.OffSidesPastAStep(_walkedOn[ship]), NUnit.Framework.Is.Empty, ship);
            }
        }

        [NUnit.Framework.Test]
        public void NoWalkOffHerFlightsSidesFallsPastAMetre()
        {
            foreach (string ship in Ships)
            {
                NUnit.Framework.Assert.That(ShipWalks.OffSidesPastAMetre(_walkedOn[ship]), NUnit.Framework.Is.Empty, ship);
            }
        }

        [NUnit.Framework.Test]
        public void AWalkIntoTheSeaIsFound()
        {
            // The steamer with her railings taken away (test data): a body walks off her decks' edges.
            ShipLayout layout = TestData.Layout("steamer");
            layout.Railings = new List<ShipRailing>();
            layout.Props = new List<ShipProp>();
            List<string> found = ShipWalks.Ending(_walks.GoneWrong(layout), "", " ends swimming ");
            NUnit.Framework.Assert.That(found.Count, NUnit.Framework.Is.GreaterThan(0), "walks off her open edges");
        }

        [NUnit.Framework.Test]
        public void AFallOffAFlightsSideIsFound()
        {
            // The steamer's hull round a bare deck railed along her sides and a flight up onto a
            // deck 3 m over it, nothing along its sides (test data): a body walks off them onto the
            // deck under them, wide enough that none carries on over its railings.
            ShipLayout layout = TestData.Layout("steamer");
            List<ShipRailing> railings = new List<ShipRailing>();
            foreach (double z in new[] { -3.6, 3.6 })
            {
                ShipRailing railing = new ShipRailing();
                railing.From = new Vec2(-12.0, z);
                railing.To = new Vec2(8.0, z);
                railings.Add(railing);
            }

            ShipPlatform deck = new ShipPlatform();
            deck.Name = "main deck";
            deck.Area = new Rect2(-12.0, -3.6, 20.0, 7.2);
            ShipPlatform upper = new ShipPlatform();
            upper.Name = "upper deck";
            upper.Area = new Rect2(4.0, -1.5, 4.0, 3.0);
            upper.Height = 3.0;
            ShipRamp flight = new ShipRamp();
            flight.Area = new Rect2(-2.0, -0.6, 6.0, 1.2);
            flight.EndHeight = 3.0;
            layout.Platforms = new List<ShipPlatform> { deck, upper };
            layout.Ramps = new List<ShipRamp> { flight };
            layout.Blockers = new List<ShipBlocker>();
            layout.Railings = railings;
            layout.Ladders = new List<ShipLadder>();
            layout.Props = new List<ShipProp>();
            layout.Rooms = new List<ShipRoom>();
            layout.BonusSpots = new List<ShipBonusSpot>();
            layout.Spawns = new List<Vec3> { new Vec3(-10.0, 0.0, 0.0) };
            List<string> found = ShipWalks.Ending(_walks.GoneWrong(layout), "ramp ", " falls ");
            NUnit.Framework.Assert.That(
                found.Count, NUnit.Framework.Is.EqualTo(6), "off both its sides at each of its quarters");
        }
    }
}
