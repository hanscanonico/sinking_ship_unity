using System;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The observer camera (the Godot game's ObserverCamera) — a tool, not a feature (D14):
    /// an elevated rig of fixed yaw looking across her beam, never rolling with the ship, so
    /// the world stays level and her deck visibly tilts. QA reaches it with --observer; no
    /// menu does. Which side it watches from is its Side and nothing else. It follows the seat
    /// watched inside her decks' box, and the wheel brings it in and back out, no farther than
    /// it opened. A hull much longer than its distance is framed whole. Its state is in the
    /// world on the sim's axes — x toward her bow as she lies at rest, y up, z to starboard —,
    /// and its look a yaw from her bow toward starboard and a pitch above the horizon, as a
    /// seat's is; MatchView draws from it through Axes. Pure, so the edit-mode tests hold it.
    /// </summary>
    public sealed class ObserverCamera
    {
        public enum Beam
        {
            Starboard,
            Port,
        }

        /// <summary>
        /// A hull longer than this many times the rig's distance is framed whole: the rig
        /// watches her middle from far enough back that her length fills its view, this share
        /// of her length away.
        /// </summary>
        public const double LongHull = 3.0;
        public const double LongHullDistance = 0.8;

        /// <summary>A wheel notch's zoom, as a share of the distance, and the nearest it comes, in metres.</summary>
        public const double ZoomStep = 0.88;
        public const double Nearest = 2.0;

        public Beam Side = Beam.Starboard;
        public double PitchDeg = 50.0;
        public double Distance = 24.0;

        /// <summary>How quickly the rig closes on its target, per second.</summary>
        public double FollowRate = 4.0;

        /// <summary>Whether the rig watches the middle of her decks rather than the target it is handed.</summary>
        public bool WholeShip;

        /// <summary>The point the rig turns about, in the world, and how far off it the camera stands now.</summary>
        public Vec3 Target { get; private set; }

        public double Off { get; private set; }

        /// <summary>The ship-plane box the rig's target stays inside, and how far off Reset put the camera: the farthest the wheel takes it back.</summary>
        private Rect2 _bounds;
        private double _opened;

        /// <summary>Its look: across her beam toward the other side, from her bow toward starboard.</summary>
        public double Yaw => Side == Beam.Starboard ? -Math.PI * 0.5 : Math.PI * 0.5;

        /// <summary>Its look above the horizon: down at the deck.</summary>
        public double Pitch => -PitchDeg * Math.PI / 180.0;

        /// <summary>Where the camera is, in the world: off the side it watches from, up and back along its look.</summary>
        public Vec3 Eye
        {
            get
            {
                double down = PitchDeg * Math.PI / 180.0;
                double away = Side == Beam.Starboard ? 1.0 : -1.0;
                return Target + new Vec3(0.0, Off * Math.Sin(down), away * Off * Math.Cos(down));
            }
        }

        /// <summary>Snaps to a target, to be followed inside a box of her deck (ship-plane x along her, y across, the world's x and z).</summary>
        public void Reset(Vec3 target, Rect2 bounds)
        {
            _bounds = bounds;
            bool longHull = bounds.Size.X > Distance * LongHull;
            _opened = longHull ? bounds.Size.X * LongHullDistance : Distance;
            Off = _opened;
            WholeShip = WholeShip || longHull;
            Target = Aim(target);
        }

        /// <summary>Closes on a target at FollowRate over so many seconds.</summary>
        public void Follow(Vec3 target, double delta)
        {
            Target = Target.Lerp(Aim(target), Math.Max(0.0, Math.Min(1.0, FollowRate * delta)));
        }

        /// <summary>Brings the camera so many notches in (positive) or out, between Nearest and where Reset put it.</summary>
        public void Zoom(double notches)
        {
            Off = Math.Max(Nearest, Math.Min(_opened, Off * Math.Pow(ZoomStep, notches)));
        }

        /// <summary>Which side a name says — starboard or port, any case —; null for neither (--observer-side).</summary>
        public static Beam? SideNamed(string name)
        {
            switch (name.Trim().ToLowerInvariant())
            {
                case "starboard":
                    return Beam.Starboard;
                case "port":
                    return Beam.Port;
                default:
                    return null;
            }
        }

        /// <summary>
        /// A target held inside the bounds; while it watches the whole ship, their middle as it
        /// opened, and nearer the target the nearer it is zoomed, on it at Nearest, so the seat
        /// it follows stays in view.
        /// </summary>
        private Vec3 Aim(Vec3 target)
        {
            Vec3 held = new Vec3(
                Math.Max(_bounds.Position.X, Math.Min(_bounds.End.X, target.X)),
                Math.Max(target.Y, 0.0),
                Math.Max(_bounds.Position.Y, Math.Min(_bounds.End.Y, target.Z)));
            if (!WholeShip)
            {
                return held;
            }

            Vec2 middle = _bounds.GetCenter();
            Vec3 whole = new Vec3(middle.X, 0.0, middle.Y);
            double share = _opened > Nearest ? (Off - Nearest) / (_opened - Nearest) : 1.0;
            return share >= 1.0 ? whole : held.Lerp(whole, share);
        }
    }
}
