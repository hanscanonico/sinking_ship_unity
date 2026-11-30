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
    /// does.
    /// </summary>
    public sealed class EyeWater
    {
        /// <summary>
        /// What the murk is lit to, in nits, by what lights the eye's cell: lamplight scattered
        /// in water that has come in through her hold, a dim red on her emergency power, and on
        /// nothing only what the eye's own fill (EyeFill) lends the water before it.
        /// </summary>
        public static readonly Color MainMurk = new Color(0.35f, 1.1f, 1.0f);
        public static readonly Color EmergencyMurk = new Color(0.18f, 0.07f, 0.05f);
        public static readonly Color DarkMurk = new Color(0.02f, 0.05f, 0.05f);

        private readonly Volume? _volume;
        private Fog? _fog;
        private ShipPower.Power _lit = (ShipPower.Power)(-1);

        public EyeWater(Volume? volume)
        {
            _volume = volume;
            if (_volume != null)
            {
                _volume.weight = 0f;

                // Its own copy of the profile, so the murk's colour is not written into the asset.
                _volume.profile.TryGet(out _fog);
            }
        }

        /// <summary>Whether the eye is under the water now.</summary>
        public bool Under { get; private set; }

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

        /// <summary>Shows the look under the water, or not, for an eye under its cell's water or not, in a cell lit so.</summary>
        public void Show(bool under, ShipPower.Power lit)
        {
            Under = under;
            if (_volume == null)
            {
                return;
            }

            float weight = under ? 1f : 0f;
            if (_volume.weight != weight)
            {
                _volume.weight = weight;
            }

            if (_fog != null && lit != _lit)
            {
                _lit = lit;
                _fog.color.value = Murk(lit);
            }
        }
    }
}
