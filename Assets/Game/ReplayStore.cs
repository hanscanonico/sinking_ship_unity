using System;
using System.Collections.Generic;
using System.IO;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The replays kept on disk, one ReplayFile to a .replay file in a folder — the player's
    /// replays under the game's own data folder by default —, and the recording of a match as
    /// one: the one place a replay touches a file or reads the clock, as the sim only makes and
    /// reads bytes. The Godot game's ReplayStore and ReplayRecorder.
    /// </summary>
    public sealed class ReplayStore
    {
        public const string Extension = ".replay";

        /// <summary>The folder it keeps them in.</summary>
        public readonly string Folder;

        public ReplayStore(string? folder = null)
        {
            Folder = folder ?? Path.Combine(Application.persistentDataPath, "replays");
        }

        /// <summary>The replay of a match so far — the one loop's, whose log has every seat's frames — made of its choices, recorded now.</summary>
        public static ReplayFile Record(MatchChoices chosen, MatchRunner runner, MatchRules rules)
        {
            ReplayFile file = ReplayFile.Record(chosen, runner.InputLog, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), rules);
            file.Winner = runner.Sim.State.Winner();
            file.Ended = runner.Sim.IsDecided();
            return file;
        }

        /// <summary>Writes a replay under its name (ReplayNames) and prunes the folder to the newest so many; the path written, or "" when it could not be.</summary>
        public string Save(ReplayFile file, int keepNewest)
        {
            DateTime now = DateTime.Now;
            string name = ReplayNames.FileName(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, file.Ship, file.MatchSeed);
            string path = Path.Combine(Folder, name + Extension);
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(path, file.ToBytes());
            }
            catch (Exception failed) when (failed is IOException || failed is UnauthorizedAccessException)
            {
                Debug.LogWarning("replay: could not write " + path + ": " + failed.Message);
                return string.Empty;
            }

            foreach (string old in ReplayNames.ToPrune(List(), keepNewest))
            {
                Delete(old);
            }

            return path;
        }

        /// <summary>The replay at a path, or null when it is missing or no replay.</summary>
        public ReplayFile? Load(string path)
        {
            try
            {
                return File.Exists(path) ? ReplayFile.FromBytes(File.ReadAllBytes(path)) : null;
            }
            catch (Exception failed) when (failed is IOException || failed is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Every replay's path, newest first: their names start with when they were recorded (ReplayNames).</summary>
        public List<string> List()
        {
            List<string> found = new List<string>();
            if (!Directory.Exists(Folder))
            {
                return found;
            }

            foreach (string path in Directory.GetFiles(Folder, "*" + Extension))
            {
                found.Add(path);
            }

            found.Sort(string.CompareOrdinal);
            found.Reverse();
            return found;
        }

        public bool Delete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception failed) when (failed is IOException || failed is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
