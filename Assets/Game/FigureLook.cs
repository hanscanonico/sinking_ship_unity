using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// How one seat's figure is drawn, so the seats are people of 1912 and no two the same:
    /// who it is — a man of middling build, a heavy man, a slight youth, a broad stoker, or a
    /// woman of middling build, a fuller one or a slender one, each a body of its own made from
    /// MakeHuman's macros (tools/figures/person.py) —; a
    /// man, buttoned to the throat whatever his class, as a deckhand or a steerage man in a
    /// collarless shirt under a waistcoat or braces and a flat cap, a second-class passenger
    /// in a Norfolk jacket over a waistcoat, a starched collar and a tie, or a first-class
    /// one in a dark three-piece suit with a stiff wing collar, a black tie and a bowler or
    /// none (tools/figures/tailor.py); a woman in a blouse and a long walking skirt, in a hat
    /// or with her hair put up; a young, a grown or an old skin; the hair's colour; and the
    /// seat's own colour, which the coat, the shirt or the blouse is in — a brick red, a
    /// navy, an ochre: the dyes of wool and flannel, so a seat is told from every side by
    /// what any passenger might wear. All of it from the seat alone, and nothing of it the
    /// sim's: every figure fills the one body the sim has.
    ///
    /// A part of the clothes the game tints is drawn in its own weave about a grey
    /// (tools/figures/textures.py, GREY): its tint is the colour wanted over that grey.
    /// </summary>
    public readonly struct FigureLook
    {
        /// <summary>The linear grey a tinted part's map is written about.</summary>
        public const float Grey = 0.5f;

        public const string SkinSlot = "Skin";

        /// <summary>The figures of Assets/Art/Figures, by their folders' names: FigureKit holds one person each, in this order.</summary>
        public static readonly string[] Figures = { "person", "woman", "stout", "slight", "broad", "fuller", "slender" };

        /// <summary>How many seats there are before a look comes round again: as many as a ship has at most.</summary>
        public const int Round = 16;

        public const int Man = 0;
        public const int Woman = 1;
        public const int Stout = 2;
        public const int Slight = 3;
        public const int Broad = 4;
        public const int Fuller = 5;
        public const int Slender = 6;

        /// <summary>Whether a figure of Figures is a woman's: the woman, the fuller or the slender one.</summary>
        public static bool WomanOf(int figure)
        {
            return figure == Woman || figure == Fuller || figure == Slender;
        }

        /// <summary>The sets of clothes a man may wear, by their mesh's name in his file.</summary>
        public static readonly string[] Outfits = { "Hand", "Jacket", "Suit" };

        /// <summary>
        /// What each of a man's outfits is buttoned up with, each a mesh named for its outfit
        /// and the piece (HandFront, SuitCollar): the hand's placket and neckband, a coat's
        /// starched front, its collar, its tie and the waistcoat of its own cloth in its V, and
        /// the white cuffs at the jacket's sleeves. The hand's waistcoat is worn by some.
        /// </summary>
        public static readonly string[] Pieces = { "Front", "Band", "Collar", "Tie", "Waistcoat", "Cuffs" };

        /// <summary>What a first-class man wears where another wears a flat cap.</summary>
        public const string Bowler = "Bowler";

        /// <summary>
        /// The hand's shirt and trousers again with the shirt cut away where a waistcoat covers
        /// it (HandVested), worn in their place by a hand in a waistcoat: nothing of the shirt
        /// is left under the waistcoat to show through it as the body moves.
        /// </summary>
        public const string Vested = "Vested";

        /// <summary>The mesh of its outfit a figure is drawn in: its outfit, or a hand's in a waistcoat cut for it.</summary>
        public string Dressed => Waistcoat ? Outfit + Vested : Outfit;

        /// <summary>A woman's: her blouse, and the long skirt made for it.</summary>
        public const string Blouse = "Blouse";
        public const string Skirt = "Skirt";

        /// <summary>
        /// A man's heads of hair, each a mesh of his file (and the same again cut under a cap,
        /// CAPPED): the pack's short hair, a crop short at the back and sides, a side parting
        /// slicked flat, and the crop gone bald over the crown, the fringe left round the back.
        /// </summary>
        public static readonly string[] HairStyles = { "Hair", "HairCrop", "HairSlick", "HairBald" };

        /// <summary>What hair under a cap is cut to: the same hair less what the cap covers.</summary>
        public const string Capped = "Capped";

        /// <summary>A man's whiskers, each a mesh of his file cut from his face's skin: a moustache, and a short beard worn with it.</summary>
        public const string Moustache = "Moustache";
        public const string Beard = "Beard";

        /// <summary>
        /// The faces a figure may take, each a blend shape on its body (tools/figures/person.py,
        /// FACES) — MakeHuman's own targets for the jaw, the chin, the nose and the cheeks —, in
        /// groups of which a seat takes one or none: its jaw, its nose, its cheeks, and a chin
        /// out or not.
        /// </summary>
        public static readonly string[][] Faces =
        {
            new[] { "JawWide", "JawNarrow" },
            new[] { "NoseLong", "NoseBroad", "NoseSmall" },
            new[] { "CheekBones", "Gaunt", "Jowls" },
            new[] { "ChinOut" },
        };

        /// <summary>How far a seat's face goes toward each shape it takes, of the whole target's.</summary>
        public const float FaceWeight = 0.6f;

        /// <summary>
        /// Each seat's head of hair (HairStyles) and whiskers (0 none, 1 a moustache, 2 a beard
        /// and moustache), by seat, a man's: the bald and the bearded mostly among the older.
        /// </summary>
        private static readonly int[] Heads = { 2, 0, 1, 0, 0, 3, 1, 2, 0, 3, 1, 0, 2, 0, 0, 1 };
        private static readonly int[] Whiskered = { 1, 0, 0, 0, 0, 2, 1, 0, 0, 1, 1, 0, 2, 1, 0, 0 };

        /// <summary>The seats' colours: the capsules' before them, each a dye of the time.</summary>
        public static readonly Color[] Colours =
        {
            new Color(0.55f, 0.16f, 0.12f), new Color(0.13f, 0.25f, 0.45f), new Color(0.62f, 0.50f, 0.18f),
            new Color(0.18f, 0.38f, 0.22f), new Color(0.42f, 0.22f, 0.45f), new Color(0.70f, 0.42f, 0.20f),
            new Color(0.25f, 0.45f, 0.50f), new Color(0.50f, 0.50f, 0.48f),
        };

        /// <summary>
        /// Who each of sixteen seats is (the most a ship has), in Figures' order: of any eight
        /// seats in a row, two or three women of two builds or three, a heavy man and a slight
        /// one, the rest of middling build or broad — and each seat past the eighth, whose
        /// colour comes round again, is someone else than the seat eight before it.
        /// </summary>
        private static readonly int[] Who =
        {
            Man, Woman, Stout, Slight, Slender, Broad, Man, Stout,
            Fuller, Slight, Broad, Woman, Stout, Slight, Slender, Man,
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

        /// <summary>A woman's hat: black felt, a brown, a navy, a dove grey.</summary>
        private static readonly Color[] Felts =
        {
            new Color(0.06f, 0.055f, 0.05f), new Color(0.22f, 0.15f, 0.10f), new Color(0.10f, 0.12f, 0.20f),
            new Color(0.40f, 0.39f, 0.37f),
        };

        /// <summary>A working man's waistcoat, in a dark wool whose weave shows: a brown, a charcoal, a navy, a moleskin.</summary>
        private static readonly Color[] Waistcoats =
        {
            new Color(0.22f, 0.15f, 0.10f), new Color(0.20f, 0.20f, 0.21f), new Color(0.11f, 0.13f, 0.22f),
            new Color(0.30f, 0.26f, 0.20f),
        };

        /// <summary>A second-class man's tie: a maroon, a navy, a black, a bottle green.</summary>
        private static readonly Color[] Ties =
        {
            new Color(0.20f, 0.05f, 0.06f), new Color(0.06f, 0.08f, 0.18f), new Color(0.03f, 0.03f, 0.03f),
            new Color(0.05f, 0.13f, 0.08f),
        };

        private static readonly int[] Skins = { 1, 2, 0, 0, 1, 2, 1, 0 };
        private static readonly bool[] Caps = { true, true, false, false, false, true, true, true };

        /// <summary>Which of the hands wear a waistcoat over the shirt; the others braces.</summary>
        private static readonly bool[] Vests = { true, false, false, false, false, false, true, false };

        /// <summary>
        /// How tall each stands, as a share of the sim's body (1.70 m to the crown): nobody is
        /// taller than that, and a woman of 1912 stood some 8 cm under a man (1.58 to 1.62 m).
        /// </summary>
        private static readonly float[] Heights = { 1.0f, 0.975f, 0.99f, 0.965f, 1.0f, 0.98f, 0.97f, 0.99f };

        private static readonly float[] Womens = { 0.94f, 0.93f, 0.955f, 0.945f, 0.935f, 0.95f, 0.94f, 0.93f };

        /// <summary>Which of Figures it is, and whether that is a woman.</summary>
        public readonly int Figure;
        public readonly bool IsWoman;

        /// <summary>The mesh of its clothes, and of what is on its feet.</summary>
        public readonly string Outfit;
        public readonly string Feet;

        /// <summary>Whether a man wears a flat cap or a bowler, or a woman a hat.</summary>
        public readonly bool Cap;
        public readonly bool Braces;

        /// <summary>Whether a hand wears a waistcoat over his shirt (in place of braces showing).</summary>
        public readonly bool Waistcoat;

        /// <summary>Which skin of the kit's: 0 young, 1 grown, 2 old a man's, and 3 to 5 a woman's the same.</summary>
        public readonly int Skin;
        public readonly Color Hair;

        /// <summary>The seat's colour as its coat, its shirt or her blouse has it, its trousers' or her skirt's, its boots' and its cap's or her hat's.</summary>
        public readonly Color Upper;
        public readonly Color Lower;
        public readonly Color Shirt;
        public readonly Color Leather;
        public readonly Color Cloth;

        /// <summary>A hand's waistcoat's wool, and a man's tie's silk.</summary>
        public readonly Color Vest;
        public readonly Color Tie;

        /// <summary>How tall it stands, as a share of the sim's body: nobody is taller than that.</summary>
        public readonly float Height;

        /// <summary>Its head of hair, of HairStyles (a woman's is always her hair put up, "Hair").</summary>
        public readonly string HairStyle;

        /// <summary>Whether a man wears a moustache, and a beard with it.</summary>
        public readonly bool Moustached;
        public readonly bool Bearded;

        /// <summary>Which shape of each group of Faces its face takes: its index there, or -1 for none.</summary>
        private readonly int _jaw;
        private readonly int _nose;
        private readonly int _cheeks;
        private readonly int _chin;

        public FigureLook(int seat)
        {
            int at = ((seat % Colours.Length) + Colours.Length) % Colours.Length;
            Figure = Who[((seat % Round) + Round) % Round];
            IsWoman = WomanOf(Figure);
            Outfit = IsWoman ? Blouse : Outfits[at % Outfits.Length];
            bool suit = Outfit == "Suit";
            Feet = suit ? "Shoes" : "Boots";
            Cap = Caps[at];
            Waistcoat = Outfit == "Hand" && Vests[at];
            Braces = Outfit == "Hand" && !Waistcoat;
            Skin = Skins[at] + (IsWoman ? 3 : 0);
            Hair = Hairs[at];

            // Cloth takes a dye duller than paint: the seat's colour drawn toward its own grey.
            // A suit is that as a dark cloth has it, and of one piece.
            Color dye = Color.Lerp(Colours[at], Color.white * Colours[at].grayscale, 0.3f) * 0.8f;
            Upper = suit ? dye * 0.55f : dye;
            Lower = suit ? Upper : Trousers[at % Trousers.Length];
            Shirt = Shirts[at % Shirts.Length];
            Leather = suit ? new Color(0.20f, 0.11f, 0.06f) : new Color(0.07f, 0.06f, 0.055f);
            Cloth = IsWoman ? Felts[at % Felts.Length] : suit ? Felts[at % 2] : Trousers[(at + 1) % Trousers.Length];
            Vest = Waistcoats[at % Waistcoats.Length];
            Tie = suit ? new Color(0.025f, 0.025f, 0.03f) : Ties[at % Ties.Length];
            Height = IsWoman ? Womens[at] : Heights[at];

            int round = ((seat % Round) + Round) % Round;
            HairStyle = IsWoman ? "Hair" : HairStyles[Heads[round]];
            Moustached = !IsWoman && Whiskered[round] >= 1;
            Bearded = !IsWoman && Whiskered[round] >= 2;

            // A face of its own from the seat alone, as its clothes are: a jaw, a nose, cheeks and a chin, each in turn.
            _jaw = (round % 3) - 1;
            _nose = (((round * 3) + (round / 4)) % 4) - 1;
            _cheeks = ((round * 5) + 1) % 4 - 1;
            _chin = (round * 7) % 3 == 0 ? 0 : -1;
        }

        /// <summary>How far its face goes toward a blend shape of Faces, 0 to 1: none for one it does not take.</summary>
        public float Face(string shape)
        {
            int[] taken = { _jaw, _nose, _cheeks, _chin };
            for (int group = 0; group < Faces.Length; group++)
            {
                int at = System.Array.IndexOf(Faces[group], shape);
                if (at >= 0)
                {
                    return taken[group] == at ? FaceWeight : 0f;
                }
            }

            return 0f;
        }

        /// <summary>Whether a mesh of its figure's file, by its name less any _LOD1, is worn by it.</summary>
        public bool Wears(string part)
        {
            bool suit = Outfit == "Suit";
            return part == "Body" || part == Dressed || part == Feet
                || part == (Cap ? HairStyle + Capped : HairStyle)
                || (part == Moustache && Moustached) || (part == Beard && Bearded)
                || (part == "Cap" && Cap && !IsWoman && !suit) || (part == Bowler && Cap && suit) || (part == "Hat" && Cap && IsWoman)
                || (part == "Braces" && Braces) || (part == Skirt && IsWoman)
                || IsPiece(part);
        }

        /// <summary>Whether a mesh is one of the pieces its outfit is buttoned up with (Pieces): a hand's waistcoat only on a hand who wears one.</summary>
        public bool IsPiece(string part)
        {
            if (IsWoman || !part.StartsWith(Outfit, System.StringComparison.Ordinal) || part.Length == Outfit.Length)
            {
                return false;
            }

            string piece = part.Substring(Outfit.Length);
            return System.Array.IndexOf(Pieces, piece) >= 0 && (piece != "Waistcoat" || Outfit != "Hand" || Waistcoat);
        }

        /// <summary>
        /// Whether a mesh of its figure is drawn on its own arms before its eyes
        /// (FirstPersonArms): its body, its outfit and the cuffs at its sleeves; nothing at its
        /// neck or on its chest, which the eyes never see.
        /// </summary>
        public bool OnArms(string part)
        {
            return part == "Body" || part == Dressed || (part == Outfit + "Cuffs" && IsPiece(part));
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
                case "Bodice":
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
                case "Skirt":
                    return Over(Lower);
                case "Leather":
                    return Over(Leather);
                case "Hair":
                case "HairUp":
                case "HairCrop":
                case "HairSlick":
                case "Moustache":
                case "Beard":
                case "Brows":
                    return Over(Hair);
                case "Cap":
                case "Hat":
                    return Over(Cloth);
                case "Ribbon":
                    // A plain silk with no weave of its own: the colour itself, a shade under the seat's.
                    Color ribbon = Upper * 0.8f;
                    ribbon.a = 1f;
                    return ribbon;
                case "Stockings":
                    // Black lisle, drawn plain: the colour itself.
                    return new Color(0.035f, 0.032f, 0.032f);
                case "Waistcoat":
                    return Over(Vest);
                case "Bowler":
                    return Over(Cloth);
                case "Collar":
                    // Starched linen, drawn plain: the colour itself, a white a little off.
                    return new Color(0.80f, 0.79f, 0.76f);
                case "Tie":
                    return Tie;
                case "Hatband":
                    return new Color(0.02f, 0.02f, 0.02f);
                case "Buttons":
                    // Horn and bone, drawn plain.
                    return new Color(0.06f, 0.05f, 0.04f);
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
