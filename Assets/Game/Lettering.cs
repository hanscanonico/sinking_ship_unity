using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A line of words lettered on a plate from the SignFont: a quad to each glyph, gathered
    /// with her fittings in an ink's finish, the line centred on a point, its capitals' middle
    /// at the point's height, read left to right by an eye the plate faces (CorridorFittings'
    /// door signs, VehicleFittings' notices).
    /// </summary>
    public static class Lettering
    {
        /// <summary>
        /// Letters a line at a centre (ship space, Unity's axes), along a way across the plate —
        /// the reader's right — on a plate facing a way, its letters so many metres to an em.
        /// </summary>
        public static void Line(Fittings fittings, SignFont font, string words, Vector3 centre, Vector3 across, Vector3 normal, float em, bool inside, Finish ink)
        {
            float pen = -font.Width(words) * em * 0.5f;
            float baseline = -font.Capital * em * 0.5f;
            foreach (char letter in words)
            {
                if (!font.Glyph(letter, out Rect uv, out Rect box, out float advance))
                {
                    pen += SignFont.Space * em;
                    continue;
                }

                if (box.width > 0f && box.height > 0f)
                {
                    Vector3 low = centre + (across * (pen + (box.xMin * em))) + (Vector3.up * (baseline + (box.yMin * em)));
                    Vector3 wide = across * (box.width * em);
                    Vector3 high = Vector3.up * (box.height * em);
                    fittings.AddQuad(
                        low, low + wide, low + wide + high, low + high,
                        new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax),
                        normal, inside, ink);
                }

                pen += advance * em;
            }
        }
    }
}
