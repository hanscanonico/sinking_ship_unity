using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// The view from under the water inside her (the Godot game's Underwater, for a flooded
    /// cell's own water; HDRP's own underwater is the sea's, and is off in her cells): while
    /// the eye is under its cell's water, as the pose has that water's level and nothing else
    /// (UnderCell), the volume of the look under it comes up — a murk closing the view in to a
    /// few metres, the colour of the water lit as the cell is lit (Murk), the light through it
    /// filtered green and dimmed —, and the sheet of the water overhead is seen from below
    /// (her water's paints are two-sided). It goes the moment the eye comes up, as the sea's
    /// does. Its exposure holds the eye from opening wide on the dark under the water, there and
    /// under the sea (HDRP's own look, the volume's murk and filter left off): opened on a near-black
    /// frame, the eye's fill and the water's colour came out flat, saturated cyan or emerald
    /// beside black (#280).
    /// </summary>
    public sealed class EyeWater
    {
        /// <summary>
        /// What the murk is lit to, in nits, by what lights the eye's cell: lamplight scattered
        /// in water that has come in through her hold, a dim red on her emergency power, and on
        /// nothing only what the eye's own fill (EyeFill) lends the water before it.
        /// </summary>
        public static readonly Color MainMurk = new Color(2.4f, 7.0f, 6.4f);
        public static readonly Color EmergencyMurk = new Color(3.6f, 2.0f, 1.6f);
        public static readonly Color DarkMurk = new Color(0.75f, 2.1f, 1.95f);

        /// <summary>
        /// The light through the water, filtered and dulled: toward a grey green, not the cyan
        /// that, with the eye opened wide, flattened every face before it (#280).
        /// </summary>
        public static readonly Color Filter = new Color(0.74f, 0.86f, 0.8f);
        public const float Saturation = -45f;

        /// <summary>
        /// How far the eye opens at most under the water, as the least exposure (EV100): in her
        /// cells, a fifth of a stop short of what her lamp-lit rooms let it (4.4), so a cell lit only by
        /// the eye's fill stays dark while a flooded room's lamps still show its deckhead (at 6.5,
        /// and at 5.4, a lit room under the water was black); under the sea, a little short of
        /// the dusk's (9), so the deep sea at dusk is dark, not one featureless emerald, and her
        /// stern gear still shows in it (at 11.5 it was black, at 9.8 all but lost).
        /// </summary>
        public const float CellExposure = 4.6f;
        public const float SeaExposure = 9.4f;

        private readonly Volume? _volume;
        private Fog? _fog;
        private ColorAdjustments? _filter;
        private Exposure? _exposure;
        private bool _sea;
        private ShipPower.Power _lit = (ShipPower.Power)(-1);

        public EyeWater(Volume? volume)
        {
            _volume = volume;
            if (_volume != null)
            {
                _volume.weight = 0f;

                // Its own copy of the profile, so the murk's colour is not written into the asset.
                _volume.profile.TryGet(out _fog);
                _volume.profile.TryGet(out _filter);
                _volume.profile.TryGet(out _exposure);
            }
        }

        /// <summary>Whether the eye is under the water of a cell of hers now.</summary>
        public bool Under { get; private set; }

        /// <summary>Whether the eye is under the sea now, out of every cell of hers.</summary>
        public bool UnderSea { get; private set; }

        /// <summary>
        /// Whether an eye at a world height is under the water of its cell, by the levels a pose
        /// has for her cells (ShipPose.Levels): none in no cell, or a cell the pose has no level for.
        /// </summary>
        public static bool UnderCell(int cell, double height, double[] levels)
        {
            return cell != CellMap.None && cell < levels.Length && height < levels[cell];
        }

        /// <summary>The murk's colour, in nits, of water in a cell lit so (MainMurk, EmergencyMurk, DarkMurk).</summary>
        public static Color Murk(ShipPower.Power lit)
        {
            return lit == ShipPower.Power.Main ? MainMurk : lit == ShipPower.Power.Emergency ? EmergencyMurk : DarkMurk;
        }

        /// <summary>
        /// Shows the look under the water, or not, for an eye under its cell's water or not, in a
        /// cell lit so; or under the sea, where only its exposure holds (HDRP's own underwater is
        /// the sea's look).
        /// </summary>
        public void Show(bool under, ShipPower.Power lit, bool underSea = false)
        {
            Under = under;
            UnderSea = underSea && !under;
            if (_volume == null)
            {
                return;
            }

            float weight = under || UnderSea ? 1f : 0f;
            if (_volume.weight != weight)
            {
                _volume.weight = weight;
            }

            if (UnderSea != _sea)
            {
                _sea = UnderSea;
                if (_fog != null)
                {
                    _fog.active = !_sea;
                }

                if (_filter != null)
                {
                    _filter.active = !_sea;
                }

                if (_exposure != null)
                {
                    _exposure.limitMin.value = _sea ? SeaExposure : CellExposure;
                }
            }

            if (_fog != null && lit != _lit)
            {
                _lit = lit;
                _fog.color.value = Murk(lit);
            }
        }
    }
}
