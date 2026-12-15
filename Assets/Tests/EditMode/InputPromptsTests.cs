using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The hints on the device last used (InputPrompts, the Godot game's): a pad's buttons named
    /// as the pad in hand labels them once it is picked up, the keys as bound once the keyboard
    /// or the mouse is, and drift taking up neither.
    /// </summary>
    public class InputPromptsTests
    {
        private static readonly string DataRoot = Path.Combine(Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..")), "Data");

        [SetUp]
        public void Keys()
        {
            KeyBindings.Local = new KeyBindings();
        }

        [TearDown]
        public void KeyboardAndEnglish()
        {
            InputPrompts.Use(false, PadFamily.Xbox);
            KeyBindings.Local = new KeyBindings();
            Language.Reset();
        }

        [Test]
        public void TheDeviceLastUsedIsTheOneInHand()
        {
            Assert.That(InputPrompts.Next(false, true, 0.0, false, 0.0), Is.True, "a pad's button takes the pad up");
            Assert.That(InputPrompts.Next(false, false, 0.8, false, 0.0), Is.True, "and a stick pushed past drift");
            Assert.That(InputPrompts.Next(false, false, 0.3, false, 0.0), Is.False, "a stick drifting does not");
            Assert.That(InputPrompts.Next(true, false, 0.0, false, 0.0), Is.True, "with nothing used, the last stays");
            Assert.That(InputPrompts.Next(true, false, 0.0, false, 1.5), Is.True, "a nudged mouse is no player taking it up");
            Assert.That(InputPrompts.Next(true, false, 0.0, false, 12.0), Is.False, "a mouse moved is");
            Assert.That(InputPrompts.Next(true, true, 0.0, true, 0.0), Is.False, "a key wins a frame both are used in");
        }

        [Test]
        public void ChangedIsToldOnlyOfNews()
        {
            int told = 0;
            void Count() => told++;
            InputPrompts.Changed += Count;
            try
            {
                InputPrompts.Use(false, PadFamily.Xbox);
                Assert.That(told, Is.EqualTo(0));
                InputPrompts.Use(true, PadFamily.Xbox);
                InputPrompts.Use(true, PadFamily.Xbox);
                Assert.That(told, Is.EqualTo(1));
                InputPrompts.Use(true, PadFamily.PlayStation);
                Assert.That(told, Is.EqualTo(2), "another pad picked up");
                Assert.That(InputPrompts.Family, Is.EqualTo(PadFamily.PlayStation));
            }
            finally
            {
                InputPrompts.Changed -= Count;
            }
        }

        [Test]
        public void EveryActionOfPlayHasAPadControl()
        {
            foreach (string action in KeyBindings.Actions)
            {
                Assert.That(LocalInputSource.PadOf.ContainsKey(action), Is.True, action);
            }
        }

        [Test]
        public void ThePadsHintsNameItsButtons()
        {
            Assert.That(
                HudText.Controls(true, PadFamily.Xbox),
                Is.EqualTo("Left stick move  ·  A jump  ·  X / RT shove  ·  RB / LT brace  ·  LB grab  ·  Start pause"));
            Assert.That(
                HudText.Controls(true, PadFamily.PlayStation),
                Is.EqualTo("Left stick move  ·  Cross jump  ·  Square / R2 shove  ·  R1 / L2 brace  ·  L1 grab  ·  Options pause"));
            Assert.That(
                HudText.Controls(false, PadFamily.Xbox),
                Is.EqualTo("WASD move  ·  Space jump  ·  F / left click shove  ·  Shift / right click brace  ·  G grab  ·  Esc pause"),
                "the keyboard's as they stand");
            Assert.That(
                LocalInputSource.ReplayHints(true, PadFamily.Xbox),
                Is.EqualTo("A pause  ·  LB RB a tick  ·  d-pad down d-pad up speed  ·  d-pad left d-pad right seat  ·  B menu"));
        }

        [Test]
        public void ThePromptsFollowTheDeviceInHand()
        {
            InputPrompts.Use(true, PadFamily.Xbox);
            Assert.That(HudText.Controls(), Does.StartWith("Left stick move"));
            Assert.That(HudText.SwitchOnceOut(), Is.EqualTo("d-pad left / d-pad right to switch once you are out"));
            Assert.That(HudText.Climb(), Is.EqualTo("Hold Left stick to climb"));
            Assert.That(HudText.Follow(false), Is.EqualTo("R3 follow"));
            Assert.That(HudText.Ghost(false), Is.EqualTo("L3 ghost"));
            Assert.That(ResultsText.OutHint(true, PadFamily.Xbox), Is.EqualTo("Start — watch"), "Start watches on: the pause is heard first");
            Assert.That(ResultsText.Hint(true, PadFamily.Xbox), Is.EqualTo("Start — play again"));
            Assert.That(ResultsText.WinHint(true, PadFamily.Xbox), Is.EqualTo("Start — continue"), "Start plays on: Results is its button's");
            Assert.That(ResultsText.WonLine(true, PadFamily.Xbox), Is.EqualTo("You won   ·   Start — results"));
            Assert.That(ResultsText.WinHint(false, PadFamily.Xbox), Is.EqualTo("Esc — continue   ·   R — results"));
            Assert.That(ResultsText.WonLine(false, PadFamily.Xbox), Is.EqualTo("You won   ·   Esc — results"));
            InputPrompts.Use(false, PadFamily.Xbox);
            Assert.That(HudText.SwitchOnceOut(), Is.EqualTo("Q / E to switch once you are out"));
            Assert.That(HudText.Climb(), Is.EqualTo("Hold W to climb"));
        }

        [Test]
        public void APadsWordsAreSaidInTheLanguageInUse()
        {
            Language.Use("fr", DataRoot);
            Assert.That(InputPrompts.PadWord(PadButton.South, PadFamily.PlayStation), Is.EqualTo("Croix"));
            Assert.That(InputPrompts.PadWord(PadButton.DpadLeft, PadFamily.Xbox), Is.EqualTo("croix gauche"));
            Assert.That(InputPrompts.PadWord(PadButton.LeftStick, PadFamily.Xbox), Is.EqualTo("Stick gauche"));
            Assert.That(InputPrompts.PadWord(PadButton.South, PadFamily.Xbox), Is.EqualTo("A"));
            Assert.That(ResultsText.Hint(true, PadFamily.Xbox), Is.EqualTo("Start — rejouer"));
        }
    }
}
