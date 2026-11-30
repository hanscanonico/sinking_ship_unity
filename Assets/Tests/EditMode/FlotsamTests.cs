using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>Wreckage on the sea (Flotsam): thrown, it comes down where it was sent and drifts away; never more than its cap.</summary>
    public class FlotsamTests
    {
        private GameObject? _root;

        [TearDown]
        public void Gone()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        private Flotsam Made()
        {
            _root = new GameObject("Flotsam test");
            return Flotsam.Make(_root.transform, null, new Material[0], null);
        }

        [Test]
        public void APieceComesDownWhereItWasSentAndDriftsAway()
        {
            Flotsam flotsam = Made();
            flotsam.Throw(FxCue.Piece.Crate, new Vector3(0f, 4f, 0f), new Vector3(3f, 0f, 0f), new Vector2(1f, 0f));
            Assert.That(flotsam.Count, Is.EqualTo(1));
            Transform piece = flotsam.transform.GetChild(0);
            for (int step = 0; step < 60; step++)
            {
                flotsam.Advance(1f / 30f);
            }

            Assert.That(piece.position.y, Is.EqualTo(0f).Within(1e-4), "afloat on the sea");
            Assert.That(piece.position.x, Is.InRange(3f, 4f), "down where it was sent, drifting on away");
            float landed = piece.position.x;
            flotsam.Advance(5f);
            Assert.That(piece.position.x, Is.GreaterThan(landed), "and away from her");
        }

        [Test]
        public void NeverMoreThanItsCap()
        {
            Flotsam flotsam = Made();
            for (int index = 0; index < Flotsam.Cap + 5; index++)
            {
                flotsam.Throw((FxCue.Piece)(index % 4), new Vector3(index, 2f, 0f), new Vector3(index, 0f, 3f), new Vector2(0f, 1f));
                flotsam.Advance(2f);
            }

            Assert.That(flotsam.Count, Is.EqualTo(Flotsam.Cap));
            flotsam.Clear();
            Assert.That(flotsam.Count, Is.EqualTo(0));
        }
    }
}
