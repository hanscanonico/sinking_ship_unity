using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her plating wet over the sea (HullWetness), drawn: on each side of her a decal thrown in
    /// across it toward her centreline, keel to sheer, darkening her paint and making it shine
    /// as wet paint does, as wet as each patch is. It touches only her weathered faces
    /// (MatchView.Weathered), her body in the open air, never a person or what is inside her;
    /// once her hull has parted, each piece of her carries its stretch of it. Its pictures are
    /// sent again only every HullWetness.Round ticks, and only when they have changed.
    /// </summary>
    public sealed class WetHull
    {
        /// <summary>Her plating's wet decal is drawn to this far from the eye, in metres, measured to its nearest edge.</summary>
        public const float Reach = 100f;

        /// <summary>Wet paint: the colour it goes toward, how far, and how smooth it shines.</summary>
        public static readonly Color Wet = new Color(0.004f, 0.004f, 0.005f, 1f);
        public const float WetShare = 0.6f;
        public const float WetSmoothness = 0.85f;

        private readonly HullWetness _wetness;
        private readonly List<Texture2D> _maps = new List<Texture2D>();
        private readonly List<List<DecalProjector>> _decals = new List<List<DecalProjector>>();
        private Color32[] _pixels = System.Array.Empty<Color32>();

        /// <summary>A side's decals on her pieces, the node of each piece in turn, whole ship first; the stretch of her each piece holds, along her.</summary>
        public WetHull(HullWetness wetness, IReadOnlyList<Transform> pieces, IReadOnlyList<Vec2> spans, double beam, Material? decal)
        {
            _wetness = wetness;
            if (decal == null || wetness.Sides.Count == 0)
            {
                return;
            }

            _pixels = new Color32[wetness.Columns * wetness.Rows];
            List<Transform> holders = new List<Transform>();
            for (int piece = 0; piece < pieces.Count; piece++)
            {
                GameObject holder = new GameObject("Wet hull");
                holder.transform.SetParent(pieces[piece], false);
                holders.Add(holder.transform);
            }

            Rect2 length = new Rect2(wetness.Aft, 0.0, wetness.Fore - wetness.Aft, 0.0);
            float high = (float)(wetness.Top - wetness.Bottom);
            float deep = (float)beam + 1f;
            foreach (HullWetness.Side side in wetness.Sides)
            {
                // Along her across the picture's width — from her stern on her starboard side, from
                // her bow on her port side, as each decal's width runs —, up her side up it.
                string named = side.Way > 0 ? "Wet starboard plating" : "Wet port plating";
                Texture2D map = new Texture2D(wetness.Columns, wetness.Rows, TextureFormat.RGBA32, false, false)
                {
                    name = named,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                Material material = new Material(decal) { name = named };
                material.SetTexture("_BaseColorMap", map);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_AffectAlbedo", 1f);
                material.SetFloat("_AffectSmoothness", 1f);

                // Only the wet: none of the rust's relief, metal or mask, the shine as smooth as
                // wet paint and as strong as the picture is wet, at its full share.
                material.SetTexture("_NormalMap", null);
                material.SetTexture("_MaskMap", null);
                material.SetFloat("_AffectNormal", 0f);
                material.SetFloat("_AffectMetal", 0f);
                material.SetFloat("_AffectAO", 0f);
                material.SetFloat("_MaskBlendSrc", 0f);
                material.SetFloat("_Smoothness", WetSmoothness);
                material.SetFloat("_DecalBlend", 1f);
                HDMaterial.ValidateMaterial(material);

                List<DecalProjector> drawn = new List<DecalProjector>();
                for (int piece = 0; piece < holders.Count; piece++)
                {
                    Vec2 span = piece == 0 || piece >= spans.Count ? new Vec2(double.NegativeInfinity, double.PositiveInfinity) : spans[piece];
                    if (!WetDecks.Stretch(length, span, out double middle, out double stretch, out Vector2 scale, out Vector2 bias))
                    {
                        continue;
                    }

                    GameObject made = new GameObject(named);
                    made.transform.SetParent(holders[piece], false);
                    made.transform.localPosition = Axes.Point(middle, (wetness.Bottom + wetness.Top) * 0.5, side.Way * deep * 0.5);

                    // Thrown in from her side toward her centreline, its up her up: its width runs
                    // toward her bow on her starboard side and toward her stern on her port side.
                    made.transform.localRotation = Quaternion.LookRotation(Axes.Point(0.0, 0.0, -side.Way), Vector3.up);
                    DecalProjector projector = made.AddComponent<DecalProjector>();
                    projector.material = material;
                    projector.size = new Vector3((float)stretch, high, deep);
                    projector.pivot = Vector3.zero;
                    projector.uvScale = new Vector2(scale.y, 1f);
                    projector.uvBias = new Vector2(side.Way > 0 ? bias.y : 1f - bias.y - scale.y, 0f);
                    projector.decalLayerMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Weathered;
                    projector.startAngleFade = 60f;
                    projector.endAngleFade = 88f;
                    projector.drawDistance = Reach;
                    projector.enabled = false;
                    drawn.Add(projector);
                }

                _maps.Add(map);
                _decals.Add(drawn);
            }
        }

        /// <summary>Each side's picture brought to its wetness at a tick, every Round ticks; its decals hidden while it is dry.</summary>
        public void Show(int tick)
        {
            if (tick % HullWetness.Round != 0)
            {
                return;
            }

            for (int index = 0; index < _decals.Count; index++)
            {
                HullWetness.Side side = _wetness.Sides[index];
                if (!side.Changed)
                {
                    continue;
                }

                side.Changed = false;
                bool any = false;
                Color32 wet = Wet;
                int columns = _wetness.Columns;
                int rows = _wetness.Rows;
                for (int column = 0; column < columns; column++)
                {
                    // The picture's u runs along each decal's width: her bow first on her port side.
                    int across = side.Way > 0 ? column : columns - 1 - column;
                    for (int row = 0; row < rows; row++)
                    {
                        byte level = side.Shown[(column * rows) + row];
                        any |= level != 0;
                        wet.a = (byte)Mathf.RoundToInt(255f * WetShare * level / HullWetness.Levels);
                        _pixels[(row * columns) + across] = wet;
                    }
                }

                _maps[index].SetPixels32(_pixels);
                _maps[index].Apply(false);
                foreach (DecalProjector decal in _decals[index])
                {
                    decal.enabled = any;
                }
            }
        }
    }
}
