using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What stands in her rooms in front of their walls — her rooms' gathered fittings, their
    /// copies in the sea's excluder, her lamps' fittings but what glows of them — left undrawn while it lies further than
    /// Metres from the eye. Her walls, deckheads and plating are always drawn, so nothing opens
    /// up behind what goes: from off her side or along her deck every room of hers is behind
    /// her plating, and inside her a room further off than this is behind the walls of the
    /// rooms between. It is Renderer.forceRenderingOff, which nothing else of hers sets, so a
    /// renderer switched on or off for its own reasons keeps its own say.
    /// </summary>
    public sealed class FarCull
    {
        /// <summary>
        /// How far from the eye, in metres, to the nearest of a thing's bounds, it is still
        /// drawn: further than her longest room is long, so no room loses what stands in it
        /// while the eye is in it.
        /// </summary>
        public const float Metres = 60f;

        private readonly Transform _holder;
        private readonly ICollection<Renderer> _glowing;
        private readonly List<(Renderer[] Drawn, Vector3 Middle, float Radius)> _held = new List<(Renderer[], Vector3, float)>();
        private readonly List<bool> _off = new List<bool>();

        /// <summary>How many groups are left undrawn now.</summary>
        public int Culled { get; private set; }

        /// <summary>How many groups it holds.</summary>
        public int Count => _held.Count;

        /// <summary>Whether it culls at all: off puts every group back.</summary>
        public bool On { get; set; } = true;

        /// <summary>
        /// The groups of a piece of hers, found under its node: each stretch of her rooms'
        /// fittings with its copy in the sea's excluder (Fittings, its names " indoors"), and
        /// each of her lamps but what glows of it (ShipLamps, "Lamp · "; its glowing parts given).
        /// </summary>
        public FarCull(Transform holder, ICollection<Renderer> glowing)
        {
            _holder = holder;
            _glowing = glowing;
            for (int child = 0; child < holder.childCount; child++)
            {
                Transform node = holder.GetChild(child);
                if (node.name == "Fittings")
                {
                    for (int stretch = 0; stretch < node.childCount; stretch++)
                    {
                        Transform drawn = node.GetChild(stretch);
                        if (drawn.name.EndsWith(" indoors", System.StringComparison.Ordinal) || drawn.name.Contains(" indoors "))
                        {
                            Hold(drawn, false);
                        }
                    }
                }
                else if (node.name.StartsWith("Lamp · ", System.StringComparison.Ordinal))
                {
                    Hold(node, true);
                }
            }
        }

        private void Hold(Transform node, bool lamp)
        {
            Renderer[] drawn = node.GetComponentsInChildren<Renderer>(true);

            // What glows of a lamp is seen from far down a corridor or across her decks, and an
            // eye that meters by what it sees opens up without it: its fitting goes, not its light.
            if (lamp)
            {
                drawn = System.Array.FindAll(drawn, renderer => !_glowing.Contains(renderer));
            }

            if (drawn.Length == 0)
            {
                return;
            }

            Bounds bounds = drawn[0].bounds;
            foreach (Renderer renderer in drawn)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            _held.Add((drawn, _holder.InverseTransformPoint(bounds.center), bounds.extents.magnitude));
            _off.Add(false);
        }

        /// <summary>Each group drawn or not by how far the eye is from it, in the world.</summary>
        /// <param name="eye">The eye, in the world.</param>
        /// <param name="shown">
        /// Given, the box in the world round each group drawn anew is added to it: a lamp whose
        /// light reaches into one kept its shadow while the group was undrawn, and lacks it there
        /// (ShipLamps.Recache). A group left undrawn anew is not: it is further than Metres from
        /// the eye, out of reach of every lamp casting its shadow, which stands within
        /// ShipLamps.ShadowReach of it.
        /// </param>
        /// <returns>Whether any group was drawn or left undrawn anew.</returns>
        public bool Show(Vector3 eye, List<Bounds>? shown = null)
        {
            Vector3 here = _holder.InverseTransformPoint(eye);
            int culled = 0;
            bool changed = false;
            for (int index = 0; index < _held.Count; index++)
            {
                (Renderer[] drawn, Vector3 middle, float radius) = _held[index];
                bool off = On && (here - middle).magnitude - radius > Metres;
                culled += off ? 1 : 0;
                if (off == _off[index])
                {
                    continue;
                }

                _off[index] = off;
                changed = true;
                if (!off && shown != null)
                {
                    shown.Add(new Bounds(_holder.TransformPoint(middle), Vector3.one * (radius * 2f)));
                }

                foreach (Renderer renderer in drawn)
                {
                    renderer.forceRenderingOff = off;
                }
            }

            Culled = culled;
            return changed;
        }
    }
}
