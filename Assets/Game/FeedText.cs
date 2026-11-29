using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the knockout feed says (KnockoutFeed): a line for a seat going out — who shoved it
    /// into the sea, or that it went in, drowned, was got by the cold aboard or went down with
    /// her —, one for a bonus coming aboard and one for a bonus taken; "You" for the local seat.
    /// The Godot game's KnockoutFeed.feed_line and its bonus lines.
    /// </summary>
    public static class FeedText
    {
        /// <summary>
        /// The line for a seat going out by a cause: into the sea, with the seat whose shove sent
        /// it as credit, or -1 — or down with her, whoever shoved it last; one whose breath ran out
        /// under the water drowned, unless a shove has the credit; one no shove sent, out aboard,
        /// went into no sea: the cold got it. The own seat is said as "You"; -1 for a watcher.
        /// </summary>
        public static string Out(IReadOnlyList<string> names, int outSeat, int credit, int ownSeat, PlayerState.Cause cause, bool aboard)
        {
            bool ownOut = outSeat == ownSeat;
            if (cause == PlayerState.Cause.WithHer)
            {
                return ownOut ? "You went down with her" : names[outSeat] + " went down with her";
            }

            if (cause == PlayerState.Cause.Drowned && credit < 0)
            {
                return ownOut ? "You drowned" : names[outSeat] + " drowned";
            }

            if (credit < 0 && aboard)
            {
                return ownOut ? "The cold got you" : "The cold got " + names[outSeat];
            }

            if (credit < 0)
            {
                return ownOut ? "You went into the sea" : names[outSeat] + " went into the sea";
            }

            if (ownOut)
            {
                return names[credit] + " shoved you into the sea";
            }

            return credit == ownSeat
                ? "You shoved " + names[outSeat] + " into the sea"
                : names[credit] + " shoved " + names[outSeat] + " into the sea";
        }

        /// <summary>A bonus come aboard: its kind's title, and the room its spot lies in, as her layout names it.</summary>
        public static string Came(BonusKind kind, string room)
        {
            return kind.Title + ": " + ResultsText.Titled(room);
        }

        /// <summary>A bonus taken by a seat; "You" for the own seat.</summary>
        public static string Taken(IReadOnlyList<string> names, int seat, int ownSeat, BonusKind kind)
        {
            return seat == ownSeat ? "You took " + kind.Title : names[seat] + " took " + kind.Title;
        }
    }
}
