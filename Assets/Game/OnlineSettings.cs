using System;
using System.IO;
using SinkingShip.Core.Net;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What the Online screen remembers between runs (SH12), the Godot game's OnlineSettings:
    /// the display name last played under, beside the game's settings. The server is not
    /// remembered: an address an earlier build saved would outlive the public one it stands
    /// in for. The file is the player's to edit, so it is read as plain JSON of at most
    /// MaxBytes, the name kept only when it is one the server takes, and checked again before
    /// any use (OnlineLink).
    /// </summary>
    [Serializable]
    public sealed class OnlineSettings
    {
        public const string FileName = "online_settings.json";
        public const int MaxBytes = 4096;

        /// <summary>"" until a name has been played under.</summary>
        public string player_name = "";

        public static string Path() => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The settings saved at a path, or blank ones where there are none to keep.</summary>
        public static OnlineSettings Read(string path, ServerRules rules)
        {
            OnlineSettings settings = new OnlineSettings();
            try
            {
                FileInfo file = new FileInfo(path);
                if (!file.Exists || file.Length > MaxBytes)
                {
                    return settings;
                }

                OnlineSettings saved = JsonUtility.FromJson<OnlineSettings>(File.ReadAllText(path));
                if (saved != null && saved.player_name != null && rules.CleanName(saved.player_name) == saved.player_name)
                {
                    settings.player_name = saved.player_name;
                }
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
            }

            return settings;
        }

        /// <summary>Saves the settings at a path; false, with a warning, when they cannot be.</summary>
        public bool Save(string path)
        {
            try
            {
                File.WriteAllText(path, JsonUtility.ToJson(this));
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("online: not saved: " + error.Message);
                return false;
            }
        }
    }
}
