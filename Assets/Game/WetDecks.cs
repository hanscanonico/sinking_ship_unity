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
    /// a person standing there. Hidden once she has broken.
    /// </summary>
    public sealed class WetDecks
    {
        /// <summary>A soaked patch: the colour wet planks go toward, how far, and how smooth they shine.</summary>
        public static readonly Color Soaked = new Color(0.07f, 0.055f, 0.04f, 1f);
        public const float SoakedShare = 0.55f;
        public const float SoakedSmoothness = 0.82f;

        /// <summary>How deep over and under a deck's top its decal reaches, in metres.</summary>
        public const float Depth = 0.3f;

        private readonly DeckWetness _wetness;
        private readonly List<Texture2D> _maps = new List<Texture2D>();
        private readonly List<DecalProjector> _decals = new List<DecalProjector>();
        private readonly GameObject? _holder;

        public WetDecks(DeckWetness wetness, Transform ship, Material? decal)
        {
            _wetness = wetness;
            if (decal == null)
            {
                return;
            }

            _holder = new GameObject("Wet decks");
            _holder.transform.SetParent(ship, false);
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
                Vec2 middle = area.GetCenter();
                GameObject made = new GameObject(map.name);
                made.transform.SetParent(_holder.transform, false);
                made.transform.localPosition = Axes.Point(middle.X, deck.Platform.Height, middle.Y);

                // Looking down onto the deck: its x her starboard, its y her bow.
                made.transform.localRotation = Quaternion.LookRotation(Vector3.down, Axes.Point(1.0, 0.0, 0.0));
                DecalProjector projector = made.AddComponent<DecalProjector>();
                projector.material = material;
                projector.size = new Vector3((float)area.Size.Y, (float)area.Size.X, Depth * 2f);
                projector.pivot = Vector3.zero;
                projector.decalLayerMask = (UnityEngine.Rendering.HighDefinition.RenderingLayerMask)MatchView.Weathered;
                projector.startAngleFade = 60f;
                projector.endAngleFade = 88f;
                projector.enabled = false;
                _maps.Add(map);
                _decals.Add(projector);
                deck.Changed = true;
            }
        }

        /// <summary>Every deck's picture brought to its wetness, and hidden when dry or when she is in pieces.</summary>
        public void Show(bool whole)
        {
            if (_holder == null)
            {
                return;
            }

            _holder.SetActive(whole);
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
                _decals[index].enabled = any;
            }
        }
    }
}
