using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What a badge is drawn with (BonusIcons): paths of lines, cubic curves and arcs on a
    /// square whose y runs down, filled or stroked in a colour — by UI Toolkit's Painter2D on
    /// the HUD, or into a picture (BadgeRaster) for a badge over a bonus aboard.
    /// </summary>
    public abstract class BadgePen
    {
        public abstract void BeginPath();

        public abstract void MoveTo(Vector2 point);

        public abstract void LineTo(Vector2 point);

        public abstract void BezierCurveTo(Vector2 first, Vector2 second, Vector2 end);

        /// <summary>An arc round a centre, so wide, from one angle to another in degrees, clockwise on the screen.</summary>
        public abstract void Arc(Vector2 centre, float radius, float fromDeg, float toDeg);

        public abstract void ClosePath();

        public abstract void Fill(Color colour);

        /// <summary>The path stroked so wide, its ends and corners round.</summary>
        public abstract void Stroke(Color colour, float width);
    }
}
