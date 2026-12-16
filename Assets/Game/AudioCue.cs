using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// One sound the match asks for on a tick (the Godot game's AudioCue): what, whose,
    /// where in ship space, and how loud. CuePlanner makes them from snapshots, events and
    /// her pose; MatchAudio plays them. A cue is presentation only (D12): nothing reads it back.
    /// </summary>
    public sealed class AudioCue
    {
        public enum CueKind
        {
            Footstep,
            Grunt,
            Whoosh,
            Impact,
            Vault,
            Fall,
            Landing,
            Splash,
            WinSting,
            LossSting,
            Creak,
            Groan,
            Flood,

            /// <summary>A lurch's telegraph: the horn, a second ahead of the swing.</summary>
            Horn,

            /// <summary>A deck giving way: as its collapse is telegraphed, and as it goes.</summary>
            Collapse,

            /// <summary>A swimmer's stroke through the water, where a walker's footfall would be.</summary>
            Stroke,

            /// <summary>A crate dragged along the deck as it slides, every so far it goes.</summary>
            Scrape,

            /// <summary>A crate coming down, or stopped short, or running into a brawler.</summary>
            Thud,

            /// <summary>A railing span breaking.</summary>
            Crack,

            /// <summary>The iceberg striking the hull: a boom through her plates, from the gash.</summary>
            Holed,

            /// <summary>Water starting to pour through an opening into a lower side.</summary>
            Pour,

            /// <summary>A prop taken in the hands, let go of, or knocked out of them.</summary>
            Grab,

            /// <summary>A bonus taken.</summary>
            BonusTaken,

            /// <summary>A Double life spent: a swimmer's cold meter filling again as it ran out.</summary>
            DoubleLifeSpent,

            /// <summary>A bonus aboard humming, kept up for as long as it lies there (CuePlanner.Hums).</summary>
            Hum,

            /// <summary>The finder's ping toward the bonus aboard nearest the listener (BonusSeeker).</summary>
            Seek,
        }

        /// <summary>What a footfall or a landing comes down on.</summary>
        public enum Ground
        {
            Wood,
            Metal,
            Wet,
        }

        public AudioCue(CueKind kind, int tick, int seat = -1)
        {
            Kind = kind;
            Tick = tick;
            Seat = seat;
        }

        public CueKind Kind { get; }

        public int Tick { get; }

        /// <summary>The seat it comes from, or -1 for the ship and the match.</summary>
        public int Seat { get; }

        /// <summary>Where a positional cue sounds from, in the space of the piece of her it is on (Piece).</summary>
        public Vec3 Position;

        /// <summary>The piece of her the position is in the space of; 0 for her whole or her first.</summary>
        public int Piece;

        /// <summary>What keeps a lasting cue's voice from one frame to the next: a bonus's hum by its spot, or past her spots by its id.</summary>
        public int Key;

        /// <summary>False for the listener's own body and for the match's stings: those sound in the head.</summary>
        public bool Positional;

        /// <summary>Linear, 0…1, on top of the kind's own level.</summary>
        public double Gain = 1.0;

        public Ground On = Ground.Wood;

        /// <summary>A fully charged shove's whoosh and impact: lower and louder than a tap's.</summary>
        public bool Heavy;

        /// <summary>One line for a log: tick, kind, seat, where it sounds and how loud.</summary>
        public override string ToString()
        {
            string line = "tick " + Tick + " " + Kind;
            if (Seat >= 0)
            {
                line += " seat " + Seat;
            }

            if (Kind == CueKind.Footstep || Kind == CueKind.Landing)
            {
                line += " on " + On;
            }

            if (Heavy)
            {
                line += " heavy";
            }

            line += Positional ? " positional" : " in the head";
            return line + " gain " + Gain.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
