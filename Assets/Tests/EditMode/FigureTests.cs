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
    /// The people her seats are drawn as (FigureKit, FigureLook, FigureMoves), held to the
    /// sim's body and to what draws them: the person is a humanoid of the sim's height with
    /// its feet on the ground, every move has a clip, everything it may
    /// wear has a material, a seat's snapshot entry names the move the Godot game's did, and
    /// eight seats are eight looks.
    /// </summary>
    public class FigureTests
    {
        private static FigureKit Kit()
        {
            FigureKit? kit = AssetDatabase.LoadAssetAtPath<FigureKit>("Assets/Art/Figures/FigureKit.asset");
            Assert.That(kit, Is.Not.Null, "no FigureKit.asset: make scene");
            return kit!;
        }

        private static BrawlRules Rules()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Rules!;
        }

        /// <summary>A mesh's box as the person stands at rest: its own corners through its node.</summary>
        private static Bounds Stood(SkinnedMeshRenderer mesh)
        {
            Bounds own = mesh.sharedMesh.bounds;
            Bounds stood = new Bounds(mesh.transform.TransformPoint(own.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 at = own.center + Vector3.Scale(own.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, ((corner & 4) / 2) - 1));
                stood.Encapsulate(mesh.transform.TransformPoint(at));
            }

            return stood;
        }

        [Test]
        public void ThePersonIsAHumanoidOfTheSimsHeight()
        {
            FigureKit kit = Kit();
            Animator animator = kit.Person.GetComponent<Animator>();
            Assert.That(animator, Is.Not.Null);
            Assert.That(animator.avatar.isValid && animator.avatar.isHuman, "the person's rig is no humanoid");
            double height = Rules().BodyHeight;

            foreach (SkinnedMeshRenderer mesh in kit.Person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Bounds bounds = Stood(mesh);
                if (mesh.name == "Body")
                {
                    // The crown of the bare head is the sim's body height, and the eyes the camera's.
                    Assert.That(bounds.max.y, Is.EqualTo(height).Within(0.005), "the body's crown");
                    Assert.That(Mathf.Abs(bounds.center.x), Is.LessThan(0.01f), "the body stands on its middle line");
                }

                if (mesh.name == "Boots" || mesh.name == "Shoes")
                {
                    Assert.That(bounds.min.y, Is.EqualTo(0.0).Within(0.03), mesh.name + " stand on the ground");
                }

                Assert.That(bounds.max.y, Is.LessThan(height + 0.08), mesh.name + " stands under a deckhead a body clears");
            }
        }

        [Test]
        public void EveryMoveHasAClipAndEverySlotAMaterial()
        {
            FigureKit kit = Kit();
            foreach (FigureMove move in System.Enum.GetValues(typeof(FigureMove)))
            {
                Assert.That(kit.Clip(move), Is.Not.Null, "no clip of " + move);
                Assert.That(kit.Clip(move)!.isHumanMotion, move + " is no humanoid clip: it would not play on the person");
            }

            Assert.That(kit.Clip(FigureMove.Walk)!.isLooping && kit.Clip(FigureMove.Run)!.isLooping && kit.Clip(FigureMove.Crawl)!.isLooping);
            foreach (SkinnedMeshRenderer mesh in kit.Person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (Material slot in mesh.sharedMaterials)
                {
                    Assert.That(kit.Of(slot.name, 0), Is.Not.Null, "no material of " + mesh.name + "'s " + slot.name);
                }
            }
        }

        [Test]
        public void EverySeatWearsWhatThePersonHas()
        {
            FigureKit kit = Kit();
            HashSet<string> meshes = new HashSet<string>();
            foreach (SkinnedMeshRenderer mesh in kit.Person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                meshes.Add(mesh.name);
            }

            HashSet<string> seen = new HashSet<string>();
            for (int seat = 0; seat < 8; seat++)
            {
                FigureLook look = new FigureLook(seat);
                Assert.That(meshes, Does.Contain(look.Outfit));
                Assert.That(meshes, Does.Contain(look.Feet));
                Assert.That(look.Height, Is.LessThanOrEqualTo(1f), "nobody is taller than the sim's body");
                Assert.That(seen.Add(look.Outfit + look.Upper + look.Cap + look.Skin), "two seats look the same");
            }

            // The tint of a part brings its grey map to the colour wanted.
            Color wanted = new Color(0.55f, 0.16f, 0.12f);
            Color tint = FigureLook.Over(wanted).linear * FigureLook.Grey;
            Assert.That(tint.r, Is.EqualTo(wanted.linear.r).Within(1e-4f));
            Assert.That(tint.b, Is.EqualTo(wanted.linear.b).Within(1e-4f));
        }

        /// <summary>
        /// No foot skates: a foot on the ground goes back under the figure as fast as the figure
        /// goes forward, so it stays where it was put down. Through a walk's and a run's clip,
        /// a foot low enough to bear goes back by a stride for each whole round of the clip —
        /// SeatFigure plays a round for each stride of ground it covers.
        /// </summary>
        [Test]
        public void AFootOnTheGroundStaysWhereItIsPutDown()
        {
            FigureKit kit = Kit();
            GameObject parent = new GameObject("parent");
            SeatFigure figure = new SeatFigure(kit, new FigureLook(0), parent.transform, "Figure 0", 0);
            try
            {
                Animator animator = figure.Root.GetComponent<Animator>();
                foreach (FigureMove move in new[] { FigureMove.Walk, FigureMove.Run })
                {
                    const int samples = 120;
                    float stride = figure.StrideOf(move);
                    foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                    {
                        Vector3[] at = new Vector3[samples + 1];
                        for (int sample = 0; sample <= samples; sample++)
                        {
                            figure.Pose(Vector3.zero, Quaternion.identity, MatchView.OpenAir, move, sample / (float)samples, 0f);
                            at[sample] = figure.Root.InverseTransformPoint(animator.GetBoneTransform(bone).position);
                        }

                        // Back by how much a whole round, while the foot bears: in the lowest quarter of
                        // its round — a runner is on each foot a third of it, a walker over half.
                        float[] heights = new float[samples];
                        for (int sample = 0; sample < samples; sample++)
                        {
                            heights[sample] = at[sample].y;
                        }

                        System.Array.Sort(heights);
                        float down = heights[samples / 4];
                        float back = 0f;
                        int bearing = 0;
                        for (int sample = 0; sample < samples; sample++)
                        {
                            if (at[sample].y <= down && at[sample + 1].y <= down)
                            {
                                back += (at[sample].z - at[sample + 1].z) * samples;
                                bearing++;
                            }
                        }

                        Assert.That(bearing, Is.GreaterThan(samples / 8), move + ": the " + bone + " is never down");
                        float rate = back / bearing;
                        TestContext.WriteLine(move + " " + bone + ": " + rate.ToString("F2") + " m back a round, a stride of " + stride.ToString("F2"));
                        Assert.That(rate / stride, Is.InRange(0.85f, 1.18f), move + ": the " + bone + " skates, going back " + rate + " m a round against a stride of " + stride);
                    }
                }
            }
            finally
            {
                figure.Destroy();
                Object.DestroyImmediate(parent);
            }
        }

        /// <summary>A swimmer and one treading water ride with the sea's face at the collar, whatever its clip makes of its hips.</summary>
        [Test]
        public void ASwimmerRidesWithTheSeaAtItsCollar()
        {
            FigureKit kit = Kit();
            GameObject parent = new GameObject("parent");
            SeatFigure figure = new SeatFigure(kit, new FigureLook(1), parent.transform, "Figure 1", 1);
            try
            {
                Transform neck = figure.Root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Neck);
                foreach (FigureMove move in new[] { FigureMove.Tread, FigureMove.Swim })
                {
                    figure.Pose(new Vector3(0f, -1f, 0f), Quaternion.identity, MatchView.OpenAir, move, 0.5f, 1.4f);
                    Assert.That(neck.position.y, Is.EqualTo(0.4f - SeatFigure.SwimLine).Within(0.01f), move + ": the collar against the sea, 0.4 m up");                }
            }
            finally
            {
                figure.Destroy();
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ASeatsEntryNamesItsMove()
        {
            PlayerState seat = new PlayerState(3);
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Idle));
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, true), Is.EqualTo(FigureMove.Crawl));

            seat.Bracing = true;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Brace));
            seat.Action = PlayerState.PlayerAction.Windup;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Windup));
            seat.Action = PlayerState.PlayerAction.Charge;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Windup));
            seat.Action = PlayerState.PlayerAction.Active;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Shove));

            // A stagger is shown over whatever its hands were doing; the air and the sea over that.
            seat.StaggerTicks = 5;
            Assert.That(FigureMoves.Of(seat.ToDict(), 3.0, false), Is.EqualTo(FigureMove.Stagger));
            seat.Body = PlayerState.PlayerBody.Airborne;
            seat.Jumped = true;
            seat.Vel = new Vec3(0.0, 2.0, 0.0);
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Jump));
            seat.Vel = new Vec3(0.0, -2.0, 0.0);
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Fall));
            seat.Body = PlayerState.PlayerBody.Swimming;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, true), Is.EqualTo(FigureMove.Tread));
            Assert.That(FigureMoves.Of(seat.ToDict(), 2.0, false), Is.EqualTo(FigureMove.Swim));
            seat.ClimbLeft = 4;
            Assert.That(FigureMoves.Of(seat.ToDict(), 2.0, false), Is.EqualTo(FigureMove.Climb));
        }
    }
}
