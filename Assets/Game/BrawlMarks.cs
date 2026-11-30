using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The brawl's marks on the deck, drawn from two snapshots (the Godot game's BrawlMarks):
    /// where a body braces, its boots scuff the planks over the arc its brace covers — a soft
    /// smudge of dark wood dust, skid marks dragged in toward the feet and a pale crescent of
    /// torn grain at its far edge. A decal laid down onto her decks (MatchView.Trodden) in her
    /// plane, under the whole ship's node so it follows her pose; on a flat floor alone, never
    /// on a stair, never under the sea, never once she has broken. It reaches past the body
    /// where the floor runs on, and shrinks back toward the body's own edge rather than run
    /// through a wall, over a railing or off the floor's edge (Surfaces), fitted again only as
    /// the planted body is moved or turns. One to a seat, shown while it braces; never on the
    /// seat whose eyes the view is in. Presentation only: it never moves a body, and never
    /// reads a live PlayerState.
    /// </summary>
    public sealed class BrawlMarks
    {
        /// <summary>
        /// How far the scuffs reach from the middle of the feet at most, in metres, and as
        /// shares of that: where the smudge starts, its darkest ring, and its far edge.
        /// </summary>
        public const double ScuffReach = 0.8;
        public const double ScuffFrom = 0.3;
        public const double ScuffDeepest = 0.55;
        public const double ScuffTo = 1.0;

        /// <summary>The smudge's opacity at its darkest, the skid marks' and the crescent's.</summary>
        public const double SmudgeAlpha = 0.45;
        public const double SkidAlpha = 0.7;
        public const double DustAlpha = 0.65;

        /// <summary>How far in from either end of the arc a band fades out, as a share of the arc.</summary>
        public const double Feather = 0.3;

        /// <summary>
        /// Skid marks across the arc, as shares of it, how wide each is at its widest, in
        /// metres, and between which shares of the reach each runs.
        /// </summary>
        public static readonly double[] Skids = { 0.18, 0.36, 0.5, 0.64, 0.82 };
        public const double SkidWidth = 0.035;
        public const double SkidFrom = 0.35;
        public const double SkidTo = 0.85;

        /// <summary>
        /// The crescent's depth, as a share of the reach; it lies in soft clumps round the
        /// arc, pulled in by as much as DustRagged of the reach and thinned by as much as
        /// DustThin between them, so it never reads as a ruled arc.
        /// </summary>
        public const double DustDepth = 0.2;
        public const double DustRagged = 0.05;
        public const double DustThin = 0.9;

        /// <summary>
        /// Reaches tried, from ScuffReach down to the body's radius, as the scuffs are fitted;
        /// how far a planted body is moved, in metres, or turned, in radians, before they are
        /// fitted again; and how near the floor at the scuffs' edge must lie to the feet's
        /// height, in metres, for the floor to run on.
        /// </summary>
        public const int Fits = 4;
        public const double RefitMove = 0.05;
        public const double RefitTurn = 0.1;
        public const double FloorStep = 0.02;

        /// <summary>How many pixels the picture is across: it covers twice the reach, the feet at its middle.</summary>
        public const int PictureSize = 256;

        /// <summary>How deep over and under the feet the decal reaches, in metres.</summary>
        public const float Depth = 0.15f;

        /// <summary>The scuffs' dark wood dust and the pale torn grain, as the Godot game's palette has them.</summary>
        public static readonly Color32 Scuff = new Color32(0x2b, 0x1d, 0x14, 0xff);
        public static readonly Color32 ScuffDust = new Color32(0xe9, 0xd3, 0xa8, 0xff);

        /// <summary>How smooth scuffed planks are: dry and matte.</summary>
        public const float ScuffSmoothness = 0.15f;

        private readonly BrawlRules _rules;
        private readonly DecalProjector?[] _decals;
        private readonly bool[] _shown;
        private readonly Vec3[] _fittedAt;
        private readonly double[] _fittedFacing;
        private readonly double[] _fits;

        /// <summary>
        /// One mark to each seat, under the whole ship's node, its picture in a copy of a decal
        /// material; with no material or no node nothing is drawn but what would be is kept.
        /// </summary>
        public BrawlMarks(int seats, BrawlRules rules, Transform? ship, Material? decal)
        {
            _rules = rules;
            _decals = new DecalProjector?[seats];
            _shown = new bool[seats];
            _fittedAt = new Vec3[seats];
            _fittedFacing = new double[seats];
            _fits = new double[seats];
            Clear();
            if (ship == null || decal == null)
            {
                return;
            }

            Texture2D map = new Texture2D(PictureSize, PictureSize, TextureFormat.RGBA32, false, false)
            {
                name = "Scuffs",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            map.SetPixels32(Picture(PictureSize, rules.BraceArcDeg * Math.PI / 180.0));
            map.Apply(false, true);
            GameObject holder = new GameObject("Brawl marks");
            holder.transform.SetParent(ship, false);
            for (int seat = 0; seat < seats; seat++)
            {
                GameObject made = new GameObject("Scuffs " + seat);
                made.transform.SetParent(holder.transform, false);
                DecalProjector projector = made.AddComponent<DecalProjector>();
                projector.material = Paint(decal, map);
                projector.pivot = Vector3.zero;
                projector.decalLayerMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Trodden;
                projector.startAngleFade = 60f;
                projector.endAngleFade = 88f;

                // Hidden by its fade, never by turning it off: a projector turned on again in
                // the player was seen to draw nothing.
                projector.fadeFactor = 0f;
                _decals[seat] = projector;
            }
        }

        /// <summary>
        /// A seat's own copy of a decal material painting the scuffs' picture at its full
        /// strength, the dry planks under it as smooth as scuffed wood is.
        /// </summary>
        private static Material Paint(Material decal, Texture2D map)
        {
            Material material = new Material(decal) { name = map.name };
            material.SetTexture("_BaseColorMap", map);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_AffectAlbedo", 1f);
            material.SetFloat("_DecalBlend", 1f);
            material.SetFloat("_DecalSmoothness", ScuffSmoothness);

            // Its smoothness as thick as its dust lies, not over the whole of its box.
            material.SetFloat("_MaskBlendSrc", 0f);
            return material;
        }

        /// <summary>How many marks there are: one to a seat.</summary>
        public int Count => _shown.Length;

        /// <summary>Whether a seat's mark is shown now.</summary>
        public bool Shown(int seat) => _shown[seat];

        /// <summary>The share of ScuffReach a seat's mark was last fitted to.</summary>
        public double Fit(int seat) => _fits[seat];

        /// <summary>The decal of a seat's mark, or null where nothing is drawn: for its tests.</summary>
        public DecalProjector? Decal(int seat) => _decals[seat];

        /// <summary>
        /// A seat's mark as the snapshots have its body drawn: its entry now, the piece and
        /// frame it stands in, its feet in ship space and its facing as drawn, and whether its
        /// eyes are the view's; the whole ship's surfaces, and her pose now. Whether it is shown.
        /// </summary>
        public bool Show(
            int seat,
            Dictionary<string, object> entry,
            int piece,
            int up,
            Vec3 feet,
            double facing,
            bool eyes,
            Surfaces surfaces,
            ShipPose pose)
        {
            if (seat < 0 || seat >= _shown.Length)
            {
                return false;
            }

            bool wasShown = _shown[seat];

            // Scuffed planks are her decks': on any other face, or once she has broken, a brace leaves none.
            bool shown = piece == 0
                && up == (int)Faces.Up.Deck
                && !eyes
                && Scuffed(entry, feet, surfaces, pose);
            _shown[seat] = shown;
            DecalProjector? decal = _decals[seat];
            if (!shown)
            {
                if (decal != null && decal.fadeFactor > 0f)
                {
                    decal.fadeFactor = 0f;
                }

                return false;
            }

            bool turned = Math.Abs(SimMath.AngleDifference(facing, _fittedFacing[seat])) > RefitTurn;
            bool refit = !wasShown || turned || feet.DistanceTo(_fittedAt[seat]) > RefitMove;
            if (refit)
            {
                _fittedAt[seat] = feet;
                _fittedFacing[seat] = facing;
                _fits[seat] = Fitted(feet, facing, (int)entry["surface"], surfaces, _rules);
            }

            if (decal != null)
            {
                Transform placed = decal.transform;
                placed.localPosition = Axes.Point(feet);

                // Looking down onto the deck in her plane: the picture's up along the body's facing.
                placed.localRotation = Quaternion.LookRotation(Vector3.down, Axes.Point(Axes.Ahead(facing)));
                if (refit)
                {
                    float across = (float)(2.0 * ScuffReach * _fits[seat]);
                    decal.size = new Vector3(across, across, Depth * 2f);
                    decal.fadeFactor = 1f;
                }
            }

            return true;
        }

        /// <summary>Every mark gone, to be fitted afresh: a replay sought.</summary>
        public void Clear()
        {
            for (int seat = 0; seat < _shown.Length; seat++)
            {
                _shown[seat] = false;
                _fittedFacing[seat] = double.PositiveInfinity;
                _fits[seat] = 1.0;
                DecalProjector? decal = _decals[seat];
                if (decal != null)
                {
                    decal.fadeFactor = 0f;
                }
            }
        }

        /// <summary>
        /// Whether the body of a seat's snapshot entry, its feet drawn at a point of ship space,
        /// scuffs the floor: bracing, standing on a floor that is not a stair as the surfaces
        /// have it, and out of the sea under the pose.
        /// </summary>
        public static bool Scuffed(Dictionary<string, object> entry, Vec3 feet, Surfaces surfaces, ShipPose pose)
        {
            return (bool)entry["bracing"]
                && !(bool)entry["out"]
                && (int)entry["state"] == (int)PlayerState.PlayerBody.Grounded
                && !surfaces.IsRamp((int)entry["surface"])
                && !surfaces.Wet(feet, pose);
        }

        /// <summary>
        /// The share of ScuffReach the scuffs of a body planted at its feet on a surface, facing
        /// a way, reach without running through a wall, over a railing or off the floor's edge:
        /// the furthest of Fits tried, and the body's own radius when none will.
        /// </summary>
        public static double Fitted(Vec3 feet, double facing, int surface, Surfaces surfaces, BrawlRules rules)
        {
            double halfArc = rules.BraceArcDeg * Math.PI / 180.0;
            for (int step = 0; step < Fits; step++)
            {
                double reach = SimMath.Lerp(ScuffReach, rules.BodyRadius, (double)step / (Fits - 1));
                bool clear = true;
                for (int side = 0; side < 3 && clear; side++)
                {
                    Vec3 end = feet + (Axes.Ahead(facing + ((side - 1) * halfArc)) * reach);
                    clear = !surfaces.Blocked(feet, end, rules.BodyHeight, rules.StepHeight)
                        && !surfaces.Railed(feet, end, surface, rules)
                        && surfaces.Under(end, FloorStep) != Surfaces.None;
                }

                if (clear)
                {
                    return reach / ScuffReach;
                }
            }

            return rules.BodyRadius / ScuffReach;
        }

        /// <summary>
        /// The scuffs' picture, a square of pixels a side, row by row: twice the reach across,
        /// the feet at its middle and the facing up it, its brace covering a half arc either
        /// side of that, in radians. Its colour is the dust's, its alpha how thick it lies.
        /// </summary>
        public static Color32[] Picture(int size, double halfArc)
        {
            Color32[] pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    // In shares of the reach: along the facing up the rows, across it along them.
                    double across = ((2.0 * (column + 0.5)) / size) - 1.0;
                    double along = ((2.0 * (row + 0.5)) / size) - 1.0;
                    pixels[(row * size) + column] = At(along, across, halfArc);
                }
            }

            return pixels;
        }

        /// <summary>
        /// The scuffs at a point, in shares of the reach along the body's facing and across it:
        /// the smudge, the skid marks over it and the crescent over them.
        /// </summary>
        public static Color32 At(double along, double across, double halfArc)
        {
            double reach = Math.Sqrt((along * along) + (across * across));
            double angle = Math.Atan2(across, along);
            if (reach >= ScuffTo || Math.Abs(angle) >= halfArc)
            {
                return new Color32(Scuff.r, Scuff.g, Scuff.b, 0);
            }

            double share = (angle + halfArc) / (2.0 * halfArc);
            double fade = SmoothStep(0.0, Feather, Math.Min(share, 1.0 - share));
            double r = 0.0;
            double g = 0.0;
            double b = 0.0;
            double a = 0.0;
            Over(ref r, ref g, ref b, ref a, Scuff, SmudgeAlpha * Band(reach, ScuffFrom, ScuffDeepest, ScuffTo) * fade);
            foreach (double skid in Skids)
            {
                Over(ref r, ref g, ref b, ref a, Scuff, SkidAlpha * Skid(along, across, (2.0 * skid * halfArc) - halfArc));
            }

            double clump = Clump(share);
            double dust = Band(reach + (DustRagged * clump), ScuffTo - DustDepth, ScuffTo - (DustDepth * 0.5), ScuffTo);
            Over(ref r, ref g, ref b, ref a, ScuffDust, DustAlpha * dust * fade * (1.0 - (DustThin * clump)));
            if (a <= 0.0)
            {
                return new Color32(Scuff.r, Scuff.g, Scuff.b, 0);
            }

            return new Color32(Byte(r / a), Byte(g / a), Byte(b / a), Byte(a * 255.0));
        }

        /// <summary>
        /// How thin the dust lies a share of the way round the arc, 0…1: a few soft clumps of
        /// unequal size, the same every brace.
        /// </summary>
        public static double Clump(double share)
        {
            double wave = (Math.Sin((share * 17.0) + (Math.Sin(share * 7.0) * 1.6)) * 0.6) + (Math.Sin(share * 41.0) * 0.4);
            return Math.Max(0.0, Math.Min(1.0, 0.5 + (0.5 * wave)));
        }

        /// <summary>A band from one share of the reach to another: clear at both, full at its deepest between, rolled off softly.</summary>
        private static double Band(double reach, double from, double deepest, double to)
        {
            if (reach <= from || reach >= to)
            {
                return 0.0;
            }

            return reach < deepest ? SmoothStep(from, deepest, reach) : SmoothStep(to, deepest, reach);
        }

        /// <summary>
        /// A skid mark at an angle off the facing, at a point in shares of the reach: a thin
        /// streak dragged in toward the feet, tapering to nothing at both ends and either side.
        /// </summary>
        private static double Skid(double along, double across, double angle)
        {
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            double on = (along * cos) + (across * sin);
            double off = (across * cos) - (along * sin);
            double t = (on - SkidFrom) / (SkidTo - SkidFrom);
            if (t <= 0.0 || t >= 1.0)
            {
                return 0.0;
            }

            double taper = 1.0 - Math.Abs((2.0 * t) - 1.0);
            double half = SkidWidth * 0.5 * taper / ScuffReach;
            double side = Math.Abs(off) / half;
            return side >= 1.0 ? 0.0 : taper * (1.0 - (side * side));
        }

        /// <summary>A colour laid over what is under it at an opacity, straight alpha kept as premultiplied sums.</summary>
        private static void Over(ref double r, ref double g, ref double b, ref double a, Color32 colour, double alpha)
        {
            if (alpha <= 0.0)
            {
                return;
            }

            double under = 1.0 - alpha;
            r = (colour.r * alpha) + (r * under);
            g = (colour.g * alpha) + (g * under);
            b = (colour.b * alpha) + (b * under);
            a = alpha + (a * under);
        }

        private static byte Byte(double value)
        {
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(value)));
        }

        private static double SmoothStep(double from, double to, double value)
        {
            double t = Math.Max(0.0, Math.Min(1.0, (value - from) / (to - from)));
            return t * t * (3.0 - (2.0 * t));
        }
    }
}
