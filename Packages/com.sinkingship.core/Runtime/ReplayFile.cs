using System.Collections.Generic;
using System.Text;

namespace SinkingShip.Core
{
    /// <summary>
    /// A finished match kept to be watched again (R1, #209): the choices it was built
    /// from (MatchChoices), every frame it was stepped with (InputLog), when it was
    /// recorded, and a summary for a list. A replay is the sim run again from the log
    /// (D4), so the file carries nothing of what happened — the same seed and frames make
    /// it again. Playable() refuses a file whose data changed, or whose match started
    /// mid-way (a jump, which the choices cannot rebuild): never replayed wrong.
    ///
    /// The bytes: Magic and Format, the recorded-at time, the summary, every choice by
    /// name (MatchChoices.Fields), then the log's own bytes (InputLog.ToBytes). The Godot
    /// game reads the default match's data where it is given no rules; the sim has no Data
    /// folder of its own, so the match rules are always given.
    /// </summary>
    public sealed class ReplayFile
    {
        public const string Magic = "SSRP";
        public const int Format = 1;

        /// <summary>
        /// The choices a file of this format may name that there are no longer any of, read and
        /// let be: the goal, gone once every match was played for survival. A file of the
        /// battle royale's still reads, and its data hash — without survival's goal in it —
        /// refuses to play it (MatchConfig.DataHash).
        /// </summary>
        public static readonly IReadOnlyList<string> GoneChoices = new[] { "goal" };

        public MatchChoices? Choices;
        public InputLog? Log;

        /// <summary>Unix time, as the recorder read it — never read here (no clock in the sim).</summary>
        public long RecordedAt = 0;

        /// <summary>The summary a list shows.</summary>
        public string Ship = "";
        public long MatchSeed = 0;
        public int Seats = 0;
        public int Ticks = 0;

        /// <summary>The seat that won, or -1 for none (unfinished, or a draw).</summary>
        public int Winner = -1;

        /// <summary>
        /// Whether the match had its result when it was recorded — won, though play may have
        /// gone on (Rust ADR 0107) — or was left before it.
        /// </summary>
        public bool Ended = false;

        /// <summary>
        /// A replay of the match chosen made, stepped with an input log, recorded
        /// at unix time at; its summary read off them under the match rules.
        /// </summary>
        public static ReplayFile Record(MatchChoices chosen, InputLog inputLog, long at, MatchRules matchRules)
        {
            ReplayFile file = new ReplayFile();
            file.Choices = chosen;
            file.Log = inputLog;
            file.RecordedAt = at;
            file.Ship = chosen.ShipName(matchRules);
            file.MatchSeed = inputLog.MatchSeed;
            file.Seats = inputLog.Seats;
            file.Ticks = inputLog.LastTick() - inputLog.FirstTick + 1;
            return file;
        }

        /// <summary>
        /// The match the choices make under the match rules; null when they no longer make
        /// one.
        /// </summary>
        public MatchConfig? Config(MatchRules matchRules)
        {
            if (Choices!.Problems(matchRules).Count != 0)
            {
                return null;
            }

            return Choices.Config(matchRules);
        }

        /// <summary>
        /// Whether this file plays the match it recorded: its choices still make a match, with
        /// the seed, seats and data the log was played under, from its first tick.
        /// </summary>
        public bool Playable(MatchRules matchRules)
        {
            if (Log == null || Choices == null || Log.FirstTick != 0)
            {
                return false;
            }

            MatchConfig? made = Config(matchRules);
            return made != null && Log.Matches(made);
        }

        /// <summary>One input source per seat, answering the log's frames.</summary>
        public List<InputSource> ReplaySources()
        {
            return Log!.ReplaySources();
        }

        public byte[] ToBytes()
        {
            ByteCursor written = new ByteCursor();
            written.PutBytes(Encoding.ASCII.GetBytes(Magic));
            written.PutS32(Format);
            written.PutS64(RecordedAt);
            written.PutString(Ship);
            written.PutS64(MatchSeed);
            written.PutS32(Seats);
            written.PutS32(Ticks);
            written.PutS32(Winner);
            written.PutS32(Ended ? 1 : 0);
            List<KeyValuePair<string, object>> fields = Choices!.Fields();
            written.PutS32(fields.Count);
            foreach (KeyValuePair<string, object> field in fields)
            {
                written.PutString(field.Key);
                written.PutVar(field.Value);
            }

            written.PutBytes(Log!.ToBytes());
            return written.Bytes();
        }

        /// <summary>
        /// The file some bytes hold, as ToBytes wrote it; null for a buffer cut short,
        /// garbled, of another layout, or naming a choice there is none of. fixtures is the
        /// folder its choices find a tool's test fixtures in (MatchChoices.Fixtures), which no
        /// file keeps.
        /// </summary>
        public static ReplayFile? FromBytes(byte[] bytes, string fixtures = "")
        {
            ByteCursor read = new ByteCursor(bytes);
            byte[] magic = read.BytesNext();
            if (Encoding.ASCII.GetString(magic) != Magic || read.S32() != Format)
            {
                return null;
            }

            ReplayFile file = new ReplayFile();
            file.RecordedAt = read.S64();
            file.Ship = read.String();
            file.MatchSeed = read.S64();
            file.Seats = read.S32();
            file.Ticks = read.S32();
            file.Winner = read.S32();
            file.Ended = read.S32() != 0;
            MatchChoices chosen = new MatchChoices();
            chosen.Fixtures = fixtures;
            int known = chosen.Fields().Count + GoneChoices.Count;
            int count = read.S32();
            if (!read.Ok || count < 0 || count > known)
            {
                return null;
            }

            for (int index = 0; index < count; index++)
            {
                string field = read.String();
                object? value = read.Variant();
                if (read.Ok && value != null && Gone(field))
                {
                    continue;
                }

                if (!read.Ok || value == null || !chosen.Set(field, value))
                {
                    return null;
                }
            }

            file.Choices = chosen;
            file.Log = InputLog.FromBytes(read.BytesNext());
            if (!read.Ok || !read.AtEnd() || file.Log == null)
            {
                return null;
            }

            return file;
        }

        private static bool Gone(string field)
        {
            foreach (string gone in GoneChoices)
            {
                if (gone == field)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
