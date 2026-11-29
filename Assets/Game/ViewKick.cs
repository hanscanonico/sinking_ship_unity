using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The eyes' share of a hit (D14): a short kick when the seat they are in lands a shove or
    /// takes one — or a body flying into it bowls it over — and a brief shake as the sinking is
    /// felt: the iceberg striking, a lurch, a deck giving way, her hull parting. Both are a turn
    /// on top of the camera's that decays to nothing — never written into the look, so the yaw a
    /// frame sends is untouched — and both are small and short against motion sickness, scaled
    /// by the settings' view kick, 0 for none. Presentation only: it reads a tick's events and
    /// snapshot and never holds the sim back. The Godot game's ViewKick.
    /// </summary>
    public sealed class ViewKick
    {
        /// <summary>Landing a shove nods the view forward, so many degrees at the peak.</summary>
        public const float LandDeg = 1.2f;

        /// <summary>Taking one tips the view the way the body is sent, at most so many degrees.</summary>
        public const float TakeDeg = 2.5f;

        /// <summary>A kick peaks this soon, then eases out to nothing at KickSeconds.</summary>
        public const float KickRise = 0.03f;
        public const float KickSeconds = 0.2f;

        /// <summary>A shake at its strongest, in degrees, and how long it lasts.</summary>
        public const float ShakeDeg = 0.8f;
        public const float ShakeSeconds = 0.35f;

        /// <summary>The shake's wobble per axis, in hertz — pitch, yaw, roll — and how much of it turns the view sideways.</summary>
        public static readonly Vector3 ShakeHz = new Vector3(13f, 9f, 11f);
        public const float ShakeYawShare = 0.4f;

        /// <summary>How strong a shake each part of the sinking gives: a telegraph's, and a collapse's.</summary>
        public const float WarningShake = 0.4f;
        public const float CollapseShake = 0.6f;

        private float _comfort;

        /// <summary>Pitch, yaw and roll in radians at the running kick's peak, as the Godot game turns them.</summary>
        private Vector3 _kick;
        private float _kickAge = float.PositiveInfinity;
        private float _shake;
        private float _shakeAge = float.PositiveInfinity;
        private int _seat = -1;

        public ViewKick(float comfort = 1f)
        {
            _comfort = comfort;
        }

        /// <summary>Scales every kick and shake from now on, one already running too.</summary>
        public float Strength
        {
            get => _comfort;
            set => _comfort = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Kicks for the shoves the seat looked out of landed or took on a tick, and for a body
        /// bowling it over, as seen along its look yaw; and shakes for the sinking's events.
        /// Switching seats never kicks.
        /// </summary>
        public void Follow(Dictionary<string, object> snapshot, List<SimEvent> events, int seat, double yaw)
        {
            foreach (SimEvent sim in events)
            {
                Shake(sim.Kind);
            }

            if (seat != _seat)
            {
                _seat = seat;
                _kickAge = float.PositiveInfinity;
                return;
            }

            if (seat < 0 || !snapshot.ContainsKey("seats"))
            {
                return;
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            foreach (SimEvent sim in events)
            {
                if (sim.Kind == SimEvent.EventKind.ShoveLanded)
                {
                    if (sim.Target == seat && sim.Seat >= 0 && sim.Seat < seats.Count)
                    {
                        Take(SimMath.AngleDifference(yaw, (double)seats[sim.Seat]["shove_facing"]));
                    }
                    else if (sim.Seat == seat)
                    {
                        Land();
                    }
                }
                else if (sim.Kind == SimEvent.EventKind.Bowled && sim.Seat == seat && sim.Target >= 0 && sim.Target < seats.Count)
                {
                    // Sent away from the body that ran into it.
                    Vec3 pin = (Vec3)seats[seat]["pos"];
                    Vec3 by = (Vec3)seats[sim.Target]["pos"];
                    Take(SimMath.AngleDifference(yaw, SimMath.Atan2(pin.Z - by.Z, pin.X - by.X)));
                }
            }
        }

        /// <summary>The sinking is felt before it is seen: a full shake as the iceberg strikes and a lurch swings, a light one as a lurch is telegraphed, something bursts or strains, a lighter one as a deck gives way, a funnel lands on a body or her hull parts.</summary>
        public void Shake(SimEvent.EventKind kind)
        {
            switch (kind)
            {
                case SimEvent.EventKind.ShipLurching:
                case SimEvent.EventKind.OpeningGaveWay:
                case SimEvent.EventKind.HullStressed:
                case SimEvent.EventKind.FunnelStraining:
                case SimEvent.EventKind.HullHinging:
                    Shake(WarningShake);
                    break;
                case SimEvent.EventKind.ShipLurched:
                case SimEvent.EventKind.Holed:
                    Shake(1f);
                    break;
                case SimEvent.EventKind.HullParted:
                case SimEvent.EventKind.PlatformCollapsed:
                case SimEvent.EventKind.KnockedDown:
                    Shake(CollapseShake);
                    break;
            }
        }

        /// <summary>The shove landed: the view nods forward.</summary>
        public void Land()
        {
            Start(new Vector3(-LandDeg * Mathf.Deg2Rad, 0f, 0f));
        }

        /// <summary>Shoved so many radians round from where the eyes look, toward starboard: the view tips that way.</summary>
        public void Take(double sent)
        {
            float tip = TakeDeg * Mathf.Deg2Rad;

            // Sent forward tips the view down; sent to the right rolls it right.
            Start(new Vector3(-(float)Math.Cos(sent) * tip, 0f, -(float)Math.Sin(sent) * tip));
        }

        /// <summary>Shakes the view, 0…1: a stronger shake never lasts longer.</summary>
        public void Shake(float strength)
        {
            _shake = Mathf.Clamp01(strength);
            _shakeAge = 0f;
        }

        /// <summary>Moves the kick and the shake on by so many seconds.</summary>
        public void Advance(float seconds)
        {
            _kickAge += seconds;
            _shakeAge += seconds;
        }

        /// <summary>Pitch, yaw and roll in radians, as the Godot game turns its camera: zero once every kick and shake has run out, or with the strength at 0.</summary>
        public Vector3 Offset()
        {
            Vector3 total = _kick * Envelope(_kickAge);
            if (_shakeAge < ShakeSeconds)
            {
                float fade = 1f - (_shakeAge / ShakeSeconds);
                float turn = 2f * Mathf.PI * _shakeAge;
                Vector3 wobble = new Vector3(
                    Mathf.Sin(turn * ShakeHz.x),
                    Mathf.Sin((turn * ShakeHz.y) + 1.3f) * ShakeYawShare,
                    Mathf.Sin((turn * ShakeHz.z) + 2.1f));
                total += wobble * (ShakeDeg * Mathf.Deg2Rad * _shake * fade * fade);
            }

            return total * _comfort;
        }

        /// <summary>
        /// The offset as a turn of Unity's camera, on top of its own: Godot's camera looks down
        /// its -z in a right-handed frame and Unity's down its +z in a left-handed one, so the
        /// pitch and the yaw change sign and the roll keeps it.
        /// </summary>
        public Quaternion Turn()
        {
            Vector3 offset = Offset() * Mathf.Rad2Deg;
            return offset == Vector3.zero ? Quaternion.identity : Quaternion.Euler(-offset.x, -offset.y, offset.z);
        }

        private void Start(Vector3 kick)
        {
            _kick = kick;
            _kickAge = 0f;
        }

        /// <summary>0 → 1 over KickRise, then easing back to exactly 0 at KickSeconds.</summary>
        public static float Envelope(float age)
        {
            if (age < KickRise)
            {
                return age / KickRise;
            }

            if (age >= KickSeconds)
            {
                return 0f;
            }

            float left = 1f - ((age - KickRise) / (KickSeconds - KickRise));
            return left * left;
        }
    }
}
