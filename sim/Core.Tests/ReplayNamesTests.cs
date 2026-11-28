using System.Collections.Generic;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_replay_names.gd: a saved replay is named
    /// for when it was recorded, its ship and its seed, so a listing sorts by name; a prune
    /// keeps the newest so many by that name and never touches a file it cannot date (R3,
    /// #211).
    /// </summary>
    public class ReplayNamesTests
    {
        [Test]
        public void AReplayIsNamedForItsMomentShipAndSeed()
        {
            Assert.That(
                ReplayNames.FileName(2026, 10, 20, 9, 5, 7, "steamer", 1701), Is.EqualTo("2026-10-20_09-05-07_steamer_1701"));
        }

        [Test]
        public void APruneDropsTheOldestPastTheKeptCount()
        {
            List<string> paths = new List<string>
            {
                "user://replays/2026-10-20_09-00-00_steamer_1.replay",
                "user://replays/2026-10-19_23-59-59_trawler_2.replay",
                "user://replays/2026-10-20_10-00-00_steamer_3.replay",
                "user://replays/2026-10-18_08-00-00_steamer_4.replay",
            };
            Assert.That(
                ReplayNames.ToPrune(paths, 2),
                Is.EqualTo(
                    new List<string>
                    {
                        "user://replays/2026-10-19_23-59-59_trawler_2.replay",
                        "user://replays/2026-10-18_08-00-00_steamer_4.replay",
                    }),
                "the two oldest, oldest last");
            Assert.That(ReplayNames.ToPrune(paths, 4), Is.Empty, "nothing past four");
            Assert.That(ReplayNames.ToPrune(paths, 9), Is.Empty, "nothing past nine");
        }

        [Test]
        public void AFileWithoutADateIsNeverPruned()
        {
            List<string> paths = new List<string>
            {
                "user://replays/keep_me.replay",
                "user://replays/2026-10-20_09-00-00_steamer_1.replay",
                "user://replays/2026-10-20_08-00-00_steamer_2.replay",
            };
            Assert.That(
                ReplayNames.ToPrune(paths, 1),
                Is.EqualTo(new List<string> { "user://replays/2026-10-20_08-00-00_steamer_2.replay" }));
        }
    }
}
