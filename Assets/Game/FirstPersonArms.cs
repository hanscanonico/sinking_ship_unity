using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// Your own arms in first person (D14), the Godot game's FirstPersonArms: the sleeves and
    /// hands of the seat looked out of, on that seat's own person dressed as its look has it
    /// (FigureLook) — the coat others see it in, its skin —, hung from the eyes by its
    /// shoulders and held upright under them, so only sleeves and hands come into view. It is
    /// posed from the seat's two snapshot entries (D5) and drives nothing, in poses of its own
    /// framed for the eye (ArmPoses): each hand put at its wrist's place by the humanoid's own
    /// reach (ArmsJob), its elbow hanging down, its fingers closed or spread by the rig's
    /// muscles, over the person's standing clip. Its head is drawn at nothing, and it casts
    /// no shadow.
    ///
    /// It rides the body under it (Ride): its fists pump with a stride and the arms dip at each
    /// footfall and sway with it, at the pace the seat goes across the deck, eased in and out;
    /// standing they breathe; and as the eye turns they trail it a few degrees and catch up.
    ///
    /// It is drawn squashed toward the eye (ArmPoses.Squash): the picture is the same, but no
    /// part of it is further off than a body's radius, so a wall the body stands against never
    /// comes between the eye and its hands. Swimming in the open sea it is drawn as large as
    /// brings its hands under the sea's face (ArmPoses.SizeOf), the sea drawn over them
    /// and their colours laid under the sea's (UnderSea), so they are seen through the water
    /// and do not lie on it.
    /// Inside her it keeps the sea off itself as a body does, by a copy of its meshes in the
    /// sea's excluder.
    ///
    /// A shove coming shows on its hands as on anyone's, at half the glow (SeatCharge): warm
    /// through a wind-up, throbbing hotter through a charge, flaring as the shove lands; and
    /// while a charge is held, sparks rise off its fists and spread away from the eye.
    /// </summary>
    public sealed class FirstPersonArms
    {
        /// <summary>The share of its size a head is drawn at: none.</summary>
        public const float NoHead = 1e-4f;

        /// <summary>Degrees each joint of a finger closes past the rig's own fist.</summary>
        public const float FistBeyond = 28f;

        private readonly FigureKit _kit;
        private readonly Material _excluder;
        private readonly Transform _holder;
        private readonly SeatCharge _charge;
        private readonly BrawlRules? _rules;

        private GameObject? _root;
        private int _look = -1;
        private PlayableGraph _graph;
        private AnimationScriptPlayable _pass;
        private ArmsJob _job;
        private Transform _head = null!;
        private Transform _leftHand = null!;
        private Transform _rightHand = null!;
        private Transform _leftUpper = null!;
        private Transform _rightUpper = null!;
        private Transform[] _leftFingers = Array.Empty<Transform>();
        private Transform[] _rightFingers = Array.Empty<Transform>();
        private readonly List<Renderer> _drawn = new List<Renderer>();
        private readonly List<Renderer> _unsea = new List<Renderer>();

        /// <summary>The share of their size the arms are drawn at now (ArmPoses.SizeOf), eased as the pose is.</summary>
        private float _squash = ArmPoses.Squash;

        /// <summary>How far the sea's colour lies over the arms now, 0 to 1: under the open sea's face, in a stroke.</summary>
        private float _soaked;

        /// <summary>The soaking last put on the arms' colours.</summary>
        private float _soakedShown;

        /// <summary>Each slot of the arms' meshes and the colour its look tints it.</summary>
        private readonly List<(Renderer Mesh, int Slot, Color Tint)> _tints = new List<(Renderer, int, Color)>();

        private readonly MaterialPropertyBlock _soak = new MaterialPropertyBlock();

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>
        /// The colour the arms take under the open sea's face, a stroke's depth of it between
        /// them and the eye: the sea's clear water is drawn over them, but only so dark, grey
        /// and a little toward the sea's deep green-blue do they read as under it and not as
        /// pale cut-outs lying on it. It multiplies each slot's own tint, so the skin's and the
        /// sleeve's shading stays.
        /// </summary>
        public static readonly Color UnderSea = new Color(0.25f, 0.3f, 0.32f);

        /// <summary>The middle of the shoulders in the person's own space, as it stands.</summary>
        private Vector3 _shoulders;

        /// <summary>Each hand's bone's turn at a goal turned not at all, and its fingers' and palm's ways at a turn of none.</summary>
        private Quaternion _leftRig = Quaternion.identity;
        private Quaternion _rightRig = Quaternion.identity;
        private Quaternion _leftAxes = Quaternion.identity;
        private Quaternion _rightAxes = Quaternion.identity;

        private ArmPose _shown;
        private bool _posed;
        private float _stroke;
        private float _stride;

        /// <summary>The share of a run's pace the arms walk at now, eased; and seconds into their breathing.</summary>
        private float _pace;
        private float _breathing;

        /// <summary>How far the arms trail the eye now, as it turns, and the eye's turn they last saw.</summary>
        private Quaternion _lag = Quaternion.identity;
        private Quaternion _eyeWas = Quaternion.identity;
        private bool _eyeSeen;
        private uint _layers;
        private bool _shownNow;

        /// <summary>Hangs the arms from the eyes; none are drawn until a seat's are shown.</summary>
        public FirstPersonArms(FigureKit kit, Transform eyes, Material excluder, BrawlRules? rules = null)
        {
            _kit = kit;
            _excluder = excluder;
            _rules = rules;
            _holder = new GameObject("Own arms").transform;
            _holder.SetParent(eyes, false);
            _holder.localScale = Vector3.one * ArmPoses.Squash;
            _charge = new SeatCharge(kit, _holder, true, 0, "Own arms");
        }

        /// <summary>A shove coming, as the arms show it now (SeatCharge): what the tests look at.</summary>
        public SeatCharge Charge => _charge;

        /// <summary>Whether a seat's arms are drawn now.</summary>
        public bool Shown => _shownNow;

        /// <summary>The person the arms are on, while there is one: what the tests stand it by.</summary>
        public Transform? Person => _root != null ? _root.transform : null;

        public void Hide()
        {
            if (_root != null && _shownNow)
            {
                _root.SetActive(false);
            }

            _charge.Hide();

            _shownNow = false;
            _posed = false;
            _eyeSeen = false;
        }

        public void Destroy()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }

            _charge.Destroy();
            if (_holder != null)
            {
                Gone(_holder.gameObject);
            }
        }

        /// <summary>
        /// Shows a seat's arms at the moment a share of the way from one of its snapshot
        /// entries to the next, so many seconds on from the last frame, inside her or not, the
        /// eye so high over the sea's face.
        /// </summary>
        public void Show(int seat, Dictionary<string, object> then, Dictionary<string, object> now, float alpha, bool inside, float seconds, float overSea = 0f)
        {
            Vec3 velocity = ((Vec3)then["vel"]).Lerp((Vec3)now["vel"], alpha);
            float speed = (float)Math.Sqrt((velocity.X * velocity.X) + (velocity.Z * velocity.Z));
            ArmMove move = ArmPoses.Of(now);
            float stroke = speed >= FigureMoves.SwimFrom ? ArmPoses.StrokeSeconds : ArmPoses.TreadSeconds;
            _stroke = move == ArmMove.Swim ? Mathf.Repeat(_stroke + (seconds / stroke), 1f) : 0f;

            // The pace eases in and out, so a stride starts and dies away rather than snapping;
            // the stride runs on at the pace's own cadence, a slower step a shorter one.
            float pace = ArmPoses.Walks(move) ? ArmPoses.Pace(speed) : 0f;
            _pace = _posed ? Mathf.Lerp(_pace, pace, 1f - Mathf.Exp(-seconds / ArmPoses.PaceEase)) : pace;
            float cadence = Mathf.Lerp(0.6f, 1f, _pace) * ArmPoses.RunPace / ArmPoses.StrideLength;
            _stride = Mathf.Repeat(_stride + (_pace > 0.01f ? cadence * seconds : 0f), 1f);
            _breathing = Mathf.Repeat(_breathing + seconds, ArmPoses.BreathSeconds);
            ArmPose wanted = ArmPoses.Pose(move, _stroke);
            if (move == ArmMove.AtRest)
            {
                wanted = ArmPoses.Swung(wanted, _stride, _pace);
            }

            Ride(seconds);
            float easing = 1f - Mathf.Exp(-seconds / ArmPoses.Blend(move));
            _shown = _posed ? ArmPose.Lerp(_shown, wanted, easing) : wanted;
            _squash = _posed ? Mathf.Lerp(_squash, ArmPoses.SizeOf(move, inside, overSea), easing) : ArmPoses.SizeOf(move, inside, overSea);
            float soaked = ArmPoses.SizeOf(move, inside, overSea) > ArmPoses.Squash ? 1f : 0f;
            _soaked = _posed ? Mathf.Lerp(_soaked, soaked, easing) : soaked;
            _posed = true;
            Draw(seat, _shown, inside);
            int charge = (int)now["charge"];
            float fill = _rules != null ? ChargeLook.Filled(now, _rules) : (charge > 0 ? 1f : 0f);
            _charge.Show(ChargeLook.Action(now), charge, fill, 0f, seconds);
        }

        /// <summary>
        /// Rides the arms on the body under them: trailing the eye as it turns — held where they
        /// were in the world, then eased back under it, never further than MostLag —, dipped and
        /// swayed with each footfall of a stride, and breathing standing still (ArmPoses.Ride).
        /// </summary>
        private void Ride(float seconds)
        {
            Quaternion eye = _holder.parent.rotation;
            if (_eyeSeen && seconds > 0f)
            {
                _lag = Quaternion.Inverse(eye) * _eyeWas * _lag;
                _lag = Quaternion.Slerp(_lag, Quaternion.identity, 1f - Mathf.Exp(-seconds / ArmPoses.LookLag));
                _lag.ToAngleAxis(out float angle, out Vector3 axis);
                angle = angle > 180f ? angle - 360f : angle;
                if (Mathf.Abs(angle) > ArmPoses.MostLag)
                {
                    _lag = Quaternion.AngleAxis(Mathf.Sign(angle) * ArmPoses.MostLag, axis);
                }
            }
            else
            {
                _lag = Quaternion.identity;
            }

            _eyeWas = eye;
            _eyeSeen = true;
            (Vector3 offset, float roll) = ArmPoses.Ride(_stride, _pace, _breathing);
            _holder.localPosition = offset;
            _holder.localRotation = _lag * Quaternion.Euler(0f, 0f, roll);
        }

        /// <summary>Shows a seat's arms still in a move's pose, a stroke a share of the way round, the eye so high over the sea's face: a picture's.</summary>
        public void Stage(int seat, ArmMove move, float stroke, bool inside, float overSea = 0f)
        {
            _holder.localPosition = Vector3.zero;
            _holder.localRotation = Quaternion.identity;
            _eyeSeen = false;
            _shown = ArmPoses.Pose(move, stroke);
            _squash = ArmPoses.SizeOf(move, inside, overSea);
            _soaked = _squash > ArmPoses.Squash ? 1f : 0f;
            _posed = true;
            Draw(seat, _shown, inside);

            // A charge staged is a full one; the rest show the glow of the shove's part they draw.
            PlayerState.PlayerAction action = move == ArmMove.Charge ? PlayerState.PlayerAction.Charge
                : move == ArmMove.Windup ? PlayerState.PlayerAction.Windup
                : move == ArmMove.Shove ? PlayerState.PlayerAction.Active
                : PlayerState.PlayerAction.Idle;
            _charge.Show(action, action == PlayerState.PlayerAction.Charge ? 1 : 0, action == PlayerState.PlayerAction.Charge ? 1f : 0f, 0f, Time.deltaTime);
        }

        private void Draw(int seat, ArmPose pose, bool inside)
        {
            FigureLook look = new FigureLook(seat);
            int lookAt = ((seat % FigureLook.Round) + FigureLook.Round) % FigureLook.Round;
            if (_root == null || lookAt != _look)
            {
                Make(look);
                _look = lookAt;
            }

            if (!_shownNow)
            {
                _root!.SetActive(true);
                _shownNow = true;
            }

            _holder.localScale = Vector3.one * _squash;
            if (Mathf.Abs(_soaked - _soakedShown) > 0.002f)
            {
                Soak(_soaked);
            }

            Transform root = _root!.transform;
            root.localRotation = Quaternion.identity;
            root.localPosition = ArmPoses.Shoulders - _shoulders;
            _job.LeftHand = _holder.TransformPoint(pose.LeftHand);
            _job.RightHand = _holder.TransformPoint(pose.RightHand);
            _job.LeftElbow = _holder.TransformPoint(Hint(true, pose.LeftHand));
            _job.RightElbow = _holder.TransformPoint(Hint(false, pose.RightHand));
            _job.LeftTurn = Turn(pose.LeftFingers, pose.LeftPalm, _leftAxes, _leftRig);
            _job.RightTurn = Turn(pose.RightFingers, pose.RightPalm, _rightAxes, _rightRig);
            _job.Turned = 1f;
            _job.LeftFist = pose.LeftFist;
            _job.RightFist = pose.RightFist;
            _job.Spread = pose.Spread;
            Evaluate();
            Close(_leftFingers, pose.LeftFingers, pose.LeftPalm, pose.LeftFist);
            Close(_rightFingers, pose.RightFingers, pose.RightPalm, pose.RightFist);

            uint layers = inside ? MatchView.Indoors : MatchView.OpenAir;
            if (layers != _layers)
            {
                _layers = layers;
                foreach (Renderer drawn in _drawn)
                {
                    drawn.renderingLayerMask = layers;
                }
            }

            foreach (Renderer kept in _unsea)
            {
                kept.enabled = inside;
            }
        }

        /// <summary>Lays the sea's colour so far over each slot's own tint, its glow left as it is.</summary>
        private void Soak(float soaked)
        {
            Color under = Color.Lerp(Color.white, UnderSea, soaked);
            foreach ((Renderer mesh, int slot, Color tint) in _tints)
            {
                mesh.GetPropertyBlock(_soak, slot);
                _soak.SetColor(BaseColor, new Color(tint.r * under.r, tint.g * under.g, tint.b * under.b, tint.a));
                mesh.SetPropertyBlock(_soak, slot);
            }

            _soakedShown = soaked;
        }

        /// <summary>Where an elbow is drawn toward: down from its shoulder, halfway to its wrist.</summary>
        private static Vector3 Hint(bool left, Vector3 wrist)
        {
            Vector3 shoulder = ArmPoses.Shoulder(left);
            Vector3 bend = left ? ArmPoses.LeftElbow : ArmPose.Mirror(ArmPoses.LeftElbow);
            return Vector3.Lerp(shoulder, wrist, 0.5f) + (bend.normalized * 0.3f);
        }

        /// <summary>
        /// The goal turn that brings a hand's fingers to point and its palm to face the ways
        /// given in the eye's space: the bone's turn wanted, less the rig's own at a goal of none.
        /// </summary>
        private Quaternion Turn(Vector3 fingers, Vector3 palm, Quaternion axes, Quaternion rig)
        {
            Quaternion wanted = Quaternion.LookRotation(_holder.TransformDirection(fingers), _holder.TransformDirection(palm));
            return wanted * Quaternion.Inverse(axes) * Quaternion.Inverse(rig);
        }

        /// <summary>
        /// Closes a hand's four fingers further than the rig's muscles reach, each joint the
        /// same way toward the palm, so a fist is a fist and not a claw.
        /// </summary>
        private void Close(Transform[] fingers, Vector3 along, Vector3 palm, float fist)
        {
            if (fist <= 0f || fingers.Length == 0)
            {
                return;
            }

            Vector3 axis = Vector3.Cross(_holder.TransformDirection(along), _holder.TransformDirection(palm));
            Quaternion closer = Quaternion.AngleAxis(FistBeyond * fist, axis.normalized);
            foreach (Transform joint in fingers)
            {
                joint.rotation = closer * joint.rotation;
            }
        }

        private void Evaluate()
        {
            _pass.SetJobData(_job);
            _graph.Evaluate(0f);
            _head.localScale = Vector3.one * NoHead;
        }

        /// <summary>The person dressed as a look has it, only its body, its coat and its cuffs kept (FigureLook.OnArms), and the pass that poses its arms.</summary>
        private void Make(FigureLook look)
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }

            if (_root != null)
            {
                Gone(_root);
            }

            _drawn.Clear();
            _unsea.Clear();
            _tints.Clear();
            _soakedShown = 0f;
            _layers = 0;
            _root = UnityEngine.Object.Instantiate(_kit.Figure(look.Figure), _holder, false);
            _root.name = "Person";
            Transform root = _root.transform;
            // Hung from eyes at the sim's 1.6 m, the arms are those of a body of the sim's size,
            // whoever it is: a woman stood shorter by her look would come up short of her poses.
            root.localScale = Vector3.one;
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            foreach (SkinnedMeshRenderer mesh in _root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!look.OnArms(mesh.name))
                {
                    Gone(mesh.gameObject);
                    continue;
                }

                SeatFigure.Dress(mesh, _kit, look);
                for (int slot = 0; slot < mesh.sharedMaterials.Length; slot++)
                {
                    mesh.GetPropertyBlock(_soak, slot);
                    _tints.Add((mesh, slot, _soak.GetColor(BaseColor)));
                }

                mesh.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                mesh.skinnedMotionVectors = true;
                _drawn.Add(mesh);

                // Inside her the sea is not drawn over the arms: the same skin in the sea's excluder.
                GameObject made = new GameObject(mesh.name + " sea excluder");
                made.transform.SetParent(mesh.transform.parent, false);
                made.transform.localPosition = mesh.transform.localPosition;
                made.transform.localRotation = mesh.transform.localRotation;
                made.transform.localScale = mesh.transform.localScale;
                SkinnedMeshRenderer kept = made.AddComponent<SkinnedMeshRenderer>();
                kept.sharedMesh = mesh.sharedMesh;
                kept.bones = mesh.bones;
                kept.rootBone = mesh.rootBone;
                Material[] unsea = new Material[mesh.sharedMesh.subMeshCount];
                Array.Fill(unsea, _excluder);
                kept.sharedMaterials = unsea;
                kept.localBounds = mesh.localBounds;
                kept.shadowCastingMode = ShadowCastingMode.Off;
                kept.enabled = false;
                _unsea.Add(kept);
            }

            Animator animator = _root.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            _rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            _leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

            // Each hand's ways in its own bone, read off its rest pose before anything poses it.
            _leftAxes = Axes(animator, true);
            _rightAxes = Axes(animator, false);
            _leftFingers = Joints(animator, HumanBodyBones.LeftIndexProximal);
            _rightFingers = Joints(animator, HumanBodyBones.RightIndexProximal);

            _graph = PlayableGraph.Create("Own arms");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _job = new ArmsJob { LeftTurn = Quaternion.identity, RightTurn = Quaternion.identity };
            _pass = AnimationScriptPlayable.Create(_graph, _job, 1);
            AnimationClip? standing = _kit.Clip(FigureMove.Idle);
            if (standing != null)
            {
                AnimationClipPlayable clip = AnimationClipPlayable.Create(_graph, standing);
                clip.SetApplyFootIK(false);
                clip.SetSpeed(0.0);
                clip.SetTime(0.0);
                _graph.Connect(clip, 0, _pass, 0);
                _pass.SetInputWeight(0, 1f);
            }

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "own arms", animator);
            output.SetSourcePlayable(_pass);

            // The rig's own turn of each hand at a goal of none, and where its shoulders stand.
            _job.LeftHand = _holder.TransformPoint(ArmPoses.Pose(ArmMove.AtRest).LeftHand);
            _job.RightHand = _holder.TransformPoint(ArmPoses.Pose(ArmMove.AtRest).RightHand);
            _job.Turned = 1f;
            _job.LeftTurn = _holder.rotation;
            _job.RightTurn = _holder.rotation;
            Evaluate();
            _leftRig = Quaternion.Inverse(_holder.rotation) * _leftHand.rotation;
            _rightRig = Quaternion.Inverse(_holder.rotation) * _rightHand.rotation;
            Vector3 middle = (_leftUpper.position + _rightUpper.position) * 0.5f;
            _shoulders = root.InverseTransformPoint(middle);
            List<SkinnedMeshRenderer> worn = new List<SkinnedMeshRenderer>();
            foreach (Renderer drawn in _drawn)
            {
                if (drawn is SkinnedMeshRenderer skinned)
                {
                    worn.Add(skinned);
                }
            }

            _charge.Track(animator, worn);
        }

        /// <summary>Destroys something made, at once outside play — in an edit-mode test — and at the frame's end in it.</summary>
        private static void Gone(UnityEngine.Object made)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(made);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>The joints of a hand's four fingers from its index's first, each finger root to tip: the humanoid's order.</summary>
        private static Transform[] Joints(Animator animator, HumanBodyBones first)
        {
            List<Transform> joints = new List<Transform>();
            for (int bone = (int)first; bone < (int)first + 12; bone++)
            {
                Transform? joint = animator.GetBoneTransform((HumanBodyBones)bone);
                if (joint != null)
                {
                    joints.Add(joint);
                }
            }

            return joints.ToArray();
        }

        /// <summary>
        /// A hand's fingers' and palm's ways in its own bone, as the rest pose has them: the
        /// turn a LookRotation of the two undoes. The palm is the side the fingers close
        /// toward, read off the knuckles: across them from the little finger to the index, and
        /// the fingers' way, whatever way up the rest pose holds the hand.
        /// </summary>
        private static Quaternion Axes(Animator animator, bool left)
        {
            Transform hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform? middle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform? index = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Transform? little = animator.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            Vector3 fingers = middle != null ? middle.position - hand.position : hand.position - hand.parent.position;
            Vector3 across = index != null && little != null ? index.position - little.position : animator.transform.forward;
            Vector3 palm = Vector3.Cross(fingers, across) * (left ? -1f : 1f);
            return Quaternion.LookRotation(hand.InverseTransformDirection(fingers), hand.InverseTransformDirection(palm));
        }
    }
}
