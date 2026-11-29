using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Where the two hands of a seat's own arms are, as its eye has them: each wrist in
    /// metres from the eye — x to the right of the view, y up it, z ahead —, the way its
    /// fingers point and its palm faces, and how far it is closed (0 an open hand, 1 a fist)
    /// and its fingers spread.
    /// </summary>
    public readonly struct ArmPose
    {
        public readonly Vector3 LeftHand;
        public readonly Vector3 RightHand;
        public readonly Vector3 LeftFingers;
        public readonly Vector3 RightFingers;
        public readonly Vector3 LeftPalm;
        public readonly Vector3 RightPalm;
        public readonly float LeftFist;
        public readonly float RightFist;
        public readonly float Spread;

        public ArmPose(
            Vector3 leftHand,
            Vector3 rightHand,
            Vector3 leftFingers,
            Vector3 rightFingers,
            Vector3 leftPalm,
            Vector3 rightPalm,
            float leftFist,
            float rightFist,
            float spread)
        {
            LeftHand = leftHand;
            RightHand = rightHand;
            LeftFingers = leftFingers.normalized;
            RightFingers = rightFingers.normalized;
            LeftPalm = leftPalm.normalized;
            RightPalm = rightPalm.normalized;
            LeftFist = leftFist;
            RightFist = rightFist;
            Spread = spread;
        }

        /// <summary>A pose mirrored left for right across the middle of the view: the right hand's numbers from the left's.</summary>
        public static ArmPose Mirrored(Vector3 leftHand, Vector3 leftFingers, Vector3 leftPalm, float fist, float spread)
        {
            return new ArmPose(leftHand, Mirror(leftHand), leftFingers, Mirror(leftFingers), leftPalm, Mirror(leftPalm), fist, fist, spread);
        }

        public static Vector3 Mirror(Vector3 left)
        {
            return new Vector3(-left.x, left.y, left.z);
        }

        /// <summary>The way from one pose to another, a share of it: what is drawn while one move gives way to the next.</summary>
        public static ArmPose Lerp(ArmPose from, ArmPose to, float share)
        {
            return new ArmPose(
                Vector3.Lerp(from.LeftHand, to.LeftHand, share),
                Vector3.Lerp(from.RightHand, to.RightHand, share),
                Vector3.Slerp(from.LeftFingers, to.LeftFingers, share),
                Vector3.Slerp(from.RightFingers, to.RightFingers, share),
                Vector3.Slerp(from.LeftPalm, to.LeftPalm, share),
                Vector3.Slerp(from.RightPalm, to.RightPalm, share),
                Mathf.Lerp(from.LeftFist, to.LeftFist, share),
                Mathf.Lerp(from.RightFist, to.RightFist, share),
                Mathf.Lerp(from.Spread, to.Spread, share));
        }

        /// <summary>The same pose with both hands moved by so much each, as a stride swings them.</summary>
        public ArmPose Swung(Vector3 left, Vector3 right)
        {
            return new ArmPose(
                LeftHand + left, RightHand + right, LeftFingers, RightFingers, LeftPalm, RightPalm, LeftFist, RightFist, Spread);
        }
    }
}
