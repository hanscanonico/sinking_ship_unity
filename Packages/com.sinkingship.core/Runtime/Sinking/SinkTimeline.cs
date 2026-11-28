using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The baked sinking (§5b.4, D7): what SinkBake made of the stepper's run from the hit to
    /// the end — states where the sinking needs them, each its physics second, and per piece
    /// of her hull that never broke (a leaf: the whole ship, while she does not break; from
    /// SH33 the two or three she broke into) where the sea stands up it and its attitude, then
    /// the head of every leaf's every cell's water, the pressure of every cell's pocket and what
    /// lights every cell — a leaf's numbers before it broke away being those of the piece it was
    /// part of then — and how fast water passed each opening getting there; and every event
    /// at its exact second, a lurch and a funnel's fall with their warnings, each the piece's
    /// it happened to; where along her each piece runs, what it broke from and when; and the
    /// worst her bending came to. Kept
    /// compact: a state its neighbours, read between (Blended, Pocket), reproduce within
    /// keep_level of water, keep_turn_deg of attitude and keep_air of a pocket's pressure
    /// (SeaPhysics, est.) is dropped, but never one an event happens at. What stays
    /// is held as integers — microseconds, millimetres, and millionths of a unit
    /// quaternion's components (about a ten-thousandth of a degree) — each a difference from
    /// the one before, in pages behind a header, so a client can play
    /// the first page while the rest is coming (D11); Digest() pins every byte. Match data
    /// like the ship's: baked from (ship, scenario, seed), or received from the host with
    /// its digest, and never in a snapshot (D5). SinkSchedule reads it.
    /// The Godot game compresses each section (Zstandard, the engine's); the sim takes no
    /// package and the runtime has no compressor that writes the same bytes on every
    /// platform, so a section here is its integers behind their length, uncompressed, and
    /// its bytes are not the Godot game's. Blend(), the same blend as a Godot Quaternion,
    /// waits for the slice that reads it (SinkSchedule): Blended() gives its four numbers.
    /// </summary>
    public sealed class SinkTimeline
    {
        /// <summary>
        /// How a bake ends (§5b.1): she is gone — wholly under the sea and still going down, or
        /// wholly under on the bottom; the water has stopped coming in and she floats still,
        /// upright; the cap came first; or she rests on the bottom with part of her still dry
        /// (SH32), the water stopped or the cap come.
        /// </summary>
        public enum TimelineEnd
        {
            Gone,
            Afloat,
            Capped,
            Aground,
        }

        /// <summary>How many ways a bake ends.</summary>
        public const int EndCount = 4;

        /// <summary>
        /// What the physics announces: a cell takes its first water, a cell is full, water
        /// first passes over a low wall or down a stair or hatch, she is gone, her main deck
        /// goes under the sea — the plunge begins, her last minutes —, a lurch is coming, she
        /// lurches (§5b.4's lurch rule), one side's lifeboats are useless (§5b.1), a cell's air
        /// is trapped, and a pocket's air is let out (SinkAir); then what gives way (SH31,
        /// SinkFailures): an opening or a wall's panel starts to leak, or gives way; a funnel
        /// creaks — the warning of its fall — and falls; her generator stops, or runs again; she
        /// is dark, nothing lighting her; a cell's water reaches its lamps; her hull creaks, its
        /// bending past stressed_share of its strength; and her hull first touches the bottom
        /// (Seabed, SH32); then a hinge starts at a weak spot, and her hull parts there (SH33,
        /// HullBreak).
        /// </summary>
        public enum EventKind
        {
            Flooding,
            Full,
            Spilling,
            Gone,
            Plunging,
            Lurching,
            Lurched,
            BoatsUseless,
            Trapped,
            Vented,
            Leaking,
            GaveWay,
            FunnelStraining,
            FunnelFalling,
            PowerLost,
            PowerBack,
            LightsOut,
            Shorted,
            HullStressed,
            Grounded,
            Hinging,
            Parted,
        }

        /// <summary>How many kinds of event there are.</summary>
        public const int KindCount = 22;

        /// <summary>A cell's water this far over its floor, in metres, is its first.</summary>
        public const double FirstWater = 0.01;

        /// <summary>Her main deck's height: ship space's origin stands on it (D6).</summary>
        public const double MainDeck = 0.0;

        /// <summary>
        /// How finely her flooding is recorded (Sunk): the second she first holds each of these
        /// many equal shares of the most water she ever holds.
        /// </summary>
        public const int SunkSteps = 40;

        /// <summary>
        /// The integers it is held as: microseconds, millimetres, millionths of a quaternion's
        /// component, millionths of a degree, hundredths of m³ a second. A page holds PageStates
        /// states. Format changes with the bytes' layout; a section unpacks to no more than MostBytes.
        /// </summary>
        public const double PerSecond = 1e6;
        public const double PerMetre = 1e3;
        public const double PerUnit = 1e6;
        public const double PerDegree = 1e6;
        public const double PerFlow = 1e2;
        public const int PageStates = 256;
        public const int Format = 7;
        public const int MostBytes = 1 << 24;

        /// <summary>
        /// How the four quaternion components and a state's other numbers lie in a page: per
        /// leaf, the sea up it and its quaternion.
        /// </summary>
        public const int Quaternion = 4;
        public const int Pose = 1 + Quaternion;

        /// <summary>One thing the physics did, at its second.</summary>
        public sealed class Event
        {
            public double Seconds;
            public EventKind Kind;

            /// <summary>
            /// The cell, or for Spilling, Leaking and GaveWay the opening, it names; for
            /// BoatsUseless the side, "port" or "starboard"; for a funnel's, the funnel; for
            /// PowerLost and PowerBack, her generator; nothing else names one.
            /// </summary>
            public string Name;

            /// <summary>
            /// Lurching, Lurched: the list the lurch swings her by, in degrees, positive
            /// starboard down; Lurched: the seconds it lasts; FunnelFalling: the seconds the fall
            /// takes; HullStressed, Hinging: the share of her strength, positive hogging; Parted:
            /// the share of what the hinge kept. Hinging: the seconds the hinge takes to run.
            /// </summary>
            public double HeelDeg;
            public double Lasts;

            /// <summary>The second it was warned of: its own for what nothing warns of.</summary>
            public double Warned;

            /// <summary>FunnelStraining, FunnelFalling: the way it falls, in her deck's plane, x then z.</summary>
            public Vec2 Along = Vec2.Zero;

            /// <summary>The piece of her it happened to (Spans): 0 for the whole ship.</summary>
            public int Piece = 0;

            public Event(double at, EventKind eventKind, string eventName, double heel = 0.0, double length = 0.0)
            {
                Seconds = at;
                Kind = eventKind;
                Name = eventName;
                HeelDeg = heel;
                Lasts = length;
                Warned = at;
            }
        }

        /// <summary>How many cells each state has, every leaf's together, leaf by leaf.</summary>
        public int Cells = 0;

        /// <summary>
        /// Every piece of her the bake followed, the whole ship first, each break's two after the
        /// piece it broke (SinkBake.Spans): past the whole ship, where each runs along her, from
        /// then to, in ship-local metres; and for every piece the piece it broke from — -1 for the
        /// whole ship — and the physics second it did. The leaves, the pieces that never broke, in
        /// order, and how many cells each has (PieceStructure.Cut: its cells' order).
        /// </summary>
        public double[] Spans = Array.Empty<double>();
        public int[] Parents = { -1 };
        public double[] Born = { 0.0 };
        public int[] Leaves = { 0 };
        public int[] LeafCells = Array.Empty<int>();

        /// <summary>
        /// Per state kept, from the hit on: its physics second; per leaf the sea's height up it
        /// and its rotation (Attitude), nine numbers; then every cell's head, leaf by leaf, each
        /// leaf's cells in their order; then every cell's pocket's pressure in metres of sea over
        /// nothing, 0 where it holds none (SinkStepper.Pressures). While a timeline's pages are
        /// still coming, only those that came.
        /// </summary>
        public List<double> Times = new List<double>();
        public List<double> Seas = new List<double>();
        public List<double> Rotations = new List<double>();
        public List<double> Heads = new List<double>();
        public List<double> Pockets = new List<double>();

        /// <summary>Per state kept, as heads are, what lights each cell (ShipPower.Power).</summary>
        public List<byte> Lits = new List<byte>();

        /// <summary>
        /// The openings the whole ship's stepper moves water through, by name, in its order; and
        /// per state kept, per one, the m³ a second that passed it either way since the state kept
        /// before (Flow, SinkBake.Passed): presentation reads it (ShipPose.flows), and the match its
        /// currents (Currents), through the poses the schedule hands out.
        /// </summary>
        public List<string> Passages = new List<string>();
        public List<double> Flows = new List<double>();

        /// <summary>In the order they happen.</summary>
        public List<Event> Events = new List<Event>();

        /// <summary>
        /// The worst her bending came to, as a share of her strength — positive hogging,
        /// negative sagging — and where along her (HullGirder).
        /// </summary>
        public double Bending = 0.0;
        public double BendingX = 0.0;
        public TimelineEnd End = TimelineEnd.Capped;

        /// <summary>The physics second she was wholly under, or -1 for never.</summary>
        public double GoneAt = -1.0;

        /// <summary>Where the sea stands up her at rest, with no water in her: her level ship.</summary>
        public double Rest = 0.0;

        /// <summary>The steps the bake took, and the states it had before any was dropped.</summary>
        public int Steps = 0;
        public int States = 0;

        /// <summary>
        /// The physics second she first holds each SunkSteps-th of the most water she holds by
        /// her going — rising, the last the second she holds the most — or empty when she takes
        /// none: what her clock is paced by (SinkPacing), in the header, so a client paces a
        /// timeline whose pages are still coming.
        /// </summary>
        public double[] Sunk = Array.Empty<double>();

        /// <summary>
        /// How the hit it was baked from was chosen, for a client to draw it again (MustSink):
        /// empty until the must-sink rule or a given hit says.
        /// </summary>
        public long[] Origin = Array.Empty<long>();

        /// <summary>Per state kept, per leaf, its rotation as a unit quaternion, w x y z.</summary>
        private readonly List<double> _quaternions = new List<double>();

        /// <summary>
        /// The integers: per state its microsecond, per leaf millimetres of sea and its
        /// quaternion, then every cell's heads, pockets and lights, then every passage's flow.
        /// </summary>
        private readonly List<long> _held = new List<long>();
        private double _length = 0.0;
        private int _total = 0;
        private readonly List<byte[]> _sections = new List<byte[]>();

        /// <summary>A timeline whose pages are coming: each page's digest as its header claims it.</summary>
        private readonly List<byte[]> _claims = new List<byte[]>();

        /// <summary>
        /// The timeline of a stepper baked straight through under the sea, to the end
        /// or the cap's physics seconds (SinkBake).
        /// </summary>
        public static SinkTimeline Bake(SinkStepper stepper, SeaPhysics sea, double cap)
        {
            return new SinkBake(stepper, sea, cap).Timeline();
        }

        /// <summary>
        /// The timeline a bake made, a state dropped where its neighbours reproduce it
        /// within so many metres of level, degrees of turn and metres of a
        /// pocket's pressure — none dropped at 0.
        /// </summary>
        public static SinkTimeline Made(SinkBake bake, double level, double turnDeg, double air)
        {
            SinkTimeline timeline = new SinkTimeline();
            timeline.Cells = bake.Cells();
            timeline.Events = bake.Events();
            timeline.End = bake.End();
            timeline.GoneAt = bake.GoneAt() >= 0.0 ? SecondsOf(Microseconds(bake.GoneAt())) : -1.0;
            timeline.Rest = SimMath.RoundToLong(bake.Rest() * PerMetre) / PerMetre;
            timeline.Steps = bake.Steps();
            timeline.States = bake.Times().Count;
            timeline.Bending = SimMath.RoundToLong(bake.Bending() * PerUnit) / PerUnit;
            timeline.BendingX = SimMath.RoundToLong(bake.BendingX() * PerMetre) / PerMetre;
            double[] sunkAt = SunkOf(bake.Times(), bake.WaterHeld, bake.GoneAt());
            timeline.Sunk = new double[sunkAt.Length];
            for (int step = 0; step < sunkAt.Length; step++)
            {
                timeline.Sunk[step] = SecondsOf(Microseconds(sunkAt[step]));
            }

            List<double> spansOf = bake.Spans();
            timeline.Spans = new double[SimMath.Max(spansOf.Count - 2, 0)];
            for (int at = 2; at < spansOf.Count; at++)
            {
                timeline.Spans[at - 2] = SimMath.RoundToLong(spansOf[at] * PerMetre) / PerMetre;
            }

            timeline.Parents = bake.Parents().ToArray();
            List<double> bornOf = bake.Born();
            timeline.Born = new double[bornOf.Count];
            for (int piece = 0; piece < bornOf.Count; piece++)
            {
                timeline.Born[piece] = SecondsOf(Microseconds(bornOf[piece]));
            }

            timeline.Leaves = bake.Leaves();
            timeline.LeafCells = new int[timeline.Leaves.Length];
            for (int leaf = 0; leaf < timeline.Leaves.Length; leaf++)
            {
                timeline.LeafCells[leaf] = bake.CellsOf(timeline.Leaves[leaf]);
            }

            // Every number as its integers say it, so the timeline baked here and the one a
            // client reads back from its bytes are one (D11).
            foreach (Event happened in timeline.Events)
            {
                happened.Seconds = SecondsOf(Microseconds(happened.Seconds));
                happened.Warned = SecondsOf(Microseconds(happened.Warned));
                happened.Lasts = SecondsOf(Microseconds(happened.Lasts));
                happened.HeelDeg = SimMath.RoundToLong(happened.HeelDeg * PerDegree) / PerDegree;
                happened.Along = new Vec2(
                    SimMath.RoundToLong(happened.Along.X * PerUnit) / PerUnit,
                    SimMath.RoundToLong(happened.Along.Y * PerUnit) / PerUnit);
            }

            timeline.Passages = new List<string>(bake.Passages);
            List<long> held = HeldStates(bake);
            int[] kept = Kept(bake, held, timeline.Events, level, turnDeg, air);
            int width = timeline.Width() - timeline.Passages.Count;
            List<double> times = bake.Times();
            int countOf = timeline.Passages.Count;
            for (int at = 0; at < kept.Length; at++)
            {
                int state = kept[at];
                for (int column = 0; column < width; column++)
                {
                    timeline._held.Add(held[(state * width) + column]);
                }

                // Each passage's flow, on average since the state kept before.
                int from = kept[SimMath.Max(at - 1, 0)];
                double span = times[state] - times[from];
                for (int passage = 0; passage < countOf; passage++)
                {
                    double volume = 0.0;
                    for (int step = from + 1; step < state + 1; step++)
                    {
                        volume += bake.Passed[(step * countOf) + passage];
                    }

                    timeline._held.Add(span > 0.0 ? SimMath.RoundToLong(volume / span * PerFlow) : 0);
                }
            }

            timeline._total = kept.Length;
            timeline._length = SecondsOf(held[((held.Count / width) - 1) * width]);
            timeline.Decode(0);
            return timeline;
        }

        /// <summary>A timeline from its bytes (ToBytes), or null when they are not one whole.</summary>
        public static SinkTimeline? FromBytes(byte[] bytes)
        {
            List<byte[]> sections = Split(bytes);
            if (sections.Count == 0)
            {
                return null;
            }

            SinkTimeline? timeline = Opened(sections[0]);
            if (timeline == null || timeline._claims.Count != sections.Count - 1)
            {
                return null;
            }

            for (int page = 1; page < sections.Count; page++)
            {
                if (!timeline.AddPage(sections[page]))
                {
                    return null;
                }
            }

            return timeline;
        }

        /// <summary>
        /// A timeline from its header alone (Sections()[0]), its pages to come
        /// (AddPage); null when it is not one — among its pieces past the whole ship, each break's
        /// two after the piece it broke, and no piece broken twice.
        /// </summary>
        public static SinkTimeline? Opened(byte[] header)
        {
            Reader reader = new Reader(Unpacked(header));
            SinkTimeline timeline = new SinkTimeline();
            if (reader.Integer() != Format)
            {
                return null;
            }

            timeline.Cells = reader.Count();
            long endOf = reader.Integer();
            long gone = reader.Integer();
            timeline.GoneAt = gone >= 0 ? SecondsOf(gone) : -1.0;
            timeline.Rest = reader.Integer() / PerMetre;
            timeline.Steps = (int)reader.Integer();
            timeline.States = (int)reader.Integer();
            timeline._length = SecondsOf(reader.Integer());
            timeline._total = (int)reader.Integer();
            timeline.Bending = reader.Integer() / PerUnit;
            timeline.BendingX = reader.Integer() / PerMetre;
            int sunkCount = reader.Count();
            timeline.Sunk = new double[sunkCount];
            for (int step = 0; step < sunkCount; step++)
            {
                timeline.Sunk[step] = SecondsOf(reader.Integer());
            }

            int pieces = reader.Count();
            List<double> spans = new List<double>();
            List<int> parents = new List<int> { -1 };
            List<double> born = new List<double> { 0.0 };
            for (int piece = 1; piece < pieces; piece++)
            {
                spans.Add(reader.Integer() / PerMetre);
                spans.Add(reader.Integer() / PerMetre);
                long parent = reader.Integer();
                if (parent < 0 || parent >= piece)
                {
                    return null;
                }

                parents.Add((int)parent);
                born.Add(SecondsOf(reader.Integer()));
            }

            for (int piece = 1; piece < pieces; piece += 2)
            {
                int parent = parents[piece];
                if (piece + 1 >= pieces || parents[piece + 1] != parent)
                {
                    return null;
                }

                int times = 0;
                foreach (int other in parents)
                {
                    times += other == parent ? 1 : 0;
                }

                if (times != 2)
                {
                    return null;
                }
            }

            timeline.Spans = spans.ToArray();
            timeline.Parents = parents.ToArray();
            timeline.Born = born.ToArray();
            timeline.Leaves = timeline.FindLeaves();
            int leafTotal = 0;
            timeline.LeafCells = new int[timeline.Leaves.Length];
            for (int leaf = 0; leaf < timeline.Leaves.Length; leaf++)
            {
                timeline.LeafCells[leaf] = reader.Count();
                leafTotal += timeline.LeafCells[leaf];
            }

            if (leafTotal != timeline.Cells)
            {
                return null;
            }

            int originCount = reader.Count();
            timeline.Origin = new long[originCount];
            for (int value = 0; value < originCount; value++)
            {
                timeline.Origin[value] = reader.Integer();
            }

            int passageCount = reader.Count();
            for (int passage = 0; passage < passageCount; passage++)
            {
                timeline.Passages.Add(reader.Text());
            }

            List<string> names = new List<string>();
            int nameCount = reader.Count();
            for (int name = 0; name < nameCount; name++)
            {
                names.Add(reader.Text());
            }

            long at = 0;
            int eventCount = reader.Count();
            for (int index = 0; index < eventCount; index++)
            {
                at += reader.Integer();
                long kind = reader.Integer();
                long named = reader.Integer();
                if (kind < 0 || kind >= KindCount || named < 0 || named >= names.Count)
                {
                    return null;
                }

                Event happened = new Event(SecondsOf(at), (EventKind)kind, names[(int)named]);
                happened.Warned = SecondsOf(at - reader.Integer());
                happened.HeelDeg = reader.Integer() / PerDegree;
                happened.Lasts = SecondsOf(reader.Integer());
                double alongX = reader.Integer() / PerUnit;
                happened.Along = new Vec2(alongX, reader.Integer() / PerUnit);
                long piece = reader.Integer();
                if (piece < 0 || piece >= pieces)
                {
                    return null;
                }

                happened.Piece = (int)piece;
                timeline.Events.Add(happened);
            }

            int pageCount = reader.Count();
            for (int page = 0; page < pageCount; page++)
            {
                timeline._claims.Add(reader.Bytes(32));
            }

            timeline._sections.Add(header);
            if (!reader.Finished() || endOf < 0 || endOf >= EndCount)
            {
                return null;
            }

            timeline.End = (TimelineEnd)endOf;
            return timeline;
        }

        /// <summary>
        /// The digest of a timeline's sections: SHA-256 of its header, then of each
        /// page's own SHA-256 — so a byte changed anywhere changes it, and a client holding the
        /// header checks each page as it comes against the digest the header claims for it.
        /// </summary>
        public static string DigestOf(List<byte[]> sections)
        {
            if (sections.Count == 0)
            {
                return "";
            }

            List<byte> hashed = new List<byte>(sections[0]);
            for (int page = 1; page < sections.Count; page++)
            {
                hashed.AddRange(Sha256(sections[page]));
            }

            return Hex(Sha256(hashed.ToArray()));
        }

        /// <summary>
        /// The digest a header — a timeline's first section — claims for its timeline:
        /// of the header, then of the digests it claims for its pages; "" when it is no
        /// header. A client holding only the header checks it against the digest it was given.
        /// </summary>
        public static string DigestClaimed(byte[] header)
        {
            SinkTimeline? timeline = Opened(header);
            if (timeline == null)
            {
                return "";
            }

            List<byte> hashed = new List<byte>(header);
            foreach (byte[] claim in timeline._claims)
            {
                hashed.AddRange(claim);
            }

            return Hex(Sha256(hashed.ToArray()));
        }

        /// <summary>
        /// The digest of some bytes as ToBytes lays a timeline out; of the bytes as they
        /// are, where they cannot be cut into its sections.
        /// </summary>
        public static string DigestOfBytes(byte[] bytes)
        {
            List<byte[]> sections = Split(bytes);
            if (sections.Count == 0)
            {
                return Hex(Sha256(bytes));
            }

            return DigestOf(sections);
        }

        /// <summary>
        /// The physics second she first holds a share of her water (Sunk) — rounded to
        /// its SunkSteps-th — or -1 for never.
        /// </summary>
        public double SunkAt(double share)
        {
            int step = SimMath.Clamp(SimMath.RoundToInt(share * SunkSteps) - 1, 0, SunkSteps - 1);
            return step < Sunk.Length ? Sunk[step] : -1.0;
        }

        /// <summary>How many states it keeps, the hit's first — those that came, of one still coming.</summary>
        public int Count()
        {
            return Times.Count;
        }

        /// <summary>How many it keeps in all, when every page has come.</summary>
        public int Total()
        {
            return _total;
        }

        /// <summary>The physics seconds it runs for.</summary>
        public double Length()
        {
            return _length;
        }

        /// <summary>The last kept state at or before some seconds of physics.</summary>
        public int FrameAt(double seconds)
        {
            int low = 0;
            int high = Times.Count - 1;
            if (seconds >= Times[high])
            {
                return high;
            }

            while (high - low > 1)
            {
                int middle = (low + high) >> 1;
                if (Times[middle] <= seconds)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        /// <summary>Whether she was wholly under before it ended.</summary>
        public bool IsGone()
        {
            return End == TimelineEnd.Gone;
        }

        /// <summary>
        /// What lights a cell at a kept state (ShipPower.Power): it
        /// changes only at a state kept for it — the step's end a cell's short falls in, or an
        /// event's — so a state's holds until the next's.
        /// </summary>
        public int Lit(int frame, int cell)
        {
            return Lits[(frame * Cells) + cell];
        }

        /// <summary>
        /// A cell's pocket's pressure some weight of the way from one kept state to the next:
        /// carried between them where both hold one, else as the first has it — a pocket comes
        /// or goes at a state kept: the one way of reading it between states.
        /// </summary>
        public double Pocket(int frame, int next, double weight, int cell)
        {
            return PocketBetween(Pockets[(frame * Cells) + cell], Pockets[(next * Cells) + cell], weight);
        }

        /// <summary>
        /// The m³ a second passing a passage either way from one kept state to the next: the
        /// stretch's average, the one way of reading it.
        /// </summary>
        public double Flow(int frame, int next, int passage)
        {
            int countOf = Passages.Count;
            if (countOf == 0)
            {
                return 0.0;
            }

            return Flows[(SimMath.Max(frame, next) * countOf) + passage];
        }

        /// <summary>
        /// A leaf's rotation some weight of the way from one kept state to the next: the two
        /// quaternions blended and made a unit again — what the compaction holds every dropped
        /// state to, so the one way of reading between states.
        /// </summary>
        public Quat Blend(int frame, int next, double weight, int leaf = 0)
        {
            double[] q = Blended(frame, next, weight, leaf);
            return new Quat(q[1], q[2], q[3], q[0]);
        }

        /// <summary>The same blend, as four 64-bit numbers, w x y z.</summary>
        public double[] Blended(int frame, int next, double weight, int leaf = 0)
        {
            int count = Leaves.Length;
            return Blended(_quaternions, (frame * count) + leaf, _quaternions, (next * count) + leaf, weight);
        }

        /// <summary>The sea up a leaf at a kept state.</summary>
        public double SeaOf(int frame, int leaf = 0)
        {
            return Seas[(frame * Leaves.Length) + leaf];
        }

        /// <summary>A leaf's rotation at a kept state, nine numbers (Attitude).</summary>
        public double[] RotationOf(int frame, int leaf = 0)
        {
            int at = ((frame * Leaves.Length) + leaf) * 9;
            return Rotations.GetRange(at, 9).ToArray();
        }

        /// <summary>
        /// The place in Leaves of the leaf a piece is, or of the first leaf
        /// that broke from it: the leaf whose numbers it had while it stood.
        /// </summary>
        public int LeafOf(int piece)
        {
            int at = piece;
            while (Array.IndexOf(Leaves, at) == -1)
            {
                at = Array.IndexOf(Parents, at);
            }

            return Array.IndexOf(Leaves, at);
        }

        /// <summary>Where a piece runs along her, from then to; the whole ship's past both ends.</summary>
        public Vec2 SpanOf(int piece)
        {
            if (piece == 0)
            {
                return new Vec2(double.NegativeInfinity, double.PositiveInfinity);
            }

            return new Vec2(Spans[(piece - 1) * 2], Spans[((piece - 1) * 2) + 1]);
        }

        /// <summary>
        /// The pieces she is in at a physics second, aft to fore: each piece
        /// standing that has broken from the piece before it by then and not itself broken.
        /// </summary>
        public int[] PiecesAt(double seconds)
        {
            List<int> found = new List<int> { 0 };
            for (int piece = 1; piece < Parents.Length; piece++)
            {
                if (Born[piece] > seconds)
                {
                    continue;
                }

                int parent = found.IndexOf(Parents[piece]);
                if (parent != -1)
                {
                    found.RemoveAt(parent);
                    found.Insert(parent, piece + 1);
                    found.Insert(parent, piece);
                }
            }

            return found.ToArray();
        }

        /// <summary>The pieces that never broke, in order: every one no piece broke from.</summary>
        private int[] FindLeaves()
        {
            List<int> found = new List<int>();
            for (int piece = 0; piece < Parents.Length; piece++)
            {
                if (Array.IndexOf(Parents, piece) == -1)
                {
                    found.Add(piece);
                }
            }

            return found.ToArray();
        }

        /// <summary>The SHA-256 of every byte it is made of (DigestOf).</summary>
        public string Digest()
        {
            return DigestOf(Sections());
        }

        /// <summary>What travels: the header, then the pages in order.</summary>
        public List<byte[]> Sections()
        {
            if (_sections.Count == 0)
            {
                List<byte[]> pages = new List<byte[]>();
                int pageCount = SimMath.CeilToInt((double)_total / PageStates);
                for (int page = 0; page < pageCount; page++)
                {
                    pages.Add(PageBytes(page));
                }

                _sections.Add(HeaderBytes(pages));
                _sections.AddRange(pages);
            }

            return _sections;
        }

        /// <summary>Every section behind its length, as four bytes, the low first.</summary>
        public byte[] ToBytes()
        {
            List<byte> bytes = new List<byte>();
            foreach (byte[] section in Sections())
            {
                AppendU32(bytes, (uint)section.Length);
                bytes.AddRange(section);
            }

            return bytes.ToArray();
        }

        /// <summary>How many bytes ToBytes is.</summary>
        public int Size()
        {
            int bytes = 0;
            foreach (byte[] section in Sections())
            {
                bytes += 4 + section.Length;
            }

            return bytes;
        }

        /// <summary>The digests the header claims for its pages, in order.</summary>
        public List<byte[]> Claims()
        {
            return _claims;
        }

        /// <summary>Whether every page has come.</summary>
        public bool IsWhole()
        {
            return Count() == _total;
        }

        /// <summary>
        /// Takes the next page of a timeline opened from its header: false, and nothing taken,
        /// when it is not the next page or not what the header claims.
        /// </summary>
        public bool AddPage(byte[] bytes)
        {
            int page = _sections.Count - 1;
            if (page >= _claims.Count || !SameBytes(Sha256(bytes), _claims[page]))
            {
                return false;
            }

            Reader reader = new Reader(Unpacked(bytes));
            if (reader.Integer() != page)
            {
                return false;
            }

            int countIn = reader.Count();
            int width = Width();
            long[] values = new long[countIn * width];
            for (int column = 0; column < width; column++)
            {
                long value = 0;
                for (int state = 0; state < countIn; state++)
                {
                    value += reader.Integer();
                    values[(state * width) + column] = value;
                }
            }

            if (!reader.Finished() || Count() + countIn > _total)
            {
                return false;
            }

            int from = Count();
            _held.AddRange(values);
            Decode(from);
            _sections.Add(bytes);
            return true;
        }

        private int Width()
        {
            return 1 + (Leaves.Length * Pose) + (Cells * 3) + Passages.Count;
        }

        /// <summary>Fills the readable numbers from the integers, from a state on.</summary>
        private void Decode(int from)
        {
            int width = Width();
            int firstCell = 1 + (Leaves.Length * Pose);
            double[] q = new double[Quaternion];
            for (int state = from; state < _held.Count / width; state++)
            {
                int at = state * width;
                Times.Add(SecondsOf(_held[at]));
                for (int leaf = 0; leaf < Leaves.Length; leaf++)
                {
                    int pose = at + 1 + (leaf * Pose);
                    Seas.Add(_held[pose] / PerMetre);
                    for (int part = 0; part < Quaternion; part++)
                    {
                        q[part] = _held[pose + 1 + part] / PerUnit;
                    }

                    Unit(q);
                    _quaternions.AddRange(q);
                    Rotations.AddRange(Rotation(q));
                }

                for (int cell = 0; cell < Cells; cell++)
                {
                    Heads.Add(_held[at + firstCell + cell] / PerMetre);
                }

                for (int cell = 0; cell < Cells; cell++)
                {
                    Pockets.Add(_held[at + firstCell + Cells + cell] / PerMetre);
                }

                for (int cell = 0; cell < Cells; cell++)
                {
                    Lits.Add((byte)_held[at + firstCell + (Cells * 2) + cell]);
                }

                for (int passage = 0; passage < Passages.Count; passage++)
                {
                    Flows.Add(_held[at + firstCell + (Cells * 3) + passage] / PerFlow);
                }
            }
        }

        private byte[] HeaderBytes(List<byte[]> pages)
        {
            Writer writer = new Writer();
            writer.Integer(Format);
            writer.Integer(Cells);
            writer.Integer((int)End);
            writer.Integer(GoneAt >= 0.0 ? Microseconds(GoneAt) : -1);
            writer.Integer(SimMath.RoundToLong(Rest * PerMetre));
            writer.Integer(Steps);
            writer.Integer(States);
            writer.Integer(Microseconds(_length));
            writer.Integer(_total);
            writer.Integer(SimMath.RoundToLong(Bending * PerUnit));
            writer.Integer(SimMath.RoundToLong(BendingX * PerMetre));
            writer.Integer(Sunk.Length);
            foreach (double second in Sunk)
            {
                writer.Integer(Microseconds(second));
            }

            writer.Integer(Parents.Length);
            for (int piece = 1; piece < Parents.Length; piece++)
            {
                writer.Integer(SimMath.RoundToLong(Spans[(piece - 1) * 2] * PerMetre));
                writer.Integer(SimMath.RoundToLong(Spans[((piece - 1) * 2) + 1] * PerMetre));
                writer.Integer(Parents[piece]);
                writer.Integer(Microseconds(Born[piece]));
            }

            foreach (int countOf in LeafCells)
            {
                writer.Integer(countOf);
            }

            writer.Integer(Origin.Length);
            foreach (long value in Origin)
            {
                writer.Integer(value);
            }

            writer.Integer(Passages.Count);
            foreach (string named in Passages)
            {
                writer.Text(named);
            }

            List<string> names = new List<string>();
            foreach (Event happened in Events)
            {
                if (!names.Contains(happened.Name))
                {
                    names.Add(happened.Name);
                }
            }

            writer.Integer(names.Count);
            foreach (string named in names)
            {
                writer.Text(named);
            }

            writer.Integer(Events.Count);
            long at = 0;
            foreach (Event happened in Events)
            {
                long seconds = Microseconds(happened.Seconds);
                writer.Integer(seconds - at);
                at = seconds;
                writer.Integer((int)happened.Kind);
                writer.Integer(names.IndexOf(happened.Name));
                writer.Integer(seconds - Microseconds(happened.Warned));
                writer.Integer(SimMath.RoundToLong(happened.HeelDeg * PerDegree));
                writer.Integer(Microseconds(happened.Lasts));
                writer.Integer(SimMath.RoundToLong(happened.Along.X * PerUnit));
                writer.Integer(SimMath.RoundToLong(happened.Along.Y * PerUnit));
                writer.Integer(happened.Piece);
            }

            writer.Integer(pages.Count);
            foreach (byte[] page in pages)
            {
                writer.Raw(Sha256(page));
            }

            return Packed(writer.Bytes);
        }

        private byte[] PageBytes(int page)
        {
            int width = Width();
            int first = page * PageStates;
            int last = SimMath.Min(first + PageStates, _total);
            Writer writer = new Writer();
            writer.Integer(page);
            writer.Integer(last - first);
            for (int column = 0; column < width; column++)
            {
                long before = 0;
                for (int state = first; state < last; state++)
                {
                    long value = _held[(state * width) + column];
                    writer.Integer(value - before);
                    before = value;
                }
            }

            return Packed(writer.Bytes);
        }

        /// <summary>
        /// The second of some times she first holds each SunkSteps-th of the most of
        /// held, her water in m³ at each of them (Sunk), by the second she is gone — her cells
        /// fill on as she goes down, past what sank her — or by the end, when she never goes:
        /// empty for none.
        /// </summary>
        private static double[] SunkOf(List<double> times, List<double> held, double goneAt)
        {
            double most = 0.0;
            for (int state = 0; state < times.Count; state++)
            {
                if (goneAt >= 0.0 && times[state] > goneAt)
                {
                    break;
                }

                most = SimMath.Max(most, held[state]);
            }

            if (most <= 0.0)
            {
                return Array.Empty<double>();
            }

            double[] found = new double[SunkSteps];
            int at = 0;
            for (int step = 0; step < SunkSteps; step++)
            {
                double share = most * ((step + 1.0) / SunkSteps);
                while (held[at] < share)
                {
                    at += 1;
                }

                found[step] = times[at];
            }

            return found;
        }

        /// <summary>
        /// Every state of a bake as the integers it is kept as, each leaf's quaternion
        /// turned the same way round as its one before it.
        /// </summary>
        private static List<long> HeldStates(SinkBake bake)
        {
            List<long> held = new List<long>();
            List<double> times = bake.Times();
            List<double> seas = bake.Seas();
            List<double> rotations = bake.Rotations();
            List<double> allHeads = bake.Heads();
            List<double> allPockets = bake.Pockets();
            List<byte> allLits = bake.Lits();
            int cellsIn = bake.Cells();
            int count = bake.Leaves().Length;
            double[][] befores = new double[count][];
            for (int leaf = 0; leaf < count; leaf++)
            {
                befores[leaf] = new[] { 1.0, 0.0, 0.0, 0.0 };
            }

            double[] r = new double[9];
            for (int state = 0; state < times.Count; state++)
            {
                held.Add(Microseconds(times[state]));
                for (int leaf = 0; leaf < count; leaf++)
                {
                    int at = (state * count) + leaf;
                    held.Add(SimMath.RoundToLong(seas[at] * PerMetre));
                    rotations.CopyTo(at * 9, r, 0, 9);
                    double[] q = QuaternionOf(r);
                    double[] before = befores[leaf];
                    if ((q[0] * before[0]) + (q[1] * before[1]) + (q[2] * before[2]) + (q[3] * before[3]) < 0.0)
                    {
                        for (int part = 0; part < Quaternion; part++)
                        {
                            q[part] = -q[part];
                        }
                    }

                    befores[leaf] = q;
                    for (int part = 0; part < Quaternion; part++)
                    {
                        held.Add(SimMath.RoundToLong(q[part] * PerUnit));
                    }
                }

                for (int cell = 0; cell < cellsIn; cell++)
                {
                    held.Add(SimMath.RoundToLong(allHeads[(state * cellsIn) + cell] * PerMetre));
                }

                for (int cell = 0; cell < cellsIn; cell++)
                {
                    held.Add(SimMath.RoundToLong(allPockets[(state * cellsIn) + cell] * PerMetre));
                }

                for (int cell = 0; cell < cellsIn; cell++)
                {
                    held.Add(allLits[(state * cellsIn) + cell]);
                }
            }

            return held;
        }

        /// <summary>
        /// The states of a bake to keep, in order: the first, the last, every one an event
        /// happens at or what lights a cell changes at — a short falls inside its step (#112), so
        /// the state ending it is kept for it — and in between as few as reproduce the rest —
        /// each dropped state's sea, and each cell's water both up her and against the sea,
        /// within some metres of level,
        /// its rotation within some degrees, and each cell's pocket — held or not as
        /// it is — within some metres of air, of its kept neighbours' held values read
        /// between them. Each stretch
        /// runs as far as it holds: doubled while it does, then halved back to the last that did.
        /// </summary>
        private static int[] Kept(
            SinkBake bake, List<long> held, List<Event> keptEvents, double level, double turnDeg, double air)
        {
            int countOf = bake.Times().Count;
            byte[] pinned = new byte[countOf];
            pinned[0] = 1;
            pinned[countOf - 1] = 1;
            HashSet<long> atEvent = new HashSet<long>();
            foreach (Event happened in keptEvents)
            {
                atEvent.Add(Microseconds(happened.Seconds));
            }

            int cells = bake.Cells();
            int width = 1 + (bake.Leaves().Length * Pose) + (cells * 3);
            int litFrom = width - cells;
            for (int state = 0; state < countOf; state++)
            {
                if (atEvent.Contains(held[state * width]))
                {
                    pinned[state] = 1;
                }
                else if (state > 0)
                {
                    for (int cell = 0; cell < cells; cell++)
                    {
                        if (held[(state * width) + litFrom + cell] != held[(state * width) - cells + cell])
                        {
                            pinned[state] = 1;
                            break;
                        }
                    }
                }
            }

            Fit fit = new Fit(bake, held, level, turnDeg, air);
            List<int> kept = new List<int> { 0 };
            int from = 0;
            while (from < countOf - 1)
            {
                int limit = from + 1;
                while (pinned[limit] == 0)
                {
                    limit += 1;
                }

                int good = from + 1;
                int probe = from + 2;
                while (probe <= limit && fit.Holds(from, probe))
                {
                    good = probe;
                    probe = from + ((probe - from) * 2);
                }

                int bad = SimMath.Min(probe, limit + 1);
                while (bad - good > 1)
                {
                    int middle = (good + bad) >> 1;
                    if (fit.Holds(from, middle))
                    {
                        good = middle;
                    }
                    else
                    {
                        bad = middle;
                    }
                }

                kept.Add(good);
                from = good;
            }

            return kept.ToArray();
        }

        /// <summary>Whether the states between two kept ones are reproduced, read between them.</summary>
        private sealed class Fit
        {
            private readonly List<double> _times = new List<double>();
            private readonly List<double> _trueSeas;
            private readonly List<double> _trueHeads;
            private readonly List<double> _truePockets;
            private readonly List<double> _trueTurns = new List<double>();
            private readonly List<double> _seas = new List<double>();
            private readonly List<double> _heads = new List<double>();
            private readonly List<double> _pockets = new List<double>();
            private readonly List<double> _turns = new List<double>();
            private readonly List<int> _leafCells = new List<int>();
            private readonly int _cells;
            private readonly int _leaves;
            private readonly double _level;
            private readonly double _air;

            /// <summary>
            /// The cosine of half the turn allowed: two unit quaternions closer than it in their
            /// dot product are within the turn.
            /// </summary>
            private readonly double _close;

            public Fit(SinkBake bake, List<long> held, double level, double turnDeg, double air)
            {
                _cells = bake.Cells();
                _leaves = bake.Leaves().Length;
                _trueSeas = bake.Seas();
                _trueHeads = bake.Heads();
                _truePockets = bake.Pockets();
                _level = level;
                _air = air;
                foreach (int leaf in bake.Leaves())
                {
                    _leafCells.Add(bake.CellsOf(leaf));
                }

                double half = Attitude.SineOfDegrees(turnDeg * 0.25);
                _close = 1.0 - (2.0 * half * half);
                List<double> rotations = bake.Rotations();
                int firstCell = 1 + (_leaves * Pose);
                int width = firstCell + (_cells * 3);
                double[] q = new double[Quaternion];
                double[] r = new double[9];
                int states = bake.Times().Count;
                for (int state = 0; state < states; state++)
                {
                    int at = state * width;
                    _times.Add(SecondsOf(held[at]));
                    for (int leaf = 0; leaf < _leaves; leaf++)
                    {
                        int pose = at + 1 + (leaf * Pose);
                        _seas.Add(held[pose] / PerMetre);
                        for (int part = 0; part < Quaternion; part++)
                        {
                            q[part] = held[pose + 1 + part] / PerUnit;
                        }

                        _turns.AddRange(Unit(q));
                        int trueAt = ((state * _leaves) + leaf) * 9;
                        rotations.CopyTo(trueAt, r, 0, 9);
                        _trueTurns.AddRange(QuaternionOf(r));
                    }

                    for (int cell = 0; cell < _cells; cell++)
                    {
                        _heads.Add(held[at + firstCell + cell] / PerMetre);
                    }

                    for (int cell = 0; cell < _cells; cell++)
                    {
                        _pockets.Add(held[at + firstCell + _cells + cell] / PerMetre);
                    }
                }
            }

            public bool Holds(int from, int to)
            {
                double span = _times[to] - _times[from];
                double[] seaOffs = new double[_leaves];
                for (int state = from + 1; state < to; state++)
                {
                    double weight = span > 0.0 ? (_times[state] - _times[from]) / span : 1.0;
                    for (int leaf = 0; leaf < _leaves; leaf++)
                    {
                        int a = (from * _leaves) + leaf;
                        int b = (to * _leaves) + leaf;
                        int here = (state * _leaves) + leaf;
                        double sea = _seas[a] + ((_seas[b] - _seas[a]) * weight);
                        if (SimMath.Abs(sea - _trueSeas[here]) > _level)
                        {
                            return false;
                        }

                        double[] q = Blended(_turns, a, _turns, b, weight);
                        double dot = 0.0;
                        for (int part = 0; part < Quaternion; part++)
                        {
                            dot += q[part] * _trueTurns[(here * Quaternion) + part];
                        }

                        if (SimMath.Abs(dot) < _close)
                        {
                            return false;
                        }

                        seaOffs[leaf] = sea - _trueSeas[here];
                    }

                    int leafOf = 0;
                    int leafEnds = _leafCells[0];
                    for (int cell = 0; cell < _cells; cell++)
                    {
                        while (cell >= leafEnds)
                        {
                            leafOf += 1;
                            leafEnds += _leafCells[leafOf];
                        }

                        double seaOff = seaOffs[leafOf];
                        double a = _heads[(from * _cells) + cell];
                        double off = a + ((_heads[(to * _cells) + cell] - a) * weight);
                        off -= _trueHeads[(state * _cells) + cell];

                        // Up her, and in the world: her height in the sea moves the water with her.
                        if (SimMath.Abs(off) > _level || SimMath.Abs(off - seaOff) > _level)
                        {
                            return false;
                        }

                        double pocket = PocketBetween(
                            _pockets[(from * _cells) + cell], _pockets[(to * _cells) + cell], weight);
                        double truth = _truePockets[(state * _cells) + cell];
                        if ((pocket > 0.0) != (truth > 0.0) || SimMath.Abs(pocket - truth) > _air)
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        /// <summary>A pocket's pressure some weight of the way from one to another, as Pocket() reads it.</summary>
        private static double PocketBetween(double from, double to, double weight)
        {
            if (from > 0.0 && to > 0.0)
            {
                return from + ((to - from) * weight);
            }

            return from;
        }

        /// <summary>
        /// A quaternion of a first list blended some weight of the way to a quaternion of a
        /// second, made a unit: w x y z.
        /// </summary>
        private static double[] Blended(List<double> first, int frame, List<double> second, int next, double weight)
        {
            double[] q = new double[Quaternion];
            for (int part = 0; part < Quaternion; part++)
            {
                double a = first[(frame * Quaternion) + part];
                q[part] = a + ((second[(next * Quaternion) + part] - a) * weight);
            }

            return Unit(q);
        }

        private static double[] Unit(double[] q)
        {
            double length = SimMath.Sqrt((q[0] * q[0]) + (q[1] * q[1]) + (q[2] * q[2]) + (q[3] * q[3]));
            for (int part = 0; part < Quaternion; part++)
            {
                q[part] /= length;
            }

            return q;
        }

        /// <summary>
        /// The unit quaternion, w x y z, of a rotation — an Attitude, nine numbers row by row —
        /// from its largest diagonal, with square roots alone (D4).
        /// </summary>
        public static double[] QuaternionOf(double[] r)
        {
            double trace = r[0] + r[4] + r[8];
            double s;
            if (trace > 0.0)
            {
                s = SimMath.Sqrt(trace + 1.0) * 2.0;
                return Unit(new[] { s / 4.0, (r[7] - r[5]) / s, (r[2] - r[6]) / s, (r[3] - r[1]) / s });
            }

            if (r[0] > r[4] && r[0] > r[8])
            {
                s = SimMath.Sqrt(1.0 + r[0] - r[4] - r[8]) * 2.0;
                return Unit(new[] { (r[7] - r[5]) / s, s / 4.0, (r[1] + r[3]) / s, (r[2] + r[6]) / s });
            }

            if (r[4] > r[8])
            {
                s = SimMath.Sqrt(1.0 + r[4] - r[0] - r[8]) * 2.0;
                return Unit(new[] { (r[2] - r[6]) / s, (r[1] + r[3]) / s, s / 4.0, (r[5] + r[7]) / s });
            }

            s = SimMath.Sqrt(1.0 + r[8] - r[0] - r[4]) * 2.0;
            return Unit(new[] { (r[3] - r[1]) / s, (r[2] + r[6]) / s, (r[5] + r[7]) / s, s / 4.0 });
        }

        /// <summary>The rotation, nine numbers row by row, of a unit quaternion, w x y z.</summary>
        private static double[] Rotation(double[] q)
        {
            double w = q[0];
            double x = q[1];
            double y = q[2];
            double z = q[3];
            return new[]
            {
                1.0 - (2.0 * ((y * y) + (z * z))),
                2.0 * ((x * y) - (w * z)),
                2.0 * ((x * z) + (w * y)),
                2.0 * ((x * y) + (w * z)),
                1.0 - (2.0 * ((x * x) + (z * z))),
                2.0 * ((y * z) - (w * x)),
                2.0 * ((x * z) - (w * y)),
                2.0 * ((y * z) + (w * x)),
                1.0 - (2.0 * ((x * x) + (y * y))),
            };
        }

        private static long Microseconds(double seconds)
        {
            return SimMath.RoundToLong(seconds * PerSecond);
        }

        private static double SecondsOf(long microseconds)
        {
            return microseconds / PerSecond;
        }

        private static byte[] Sha256(byte[] bytes)
        {
            using (SHA256 hashing = SHA256.Create())
            {
                return hashing.ComputeHash(bytes);
            }
        }

        /// <summary>Bytes as lower-case hexadecimal, two digits each: Godot's hex_encode.</summary>
        private static string Hex(byte[] bytes)
        {
            const string digits = "0123456789abcdef";
            StringBuilder text = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes)
            {
                text.Append(digits[value >> 4]);
                text.Append(digits[value & 0x0F]);
            }

            return text.ToString();
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int index = 0; index < a.Length; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static void AppendU32(List<byte> bytes, uint value)
        {
            bytes.Add((byte)(value & 0xFF));
            bytes.Add((byte)((value >> 8) & 0xFF));
            bytes.Add((byte)((value >> 16) & 0xFF));
            bytes.Add((byte)((value >> 24) & 0xFF));
        }

        private static long DecodeU32(byte[] bytes, int at)
        {
            return bytes[at] | ((long)bytes[at + 1] << 8) | ((long)bytes[at + 2] << 16) | ((long)bytes[at + 3] << 24);
        }

        /// <summary>
        /// Bytes behind their own length, four bytes, the low first. Not compressed: see the
        /// class's note.
        /// </summary>
        private static byte[] Packed(List<byte> bytes)
        {
            List<byte> made = new List<byte>(bytes.Count + 4);
            AppendU32(made, (uint)bytes.Count);
            made.AddRange(bytes);
            return made.ToArray();
        }

        /// <summary>What a packed section holds; empty when it holds nothing it could.</summary>
        private static byte[] Unpacked(byte[] packed)
        {
            if (packed.Length < 4)
            {
                return Array.Empty<byte>();
            }

            long sizeOf = DecodeU32(packed, 0);
            if (sizeOf > MostBytes)
            {
                return Array.Empty<byte>();
            }

            if (packed.Length - 4 != sizeOf)
            {
                return Array.Empty<byte>();
            }

            byte[] bytes = new byte[sizeOf];
            Array.Copy(packed, 4, bytes, 0, (int)sizeOf);
            return bytes;
        }

        /// <summary>Bytes cut into the sections ToBytes laid out; empty when they do not cut.</summary>
        private static List<byte[]> Split(byte[] bytes)
        {
            List<byte[]> sections = new List<byte[]>();
            int at = 0;
            while (at < bytes.Length)
            {
                if (at + 4 > bytes.Length)
                {
                    return new List<byte[]>();
                }

                long sizeOf = DecodeU32(bytes, at);
                if (at + 4 + sizeOf > bytes.Length)
                {
                    return new List<byte[]>();
                }

                byte[] section = new byte[sizeOf];
                Array.Copy(bytes, at + 4, section, 0, (int)sizeOf);
                sections.Add(section);
                at += 4 + (int)sizeOf;
            }

            return sections;
        }

        /// <summary>Integers as zigzag varints, any 64-bit one, the small ones in a byte.</summary>
        private sealed class Writer
        {
            public readonly List<byte> Bytes = new List<byte>();

            public void Integer(long value)
            {
                long zigzag = (value << 1) ^ (value >> 63);
                while (true)
                {
                    long low = zigzag & 0x7F;
                    zigzag = (zigzag >> 7) & 0x01FFFFFFFFFFFFFF;
                    if (zigzag == 0)
                    {
                        Bytes.Add((byte)low);
                        return;
                    }

                    Bytes.Add((byte)(low | 0x80));
                }
            }

            public void Raw(byte[] more)
            {
                Bytes.AddRange(more);
            }

            public void Text(string value)
            {
                byte[] utf8 = Encoding.UTF8.GetBytes(value);
                Integer(utf8.Length);
                Bytes.AddRange(utf8);
            }
        }

        /// <summary>Reads what Writer wrote, noting rather than failing when it runs short.</summary>
        private sealed class Reader
        {
            public bool Ok = true;
            private readonly byte[] _bytes;
            private int _at = 0;

            public Reader(byte[] read)
            {
                _bytes = read;
                Ok = read.Length != 0;
            }

            public long Integer()
            {
                long zigzag = 0;
                int shift = 0;
                while (shift < 64)
                {
                    if (_at >= _bytes.Length)
                    {
                        Ok = false;
                        return 0;
                    }

                    long next = _bytes[_at];
                    _at += 1;
                    zigzag |= (next & 0x7F) << shift;
                    if ((next & 0x80) == 0)
                    {
                        break;
                    }

                    shift += 7;
                }

                return ((zigzag >> 1) & 0x7FFFFFFFFFFFFFFF) ^ -(zigzag & 1);
            }

            /// <summary>A length: one past MostBytes, or negative, breaks it.</summary>
            public int Count()
            {
                long value = Integer();
                if (value < 0 || value > MostBytes)
                {
                    Ok = false;
                    return 0;
                }

                return (int)value;
            }

            public byte[] Bytes(int lengthOf)
            {
                if (_at + lengthOf > _bytes.Length)
                {
                    Ok = false;
                    return Array.Empty<byte>();
                }

                _at += lengthOf;
                byte[] found = new byte[lengthOf];
                Array.Copy(_bytes, _at - lengthOf, found, 0, lengthOf);
                return found;
            }

            public string Text()
            {
                return Encoding.UTF8.GetString(Bytes(Count()));
            }

            public bool Finished()
            {
                return Ok && _at == _bytes.Length;
            }
        }
    }
}
