using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The eye's height over its feet as it is drawn (EyeDuck; the Rust game's view tests of its
    /// ADR 0079): eased in time toward where it wants to stand, alike at any frame rate, never
    /// over the room it has; and that room and wish, the sim's rule asked of a seat's entry.
    /// </summary>
    public sealed class EyeDuckTests
    {
        private const double Eye = EyeClearance.EyeHeight;

        /// <summary>A duck stepped so many frames over so many seconds toward a height it wants, with room to stand.</summary>
        private static double Stepped(EyeDuck duck, double wanted, double seconds, int frames)
        {
            double height = 0.0;
            for (int frame = 0; frame < frames; frame++)
            {
                height = duck.Step(0, Eye, wanted, seconds / frames);
            }

            return height;
        }

        /// <summary>A duck standing at a height.</summary>
        private static EyeDuck Standing(double height)
        {
            EyeDuck duck = new EyeDuck();
            duck.Step(0, Eye, height, 0.0);
            return duck;
        }

        [Test]
        public void TheEyeStartsWhereItWantsToStandAndEasesFromThere()
        {
            // A seat's first frame, however long it took: no ease from nowhere.
            EyeDuck duck = new EyeDuck();
            Assert.That(duck.Step(0, Eye, 1.4, 0.5), Is.EqualTo(1.4));

            // Up again: part of the way in a frame, nearly there in a second, never past.
            double frame = duck.Step(0, Eye, Eye, 1.0 / 60.0);
            Assert.That(frame, Is.GreaterThan(1.4).And.LessThan(1.45));
            double later = Stepped(duck, Eye, 1.0, 60);
            Assert.That(later, Is.GreaterThan(Eye - 1e-3).And.LessThanOrEqualTo(Eye));

            // Another seat's eyes: a cut, where that one wants to stand.
            Assert.That(duck.Step(3, Eye, 0.5, 1.0 / 60.0), Is.EqualTo(0.5));

            // Forgotten — a station, the free camera —: the next frame starts afresh.
            duck.Forget();
            Assert.That(duck.Step(3, Eye, Eye, 1.0 / 60.0), Is.EqualTo(Eye));
        }

        [Test]
        public void TheEyeEasesAlikeWhateverTheFrameRate()
        {
            foreach ((double from, double to) in new[] { (Eye, 1.4), (0.5, Eye) })
            {
                double slow = Stepped(Standing(from), to, 0.1, 3);
                double fast = Stepped(Standing(from), to, 0.1, 24);
                Assert.That(slow, Is.EqualTo(fast).Within(1e-9), from + " to " + to);

                // Most of the way in its time: down faster than up.
                double time = to < from ? EyeDuck.DuckTime : EyeDuck.RiseTime;
                double after = Stepped(Standing(from), to, time, 7);
                double share = (after - from) / (to - from);
                Assert.That(share, Is.EqualTo(1.0 - System.Math.Exp(-1.0)).Within(1e-9));
            }

            // A frame of no time, or of time gone backwards, moves nothing.
            Assert.That(Standing(1.6).Step(0, Eye, 1.4, 0.0), Is.EqualTo(1.6));
            Assert.That(Standing(1.6).Step(0, Eye, 1.4, -1.0), Is.EqualTo(1.6));
        }

        [Test]
        public void TheEyeIsNeverDrawnOverTheRoomItHas()
        {
            // Under a deck's edge between two frames, wanting to stand: down at once, no ease.
            EyeDuck duck = Standing(Eye);
            Assert.That(duck.Step(0, 1.45, Eye, 1.0 / 60.0), Is.EqualTo(1.45));

            // Out from under it: up eased, frame by frame, with no jump.
            double last = 1.45;
            for (int frame = 0; frame < 120; frame++)
            {
                double height = duck.Step(0, Eye, Eye, 1.0 / 60.0);
                Assert.That(height, Is.GreaterThanOrEqualTo(last));
                Assert.That(height - last, Is.LessThan(0.02));
                last = height;
            }

            Assert.That(last, Is.GreaterThan(Eye - 1e-3));

            // Wanting lower than it may stand (a crawler): to its room at once, eased down from it.
            Assert.That(duck.Step(0, 1.2, 0.5, 1.0 / 60.0), Is.EqualTo(1.2));
            double low = duck.Step(0, 1.2, 0.5, 1.0 / 60.0);
            Assert.That(low, Is.LessThan(1.2).And.GreaterThan(0.5));
        }

        /// <summary>A deck at 0 with a deck over it from x 0 to 5, its top 1.75 up: its underside 1.55 over the feet.</summary>
        private static Surfaces UnderALowDeck()
        {
            ShipLayout layout = new ShipLayout();
            layout.Freeboard = 3.0;
            layout.DeckThickness = 0.2;
            ShipPlatform deck = new ShipPlatform();
            deck.Area = new Rect2(-10.0, -6.0, 20.0, 12.0);
            ShipPlatform over = new ShipPlatform();
            over.Area = new Rect2(0.0, -6.0, 5.0, 12.0);
            over.Height = 1.75;
            over.Slab = true;
            layout.Platforms = new List<ShipPlatform> { deck, over };
            layout.Spawns = new List<Vec3> { Vec3.Zero };
            return new Surfaces(layout, IndexRules.LoadDefault(DataRoot()));
        }

        private static string DataRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"));

        private static Dictionary<string, object> Entry(PlayerState.PlayerBody body, Vec3 vel, int climb = 0, int hang = 0)
        {
            return new Dictionary<string, object>
            {
                ["out"] = body == PlayerState.PlayerBody.Out,
                ["state"] = (int)body,
                ["climb"] = climb,
                ["hang"] = hang,
                ["vel"] = vel,
            };
        }

        [Test]
        public void ASeatOnItsFeetUnderALowDeckMayStandOnlyUnderIt()
        {
            Surfaces here = UnderALowDeck();
            BrawlRules rules = BrawlRules.LoadDefault(DataRoot());
            EyeDuck duck = new EyeDuck();
            int deck = (int)Faces.Up.Deck;
            Dictionary<string, object> standing = Entry(PlayerState.PlayerBody.Grounded, Vec3.Zero);
            (double room, double wanted) = duck.Wanted(standing, 0, deck, new Vec3(1.0, 0.0, 0.0), here, rules);
            Assert.That(room, Is.EqualTo(1.55 - EyeClearance.Near - EyeClearance.DuckClear).Within(1e-9), "under the deck");
            Assert.That(wanted, Is.EqualTo(room));

            // In the open, standing: its whole height; walking at the deck's edge, lower for what it goes under.
            Assert.That(duck.Wanted(standing, 0, deck, new Vec3(-3.0, 0.0, 0.0), here, rules), Is.EqualTo((Eye, Eye)));
            Dictionary<string, object> walkingIn = Entry(PlayerState.PlayerBody.Grounded, new Vec3(4.0, 0.0, 0.0));
            (double openRoom, double openWanted) = duck.Wanted(walkingIn, 0, deck, new Vec3(-0.6, 0.0, 0.0), here, rules);
            Assert.That(openRoom, Is.EqualTo(Eye), "nothing over it yet");
            Assert.That(openWanted, Is.EqualTo(room).Within(1e-9), "but it walks in under the deck");

            // Off its feet, climbing or hanging: its whole height, wherever it is.
            foreach (Dictionary<string, object> entry in new[]
            {
                Entry(PlayerState.PlayerBody.Airborne, Vec3.Zero),
                Entry(PlayerState.PlayerBody.Swimming, Vec3.Zero),
                Entry(PlayerState.PlayerBody.Grounded, Vec3.Zero, climb: 5),
                Entry(PlayerState.PlayerBody.Grounded, Vec3.Zero, hang: 1),
            })
            {
                Assert.That(duck.Wanted(entry, 0, deck, new Vec3(1.0, 0.0, 0.0), here, rules), Is.EqualTo((Eye, Eye)));
            }
        }
    }
}
