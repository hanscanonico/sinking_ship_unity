using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// One scheduled event of an authored sinking — a test fixture's (D7): when it
    /// happens, how long it is telegraphed, and what it does. Which side a lurch puts down
    /// and which platform gives way are its own numbers, never a rule.
    /// </summary>
    public sealed class SinkEvent
    {
        /// <summary>
        /// Lurch: the heel swings out by HeelDeg and back over Duration, so every body
        /// past the grip angle slides with the deck. Collapse: every platform called
        /// Platform stops being a surface. RailingFail: the layout's railing at Railing
        /// stops holding. Plunge: the plunge begins — it marks the keyframes, it moves
        /// nothing.
        /// </summary>
        public enum EventKind
        {
            Lurch,
            Collapse,
            RailingFail,
            Plunge,
        }

        /// <summary>How many kinds of event there are.</summary>
        public const int KindCount = 4;

        public EventKind Kind;

        /// <summary>Seconds after the scenario's start.</summary>
        public double At;

        /// <summary>Lurch, Collapse: seconds it is telegraphed before it happens. Nothing else is.</summary>
        public double Warning;

        /// <summary>
        /// Lurch: the heel added at the height of the swing, signed — positive puts
        /// starboard down.
        /// </summary>
        public double HeelDeg;

        /// <summary>Lurch: seconds the swing takes, out and back.</summary>
        public double Duration;

        /// <summary>Collapse: the name of the platforms that give way.</summary>
        public string Platform = "";

        /// <summary>RailingFail: the railing that fails, by its index in ShipLayout.railings.</summary>
        public int Railing;

        /// <summary>Every reason this event cannot run; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (At < 0.0 || Warning < 0.0)
            {
                found.Add("sinking: an event's time and warning must not be negative");
            }

            if (Kind == EventKind.Lurch && Duration <= 0.0)
            {
                found.Add("sinking: a lurch must take some time");
            }

            if (Kind == EventKind.Collapse && Platform.Length == 0)
            {
                found.Add("sinking: a collapse must name a platform");
            }

            if (Kind == EventKind.RailingFail && Railing < 0)
            {
                found.Add("sinking: a railing failure must name a railing");
            }

            return found;
        }
    }
}
