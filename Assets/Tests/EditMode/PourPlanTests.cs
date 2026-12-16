using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Water pouring through her openings (PourPlan, InnerPours; the Godot game's
    /// test_inner_water_per_tick, test_inner_water_well_top and test_pour_room): which openings
    /// pour between two poses and at a moment between them, how hard, where the sheet hangs and
    /// the room it is kept in, and the air a cell blows out as its water reaches an opening's top.
    /// </summary>
    public class PourPlanTests
    {
        /// <summary>How high over the sea the poses lift her (every opening clear of it), and how deep the sunk ones have her.</summary>
        private const double Lift = 50.0;
        private const double Deep = 200.0;

        /// <summary>How far the levelled poses heel her, in degrees.</summary>
        private const double Heel = 12.0;

        private static MatchConfig Config(string ship, string seed)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return new MatchChoices { Ship = ship }.WithSeed(seed).Config(rules)!;
        }

        private ShipStructure _structure = null!;
        private SinkSchedule _schedule = null!;

        /// <summary>A doorway between two of her cells drawn pouring, its index among the plan's openings, and its two sides.</summary>
        private ShipOpening _door = null!;
        private int _index = -1;
        private int _high = -1;
        private int _low = -1;

        [OneTimeSetUp]
        public void Steamer()
        {
            MatchConfig config = Config("steamer", "1701");
            _structure = config.Ship.Structure!;
            _schedule = config.Schedule();
            List<ShipOpening> passages = _schedule.Passages();
            for (int index = 0; index < passages.Count; index++)
            {
                ShipOpening opening = passages[index];
                if (!PourPlan.Drawn(opening) || opening.Facing() == 1 || opening.Joins.Count != 2)
                {
                    continue;
                }

                int first = _structure.CellNamed(opening.Joins[0]);
                int second = _structure.CellNamed(opening.Joins[1]);
                if (first == -1 || second == -1)
                {
                    continue;
                }

                _door = opening;
                _index = index;
                _high = first;
                _low = second;
                break;
            }

            Assert.That(_door, Is.Not.Null, "a doorway between two of her cells, drawn pouring");
        }

        private PourPlan Plan()
        {
            return new PourPlan(_structure, _schedule.Passages(), _schedule.Failing());
        }

        /// <summary>Her upright, Lift over the sea, every cell dry at its floor — but the door's high side, its water at the door's top when wet.</summary>
        private ShipPose Upright(bool wet = false)
        {
            ShipPose pose = new ShipPose(-Lift, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, Lift, 0.0)));
            pose.Levels = new double[_structure.Cells.Count];
            for (int cell = 0; cell < _structure.Cells.Count; cell++)
            {
                pose.Levels[cell] = _structure.Cells[cell].Low.Y + Lift;
            }

            if (wet)
            {
                pose.Levels[_high] = _door.Centre.Y + (_door.Size.Y * 0.5) + Lift;
            }

            return pose;
        }

        /// <summary>Her heeled Heel, Lift over the sea, every cell dry at its lowest corner but the door's two sides, both at the world height of its middle — the high side's raised over it.</summary>
        private ShipPose Levelled(double raised)
        {
            Transform3D turned = new Transform3D(new Basis(Vec3.Right, SimMath.DegToRad(Heel)), new Vec3(0.0, Lift, 0.0));
            ShipPose pose = new ShipPose(-Lift, 0.0, Heel, turned);
            pose.Levels = new double[_structure.Cells.Count];
            for (int cell = 0; cell < _structure.Cells.Count; cell++)
            {
                pose.Levels[cell] = pose.WorldHeight(_structure.Cells[cell].Low) - 10.0;
            }

            double level = pose.WorldHeight(_door.Centre);
            pose.Levels[_low] = level;
            pose.Levels[_high] = level + raised;
            return pose;
        }

        /// <summary>Her upright, Deep under the sea, every cell dry at its floor — or, flooded, every cell's water level with the sea's.</summary>
        private ShipPose Sunk(bool flooded)
        {
            ShipPose pose = new ShipPose(Deep, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, -Deep, 0.0)));
            pose.Levels = new double[_structure.Cells.Count];
            for (int cell = 0; cell < _structure.Cells.Count; cell++)
            {
                pose.Levels[cell] = flooded ? 0.0 : _structure.Cells[cell].Low.Y - Deep;
            }

            return pose;
        }

        /// <summary>The openings pouring at a share of the way between two poses, each with its sheet; and the air blown out, into bursts.</summary>
        private static Dictionary<int, PourPlan.Sheet> Pouring(PourPlan plan, ShipPose then, ShipPose now, double alpha, List<PourPlan.Burst>? bursts = null)
        {
            bursts ??= new List<PourPlan.Burst>();
            double[] levels = new double[now.Levels.Length];
            for (int cell = 0; cell < levels.Length; cell++)
            {
                levels[cell] = then.Levels[cell] + ((now.Levels[cell] - then.Levels[cell]) * alpha);
            }

            // Both poses' turn is the same here: the ship as drawn is either's.
            Vec3 up = now.Transform.Basis.Row1;
            double rise = then.Transform.Origin.Y + ((now.Transform.Origin.Y - then.Transform.Origin.Y) * alpha);
            plan.Find(then, now, levels, up, rise, bursts);
            Dictionary<int, PourPlan.Sheet> found = new Dictionary<int, PourPlan.Sheet>();
            foreach (int index in plan.Wet)
            {
                if (plan.Plan(index, levels, now, up, rise, bursts, out PourPlan.Sheet sheet))
                {
                    found[index] = sheet;
                }
            }

            return found;
        }

        [Test]
        public void DryAtBothPosesNothingPours()
        {
            Assert.That(Pouring(Plan(), Upright(), Upright(), 0.5), Is.Empty);
        }

        [Test]
        public void WetAtBothPosesItsDoorPoursIntoTheDrierSide()
        {
            ShipPose wet = Upright(true);
            Dictionary<int, PourPlan.Sheet> pours = Pouring(Plan(), wet, wet, 0.0);
            Assert.That(pours.ContainsKey(_index), Is.True, "the door pours");
            PourPlan.Sheet sheet = pours[_index];
            FloodCell low = _structure.Cells[_low];
            int axis = _door.Facing();
            double into = ((low.Low[axis] + low.High[axis]) * 0.5) - _door.Centre[axis];
            Assert.That(sheet.Normal[axis] * into, Is.GreaterThan(0.0), "out of the door into the lower side");
            Assert.That(System.Math.Abs((sheet.Middle - _door.Centre)[axis]), Is.EqualTo(PourPlan.OffWall).Within(1e-9), "hung clear of the wall");
            Assert.That(sheet.Width, Is.EqualTo(PourPlan.WidthOf(_door)).Within(1e-9), "as wide as the doorway");

            // From the high side's water — the door's top — to the low side's floor under it.
            double top = _door.Centre.Y + (_door.Size.Y * 0.5);
            Assert.That(sheet.Middle.Y + (sheet.Tall * 0.5), Is.EqualTo(top).Within(1e-6), "from the door's top");
            Assert.That(sheet.Middle.Y - (sheet.Tall * 0.5), Is.EqualTo(low.Low.Y).Within(1e-6), "to the floor under it");
            Assert.That(sheet.Strength, Is.EqualTo(1.0), "a door's height of water falling: a solid sheet");
            Assert.That(sheet.Thrown, Is.InRange(0.0, PourPlan.MostThrow));
            Assert.That(sheet.Crossing, Is.EqualTo(PourPlan.Crossing.None), "a doorway's pour is one sheet");
            Assert.That(sheet.Room, Is.EqualTo(PourPlan.RoomOf(_structure, _low, new Aabb(_door.Centre - (_door.Size * 0.5), _door.Size))), "kept in the cell it falls into");
            Assert.That(sheet.Lands.Y, Is.EqualTo(low.Low.Y + PourPlan.FrothLift).Within(1e-6), "its froth on the floor it lands on");
        }

        [Test]
        public void WetOnlyAtTheLaterPoseItPoursOnceItsWaterHasRisen()
        {
            PourPlan plan = Plan();
            ShipPose dry = Upright();
            ShipPose wet = Upright(true);
            Assert.That(Pouring(plan, dry, wet, 0.0).ContainsKey(_index), Is.False, "dry at the tick drawn from");
            Assert.That(Pouring(plan, dry, wet, 1.0).ContainsKey(_index), Is.True, "the same two poses: poured by the next tick");
        }

        [Test]
        public void APourStopsOnceItsDoorIsDryTheWholeTick()
        {
            PourPlan plan = Plan();
            ShipPose wet = Upright(true);
            Assert.That(Pouring(plan, wet, wet, 0.0), Is.Not.Empty);
            ShipPose dry = Upright();
            Assert.That(Pouring(plan, dry, dry, 0.0), Is.Empty);
        }

        [Test]
        public void WaterOverEveryTopSinceLastDrawnBurstsThoughNothingPours()
        {
            PourPlan plan = Plan();
            List<PourPlan.Burst> bursts = new List<PourPlan.Burst>();
            Pouring(plan, Sunk(false), Sunk(false), 0.0, bursts);
            Assert.That(bursts, Is.Empty, "dry: no air out");

            // Ticks on, every cell full to the sea's level, far over every top: nothing pours —
            // the water stands level through her — but her air has gone.
            ShipPose full = Sunk(true);
            Assert.That(Pouring(plan, full, full, 0.0, bursts), Is.Empty, "nothing pours");
            Assert.That(bursts, Is.Not.Empty, "her air out");
            foreach (PourPlan.Burst burst in bursts)
            {
                Assert.That(burst.Cell, Is.Not.EqualTo(PourPlan.Sea), "on a cell's water, never the sea's");
            }

            int blown = bursts.Count;
            Pouring(plan, full, full, 0.0, bursts);
            Assert.That(bursts.Count, Is.EqualTo(blown), "the same poses again: blown once");
        }

        [Test]
        public void StrengthReadsTheFlowBeforeTheFall()
        {
            Assert.That(PourPlan.Strength(0.5, -1.0, 1.0), Is.EqualTo(0.5), "no flow: half a metre falling");
            Assert.That(PourPlan.Strength(0.5, PourPlan.FlowFull, 1.0), Is.EqualTo(1.0), "a full flow");
            Assert.That(PourPlan.Strength(2.0, 0.0, 1.0), Is.EqualTo(PourPlan.Thinnest), "nothing passing");
            Assert.That(PourPlan.Strength(2.0, PourPlan.FlowFull * 0.6, 2.0), Is.EqualTo(0.3).Within(1e-9), "per metre");
        }

        [Test]
        public void APourIsAsStrongAsTheWaterPassingIt()
        {
            List<string> names = new List<string>();
            foreach (ShipOpening opening in _schedule.Passages())
            {
                names.Add(opening.Name);
            }

            foreach (double share in new[] { 0.0, 0.5, 2.0 })
            {
                ShipPose flowing = Upright(true);
                flowing.Passages = names;
                flowing.Flows = new double[names.Count];
                for (int at = 0; at < names.Count; at++)
                {
                    flowing.Flows[at] = share * PourPlan.FlowFull * PourPlan.WidthOf(_schedule.Passages()[at]);
                }

                Dictionary<int, PourPlan.Sheet> pours = Pouring(Plan(), flowing, flowing, 0.0);
                Assert.That(pours[_index].Strength, Is.EqualTo(System.Math.Min(System.Math.Max(share, PourPlan.Thinnest), 1.0)).Within(1e-9), share + " of a full flow");
            }
        }

        [Test]
        public void AHeeledDoorwayPoursOnlyOnceOneSideStandsPoursOverTheOther()
        {
            Assert.That(Pouring(Plan(), Levelled(0.0), Levelled(0.0), 0.0).ContainsKey(_index), Is.False, "level across it: no pour");
            ShipPose under = Levelled(PourPlan.Pours - 0.001);
            Assert.That(Pouring(Plan(), under, under, 0.0).ContainsKey(_index), Is.False, "just under Pours higher: no pour");
            ShipPose over = Levelled(PourPlan.Pours + 0.01);
            Dictionary<int, PourPlan.Sheet> pours = Pouring(Plan(), over, over, 0.0);
            Assert.That(pours.ContainsKey(_index), Is.True, "past Pours higher: it pours");

            // Hung level with the world however she heels: its up is the world's, its across and out level.
            PourPlan.Sheet sheet = pours[_index];
            Vec3 worldUp = over.Transform.Basis.Row1;
            Assert.That(sheet.Up.DistanceTo(worldUp), Is.LessThan(1e-9), "falling along the world's down");
            Assert.That(System.Math.Abs(sheet.Across.Dot(worldUp)), Is.LessThan(1e-9), "across it level");
            Assert.That(System.Math.Abs(sheet.Normal.Dot(worldUp)), Is.LessThan(1e-9), "out of it level");
            Assert.That(System.Math.Abs(sheet.Normal.Dot(sheet.Across)), Is.LessThan(1e-9), "square to each other");
        }

        [Test]
        public void AWatertightDoorPoursThroughWhatItsLeafHasNotCovered()
        {
            ShipPose wet = Upright(true);
            double whole = Pouring(Plan(), wet, wet, 0.0)[_index].Width;
            ShipPose shutting = Upright(true);
            shutting.DoorsShut[_door.Name] = 0.75;
            Dictionary<int, PourPlan.Sheet> pours = Pouring(Plan(), shutting, shutting, 0.0);
            Assert.That(pours[_index].Width, Is.EqualTo(whole * 0.25).Within(1e-9), "a quarter open, a quarter as wide");
            shutting.DoorsShut[_door.Name] = 1.0;
            Assert.That(Pouring(Plan(), shutting, shutting, 0.0).ContainsKey(_index), Is.False, "shut, nothing");
            shutting.Opened[_door.Name] = 2;
            Assert.That(Pouring(Plan(), shutting, shutting, 0.0)[_index].Width, Is.EqualTo(whole).Within(1e-9), "burst: all of it");
        }

        [Test]
        public void WhatIsShutUntilItFailsPoursOnlyOnceItGivesWayATrickleWhileItLeaks()
        {
            List<ShipOpening> failing = _schedule.Failing();
            ShipOpening? panel = null;
            int high = -1;
            foreach (ShipOpening opening in failing)
            {
                if (opening.Facing() == 1 || opening.Joins.Count != 2 || !PourPlan.Drawn(opening))
                {
                    continue;
                }

                int first = _structure.CellNamed(opening.Joins[0]);
                if (first != -1 && _structure.CellNamed(opening.Joins[1]) != -1)
                {
                    panel = opening;
                    high = first;
                    break;
                }
            }

            Assert.That(panel, Is.Not.Null, "something between two of her cells that holds until it fails");
            PourPlan plan = Plan();
            int index = _schedule.Passages().Count + failing.IndexOf(panel!);
            ShipPose held = Upright();
            held.Levels[high] = panel!.Centre.Y + (panel.Size.Y * 0.5) + Lift;
            Assert.That(Pouring(plan, held, held, 0.0).ContainsKey(index), Is.False, "holding: nothing");
            ShipPose leaking = Upright();
            leaking.Levels[high] = held.Levels[high];
            leaking.Opened[panel.Name] = 1;
            Dictionary<int, PourPlan.Sheet> pours = Pouring(plan, held, leaking, 1.0);
            Assert.That(pours.ContainsKey(index), Is.True, "leaking: it pours");
            int along = panel.Facing() == 0 ? 2 : 0;
            Assert.That(pours[index].Width, Is.EqualTo(panel.Size[along] * PourPlan.Trickle).Within(1e-9), "a trickle");
            ShipPose given = Upright();
            given.Levels[high] = held.Levels[high];
            given.Opened[panel.Name] = 2;
            Assert.That(Pouring(plan, leaking, given, 1.0)[index].Width, Is.EqualTo(panel.Size[along]).Within(1e-9), "given way: all of it");
        }

        /// <summary>An open well's top is no hole in a deck: the sea comes aboard a well over its edges, so nothing is drawn pouring down through its sky, however far she heels.</summary>
        [Test]
        public void AWellsOpenTopIsNeverDrawnPouring()
        {
            MatchConfig config = Config("trawler", "1701");
            ShipStructure structure = config.Ship.Structure!;
            SinkSchedule schedule = config.Schedule();
            List<ShipOpening> passages = schedule.Passages();
            int top = passages.FindIndex(PourPlan.OpenTop);
            Assert.That(top, Is.Not.EqualTo(-1), "the trawler's working deck is open to the sky");
            Assert.That(PourPlan.Drawn(passages[top]), Is.False);
            int well = -1;
            foreach (string place in passages[top].Joins)
            {
                well = System.Math.Max(well, structure.CellNamed(place));
            }

            Transform3D turned = new Transform3D(new Basis(Vec3.Right, SimMath.DegToRad(28.0)), Vec3.Zero);
            ShipPose pose = new ShipPose(0.0, 0.0, 28.0, turned);
            pose.Levels = new double[structure.Cells.Count];
            for (int cell = 0; cell < structure.Cells.Count; cell++)
            {
                pose.Levels[cell] = pose.WorldHeight(structure.Cells[cell].Low) - 10.0;
            }

            pose.Levels[well] = -0.1;
            PourPlan plan = new PourPlan(structure, passages, schedule.Failing());
            Assert.That(Pouring(plan, pose, pose, 0.0).ContainsKey(top), Is.False, "no sheet hangs from its middle");
        }

        /// <summary>A hatch's pour on a heeled ship, hung level across its whole width, leaves her at its low end: it is drawn only in the hold under it.</summary>
        [Test]
        public void AHatchsPourOnAHeeledShipIsKeptInTheHoldUnderIt()
        {
            MatchConfig config = Config("freighter", "7");
            ShipStructure structure = config.Ship.Structure!;
            SinkSchedule schedule = config.Schedule();
            PourPlan plan = new PourPlan(structure, schedule.Passages(), schedule.Failing());
            List<ShipOpening> openings = new List<ShipOpening>(plan.Openings);
            int index = openings.FindIndex(opening => opening.Kind == ShipOpening.OpeningKind.Hatch && opening.Joins.Contains(ShipOpening.Sky));
            Assert.That(index, Is.Not.EqualTo(-1), "the freighter has a hatch open to the sky");
            ShipOpening hatch = openings[index];
            Transform3D turned = new Transform3D(new Basis(Vec3.Right, SimMath.DegToRad(-20.0)), new Vec3(0.0, -1.5, 0.0));
            ShipPose pose = new ShipPose(1.5, 0.0, -20.0, turned);
            pose.Levels = new double[structure.Cells.Count];
            for (int cell = 0; cell < structure.Cells.Count; cell++)
            {
                pose.Levels[cell] = pose.WorldHeight(structure.Cells[cell].Low) - 10.0;
            }

            pose.Opened[hatch.Name] = 2;
            Assert.That(pose.WorldHeight(hatch.Centre), Is.LessThan(0.0), "its middle is under the sea");
            Dictionary<int, PourPlan.Sheet> pours = Pouring(plan, pose, pose, 0.0);
            Assert.That(pours.ContainsKey(index), Is.True, "the sea pours down through it");
            PourPlan.Sheet sheet = pours[index];
            Assert.That(sheet.Crossing, Is.EqualTo(PourPlan.Crossing.Deck), "a second sheet across a hole in a deck");
            Assert.That(sheet.Outdoor, Is.True, "lit by the sky it pours in from");
            Assert.That(sheet.Room.End.Y, Is.EqualTo(hatch.Centre.Y).Within(1e-6), "kept under her deck");
            Assert.That(Holds(sheet.Room, hatch.Centre + new Vec3(0.0, -0.5, 0.0)), Is.True, "and drawn in the hold under it");
            Assert.That(Holds(sheet.Room, sheet.Middle), Is.True, "where its own middle hangs");
        }

        [Test]
        public void APoursRoomIsTheCellItFallsIntoAndEverywhereForTheSea()
        {
            PourPlan plan = Plan();
            int seen = 0;
            for (int index = 0; index < plan.Openings.Count; index++)
            {
                ShipOpening opening = plan.Openings[index];
                for (int side = 0; side < 2; side++)
                {
                    int cell = plan.Side(index, side);
                    Aabb room = plan.Room(index, side);
                    if (cell == PourPlan.Sea)
                    {
                        Assert.That(room, Is.EqualTo(PourPlan.Anywhere), opening.Name + ": into the sea");
                        continue;
                    }

                    FloodCell own = _structure.Cells[cell];
                    Assert.That(Holds(room, own.Low) && Holds(room, own.High), Is.True, opening.Name + ": all of " + own.Name);
                    Assert.That(Holds(room, opening.Centre), Is.True, opening.Name + ": and its opening");
                    seen++;
                }
            }

            Assert.That(seen, Is.GreaterThan(0), "she has openings into her cells");
        }

        /// <summary>The sea jets in through the steamer's starboard portholes as she lists to them: a round jet, a sheet across it, thrown out into her engine room.</summary>
        [Test]
        public void TheSeaJetsInThroughHerPortholesAsSheListsToThem()
        {
            // Seed 55 strikes her starboard side and lists her to it by 5:00, as 1701 did before
            // her wounds were drawn from causes (the Rust game's ADR 0146).
            MatchConfig config = Config("steamer", "55");
            SinkSchedule schedule = config.Schedule();
            PourPlan plan = new PourPlan(config.Ship.Structure!, schedule.Passages(), schedule.Failing());
            List<PourPlan.Burst> bursts = new List<PourPlan.Burst>();
            int jets = 0;
            ShipPose then = schedule.PoseAt(Ticks.FromSeconds(299.0));
            ShipPose now = schedule.PoseAt(Ticks.FromSeconds(300.0));
            plan.Find(then, now, now.Levels, now.Transform.Basis.Row1, now.Transform.Origin.Y, bursts);
            foreach (int index in plan.Wet)
            {
                ShipOpening opening = plan.Openings[index];
                // Her starboard side, the side she lists to: a port porthole the sea just laps may
                // jet too, barely thrown.
                if (opening.Kind != ShipOpening.OpeningKind.Porthole || opening.Centre.Z <= 0.0
                    || !plan.Plan(index, now.Levels, now, now.Transform.Basis.Row1, now.Transform.Origin.Y, bursts, out PourPlan.Sheet sheet))
                {
                    continue;
                }

                jets++;
                Assert.That(sheet.Crossing, Is.EqualTo(PourPlan.Crossing.Round), opening.Name + ": a round jet");
                Assert.That(sheet.Thrown, Is.GreaterThan(0.3), opening.Name + ": thrown out by the sea over it");
                Assert.That(sheet.Normal.Z * opening.Centre.Z, Is.LessThan(0.0), opening.Name + ": inward, off her shell");
                Assert.That((sheet.Middle.Z - opening.Centre.Z) * opening.Centre.Z, Is.LessThan(0.0), opening.Name + ": hung inside her, clear of her shell");
            }

            Assert.That(jets, Is.GreaterThanOrEqualTo(2), "her starboard engine room portholes jet at 5:00 (seed 55)");
        }

        /// <summary>
        /// Drawn, a pour is a sheet made the first time its opening pours and kept: shown again,
        /// nothing more is made; dry, it is hidden, not unmade; and its sheet stands where the
        /// plan hangs it, under her node.
        /// </summary>
        [Test]
        public void ItsSheetsAreMadeOnceAndHiddenWhenDry()
        {
            GameObject holder = new GameObject("ship");
            Material material = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                InnerPours pours = new InnerPours(Plan(), holder.transform, material);
                int made = holder.transform.childCount;
                Assert.That(made, Is.EqualTo(InnerPours.Bursts), "only the bursts, before anything pours");
                ShipPose wet = Upright(true);
                pours.Show(wet.Levels, wet, wet, new Vector3(0f, (float)Lift, 0f), Quaternion.identity, 0.02f);
                int pouring = holder.transform.childCount;
                Assert.That(pouring, Is.GreaterThan(made), "sheets made as the door pours");
                (Transform? pour, Transform? crossing, Transform? landing) = pours.Drawn(_index);
                Assert.That(pour, Is.Not.Null, "its sheet shown");
                Assert.That(crossing, Is.Null, "no crossing for a doorway");
                Assert.That(landing, Is.Not.Null, "its froth shown");
                Dictionary<int, PourPlan.Sheet> planned = Pouring(Plan(), wet, wet, 0.0);
                Assert.That(Vector3.Distance(pour!.localPosition, Axes.Point(planned[_index].Middle)), Is.LessThan(1e-4f), "where the plan hangs it");
                Assert.That(pour.localScale.x, Is.EqualTo((float)planned[_index].Width).Within(1e-5f));
                Assert.That(pour.localScale.y, Is.EqualTo((float)planned[_index].Tall).Within(1e-5f));
                Assert.That(Vector3.Dot(pour.localRotation * Vector3.forward, Axes.Point(planned[_index].Normal)), Is.GreaterThan(0.999f), "facing into the side it falls into");

                pours.Show(wet.Levels, wet, wet, new Vector3(0f, (float)Lift, 0f), Quaternion.identity, 0.02f);
                Assert.That(holder.transform.childCount, Is.EqualTo(pouring), "shown again: nothing more made");
                ShipPose dry = Upright();
                pours.Show(dry.Levels, dry, dry, new Vector3(0f, (float)Lift, 0f), Quaternion.identity, 0.02f);
                Assert.That(pours.Drawn(_index).Pour, Is.Null, "dry: hidden");
                Assert.That(holder.transform.childCount, Is.EqualTo(pouring), "and kept");
                Assert.That(pours.Showing(), Is.EqualTo(0));
            }
            finally
            {
                foreach (Renderer drawn in holder.GetComponentsInChildren<Renderer>(true))
                {
                    Object.DestroyImmediate(drawn.sharedMaterial);
                }

                Object.DestroyImmediate(holder);
                Object.DestroyImmediate(material);
            }
        }

        /// <summary>The graph the pours are drawn with compiles: its custom functions and the properties they read.</summary>
        [Test]
        public void ItsShaderCompiles()
        {
            Shader shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/Shaders/Pour.shadergraph");
            Assert.That(shader, Is.Not.Null, "Pour.shadergraph imported");
            List<string> errors = new List<string>();
            foreach (UnityEditor.ShaderMessage message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
            {
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                {
                    errors.Add(message.message + " (" + message.file + ":" + message.line + ")");
                }
            }

            Assert.That(errors, Is.Empty);
            Assert.That(UnityEditor.ShaderUtil.ShaderHasError(shader), Is.False);
            foreach (string property in new[] { "_Kind", "_Extent", "_Strength", "_Thrown", "_Burst", "_RoomLow", "_RoomHigh", "_ToShip0", "_ToShip1", "_ToShip2", "_WaterColour", "_FoamColour" })
            {
                Assert.That(shader.FindPropertyIndex(property), Is.Not.EqualTo(-1), property);
            }
        }

        private static bool Holds(Aabb box, Vec3 point)
        {
            const double slack = 1e-9;
            return point.X >= box.Position.X - slack && point.X <= box.End.X + slack
                && point.Y >= box.Position.Y - slack && point.Y <= box.End.Y + slack
                && point.Z >= box.Position.Z - slack && point.Z <= box.End.Z + slack;
        }
    }
}
