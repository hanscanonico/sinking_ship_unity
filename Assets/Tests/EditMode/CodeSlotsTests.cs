using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>A room code's slots (CodeSlots), held to the Godot game's CodePicker: typed, erased, turned and pasted.</summary>
    public class CodeSlotsTests
    {
        [Test]
        public void ALetterTypedFillsItsSlotAndMovesOn()
        {
            CodeSlots slots = new CodeSlots();
            Assert.That(slots.Type(0, 'k'), Is.EqualTo(1), "either case, upper-cased");
            Assert.That(slots.Type(1, 'I'), Is.EqualTo(1), "an I is taken and left out, the focus staying");
            Assert.That(slots.Type(1, '3'), Is.EqualTo(-1), "a digit is not taken");
            Assert.That(slots.Type(1, 'B'), Is.EqualTo(2));
            Assert.That(slots.Type(2, 'C'), Is.EqualTo(3));
            Assert.That(slots.Type(3, 'D'), Is.EqualTo(RoomCodec.CodeLength), "past the last slot");
            Assert.That(slots.Code, Is.EqualTo("KBCD"));
        }

        [Test]
        public void BackspaceEmptiesItsSlotElseTheOneBefore()
        {
            CodeSlots slots = new CodeSlots();
            slots.Set("ab");
            Assert.That(slots.Erase(2), Is.EqualTo(1), "an empty slot clears the one before");
            Assert.That(slots.Code, Is.EqualTo("A"));
            Assert.That(slots.Erase(0), Is.EqualTo(0));
            Assert.That(slots.Erase(0), Is.EqualTo(0), "the first stays the first");
            Assert.That(slots.Code, Is.Empty);
        }

        [Test]
        public void ASlotTurnsRoundTheCodeLetters()
        {
            CodeSlots slots = new CodeSlots();
            slots.Turn(0, 1);
            Assert.That(slots[0], Is.EqualTo('A'), "an empty slot turned up starts at the first");
            slots.Turn(1, -1);
            Assert.That(slots[1], Is.EqualTo('Z'), "and turned down at the last");
            slots.Turn(1, 1);
            Assert.That(slots[1], Is.EqualTo('A'), "round from the last to the first");
            slots.Turn(0, -1);
            Assert.That(slots[0], Is.EqualTo('Z'));
            slots.Set("H");
            slots.Turn(0, 1);
            Assert.That(slots[0], Is.EqualTo('J'), "past the I nobody can read apart");
        }

        [Test]
        public void APasteFillsTheCodesLettersOnly()
        {
            CodeSlots slots = new CodeSlots();
            slots.Set(" wx-yz q ");
            Assert.That(slots.Code, Is.EqualTo("WXYZ"), "the code's letters, the rest left out, no more than its length");
            slots.Set("io");
            Assert.That(slots.Code, Is.Empty);
            Assert.That(CodeSlots.Letters("abcdef"), Is.EqualTo("ABCD"));
        }
    }
}
