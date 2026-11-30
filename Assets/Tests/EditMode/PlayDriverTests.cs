using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>The play driver's command lines (PlayDriver.Words): a quoted phrase is one word.</summary>
    public class PlayDriverTests
    {
        [Test]
        public void AQuotedPhraseIsOneWord()
        {
            Assert.That(PlayDriver.Words("until text \"Seats left\" 300"), Is.EqualTo(new List<string> { "until", "text", "Seats left", "300" }));
            Assert.That(PlayDriver.Words("  tap   jump 4 "), Is.EqualTo(new List<string> { "tap", "jump", "4" }));
            Assert.That(PlayDriver.Words("click \"Play\""), Is.EqualTo(new List<string> { "click", "Play" }));
            Assert.That(PlayDriver.Words("click \"unclosed"), Is.EqualTo(new List<string> { "click", "unclosed" }));
        }

        [Test]
        public void NoDriverPlaysAtTheKeys()
        {
            Assert.That(PlayDriver.Active, Is.Null, "a session at the keys has no driver");
            Assert.That(MatchArguments.Parse(new[] { "game", "--play=drive" }).Play, Is.EqualTo("drive"));
            Assert.That(MatchArguments.Parse(new[] { "game" }).Play, Is.EqualTo(""));
        }
    }
}
