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

        /// <summary>
        /// Every figure — the person, the woman, the heavy, slight and broad men, the fuller and slender women — is a humanoid
        /// made to the sim's one body: the crown of its bare head at the body's height, its feet
        /// on the ground, nothing it wears over a deckhead the body clears. A figure is stood
        /// shorter only by its look's height, a share of that body.
        /// </summary>
        [Test]
        public void EveryFigureIsAHumanoidOfTheSimsHeight()
        {
            FigureKit kit = Kit();
            Assert.That(kit.Count, Is.EqualTo(FigureLook.Figures.Length), "a figure of every build");
            Assert.That(kit.Figure(FigureLook.Man), Is.SameAs(kit.Person));
            double height = Rules().BodyHeight;
            for (int figure = 0; figure < kit.Count; figure++)
            {
                GameObject person = kit.Figure(figure);
                string named = FigureLook.Figures[figure];
                Assert.That(person.name, Is.EqualTo(named));
                Animator animator = person.GetComponent<Animator>();
                Assert.That(animator, Is.Not.Null);
                Assert.That(animator.avatar.isValid && animator.avatar.isHuman, named + "'s rig is no humanoid");
                Assert.That(kit.LibraryScaleOf(figure), Is.InRange(0.8f, 1.3f), named + ": the library's figure against it");

                foreach (SkinnedMeshRenderer mesh in person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Bounds bounds = Stood(mesh);
                    if (mesh.name == "Body")
                    {
                        // The crown of the bare head is the sim's body height, and the eyes the camera's.
                        Assert.That(bounds.max.y, Is.EqualTo(height).Within(0.005), named + ": the body's crown");
                        Assert.That(Mathf.Abs(bounds.center.x), Is.LessThan(0.01f), named + ": the body stands on its middle line");
                    }

                    if (mesh.name == "Boots" || mesh.name == "Shoes")
                    {
                        Assert.That(bounds.min.y, Is.EqualTo(0.0).Within(0.03), named + ": " + mesh.name + " stand on the ground");
                    }

                    if (mesh.name == FigureLook.Skirt)
                    {
                        Assert.That(bounds.min.y, Is.InRange(0.05f, 0.2f), named + ": a skirt to the ankle, its hem off the ground");
                    }

                    Assert.That(bounds.max.y, Is.LessThan(height + 0.08), named + ": " + mesh.name + " stands under a deckhead a body clears");
                }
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
            for (int figure = 0; figure < kit.Count; figure++)
            {
                foreach (SkinnedMeshRenderer mesh in kit.Figure(figure).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    foreach (Material slot in mesh.sharedMaterials)
                    {
                        Assert.That(kit.Of(slot.name, 0), Is.Not.Null, "no material of " + FigureLook.Figures[figure] + "'s " + mesh.name + "'s " + slot.name);
                    }
                }
            }

            for (int skin = 0; skin < 6; skin++)
            {
                Assert.That(kit.Of(FigureLook.SkinSlot, skin)!.name, Does.Contain(skin < 3 ? "Skin" : "SkinWoman"), "skin " + skin);
            }
        }

        /// <summary>
        /// Who a seat is drawn as comes of the seat alone, and every seat wears what its figure
        /// has: of any eight seats in a row two or three are women, one a heavy man and one a
        /// slight one; no two of sixteen look the same; nobody stands taller than the sim's body,
        /// and a woman stands some 8 cm under a man.
        /// </summary>
        /// <summary>
        /// Every man is buttoned to the throat as in 1912, whatever his class: a hand in a
        /// collarless shirt closed to its neckband, under a waistcoat or braces and never both;
        /// a coat over a starched front, a stand collar, a tie and a waistcoat of its own cloth
        /// in its V; white cuffs at a jacket's sleeves; a bowler, not a flat cap, on a suit.
        /// Each piece is in the file of every man's build, skinned to the rig and with a
        /// material in the kit; no woman wears any.
        /// </summary>
        [Test]
        public void EveryManIsButtonedToTheThroat()
        {
            FigureKit kit = Kit();
            int vests = 0;
            int braces = 0;
            int bowlers = 0;
            for (int seat = 0; seat < FigureLook.Round; seat++)
            {
                FigureLook look = new FigureLook(seat);
                Dictionary<string, SkinnedMeshRenderer> meshes = new Dictionary<string, SkinnedMeshRenderer>();
                foreach (SkinnedMeshRenderer mesh in kit.Figure(look.Figure).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    meshes[mesh.name] = mesh;
                }

                HashSet<string> worn = new HashSet<string>();
                foreach (string mesh in meshes.Keys)
                {
                    if (!mesh.EndsWith(SeatFigure.Far) && look.Wears(mesh))
                    {
                        worn.Add(mesh);
                    }
                }

                if (look.IsWoman)
                {
                    Assert.That(worn.Overlaps(new[] { "HandBand", "SuitCollar", "JacketCollar", "SuitTie", FigureLook.Bowler }), Is.False, "seat " + seat + ": a woman in a man's collar");
                    continue;
                }

                string outfit = look.Outfit;
                Assert.That(worn, Does.Contain(outfit + "Front"), "seat " + seat + ": " + outfit + " open at the neck");
                Assert.That(worn, Does.Contain(outfit + (outfit == "Hand" ? "Band" : "Collar")), "seat " + seat + ": no collar or neckband");
                if (outfit == "Hand")
                {
                    Assert.That(look.Waistcoat ^ look.Braces, "seat " + seat + ": a waistcoat or braces, one of them");
                    Assert.That(worn.Contains("HandWaistcoat"), Is.EqualTo(look.Waistcoat), "seat " + seat);
                    Assert.That(worn.Contains("HandVested"), Is.EqualTo(look.Waistcoat), "seat " + seat + ": a waistcoat over the whole shirt");
                    Assert.That(worn.Contains("Hand"), Is.EqualTo(!look.Waistcoat), "seat " + seat + ": two shirts");
                    Assert.That(worn.Contains("Braces"), Is.EqualTo(look.Braces), "seat " + seat);
                    vests += look.Waistcoat ? 1 : 0;
                    braces += look.Braces ? 1 : 0;
                }
                else
                {
                    Assert.That(worn, Does.Contain(outfit + "Tie").And.Contain(outfit + "Waistcoat"), "seat " + seat + ": a coat without its tie and waistcoat");
                    Assert.That(worn.Contains("JacketCuffs"), Is.EqualTo(outfit == "Jacket"), "seat " + seat);
                }

                Assert.That(worn.Contains(FigureLook.Bowler), Is.EqualTo(look.Cap && outfit == "Suit"), "seat " + seat + ": a bowler");
                Assert.That(worn.Contains("Cap"), Is.EqualTo(look.Cap && outfit != "Suit"), "seat " + seat + ": a flat cap");
                bowlers += worn.Contains(FigureLook.Bowler) ? 1 : 0;
                foreach (string piece in worn)
                {
                    SkinnedMeshRenderer mesh = meshes[piece];
                    Assert.That(mesh.bones.Length, Is.GreaterThan(0), piece + " is not skinned to the rig");
                    Assert.That(mesh.sharedMesh.boneWeights.Length, Is.EqualTo(mesh.sharedMesh.vertexCount), piece + ": a corner no bone moves");
                    foreach (Material slot in mesh.sharedMaterials)
                    {
                        Assert.That(kit.Of(slot.name, look.Skin), Is.Not.Null, piece + "'s " + slot.name + " has no material in the kit");
                    }
                }
            }

            Assert.That(vests, Is.GreaterThan(0), "no hand in a waistcoat");
            Assert.That(braces, Is.GreaterThan(0), "no hand in braces");
            Assert.That(bowlers, Is.GreaterThan(0), "no bowler");
        }

        [Test]
        public void EverySeatWearsWhatItsFigureHas()
        {
            FigureKit kit = Kit();
            HashSet<string> seen = new HashSet<string>();
            for (int seat = 0; seat < FigureLook.Round; seat++)
            {
                FigureLook look = new FigureLook(seat);
                FigureLook again = new FigureLook(seat + FigureLook.Round);
                Assert.That(again.Figure == look.Figure && again.Outfit == look.Outfit && again.Skin == look.Skin, "seat " + seat + " is another person a round on");

                HashSet<string> meshes = new HashSet<string>();
                foreach (SkinnedMeshRenderer mesh in kit.Figure(look.Figure).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    meshes.Add(mesh.name);
                }

                Assert.That(meshes, Does.Contain(look.Outfit), "seat " + seat);
                Assert.That(meshes, Does.Contain(look.Feet), "seat " + seat);
                Assert.That(look.HairStyle == FigureLook.Bald || meshes.Contains(look.Cap ? look.HairStyle + FigureLook.Capped : look.HairStyle), "seat " + seat + "'s hair");
                int worn = 0;
                foreach (string mesh in meshes)
                {
                    worn += !mesh.EndsWith(SeatFigure.Far) && look.Wears(mesh) ? 1 : 0;
                }

                // Body, clothes, feet, hair, and what it wears besides: a cap, a hat, braces, a skirt,
                // and a man's collar or neckband, the front it closes, a tie and a waistcoat.
                Assert.That(worn, Is.InRange(4, 10), "seat " + seat + " wears " + worn + " meshes");
                Assert.That(look.IsWoman, Is.EqualTo(look.Outfit == FigureLook.Blouse && meshes.Contains(FigureLook.Skirt)), "seat " + seat);
                Assert.That(look.Skin, Is.InRange(look.IsWoman ? 3 : 0, look.IsWoman ? 5 : 2), "seat " + seat + "'s skin");
                Assert.That(look.Height, Is.LessThanOrEqualTo(1f), "nobody is taller than the sim's body");
                Assert.That(look.Height, look.IsWoman ? Is.InRange(0.92f, 0.96f) : Is.InRange(0.96f, 1f), "seat " + seat + "'s height");
                Assert.That(seen.Add(look.Figure + look.Outfit + look.Upper + look.Cap + look.Skin), "two seats look the same: " + seat);
            }

            for (int first = 0; first + 8 <= FigureLook.Round; first++)
            {
                int women = 0;
                int stout = 0;
                int slight = 0;
                for (int seat = first; seat < first + 8; seat++)
                {
                    int figure = new FigureLook(seat).Figure;
                    women += FigureLook.WomanOf(figure) ? 1 : 0;
                    stout += figure == FigureLook.Stout ? 1 : 0;
                    slight += figure == FigureLook.Slight ? 1 : 0;
                }

                Assert.That(women, Is.InRange(2, 3), "women of seats " + first + " on");
                Assert.That(stout, Is.GreaterThanOrEqualTo(1), "a heavy man of seats " + first + " on");
                Assert.That(slight, Is.GreaterThanOrEqualTo(1), "a slight man of seats " + first + " on");
            }

            // Every build is someone's: no body is made that no seat is drawn as.
            HashSet<int> builds = new HashSet<int>();
            for (int seat = 0; seat < FigureLook.Round; seat++)
            {
                builds.Add(new FigureLook(seat).Figure);
            }

            Assert.That(builds.Count, Is.EqualTo(FigureLook.Figures.Length), "a build no seat is drawn as");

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
        /// <summary>
        /// No two seats of a build wear the same face: every figure's body carries every shape
        /// of FigureLook.Faces, and the seats drawn as one build each take a face, a head of
        /// hair of their own.
        /// </summary>
        [Test]
        public void NoTwoSeatsOfABuildHaveOneFace()
        {
            FigureKit kit = Kit();
            for (int figure = 0; figure < kit.Count; figure++)
            {
                SkinnedMeshRenderer? body = null;
                foreach (SkinnedMeshRenderer mesh in kit.Figure(figure).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    body = mesh.name == "Body" ? mesh : body;
                }

                Assert.That(body, Is.Not.Null, FigureLook.Figures[figure]);
                foreach (string[] group in FigureLook.Faces)
                {
                    foreach (string shape in group)
                    {
                        Assert.That(body!.sharedMesh.GetBlendShapeIndex(shape), Is.GreaterThanOrEqualTo(0), FigureLook.Figures[figure] + " has no " + shape);
                    }
                }
            }

            HashSet<string> seen = new HashSet<string>();
            for (int seat = 0; seat < FigureLook.Round; seat++)
            {
                FigureLook look = new FigureLook(seat);
                string face = look.Figure + look.HairStyle;
                foreach (string[] group in FigureLook.Faces)
                {
                    foreach (string shape in group)
                    {
                        face += look.Face(shape) > 0f ? shape : "";
                    }
                }

                Assert.That(seen.Add(face), "seat " + seat + " has the face of another of its build: " + face);
            }
        }

        [Test]
        public void AFootOnTheGroundStaysWhereItIsPutDown()
        {
            // A man of middling build, a woman, a heavy man, a slight one, a slender woman, a
            // broad man and a fuller woman.
            foreach (int seat in new[] { 0, 1, 2, 3, 4, 5, 8 })
            {
                Strides(seat);
            }
        }

        private static void Strides(int seat)
        {
            FigureKit kit = Kit();
            GameObject parent = new GameObject("parent");
            SeatFigure figure = new SeatFigure(kit, new FigureLook(seat), parent.transform, "Figure " + seat, seat);
            string who = FigureLook.Figures[new FigureLook(seat).Figure];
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

                        Assert.That(bearing, Is.GreaterThan(samples / 8), who + "'s " + move + ": the " + bone + " is never down");
                        float rate = back / bearing;
                        TestContext.WriteLine(who + " " + move + " " + bone + ": " + rate.ToString("F2") + " m back a round, a stride of " + stride.ToString("F2"));
                        Assert.That(rate / stride, Is.InRange(0.85f, 1.18f), who + "'s " + move + ": the " + bone + " skates, going back " + rate + " m a round against a stride of " + stride);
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
                    Assert.That(neck.position.y, Is.EqualTo(0.4f - SeatFigure.SwimLine).Within(0.01f), move + ": the collar against the sea, 0.4 m up");
                }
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

        /// <summary>
        /// Scrambling up a face too steep to stand on, a figure crawls on hands and feet; hanging
        /// by a railing or a deck edge, on her deck or off her, it climbs (the Rust game's ADR 0106).
        /// </summary>
        [Test]
        public void AScramblerCrawlsAndAHangerClimbs()
        {
            PlayerState seat = new PlayerState(1);
            seat.Scrambling = true;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.5, false), Is.EqualTo(FigureMove.Crawl));
            seat.Scrambling = false;
            seat.Hang = HangHolds.Railing(2);
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Climb), "held from her deck");
            seat.Body = PlayerState.PlayerBody.Airborne;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Climb), "off her");
            seat.Hang = HangHolds.Edge(0, 2);
            seat.ClimbLeft = 3;
            Assert.That(FigureMoves.Of(seat.ToDict(), 0.0, false), Is.EqualTo(FigureMove.Climb), "pulling itself up");
        }
    }
}
