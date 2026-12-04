using UnityEngine;
using UnityEngine.Animations;

namespace SinkingShip.Game
{
    /// <summary>
    /// The pass of a seat's own arms over its figure's pose (FirstPersonArms): each hand to
    /// its wrist's place and turn in the world by the humanoid's own reach, its elbow bending
    /// toward a hint, and its fingers closed into a fist or opened and spread — the rig's
    /// muscles, so any humanoid takes it.
    /// </summary>
    public struct ArmsJob : IAnimationJob
    {
        /// <summary>The finger muscle's value of a finger curled into a fist, and of one held open: long, with a little of a relaxed hand's curl.</summary>
        public const float Curled = -1f;
        public const float Open = 0.5f;

        /// <summary>The thumb's spread muscle in a fist: swung across its front, over the index finger.</summary>
        public const float ThumbTucked = 1f;

        private static readonly HumanPartDof[] LeftFingers =
        {
            HumanPartDof.LeftThumb, HumanPartDof.LeftIndex, HumanPartDof.LeftMiddle, HumanPartDof.LeftRing, HumanPartDof.LeftLittle,
        };

        private static readonly HumanPartDof[] RightFingers =
        {
            HumanPartDof.RightThumb, HumanPartDof.RightIndex, HumanPartDof.RightMiddle, HumanPartDof.RightRing, HumanPartDof.RightLittle,
        };

        public Vector3 LeftHand;
        public Vector3 RightHand;
        public Quaternion LeftTurn;
        public Quaternion RightTurn;
        public Vector3 LeftElbow;
        public Vector3 RightElbow;

        /// <summary>How much the hands are turned as told, 0 to 1: none while the rig's own turn is measured.</summary>
        public float Turned;
        public float LeftFist;
        public float RightFist;
        public float Spread;

        public void ProcessRootMotion(AnimationStream stream)
        {
        }

        public void ProcessAnimation(AnimationStream stream)
        {
            if (!stream.isHumanStream)
            {
                return;
            }

            AnimationHumanStream human = stream.AsHuman();
            Fingers(human, LeftFingers, LeftFist, Spread);
            Fingers(human, RightFingers, RightFist, Spread);
            Reach(human, AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, LeftHand, LeftTurn, LeftElbow);
            Reach(human, AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, RightHand, RightTurn, RightElbow);
            human.SolveIK();
        }

        private void Reach(AnimationHumanStream human, AvatarIKGoal goal, AvatarIKHint hint, Vector3 wrist, Quaternion turn, Vector3 elbow)
        {
            human.SetGoalPosition(goal, wrist);
            human.SetGoalWeightPosition(goal, 1f);
            human.SetGoalRotation(goal, turn);
            human.SetGoalWeightRotation(goal, Turned);
            human.SetHintPosition(hint, elbow);
            human.SetHintWeightPosition(hint, 1f);
        }

        private static void Fingers(AnimationHumanStream human, HumanPartDof[] fingers, float fist, float spread)
        {
            for (int finger = 0; finger < fingers.Length; finger++)
            {
                // Each finger curls from open to its fist; the thumb as far, and swung in across the
                // fist's front so it lies over the index finger and stands out from none of it.
                float curl = Mathf.Lerp(Open, Curled, fist);
                human.SetMuscle(new MuscleHandle(fingers[finger], FingerDof.ProximalDownUp), curl);
                human.SetMuscle(new MuscleHandle(fingers[finger], FingerDof.IntermediateCloseOpen), curl);
                human.SetMuscle(new MuscleHandle(fingers[finger], FingerDof.DistalCloseOpen), curl);

                // Spread: the index and the thumb out one way, the ring and the little finger the other.
                float splay = finger < 2 ? 1f : finger == 2 ? 0f : -1f;
                float aside = splay * spread * (1f - fist);
                human.SetMuscle(new MuscleHandle(fingers[finger], FingerDof.ProximalInOut), finger == 0 ? Mathf.Lerp(aside, ThumbTucked, fist) : aside);
            }
        }
    }
}
