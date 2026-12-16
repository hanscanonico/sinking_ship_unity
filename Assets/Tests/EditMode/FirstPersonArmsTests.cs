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
    /// A seat's own arms in first person (ArmPoses, FirstPersonArms), held to the Godot game's
    /// FirstPersonArms: a seat's snapshot entry names the pose its arms take, no pose covers
    /// the crosshair, the prompt under it or the readouts at the bottom left, the arms at rest
    /// are in view, nothing of them is further from the eye than a body's radius as drawn,
    /// and on the person each hand comes to its place, turned as told, in its seat's coat.
    /// </summary>
    public class FirstPersonArmsTests
    {
        /// <summary>The windows the zones are tried in: as wide as most, and a little squarer.</summary>
        private static readonly float[] Aspects = { 16f / 9f, 16f / 10f };

        /// <summary>How far about a wrist, a knuckle or a sleeve its flesh or cloth reaches, metres.</summary>
        private const float Thick = 0.045f;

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

        /// <summary>Every pose there is: each move's, and a stroke's at every eighth of the way round.</summary>
        private static IEnumerable<(string Named, ArmPose Pose)> Poses()
        {
            foreach (ArmMove move in ArmPoses.Moves)
            {
                int strokes = move == ArmMove.Swim ? 8 : 1;
                for (int at = 0; at < strokes; at++)
                {
                    yield return (move + (strokes > 1 ? " at " + at + "/8" : ""), ArmPoses.Pose(move, at / 8f));
                }
            }
        }

        /// <summary>What of an arm the eye may see: its wrist, its knuckles and its sleeve down to the elbow.</summary>
        private static List<Vector3> Arm(bool left, Vector3 wrist, Vector3 fingers)
        {
            Vector3 shoulder = ArmPoses.Shoulder(left);
            Vector3 bend = left ? ArmPoses.LeftElbow : ArmPose.Mirror(ArmPoses.LeftElbow);
            Vector3 elbow = ArmPoses.Elbow(shoulder, wrist, bend, ArmPoses.UpperArm, ArmPoses.Forearm);
            List<Vector3> points = new List<Vector3> { wrist + (fingers * 0.09f) };
            for (int at = 0; at <= 10; at++)
            {
                points.Add(Vector3.Lerp(wrist, elbow, at / 10f));
            }

            return points;
        }

        [Test]
        public void ASeatsEntryNamesThePoseOfItsArms()
        {
            PlayerState seat = new PlayerState(2);
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.AtRest));
            seat.Bracing = true;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Brace));
            seat.Action = PlayerState.PlayerAction.Windup;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Windup));
            seat.Action = PlayerState.PlayerAction.Charge;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Charge));
            seat.Action = PlayerState.PlayerAction.Active;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Shove));
            seat.Action = PlayerState.PlayerAction.Recovery;
            seat.Bracing = false;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.AtRest), "easing out of a shove, the fists drop back low");

            // Knocked aside whatever its hands were doing; the air and the sea over that.
            seat.Action = PlayerState.PlayerAction.Windup;
            seat.StaggerTicks = 4;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Stagger));
            seat.Body = PlayerState.PlayerBody.Airborne;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Spread));
            seat.Body = PlayerState.PlayerBody.Swimming;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Swim));
            seat.ClimbLeft = 3;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Climb));
        }

        /// <summary>
        /// Hanging by a hold a seat's own hand reaches up onto it, and scrambling up a face it
        /// claws at it: both the climb's (the Rust game's ADR 0106).
        /// </summary>
        [Test]
        public void AHangerAndAScramblerReachAsAClimberDoes()
        {
            PlayerState seat = new PlayerState(2);
            seat.Scrambling = true;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Climb), "scrambling");
            seat.Bracing = true;
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Brace), "a guard over a scramble");
            seat.Bracing = false;
            seat.Scrambling = false;
            seat.Body = PlayerState.PlayerBody.Airborne;
            seat.Hang = HangHolds.Railing(0);
            Assert.That(ArmPoses.Of(seat.ToDict()), Is.EqualTo(ArmMove.Climb), "hanging off her, not falling");
        }

        [Test]
        public void NoPoseCoversTheCrosshairOrTheReadouts()
        {
            foreach (float aspect in Aspects)
            {
                float across = Mathf.Tan(MatchView.HorizontalFov * 0.5f * Mathf.Deg2Rad);
                float pixels = ArmPoses.CanvasHeight * 0.5f / (across / aspect);
                foreach ((string named, ArmPose pose) in Poses())
                {
                    List<Vector3> points = Arm(true, pose.LeftHand, pose.LeftFingers);
                    points.AddRange(Arm(false, pose.RightHand, pose.RightFingers));
                    foreach (Vector3 point in points)
                    {
                        Vector2? spot = ArmPoses.OnCanvas(point, MatchView.HorizontalFov, aspect);
                        if (spot == null)
                        {
                            continue;
                        }

                        Assert.That(
                            ArmPoses.Clear(spot.Value, aspect, Thick / point.z * pixels),
                            named + " covers a zone at " + spot.Value + " (" + point + ") in a window of " + aspect);
                    }
                }
            }
        }

        [Test]
        public void NoStrideOfARunCoversTheCrosshairOrTheReadouts()
        {
            foreach (float aspect in Aspects)
            {
                float across = Mathf.Tan(MatchView.HorizontalFov * 0.5f * Mathf.Deg2Rad);
                float pixels = ArmPoses.CanvasHeight * 0.5f / (across / aspect);
                for (int at = 0; at < 16; at++)
                {
                    ArmPose pose = ArmPoses.Swung(ArmPoses.Pose(ArmMove.AtRest), at / 16f, 1f);

                    // The ride is about the eye, the pose squashed toward it: as the pose has it, the ride is so much larger.
                    Vector3 ride = ArmPoses.Ride(at / 16f, 1f, 0f).Offset / ArmPoses.Squash;
                    List<Vector3> points = Arm(true, pose.LeftHand, pose.LeftFingers);
                    points.AddRange(Arm(false, pose.RightHand, pose.RightFingers));
                    foreach (Vector3 point in points)
                    {
                        Vector2? spot = ArmPoses.OnCanvas(point + ride, MatchView.HorizontalFov, aspect);
                        if (spot == null)
                        {
                            continue;
                        }

                        Assert.That(
                            ArmPoses.Clear(spot.Value, aspect, Thick / point.z * pixels),
                            "a stride at " + at + "/16 covers a zone at " + spot.Value + " in a window of " + aspect);
                    }
                }
            }
        }

        [Test]
        public void AtARunTheHandsPumpAndTheArmsDipWithEachFootfall()
        {
            ArmPose rest = ArmPoses.Pose(ArmMove.AtRest);
            ArmPose ahead = ArmPoses.Swung(rest, 0f, 1f);
            ArmPose behind = ArmPoses.Swung(rest, 0.5f, 1f);
            Assert.That(ahead.LeftHand.z - behind.LeftHand.z, Is.GreaterThan(0.1f), "the left hand pumps fore and aft");
            Assert.That(ahead.RightHand.z, Is.LessThan(rest.RightHand.z), "the right goes back as the left comes forward");
            Assert.That(ahead.LeftHand.y, Is.GreaterThan(behind.LeftHand.y), "a hand rises as it comes forward");

            // Down at each footfall, twice a stride, and swayed toward the foot down.
            Assert.That(ArmPoses.Ride(0.25f, 1f, 0f).Offset.y, Is.LessThan(-0.009f));
            Assert.That(ArmPoses.Ride(0.75f, 1f, 0f).Offset.y, Is.LessThan(-0.009f));
            Assert.That(ArmPoses.Ride(0f, 1f, 0f).Offset.y, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(ArmPoses.Ride(0.25f, 1f, 0f).Offset.x, Is.EqualTo(-ArmPoses.Ride(0.75f, 1f, 0f).Offset.x).Within(1e-4f));

            // Standing, only a breath moves them.
            for (int at = 0; at < 8; at++)
            {
                Assert.That(ArmPoses.Ride(at / 8f, 0f, at * 0.5f).Offset.magnitude, Is.LessThanOrEqualTo(ArmPoses.Breath + 1e-5f));
            }

            Assert.That(ArmPoses.Walks(ArmMove.Swim), Is.False, "no stride in the sea");
            Assert.That(ArmPoses.Walks(ArmMove.Brace), Is.True);
        }

        [Test]
        public void TheArmsTrailTheEyeAsItTurnsAndSettleUnderIt()
        {
            GameObject eye = new GameObject("eye");
            eye.transform.SetPositionAndRotation(new Vector3(4f, 1.6f, -3f), Quaternion.Euler(0f, 70f, 0f));
            FirstPersonArms arms = new FirstPersonArms(Kit(), eye.transform, new Material(Shader.Find("HDRP/Lit")), Rules());
            try
            {
                Dictionary<string, object> entry = new PlayerState(0).ToDict();
                arms.Show(0, entry, entry, 1f, false, 1f / 60f);
                Transform holder = arms.Person!.parent;
                eye.transform.rotation = Quaternion.Euler(0f, 100f, 0f);
                arms.Show(0, entry, entry, 1f, false, 1f / 60f);
                float trailing = Quaternion.Angle(holder.rotation, eye.transform.rotation);
                Assert.That(trailing, Is.GreaterThan(1f), "the arms keep up with a turn at once");
                Assert.That(trailing, Is.LessThanOrEqualTo(ArmPoses.MostLag + 0.01f), "the arms are left behind a turn");

                // Turning that way, the arms are behind: at less than the eye's new heading.
                Assert.That(holder.rotation.eulerAngles.y, Is.LessThan(100f));
                for (int frame = 0; frame < 60; frame++)
                {
                    arms.Show(0, entry, entry, 1f, false, 1f / 60f);
                }

                Assert.That(Quaternion.Angle(holder.rotation, eye.transform.rotation), Is.LessThan(0.5f), "the arms settle under the eye");
            }
            finally
            {
                arms.Destroy();
                Object.DestroyImmediate(eye);
            }
        }

        [Test]
        public void TheFistsAtRestAreInView()
        {
            ArmPose rest = ArmPoses.Pose(ArmMove.AtRest);
            foreach (Vector3 knuckles in new[] { rest.LeftHand + (rest.LeftFingers * 0.09f), rest.RightHand + (rest.RightFingers * 0.09f) })
            {
                Vector2 spot = ArmPoses.OnCanvas(knuckles, MatchView.HorizontalFov, 16f / 9f)!.Value;
                Assert.That(spot.y, Is.LessThan(ArmPoses.CanvasHeight - 40f), "a fist at rest shows over the bottom edge");
                Assert.That(spot.x, Is.InRange(0f, ArmPoses.CanvasHeight * 16f / 9f));
            }
        }

        [Test]
        public void AsDrawnNoPartOfTheArmsIsFurtherThanABodysRadius()
        {
            float radius = (float)Rules().BodyRadius;
            foreach ((string named, ArmPose pose) in Poses())
            {
                foreach (Vector3 point in new[]
                {
                    pose.LeftHand + (pose.LeftFingers * 0.2f), pose.RightHand + (pose.RightFingers * 0.2f),
                    ArmPoses.Shoulder(true), ArmPoses.Shoulder(false),
                })
                {
                    // A wall stands up from the deck: what matters is how far out across it.
                    float across = new Vector2(point.x, point.z).magnitude * ArmPoses.Squash;
                    Assert.That(across, Is.LessThan(radius), named + " reaches through a wall the body stands at");
                }
            }
        }

        [Test]
        public void SwimmingInTheOpenSeaTheHandsReachUnderItsFace()
        {
            ArmPose stroke = ArmPoses.Pose(ArmMove.Swim, 0f);
            foreach (float overSea in new[] { 0.1f, 0.2f, 0.3f, 0.45f, 0.7f })
            {
                float size = ArmPoses.SizeOf(ArmMove.Swim, false, overSea);
                foreach (Vector3 hand in new[] { stroke.LeftHand, stroke.RightHand })
                {
                    Assert.That((hand.y * size) + overSea, Is.LessThan(0f), "a hand lies on the sea " + overSea + " m under the eye");
                }
            }

            Assert.That(ArmPoses.SizeOf(ArmMove.Swim, true, 0.3f), Is.EqualTo(ArmPoses.Squash), "inside her, a wall is within reach");
            Assert.That(ArmPoses.SizeOf(ArmMove.AtRest, false, 0.3f), Is.EqualTo(ArmPoses.Squash), "only a stroke reaches into the sea");
            Assert.That(ArmPoses.SizeOf(ArmMove.Swim, false, -0.2f), Is.EqualTo(ArmPoses.Squash), "the eye under the sea");
        }

        [Test]
        public void OnEveryFigureEachHandComesToItsPlaceInItsSeatsCoat()
        {
            FigureKit kit = Kit();
            GameObject eye = new GameObject("eye");
            eye.transform.SetPositionAndRotation(new Vector3(4f, 1.6f, -3f), Quaternion.Euler(-15f, 70f, 0f));
            FirstPersonArms arms = new FirstPersonArms(kit, eye.transform, new Material(Shader.Find("HDRP/Lit")));
            try
            {
                // A seat of every figure: a man of middling build, a woman, a heavy man, a slight
                // one, a slender woman, a broad man and a fuller woman.
                foreach (int seat in new[] { 0, 1, 2, 3, 4, 5, 8 })
                {
                    FigureLook look = new FigureLook(seat);
                    foreach (ArmMove move in ArmPoses.Moves)
                    {
                        arms.Stage(seat, move, 0f, false);
                        ArmPose pose = ArmPoses.Pose(move);
                        Transform person = arms.Person!;
                        Transform holder = person.parent;
                        Animator animator = person.GetComponent<Animator>();
                        foreach (bool left in new[] { true, false })
                        {
                            Transform hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                            Transform middle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                            Vector3 wanted = left ? pose.LeftHand : pose.RightHand;
                            Vector3 at = holder.InverseTransformPoint(hand.position);
                            Assert.That((at - wanted).magnitude, Is.LessThan(0.01f), move + ": a hand short of its place, " + at + " for " + wanted);
                            Vector3 fingers = holder.InverseTransformDirection(middle.position - hand.position);
                            Assert.That(
                                Vector3.Angle(fingers, left ? pose.LeftFingers : pose.RightFingers), Is.LessThan(8f), move + ": a hand turned awry");
                        }
                    }

                    // Only the body and the seat's own clothes, dressed as its figure others see is; and no head.
                    Animator figure = arms.Person!.GetComponent<Animator>();
                    Assert.That(figure.GetBoneTransform(HumanBodyBones.Head).localScale.x, Is.LessThan(0.01f));
                    int worn = 0;
                    foreach (SkinnedMeshRenderer mesh in arms.Person!.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (mesh.name.EndsWith("sea excluder"))
                        {
                            continue;
                        }

                        Assert.That(look.OnArms(mesh.name), mesh.name + " is drawn on the arms");
                        Assert.That(mesh.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                        worn++;
                        GameObject other = Object.Instantiate(kit.Figure(look.Figure));
                        try
                        {
                            SkinnedMeshRenderer seen = other.transform.Find(mesh.name)?.GetComponent<SkinnedMeshRenderer>()
                                ?? System.Array.Find(other.GetComponentsInChildren<SkinnedMeshRenderer>(true), one => one.name == mesh.name);
                            SeatFigure.Dress(seen, kit, look);
                            Assert.That(mesh.sharedMaterials, Is.EqualTo(seen.sharedMaterials));
                            for (int slot = 0; slot < mesh.sharedMaterials.Length; slot++)
                            {
                                MaterialPropertyBlock own = new MaterialPropertyBlock();
                                MaterialPropertyBlock others = new MaterialPropertyBlock();
                                mesh.GetPropertyBlock(own, slot);
                                seen.GetPropertyBlock(others, slot);
                                Assert.That(own.GetColor("_BaseColor"), Is.EqualTo(others.GetColor("_BaseColor")), mesh.name + " is not in its seat's colours");
                            }
                        }
                        finally
                        {
                            Object.DestroyImmediate(other);
                        }
                    }

                    // A jacket's white cuffs show past its sleeves.
                    Assert.That(worn, Is.EqualTo(look.Outfit == "Jacket" ? 3 : 2), "the body and its coat");
                    if (look.IsWoman)
                    {
                        // Her own sleeves: the blouse is drawn, and in her seat's colour.
                        Assert.That(look.Outfit, Is.EqualTo(FigureLook.Blouse));
                    }
                }
            }
            finally
            {
                arms.Destroy();
                Object.DestroyImmediate(eye);
            }
        }
    }
}
