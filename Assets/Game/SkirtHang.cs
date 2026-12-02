using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A woman's skirt hung from her hips as cloth hangs, not swung with them as one piece
    /// (#229). Under her hips it is carried by bones of its own round her (tools/figures/dress.py,
    /// skirt_00 to skirt_07, each with a bone at its hem), which no clip moves: after each pose
    /// every one is swung, about the middle of her hips, so its hem lies down from them — down
    /// the world on her feet, down her legs in the sea —, as far down as it hangs at rest, round
    /// where her two legs cross that height, and out past the leg further that way. So she can
    /// lean and the skirt still hangs, a stride draws it after both legs, and the shin of a leg
    /// thrown back stays under its hem. Read off the pose and nothing else; a figure with no such
    /// bones has none.
    /// </summary>
    public sealed class SkirtHang
    {
        /// <summary>What a skirt's bones are named, by their place round her: skirt_00 at her front.</summary>
        public const string Prefix = "skirt_";

        /// <summary>The bone at the end of each, at its hem: where its rest is read from.</summary>
        public const string Hem = "_hem";

        /// <summary>How far past a leg its hem stands: the leg's own half-width and the cloth's ease, in metres.</summary>
        public const float Clear = 0.07f;

        /// <summary>How far the middle of its hem goes from under her hips after her legs, in metres.</summary>
        public const float Move = 0.35f;

        /// <summary>How much further out than at rest a leg can push its hem, in metres: a narrow skirt is no bell.</summary>
        public const float Spread = 0.25f;

        /// <summary>How much wider its hem stands in the sea than on her feet, the cloth lifted off her legs.</summary>
        public const float Wider = 1.3f;

        private readonly Transform[] _bones;
        private readonly Transform[] _hems;
        private readonly Quaternion[] _rests;
        private readonly Transform[] _legs;
        private readonly Vector3[] _from;
        private readonly Vector3[] _flat;

        private SkirtHang(Transform[] bones, Transform[] hems, Transform[] legs)
        {
            _bones = bones;
            _hems = hems;
            _legs = legs;
            _rests = new Quaternion[bones.Length];
            _from = new Vector3[bones.Length];
            _flat = new Vector3[bones.Length];
            for (int at = 0; at < bones.Length; at++)
            {
                _rests[at] = bones[at].localRotation;
            }
        }

        /// <summary>The skirt of a figure, read as it stands at rest; null for a figure that wears none.</summary>
        public static SkirtHang? Of(Transform root)
        {
            Dictionary<string, Transform> named = new Dictionary<string, Transform>();
            foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
            {
                named[bone.name] = bone;
            }

            List<Transform> bones = new List<Transform>();
            List<Transform> hems = new List<Transform>();
            for (int at = 0; named.TryGetValue(Prefix + at.ToString("00"), out Transform bone); at++)
            {
                if (!named.TryGetValue(bone.name + Hem, out Transform hem))
                {
                    return null;
                }

                bones.Add(bone);
                hems.Add(hem);
            }

            string[] leg = { "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r" };
            Transform[] legs = new Transform[leg.Length];
            for (int at = 0; at < leg.Length; at++)
            {
                if (!named.TryGetValue(leg[at], out legs[at]))
                {
                    return null;
                }
            }

            return bones.Count < 3 ? null : new SkirtHang(bones.ToArray(), hems.ToArray(), legs);
        }

        /// <summary>Hangs it from her hips as she is posed now: down the world, or down her legs afloat.</summary>
        public void Hang(bool afloat)
        {
            for (int at = 0; at < _bones.Length; at++)
            {
                _bones[at].localRotation = _rests[at];
            }

            Vector3 hips = (_legs[0].position + _legs[3].position) * 0.5f;
            Vector3 down = Vector3.down;
            if (afloat)
            {
                Vector3 feet = ((_legs[2].position + _legs[5].position) * 0.5f) - hips;
                down = feet.sqrMagnitude > 1e-6f ? feet.normalized : down;
            }

            // Its own axis as the hips hold it, and the turn that stands that axis down.
            Vector3 origin = _bones[0].position;
            Vector3 axis = Vector3.zero;
            for (int at = 0; at < _bones.Length; at++)
            {
                _from[at] = _hems[at].position - origin;
                axis += _from[at];
            }

            axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : down;
            Quaternion level = Quaternion.FromToRotation(axis, down);
            float length = 0f;
            for (int at = 0; at < _bones.Length; at++)
            {
                length += Vector3.Dot(_from[at], axis);
            }

            float scale = _bones[0].lossyScale.y;
            length = Mathf.Max(length / _bones.Length, 0.3f * scale);
            Vector3 left = AtHem(0, origin, down, length);
            Vector3 right = AtHem(3, origin, down, length);
            Vector3 middle = Vector3.ClampMagnitude((left + right) * 0.5f, Move * scale);
            for (int at = 0; at < _bones.Length; at++)
            {
                Vector3 from = _from[at];
                Vector3 round = level * (from - (axis * Vector3.Dot(from, axis)));
                Vector3 outward = round.normalized;
                float radius = round.magnitude * (afloat ? Wider : 1f);
                float reach = radius;
                foreach (Vector3 leg in new[] { left, right })
                {
                    float past = Vector3.Dot(leg - middle, outward) + (Clear * scale);
                    reach = Mathf.Max(reach, Mathf.Min(past, radius + (Spread * scale)));
                }

                _flat[at] = (down * length) + middle + (outward * reach);
                _bones[at].rotation = Quaternion.FromToRotation(from, _flat[at]) * _bones[at].rotation;
            }
        }

        /// <summary>
        /// Where a leg (its thigh, calf and foot from first) crosses the height of the hem down
        /// from the hips, else its point furthest down, as an offset across from the hips.
        /// </summary>
        private Vector3 AtHem(int first, Vector3 origin, Vector3 down, float length)
        {
            Vector3? found = null;
            Vector3 lowest = _legs[first].position;
            float deepest = float.MinValue;
            for (int joint = first; joint < first + 3; joint++)
            {
                Vector3 point = _legs[joint].position;
                float along = Vector3.Dot(point - origin, down);
                if (along > deepest)
                {
                    deepest = along;
                    lowest = point;
                }

                if (joint == first)
                {
                    continue;
                }

                Vector3 before = _legs[joint - 1].position;
                float was = Vector3.Dot(before - origin, down);
                if ((was - length) * (along - length) <= 0f && Mathf.Abs(along - was) > 1e-6f)
                {
                    found = Vector3.Lerp(before, point, (length - was) / (along - was));
                }
            }

            Vector3 offset = (found ?? lowest) - origin;
            return offset - (down * Vector3.Dot(offset, down));
        }
    }
}
