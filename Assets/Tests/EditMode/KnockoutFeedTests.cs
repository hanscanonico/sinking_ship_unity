using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Tests
{
    /// <summary>The knockout feed's lines (FeedText) and their standing (KnockoutFeed): the Godot game's test_knockout_feed.</summary>
    public class KnockoutFeedTests
    {
        private static readonly string[] Names = { "You", "Bot 1", "Bot 2", "Bot 3" };
        private static readonly string[] Named = { "Ann", "Bob", "Bea", "Di" };
        private const PlayerState.Cause Cold = PlayerState.Cause.Cold;

        [Test]
        public void ALineNamesTheShoverAndTheShoved()
        {
            Assert.That(FeedText.Out(Names, 3, 2, 0, Cold, false), Is.EqualTo("Bot 2 shoved Bot 3 into the sea"));
            Assert.That(FeedText.Out(Names, 3, -1, 0, Cold, false), Is.EqualTo("Bot 3 went into the sea"));
            Assert.That(FeedText.Out(Names, 3, 0, 0, Cold, false), Is.EqualTo("You shoved Bot 3 into the sea"));
            Assert.That(FeedText.Out(Names, 0, 1, 0, Cold, false), Is.EqualTo("Bot 1 shoved you into the sea"));
            Assert.That(FeedText.Out(Names, 0, -1, 0, Cold, false), Is.EqualTo("You went into the sea"));
        }

        [Test]
        public void YouIsTheOwnSeatWhateverItsName()
        {
            Assert.That(FeedText.Out(Named, 0, 2, 2, Cold, false), Is.EqualTo("You shoved Ann into the sea"));
            Assert.That(FeedText.Out(Named, 2, 1, 2, Cold, false), Is.EqualTo("Bob shoved you into the sea"));
            Assert.That(FeedText.Out(Named, 2, -1, 2, Cold, false), Is.EqualTo("You went into the sea"));
            Assert.That(FeedText.Out(Named, 2, 1, -1, Cold, false), Is.EqualTo("Bob shoved Bea into the sea"), "a watcher has no own seat");
        }

        [Test]
        public void ASeatOutWithHerWentDownWithHer()
        {
            Assert.That(FeedText.Out(Names, 0, -1, 0, PlayerState.Cause.WithHer, false), Is.EqualTo("You went down with her"));
            Assert.That(FeedText.Out(Names, 3, 1, 0, PlayerState.Cause.WithHer, false), Is.EqualTo("Bot 3 went down with her"), "whoever shoved it last");
        }

        [Test]
        public void ASeatOutAboardIsTheColds()
        {
            Assert.That(FeedText.Out(Names, 0, -1, 0, Cold, true), Is.EqualTo("The cold got you"));
            Assert.That(FeedText.Out(Names, 1, -1, 0, Cold, true), Is.EqualTo("The cold got Bot 1"));
            Assert.That(FeedText.Out(Names, 0, -1, 0, Cold, false), Is.EqualTo("You went into the sea"));
            Assert.That(FeedText.Out(Names, 0, 1, 0, Cold, true), Is.EqualTo("Bot 1 shoved you into the sea"), "a shove keeps its credit");
        }

        [Test]
        public void ASeatOutOfBreathDrowned()
        {
            foreach (bool aboard in new[] { false, true })
            {
                Assert.That(FeedText.Out(Names, 0, -1, 0, PlayerState.Cause.Drowned, aboard), Is.EqualTo("You drowned"));
                Assert.That(FeedText.Out(Names, 1, -1, 0, PlayerState.Cause.Drowned, aboard), Is.EqualTo("Bot 1 drowned"));
            }

            Assert.That(FeedText.Out(Names, 1, 2, 0, PlayerState.Cause.Drowned, false), Is.EqualTo("Bot 2 shoved Bot 1 into the sea"), "a shove keeps its credit");
        }

        [Test]
        public void ABonusNamesItsKindAndItsRoomOrWhoTookIt()
        {
            BonusKind kind = new BonusKind { Title = "Double life", Mark = new Vec4(0.2, 0.4, 1.0, 1.0) };
            Assert.That(FeedText.Came(kind, "engine_room"), Is.EqualTo("Double life: Engine Room"));
            Assert.That(FeedText.Taken(Names, 0, 0, kind), Is.EqualTo("You took Double life"));
            Assert.That(FeedText.Taken(Named, 3, 0, kind), Is.EqualTo("Di took Double life"));
            Color ink = KnockoutFeed.Ink(kind);
            Assert.That(ink.b, Is.EqualTo(1f).Within(1e-6));
            Assert.That(ink.r, Is.EqualTo(0.2f + (0.8f * KnockoutFeed.InkLighter)).Within(1e-6), "its mark, lightened");
        }

        [Test]
        public void LinesStandFourAtMostAndFadeAndGo()
        {
            VisualElement box = new VisualElement();
            KnockoutFeed feed = new KnockoutFeed(box);
            Dictionary<string, object> snapshot = new Dictionary<string, object>();
            feed.Add(snapshot, new List<SimEvent> { Out(2, 1) });
            Assert.That(box.childCount, Is.EqualTo(0), "nothing before a match is set up");

            feed.Setup(Names, 0, null);
            feed.Add(snapshot, new List<SimEvent> { Out(2, 1), new SimEvent(SimEvent.EventKind.Landed, 10, 3) });
            Assert.That(Lines(box), Is.EqualTo(new[] { "Bot 1 shoved Bot 2 into the sea" }), "from SeatOut only");
            feed.Add(snapshot, new List<SimEvent> { Out(3, -1), Out(1, 0), Out(0, 3), Out(2, -1) });
            Assert.That(Lines(box), Is.EqualTo(new[] { "Bot 3 went into the sea", "You shoved Bot 1 into the sea", "Bot 3 shoved you into the sea", "Bot 2 went into the sea" }), "the newest at the bottom, four at most");

            feed.Tick(KnockoutFeed.LineSeconds - 0.5f);
            Assert.That(box.childCount, Is.EqualTo(4), "standing still");
            Assert.That(box[0].style.opacity.value, Is.EqualTo(0.5f).Within(1e-4), "fading over its last second");
            feed.Tick(0.6f);
            Assert.That(box.childCount, Is.EqualTo(0), "gone once it has stood its time");

            feed.Add(snapshot, new List<SimEvent> { Out(3, -1) });
            feed.Setup(Names, 0, null);
            Assert.That(box.childCount, Is.EqualTo(0), "a new match clears it");
        }

        private static SimEvent Out(int seat, int credit)
        {
            return new SimEvent(SimEvent.EventKind.SeatOut, 100, seat) { Credit = credit, Cause = PlayerState.Cause.Cold };
        }

        private static string[] Lines(VisualElement box)
        {
            List<string> lines = new List<string>();
            foreach (VisualElement line in box.Children())
            {
                lines.Add(((Label)line).text);
            }

            return lines.ToArray();
        }
    }
}
