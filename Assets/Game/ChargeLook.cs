using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// How a shove coming and a bonus worn are shown on a person, read off its seat's snapshot
    /// entry and nothing else (D5): the Godot game's Brawler._show_hands and _show_heat,
    /// BrawlerCharge.filled and Brawler.wear_bonuses. The hands glow through a wind-up, throb
    /// brighter through a charge, flare as the shove lands and cool as it eases off; a charge
    /// held — and the shove it lets go — streams sparks off the fists and shoulders, more and
    /// faster as it fills, and once it walks, speed lines behind it; a bonus worn is a band
    /// round the chest in its kind's colour. What draws them is SeatCharge's.
    /// </summary>
    public static class ChargeLook
    {
        /// <summary>The hands' glow, 0…1: held through a wind-up, throbbing over it through a charge, full as the shove lands, gone FlashFade after.</summary>
        public const float WindupGlow = 0.8f;
        public const float ChargeGlow = 0.2f;
        public const float ChargePulse = 14f;
        public const float FlashFade = 0.15f;

        /// <summary>
        /// The share of that a seat's own hands show, under its eye: enough to feel the shove
        /// land, not so much they wash out. At half, a charge's ember was half again the screen's
        /// white on hands a dim room lights at a few per cent, and they read as flat orange gloves
        /// (#277); at a quarter, and given off through the skin's own colour (SeatCharge), the
        /// hands keep their knuckles and nails under it.
        /// </summary>
        public const float OwnGlow = 0.25f;

        /// <summary>Bands a seat wears at most, one a kind.</summary>
        public const int MostBands = 3;

        /// <summary>How full a charge of so many ticks held is, 0…1, from the ticks at which a held shove becomes a charge to those at which it is full.</summary>
        public static float Filled(double charge, int threshold, int full)
        {
            return full > threshold ? Mathf.Clamp01((float)((charge - threshold) / (full - threshold))) : (charge >= full ? 1f : 0f);
        }

        /// <summary>How full the charge of a seat's entry is, by the rules.</summary>
        public static float Filled(Dictionary<string, object> entry, BrawlRules rules)
        {
            return Filled((int)entry["charge"], Ticks.FromSeconds(rules.ChargeThreshold), Ticks.FromSeconds(rules.ChargeFull));
        }

        /// <summary>The action a seat's entry has it in.</summary>
        public static PlayerState.PlayerAction Action(Dictionary<string, object> entry)
        {
            return (PlayerState.PlayerAction)(int)entry["action"];
        }

        /// <summary>
        /// How much the hands glow, 0…1, in an action so many seconds after it began: a wind-up's
        /// steady glow, a charge's throb over it, the full flash of a shove landing, fading over
        /// FlashFade as it eases off; nothing else.
        /// </summary>
        public static float Glow(PlayerState.PlayerAction action, float since)
        {
            switch (action)
            {
                case PlayerState.PlayerAction.Windup:
                    return WindupGlow;
                case PlayerState.PlayerAction.Charge:
                    return WindupGlow + (ChargeGlow * (0.5f + (0.5f * Mathf.Sin(since * ChargePulse))));
                case PlayerState.PlayerAction.Active:
                    return 1f;
                case PlayerState.PlayerAction.Recovery:
                    return Mathf.Max(0f, 1f - (since / FlashFade));
                default:
                    return 0f;
            }
        }

        /// <summary>Whether sparks stream off a seat: while it holds a charge, and as the charged shove it let go lands.</summary>
        public static bool Sparks(PlayerState.PlayerAction action, int charge)
        {
            return action == PlayerState.PlayerAction.Charge || (action == PlayerState.PlayerAction.Active && charge > 0);
        }

        /// <summary>How much of a charge's walk a seat holding one goes at, 0…1, which its speed lines show; none but while it charges.</summary>
        public static float Moving(PlayerState.PlayerAction action, double speed, double chargeWalk)
        {
            return action == PlayerState.PlayerAction.Charge && chargeWalk > 0.0 ? Mathf.Clamp01((float)(speed / chargeWalk)) : 0f;
        }

        /// <summary>The kinds of a seat's bonuses it wears a band of: each once, in the order it has them, at most MostBands.</summary>
        public static List<int> Bands(IEnumerable<int> held)
        {
            List<int> worn = new List<int>();
            foreach (int kind in held)
            {
                if (!worn.Contains(kind) && worn.Count < MostBands)
                {
                    worn.Add(kind);
                }
            }

            return worn;
        }
    }
}
