using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The iceberg's strike as seen (GashPlanner, GashFx): how big a gash looks, the cues its
    /// strike makes along her waterline, the bursts after it dying down, and the grains they
    /// throw up.
    /// </summary>
    public class GashTests
    {
        private static SinkSchedule Schedule(out ShipLayout layout, string seed = "1701")
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchConfig config = new MatchChoices().WithSeed(seed).Config(rules)!;
            layout = config.Ship;
            return MatchSim.Create(config).Schedule;
        }

        [Test]
        public void AGashLooksAsBigAsTheSeaItLetsIn()
        {
            Assert.That(GashPlanner.Size(0.001), Is.EqualTo(0.0), "a scrape");
            Assert.That(GashPlanner.Size(GashPlanner.LeastArea), Is.EqualTo(0.0));
            Assert.That(GashPlanner.Size(GashPlanner.MostArea), Is.EqualTo(1.0).Within(1e-12));
            Assert.That(GashPlanner.Size(100.0), Is.EqualTo(1.0), "the most there is");
            Assert.That(GashPlanner.Size(System.Math.Sqrt(GashPlanner.LeastArea * GashPlanner.MostArea)), Is.EqualTo(0.5).Within(1e-9), "evenly on a log scale");
        }

        [Test]
        public void AlongALineIsByItsLength()
        {
            Vec3[] line = { new Vec3(0, 0, 0), new Vec3(1, 0, 0), new Vec3(1, 3, 0) };
            Assert.That(GashPlanner.Length(line), Is.EqualTo(4.0));
            Assert.That(GashPlanner.Along(line, 0.5), Is.EqualTo(new Vec3(1, 1, 0)));
            Assert.That(GashPlanner.Along(line, 1.0), Is.EqualTo(new Vec3(1, 3, 0)));
        }

        [Test]
        public void TheStrikeThrowsWhiteWaterAlongHerWaterline()
        {
            SinkSchedule schedule = Schedule(out ShipLayout layout);
            Assert.That(schedule.Damage(), Is.Not.Null, "the default match is struck");
            GashPlanner planner = new GashPlanner(schedule, layout.Structure);
            List<FxCue> cues = new List<FxCue>();
            planner.Strike(schedule.HitTick(), cues);

            List<FxCue> sheets = cues.FindAll(cue => cue.What == FxCue.Kind.Strike);
            Assert.That(sheets.Count, Is.InRange(1, GashFx.Strikes));
            Assert.That(cues.FindAll(cue => cue.What == FxCue.Kind.Mist).Count, Is.InRange(1, GashFx.Mists));
            Assert.That(cues.FindAll(cue => cue.What == FxCue.Kind.Froth).Count, Is.InRange(1, GashFx.Froths));
            int side = schedule.Hit()!.Side;
            foreach (FxCue sheet in sheets)
            {
                Assert.That(sheet.Rise, Is.InRange(GashPlanner.LeastRise * GashPlanner.DeepShare * 0.85, GashPlanner.MostRise), sheet.Describe());
                Assert.That(sheet.Strength, Is.InRange(0.0, 1.0));
                Assert.That(System.Math.Sign(sheet.Position.Z), Is.EqualTo(side), "on the side she is struck: " + sheet.Describe());
                Assert.That(sheet.Toward.Y, Is.GreaterThan(0.8), "thrown up");
            }

            foreach (FxCue froth in cues.FindAll(cue => cue.What == FxCue.Kind.Froth))
            {
                Assert.That(froth.OnSea, Is.True);
                Assert.That(froth.Position.Y, Is.EqualTo(layout.Structure!.WaterlineY), "on her waterline");
            }
        }

        [Test]
        public void BurstsComeUpEveryFewTicksDyingDown()
        {
            SinkSchedule schedule = Schedule(out ShipLayout layout);
            GashPlanner planner = new GashPlanner(schedule, layout.Structure);
            List<FxCue> cues = new List<FxCue>();
            int struck = schedule.HitTick();
            planner.Bursts(struck + GashPlanner.GashTicks, cues);
            Assert.That(cues, Is.Empty, "none before the strike");

            planner.Strike(struck, cues);
            cues.Clear();
            double last = double.MaxValue;
            int end = Ticks.FromSeconds(GashPlanner.GashSeconds);
            for (int since = 1; since <= end; since++)
            {
                planner.Bursts(struck + since, cues);
            }

            Assert.That(cues.Count, Is.EqualTo((end / GashPlanner.GashTicks) - 0).Within(1), "one every GashTicks");
            foreach (FxCue burst in cues)
            {
                Assert.That(burst.What, Is.EqualTo(FxCue.Kind.Spurt));
                Assert.That((burst.Tick - struck) % GashPlanner.GashTicks, Is.EqualTo(0));
                Assert.That(burst.Strength, Is.LessThanOrEqualTo(last + 1e-9), "dying down");
                last = burst.Strength;
            }

            cues.Clear();
            planner.Bursts(struck + end + 1, cues);
            planner.Bursts(struck + end + GashPlanner.GashTicks, cues);
            Assert.That(cues, Is.Empty, "and done");
        }

        /// <summary>
        /// On a hull that can break, her pieces are listed from the start, so their count does
        /// not say she has broken: SinkingFx.Whole does — whole till she parts, then not. Counting
        /// them had every planner stand down on such a ship from the first tick.
        /// </summary>
        [Test]
        public void AHullThatCanBreakIsWholeTillItParts()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchSim sim = MatchSim.Create(new MatchChoices { Ship = "freighter" }.WithSeed("11").Config(rules)!);
            SinkSchedule schedule = sim.Schedule;
            Assert.That(schedule.PoseAt(1).Pieces.Count, Is.GreaterThan(1), "a hull that can break lists its pieces from the start");
            Assert.That(SinkingFx.Whole(schedule.PoseAt(1)), Is.True, "whole all the same");
            Assert.That(SinkingFx.Whole(schedule.PoseAt(schedule.HitTick() + 1)), Is.True, "and once she is holed");
            Assert.That(SinkingFx.Whole(schedule.PoseAt(schedule.EndTick())), Is.False, "till she parts");
            Assert.That(SinkingFx.Whole(Schedule(out ShipLayout _).PoseAt(1)), Is.True, "a hull that never breaks is whole");
        }

        [Test]
        public void TheSeaJetsInThroughTheGashThenBoilsUp()
        {
            SinkSchedule schedule = Schedule(out ShipLayout layout);
            GashPlanner planner = new GashPlanner(schedule, layout.Structure, layout);
            int struck = schedule.HitTick();
            int firstJet = -1;
            int lastJet = -1;
            int boils = 0;
            List<FxCue> cues = new List<FxCue>();
            for (int tick = struck + 1; tick <= schedule.EndTick(); tick++)
            {
                ShipPose pose = schedule.PoseAt(tick);
                if (!SinkingFx.Whole(pose))
                {
                    break;
                }

                cues.Clear();
                planner.Breach(tick - 1, tick, pose, cues);
                foreach (FxCue cue in cues)
                {
                    Assert.That(cue.Strength, Is.InRange(0.0, 1.0), cue.Describe());
                    if (cue.What == FxCue.Kind.Jet || cue.What == FxCue.Kind.Boil)
                    {
                        Vec2 opened = layout.OpenedPlace(schedule.Damage()!.Openings[cue.Source]);
                        Assert.That(cue.Position.Y, Is.InRange(opened.X - 1e-9, opened.Y + 1e-9), "inside the room it opens, however she trims: " + cue.Describe());
                        Assert.That(cue.End.Y, Is.InRange(opened.X - 1e-9, opened.Y + 1e-9), "inside the room it opens, however she trims: " + cue.Describe());
                    }

                    if (cue.What == FxCue.Kind.Jet)
                    {
                        firstJet = firstJet < 0 ? tick : firstJet;
                        lastJet = tick;
                        Assert.That(cue.Rise, Is.GreaterThanOrEqualTo(GashPlanner.JetLeast), "thrown across the room");
                        Assert.That(cue.Radius, Is.InRange(GashPlanner.LeastJet, GashPlanner.MostJet));
                        Assert.That(cue.Toward.Z, Is.EqualTo(-schedule.Hit()!.Side), "inboard, away from the side struck");
                    }

                    boils += cue.What == FxCue.Kind.Boil ? 1 : 0;
                }
            }

            Assert.That(firstJet, Is.InRange(struck + 1, struck + GashPlanner.BreachTicks), "the sea jets in as she is struck");
            Assert.That(boils, Is.GreaterThan(0), "and boils up once the rooms have filled toward it");
            Assert.That(lastJet, Is.GreaterThan(firstJet), "jetting a while first");
        }

        /// <summary>From the strike on, once, the rents the iceberg tore: on the lining of each room the gash opens, facing in, and on her hull over the sea, facing out; told again after a replay is sought back past it (the Godot game's test of BreachFx's rents).</summary>
        [Test]
        public void TheGashTearsRentsInHerPlatingOnce()
        {
            // Seed 55 strikes her side along her waterline, rents over the sea and under it; 1701
            // now strikes her low, where nothing shows over the sea (the Rust game's ADR 0146).
            SinkSchedule schedule = Schedule(out ShipLayout layout, "55");
            GashPlanner planner = new GashPlanner(schedule, layout.Structure, layout);
            int struck = schedule.HitTick();
            double side = schedule.Hit()!.Side;
            List<FxCue> cues = new List<FxCue>();
            planner.Breach(struck, struck + 1, schedule.PoseAt(struck + 1), cues);
            List<FxCue> rents = cues.FindAll(cue => cue.What == FxCue.Kind.Rent);
            Assert.That(rents.FindAll(cue => cue.Inside), Is.Not.Empty, "on the lining of a room the gash opens");
            Assert.That(rents.FindAll(cue => !cue.Inside), Is.Not.Empty, "and on her hull");
            foreach (FxCue rent in rents)
            {
                Assert.That(rent.Radius, Is.GreaterThanOrEqualTo((GashPlanner.RentLeast * 0.5) - 1e-12), "a wound you can find: " + rent.Describe());
                Assert.That(rent.Position.DistanceTo(rent.End), Is.GreaterThan(0.0), "along the gash");
                Assert.That(rent.Toward.Z, Is.EqualTo(rent.Inside ? -side : side), "facing into the room, or out to sea: " + rent.Describe());
                Assert.That(rent.Tick, Is.EqualTo(struck), "torn as she is struck");
            }

            foreach (FxCue rent in rents.FindAll(cue => cue.Inside))
            {
                Assert.That(side * rent.Position.Z, Is.LessThan(side * schedule.Damage()!.Openings[0].Centre.Z), "inboard of her shell");
            }

            cues.Clear();
            planner.Breach(struck + 1, struck + 2, schedule.PoseAt(struck + 2), cues);
            Assert.That(cues.FindAll(cue => cue.What == FxCue.Kind.Rent), Is.Empty, "once");

            planner.Reset();
            cues.Clear();
            planner.Breach(struck + 1, struck + 2, schedule.PoseAt(struck + 2), cues);
            Assert.That(cues.FindAll(cue => cue.What == FxCue.Kind.Rent), Has.Count.EqualTo(rents.Count), "torn again after a replay is sought");
        }

        /// <summary>A rent is ragged and pinched to nothing at its ends, its torn plate ringing a smaller hole and bent out of her side the way it was told to face.</summary>
        [Test]
        public void ARentIsPinchedAtItsEndsAndFacesOut()
        {
            (Vec2 bottom, Vec2 top) = GashRents.Tear(0, 1.0);
            Assert.That(top.Y - bottom.Y, Is.EqualTo(0.0).Within(1e-12), "pinched to nothing at an end");
            (bottom, top) = GashRents.Tear(GashRents.Tears / 2, 1.0);
            Assert.That(top.Y - bottom.Y, Is.InRange(0.5, 1.0), "open at its middle");
            (Vec2 grownBottom, Vec2 grownTop) = GashRents.Tear(GashRents.Tears / 2, GashRents.Lip);
            Assert.That(grownTop.Y - grownBottom.Y, Is.GreaterThan(top.Y - bottom.Y), "the lip rings the hole");

            Mesh mesh = GashRents.Shape(new Vec3(0, 0, 5), new Vec3(2, 0, 5), 0.5, new Vec3(0, 0, 1));
            Assert.That(mesh.subMeshCount, Is.EqualTo(2), "plate and hole");
            Vector3 starboard = Axes.Point(new Vec3(0, 0, 1));
            Vector3[] normals = mesh.normals;
            Vector3[] points = mesh.vertices;

            // Every face is drawn both ways, each wound as Unity draws a front face toward its normal.
            foreach (int layer in new[] { 0, 1 })
            {
                int[] faces = mesh.GetTriangles(layer);
                int toward = 0;
                for (int at = 0; at < faces.Length; at += 3)
                {
                    Vector3 faced = Vector3.Cross(points[faces[at + 1]] - points[faces[at]], points[faces[at + 2]] - points[faces[at]]);
                    Assert.That(Vector3.Dot(faced, normals[faces[at]]), Is.GreaterThan(0f), "wound toward its normal");
                    toward += Vector3.Dot(normals[faces[at]], starboard) > 0.99f ? 1 : 0;
                }

                Assert.That(toward, Is.GreaterThan(0), "some of it looks the way it was told");
            }

            // Her plate is bent out of her side round the hole, the way it faces.
            float hole = float.MinValue;
            foreach (int index in mesh.GetTriangles(1))
            {
                hole = Mathf.Max(hole, Vector3.Dot(points[index], starboard));
            }

            float plate = float.MinValue;
            foreach (int index in mesh.GetTriangles(0))
            {
                plate = Mathf.Max(plate, Vector3.Dot(points[index], starboard));
            }

            Assert.That(plate - hole, Is.GreaterThan(0.05f), "its torn plate stands out of her side");
            Object.DestroyImmediate(mesh);
        }

        /// <summary>A rent inside her is drawn in the sea's excluder too, as her lining is, or the HDRP ocean shows through its hole; one on her hull is not, so the sea covers it once it is under.</summary>
        [Test]
        public void ARentInsideHerKeepsTheSeaOut()
        {
            GameObject ship = new GameObject("ship");
            Material paint = new Material(Shader.Find("HDRP/Lit"));
            Material excluder = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                GashRents rents = new GashRents(ship.transform, paint, excluder);
                rents.Lay(new FxCue(FxCue.Kind.Rent, 1, new Vec3(0, 0, 4)) { End = new Vec3(2, 0, 4), Radius = 0.5, Toward = new Vec3(0, 0, -1), Inside = true });
                rents.Lay(new FxCue(FxCue.Kind.Rent, 1, new Vec3(0, 0, 5)) { End = new Vec3(2, 0, 5), Radius = 0.5, Toward = new Vec3(0, 0, 1) });
                MeshRenderer inside = rents.Torn[0].Drawn.transform.GetChild(0).GetComponent<MeshRenderer>();
                Assert.That(inside.enabled, Is.True, "inside her: in the excluder");
                Assert.That(inside.sharedMaterial, Is.SameAs(excluder));
                Assert.That(inside.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(rents.Torn[0].Drawn.GetComponent<MeshFilter>().sharedMesh), "its own shape");
                Assert.That(rents.Torn[1].Drawn.transform.GetChild(0).GetComponent<MeshRenderer>().enabled, Is.False, "on her hull: not");
            }
            finally
            {
                Object.DestroyImmediate(ship);
                Object.DestroyImmediate(paint);
                Object.DestroyImmediate(excluder);
            }
        }

        [Test]
        public void TheCuesThrowGrains()
        {
            SinkSchedule schedule = Schedule(out ShipLayout layout);
            GashPlanner planner = new GashPlanner(schedule, layout.Structure);
            List<FxCue> cues = new List<FxCue>();
            planner.Strike(schedule.HitTick(), cues);
            GameObject ship = new GameObject("ship");
            Material spray = new Material(Shader.Find("HDRP/Lit"));
            WaterDecal wash = new GameObject("wash").AddComponent<WaterDecal>();
            wash.transform.SetParent(ship.transform);
            GashFx fx = GashFx.Make(ship.transform, spray, spray, wash, 7);
            try
            {
                foreach (FxCue cue in cues)
                {
                    fx.Play(cue, ship.transform);
                }

                Assert.That(fx.Grains, Is.GreaterThan(GashFx.SheetGrains), "the sheets and the mist");
                int lying = cues.FindAll(cue => cue.What == FxCue.Kind.Froth || cue.What == FxCue.Kind.Bubbles).Count;
                Assert.That(fx.Lying, Is.EqualTo(lying), "a patch of foam for each stretch and boil");
                fx.Advance(1f);
                Assert.That(fx.Lying, Is.EqualTo(lying), "lying a while");
                fx.Advance((float)GashPlanner.GashSeconds);
                Assert.That(fx.Lying, Is.EqualTo(0), "and gone");
                fx.Clear();
                Assert.That(fx.Grains, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }

        /// <summary>
        /// A burst's grains are emitted together, each with what it was asked: as many as asked,
        /// each just born (its life all left), turned, sized, and thrown from along the stretch
        /// of the gash it bursts from (#312).
        /// </summary>
        [Test]
        public void GrainsEmittedTogetherAreThoseAsked()
        {
            GameObject ship = new GameObject("ship");
            Material spray = new Material(Shader.Find("HDRP/Lit"));
            GashFx fx = GashFx.Make(ship.transform, spray, spray, null, 7);
            try
            {
                fx.Play(new FxCue(FxCue.Kind.Strike, 0, new Vec3(0.0, 1.0, 0.0)) { End = new Vec3(4.0, 1.0, 0.0), Toward = new Vec3(0.0, 0.0, 1.0), Strength = 1.0, Rise = 2.0 }, ship.transform);
                ParticleSystem water = fx.transform.Find("Water").GetComponent<ParticleSystem>();
                ParticleSystem.Particle[] grains = new ParticleSystem.Particle[water.particleCount];
                water.GetParticles(grains);
                Assert.That(grains.Length, Is.EqualTo(GashFx.SheetGrains), "every grain asked");
                foreach (ParticleSystem.Particle grain in grains)
                {
                    Assert.That(grain.remainingLifetime, Is.EqualTo(grain.startLifetime).And.GreaterThan(0f), "just born");
                    Assert.That(grain.startSize, Is.GreaterThan(0f), "sized");
                    Assert.That(grain.rotation, Is.InRange(0f, 360f), "turned");
                    Assert.That(grain.velocity.magnitude, Is.GreaterThan(0f), "thrown");
                    Assert.That(grain.position.x, Is.InRange(-GashFx.SheetDepth, GashFx.SheetDepth), "on the gash, across it");
                    Assert.That(grain.position.z, Is.InRange(-GashFx.SheetDepth, 4f + GashFx.SheetDepth), "along it");
                }
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }

        /// <summary>
        /// A jet works out only the grains its system has room for — a long gash asked thousands a
        /// beat of a full system, which took a fifth of them (#312) —, and what the effects draw
        /// after it is the same however many it took: a burst after a jet into a full system
        /// throws its grains where it throws them after a jet into an empty one.
        /// </summary>
        [Test]
        public void AJetTakesOnlyWhatItsSystemHasRoomFor()
        {
            FxCue jet = new FxCue(FxCue.Kind.Jet, 0, new Vec3(0.0, 1.0, 0.0))
            {
                End = new Vec3(6.0, 1.0, 0.0), Toward = new Vec3(0.0, 0.0, -1.0), Strength = 1.0, Rise = 3.0, Drop = 1.0, Radius = 0.3, Inside = true,
            };
            FxCue burst = new FxCue(FxCue.Kind.Spray, 0, new Vec3(0.0, 1.0, 0.0)) { End = new Vec3(2.0, 1.0, 0.0), Toward = new Vec3(0.0, 0.0, 1.0), Strength = 1.0, Rise = 2.0 };
            Vector3[] Thrown(bool full)
            {
                GameObject ship = new GameObject("ship");
                Material spray = new Material(Shader.Find("HDRP/Lit"));
                GashFx fx = GashFx.Make(ship.transform, spray, spray, null, 7);
                try
                {
                    ParticleSystem stream = fx.transform.Find("Stream inside").GetComponent<ParticleSystem>();
                    if (full)
                    {
                        stream.Emit(stream.main.maxParticles);
                    }

                    int before = stream.particleCount;
                    fx.Play(jet, ship.transform);
                    Assert.That(stream.particleCount, Is.LessThanOrEqualTo(stream.main.maxParticles), "no more than it holds");
                    Assert.That(stream.particleCount > before, Is.EqualTo(!full), full ? "none into a full system" : "a jet into an empty one");
                    Assert.That(fx.Asked, Is.EqualTo(stream.particleCount - before), "no grain worked out but what its system took");
                    fx.Play(burst, ship.transform);
                    ParticleSystem water = fx.transform.Find("Water").GetComponent<ParticleSystem>();
                    ParticleSystem.Particle[] grains = new ParticleSystem.Particle[water.particleCount];
                    water.GetParticles(grains);
                    return System.Array.ConvertAll(grains, grain => grain.position);
                }
                finally
                {
                    Object.DestroyImmediate(ship);
                }
            }

            Vector3[] afterEmpty = Thrown(false);
            Vector3[] afterFull = Thrown(true);
            Assert.That(afterEmpty.Length, Is.GreaterThan(0), "the burst thrown");
            Assert.That(afterFull, Is.EqualTo(afterEmpty), "the same grains after it, however many the jet took");
        }

        /// <summary>
        /// The sea jetting in through her gash streaks along its flight, inside her and out: a
        /// cloud of round drops hung in her hold and never read as water coming in (#227).
        /// </summary>
        [Test]
        public void TheSeaJettingInStreaks()
        {
            GameObject ship = new GameObject("ship");
            Material spray = new Material(Shader.Find("HDRP/Lit"));
            GashFx fx = GashFx.Make(ship.transform, spray, spray, null, 7);
            try
            {
                foreach (string name in new[] { "Stream", "Stream inside" })
                {
                    ParticleSystemRenderer drawn = fx.transform.Find(name).GetComponent<ParticleSystemRenderer>();
                    Assert.That(drawn.renderMode, Is.EqualTo(ParticleSystemRenderMode.Stretch), name + " streaks");
                    Assert.That(drawn.velocityScale, Is.GreaterThan(0f), name + " along its flight");
                }
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }

        /// <summary>
        /// Steam off a drowned boiler front inside her puffs small, under a stokehold's height,
        /// where the open air's puffs swell metres across: one cut through her walls and her
        /// boiler fronts in hard-edged white shards (#227).
        /// </summary>
        [Test]
        public void SteamInsideHerPuffsSmall()
        {
            GameObject ship = new GameObject("ship");
            Material spray = new Material(Shader.Find("HDRP/Lit"));
            GashFx fx = GashFx.Make(ship.transform, spray, spray, null, 7);
            try
            {
                fx.Play(new FxCue(FxCue.Kind.Steam, 0, new Vec3(0.0, 1.0, 0.0)) { Inside = true, Seconds = 2.0, Strength = 1.0 }, ship.transform);
                fx.Advance(1f);
                ParticleSystem steam = fx.transform.Find("Steam").GetComponent<ParticleSystem>();
                ParticleSystem.Particle[] puffs = new ParticleSystem.Particle[steam.particleCount];
                steam.GetParticles(puffs);
                Assert.That(puffs.Length, Is.GreaterThan(5), "steaming");
                foreach (ParticleSystem.Particle puff in puffs)
                {
                    Assert.That(puff.startSize, Is.LessThan(2f), "a puff under a stokehold's height");
                }
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }
    }
}
