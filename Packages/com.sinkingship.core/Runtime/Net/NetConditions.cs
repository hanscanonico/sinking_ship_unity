using System.Globalization;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// What a loopback pretends the wire does to each packet: how late it comes, how much
    /// that varies either way, and how often it never comes. The offline game's are all
    /// zero; `--net-sim=latency:120,jitter:20,loss:5` (milliseconds, and a percentage) makes
    /// it lie (SH11).
    /// </summary>
    public sealed class NetConditions
    {
        /// <summary>Seconds each packet takes, one way.</summary>
        public double Latency;

        /// <summary>Up to this many seconds more or less, drawn per packet.</summary>
        public double Jitter;

        /// <summary>The chance, 0…1, that a packet is lost.</summary>
        public double Loss;

        public NetConditions(double latencyS = 0.0, double jitterS = 0.0, double lossChance = 0.0)
        {
            Latency = latencyS;
            Jitter = jitterS;
            Loss = lossChance;
        }

        /// <summary>
        /// The conditions a text names, as `latency:MS,jitter:MS,loss:PERCENT` in any order,
        /// any of them left out at zero; null when it is not that. A number is read under the
        /// invariant culture, as Godot's is_valid_float reads one.
        /// </summary>
        public static NetConditions? Parse(string text)
        {
            NetConditions parsed = new NetConditions();
            foreach (string part in text.Split(','))
            {
                if (part.Length == 0)
                {
                    continue;
                }

                string[] pair = part.Split(':');
                if (pair.Length != 2
                    || !double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                    || double.IsNaN(value)
                    || double.IsInfinity(value)
                    || value < 0.0)
                {
                    return null;
                }

                switch (pair[0])
                {
                    case "latency":
                        parsed.Latency = value / 1000.0;
                        break;
                    case "jitter":
                        parsed.Jitter = value / 1000.0;
                        break;
                    case "loss":
                        if (value > 100.0)
                        {
                            return null;
                        }

                        parsed.Loss = value / 100.0;
                        break;
                    default:
                        return null;
                }
            }

            return parsed;
        }
    }
}
