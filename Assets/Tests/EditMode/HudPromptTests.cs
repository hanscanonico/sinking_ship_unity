using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>The first-person HUD's place and prompts (HudText), held to the Godot game's words on the steamer.</summary>
    public class HudPromptTests
    {
        private static MatchRules Rules()
        {
            string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data"));
        }

        [Test]
        public void APlaceIsItsRoomElseItsDeck()
        {
            ShipLayout ship = Rules().Ship!;
            Assert.That(ship.Rooms, Is.Not.Empty);
            Assert.That(HudText.Place(ship, 0, -1), Is.EqualTo(ResultsText.Titled(ship.Rooms[0].Name)));
            Assert.That(HudText.Place(ship, -1, 0), Is.EqualTo(ResultsText.Titled(ship.Platforms[0].Name)));
            Assert.That(HudText.Place(ship, -1, -1), Is.Empty, "a stair or the air has no name");
        }

        [Test]
        public void ASeatOnHerSternIsSomewhereOnceSheBreaks()
        {
            MatchRules rules = Rules();
            ShipLayout ship = rules.Ship!;
            double step = rules.Rules!.StepHeight;
            ShipRoom room = ship.Rooms[0];
            Vec2 middle = room.Area.GetCenter();
            Dictionary<string, object> seat = new Dictionary<string, object>
            {
                { "seat", 0 }, { "piece", 1 }, { "pos", new Vec3(middle.X, room.FloorHeight, middle.Y) }, { "surface", -1 },
            };
            Dictionary<string, object> snapshot = new Dictionary<string, object> { { "up", new List<int> { (int)Faces.Up.Deck, (int)Faces.Up.Deck } } };
            RoomIndex rooms = new RoomIndex(ship);
            Assert.That(HudText.SeatPlace(ship, rooms, snapshot, seat, step), Is.EqualTo(ResultsText.Titled(room.Name)), "the piece aft of her break");

            snapshot["up"] = new List<int> { (int)Faces.Up.Deck, (int)Faces.Up.Starboard };
            Assert.That(HudText.SeatPlace(ship, rooms, snapshot, seat, step), Is.Empty, "but not while that piece lies on her side");
        }

        [Test]
        public void TheGrabPromptSaysWhatAPressWouldDo()
        {
            MatchRules rules = Rules();
            ShipLayout ship = rules.Ship!;
            Assert.That(ship.Props, Is.Not.Empty);
            Dictionary<string, object> snapshot = new Dictionary<string, object> { { "bonuses", new List<Dictionary<string, object>>() } };
            string kind = ship.Props[0].Kind.Replace('_', ' ');
            Assert.That(HudText.Grab(new GrabReach.Pressed { Prop = 0 }, snapshot, ship, rules.BonusRules), Is.EqualTo("G — grab the " + kind));
            Assert.That(HudText.Grab(new GrabReach.Pressed { LetGo = 0 }, snapshot, ship, rules.BonusRules), Is.EqualTo("G — let go of the " + kind));
            Assert.That(HudText.Grab(new GrabReach.Pressed(), snapshot, ship, rules.BonusRules), Is.Empty);
            Assert.That(HudText.Climb(), Is.EqualTo("Hold W to climb"), "a swimmer climbs out by pressing on, as the Godot game says it");
        }

        /// <summary>The hands' prompts on a steep face and by a hold, as the Rust game says them (its ADR 0106).</summary>
        [Test]
        public void TheHandsPromptsNameGrab()
        {
            Assert.That(HudText.Scramble(), Is.EqualTo("Hold G to scramble"));
            Assert.That(HudText.CatchHold(), Is.EqualTo("G — catch hold"));
            Assert.That(HudText.LetGoHold(), Is.EqualTo("G — let go"));
        }

        [Test]
        public void HeldBonusesCountARunOfOneKindAsOne()
        {
            BonusKind life = new BonusKind { Title = "Double life" };
            BonusKind jump = new BonusKind { Title = "High jump" };
            List<(BonusKind Kind, int Count)> held = HudText.Held(new List<BonusKind> { life, life, jump });
            Assert.That(held.Count, Is.EqualTo(2));
            Assert.That(held[0], Is.EqualTo((life, 2)));
            Assert.That(held[1], Is.EqualTo((jump, 1)));
        }

        [Test]
        public void TheVeilComesInOnlyInTheSea()
        {
            Assert.That(SwimVeil.ColdGone(false, false, 10.0, 100.0), Is.EqualTo(0f), "no frost on its feet");
            Assert.That(SwimVeil.ColdGone(true, true, 10.0, 100.0), Is.EqualTo(0f), "nor out");
            Assert.That(SwimVeil.ColdGone(true, false, 25.0, 100.0), Is.EqualTo(0.75f).Within(1e-6));
            Assert.That(SwimVeil.BreathLeft(true, 0.0, 10.0), Is.EqualTo(1f));
            Assert.That(SwimVeil.BreathLeft(false, 4.0, 10.0), Is.EqualTo(0.4f).Within(1e-6));
            Assert.That(SwimVeil.Step(0f), Is.EqualTo(0));
            Assert.That(SwimVeil.Step(0.001f), Is.EqualTo(1));
            Assert.That(SwimVeil.Step(1f), Is.EqualTo(SwimVeil.Levels));
        }

        [Test]
        public void AGlyphsPathReadsAsItsCommandsAndNumbers()
        {
            Assert.That(BonusIcons.Tokens("M32 15V56M19 24H45"), Is.EqualTo(new[] { "M", "32", "15", "V", "56", "M", "19", "24", "H", "45" }));
            Assert.That(BonusIcons.Tokens("L-1.5 2-3Z"), Is.EqualTo(new[] { "L", "-1.5", "2", "-3", "Z" }));
        }
    }
}
