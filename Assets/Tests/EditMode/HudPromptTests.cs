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
            Assert.That(HudText.Climb(), Is.EqualTo("Hold Space to climb"));
        }
    }
}
