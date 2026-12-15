using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_replay_file.gd: a replay file carries a
    /// match's choices and its input log through bytes and back, and plays the same match
    /// again, digest for digest (D4). Garbage is refused, and so is a file whose data changed
    /// or whose match did not start at tick 0 (R1, #209). The matches are the bots'.
    /// </summary>
    public class ReplayFileTests
    {
        private const long Seed = 1701;
        private const long RecordedAt = 1_760_000_000;
        private const int PlayedSeconds = 20;

        private static MatchRules Rules()
        {
            return TestData.MatchRules();
        }

        private static MatchChoices Choices()
        {
            MatchChoices chosen = new MatchChoices();
            chosen.SeedText = "1701";
            return chosen;
        }

        /// <summary>The match some choices make under rules, every seat a bot, played PlayedSeconds.</summary>
        private static MatchRunner Played(MatchRules rules, MatchChoices? chosen = null)
        {
            MatchConfig made = (chosen ?? Choices()).Config(rules)!;
            MatchRunner played = TestData.BotsOnly(made);
            played.Run(PlayedSeconds * Ticks.Rate);
            return played;
        }

        /// <summary>
        /// A file's bytes as a build from before bonuses were a match choice (#314) wrote
        /// them: every choice but bonuses, which its choices did not have.
        /// </summary>
        private static byte[] BytesBeforeBonuses(ReplayFile file)
        {
            List<KeyValuePair<string, object>> fields = new List<KeyValuePair<string, object>>();
            foreach (KeyValuePair<string, object> field in file.Choices!.Fields())
            {
                if (field.Key != "bonuses")
                {
                    fields.Add(field);
                }
            }

            return BytesWith(file, fields);
        }

        /// <summary>A file's bytes as ToBytes writes them, its choices these fields.</summary>
        private static byte[] BytesWith(ReplayFile file, List<KeyValuePair<string, object>> fields)
        {
            ByteCursor written = new ByteCursor();
            written.PutBytes(Encoding.ASCII.GetBytes(ReplayFile.Magic));
            written.PutS32(ReplayFile.Format);
            written.PutS64(file.RecordedAt);
            written.PutString(file.Ship);
            written.PutS64(file.MatchSeed);
            written.PutS32(file.Seats);
            written.PutS32(file.Ticks);
            written.PutS32(file.Winner);
            written.PutS32(file.Ended ? 1 : 0);
            written.PutS32(fields.Count);
            foreach (KeyValuePair<string, object> field in fields)
            {
                written.PutString(field.Key);
                written.PutVar(field.Value);
            }

            written.PutBytes(file.Log!.ToBytes());
            return written.Bytes();
        }

        [Test]
        public void AReplayFilePlaysTheSameMatchAgainFromBytes()
        {
            MatchRules rules = Rules();
            MatchRunner played = Played(rules);
            ReplayFile file = ReplayFile.Record(Choices(), played.InputLog, RecordedAt, rules);
            ReplayFile? back = ReplayFile.FromBytes(file.ToBytes());
            Assert.That(back, Is.Not.Null, "the bytes read back");
            Assert.That(back!.Playable(rules), Is.True, "playable as recorded");
            MatchRunner replay = new MatchRunner(MatchSim.Create(back.Config(rules)!), back.ReplaySources());
            replay.Run(PlayedSeconds * Ticks.Rate);
            Assert.That(replay.Digest.Hex(), Is.EqualTo(played.Digest.Hex()), "digest for digest");
            Assert.That(back.RecordedAt, Is.EqualTo(RecordedAt), "the listing summary");
            Assert.That(back.Ticks, Is.EqualTo(PlayedSeconds * Ticks.Rate), "the listing summary");
            Assert.That(back.Seats, Is.EqualTo(8), "the listing summary");
            Assert.That(back.Ship, Is.EqualTo("steamer"), "the listing summary");
            Assert.That(back.MatchSeed, Is.EqualTo(Seed), "the listing summary");
            Assert.That(back.Winner, Is.EqualTo(-1), "the listing summary");
        }

        [Test]
        public void EveryChoiceComesBackIncludingTheHit()
        {
            MatchChoices chosen = Choices();
            chosen.Ship = "trawler";
            chosen.Seats = 3;
            chosen.BotTier = "normal";
            chosen.Fast = true;
            chosen.Bonuses = false;
            chosen.Scenario = "steamer_coast";
            chosen.Hit = "bow";
            ReplayFile file = new ReplayFile();
            file.Choices = chosen;
            file.Log = new InputLog(MatchConfig.FromRules(Rules(), Seed));
            file.RecordedAt = RecordedAt;
            ReplayFile? back = ReplayFile.FromBytes(file.ToBytes());
            Assert.That(back, Is.Not.Null);
            List<KeyValuePair<string, object>> read = back!.Choices!.Fields();
            List<KeyValuePair<string, object>> given = chosen.Fields();
            Assert.That(read.Count, Is.EqualTo(given.Count));
            for (int index = 0; index < given.Count; index++)
            {
                Assert.That(read[index].Key, Is.EqualTo(given[index].Key));
                Assert.That(read[index].Value, Is.EqualTo(given[index].Value), given[index].Key);
            }
        }

        /// <summary>
        /// A match played without bonuses (#314) is replayed without them: the choice comes back
        /// with the file, and the match it makes is the one recorded, digest for digest — never one
        /// with bonuses, whose data the log was not played under.
        /// </summary>
        [Test]
        public void AReplayWithoutBonusesPlaysBackWithoutThem()
        {
            MatchRules rules = Rules();
            MatchChoices plain = Choices();
            plain.Bonuses = false;
            MatchRunner played = Played(rules, plain);
            ReplayFile file = ReplayFile.Record(plain, played.InputLog, RecordedAt, rules);
            ReplayFile? back = ReplayFile.FromBytes(file.ToBytes());
            Assert.That(back, Is.Not.Null, "the bytes read back");
            Assert.That(back!.Choices!.Bonuses, Is.False, "the choice recorded");
            Assert.That(back.Playable(rules), Is.True, "playable as recorded");
            MatchConfig config = back.Config(rules)!;
            Assert.That(config.BonusRules, Is.Null, "no bonus rules: none ever comes");
            MatchRunner replay = new MatchRunner(MatchSim.Create(config), back.ReplaySources());
            replay.Run(PlayedSeconds * Ticks.Rate);
            Assert.That(replay.Digest.Hex(), Is.EqualTo(played.Digest.Hex()), "digest for digest");
            back.Choices.Bonuses = true;
            Assert.That(back.Playable(rules), Is.False, "the log refuses a match with bonuses");
        }

        /// <summary>
        /// A replay saved before bonuses were a match choice names none: it loads with bonuses on,
        /// as every match since they came aboard (#310) was played, and plays as it was recorded.
        /// </summary>
        [Test]
        public void AReplayFromBeforeTheChoicePlaysWithBonuses()
        {
            MatchRules rules = Rules();
            InputLog inputLog = new InputLog(MatchConfig.FromRules(rules, Seed));
            ReplayFile file = ReplayFile.Record(Choices(), inputLog, RecordedAt, rules);
            ReplayFile? back = ReplayFile.FromBytes(BytesBeforeBonuses(file));
            Assert.That(back, Is.Not.Null, "an older file still reads");
            Assert.That(back!.Choices!.Bonuses, Is.True, "with bonuses");
            Assert.That(back.Playable(rules), Is.True, "and plays as recorded");
            Assert.That(back.Config(rules)!.BonusRules, Is.SameAs(rules.BonusRules));
        }

        /// <summary>
        /// A file from before the battle royale went names the goal its match was played for:
        /// it reads, its goal let be (ReplayFile.GoneChoices), and its other choices come back
        /// — whether it plays is its data hash's to say.
        /// </summary>
        [Test]
        public void AFileNamingTheGoalStillReads()
        {
            MatchChoices chosen = Choices();
            chosen.Ship = "trawler";
            chosen.Seats = 3;
            ReplayFile file = new ReplayFile();
            file.Choices = chosen;
            file.Log = new InputLog(MatchConfig.FromRules(Rules(), Seed));
            file.RecordedAt = RecordedAt;
            List<KeyValuePair<string, object>> fields = chosen.Fields();
            fields.Insert(5, new KeyValuePair<string, object>("goal", "survival"));
            ReplayFile? back = ReplayFile.FromBytes(BytesWith(file, fields));
            Assert.That(back, Is.Not.Null, "an old file reads");
            Assert.That(back!.Choices!.Fields(), Is.EqualTo(chosen.Fields()));
        }

        [Test]
        public void ShortOrGarbledBytesAreRefusedWithoutACrash()
        {
            ReplayFile file = new ReplayFile();
            file.Choices = Choices();
            file.Log = new InputLog(MatchConfig.FromRules(Rules(), Seed));
            file.RecordedAt = RecordedAt;
            byte[] bytes = file.ToBytes();
            Assert.That(ReplayFile.FromBytes(Array.Empty<byte>()), Is.Null, "nothing");
            byte[] cut = new byte[bytes.Length / 2];
            Array.Copy(bytes, cut, cut.Length);
            Assert.That(ReplayFile.FromBytes(cut), Is.Null, "cut short");
            byte[] garbled = (byte[])bytes.Clone();
            garbled[1] = (byte)(garbled[1] ^ 0xFF);
            Assert.That(ReplayFile.FromBytes(garbled), Is.Null, "a wrong magic");
            byte[] appended = new byte[bytes.Length + 1];
            Array.Copy(bytes, appended, bytes.Length);
            appended[bytes.Length] = 7;
            Assert.That(ReplayFile.FromBytes(appended), Is.Null, "bytes past the end");
            Assert.That(InputLog.FromBytes(new byte[] { 1, 2, 3 }), Is.Null, "a log of three bytes");
        }

        [Test]
        public void ChangedDataOrAJumpStartIsNotPlayable()
        {
            MatchRules rules = Rules();
            MatchRunner played = Played(rules);
            ReplayFile changed = ReplayFile.Record(Choices(), played.InputLog, RecordedAt, rules);
            changed.Log!.DataHash = "not what the match loaded";
            Assert.That(changed.Playable(rules), Is.False, "a changed data hash");
            ReplayFile jumped = new ReplayFile();
            jumped.Choices = Choices();
            jumped.Log = new InputLog(MatchConfig.FromRules(rules, Seed), 40);
            jumped.RecordedAt = RecordedAt;
            Assert.That(jumped.Playable(rules), Is.False, "a match that started at tick 40");
        }

        /// <summary>
        /// A log keeps the data its hash was made from, so a match's own replay is told
        /// playable without walking her ship again (#645) — and answers just as the hash does:
        /// true for its own match, rebuilt from its choices; false for other rules' numbers, or a
        /// changed hash in the log; and a field reassigned since the log was made is no shortcut.
        /// One load of the match rules stands for the Godot game's one resource a file.
        /// </summary>
        [Test]
        public void ALogTellsItsOwnDataAsItsHashDoes()
        {
            MatchRules rules = Rules();
            MatchConfig recorded = Choices().Config(rules)!;
            ReplayFile file = new ReplayFile();
            file.Choices = Choices();
            file.Log = new InputLog(recorded);
            Assert.That(file.Playable(rules), Is.True, "its own match, rebuilt from its choices");
            InputLog fromBytes = InputLog.FromBytes(file.Log.ToBytes())!;
            Assert.That(fromBytes.Matches(file.Config(rules)!), Is.True, "and by its hash, read from bytes");
            MatchRules changed = rules.Copy();
            changed.Rules = changed.Rules!.Copy();
            changed.Rules.Knockback += 1.0;
            Assert.That(file.Playable(changed), Is.False, "another rule value");
            recorded.Rules = changed.Rules;
            Assert.That(file.Log.Matches(recorded), Is.False, "a field reassigned since the log was made");
            Assert.That(file.Playable(rules), Is.True, "still its own match");
            file.Log.DataHash = "not what the match loaded";
            Assert.That(file.Playable(rules), Is.False, "a changed data hash");
        }
    }
}
