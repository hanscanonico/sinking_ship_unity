using System.Collections.Generic;
using System.IO;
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
        public void ALooseBonusIsKnockedLooseOrDroppedByWhomever()
        {
            BonusKind kind = new BonusKind { Title = "Double life" };
            Assert.That(FeedText.CameLoose(kind), Is.EqualTo("Double life is up for grabs"));
            Assert.That(FeedText.KnockedLoose(Names, 0, 3, 0, kind), Is.EqualTo("Bot 3 knocked Double life loose from you"));
            Assert.That(FeedText.KnockedLoose(Names, 2, 0, 0, kind), Is.EqualTo("You knocked Double life loose from Bot 2"));
            Assert.That(FeedText.KnockedLoose(Named, 2, 3, 0, kind), Is.EqualTo("Di knocked Double life loose from Bea"));
            Assert.That(FeedText.Dropped(Names, 0, 0, kind), Is.EqualTo("You dropped Double life"));
            Assert.That(FeedText.Dropped(Named, 1, 0, kind), Is.EqualTo("Bob dropped Double life"));
        }

        /// <summary>
        /// Lines about a bonus taken or knocked loose are posted only where the own seat is in them
        /// (the Rust game's ADR 0113): the same bonus passing between two bots says nothing; one
        /// come loose, and one dropped, is said.
        /// </summary>
        [Test]
        public void BonusLinesTakenOrKnockedLooseAreTheOwnSeatsAlone()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchSim sim = MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
            string title = sim.Config.BonusRules!.Kinds[0].Title;
            VisualElement box = new VisualElement();
            KnockoutFeed feed = new KnockoutFeed(box);
            feed.Setup(Names, 0, sim);
            Dictionary<string, object> snapshot = sim.Snapshot();
            feed.Add(snapshot, new List<SimEvent> { SimEvent.BonusKnockedLoose(100, 2, 0, 3), SimEvent.BonusTaken(100, 3, 0, -1), SimEvent.BonusKnockedLoose(100, 3, 0, 2), SimEvent.BonusTaken(100, 2, 0, -1) });
            Assert.That(Lines(box), Is.Empty, "between bots, nothing");
            feed.Add(snapshot, new List<SimEvent> { SimEvent.BonusTaken(100, 0, 0, -1), SimEvent.BonusKnockedLoose(100, 0, 0, 3), SimEvent.BonusKnockedLoose(100, 2, 0, 0), SimEvent.BonusCame(100, 0, -1) });
            Assert.That(
                Lines(box),
                Is.EqualTo(new[]
                {
                    "You took " + title,
                    "Bot 3 knocked " + title + " loose from you",
                    "You knocked " + title + " loose from Bot 2",
                    title + " is up for grabs",
                }));
            feed.Add(snapshot, new List<SimEvent> { SimEvent.BonusDropped(100, 3, 0) });
            Assert.That(Lines(box)[3], Is.EqualTo("Bot 3 dropped " + title), "a drop is said whoever drops it");
        }

        /// <summary>
        /// A slide tackle, a brace kick and an undertow's pull (the Rust game's ADRs 0109, 0112)
        /// are said only where the own seat is in them, inked in the colour of the kind giving
        /// the power.
        /// </summary>
        [Test]
        public void ATackleAKickAndAPullAreSaidWhereTheOwnSeatIsInThem()
        {
            Assert.That(FeedText.Tackled(Names, 0, 2, 0), Is.EqualTo("Bot 2 slide-tackled you"));
            Assert.That(FeedText.Tackled(Names, 1, 0, 0), Is.EqualTo("You slide-tackled Bot 1"));
            Assert.That(FeedText.Tackled(Names, 1, 3, 0), Is.EqualTo("Bot 3 slide-tackled Bot 1"));
            Assert.That(FeedText.Kicked(Names, 0, 2, 0), Is.EqualTo("You kicked Bot 2"));
            Assert.That(FeedText.Kicked(Names, 3, 0, 0), Is.EqualTo("Bot 3 kicked you"));
            Assert.That(FeedText.Kicked(Names, 3, 1, 0), Is.EqualTo("Bot 3 kicked Bot 1"));
            Assert.That(FeedText.PulledIn(Names, 0, 1, 0), Is.EqualTo("Bot 1 dragged you toward the sea"));
            Assert.That(FeedText.PulledIn(Names, 2, 0, 0), Is.EqualTo("You dragged Bot 2 toward the sea"));

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            MatchSim sim = MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
            VisualElement box = new VisualElement();
            KnockoutFeed feed = new KnockoutFeed(box);
            feed.Setup(Names, 0, sim);
            SimEvent Power(SimEvent.EventKind kind, int seat, int target)
            {
                SimEvent made = new SimEvent(kind, 10, seat);
                made.Target = target;
                return made;
            }

            feed.Add(sim.Snapshot(), new List<SimEvent>
            {
                Power(SimEvent.EventKind.Tackled, 1, 2),
                Power(SimEvent.EventKind.Kicked, 3, 1),
                Power(SimEvent.EventKind.Tackled, 0, 3),
                Power(SimEvent.EventKind.PulledIn, 2, 0),
                Power(SimEvent.EventKind.Kicked, 2, 0),
            });
            Assert.That(
                Lines(box),
                Is.EqualTo(new[] { "Bot 3 slide-tackled you", "You dragged Bot 2 toward the sea", "Bot 2 kicked you" }),
                "only those the own seat is in");
            List<BonusKind> kinds = sim.Config.BonusRules!.Kinds;
            List<VisualElement> posted = new List<VisualElement>(box.Children());
            Assert.That(posted[0].style.color.value, Is.EqualTo(KnockoutFeed.Ink(kinds.Find(kind => kind.GivesTackle()))));
            Assert.That(posted[1].style.color.value, Is.EqualTo(KnockoutFeed.Ink(kinds.Find(kind => kind.GivesUndertow()))));
            Assert.That(posted[2].style.color.value, Is.EqualTo(KnockoutFeed.Ink(kinds.Find(kind => kind.GivesKick()))));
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
