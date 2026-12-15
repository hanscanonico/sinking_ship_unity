using System.Collections.Generic;
using System.IO;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A bonus aboard drawn as a model of its kind (tools/models/bonuses.py; the Rust game's
    /// ADR 0076): the part named for the file its kind was read from (Data/bonuses/NAME.json,
    /// bonus_NAME), else the part named for its icon (bonus_ICON), else none, and LooseView
    /// draws it as the plain cylinder of its colour. So a kind the data adds is drawn by its own
    /// model the moment a part of its name is in the kit, and by its icon's until then. The part
    /// is as large as fits in the kind's size unstretched — its radius round, its height up —,
    /// the middle of its box's foot on the bonus's spot. Its Glow pieces are painted in the
    /// kind's mark and lit by it; the rest are in the kit's finishes. Drawn only (D5, D6).
    /// </summary>
    public static class BonusModels
    {
        /// <summary>What every bonus's part is named starting with.</summary>
        public const string Prefix = "bonus_";

        /// <summary>The parts a kind could be drawn by, the first the kit has winning: its file's, then its icon's.</summary>
        public static List<string> Candidates(BonusKind kind)
        {
            List<string> found = new List<string>();
            if (kind.ResourcePath.Length != 0)
            {
                string named = Path.GetFileNameWithoutExtension(kind.ResourcePath);
                if (named.Length != 0)
                {
                    found.Add(Prefix + named);
                }
            }

            if (kind.Icon.Length != 0)
            {
                found.Add(Prefix + kind.Icon);
            }

            return found;
        }

        /// <summary>The part a kind is drawn by, or null for the cylinder: no kit, or no part of its file's name or its icon's.</summary>
        public static string? PartOf(ModelKit? kit, BonusKind kind)
        {
            if (kit == null)
            {
                return null;
            }

            foreach (string part in Candidates(kind))
            {
                if (kit.Has(part))
                {
                    return part;
                }
            }

            return null;
        }

        /// <summary>
        /// How a part's own box is fitted into a kind's size: one scale every way, as large as
        /// fits across (twice the radius, both ways) and up (the height), and the shift that
        /// then brings its foot's middle to the spot (the rust game's loose_view::bonus_fit).
        /// </summary>
        public static (float Scale, Vector3 Shift) Fit(Bounds made, double radius, double height)
        {
            Vector3 size = Vector3.Max(made.size, Vector3.one * 1e-4f);
            float across = (float)(2.0 * radius);
            float scale = Mathf.Min(Mathf.Min(across / size.x, across / size.z), (float)height / size.y);
            Vector3 foot = new Vector3(made.center.x, made.min.y, made.center.z);
            return (scale, -foot * scale);
        }

        /// <summary>A part's meshes as one, a submesh to each finish of the kit (PropModels.Gathered).</summary>
        public static Mesh Made(ModelKit kit, string part)
        {
            PropModels.Gathered gathered = new PropModels.Gathered();
            gathered.Add(kit, part, Matrix4x4.identity);
            Mesh mesh = new Mesh { name = part };
            gathered.Into(mesh);
            return mesh;
        }

        /// <summary>The materials a part is drawn in: the kit's, a finish to a submesh, but its Glow in the bonus's own paint.</summary>
        public static Material[] Coats(ModelKit kit, Material glow)
        {
            Material[] coats = (Material[])kit.Materials.Clone();
            coats[(int)Finish.Glow] = glow;
            return coats;
        }

        /// <summary>Whether a part has a piece painted in its kind's mark.</summary>
        public static bool Painted(ModelKit kit, string part)
        {
            foreach (ModelKit.Piece piece in kit.Part(part))
            {
                if (piece.Finish == Finish.Glow)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The submesh a model's painted pieces are in, which its kind's coat is set on.</summary>
        public static int PaintedSubmesh => (int)Finish.Glow;
    }
}
