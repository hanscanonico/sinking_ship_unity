using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>The credits as read (CreditsText): the asset register's Markdown as plain lines.</summary>
    public class CreditsTextTests
    {
        [Test]
        public void ALinkIsItsWordsAndItsAddress()
        {
            Assert.That(CreditsText.Plain("[Poly Haven](https://polyhaven.com) and `code`"), Is.EqualTo("Poly Haven (https://polyhaven.com) and code"));
        }

        [Test]
        public void ATableIsALineARowWithoutItsHeader()
        {
            List<KeyValuePair<CreditsText.Kind, string>> lines = CreditsText.From(
                "## Sounds\n\nCopied as it is\ninto the game.\n\n| File | Licence |\n| --- | --- |\n| `ship/horn` | CC0 1.0 |\n\n- one rule\n");
            Assert.That(lines, Is.EqualTo(new[]
            {
                new KeyValuePair<CreditsText.Kind, string>(CreditsText.Kind.Heading, "Sounds"),
                new KeyValuePair<CreditsText.Kind, string>(CreditsText.Kind.Paragraph, "Copied as it is into the game."),
                new KeyValuePair<CreditsText.Kind, string>(CreditsText.Kind.Row, "ship/horn · CC0 1.0"),
                new KeyValuePair<CreditsText.Kind, string>(CreditsText.Kind.Item, "one rule"),
            }));
        }

        [Test]
        public void TheRegisterReadsAsCredits()
        {
            string register = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "Art", "SOURCES.md"));
            List<KeyValuePair<CreditsText.Kind, string>> lines = CreditsText.From(register);
            Assert.That(lines.Exists(line => line.Key == CreditsText.Kind.Heading && line.Value == "Sounds"), Is.True);
            Assert.That(lines.Exists(line => line.Key == CreditsText.Kind.Row && line.Value.Contains("Kenney")), Is.True);
            Assert.That(lines.TrueForAll(line => !line.Value.Contains("](") && !line.Value.Contains("---")), Is.True);
        }
    }
}
