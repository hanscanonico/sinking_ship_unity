using System.Collections.Generic;
using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// How the match travels between a host and its clients (D11), authored in seconds and
    /// converted to ticks by Ticks; the numbers live in Data/net/net.json. A client over an
    /// instant wire (Transport.Instant) — the offline game's — needs no lead and no
    /// interpolation delay, and takes none.
    /// </summary>
    public sealed class NetRules
    {
        public const string RulesPath = "net/net.json";

        /// <summary>Ticks between two snapshots the host sends each client.</summary>
        public int SnapshotInterval;

        /// <summary>
        /// How far behind the newest snapshot a client draws the seats it does not play:
        /// enough to hold a late or a lost snapshot.
        /// </summary>
        public double InterpDelay;

        /// <summary>
        /// How many ticks of frames each input packet carries, the newest last — and how many
        /// snapshots back the events in each snapshot reach — so a lost packet costs nothing.
        /// </summary>
        public int InputRedundancy;

        /// <summary>
        /// How early a client's frame should reach the host before its tick is stepped, and
        /// how much earlier than that it may come before the client stops running so far
        /// ahead: the client keeps its lead inside that band.
        /// </summary>
        public double LeadBuffer;
        public double LeadSlack;

        /// <summary>
        /// The farthest a client predicts past the newest snapshot it holds; beyond it, its
        /// own seat waits for the host.
        /// </summary>
        public double PredictionCap;

        /// <summary>
        /// The longest a client goes on trusting its prediction without resetting it to a
        /// snapshot: a bound on whatever drift no check catches.
        /// </summary>
        public double TrustLimit;

        /// <summary>
        /// How long the scene takes to draw away a correction to the local seat's predicted
        /// position (D12): presentation only, never the sim's.
        /// </summary>
        public double CorrectionTime;

        /// <summary>The net rules of the Data folder at a path.</summary>
        public static NetRules LoadDefault(string dataRoot)
        {
            string file = Path.Combine(dataRoot, RulesPath);
            return NetLoaders.ReadNetRules(Json.Parse(File.ReadAllText(file)), RulesPath);
        }

        /// <summary>A copy of the rules, for a test to change without changing the loaded ones.</summary>
        public NetRules Copy()
        {
            return (NetRules)MemberwiseClone();
        }

        /// <summary>
        /// Every field by its Godot name with its value, in declaration order: what the match's
        /// hash describes (WireCodec.MatchHash), where Godot walks the property list.
        /// </summary>
        public List<KeyValuePair<string, object>> Fields()
        {
            return new List<KeyValuePair<string, object>>
            {
                new KeyValuePair<string, object>("snapshot_interval", SnapshotInterval),
                new KeyValuePair<string, object>("interp_delay", InterpDelay),
                new KeyValuePair<string, object>("input_redundancy", InputRedundancy),
                new KeyValuePair<string, object>("lead_buffer", LeadBuffer),
                new KeyValuePair<string, object>("lead_slack", LeadSlack),
                new KeyValuePair<string, object>("prediction_cap", PredictionCap),
                new KeyValuePair<string, object>("trust_limit", TrustLimit),
                new KeyValuePair<string, object>("correction_time", CorrectionTime),
            };
        }

        public int InterpTicks()
        {
            return Ticks.FromSeconds(InterpDelay);
        }

        public int LeadTicks()
        {
            return Ticks.FromSeconds(LeadBuffer);
        }

        public int SlackTicks()
        {
            return Ticks.FromSeconds(LeadSlack);
        }

        public int PredictionCapTicks()
        {
            return Ticks.FromSeconds(PredictionCap);
        }

        public int TrustTicks()
        {
            return Ticks.FromSeconds(TrustLimit);
        }

        public List<string> Problems()
        {
            List<string> found = new List<string>();
            if (SnapshotInterval < 1)
            {
                found.Add("net: snapshot_interval must be at least 1");
            }

            if (InputRedundancy < 1)
            {
                found.Add("net: input_redundancy must be at least 1");
            }

            KeyValuePair<string, double>[] lengths =
            {
                new KeyValuePair<string, double>("interp_delay", InterpDelay),
                new KeyValuePair<string, double>("lead_buffer", LeadBuffer),
                new KeyValuePair<string, double>("lead_slack", LeadSlack),
                new KeyValuePair<string, double>("correction_time", CorrectionTime),
                new KeyValuePair<string, double>("trust_limit", TrustLimit),
            };
            foreach (KeyValuePair<string, double> field in lengths)
            {
                if (field.Value < 0.0)
                {
                    found.Add("net: " + field.Key + " must not be negative");
                }
            }

            // A seat drawn from older snapshots than the host sends would wait on every one.
            if (InterpTicks() < SnapshotInterval)
            {
                found.Add("net: interp_delay must cover snapshot_interval");
            }

            if (SlackTicks() < 1)
            {
                found.Add("net: lead_slack must be at least a tick");
            }

            if (PredictionCapTicks() <= LeadTicks() + SlackTicks())
            {
                found.Add("net: prediction_cap must be beyond lead_buffer and lead_slack");
            }

            // Shorter, every snapshot would reset the prediction: trust turned off unsaid.
            if (TrustTicks() < SnapshotInterval)
            {
                found.Add("net: trust_limit must cover snapshot_interval");
            }

            return found;
        }
    }
}
