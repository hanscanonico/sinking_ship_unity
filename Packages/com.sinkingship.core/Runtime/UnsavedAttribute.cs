using System;

namespace SinkingShip.Core
{
    /// <summary>
    /// On a public field of a class the match's data is made of: what the class keeps for
    /// itself and no file holds — the name it was loaded by, where its kinds are read — and so
    /// no number of the match's (MatchConfig.DataHash leaves it out). In the Godot game such a
    /// field is a script's unsaved variable, which its walk of the saved ones never meets.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class UnsavedAttribute : Attribute
    {
    }
}
