using NUnit.Framework;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A woman's skirt hangs from her hips (SkirtHang, #229): every woman has its bones and no
    /// man does; leaned over, its hem still lies under her hips and not along her lean; and a
    /// leg thrown back in a stride stays inside its hem where the shin crosses it.
    /// </summary>
    public class SkirtTests
    {
        private static FigureKit Kit()
        {
            FigureKit? kit = AssetDatabase.LoadAssetAtPath<FigureKit>("Assets/Art/Figures/FigureKit.asset");
            Assert.That(kit, Is.Not.Null, "no FigureKit.asset: make scene");
            return kit!;
        }

        /// <summary>Her right, the way a leg is thrown back about: across from her front, which the front of her skirt hangs toward.</summary>
        private static Vector3 Right(GameObject figure)
        {
            Vector3 front = Bone(figure, SkirtHang.Prefix + "00" + SkirtHang.Hem).position - Bone(figure, SkirtHang.Prefix + "00").position;
            front.y = 0f;
            return Vector3.Cross(Vector3.up, front.normalized);
        }

        private static Transform Bone(GameObject figure, string named)
        {
            foreach (Transform bone in figure.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == named)
                {
                    return bone;
                }
            }

            Assert.Fail("no bone " + named);
            return null!;
        }

        [Test]
        public void EveryWomanAndNoManWearsASkirtThatHangs()
        {
            FigureKit kit = Kit();
            for (int figure = 0; figure < kit.Count; figure++)
            {
                GameObject made = Object.Instantiate(kit.Figure(figure));
                try
                {
                    Assert.That(SkirtHang.Of(made.transform) != null, Is.EqualTo(FigureLook.WomanOf(figure)), FigureLook.Figures[figure]);
                }
                finally
                {
                    Object.DestroyImmediate(made);
                }
            }
        }

        /// <summary>
        /// Her hips tipped forward 25 degrees over legs that hang as they did, as a run leans her:
        /// the middle of the hem stays within a hand of under her hips, where a skirt swung with
        /// them would stand a third of a metre off.
        /// </summary>
        [Test]
        public void ASkirtHangsUnderHerHipsAsSheLeans()
        {
            FigureKit kit = Kit();
            for (int figure = 0; figure < kit.Count; figure++)
            {
                if (!FigureLook.WomanOf(figure))
                {
                    continue;
                }

                GameObject made = Object.Instantiate(kit.Figure(figure));
                try
                {
                    made.GetComponent<Animator>().enabled = false;
                    Transform pelvis = Bone(made, "pelvis");
                    Vector3 hips = pelvis.position;
                    Vector3 right = Right(made);
                    // The pelvis tipped forward and the thighs back again, so her legs hang as they did.
                    pelvis.rotation = Quaternion.AngleAxis(25f, right) * pelvis.rotation;
                    foreach (string thigh in new[] { "thigh_l", "thigh_r" })
                    {
                        Transform leg = Bone(made, thigh);
                        leg.rotation = Quaternion.AngleAxis(-25f, right) * leg.rotation;
                    }

                    SkirtHang skirt = SkirtHang.Of(made.transform)!;
                    skirt.Hang(false);
                    Vector3 middle = Vector3.zero;
                    for (int at = 0; at < 8; at++)
                    {
                        middle += Bone(made, SkirtHang.Prefix + at.ToString("00") + SkirtHang.Hem).position / 8f;
                    }

                    Vector3 across = middle - hips;
                    across.y = 0f;
                    Assert.That(across.magnitude, Is.LessThan(0.12f), FigureLook.Figures[figure] + ": the hem's middle off from under her hips");
                }
                finally
                {
                    Object.DestroyImmediate(made);
                }
            }
        }

        /// <summary>
        /// Her right thigh thrown back 30 degrees and its knee bent 60: the back of her hem stands
        /// behind where that shin crosses its height.
        /// </summary>
        [Test]
        public void ALegThrownBackStaysUnderTheHem()
        {
            FigureKit kit = Kit();
            GameObject made = Object.Instantiate(kit.Figure(FigureLook.Figures.Length > 1 ? 1 : 0));
            try
            {
                made.GetComponent<Animator>().enabled = false;
                Vector3 side = Right(made);
                Vector3 back = Vector3.Cross(Vector3.up, side);
                Transform thigh = Bone(made, "thigh_r");
                Transform calf = Bone(made, "calf_r");
                Transform foot = Bone(made, "foot_r");
                thigh.rotation = Quaternion.AngleAxis(30f, side) * thigh.rotation;
                calf.rotation = Quaternion.AngleAxis(60f, side) * calf.rotation;
                SkirtHang skirt = SkirtHang.Of(made.transform)!;
                skirt.Hang(false);
                Transform hem = Bone(made, SkirtHang.Prefix + "04" + SkirtHang.Hem);
                float height = hem.position.y;
                Vector3 knee = calf.position;
                Vector3 ankle = foot.position;
                Vector3 shin = knee.y > height && ankle.y < height
                    ? Vector3.Lerp(knee, ankle, (knee.y - height) / (knee.y - ankle.y))
                    : (ankle.y > knee.y ? knee : ankle);
                Assert.That(Vector3.Dot(hem.position - shin, back), Is.GreaterThan(0f), "the back of the hem in front of her shin");
            }
            finally
            {
                Object.DestroyImmediate(made);
            }
        }
    }
}
