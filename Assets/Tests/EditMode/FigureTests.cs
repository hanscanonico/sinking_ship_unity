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
    /// its feet on the ground and looking along +Z, every move has a clip, everything it may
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

                    // A shoe is longer ahead of the ankle than behind it: the person looks along +Z.
                    Assert.That(bounds.max.z, Is.GreaterThan(-bounds.min.z), mesh.name + " point ahead");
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
