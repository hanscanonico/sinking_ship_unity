using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The next blank-seed match drawn and baked ahead (NextMatch, the Godot game's NextMatch):
    /// kept while the choices sink alike, dropped when they do not, taken once by a blank seed's
    /// Play, and the match played on it the very match its seed and choices make; and the held
    /// countdown's numbers (BakeHold).
    /// </summary>
    public class NextMatchTests
    {
        private static readonly string Data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"));
        private MatchRules _rules = null!;
        private int _drawn;

        [SetUp]
        public void LoadRules()
        {
            _rules = MatchRules.Load(Data);
            _drawn = 0;
        }

        private string Seed()
        {
            _drawn++;
            return (40 + _drawn).ToString();
        }

        [Test]
        public void ChoicesThatSinkAlikeKeepTheSinkingAheadAndOthersDropIt()
        {
            NextMatch next = new NextMatch();
            next.Aim(new MatchChoices { Ship = "trawler", Seats = 4 }, _rules, Data, Seed);
            NextMatch.Sinking? first = next.Ahead;
            Assert.That(first, Is.Not.Null);
            next.Aim(new MatchChoices { Ship = "trawler", Seats = 6, Goal = MatchChoices.Survival, Bonuses = false }, _rules, Data, Seed);
            Assert.That(next.Ahead, Is.SameAs(first), "seats, goal and bonuses never touch her sinking");
            next.Aim(new MatchChoices { Ship = "trawler", Fast = true }, _rules, Data, Seed);
            Assert.That(next.Ahead, Is.Not.SameAs(first), "another pace is another sinking");
            Assert.That(first!.Done.Wait(120000), Is.True);
            Assert.That(_drawn, Is.EqualTo(2), "a seed drawn for each sinking drawn ahead");
            next.Drop();
        }

        [Test]
        public void ABlankSeedTakesTheSinkingAheadOnceAndATypedOneNever()
        {
            NextMatch next = new NextMatch();
            next.Aim(new MatchChoices { Ship = "trawler" }, _rules, Data, Seed);
            Assert.That(next.Take(new MatchChoices { Ship = "trawler" }.WithSeed("7"), _rules, Data, Seed), Is.Null, "a typed seed plays its own");
            NextMatch.Sinking? ahead = next.Ahead;
            NextMatch.Sinking? taken = next.Take(new MatchChoices { Ship = "trawler", Seats = 5 }, _rules, Data, Seed);
            Assert.That(taken, Is.SameAs(ahead));
            Assert.That(taken!.Choices.SeedText, Is.EqualTo("41"));
            Assert.That(next.Ahead, Is.Null, "taken, the next match draws a seed of its own");
            next.Aim(new MatchChoices { Ship = "trawler" }, _rules, Data, Seed);
            Assert.That(next.Ahead!.Choices.SeedText, Is.EqualTo("42"), "a blank seed is never played twice");
            next.Drop();
            Assert.That(taken.Done.Wait(120000), Is.True);
        }

        [Test]
        public void ChoicesWithAProblemDrawNothing()
        {
            NextMatch next = new NextMatch();
            next.Aim(new MatchChoices { Ship = "no_such_ship" }, _rules, Data, Seed);
            Assert.That(next.Ahead, Is.Null);
            Assert.That(next.Take(new MatchChoices { Ship = "no_such_ship" }, _rules, Data, Seed), Is.Null);
            Assert.That(_drawn, Is.EqualTo(0));
        }

        [Test]
        public void TheMatchPlayedOnTheSinkingAheadIsTheMatchItsChoicesMake()
        {
            NextMatch next = new NextMatch();
            next.Aim(new MatchChoices { Ship = "trawler", Seats = 4 }, _rules, Data, Seed);
            MatchChoices played = new MatchChoices { Ship = "trawler", Seats = 6, Goal = MatchChoices.Survival };
            NextMatch.Sinking taken = next.Take(played, _rules, Data, Seed)!;
            Assert.That(taken.Done.Wait(120000), Is.True, "baked within two minutes");
            Assert.That(taken.Done.Result, Is.True);
            Assert.That(taken.Progress(), Is.EqualTo(1.0));
            MatchChoices seeded = played.WithSeed(taken.Choices.SeedText);
            (MatchConfig config, MatchSim sim) = taken.Made(seeded);
            Assert.That(config.SameSinking(taken.Config), Is.True, "her very sinking, not baked again");
            MatchSim here = MatchSim.Create(seeded.Config(MatchRules.Load(Data))!);
            Assert.That(config.Seats, Is.EqualTo(6));
            Assert.That(sim.Schedule.EndTick(), Is.EqualTo(here.Schedule.EndTick()), "the same sinking");
            Assert.That(SnapshotDigest.Quantized(sim.Snapshot()), Is.EqualTo(SnapshotDigest.Quantized(here.Snapshot())), "the same match");
        }

        [Test]
        public void TheHoldShowsPastItsGraceItsFirstNumberAndItsBar()
        {
            Assert.That(BakeHold.Due(-1f), Is.False, "no bake");
            Assert.That(BakeHold.Due(BakeHold.GraceSeconds * 0.5f), Is.False, "a quick bake never flickers it up");
            Assert.That(BakeHold.Due(BakeHold.GraceSeconds), Is.True);
            Assert.That(BakeHold.Number(10.0), Is.EqualTo("10"));
            Assert.That(BakeHold.Number(9.2), Is.EqualTo("10"));
            Assert.That(BakeHold.Filled(0.5), Is.EqualTo(BakeHold.BarWidth * 0.5f));
            Assert.That(BakeHold.Filled(3.0), Is.EqualTo(BakeHold.BarWidth));
        }
    }
}
