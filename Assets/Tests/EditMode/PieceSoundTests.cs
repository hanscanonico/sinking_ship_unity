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
    /// What CuePlanner hears once her hull parts and as the sea crosses her decks: the freighter
    /// on a seed that parts her, and the trawler, whose decks go under — the sinking alone
    /// stepped tick by tick, no seat aboard, so every cue is hers. Each cue is on the piece of
    /// her it happens on; her water is heard on her pieces; her breaking is heard from where
    /// she breaks; and an open deck floods out loud as the sea comes over it.
    /// </summary>
    public class PieceSoundTests
    {
        private static MatchConfig Config(string ship, string seed, bool fast)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return new MatchChoices { Ship = ship, Fast = fast }.WithSeed(seed).Config(rules)!;
        }

        private static Dictionary<string, object> Snapshot(int tick)
        {
            return new Dictionary<string, object>
            {
                ["tick"] = tick,
                ["phase"] = (int)MatchState.MatchPhase.Live,
                ["seats"] = new List<Dictionary<string, object>>(),
                ["props"] = new List<Dictionary<string, object>>(),
                ["bonuses"] = new List<Dictionary<string, object>>(),
            };
        }

        /// <summary>Every cue her sinking makes from one tick to another, each with the pose of its tick and the events of that tick.</summary>
        private static List<(AudioCue Cue, ShipPose Pose)> Heard(MatchConfig config, MatchSim sim, int from, int to, List<SimEvent>? told = null)
        {
            CuePlanner planner = new CuePlanner(config, sim.Surfaces, sim.Schedule, -1);
            List<(AudioCue, ShipPose)> heard = new List<(AudioCue, ShipPose)>();
            Dictionary<string, object> before = Snapshot(from);
            for (int tick = from + 1; tick <= to; tick++)
            {
                Dictionary<string, object> now = Snapshot(tick);
                List<SimEvent> events = sim.Schedule.EventsAt(tick);
                told?.AddRange(events);
                ShipPose pose = sim.Schedule.PoseAt(tick);
                foreach (AudioCue cue in planner.Plan(before, now, events))
                {
                    heard.Add((cue, pose));
                }

                before = now;
            }

            return heard;
        }

        private static int FirstTick(SinkSchedule schedule, SimEvent.EventKind kind)
        {
            for (int tick = schedule.HitTick(); tick <= schedule.EndTick(); tick++)
            {
                foreach (SimEvent simEvent in schedule.EventsAt(tick))
                {
                    if (simEvent.Kind == kind)
                    {
                        return tick;
                    }
                }
            }

            return -1;
        }

        [Test]
        public void HerHullIsHeardBreakingWhereSheBreaks()
        {
            MatchConfig config = Config("freighter", "1656700529", false);
            MatchSim sim = MatchSim.Create(config);
            SinkSchedule schedule = sim.Schedule;
            int hinging = FirstTick(schedule, SimEvent.EventKind.HullHinging);
            int parted = FirstTick(schedule, SimEvent.EventKind.HullParted);
            Assert.That(hinging, Is.GreaterThan(0), "her seed hinges her");
            Assert.That(parted, Is.GreaterThan(hinging), "and parts her");
            ShipPose after = schedule.PoseAt(parted + Ticks.Rate);
            int fore = after.Standing[after.Standing.Length - 1];
            double cut = schedule.SpanOf(fore).X;

            List<(AudioCue Cue, ShipPose Pose)> atHinge = Heard(config, sim, hinging - 1, hinging);
            Assert.That(atHinge.Exists(heard => heard.Cue.Kind == AudioCue.CueKind.Groan && heard.Cue.Heavy && heard.Cue.Position.X == cut),
                Is.True, "a heavy groan from under the hinge: " + string.Join("; ", atHinge.ConvertAll(heard => heard.Cue.ToString())));

            List<(AudioCue Cue, ShipPose Pose)> atPart = Heard(config, sim, parted - 1, parted);
            AudioCue? tearing = atPart.Find(heard => heard.Cue.Kind == AudioCue.CueKind.Collapse).Cue;
            Assert.That(tearing, Is.Not.Null, "her parting tears: " + string.Join("; ", atPart.ConvertAll(heard => heard.Cue.ToString())));
            Assert.That(tearing!.Position.X, Is.EqualTo(cut), "where she parts");
            Assert.That(tearing.Gain, Is.EqualTo(1.0), "at full");
            Assert.That(tearing.Position.Y, Is.GreaterThan(atPart.Find(heard => heard.Cue.Kind == AudioCue.CueKind.Groan).Cue.Position.Y), "the tearing through her decks, the groan from her keel");
            Assert.That(atPart.Exists(heard => heard.Cue.Kind == AudioCue.CueKind.Groan && heard.Cue.Heavy && heard.Cue.Position.X == cut), Is.True, "and a heavy groan under it");
        }

        [Test]
        public void OnceSheHasPartedEveryCueIsOnThePieceItHappensOn()
        {
            MatchConfig config = Config("freighter", "1656700529", false);
            MatchSim sim = MatchSim.Create(config);
            SinkSchedule schedule = sim.Schedule;
            int parted = FirstTick(schedule, SimEvent.EventKind.HullParted);
            int end = System.Math.Min(schedule.EndTick(), parted + (240 * Ticks.Rate));
            List<(AudioCue Cue, ShipPose Pose)> heard = Heard(config, sim, parted - Ticks.Rate, end);
            Dictionary<AudioCue.CueKind, int> broken = new Dictionary<AudioCue.CueKind, int>();
            HashSet<int> pieces = new HashSet<int>();
            foreach ((AudioCue cue, ShipPose pose) in heard)
            {
                if (SinkingFx.Whole(pose))
                {
                    Assert.That(cue.Piece, Is.EqualTo(0), "while she is whole, on the whole ship: " + cue);
                    continue;
                }

                Assert.That(System.Array.IndexOf(pose.Standing, cue.Piece), Is.Not.EqualTo(-1), "on a piece of her standing: " + cue);
                if (cue.Kind != AudioCue.CueKind.Creak && cue.Kind != AudioCue.CueKind.Groan)
                {
                    Assert.That(cue.Piece, Is.EqualTo(FxPieces.Along(pose.Standing, schedule, cue.Position.X)), "the one its point lies along: " + cue);
                }

                broken.TryGetValue(cue.Kind, out int count);
                broken[cue.Kind] = count + 1;
                pieces.Add(cue.Piece);
            }

            string told = string.Join(", ", broken);
            int before = Heard(config, sim, System.Math.Max(schedule.HitTick(), parted - (240 * Ticks.Rate)), parted)
                .FindAll(heard => heard.Cue.Kind == AudioCue.CueKind.Creak).Count;
            Debug.Log("parted: " + told + "; creaks in the four minutes before: " + before);
            Assert.That(broken.ContainsKey(AudioCue.CueKind.Flood), Is.True, "her pieces' water is heard: " + told);
            Assert.That(broken.ContainsKey(AudioCue.CueKind.Groan) || broken.ContainsKey(AudioCue.CueKind.Creak), Is.True, "her pieces strain: " + told);
            Assert.That(pieces.Count, Is.GreaterThan(1), "from more than one piece of her: " + string.Join(", ", pieces));
        }

        [Test]
        public void AnOpenDeckIsHeardAsTheSeaCrossesIt()
        {
            MatchConfig config = Config("trawler", "7", true);
            MatchSim sim = MatchSim.Create(config);
            SinkSchedule schedule = sim.Schedule;
            ShipLayout layout = config.Ship;
            CellMap map = new CellMap(layout.Structure!);
            Dictionary<Vec3, int> openDecks = new Dictionary<Vec3, int>();
            for (int platform = 0; platform < layout.Platforms.Count; platform++)
            {
                ShipPlatform deck = layout.Platforms[platform];
                Vec2 middle = deck.Area.GetCenter();
                Vec3 at = new Vec3(middle.X, deck.Height, middle.Y);
                if (map.CellAt(new Vec3(middle.X, deck.Height + CellMap.Dry, middle.Y)) == CellMap.None)
                {
                    openDecks[at] = platform;
                }
            }

            Assume.That(openDecks.Count, Is.GreaterThan(0), "the trawler has open decks");
            int end = schedule.GoneTick() > 0 ? schedule.GoneTick() : schedule.EndTick();
            List<(AudioCue Cue, ShipPose Pose)> heard = Heard(config, sim, schedule.HitTick(), end);
            Dictionary<int, int> floods = new Dictionary<int, int>();
            foreach ((AudioCue cue, ShipPose pose) in heard)
            {
                if (cue.Kind == AudioCue.CueKind.Flood && openDecks.TryGetValue(cue.Position, out int platform))
                {
                    floods.TryGetValue(platform, out int count);
                    floods[platform] = count + 1;
                    Assert.That(sim.Surfaces.Flooded(platform, pose), Is.True, "heard as the sea stands over its middle: " + layout.Platforms[platform].Name);
                }
            }

            Debug.Log("open decks flooding: " + string.Join(", ", floods));
            Assert.That(floods.Count, Is.GreaterThan(0), "an open deck is heard going under");
            foreach (KeyValuePair<int, int> flood in floods)
            {
                Assert.That(flood.Value, Is.LessThanOrEqualTo(2), "once as it comes, not on every wave over it: " + layout.Platforms[flood.Key].Name);
            }
        }
    }
}
