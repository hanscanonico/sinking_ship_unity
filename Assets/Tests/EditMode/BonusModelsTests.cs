using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A bonus aboard drawn as its kind's model (BonusModels): every kind of the data has a
    /// model with its colour on it, fitted into its size and standing on its spot; a kind is
    /// drawn by the model of its file's name, else its icon's, else the cylinder; and the Rust
    /// game's six passive kinds, which show the first five's icons again, each have a model of
    /// their own before their data comes.
    /// </summary>
    public class BonusModelsTests
    {
        /// <summary>The Rust game's six passive kinds (its ADR 0109): each file's name, and the icon its data shows.</summary>
        private static readonly (string File, string Icon)[] Passive =
        {
            ("sprint", "foot"), ("slide_tackle", "foot"), ("brace_kick", "anchor"),
            ("undertow", "anchor"), ("heavy_hands", "arm"), ("finder", "jump"),
        };

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            return kit!;
        }

        private static BonusKind Kind(string file, string icon)
        {
            return new BonusKind { ResourcePath = file.Length == 0 ? string.Empty : "bonuses/" + file + ".json", Icon = icon, Radius = 0.15, Height = 0.3 };
        }

        /// <summary>A part's box as drawn for a kind: fitted, its foot on the spot at the origin.</summary>
        private static Bounds Drawn(ModelKit kit, string part, BonusKind kind)
        {
            Bounds made = PropModels.Size(kit, part);
            (float scale, Vector3 shift) = BonusModels.Fit(made, kind.Radius, kind.Height);
            return new Bounds((made.center * scale) + shift, made.size * scale);
        }

        private static void HeldToItsSize(ModelKit kit, string part, BonusKind kind)
        {
            Assert.That(BonusModels.Painted(kit, part), Is.True, part + " has a piece painted in its kind's colour");
            Bounds drawn = Drawn(kit, part, kind);
            const float hair = 1e-4f;
            Assert.That(drawn.min.y, Is.EqualTo(0f).Within(hair), part + " stands on its spot");
            Assert.That(drawn.center.x, Is.EqualTo(0f).Within(hair), part + " is centred over its spot");
            Assert.That(drawn.center.z, Is.EqualTo(0f).Within(hair), part + " is centred over its spot");
            Assert.That(drawn.size.x, Is.LessThanOrEqualTo((float)(2.0 * kind.Radius) + hair), part + " stays inside its radius");
            Assert.That(drawn.size.z, Is.LessThanOrEqualTo((float)(2.0 * kind.Radius) + hair), part + " stays inside its radius");
            Assert.That(drawn.size.y, Is.LessThanOrEqualTo((float)kind.Height + hair), part + " stays under its height");
            float fills = Mathf.Max(drawn.size.x / (float)(2.0 * kind.Radius), drawn.size.z / (float)(2.0 * kind.Radius), drawn.size.y / (float)kind.Height);
            Assert.That(fills, Is.EqualTo(1f).Within(1e-3f), part + " is as large as fits");
        }

        [Test]
        public void EveryKindOfTheDataHasAModelWithItsColourOnIt()
        {
            ModelKit kit = Kit();
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            Assert.That(rules.BonusRules!.Kinds, Is.Not.Empty);
            foreach (BonusKind kind in rules.BonusRules.Kinds)
            {
                string? part = BonusModels.PartOf(kit, kind);
                Assert.That(part, Is.Not.Null, kind.Title + " (" + kind.ResourcePath + ", " + kind.Icon + ") has no model: add one to tools/models/bonuses.py");
                HeldToItsSize(kit, part!, kind);
            }
        }

        [Test]
        public void EachPassiveKindIsDrawnByAModelOfItsOwn()
        {
            ModelKit kit = Kit();
            foreach ((string file, string icon) in Passive)
            {
                BonusKind kind = Kind(file, icon);
                Assert.That(BonusModels.PartOf(kit, kind), Is.EqualTo("bonus_" + file), file + " is drawn by its own model, not its icon's");
                HeldToItsSize(kit, "bonus_" + file, kind);
            }
        }

        [Test]
        public void AKindIsDrawnByItsFilesModelElseItsIconsElseTheCylinder()
        {
            ModelKit kit = Kit();
            Assert.That(BonusModels.PartOf(kit, Kind("double_life", "heart")), Is.EqualTo("bonus_heart"), "no model of its file's name: its icon's");
            Assert.That(BonusModels.PartOf(kit, Kind("a_kind_to_come", "anchor")), Is.EqualTo("bonus_anchor"));
            Assert.That(BonusModels.PartOf(kit, Kind(string.Empty, "jump")), Is.EqualTo("bonus_jump"), "a kind written inline: its icon's");
            Assert.That(BonusModels.PartOf(kit, Kind("sprint", "heart")), Is.EqualTo("bonus_sprint"), "its file's model before its icon's");
            Assert.That(BonusModels.PartOf(kit, Kind("a_kind_to_come", "a_glyph_to_come")), Is.Null, "neither: the cylinder");
            Assert.That(BonusModels.PartOf(kit, Kind("a_kind_to_come", string.Empty)), Is.Null);
            Assert.That(BonusModels.PartOf(null, Kind("sprint", "foot")), Is.Null, "no kit: the cylinder");
        }

        [Test]
        public void AModelIsFittedWhole()
        {
            // A box 0.4 wide, 0.1 deep and 0.2 high, its foot 0.05 under its pivot: fitted into
            // a radius of 0.15 by its width, 0.3 / 0.4 every way, its foot brought to the spot.
            Bounds made = new Bounds(new Vector3(0.1f, 0.05f, 0f), new Vector3(0.4f, 0.2f, 0.1f));
            (float scale, Vector3 shift) = BonusModels.Fit(made, 0.15, 0.3);
            Assert.That(scale, Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(shift.x, Is.EqualTo(-0.075f).Within(1e-5f));
            Assert.That(shift.y, Is.EqualTo(0.0375f).Within(1e-5f));
            Assert.That(shift.z, Is.EqualTo(0f).Within(1e-5f));
        }
    }
}
