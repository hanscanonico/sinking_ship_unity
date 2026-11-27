using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// How a sinking came out (§5b.4): labels read off a finished timeline — one sinking can
    /// carry several — and nothing else. A label drives nothing: no rule, no bot and no
    /// scene asks one (D7, D13); the tools print them and the census counts them (R24).
    /// Her leans are read as SinkSchedule reads them (LeansOf), at the states the timeline
    /// kept.
    /// </summary>
    public static class OutcomeClassifier
    {
        /// <summary>
        /// Afloat: the water stopped, or the cap came, with her afloat (survives) — or
        /// AfloatUpsideDown, past her beam ends and held up by the air she trapped, which is
        /// still leaking (§5b.1: she counts as gone only once it has leaked and she is under; a
        /// match draws such a hit again). Gone, she
        /// founders ByTheHead or ByTheStern as the trim she goes with is the larger lean, or
        /// OntoHerSide as the list is; Capsized: she rolled past her beam ends on the way.
        /// Stood further on end than OnEndDeg of trim she has no list to speak of — the lurch
        /// rule's reading (§5b.4) — so a roll then is neither a list nor a capsize, and she goes
        /// by an end. HeavyList: listed HeavyListDeg or more for HeavyListSeconds together
        /// while afloat. Fast: gone within FastSeconds of physics. PortBoatsUseless,
        /// StarboardBoatsUseless: that side's lifeboats past their list limit. LightsOut:
        /// her generator stopped for good — flooded, or tilted past its limits and never back —
        /// before she was gone, leaving her at most her emergency power; FunnelFell: a funnel
        /// came down before she was gone (SH31). Aground: at rest on the bottom with part of
        /// her dry (SH32) — a coast's wreck, which a match plays. BrokeInTwo, BrokeInThree:
        /// her hull parted at its weak spots into so many pieces (SH33); every other label is
        /// read off the piece she was before she broke and, after, her aftmost piece.
        /// </summary>
        public enum Outcome
        {
            Afloat,
            ByTheHead,
            ByTheStern,
            OntoHerSide,
            Capsized,
            HeavyList,
            Fast,
            PortBoatsUseless,
            StarboardBoatsUseless,
            AfloatUpsideDown,
            LightsOut,
            FunnelFell,
            Aground,
            BrokeInTwo,
            BrokeInThree,
        }

        /// <summary>How many labels there are.</summary>
        public const int OutcomeCount = 15;

        /// <summary>The census's own marks (§5b.4's table, est.): a heavy list, and a fast sinking.</summary>
        public const double HeavyListDeg = 15.0;
        public const double HeavyListSeconds = 300.0;
        public const double FastSeconds = 1200.0;
        public const double CapsizedDeg = 90.0;
        public const double OnEndDeg = 45.0;

        /// <summary>Each label's words, by its number.</summary>
        private static readonly string[] Names =
        {
            "survives",
            "founders by the head",
            "founders by the stern",
            "founders onto her side",
            "capsized",
            "heavy list",
            "fast",
            "port boats useless",
            "starboard boats useless",
            "afloat upside down",
            "lights out",
            "funnel fell",
            "aground",
            "broke in two",
            "broke in three",
        };

        /// <summary>Every label a timeline earns, in Outcome's order.</summary>
        public static List<Outcome> Labels(SinkTimeline timeline)
        {
            bool[] found = new bool[OutcomeCount];
            double goneAt = timeline.IsGone() ? timeline.GoneAt : double.PositiveInfinity;
            double[] heels = new double[timeline.Count()];
            for (int frame = 0; frame < timeline.Count(); frame++)
            {
                double[] leans = LeansAt(timeline, frame);
                double heel = SimMath.Abs(leans[0]) < OnEndDeg ? SimMath.Abs(leans[1]) : 0.0;
                heels[frame] = heel;
                if (heel > CapsizedDeg && timeline.Times[frame] <= goneAt)
                {
                    found[(int)Outcome.Capsized] = true;
                }
            }

            if (LongestList(timeline, heels, goneAt) >= HeavyListSeconds)
            {
                found[(int)Outcome.HeavyList] = true;
            }

            if (timeline.IsGone())
            {
                double[] leans = LeansAt(timeline, timeline.FrameAt(timeline.GoneAt));
                if (SimMath.Abs(leans[0]) < OnEndDeg && SimMath.Abs(leans[1]) > SimMath.Abs(leans[0]))
                {
                    found[(int)Outcome.OntoHerSide] = true;
                }
                else
                {
                    found[(int)(leans[0] > 0.0 ? Outcome.ByTheHead : Outcome.ByTheStern)] = true;
                }

                if (timeline.GoneAt <= FastSeconds)
                {
                    found[(int)Outcome.Fast] = true;
                }
            }
            else if (timeline.End == SinkTimeline.TimelineEnd.Aground)
            {
                found[(int)Outcome.Aground] = true;
            }
            else if (timeline.RotationOf(timeline.Count() - 1, timeline.LeafOf(0))[4] < 0.0)
            {
                found[(int)Outcome.AfloatUpsideDown] = true;
            }
            else
            {
                found[(int)Outcome.Afloat] = true;
            }

            bool dark = false;
            foreach (SinkTimeline.Event happened in timeline.Events)
            {
                if (happened.Seconds <= goneAt && happened.Kind == SinkTimeline.EventKind.PowerLost)
                {
                    dark = true;
                }
                else if (happened.Seconds <= goneAt && happened.Kind == SinkTimeline.EventKind.PowerBack)
                {
                    dark = false;
                }

                if (happened.Kind == SinkTimeline.EventKind.BoatsUseless)
                {
                    bool port = happened.Name == "port";
                    found[(int)(port ? Outcome.PortBoatsUseless : Outcome.StarboardBoatsUseless)] = true;
                }
                else if (happened.Kind == SinkTimeline.EventKind.FunnelFalling && happened.Seconds <= goneAt)
                {
                    found[(int)Outcome.FunnelFell] = true;
                }
            }

            if (dark)
            {
                found[(int)Outcome.LightsOut] = true;
            }

            if (timeline.Leaves.Length == 2)
            {
                found[(int)Outcome.BrokeInTwo] = true;
            }
            else if (timeline.Leaves.Length == 3)
            {
                found[(int)Outcome.BrokeInThree] = true;
            }

            List<Outcome> made = new List<Outcome>();
            for (int label = 0; label < OutcomeCount; label++)
            {
                if (found[label])
                {
                    made.Add((Outcome)label);
                }
            }

            return made;
        }

        /// <summary>
        /// The longest she lay listed HeavyListDeg or more without a break before goneAt, in
        /// seconds: her list, heels at each kept state, carried straight between them, so a
        /// list that rises and falls between two states is timed from where it crosses the
        /// mark.
        /// </summary>
        private static double LongestList(SinkTimeline timeline, double[] heels, double goneAt)
        {
            double longest = 0.0;
            double run = 0.0;
            for (int frame = 1; frame < timeline.Count(); frame++)
            {
                double from = timeline.Times[frame - 1];
                if (from >= goneAt)
                {
                    break;
                }

                double span = SimMath.Min(timeline.Times[frame], goneAt) - from;
                double before = heels[frame - 1] - HeavyListDeg;
                double after = heels[frame] - HeavyListDeg;
                if (before >= 0.0 && after >= 0.0)
                {
                    run += span;
                }
                else if (before >= 0.0)
                {
                    run += span * before / (before - after);
                }
                else if (after >= 0.0)
                {
                    run = span * after / (after - before);
                }
                else
                {
                    run = 0.0;
                }

                longest = SimMath.Max(longest, run);
                if (after < 0.0)
                {
                    run = 0.0;
                }
            }

            return longest;
        }

        /// <summary>Labels as words, in their order: "founders by the head · heavy list".</summary>
        public static string Told(List<Outcome> labelsOf)
        {
            List<string> words = new List<string>();
            foreach (Outcome label in labelsOf)
            {
                words.Add(Names[(int)label]);
            }

            return string.Join(" · ", words);
        }

        /// <summary>
        /// Her trim and heel at a kept state, in degrees (LeansOf): her aftmost piece's once
        /// she has broken (SinkTimeline.LeafOf).
        /// </summary>
        public static double[] LeansAt(SinkTimeline timeline, int frame)
        {
            return LeansOf(timeline.RotationOf(frame, timeline.LeafOf(0)));
        }

        /// <summary>
        /// Her trim and heel in degrees — positive bow down and starboard down — in a rotation,
        /// row-major: the one reading of a physics attitude's leans, for a pose and for every
        /// label read off a timeline. In the Godot game this is SinkSchedule.leans_of, given a
        /// Basis whose columns are the rotation's (and which keeps them as 32-bit floats; the
        /// sim reads the rotation's own numbers); it moves there when SinkSchedule is ported.
        /// </summary>
        public static double[] LeansOf(double[] r)
        {
            double trim = SimMath.Atan2(-r[3], r[0]) * 180.0 / SimMath.Pi;
            return new[] { trim, SimMath.Atan2(r[7], r[8]) * 180.0 / SimMath.Pi };
        }
    }
}
