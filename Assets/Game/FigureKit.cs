using System;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a seat's figure is made of (Assets/Art/Figures), as FigureAuthoring gathers it:
    /// the person — a rigged model whose meshes are its body and everything it may wear — and
    /// the figures of other builds beside it (a woman, a heavy man, a slight one, a broad one, a fuller and a slender woman: FigureLook),
    /// the clip of each FigureMove, which plays on any of them through its humanoid, and the
    /// material of each of their material slots by the slot's name. A figure only draws a
    /// seat: nothing here is read for the match.
    /// </summary>
    public sealed class FigureKit : ScriptableObject
    {
        [SerializeField]
        [Tooltip("The person as imported: a humanoid, its meshes named for what they are.")]
        private GameObject person = null!;

        [SerializeField]
        [Tooltip("Every figure as imported, in FigureLook.Figures' order: the person first, then the others of other builds.")]
        private GameObject[] people = Array.Empty<GameObject>();

        [SerializeField]
        [Tooltip("For each of people, how tall the library's own figure stands against it, hips over the ground.")]
        private float[] libraryScales = Array.Empty<float>();

        [SerializeField]
        [Tooltip("One clip per FigureMove, in its order; none, and the move is drawn as standing.")]
        private AnimationClip[] moves = Array.Empty<AnimationClip>();

        [SerializeField]
        [Tooltip("The first word of a material slot's name — Suit of Suit.Coat — for each of materials.")]
        private string[] slots = Array.Empty<string>();

        [SerializeField]
        private Material[] materials = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("The skins a body may have, in FigureLook.Skin's order.")]
        private Material[] skins = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("How tall the library's own figure stands against the person, hips over the ground: its strides are that much longer.")]
        private float libraryScale = 1f;

        [SerializeField]
        [Tooltip("A charge's sparks and speed lines: a soft dot added to what is behind it, glowing as each is told.")]
        private Material charge = null!;

        [SerializeField]
        [Tooltip("A bonus's band round a chest, in its kind's colour as each is told.")]
        private Material band = null!;

        public GameObject Person => person;

        /// <summary>What a charge's sparks and lines are drawn in (SeatCharge).</summary>
        public Material Charge => charge;

        /// <summary>What a bonus's band is drawn in (SeatCharge).</summary>
        public Material Band => band;

        public float LibraryScale => libraryScale;

        /// <summary>How many figures the kit holds.</summary>
        public int Count => people.Length;

        /// <summary>A figure of FigureLook.Figures by its index; the person where the kit has none of that index.</summary>
        public GameObject Figure(int figure)
        {
            return figure >= 0 && figure < people.Length && people[figure] != null ? people[figure] : person;
        }

        /// <summary>How tall the library's figure stands against a figure of the kit's: its strides are that much longer.</summary>
        public float LibraryScaleOf(int figure)
        {
            return figure >= 0 && figure < libraryScales.Length && libraryScales[figure] > 0f ? libraryScales[figure] : libraryScale;
        }

        public AnimationClip? Clip(FigureMove move)
        {
            return (int)move < moves.Length ? moves[(int)move] : null;
        }

        /// <summary>Whether a material is one of the skins: what a hand glows on (SeatCharge).</summary>
        public bool IsSkin(Material? material)
        {
            return material != null && Array.IndexOf(skins, material) >= 0;
        }

        /// <summary>The material of a slot of the person's, a body of that skin; null for a slot the kit has none for.</summary>
        public Material? Of(string slot, int skin)
        {
            if (slot == FigureLook.SkinSlot)
            {
                return skins.Length != 0 ? skins[Mathf.Clamp(skin, 0, skins.Length - 1)] : null;
            }

            string set = FigureLook.SetOf(slot);
            for (int index = 0; index < slots.Length && index < materials.Length; index++)
            {
                if (slots[index] == set)
                {
                    return materials[index];
                }
            }

            return null;
        }
    }
}
