using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the knockout feed says (KnockoutFeed): a line for a seat going out — who shoved it
    /// into the sea, or that it went in, drowned, was got by the cold aboard or went down with
    /// her —, one for a bonus coming aboard or loose, taken, knocked loose or dropped (the Rust
    /// game's ADR 0105); "You" for the local seat. The Godot game's KnockoutFeed.feed_line and
    /// its bonus lines, in the language in use.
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
                return ownOut ? Language.T("You went down with her") : Language.F("%s went down with her", names[outSeat]);
            }

            if (cause == PlayerState.Cause.Drowned && credit < 0)
            {
                return ownOut ? Language.T("You drowned") : Language.F("%s drowned", names[outSeat]);
            }

            if (credit < 0 && aboard)
            {
                return ownOut ? Language.T("The cold got you") : Language.F("The cold got %s", names[outSeat]);
            }

            if (credit < 0)
            {
                return ownOut ? Language.T("You went into the sea") : Language.F("%s went into the sea", names[outSeat]);
            }

            if (ownOut)
            {
                return Language.F("%s shoved you into the sea", names[credit]);
            }

            return credit == ownSeat
                ? Language.F("You shoved %s into the sea", names[outSeat])
                : Language.F("%s shoved %s into the sea", names[credit], names[outSeat]);
        }

        /// <summary>A bonus come aboard: its kind's title, and the room its spot lies in, as her layout names it.</summary>
        public static string Came(BonusKind kind, string room)
        {
            return Language.F("%s: %s", Language.T(kind.Title), Language.Titled(room));
        }

        /// <summary>A bonus taken by a seat; "You" for the own seat.</summary>
        public static string Taken(IReadOnlyList<string> names, int seat, int ownSeat, BonusKind kind)
        {
            string title = Language.T(kind.Title);
            return seat == ownSeat ? Language.F("You took %s", title) : Language.F("%s took %s", names[seat], title);
        }

        /// <summary>A bonus come loose — on her open decks, spilled, afloat —, with no room to name.</summary>
        public static string CameLoose(BonusKind kind)
        {
            return Language.F("%s is up for grabs", Language.T(kind.Title));
        }

        /// <summary>A bonus a seat's shove knocked out of another's hands; "You" for the own seat.</summary>
        public static string KnockedLoose(IReadOnlyList<string> names, int seat, int by, int ownSeat, BonusKind kind)
        {
            string title = Language.T(kind.Title);
            if (seat == ownSeat)
            {
                return Language.F("%s knocked %s loose from you", names[by], title);
            }

            return by == ownSeat
                ? Language.F("You knocked %s loose from %s", title, names[seat])
                : Language.F("%s knocked %s loose from %s", names[by], title, names[seat]);
        }

        /// <summary>A bonus a seat going out dropped; "You" for the own seat.</summary>
        public static string Dropped(IReadOnlyList<string> names, int seat, int ownSeat, BonusKind kind)
        {
            string title = Language.T(kind.Title);
            return seat == ownSeat ? Language.F("You dropped %s", title) : Language.F("%s dropped %s", names[seat], title);
        }

        /// <summary>A slide tackle that knocked a seat over, by its tackler (the Rust game's ADR 0109); "You" for the own seat.</summary>
        public static string Tackled(IReadOnlyList<string> names, int seat, int by, int ownSeat)
        {
            if (seat == ownSeat)
            {
                return Language.F("%s slide-tackled you", names[by]);
            }

            return by == ownSeat
                ? Language.F("You slide-tackled %s", names[seat])
                : Language.F("%s slide-tackled %s", names[by], names[seat]);
        }

        /// <summary>A shove from a braced stance that landed as a kick, a kicker's on the seat it hit; "You" for the own seat.</summary>
        public static string Kicked(IReadOnlyList<string> names, int kicker, int hit, int ownSeat)
        {
            if (hit == ownSeat)
            {
                return Language.F("%s kicked you", names[kicker]);
            }

            return kicker == ownSeat
                ? Language.F("You kicked %s", names[hit])
                : Language.F("%s kicked %s", names[kicker], names[hit]);
        }

        /// <summary>A swimmer's shove that pulled a seat toward the sea (Undertow), by the swimmer; "You" for the own seat.</summary>
        public static string PulledIn(IReadOnlyList<string> names, int seat, int by, int ownSeat)
        {
            if (seat == ownSeat)
            {
                return Language.F("%s dragged you toward the sea", names[by]);
            }

            return by == ownSeat
                ? Language.F("You dragged %s toward the sea", names[seat])
                : Language.F("%s dragged %s toward the sea", names[by], names[seat]);
        }
    }
}
