using System.Globalization;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// One thing the sinking shows, as an AudioCue is one thing the match sounds: what, where
    /// in ship space (the sim's axes), which way and how hard. Its planners make it from the
    /// snapshots and the schedule; GashFx plays it; nothing here reaches the sim. The Godot
    /// game's FxCue, every kind of it, of which the iceberg's strike is played so far.
    /// </summary>
    public sealed class FxCue
    {
        /// <summary>
        /// Spray: white water thrown up where the sea meets a deck's edge. Wash: the white water
        /// along the line where the sea crosses a deck, for this step. Splash: someone going
        /// into the sea. Strike: the sheet of white water the iceberg throws up out of a stretch
        /// of its gash as it strikes. Mist: spray mist billowing up off a stretch of the gash and drifting
        /// off. Froth: foam lying on the sea along a stretch of the gash for a while, thinning
        /// out. Spurt: white water spurting up out of the gash after it struck. Jet: the sea
        /// jetting in through a stretch of the gash, in a sheet along it, across the room it
        /// opens; Rise how far, Radius how thick. Boil: the sea boiling up on a room's water over
        /// the gash it comes in by, along it. Bubbles: air
        /// boiling up through the sea for a while, over a flooding deck or a deep gash. Planks: a
        /// deck giving way throwing its planks up to rain on the open decks within Radius round it
        /// (the Godot game's DEBRIS; DeckDebris) — Debris is the splinters a funnel's landing
        /// throws, as a burst. Chunks: a deck's wreckage falling Radius to the floor beneath it, End
        /// its half-extent. Slide: loose gear sliding Toward down the deck at Position, End its
        /// half-extent, where the eye stands on it (DeckDebris). The rest are the Godot game's, not
        /// yet played.
        /// </summary>
        public enum Kind
        {
            Spray,
            Wash,
            Splash,
            Vent,
            Steam,
            Bubbles,
            Dust,
            Splinters,
            Chunks,
            Flotsam,
            Smoke,
            Belch,
            Cloud,
            Sift,
            Debris,
            Slide,
            Rain,
            Strike,
            Mist,
            Froth,
            Spurt,
            Jet,
            Boil,
            Rent,
            Well,
            Planks,
        }

        /// <summary>Flotsam: a plank, a crate, a deck chair or a lifebelt.</summary>
        public enum Piece
        {
            Plank,
            Crate,
            Chair,
            Lifebelt,
        }

        /// <summary>Flotsam: which piece of wreckage it is.</summary>
        public Piece Wreck;

        public readonly Kind What;
        public readonly int Tick;

        /// <summary>Ship-local: where it happens; for a line or a sheet, one end of it.</summary>
        public Vec3 Position;

        /// <summary>Ship-local: a line's or a sheet's other end, or its position again for a burst.</summary>
        public Vec3 End;

        /// <summary>Ship-local and unit: the way it is thrown; Froth: the way it drifts off.</summary>
        public Vec3 Toward = Vec3.Up;

        /// <summary>0…1; Dust, Splinters: as hard as a landing that cost so many ticks of stagger.</summary>
        public double Strength = 1.0;

        /// <summary>Metres it spreads over round its position.</summary>
        public double Radius;

        /// <summary>Strike, Mist, Spurt: how high over the sea its white water may climb, in metres.</summary>
        public double Rise;

        /// <summary>Jet: how far its water falls on its way across, to the room's floor or water, in metres.</summary>
        public double Drop;

        /// <summary>Jet, Boil: what it keeps coming out of, numbered by its planner.</summary>
        public int Source = -1;

        /// <summary>Bubbles: seconds it keeps going at full. Froth: seconds it lies, thinning.</summary>
        public double Seconds;

        /// <summary>Splash: the seat that went in, or -1.</summary>
        public int Seat = -1;

        /// <summary>Whether it happens on the sea: drawn on the world's sea plane under its position.</summary>
        public bool OnSea;

        /// <summary>The piece of her it plays on once she has parted (FxPieces.Of); -1 for its seat's, or else the one its point lies along.</summary>
        public int On = -1;

        /// <summary>Thrown inside her: lit by her own lamps alone, with none of the glow spray out under the sky keeps (GashFx), so in a room gone dark it is dark too.</summary>
        public bool Inside;

        public FxCue(Kind what, int tick, Vec3 at)
        {
            What = what;
            Tick = tick;
            Position = at;
            End = at;
        }

        public string Describe()
        {
            string line = string.Format(CultureInfo.InvariantCulture, "tick {0} {1} at {2}", Tick, What.ToString().ToUpperInvariant(), Point(Position));
            if (End != Position)
            {
                line += " to " + Point(End);
            }

            return line + string.Format(CultureInfo.InvariantCulture, " strength {0:0.00}", Strength);
        }

        private static string Point(Vec3 point)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.00}, {1:0.00}, {2:0.00})", point.X, point.Y, point.Z);
        }
    }
}
