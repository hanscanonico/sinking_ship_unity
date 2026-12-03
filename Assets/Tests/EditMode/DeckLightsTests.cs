using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>The lights on her open decks (DeckLightPlaces, DeckLights; the Godot game's test of DeckLights): where each goes by the rules, and how each burns as the pose has it.</summary>
    public class DeckLightsTests
    {
        private static MatchSim Sim(string ship, string seed = "1701")
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices { Ship = ship }.WithSeed(seed).Config(rules)!);
        }

        /// <summary>A match's config alone, her sinking not baked: what the rules of where a light goes read, and a Titanic's bake is minutes under the editor's Mono.</summary>
        private static MatchConfig Config(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return new MatchChoices { Ship = ship }.WithSeed("1701").Config(rules)!;
        }

        private static List<DeckLightPlaces.Light> Of(List<DeckLightPlaces.Light> lights, DeckLightPlaces.Kind kind)
        {
            return lights.FindAll(light => light.Kind == kind);
        }

        /// <summary>The doors off the Titanic's covered promenade under her boat deck have their lamps: at dusk it had stood dark its length (#282).</summary>
        [Test]
        public void TheDoorsOffHerCoveredPromenadeHaveLamps()
        {
            MatchConfig config = Config("titanic");
            ShipLayout layout = config.Ship;
            List<DeckLightPlaces.Light> doors = Of(DeckLightPlaces.All(layout, config.Rules.RailingHeight), DeckLightPlaces.Kind.Door);
            int covered = 0;
            foreach (DeckLightPlaces.Light lamp in doors)
            {
                double sill = lamp.Behind.Y - DeckLightPlaces.BehindUp;
                covered += DeckLightPlaces.OpenToTheSky(layout, lamp.Mount + (lamp.Out * DeckLightPlaces.SkyOut), sill) ? 0 : 1;
            }

            Assert.That(covered, Is.GreaterThan(0), "a lamp over a door off a covered deck, of " + doors.Count);
        }

        /// <summary>Every ship's door lamps stand over a door out onto an open deck — her cells behind it, the sky over the deck before it — on the wall over its head, out of a body's way.</summary>
        [Test]
        public void ADoorLampHangsOverEveryDoorOutOntoAnOpenDeck([Values("steamer", "trawler", "freighter", "titanic")] string ship)
        {
            MatchConfig config = Config(ship);
            ShipLayout layout = config.Ship;
            CellMap cells = new CellMap(layout.Structure!);
            List<DeckLightPlaces.Light> doors = Of(DeckLightPlaces.All(layout, config.Rules.RailingHeight), DeckLightPlaces.Kind.Door);
            Assert.That(doors, Is.Not.Empty, ship + " has doors out onto her decks");
            HullShape shell = HullShape.Of(layout);
            foreach (DeckLightPlaces.Light lamp in doors)
            {
                // Never out of a gap in the walls along her side, over the sea: inside her drawn shell wherever it stands.
                double reach = shell.Breadth(lamp.Glass.X, lamp.Glass.Y, lamp.Glass.Z >= 0.0 ? 1 : -1);
                Assert.That(double.IsNaN(reach) || System.Math.Abs(lamp.Glass.Z) <= reach, Is.True, ship + "'s door lamp at " + lamp.Mount + " glows out of her plating");
                Assert.That(DeckLightPlaces.DeckBefore(layout, lamp.Mount.WithY(lamp.Behind.Y - DeckLightPlaces.BehindUp) + (lamp.Out * DeckLightPlaces.Behind)), Is.True, "a deck before it");
                Assert.That(cells.CellAt(lamp.Behind), Is.Not.EqualTo(CellMap.None), "wired from her cells behind it");
                Vec3 before = lamp.Mount + (lamp.Out * DeckLightPlaces.Behind);
                Assert.That(cells.CellAt(before.WithY(lamp.Behind.Y)), Is.EqualTo(CellMap.None), "the open air before it");
                Assert.That(lamp.Out.Y, Is.EqualTo(0.0), "out of its wall, level");
                Assert.That((lamp.Glass - lamp.Mount).Length(), Is.EqualTo(LampPlaces.LampOut).Within(1e-9), "its bulb its fitting's reach out of the wall");
                double sill = lamp.Behind.Y - DeckLightPlaces.BehindUp;
                Assert.That(lamp.Mount.Y - DeckLightPlaces.LampRadius - sill, Is.GreaterThan(DoorFittings.Lowest), "over the door's head, out of a body's way");
                Assert.That(
                    DeckLightPlaces.OpenToTheSky(layout, lamp.Mount + (lamp.Out * DeckLightPlaces.SkyOut), sill)
                    || DeckLightPlaces.Covered(layout, cells, before.WithY(lamp.Behind.Y), lamp.Out, sill),
                    Is.True,
                    "no deck over the deck before it, or one open to the sky or the sea");
            }
        }

        /// <summary>A helm's sidelights: red on its port wall, green on its starboard, facing out of her side, with the sky behind them and clear of her glass.</summary>
        [Test]
        public void AHelmCarriesItsSidelights([Values("steamer", "titanic")] string ship)
        {
            MatchConfig config = Config(ship);
            ShipLayout layout = config.Ship;
            CellMap cells = new CellMap(layout.Structure!);
            List<DeckLightPlaces.Light> lights = DeckLightPlaces.All(layout, config.Rules.RailingHeight);
            List<DeckLightPlaces.Light> port = Of(lights, DeckLightPlaces.Kind.Port);
            List<DeckLightPlaces.Light> starboard = Of(lights, DeckLightPlaces.Kind.Starboard);
            Assert.That(port, Is.Not.Empty, "a red one to port");
            Assert.That(starboard, Has.Count.EqualTo(port.Count), "and a green one to starboard for each");
            foreach (DeckLightPlaces.Light light in port)
            {
                Assert.That(light.Out.Z, Is.EqualTo(-1.0), "to port");
            }

            foreach (DeckLightPlaces.Light light in starboard)
            {
                Assert.That(light.Out.Z, Is.EqualTo(1.0), "to starboard");
            }

            port.AddRange(starboard);
            foreach (DeckLightPlaces.Light light in port)
            {
                Assert.That(cells.CellAt(light.Mount + (light.Out * DeckLightPlaces.Behind)), Is.EqualTo(CellMap.None), "the sky behind it");
                Assert.That(DeckLightPlaces.ClearOfGlass(layout.Structure!, light.Mount, light.Out.Z), Is.True, "clear of her windows");
                Assert.That((light.Glass - light.Mount).Dot(light.Out), Is.LessThanOrEqualTo(DeckLightPlaces.LanternDepth), "flat on its wall");
            }

            Assert.That(DeckLights.ColourOf(DeckLightPlaces.Kind.Port).r, Is.GreaterThan(DeckLights.ColourOf(DeckLightPlaces.Kind.Port).g), "port is red");
            Assert.That(DeckLights.ColourOf(DeckLightPlaces.Kind.Starboard).g, Is.GreaterThan(DeckLights.ColourOf(DeckLightPlaces.Kind.Starboard).r), "starboard green");
        }

        /// <summary>Her stern light stands on her taffrail at her middle line, facing aft.</summary>
        [Test]
        public void HerSternLightIsOnHerTaffrail([Values("steamer", "trawler", "titanic")] string ship)
        {
            MatchConfig config = Config(ship);
            ShipLayout layout = config.Ship;
            List<DeckLightPlaces.Light> stern = Of(DeckLightPlaces.All(layout, config.Rules.RailingHeight), DeckLightPlaces.Kind.Stern);
            Assert.That(stern, Has.Count.EqualTo(1), "one stern light");
            double end = double.PositiveInfinity;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                end = System.Math.Min(end, platform.Area.Position.X);
            }

            Assert.That(stern[0].Mount.X, Is.EqualTo(end).Within(1e-9), "at her aft end");
            Assert.That(stern[0].Mount.Z, Is.EqualTo(0.0), "on her middle line");
            Assert.That(stern[0].Out.X, Is.EqualTo(-1.0), "facing aft");
            Assert.That(stern[0].Glass.X, Is.LessThan(end), "its glass on its after face");
        }

        /// <summary>A light burns as the cell it is wired from is lit, and goes out once that cell's water stands at its glass.</summary>
        [Test]
        public void ALightBurnsAsItsCellIsLitTillItsWaterReachesIt()
        {
            MatchSim sim = Sim("steamer");
            SinkSchedule schedule = sim.Schedule;
            List<DeckLightPlaces.Light> lights = DeckLightPlaces.All(sim.Config.Ship, sim.Config.Rules.RailingHeight);
            ShipPose first = schedule.PoseAt(1);
            foreach (DeckLightPlaces.Light light in lights)
            {
                Assert.That(DeckLights.PowerOf(light, first), Is.EqualTo((ShipPower.Power)first.LitAt(light.Behind)), "as its cell is lit, afloat");
            }

            bool drowned = false;
            for (int tick = schedule.HitTick(); tick <= schedule.EndTick(); tick += Ticks.Rate)
            {
                ShipPose pose = schedule.PoseAt(tick);
                foreach (DeckLightPlaces.Light light in lights)
                {
                    int cell = pose.CellAt(light.Behind);
                    if (cell != CellMap.None && pose.Levels[cell] >= pose.WorldHeight(light.Glass))
                    {
                        drowned = true;
                        Assert.That(DeckLights.PowerOf(light, pose), Is.EqualTo(ShipPower.Power.Dark), "out once its water reaches it");
                    }
                }
            }

            Assert.That(drowned, Is.True, "her water reaches her deck lights as she goes");
        }

        /// <summary>
        /// A light under the sea is out, whatever the cell behind it holds: the barque's door
        /// lamps burned on under the sea as her deck went under, their houses still dry (#234).
        /// </summary>
        [Test]
        public void ALightUnderTheSeaIsOut()
        {
            MatchSim sim = Sim("barque");
            SinkSchedule schedule = sim.Schedule;
            List<DeckLightPlaces.Light> lights = DeckLightPlaces.All(sim.Config.Ship, sim.Config.Rules.RailingHeight);
            int under = 0;
            for (int tick = schedule.HitTick(); tick <= schedule.EndTick(); tick += Ticks.Rate)
            {
                ShipPose pose = schedule.PoseAt(tick);
                foreach (DeckLightPlaces.Light light in lights)
                {
                    if (pose.WorldHeight(light.Glass) < 0.0)
                    {
                        under++;
                        Assert.That(DeckLights.PowerOf(light, pose), Is.EqualTo(ShipPower.Power.Dark), "a light under the sea at tick " + tick);
                    }
                }
            }

            Assert.That(under, Is.GreaterThan(0), "her deck lights go under as she sinks");
        }

        /// <summary>The steamer's lights hung from her kit: one light and one glass to each place, lit as her cells are afloat, each glass standing where its place says.</summary>
        [Test]
        public void EachPlaceHangsALitLightAndItsGlass()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assume.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            MatchSim sim = Sim("steamer");
            GameObject root = new GameObject("Deck lights test");
            try
            {
                Fittings fittings = new Fittings(kit!, sim.Config.Ship);
                DeckLights lights = new DeckLights(sim.Config.Ship, sim.Config.Rules.RailingHeight, root.transform, fittings);
                lights.Show(sim.Schedule.PoseAt(1));
                Light[] made = root.GetComponentsInChildren<Light>(true);
                Assert.That(made, Has.Length.EqualTo(lights.Placed.Count), "a light to each place");
                for (int index = 0; index < made.Length; index++)
                {
                    DeckLightPlaces.Light placed = lights.Placed[index];
                    Light light = made[index];
                    Transform node = placed.Kind == DeckLightPlaces.Kind.Door ? light.transform : light.transform.parent;
                    Assert.That(light.enabled, Is.True, placed.Kind + " lit afloat");
                    Assert.That(Vector3.Distance(light.transform.position, Axes.Point(placed.Glass)), Is.LessThan(1e-4f), placed.Kind + " at its glass");
                    Assert.That(node.GetComponentsInChildren<MeshRenderer>(true), Is.Not.Empty, placed.Kind + " drawn");
                    if (placed.Kind == DeckLightPlaces.Kind.Door)
                    {
                        Assert.That(light.type, Is.EqualTo(LightType.Point), "a door's lamp lights every way");
                        continue;
                    }

                    // A lantern shows only across its arc (#235).
                    Assert.That(light.type, Is.EqualTo(LightType.Spot), placed.Kind + " shows across its arc");
                    Vector3 beam = root.transform.InverseTransformDirection(light.transform.forward);
                    float half = light.spotAngle * 0.5f;
                    Vector3 ahead = Axes.Point(new Vec3(1.0, 0.0, 0.0));
                    if (placed.Kind == DeckLightPlaces.Kind.Stern)
                    {
                        Assert.That(Vector3.Angle(beam, -ahead), Is.LessThan(1f), "the stern light shows right astern");
                        Assert.That(light.spotAngle, Is.EqualTo(DeckLights.SternArc));
                        continue;
                    }

                    Vector3 side = Axes.Point(new Vec3(0.0, 0.0, placed.Kind == DeckLightPlaces.Kind.Starboard ? 1.0 : -1.0));
                    Assert.That(Vector3.Angle(beam, ahead), Is.LessThanOrEqualTo(half + 0.01f), placed.Kind + " seen from right ahead");
                    Assert.That(Vector3.Angle(beam, (side * Mathf.Cos(22.5f * Mathf.Deg2Rad)) - (ahead * Mathf.Sin(22.5f * Mathf.Deg2Rad))), Is.LessThanOrEqualTo(half + 0.01f), placed.Kind + " seen from two points abaft its beam");
                    Assert.That(Vector3.Angle(beam, -ahead), Is.GreaterThan(half + 10f), placed.Kind + " hidden from astern");
                    Assert.That(Vector3.Angle(beam, -side), Is.GreaterThan(half + 10f), placed.Kind + " lights nothing across her, inboard of it");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
