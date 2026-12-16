using System;
using NUnit.Framework;
using SinkingShip.Match;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_survival_transcript.gd, test for test. A
    /// survival match, as every match is, told as `make match` tells it (#62): seed 1, eight
    /// bots, struck by the fast explicit hit and played on the fast clock — what
    ///   make match SEED=1 HIT=fast FAST=1
    /// prints. Its transcript is recorded once for every platform, as the golden match is
    /// (R6, Goldens): sim/Core.Tests/Golden/survival_1_8.txt, written by `make goldens`. It
    /// is the match a Windows and a Linux build parted on (issue #24).
    /// The Godot game's match is served by a host with nobody connected; here the one loop
    /// steps it (RunMatch.BotsOnly).
    /// </summary>
    [Category("Matches")]
    public class SurvivalTranscriptTests
    {
        private static readonly string[] Args = { "--seed=1", "--hit=fast", "--fast" };

        /// <summary>`make match`'s STOP (MatchArgs).</summary>
        private const int MaxTicks = 900 * Ticks.Rate;

        /// <summary>The win as told, watched over the match the transcript tells (WinWatch).</summary>
        private static readonly WinWatch Watched = new WinWatch();

        private static readonly Lazy<string> Told = new Lazy<string>(
            () =>
            {
                MatchArgs args = MatchArgs.Parse(Args);
                args.Choices.Fixtures = TestData.FixtureRoot;
                MatchChoices chosen = RunMatch.Choices(args);
                MatchConfig config = chosen.Config(TestData.MatchRules())!;
                MatchRunner runner = RunMatch.BotsOnly(config);
                string told = RunMatch.Transcript(runner, MaxTicks, beforeStep: Watched.Watch);
                Watched.Watch(runner);
                return told;
            });

        /// <summary>
        /// The match is won the tick one seat is left, and the result told then is the result at
        /// its end: play goes on past the win and changes nothing (the Rust game's ADR 0107).
        /// </summary>
        [Test]
        public void TheResultToldAtTheWinIsTheResultAtTheEnd()
        {
            Assert.That(Told.Value, Does.Contain(" · played on to "));
            Assert.That(Watched.WonAt, Is.GreaterThan(0), "it is won");
            Assert.That(Watched.PlayedOn, Is.True, "and played on");
            Assert.That(Watched.Findings, Is.Empty);
        }

        [Test]
        public void TheSurvivalTranscriptSaysWhoWasInAtThePlunge()
        {
            string[] lines = Told.Value.Split('\n');
            Assert.That(lines[0], Does.StartWith("hit "), "it says its hit first: no goal, there is only the one");
            string[] plunge = Array.FindAll(lines, line => line.Contains("at the plunge"));
            Assert.That(plunge.Length, Is.EqualTo(1), "and how many seats were in at the plunge");
            string[] outs = Array.FindAll(lines, line => line.Contains(" seat ") && line.Contains(" out · "));

            // A winner may outlive her: a lone seat plays on until her sinking is over, and one
            // still in then goes out with no place told.
            string winner = Array.Find(lines, line => line.StartsWith("winner seat ", StringComparison.Ordinal))!;
            string seat = winner.Split(' ')[2];
            bool outlived = !Array.Exists(outs, line => line.Contains(" seat " + seat + " out · "));
            Assert.That(outs.Length + (outlived ? 1 : 0), Is.EqualTo(8), "every seat but a winner who outlives her goes out with its place");
        }

        // Brains: the CI job with room for a second whole match (CLAUDE.md, Commands).
        [Test]
        [Category("Golden")]
        [Category("Brains")]
        public void TheSurvivalTranscriptForThisPlatform()
        {
            Goldens.Check("survival_1_8", Told.Value, "survival transcript");
        }
    }
}
