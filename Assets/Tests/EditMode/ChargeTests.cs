using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A shove coming and a bonus worn, drawn on a person (ChargeLook, SeatCharge), held to the
    /// Godot game's Brawler and BrawlerCharge: a charge fills from the rules' threshold to their
    /// full; the hands glow through a wind-up, throb through a charge, flash as the shove lands
    /// and are cold again FlashFade after; sparks stream only while a charge is held or its shove
    /// lands, speed lines only as it walks; a seat wears a band a kind, every kind, deeper for its
    /// copies, three lying as they did and eleven fitting its chest apart. And on the
    /// person: its skin's map has its hands and nothing of its face, a charge lights its hands
    /// and streams sparks off it, its bands hang round its chest, and a seat's own arms glow at
    /// half and spark off their fists.
    /// </summary>
    public class ChargeTests
    {
        private static FigureKit Kit()
        {
            FigureKit? kit = AssetDatabase.LoadAssetAtPath<FigureKit>("Assets/Art/Figures/FigureKit.asset");
            Assert.That(kit, Is.Not.Null, "no FigureKit.asset: make scene");
            return kit!;
        }

        private static MatchRules Rules()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data"));
        }

        [Test]
        public void AChargeFillsFromTheThresholdToFull()
        {
            BrawlRules rules = Rules().Rules!;
            int from = Ticks.FromSeconds(rules.ChargeThreshold);
            int full = Ticks.FromSeconds(rules.ChargeFull);
            Assert.That(ChargeLook.Filled(0, from, full), Is.EqualTo(0f));
            Assert.That(ChargeLook.Filled(from, from, full), Is.EqualTo(0f));
            Assert.That(ChargeLook.Filled((from + full) / 2.0, from, full), Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(ChargeLook.Filled(full, from, full), Is.EqualTo(1f));
            Assert.That(ChargeLook.Filled(full + 9, from, full), Is.EqualTo(1f));
        }

        [Test]
        public void TheHandsGlowAsAShoveComesAndCoolAfter()
        {
            Assert.That(ChargeLook.Glow(PlayerState.PlayerAction.Idle, 0f), Is.EqualTo(0f));
            Assert.That(ChargeLook.Glow(PlayerState.PlayerAction.Windup, 0.3f), Is.EqualTo(ChargeLook.WindupGlow));
            float least = 1f;
            float most = 0f;
            for (float since = 0f; since < 1f; since += 0.01f)
            {
                float glow = ChargeLook.Glow(PlayerState.PlayerAction.Charge, since);
                least = Mathf.Min(least, glow);
                most = Mathf.Max(most, glow);
            }

            Assert.That(least, Is.GreaterThanOrEqualTo(ChargeLook.WindupGlow - 1e-4f), "a charge glows no less than a wind-up");
            Assert.That(most, Is.GreaterThan(least + (ChargeLook.ChargeGlow * 0.9f)), "a charge throbs");
            Assert.That(ChargeLook.Glow(PlayerState.PlayerAction.Active, 0f), Is.EqualTo(1f));
            Assert.That(ChargeLook.Glow(PlayerState.PlayerAction.Recovery, 0f), Is.EqualTo(1f));
            Assert.That(ChargeLook.Glow(PlayerState.PlayerAction.Recovery, ChargeLook.FlashFade * 0.5f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(ChargeLook.Glow(PlayerState.PlayerAction.Recovery, ChargeLook.FlashFade), Is.EqualTo(0f));
        }

        [Test]
        public void SparksAndLinesOnlyWithACharge()
        {
            Assert.That(ChargeLook.Sparks(PlayerState.PlayerAction.Windup, 0), Is.False);
            Assert.That(ChargeLook.Sparks(PlayerState.PlayerAction.Charge, 7), Is.True);
            Assert.That(ChargeLook.Sparks(PlayerState.PlayerAction.Active, 0), Is.False, "a plain shove lands without sparks");
            Assert.That(ChargeLook.Sparks(PlayerState.PlayerAction.Active, 12), Is.True, "a charged one with");
            Assert.That(ChargeLook.Sparks(PlayerState.PlayerAction.Recovery, 12), Is.False);
            Assert.That(ChargeLook.Moving(PlayerState.PlayerAction.Charge, 1.0, 2.0), Is.EqualTo(0.5f));
            Assert.That(ChargeLook.Moving(PlayerState.PlayerAction.Charge, 5.0, 2.0), Is.EqualTo(1f));
            Assert.That(ChargeLook.Moving(PlayerState.PlayerAction.Idle, 1.0, 2.0), Is.EqualTo(0f));
        }

        [Test]
        public void ASeatWearsABandEveryKindDeeperForItsCopies()
        {
            Assert.That(ChargeLook.Bands(new int[0]), Is.Empty);
            Assert.That(
                ChargeLook.Bands(new[] { 2, 2, 0, 1, 3 }),
                Is.EqualTo(new[] { new ChargeLook.Band(2, 2), new ChargeLook.Band(0, 1), new ChargeLook.Band(1, 1), new ChargeLook.Band(3, 1) }));
            Assert.That(ChargeLook.Bands(new[] { 4, 1, 3, 0, 2, 5, 6, 7, 8, 9, 10 }).Count, Is.EqualTo(11), "no cap: a band every kind");
            Assert.That(new ChargeLook.Band(0, 1).Depth(), Is.EqualTo(1f));
            Assert.That(new ChargeLook.Band(0, 2).Depth(), Is.EqualTo(1.5f));
            Assert.That(new ChargeLook.Band(0, 5).Depth(), Is.EqualTo(ChargeLook.MostDeeper));
            Assert.That(new ChargeLook.Band(0, 9).Depth(), Is.EqualTo(ChargeLook.MostDeeper), "five copies and on alike");
        }

        [Test]
        public void ThreeBandsLieAsTheyDidAndElevenFitTheChestApart()
        {
            List<(float Share, float Deep)> three = SeatCharge.BandRows(new[] { 1f, 1f, 1f }, 0.5f);
            for (int at = 0; at < three.Count; at++)
            {
                Assert.That(three[at].Share, Is.EqualTo(SeatCharge.BandAt - (SeatCharge.BandStep * at)).Within(1e-6f));
                Assert.That(three[at].Deep, Is.EqualTo(1f), "room enough: as they lay");
            }

            float[] ones = new float[11];
            for (int at = 0; at < ones.Length; at++)
            {
                ones[at] = 1f;
            }

            List<(float Share, float Deep)> eleven = SeatCharge.BandRows(ones, 0.5f);
            Assert.That(eleven[10].Share, Is.EqualTo(SeatCharge.BandLowest).Within(1e-5f), "the last at the lowest");
            float gap = (eleven[0].Share - eleven[1].Share) * 0.5f;
            for (int at = 0; at + 1 < eleven.Count; at++)
            {
                float reach = (eleven[at].Deep + eleven[at + 1].Deep) * 0.5f * SeatCharge.BandDeep;
                Assert.That(reach, Is.LessThan(gap), "no two touch");
            }

            List<(float Share, float Deep)> mixed = SeatCharge.BandRows(new[] { 3f, 1f, 1f, 1f, 1f, 1f }, 0.5f);
            Assert.That(mixed[0].Deep, Is.GreaterThan(mixed[1].Deep * 2.9f), "the copies still show");
            Assert.That(SeatCharge.BandRows(new float[0], 0.5f), Is.Empty);
        }

        [Test]
        public void TheSkinsMapHasTheHandsAndNotTheFace()
        {
            FigureKit kit = Kit();
            Texture2D? hands = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Figures/HandsGlow.png");
            Assert.That(hands, Is.Not.Null, "no HandsGlow.png: make scene");
            string path = AssetDatabase.GetAssetPath(hands);
            byte[] png = File.ReadAllBytes(path);
            Texture2D read = new Texture2D(2, 2);
            read.LoadImage(png);
            Color32[] pixels = read.GetPixels32();
            int lit = 0;
            foreach (Color32 pixel in pixels)
            {
                lit += pixel.r > 128 ? 1 : 0;
            }

            float share = lit / (float)pixels.Length;
            Assert.That(share, Is.GreaterThan(0.005f), "the hands are on the skin's map");
            Assert.That(share, Is.LessThan(0.25f), "and only they are");

            GameObject made = Object.Instantiate(kit.Person);
            try
            {
                Material? skin = null;
                foreach (SkinnedMeshRenderer mesh in made.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    foreach (Material slot in mesh.sharedMaterials)
                    {
                        Material? given = slot != null ? kit.Of(slot.name, 0) : null;
                        if (kit.IsSkin(given))
                        {
                            skin = given;
                        }
                    }
                }

                Assert.That(skin, Is.Not.Null, "the person has a skin of the kit's");
                Assert.That(skin!.GetTexture("_EmissiveColorMap"), Is.EqualTo(hands), "and it glows by the map");
                Assert.That(skin.GetColor("_EmissiveColor").maxColorComponent, Is.EqualTo(0f), "at rest, not at all");
            }
            finally
            {
                Object.DestroyImmediate(made);
                Object.DestroyImmediate(read);
            }
        }

        [Test]
        public void AChargeLightsAPersonsHandsAndStreamsSparksOffIt()
        {
            FigureKit kit = Kit();
            MatchRules rules = Rules();
            GameObject parent = new GameObject("parent");
            SeatFigure figure = new SeatFigure(kit, new FigureLook(3), parent.transform, "Figure 3", 3);
            try
            {
                figure.Pose(Vector3.zero, Quaternion.identity, MatchView.OpenAir, FigureMove.Idle, 0f, 1f);
                figure.Charge(PlayerState.PlayerAction.Idle, 0, 0f, 0f, 0.1f);
                SeatCharge charge = figure.Heat;
                Assert.That(charge.HandsGlow, Is.EqualTo(0f));
                Assert.That(charge.Sparks, Is.EqualTo(0));

                figure.Pose(Vector3.zero, Quaternion.identity, MatchView.OpenAir, FigureMove.Windup, 0.9f, 1f);
                figure.Charge(PlayerState.PlayerAction.Windup, 0, 0f, 0f, 0.1f);
                Assert.That(charge.HandsGlow, Is.EqualTo(ChargeLook.WindupGlow));
                Assert.That(charge.ThroughSkin, Is.Zero, "a person across the room glows as before");
                Assert.That(charge.Sparks, Is.EqualTo(0), "a wind-up has no sparks");

                for (int frame = 0; frame < 20; frame++)
                {
                    figure.Charge(PlayerState.PlayerAction.Charge, 15, 1f, 1f, 1f / 30f);
                }

                Assert.That(charge.Sparks, Is.GreaterThan(10), "a full charge streams sparks");
                Assert.That(charge.HandsGlow, Is.GreaterThanOrEqualTo(ChargeLook.WindupGlow));

                for (int frame = 0; frame < 40; frame++)
                {
                    figure.Charge(PlayerState.PlayerAction.Idle, 0, 0f, 0f, 1f / 30f);
                }

                Assert.That(charge.Sparks, Is.EqualTo(0), "and they burn out after it");
                Assert.That(charge.HandsGlow, Is.EqualTo(0f));

                // Two kinds' bands, round the chest: about it, and as high as a chest stands; the
                // kind held twice the deeper.
                IReadOnlyList<BonusKind> kinds = rules.BonusRules!.Kinds;
                figure.Wear(new[] { 1, 4, 1 }, kinds);
                Assert.That(charge.Bands, Is.EqualTo(2));
                Assert.That(charge.Worn[0], Is.EqualTo(new ChargeLook.Band(1, 2)));
                Animator animator = figure.Root.GetComponent<Animator>();
                Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                Vector3 neck = animator.GetBoneTransform(HumanBodyBones.Neck).position;
                List<MeshRenderer> bands = new List<MeshRenderer>();
                foreach (MeshRenderer drawn in figure.Root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (drawn.name.StartsWith("Bonus band"))
                    {
                        bands.Add(drawn);
                    }
                }

                Assert.That(bands.Count, Is.EqualTo(2));
                foreach (MeshRenderer band in bands)
                {
                    Vector3 middle = band.bounds.center;
                    Assert.That(middle.y, Is.InRange(1.0f, 1.35f), band.name + " hangs at the chest");
                    Vector3 axis = (neck - hips).normalized;
                    Vector3 off = Vector3.ProjectOnPlane(middle - hips, axis);
                    Assert.That(off.magnitude, Is.LessThan(0.1f), band.name + " round the body, " + middle + " off its spine by " + off);
                    Assert.That(band.bounds.size.x, Is.InRange(0.3f, 0.5f), band.name + " as wide as a chest");
                }

                Assert.That(
                    bands[0].transform.localScale.y,
                    Is.GreaterThan(bands[1].transform.localScale.y * 1.4f),
                    "two copies drawn deeper than one");
                Assert.That(bands[0].bounds.center.y, Is.GreaterThan(bands[1].bounds.center.y), "each next one under the last");

                // Every kind a band, none touching the next, all on the chest.
                int[] all = new int[kinds.Count];
                for (int kind = 0; kind < all.Length; kind++)
                {
                    all[kind] = kind;
                }

                figure.Wear(all, kinds);
                Assert.That(charge.Bands, Is.EqualTo(kinds.Count));

                figure.Wear(new int[0], kinds);
                Assert.That(charge.Bands, Is.EqualTo(0));
            }
            finally
            {
                figure.Destroy();
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ASeatsOwnArmsGlowAtAQuarterThroughTheirSkinAndSparkOffTheirFists()
        {
            FigureKit kit = Kit();
            GameObject eye = new GameObject("eye");
            FirstPersonArms arms = new FirstPersonArms(kit, eye.transform, new Material(Shader.Find("HDRP/Lit")), Rules().Rules);
            try
            {
                arms.Stage(0, ArmMove.Windup, 0f, false);
                Assert.That(arms.Charge.HandsGlow, Is.EqualTo(ChargeLook.WindupGlow * ChargeLook.OwnGlow).Within(1e-4f));

                // Never past the screen's white at their fullest, and given off through the skin (#277).
                Assert.That(SeatCharge.HandsBright * ChargeLook.OwnGlow * (ChargeLook.WindupGlow + ChargeLook.ChargeGlow), Is.LessThan(1f));
                Assert.That(arms.Charge.ThroughSkin, Is.EqualTo(1f));
                Assert.That(arms.Charge.Sparks, Is.EqualTo(0));
                for (int frame = 0; frame < 20; frame++)
                {
                    arms.Charge.Show(PlayerState.PlayerAction.Charge, 15, 1f, 0f, 1f / 30f);
                }

                Assert.That(arms.Charge.Sparks, Is.GreaterThan(4));
                arms.Hide();
                Assert.That(arms.Charge.Sparks, Is.EqualTo(0));
                Assert.That(arms.Charge.HandsGlow, Is.EqualTo(0f));
            }
            finally
            {
                arms.Destroy();
                Object.DestroyImmediate(eye);
            }
        }
    }
}
