using System.Collections.Generic;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core
{
    /// <summary>
    /// One match's sinking, as a value the match carries (D7): the bands its iceberg hit
    /// is drawn from, the sea under her, the clock and pacing that map physics seconds to
    /// match seconds and the bake's limits — and the physics decides everything after the hit.
    /// Which end or side goes under first, and when, is never a rule. The authored kind the
    /// MVP shipped — keyframes and events — survives only as a test fixture
    /// (tests/fixtures/sinking/): a scenario with neither a hit's bands nor an explicit hit
    /// plays its keyframes.
    /// </summary>
    public sealed class SinkScenario
    {
        /// <summary>The ship-local point an authored scenario's trim and heel turn about.</summary>
        public Vec3 Pivot;

        /// <summary>Seconds into the match before the ship starts to move; level until then.</summary>
        public double StartsAt;

        /// <summary>
        /// Authored only: in ascending SinkKeyframe.At; once the scenario starts the
        /// pose is linear between them, holding the first before it and the last after it.
        /// </summary>
        public List<SinkKeyframe> Keyframes = new List<SinkKeyframe>();

        /// <summary>Authored only: lurches, collapses, failing railings and the plunge.</summary>
        public List<SinkEvent> Events = new List<SinkEvent>();

        /// <summary>
        /// The bands the match's iceberg hit is drawn from (§5b.1); null for none — the flat
        /// deck and the authored fixtures.
        /// </summary>
        public HitBands? Hit;

        /// <summary>
        /// A hit given rather than drawn — a test's, a tool's HIT= — which bypasses the
        /// must-sink rule (§5b.1); null for a match's own.
        /// </summary>
        public IcebergHit? ExplicitHit;

        /// <summary>
        /// How deep the sea is under her, in metres: deeper than 0 for the physics, whose
        /// seabed stands there (Seabed).
        /// </summary>
        public double SeaDepth;

        /// <summary>
        /// The band the sea's wave height is drawn from, in metres, once a match (MustSink):
        /// what her open wells ship (ShippedWater). Zero for a still sea, which draws nothing.
        /// </summary>
        public Vec2 WaveHeight;

        /// <summary>
        /// The chance a match has any waves at all, drawn before their height (the Rust game's
        /// ADR 0146): 1 draws no chance, as before it.
        /// </summary>
        public double SwellChance = 1.0;

        /// <summary>
        /// How many times quicker than its paced clock the sinking plays: 1, or a fast match's
        /// (MatchConfig.quickened) — the whole curve, its limits too (Q20).
        /// </summary>
        public double Clock = 1.0;

        /// <summary>
        /// How the sinking is paced in match time (Q20): its own, or null for the shared
        /// rules/sink_pacing.json.
        /// </summary>
        public SinkPacing? Pacing;

        /// <summary>The most simulated seconds a bake runs: past it, a hit still afloat is afloat.</summary>
        public double BakeCap;

        /// <summary>
        /// The most physics seconds a match's drawn hit may take to sink her (Q20): the
        /// must-sink rule bakes a drawn hit, or a rung of its fallback, no further, and draws
        /// again one she is still afloat on by then, so the paced clock seldom has to run past
        /// its limits. An explicit hit and her sure hit bake to the cap. 0 for the cap itself.
        /// </summary>
        public double SinksWithin;

        /// <summary>
        /// The fewest physics seconds a drawn hit may take to sink her (the Rust game's ADR
        /// 0146): the must-sink rule draws again one gone sooner, as it does one too slow. 0 for none.
        /// </summary>
        public double SinksAfter;

        /// <summary>
        /// The physics seconds her sinkings typically take, played in the pacing's length; one
        /// quicker or slower plays in less or more of it (SinkPacing.LengthOf). 0 plays every
        /// one in the length.
        /// </summary>
        public double SinksTypically;

        /// <summary>
        /// The must-sink rule's bounds (§5b.1): hits the quick check may throw out, bakes
        /// before the fallback, and the fallback's rungs; the dry deck, in metres, the quick
        /// check needs to spare to throw a hit out; and from SH31 the share of each failure's
        /// head at which it lets water through what can give way — under 1, since its still,
        /// first-order picture of her misses the heads and lists the bake passes through.
        /// </summary>
        public int QuickRedraws;
        public int Bakes;
        public int Rungs;
        public double SpareDeck;
        public double QuickFailing = 1.0;

        /// <summary>
        /// A copy of the scenario, as the Godot game duplicates one: its numbers its own, its
        /// keyframes and events lists of its own of the same ones, its hit's bands, its explicit
        /// hit and its pacing the same ones.
        /// </summary>
        public SinkScenario Copy()
        {
            SinkScenario made = (SinkScenario)MemberwiseClone();
            made.Keyframes = new List<SinkKeyframe>(Keyframes);
            made.Events = new List<SinkEvent>(Events);
            return made;
        }

        /// <summary>
        /// How the sinking is paced (Q20): its own pacing, or the shared one, read from the
        /// Data folder at a path.
        /// </summary>
        public SinkPacing Paced(string dataRoot)
        {
            return Pacing != null ? Pacing : SinkPacing.LoadDefault(dataRoot);
        }

        /// <summary>Whether a match's sea is drawn: a band of waves, not a still sea.</summary>
        public bool HasWaves()
        {
            return WaveHeight != Vec2.Zero;
        }

        /// <summary>
        /// The sea's wave height for a match, drawn from the sinking stream when it has
        /// waves — nothing drawn, and 0, for a still sea; under a swell's chance below 1, that
        /// chance drawn first, and 0 for a calm.
        /// </summary>
        public double DrawWaveHeight(SimRng sinkStream)
        {
            if (!HasWaves())
            {
                return 0.0;
            }

            if (SwellChance < 1.0 && sinkStream.Randf() >= SwellChance)
            {
                return 0.0;
            }

            return sinkStream.RandfRange(WaveHeight.X, WaveHeight.Y);
        }

        /// <summary>Whether the physics plays this scenario, rather than its keyframes.</summary>
        public bool IsPhysical()
        {
            return Hit != null || ExplicitHit != null;
        }

        /// <summary>Every reason this scenario cannot run; empty when it can.</summary>
        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (StartsAt < 0.0)
            {
                found.Add("sinking: starts_at must not be negative");
            }

            if (!IsPhysical() && Keyframes.Count == 0)
            {
                found.Add("sinking: no keyframes and no hit");
            }

            double previous = double.NegativeInfinity;
            foreach (SinkKeyframe keyframe in Keyframes)
            {
                if (keyframe == null)
                {
                    found.Add("sinking: an empty keyframe");
                    continue;
                }

                if (keyframe.At < 0.0 || keyframe.At <= previous)
                {
                    found.Add("sinking: keyframe times must start at 0 or later and rise");
                }

                previous = keyframe.At;
            }

            foreach (SinkEvent sinkEvent in Events)
            {
                if (sinkEvent == null)
                {
                    found.Add("sinking: an empty event");
                    continue;
                }

                found.AddRange(sinkEvent.Problems());
            }

            if (Hit != null)
            {
                found.AddRange(Hit.Problems());
            }

            if (SeaDepth < 0.0)
            {
                found.Add("sinking: the sea's depth must not be negative");
            }
            else if (IsPhysical() && SeaDepth == 0.0)
            {
                found.Add("sinking: the physics needs a sea deeper than 0");
            }

            if (WaveHeight.X < 0.0 || WaveHeight.Y < WaveHeight.X)
            {
                found.Add("sinking: the waves' band must run up from 0 or more");
            }

            if (IsPhysical() && (Clock <= 0.0 || BakeCap <= 0.0))
            {
                found.Add("sinking: the physics needs a clock and a bake's cap");
            }

            if (Pacing != null)
            {
                found.AddRange(Pacing.Problems());
            }

            if (SwellChance < 0.0 || SwellChance > 1.0)
            {
                found.Add("sinking: the chance of a swell must be within 0…1");
            }

            if (SinksAfter < 0.0 || (SinksWithin > 0.0 && SinksAfter >= SinksWithin))
            {
                found.Add("sinking: she must sink after a time under the one she sinks within");
            }

            if (SinksTypically < 0.0)
            {
                found.Add("sinking: her typical sinking must not be negative");
            }

            if (SinksWithin < 0.0)
            {
                found.Add("sinking: the bound she sinks within must not be negative");
            }

            if (QuickRedraws < 0 || Bakes < 0 || Rungs < 0 || SpareDeck < 0.0)
            {
                found.Add("sinking: the must-sink rule's bounds must not be negative");
            }

            if (QuickFailing <= 0.0 || QuickFailing > 1.0)
            {
                found.Add("sinking: the quick check's share of a failure's head must be within 0…1");
            }

            return found;
        }
    }
}
