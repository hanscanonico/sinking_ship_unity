using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// One seat, drawn: the person of the kit dressed as its look has it, standing where it
    /// is put and posed by the move it is told — every clip of the kit under one mixer, the
    /// move told brought in over the one before; its strides as long as the ground it covers,
    /// a walk and a run in step with each other and blended by how fast it goes. Nothing of a
    /// clip moves it: the sim owns where a body is, and the figure only stands there.
    /// </summary>
    public sealed class SeatFigure
    {
        /// <summary>
        /// The ground a stride of the library's walk and of its run covers, in metres, as the
        /// library's own figure walks them: a figure's are these carried over by the two
        /// humanoids' scales (FigureKit.LibraryScaleOf) and its look's height. Measured off the
        /// feet (FigureTests.AFootOnTheGroundStaysWhereItIsPutDown).
        /// </summary>
        public const float WalkStride = 1.2f;
        public const float RunStride = 4.2f;

        /// <summary>Seconds the library's walk and run take a stride in.</summary>
        public const float WalkSeconds = 1.3333f;
        public const float RunSeconds = 0.9333f;

        /// <summary>A walk is never played slower than this share of its own pace: under it the feet would hang.</summary>
        public const float SlowestWalk = 0.6f;

        /// <summary>
        /// How far under the sea's face a swimmer's collar rides: the sea at its collar, its
        /// head and the tops of its shoulders out. Where the collar is in a swimmer's clip is
        /// read off the figure's own pose in it (Collar), so the line holds on any figure.
        /// </summary>
        public const float SwimLine = 0.03f;

        /// <summary>
        /// Degrees a second a figure turns at, at most, toward the way the sim has it facing:
        /// standing, a person turns on the spot in about half a second; going, at once. The sim
        /// turns a body with its look in a tick, and a whole person swung round in a tick reads
        /// as a statue spun on its feet.
        /// </summary>
        public const float TurnStanding = 360f;
        public const float TurnGoing = 900f;

        /// <summary>What a thinned mesh's name ends on, and the share of the window's height a figure stands under when it is drawn in them: about seven metres off.</summary>
        public const string Far = "_LOD1";
        public const float FarAt = 0.22f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private static readonly int Moves = Enum.GetValues(typeof(FigureMove)).Length;

        private readonly GameObject _root;
        private readonly Renderer[] _drawn;
        private readonly Renderer[] _unsea;
        private bool _keepsSeaOff;
        private readonly SeatCharge _charge;
        private readonly SkirtHang? _skirt;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[Moves];
        private readonly bool[] _has = new bool[Moves];
        private readonly float[] _lengths = new float[Moves];
        private readonly float[] _weights = new float[Moves];
        private readonly float[] _wanted = new float[Moves];
        private readonly float[] _times = new float[Moves];
        private readonly float[] _collar = new float[Moves];
        private readonly float _walkStride;
        private readonly float _runStride;
        private FigureMove _move = FigureMove.Idle;
        private float _stride;
        private uint _layers;
        private bool _shown = true;
        private Quaternion _turn;
        private bool _turned;
        private readonly Transform? _head;
        private readonly Transform? _neck;

        /// <summary>How far past its head's joint, along its neck to its head, its crown stands, in metres of a figure of the sim's height.</summary>
        public const float CrownAbove = 0.2f;

        public Transform Root => _root.transform;

        /// <summary>A shove coming and the bonuses worn, as drawn on it now (SeatCharge).</summary>
        public SeatCharge Heat => _charge;

        /// <summary>The ground a stride of its walk or its run covers on this figure, in metres: what its feet are timed by.</summary>
        public float StrideOf(FigureMove move)
        {
            return move == FigureMove.Run ? _runStride : _walkStride;
        }

        /// <summary>
        /// A person dressed as its look has it under a node. Given the sea's excluder, every
        /// mesh it wears has a copy in it, on the same bones (KeepSeaOff): the HDRP sea is drawn
        /// over whatever stands nearer than its face, and a body down inside her is no wall of
        /// hers, so without its own shape in the excluder the sea shows through it (#218).
        /// </summary>
        public SeatFigure(FigureKit kit, FigureLook look, Transform parent, string named, int seed = 0, Material? excluder = null)
        {
            _root = UnityEngine.Object.Instantiate(kit.Figure(look.Figure), parent, false);
            _root.name = named;
            _root.transform.localScale = Vector3.one * look.Height;
            Animator animator = _root.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // The library's figure is taller: its strides cover less ground on this one.
            float scale = look.Height / Mathf.Max(kit.LibraryScaleOf(look.Figure), 0.01f);
            _walkStride = WalkStride * scale;
            _runStride = RunStride * scale;

            SkinnedMeshRenderer[] meshes = _root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            System.Collections.Generic.List<Renderer> drawn = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Renderer> near = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Renderer> far = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<SkinnedMeshRenderer> worn = new System.Collections.Generic.List<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer mesh in meshes)
            {
                // A mesh named PART_LOD1 is PART again with fewer faces, for a figure further off.
                bool thinned = mesh.name.EndsWith(Far, StringComparison.Ordinal);
                string part = thinned ? mesh.name.Substring(0, mesh.name.Length - Far.Length) : mesh.name;
                if (!look.Wears(part))
                {
                    Gone(mesh.gameObject);
                    continue;
                }

                (thinned ? far : near).Add(mesh);
                Dress(mesh, kit, look);

                // A swimmer lies along the sea and a crawler along the floor: its box is the reach of a person, any way up.
                mesh.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
                mesh.shadowCastingMode = ShadowCastingMode.On;
                mesh.skinnedMotionVectors = true;
                drawn.Add(mesh);
                worn.Add(mesh);
            }

            _drawn = drawn.ToArray();

            // A shove coming and the bonuses worn, read off the person as it stands at rest.
            _charge = new SeatCharge(kit, parent, false, seed, named);
            _charge.Track(animator, worn);

            // Near, every face; past a few metres the thinned meshes, and what has none — a cap, a hat, a pair of braces — as it is.
            foreach (Renderer whole in near)
            {
                if (!far.Exists(thin => thin.name == whole.name + Far))
                {
                    far.Add(whole);
                }
            }

            // The sea kept off it: its skin again in the excluder, near and far as it is drawn.
            System.Collections.Generic.Dictionary<Renderer, Renderer> copies = new System.Collections.Generic.Dictionary<Renderer, Renderer>();
            if (excluder != null)
            {
                foreach (Renderer mesh in drawn)
                {
                    copies[mesh] = Unsea((SkinnedMeshRenderer)mesh, excluder);
                }
            }

            _unsea = new Renderer[copies.Count];
            copies.Values.CopyTo(_unsea, 0);
            foreach (System.Collections.Generic.List<Renderer> level in new[] { near, far })
            {
                foreach (Renderer mesh in level.ToArray())
                {
                    if (copies.TryGetValue(mesh, out Renderer copy))
                    {
                        level.Add(copy);
                    }
                }
            }

            LODGroup levels = _root.AddComponent<LODGroup>();
            levels.fadeMode = LODFadeMode.None;
            levels.SetLODs(new[] { new LOD(FarAt, near.ToArray()), new LOD(0f, far.ToArray()) });
            levels.localReferencePoint = new Vector3(0f, 0.85f, 0f);
            levels.size = 1.7f;
            _skirt = SkirtHang.Of(_root.transform);
            _graph = PlayableGraph.Create(named);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, Moves);
            for (int move = 0; move < Moves; move++)
            {
                AnimationClip? clip = kit.Clip((FigureMove)move);
                if (clip == null)
                {
                    continue;
                }

                AnimationClipPlayable playable = AnimationClipPlayable.Create(_graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetApplyPlayableIK(false);
                playable.SetSpeed(0.0);
                _graph.Connect(playable, 0, _mixer, move);
                _clips[move] = playable;
                _has[move] = true;
                _lengths[move] = clip.length;
            }

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "figure", animator);
            output.SetSourcePlayable(_mixer);

            // Where its collar is over its origin as it treads water and as it swims, the clip's middle.
            Transform? neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            _neck = neck;
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            foreach (FigureMove afloat in new[] { FigureMove.Tread, FigureMove.Swim })
            {
                if (neck != null && _has[(int)afloat])
                {
                    Pose(Vector3.zero, Quaternion.identity, 0u, afloat, 0.5f, 0f);
                    _collar[(int)afloat] = _root.transform.InverseTransformPoint(neck.position).y * look.Height;
                }
            }

            Array.Clear(_weights, 0, Moves);
            Array.Clear(_times, 0, Moves);
            _move = FigureMove.Idle;
            _turned = false;
            _weights[(int)FigureMove.Idle] = 1f;
            _graph.Play();
        }

        /// <summary>A copy of a mesh it wears, skinned on the same bones, in the sea's excluder and off until asked for.</summary>
        private static Renderer Unsea(SkinnedMeshRenderer mesh, Material excluder)
        {
            GameObject made = new GameObject(mesh.name + " sea excluder");
            made.transform.SetParent(mesh.transform.parent, false);
            made.transform.localPosition = mesh.transform.localPosition;
            made.transform.localRotation = mesh.transform.localRotation;
            made.transform.localScale = mesh.transform.localScale;
            SkinnedMeshRenderer kept = made.AddComponent<SkinnedMeshRenderer>();
            kept.sharedMesh = mesh.sharedMesh;
            kept.bones = mesh.bones;
            kept.rootBone = mesh.rootBone;
            for (int shape = 0; shape < mesh.sharedMesh.blendShapeCount; shape++)
            {
                kept.SetBlendShapeWeight(shape, mesh.GetBlendShapeWeight(shape));
            }

            Material[] unsea = new Material[mesh.sharedMesh.subMeshCount];
            Array.Fill(unsea, excluder);
            kept.sharedMaterials = unsea;
            kept.localBounds = mesh.localBounds;
            kept.shadowCastingMode = ShadowCastingMode.Off;
            kept.enabled = false;
            return kept;
        }

        /// <summary>
        /// Whether its own shape keeps the sea off it, as MatchView.KeepsSeaOff has it where it
        /// stands: only down in her, where no sea beyond her can be cut out in its shape (#175).
        /// </summary>
        public void KeepSeaOff(bool keep)
        {
            if (keep == _keepsSeaOff)
            {
                return;
            }

            _keepsSeaOff = keep;
            foreach (Renderer copy in _unsea)
            {
                copy.enabled = keep;
            }
        }

        /// <summary>How high its collar stands over its origin as it treads water or swims, in metres: what rides it in the sea.</summary>
        public float Collar(FigureMove move)
        {
            return _collar[(int)move];
        }

        /// <summary>
        /// Gives a mesh of the person the materials of its look, each slot tinted as the look
        /// has it — its skin, its seat's colour on its coat —: what a seat's own arms wear too.
        /// </summary>
        public static void Dress(SkinnedMeshRenderer mesh, FigureKit kit, FigureLook look)
        {
            Material[] slots = mesh.sharedMaterials;
            Material[] given = new Material[slots.Length];
            for (int slot = 0; slot < slots.Length; slot++)
            {
                string name = slots[slot] != null ? slots[slot].name : "";
                given[slot] = kit.Of(name, look.Skin) ?? slots[slot];
                MaterialPropertyBlock tint = new MaterialPropertyBlock();
                tint.SetColor(BaseColor, look.Tint(name));
                mesh.SetPropertyBlock(tint, slot);
            }

            mesh.sharedMaterials = given;
            mesh.updateWhenOffscreen = false;

            // Its face: the blend shapes of its body, each as its look has it.
            Mesh? shape = mesh.sharedMesh;
            for (int index = 0; shape != null && index < shape.blendShapeCount; index++)
            {
                mesh.SetBlendShapeWeight(index, look.Face(shape.GetBlendShapeName(index)) * 100f);
            }
        }

        public void Destroy()
        {
            _charge.Destroy();
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }

            Gone(_root);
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

        /// <summary>Where its crown is in the world as it stands posed now: CrownAbove past its head's joint, along its neck to its head; its origin where it has no head.</summary>
        public Vector3 Crown()
        {
            if (_head == null || _neck == null)
            {
                return _root.transform.position;
            }

            Vector3 head = _head.position;
            return head + ((head - _neck.position).normalized * (CrownAbove * _root.transform.localScale.y));
        }

        /// <summary>Moves it, as it stands posed, by so far in the world: a figure stood back from a wall its head would pass.</summary>
        public void Shift(Vector3 by)
        {
            _root.transform.position += by;
        }

        /// <summary>Whether it is drawn at all: a seat that is out, or the one looked out of, is not.</summary>
        public void Shown(bool shown)
        {
            if (shown != _shown)
            {
                _shown = shown;
                _turned = false;
                _root.SetActive(shown);
                if (!shown)
                {
                    _charge.Hide();
                }
            }
        }

        /// <summary>
        /// Shows a shove coming on it — the action its seat is in, a charge of so many ticks
        /// held, so full, going at a share of a charge's walk — and the bonuses it wears, of
        /// the match's kinds; so many seconds on from the last frame (SeatCharge).
        /// </summary>
        public void Charge(SinkingShip.Core.PlayerState.PlayerAction action, int charge, float fill, float moving, float seconds)
        {
            _charge.Show(action, charge, fill, moving, seconds);
        }

        /// <summary>The bands of the bonuses its seat has, of the match's kinds (SeatCharge.Wear).</summary>
        public void Wear(System.Collections.Generic.IEnumerable<int> held, System.Collections.Generic.IReadOnlyList<SinkingShip.Core.BonusKind> kinds)
        {
            _charge.Wear(held, kinds);
        }

        /// <summary>
        /// Stands it with its feet at a place in the world, turned as given, on the rendering
        /// layers of where it is, and moves it on a frame: the move told comes in, and its
        /// clips go on by the ground it covers at a speed across the deck, m/s. A swimmer
        /// rides with the sea's face that far over its feet.
        /// </summary>
        public void Show(Vector3 feet, Quaternion stands, uint layers, FigureMove move, float speed, float sea, float seconds)
        {
            Shown(true);
            float rate = move == FigureMove.Idle && speed < (float)FigureMoves.WalkFrom ? TurnStanding : TurnGoing;
            _turn = _turned ? Quaternion.RotateTowards(_turn, stands, rate * seconds) : stands;
            _turned = true;
            Place(feet, _turn, layers, move, sea);
            if (move != _move)
            {
                _move = move;
                if (FigureMoves.Once(move))
                {
                    _times[(int)move] = 0f;
                }
            }

            Want(move, speed, out float pace);
            float step = seconds / Mathf.Max(FigureMoves.Blend(move), 0.01f);
            float sum = 0f;
            for (int at = 0; at < Moves; at++)
            {
                _weights[at] = _has[at] ? Mathf.MoveTowards(_weights[at], _wanted[at], step) : 0f;
                sum += _weights[at];
            }

            // The strides: a walk's and a run's at one place in their step, as far on as the ground covered.
            _stride = Mathf.Repeat(_stride + (pace * seconds), 1f);
            for (int at = 0; at < Moves; at++)
            {
                if (!_has[at])
                {
                    continue;
                }

                FigureMove of = (FigureMove)at;
                if (of == FigureMove.Walk || of == FigureMove.Run)
                {
                    _times[at] = _stride * _lengths[at];
                }
                else if (of == FigureMove.Swim)
                {
                    _times[at] = Mathf.Repeat(_times[at] + (seconds * Mathf.Clamp(speed / 2.2f, 0.6f, 1.4f)), _lengths[at]);
                }
                else if (of == FigureMove.Crawl)
                {
                    // A crawler lying still holds its pose: the clip goes on only as it moves.
                    _times[at] = Mathf.Repeat(_times[at] + (seconds * Mathf.Clamp(speed / 1.5f, 0f, 1.5f)), _lengths[at]);
                }
                else if (FigureMoves.Once(of))
                {
                    _times[at] = Mathf.Min(_times[at] + seconds, Hold(of, _lengths[at]));
                }
                else
                {
                    _times[at] = Mathf.Repeat(_times[at] + seconds, _lengths[at]);
                }
            }

            Evaluate(sum);
        }

        /// <summary>
        /// Stands it as Show does, in one move's pose at a share of the way through its clip,
        /// with nothing brought in or gone on: a still, for a picture.
        /// </summary>
        public void Pose(Vector3 feet, Quaternion stands, uint layers, FigureMove move, float share, float sea)
        {
            Shown(true);
            _turn = stands;
            _turned = true;
            Place(feet, stands, layers, move, sea);
            _move = move;
            float sum = 0f;
            for (int at = 0; at < Moves; at++)
            {
                _weights[at] = _has[at] && at == (int)move ? 1f : 0f;
                sum += _weights[at];
                _times[at] = share * _lengths[at];
            }

            Evaluate(sum);
        }

        /// <summary>Where a once-played move's clip is held: a stagger at its recoil, the rest at their end.</summary>
        private static float Hold(FigureMove move, float length)
        {
            return move == FigureMove.Stagger ? length * 0.45f : length - (1f / 30f);
        }

        private void Place(Vector3 feet, Quaternion stands, uint layers, FigureMove move, float sea)
        {
            bool afloat = move == FigureMove.Swim || move == FigureMove.Tread;
            Vector3 at = afloat ? feet + (stands * Vector3.up * (sea - SwimLine - _collar[(int)move])) : feet;
            _root.transform.SetPositionAndRotation(at, stands);
            if (layers != _layers)
            {
                _layers = layers;
                foreach (Renderer drawn in _drawn)
                {
                    drawn.renderingLayerMask = layers;
                }

                _charge.Layers(layers);
            }
        }

        /// <summary>The weight each clip is wanted at for a move, and how many strides a second the feet take.</summary>
        private void Want(FigureMove move, float speed, out float pace)
        {
            Array.Clear(_wanted, 0, Moves);
            pace = 0f;
            if (move != FigureMove.Idle || !_has[(int)FigureMove.Walk] || !_has[(int)FigureMove.Run])
            {
                _wanted[_has[(int)move] ? (int)move : (int)FigureMove.Idle] = 1f;
                return;
            }

            float walk = _walkStride / WalkSeconds;
            float run = _runStride / RunSeconds;
            if (speed < (float)FigureMoves.WalkFrom)
            {
                _wanted[(int)FigureMove.Idle] = 1f;
                return;
            }

            // Between a walk's pace and a run's, both at once, each stride as long as the mix of theirs.
            float share = Mathf.InverseLerp(walk, run, speed);
            _wanted[(int)FigureMove.Walk] = 1f - share;
            _wanted[(int)FigureMove.Run] = share;
            float stride = Mathf.Lerp(_walkStride, _runStride, share);
            pace = Mathf.Max(speed, walk * SlowestWalk) / stride;
        }

        private void Evaluate(float sum)
        {
            for (int at = 0; at < Moves; at++)
            {
                if (!_has[at])
                {
                    continue;
                }

                _mixer.SetInputWeight(at, sum > 1e-4f ? _weights[at] / sum : (at == (int)FigureMove.Idle ? 1f : 0f));
                _clips[at].SetTime(_times[at]);
            }

            _graph.Evaluate(0f);
            _skirt?.Hang(_move == FigureMove.Swim || _move == FigureMove.Tread);
        }
    }
}
