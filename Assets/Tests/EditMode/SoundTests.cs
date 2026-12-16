using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The match as heard: the mix held to the Godot game's AmbienceMix, the finder's ping to
    /// its BonusSeeker, every sound the bank names to a file of Assets/Audio, and the cues a
    /// played match plans (CuePlanner) to what that match does.
    /// </summary>
    public class SoundTests
    {
        [Test]
        public void TheSeaQuietensAndDullsWithHeight()
        {
            Assert.That(AmbienceMix.SeaDb(0.0), Is.EqualTo(AmbienceMix.SeaNearDb));
            Assert.That(AmbienceMix.SeaDb(100.0), Is.EqualTo(AmbienceMix.SeaFarDb));
            Assert.That(AmbienceMix.SeaCutoffHz(0.0), Is.EqualTo(AmbienceMix.SeaNearHz).Within(1e-6));
            Assert.That(AmbienceMix.SeaCutoffHz(AmbienceMix.SeaFarM), Is.EqualTo(AmbienceMix.SeaFarHz).Within(1e-6));
        }

        [Test]
        public void TheWindDropsIndoorsAndUnderTheSea()
        {
            double open = AmbienceMix.WindDb(12.0, 0.0);
            Assert.That(open, Is.EqualTo(AmbienceMix.WindHighDb));
            Assert.That(AmbienceMix.WindDb(12.0, 1.0), Is.EqualTo(open + AmbienceMix.EnclosedWindDb));
            Assert.That(AmbienceMix.WindDb(12.0, 0.0, true), Is.EqualTo(open + AmbienceMix.UnderWindDb));
            Assert.That(AmbienceMix.OutsideCutoffHz(1.0), Is.EqualTo(AmbienceMix.EnclosedHz).Within(1e-6));
            Assert.That(AmbienceMix.OutsideCutoffHz(0.0, true), Is.EqualTo(AmbienceMix.UnderHz));
        }

        [Test]
        public void TheRushFollowsHerPace()
        {
            Assert.That(AmbienceMix.RushDb(0.0, 0.0), Is.EqualTo(AmbienceMix.SilentDb));
            Assert.That(AmbienceMix.RushDb(AmbienceMix.RushFullRate, 0.0), Is.EqualTo(AmbienceMix.RushFullDb).Within(1e-9));
            Assert.That(AmbienceMix.CellRushDb(0.0, false), Is.EqualTo(AmbienceMix.SilentDb));
            Assert.That(AmbienceMix.LapLevelDb(0.5, false), Is.EqualTo(AmbienceMix.LapDb).Within(1e-9));
            Assert.That(AmbienceMix.LapLevelDb(0.5, true), Is.EqualTo(AmbienceMix.SilentDb));
        }

        [Test]
        public void ThePingQuickensAsTheBonusNears()
        {
            Assert.That(BonusSeeker.Interval(BonusSeeker.Range), Is.EqualTo(BonusSeeker.Slowest).Within(1e-9));
            Assert.That(BonusSeeker.Interval(0.5), Is.EqualTo(BonusSeeker.Quickest).Within(1e-9));
            Assert.That(BonusSeeker.Pitch(0.5), Is.EqualTo(BonusSeeker.Highest).Within(1e-9));
            BonusSeeker seeker = new BonusSeeker();
            Assert.That(seeker.Ping(0.01, double.PositiveInfinity), Is.False, "nothing sought");
            Assert.That(seeker.Ping(0.01, 1.0), Is.True, "the first ping comes at once");
            Assert.That(seeker.Ping(0.01, 1.0), Is.False, "and the next only after the interval");
        }

        /// <summary>
        /// A bonus loose or afloat (the Rust game's ADR 0105) hums and is sought where it lies, its
        /// hum keyed past her spots by its id so it keeps its voice as it drifts; and it is drawn
        /// there, under the piece it says (LooseView.Lying).
        /// </summary>
        [Test]
        public void ALooseBonusHumsIsSoughtAndIsDrawnWhereItLies()
        {
            string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchSim sim = MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
            ShipLayout layout = sim.Config.Ship;
            Vec3 feet = (Vec3)((List<Dictionary<string, object>>)sim.Snapshot()["seats"])[0]["pos"];
            sim.State.Bonuses.Clear();
            sim.State.Bonuses.Add(BonusState.Loose(0, 7, 0, feet + new Vec3(2.0, 0.0, 0.0), false));
            sim.State.Bonuses.Add(new BonusState(-1, 0, 0) { Id = 8, Pos = layout.BonusSpots[0].Point });
            Dictionary<string, object> snapshot = sim.Snapshot();
            CuePlanner planner = new CuePlanner(sim.Config, sim.Surfaces, sim.Schedule, -1);
            List<AudioCue> hums = planner.Hums(snapshot);
            Assert.That(hums.ConvertAll(hum => hum.Key), Is.EqualTo(new[] { layout.BonusSpots.Count + 7, 0 }));
            Assert.That(hums[0].Position, Is.EqualTo(feet + new Vec3(2.0, 0.0, 0.0)), "loose: where it lies");
            Assert.That(hums[1].Position, Is.EqualTo(layout.BonusSpots[0].Point), "at its spot");
            Assert.That(BonusSeeker.Sought(snapshot, layout, 0), Is.EqualTo(0), "the loose one beside it sought");
            List<(int Kind, Vec3? At, int Piece, bool Afloat)> lying = LooseView.Lying(snapshot, new[] { (1, 1), (1, -1) }, new[] { (2, new Vec3(1.0, 1.0, 1.0), true) }, layout);
            Assert.That(lying[0], Is.EqualTo((0, (Vec3?)(feet + new Vec3(2.0, 0.0, 0.0)), 0, false)), "under its own piece");
            Assert.That(lying[1], Is.EqualTo((0, (Vec3?)layout.BonusSpots[0].Point, LooseView.Along, false)), "under the piece its spot lies along");
            Assert.That(lying[2], Is.EqualTo((1, (Vec3?)layout.BonusSpots[1].Point, LooseView.Along, false)), "staged at a spot");
            Assert.That(lying[3].At, Is.Null, "staged at a spot she has not: not drawn");
            Assert.That(lying[4], Is.EqualTo((2, (Vec3?)new Vec3(1.0, 1.0, 1.0), LooseView.Along, true)), "staged afloat");
        }

        [Test]
        public void TheFinderSeeksOnTheFloorUnderfootOnly()
        {
            Vec3 feet = new Vec3(10.0, 4.0, 1.0);
            Assert.That(BonusSeeker.OnItsFloor(feet, Vec3.Up, new Vec3(14.0, 4.0, -2.0)), Is.True, "beside it");
            Assert.That(BonusSeeker.OnItsFloor(feet, Vec3.Up, new Vec3(10.5, 4.9, 1.0)), Is.True, "a jump up");
            Assert.That(BonusSeeker.OnItsFloor(feet, Vec3.Up, new Vec3(10.0, 4.5, 1.0)), Is.True, "a step up in the same room");
            Assert.That(BonusSeeker.OnItsFloor(feet, Vec3.Up, new Vec3(10.0, 6.6, 1.0)), Is.False, "the deck over it");
            Assert.That(BonusSeeker.OnItsFloor(feet, Vec3.Up, new Vec3(10.0, 1.4, 1.0)), Is.False, "the deck under it");

            // On her side, her starboard wall is the floor: up is across her.
            Vec3 across = Faces.ToShip((int)Faces.Up.Starboard) * Vec3.Up;
            Assert.That(System.Math.Abs(across.Y), Is.LessThan(1e-9), "on her side her up lies across her");
            Vec3 wall = feet + (across * 0.2) + new Vec3(0.0, 3.0, 0.0);
            Assert.That(BonusSeeker.OnItsFloor(feet, across, wall), Is.True, "on the wall she lies on, however far up her deck");
            Assert.That(BonusSeeker.OnItsFloor(feet, across, feet + (across * 2.6)), Is.False, "on the wall over it");
        }

        [Test]
        public void EverySoundTheBankNamesIsAFileOfTheGame()
        {
            string audio = Path.Combine(UnityEngine.Application.dataPath, "Audio");
            foreach (string named in SoundBank.AllFiles())
            {
                bool found = File.Exists(Path.Combine(audio, named + ".wav")) || File.Exists(Path.Combine(audio, named + ".ogg"));
                Assert.That(found, Is.True, named);
            }
        }

        [TestCase("music/sailors_chant", UnityEngine.AudioClipLoadType.Streaming)]
        [TestCase("music/iridescent_deep", UnityEngine.AudioClipLoadType.Streaming)]
        [TestCase("beds/sea", UnityEngine.AudioClipLoadType.CompressedInMemory)]
        [TestCase("beds/wind", UnityEngine.AudioClipLoadType.CompressedInMemory)]
        [TestCase("beds/rush", UnityEngine.AudioClipLoadType.CompressedInMemory)]
        public void HerLongSoundsAreDecodedAsTheyPlay(string named, UnityEngine.AudioClipLoadType loaded)
        {
            string path = "Assets/Audio/" + named + ".ogg";
            UnityEditor.AudioImporter? importer = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.AudioImporter;
            Assert.That(importer, Is.Not.Null, path);
            Assert.That(importer!.defaultSampleSettings.loadType, Is.EqualTo(loaded), path);
        }

        [Test]
        public void APlayedMatchIsHeard()
        {
            string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchConfig config = new MatchChoices { Ship = "trawler", Fast = true }.WithSeed("7").Config(rules)!;
            MatchRunner runner = new MatchRunner(
                MatchSim.Create(config),
                BotInputSource.Fill(config, BotProfile.ForTier(config.DataRoot, config.BotTier)!));
            CuePlanner planner = new CuePlanner(config, runner.Sim.Surfaces, runner.Sim.Schedule, -1);
            Dictionary<AudioCue.CueKind, int> heard = new Dictionary<AudioCue.CueKind, int>();
            int splashes = 0;
            int entered = 0;
            while (!runner.IsOver() && runner.Tick() < 120 * Ticks.Rate)
            {
                Dictionary<string, object> before = runner.Snapshot;
                List<SimEvent> events = runner.Step();
                foreach (SimEvent simEvent in events)
                {
                    entered += simEvent.Kind == SimEvent.EventKind.EnteredWater ? 1 : 0;
                }

                foreach (AudioCue cue in planner.Plan(before, runner.Snapshot, events))
                {
                    heard.TryGetValue(cue.Kind, out int count);
                    heard[cue.Kind] = count + 1;
                    splashes += cue.Kind == AudioCue.CueKind.Splash && cue.Seat >= 0 && cue.Gain == 1.0 ? 1 : 0;
                    Assert.That(cue.Positional, Is.True, "with no seat listening, every sound of the world is from a place: " + cue);
                }
            }

            string told = string.Join(", ", heard);
            UnityEngine.Debug.Log("sound: " + told);
            Assert.That(heard.ContainsKey(AudioCue.CueKind.Footstep), Is.True, "bots walk: " + told);
            Assert.That(heard.ContainsKey(AudioCue.CueKind.Grunt), Is.True, "bots shove: " + told);
            Assert.That(heard.ContainsKey(AudioCue.CueKind.Creak), Is.True, "she strains as she sinks: " + told);
            Assert.That(heard.ContainsKey(AudioCue.CueKind.Holed), Is.True, "the iceberg is heard: " + told);
            Assert.That(splashes, Is.GreaterThanOrEqualTo(entered), "each going into the sea splashes: " + told);
        }
    }
}
