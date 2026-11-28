using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// How one seat's figure is dressed, so eight seats are eight people of 1912 and no two
    /// the same: a deckhand in shirt and braces, a steerage passenger in a short jacket, a
    /// passenger in a lounge suit; a flat cap or none; a young, a grown or an old skin; the
    /// hair's colour; and the seat's own colour, which the coat or the shirt is in — a brick
    /// red, a navy, an ochre: the dyes of wool and flannel, so a seat is told from every side
    /// by what any passenger might wear.
    ///
    /// A part of the clothes the game tints is drawn in its own weave about a grey
    /// (tools/figures/textures.py, GREY): its tint is the colour wanted over that grey.
    /// </summary>
    public readonly struct FigureLook
    {
        /// <summary>The linear grey a tinted part's map is written about.</summary>
        public const float Grey = 0.5f;

        public const string SkinSlot = "Skin";

        /// <summary>The sets of clothes, by their mesh's name in the person's file.</summary>
        public static readonly string[] Outfits = { "Hand", "Jacket", "Suit" };

        /// <summary>The seats' colours: the capsules' before them, each a dye of the time.</summary>
        public static readonly Color[] Colours =
        {
            new Color(0.55f, 0.16f, 0.12f), new Color(0.13f, 0.25f, 0.45f), new Color(0.62f, 0.50f, 0.18f),
            new Color(0.18f, 0.38f, 0.22f), new Color(0.42f, 0.22f, 0.45f), new Color(0.70f, 0.42f, 0.20f),
            new Color(0.25f, 0.45f, 0.50f), new Color(0.50f, 0.50f, 0.48f),
        };

        private static readonly Color[] Hairs =
        {
            new Color(0.20f, 0.13f, 0.08f), new Color(0.48f, 0.47f, 0.45f), new Color(0.50f, 0.38f, 0.20f),
            new Color(0.07f, 0.06f, 0.05f), new Color(0.30f, 0.19f, 0.10f), new Color(0.62f, 0.61f, 0.58f),
            new Color(0.42f, 0.20f, 0.10f), new Color(0.13f, 0.10f, 0.08f),
        };

        private static readonly Color[] Trousers =
        {
            new Color(0.16f, 0.15f, 0.14f), new Color(0.26f, 0.22f, 0.17f), new Color(0.20f, 0.20f, 0.22f),
            new Color(0.30f, 0.27f, 0.22f),
        };

        /// <summary>A shirt under a jacket: bleached cotton, unbleached, a blue-grey flannel, a striped twill's grey.</summary>
        private static readonly Color[] Shirts =
        {
            new Color(0.80f, 0.79f, 0.75f), new Color(0.74f, 0.69f, 0.58f), new Color(0.52f, 0.56f, 0.60f),
            new Color(0.62f, 0.61f, 0.58f),
        };

        private static readonly int[] Skins = { 1, 2, 0, 0, 1, 2, 1, 0 };
        private static readonly bool[] Caps = { true, true, false, false, false, true, true, true };
        private static readonly float[] Heights = { 1.0f, 0.975f, 0.99f, 0.965f, 1.0f, 0.98f, 0.97f, 0.99f };

        /// <summary>The mesh of its clothes, and of what is on its feet.</summary>
        public readonly string Outfit;
        public readonly string Feet;
        public readonly bool Cap;
        public readonly bool Braces;

        /// <summary>Which skin: 0 young, 1 grown, 2 old.</summary>
        public readonly int Skin;
        public readonly Color Hair;

        /// <summary>The seat's colour as its coat or shirt has it, its trousers', its boots' and its cap's.</summary>
        public readonly Color Upper;
        public readonly Color Lower;
        public readonly Color Shirt;
        public readonly Color Leather;
        public readonly Color Cloth;

        /// <summary>How tall it stands, as a share of the sim's body: nobody is taller than that.</summary>
        public readonly float Height;

        public FigureLook(int seat)
        {
            int at = ((seat % Colours.Length) + Colours.Length) % Colours.Length;
            Outfit = Outfits[at % Outfits.Length];
            bool suit = Outfit == "Suit";
            Feet = suit ? "Shoes" : "Boots";
            Cap = Caps[at];
            Braces = Outfit == "Hand";
            Skin = Skins[at];
            Hair = Hairs[at];

            // Cloth takes a dye duller than paint: the seat's colour drawn toward its own grey.
            // A suit is that as a dark cloth has it, and of one piece.
            Color dye = Color.Lerp(Colours[at], Color.white * Colours[at].grayscale, 0.3f) * 0.8f;
            Upper = suit ? dye * 0.55f : dye;
            Lower = suit ? Upper : Trousers[at % Trousers.Length];
            Shirt = Shirts[at % Shirts.Length];
            Leather = suit ? new Color(0.20f, 0.11f, 0.06f) : new Color(0.07f, 0.06f, 0.055f);
            Cloth = Trousers[(at + 1) % Trousers.Length];
            Height = Heights[at];
        }

        /// <summary>The first word of a material slot's name: the set whose material it is drawn in.</summary>
        public static string SetOf(string slot)
        {
            int dot = slot.IndexOf('.');
            return dot < 0 ? slot : slot.Substring(0, dot);
        }

        /// <summary>
        /// What a material slot of the person's is tinted with on this figure: white for a slot
        /// drawn in its own colours.
        /// </summary>
        public Color Tint(string slot)
        {
            int dot = slot.IndexOf('.');
            string part = dot < 0 ? slot : slot.Substring(dot + 1);
            switch (part)
            {
                case "Coat":
                    return Over(Upper);
                case "Shirt":
                    switch (SetOf(slot))
                    {
                        case "Hand":
                            return Over(Upper);
                        case "Jacket":
                            return Over(Shirt);
                        default:
                            return Color.white;
                    }

                case "Trousers":
                    return Over(Lower);
                case "Leather":
                    return Over(Leather);
                case "Hair":
                case "Brows":
                    return Over(Hair);
                case "Cap":
                    return Over(Cloth);
                case "Braces":
                    return new Color(0.16f, 0.11f, 0.07f);
                default:
                    return Color.white;
            }
        }

        /// <summary>The tint that brings a map written about the grey to a colour.</summary>
        public static Color Over(Color wanted)
        {
            Color linear = wanted.linear;
            Color tint = new Color(linear.r / Grey, linear.g / Grey, linear.b / Grey, 1f).gamma;
            tint.a = 1f;
            return tint;
        }
    }
}
