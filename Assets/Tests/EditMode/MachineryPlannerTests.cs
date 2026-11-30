using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her machinery and funnel as she sinks (MachineryPlanner): her engine room's vents stand
    /// in the open over it, and the default sinking steams up out of them and belches soot from
    /// her funnel while it stands.
    /// </summary>
    public class MachineryPlannerTests
    {
        private static MatchSim Sim()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
        }

        [Test]
        public void HerMachineryBreathesUpThroughHerDecks()
        {
            MatchSim sim = Sim();
            MachineryPlanner planner = new MachineryPlanner(sim.Config.Ship, sim.Schedule);
            Assert.That(planner.Rooms, Is.GreaterThan(0), "the steamer has machinery rooms");
            Assert.That(planner.Funnel, Is.Not.Null, "and a funnel");
            int vents = 0;
            for (int room = 0; room < planner.Rooms; room++)
            {
                vents += planner.VentsOf(room).Count;
            }

            Assert.That(vents, Is.GreaterThan(0), "with skylights over them");
        }

        [Test]
        public void HerSinkingSteamsAndBelches()
        {
            MatchSim sim = Sim();
            MachineryPlanner planner = new MachineryPlanner(sim.Config.Ship, sim.Schedule);
            int plunge = sim.Schedule.PlungeTick();
            int steams = 0;
            int belches = 0;
            List<FxCue> cues = new List<FxCue>();
            for (int tick = 1; tick <= sim.Schedule.EndTick(); tick++)
            {
                if (!SinkingFx.Whole(sim.Schedule.PoseAt(tick)))
                {
                    break;
                }

                List<SimEvent> events = new List<SimEvent>();
                if (tick == plunge)
                {
                    events.Add(new SimEvent(SimEvent.EventKind.PlungeBegan, tick, -1));
                }

                cues.Clear();
                planner.Plan(tick - 1, tick, events, cues);
                foreach (FxCue cue in cues)
                {
                    Assert.That(cue.Strength, Is.InRange(0.0, 1.0), cue.Describe());
                    if (cue.What == FxCue.Kind.Steam)
                    {
                        steams++;
                        Assert.That(cue.Seconds, Is.GreaterThan(0.0));
                    }

                    belches += cue.What == FxCue.Kind.Belch ? 1 : 0;
                }
            }

            Assert.That(steams, Is.GreaterThan(0), "steam as the sea reaches her machinery");
            Assert.That(belches, Is.GreaterThan(0), "soot from her funnel as she goes");
        }
    }
}
