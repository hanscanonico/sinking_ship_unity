namespace SinkingShip.Core
{
    /// <summary>
    /// Godot's String.hash(): the 32-bit hash the Godot game seeds its streams with, kept
    /// so the same match seed deals the same match here.
    /// </summary>
    public static class GodotHash
    {
        public static uint Of(string text)
        {
            uint hash = 5381u;
            for (int i = 0; i < text.Length; i++)
            {
                uint point = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    point = (uint)char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }

                hash = unchecked(((hash << 5) + hash) + point);
            }

            return hash;
        }
    }
}
