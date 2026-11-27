using System.Globalization;

namespace SinkingShip.Core
{
    /// <summary>
    /// Every seeded stream a match uses, derived from (match seed, key) so one stream's
    /// draws never shift another's (D4): "match" for the spawn shuffle, "sink" for the
    /// sinking, "bonus" for the bonus plan, and a bot's seat number for that bot.
    /// </summary>
    public static class SeedStreams
    {
        public static SimRng Derive(long matchSeed, string key)
        {
            string text = matchSeed.ToString(CultureInfo.InvariantCulture) + ":" + key;
            return new SimRng(GodotHash.Of(text));
        }

        public static SimRng Derive(long matchSeed, int seat) =>
            Derive(matchSeed, seat.ToString(CultureInfo.InvariantCulture));
    }
}
