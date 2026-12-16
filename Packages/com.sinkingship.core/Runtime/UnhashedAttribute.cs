using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// On a public field of a class the match's data is made of: a number its file holds that
    /// no match plays — only the game's drawing reads it — so it is no number of the match's
    /// (MatchConfig.DataHash leaves it out), and changing it refuses no replay. The Rust game's
    /// `unhashed:` fields (its BonusRules' finder_seat_range).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class UnhashedAttribute : Attribute
    {
    }
}
