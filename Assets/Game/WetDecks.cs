using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her open decks soaked where the sea has been (DeckWetness), drawn: a decal over each,
    /// laid down onto it, darkening its planks and making them shine as wet wood does, as
    /// wet as each patch is. It touches only her weathered faces (MatchView.Weathered), never
    /// a person standing there. Each piece of her has its own, under its node, over the
    /// stretch of each deck that piece holds (SinkSchedule.SpanOf) — the whole ship all of
    /// it —, each showing its share of the deck's one picture: so once her hull parts, a deck
    /// across the cut is drawn soaked on both pieces as each stands (the Godot game's
    /// FxPieces), and a piece not standing hides its own with its node.
    /// </summary>
    public sealed class WetDecks
    {
        /// <summary>A deck's wet decal is drawn to this far from the eye, in metres, measured to its nearest edge: past it a deck is too small on the screen for its wetness to show.</summary>
        public const float Reach = 100f;

        /// <summary>A soaked patch: the colour wet planks go toward, how far, and how smooth they shine.</summary>
        public static readonly Color Soaked = new Color(0.07f, 0.055f, 0.04f, 1f);
        public const float SoakedShare = 0.55f;
        public const float SoakedSmoothness = 0.82f;

        /// <summary>How deep over and under a deck's top its decal reaches, in metres.</summary>
        public const float Depth = 0.3f;

        private readonly DeckWetness _wetness;
        private readonly List<Texture2D> _maps = new List<Texture2D>();

        /// <summary>Per deck, its decal on each piece of her that holds some of it.</summary>
        private readonly List<List<DecalProjector>> _decals = new List<List<DecalProjector>>();

        /// <summary>A deck's decals on her pieces, the node of each piece in turn, whole ship first; the stretch of her each piece holds, along her.</summary>
        public WetDecks(DeckWetness wetness, IReadOnlyList<Transform> pieces, IReadOnlyList<Vec2> spans, Material? decal)
        {
            _wetness = wetness;
            if (decal == null)
            {
                return;
            }

            List<Transform> holders = new List<Transform>();
            for (int piece = 0; piece < pieces.Count; piece++)
            {
                GameObject holder = new GameObject("Wet decks");
                holder.transform.SetParent(pieces[piece], false);
                holders.Add(holder.transform);
            }

            foreach (DeckWetness.Deck deck in wetness.Decks)
            {
                // Across her along the map's width, along her up it.
                Texture2D map = new Texture2D(deck.Across, deck.Along, TextureFormat.RGBA32, false, false)
                {
                    name = "Wet " + deck.Platform.Name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                Material material = new Material(decal) { name = map.name };
                material.SetTexture("_BaseColorMap", map);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_AffectAlbedo", 1f);
                material.SetFloat("_AffectSmoothness", 1f);
                material.SetFloat("_DecalSmoothness", SoakedSmoothness);

                Rect2 area = deck.Platform.Area;
                List<DecalProjector> drawn = new List<DecalProjector>();
                for (int piece = 0; piece < holders.Count; piece++)
                {
                    Vec2 span = piece == 0 || piece >= spans.Count ? new Vec2(double.NegativeInfinity, double.PositiveInfinity) : spans[piece];
                    if (!Stretch(area, span, out double middle, out double length, out Vector2 scale, out Vector2 bias))
                    {
                        continue;
                    }

                    GameObject made = new GameObject(map.name);
                    made.transform.SetParent(holders[piece], false);
                    made.transform.localPosition = Axes.Point(middle, deck.Platform.Height, area.GetCenter().Y);

                    // Looking down onto the deck: its x her starboard, its y her bow.
                    made.transform.localRotation = Quaternion.LookRotation(Vector3.down, Axes.Point(1.0, 0.0, 0.0));
                    DecalProjector projector = made.AddComponent<DecalProjector>();
                    projector.material = material;
                    projector.size = new Vector3((float)area.Size.Y, (float)length, Depth * 2f);
                    projector.pivot = Vector3.zero;
                    projector.uvScale = scale;
                    projector.uvBias = bias;
                    projector.decalLayerMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Weathered;
                    projector.startAngleFade = 60f;
                    projector.endAngleFade = 88f;
                    projector.drawDistance = Reach;
                    projector.enabled = false;
                    drawn.Add(projector);
                }

                _maps.Add(map);
                _decals.Add(drawn);
                deck.Changed = true;
            }
        }

        /// <summary>
        /// The stretch of a deck's area a piece holds, along her (x), as its decal draws it:
        /// its middle along her and its length, and the share of the deck's picture it shows —
        /// the picture's v running along her from the deck's aft edge. False where the piece
        /// holds none of it.
        /// </summary>
        public static bool Stretch(Rect2 area, Vec2 span, out double middle, out double length, out Vector2 scale, out Vector2 bias)
        {
            double from = System.Math.Max(area.Position.X, span.X);
            double to = System.Math.Min(area.Position.X + area.Size.X, span.Y);
            middle = (from + to) * 0.5;
            length = System.Math.Max(to - from, 0.0);
            scale = new Vector2(1f, area.Size.X > 0.0 ? (float)(length / area.Size.X) : 1f);
            bias = new Vector2(0f, area.Size.X > 0.0 ? (float)((from - area.Position.X) / area.Size.X) : 0f);
            return to > from;
        }

        /// <summary>Every deck's picture brought to its wetness; its decals hidden while it is dry.</summary>
        public void Show()
        {
            for (int index = 0; index < _decals.Count; index++)
            {
                DeckWetness.Deck deck = _wetness.Decks[index];
                if (!deck.Changed)
                {
                    continue;
                }

                deck.Changed = false;
                Color32[] pixels = new Color32[deck.Shown.Length];
                bool any = false;
                Color32 soaked = Soaked;
                for (int i = 0; i < deck.Along; i++)
                {
                    for (int j = 0; j < deck.Across; j++)
                    {
                        byte level = deck.Shown[(i * deck.Across) + j];
                        any |= level != 0;
                        soaked.a = (byte)Mathf.RoundToInt(255f * SoakedShare * level / DeckWetness.Levels);
                        pixels[(i * deck.Across) + j] = soaked;
                    }
                }

                _maps[index].SetPixels32(pixels);
                _maps[index].Apply(false);
                foreach (DecalProjector decal in _decals[index])
                {
                    decal.enabled = any;
                }
            }
        }
    }
}
