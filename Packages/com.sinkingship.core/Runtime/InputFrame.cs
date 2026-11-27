namespace SinkingShip.Core
{
    /// <summary>
    /// One seat's request for one tick (D3), the only door into the sim.
    /// Quantized when created: Move is a ship-plane (x toward the bow, y to starboard)
    /// whole-number vector whose length never exceeds AxisMax, and LookYaw the facing the
    /// seat chooses, in YawSteps to one turn from the bow toward starboard, so an offline
    /// match and the same match over a wire see identical inputs. Buttons are held state;
    /// the sim derives presses from the previous tick's buttons. Pitch is never here: no
    /// rule reads it (D14).
    /// </summary>
    public readonly struct InputFrame
    {
        /// <summary>Held; a tap or a charge is the sim's call, from how many ticks it is held.</summary>
        public const int Shove = 1;

        /// <summary>Held; the seat braces for as long as it is.</summary>
        public const int Brace = 2;

        /// <summary>Held; a jump is the sim's call, on the tick it is pressed.</summary>
        public const int Jump = 4;

        /// <summary>Held; a press takes the nearest prop in reach that can be held, or lets go of the one held.</summary>
        public const int Grab = 8;

        public const int AxisMax = 127;

        public const int YawSteps = 65536;

        public readonly int Seat;
        public readonly int Tick;
        public readonly Vec2i Move;
        public readonly int LookYaw;
        public readonly int Buttons;

        public InputFrame(int seat, int tick, Vec2i move, int buttons = 0, int lookYaw = 0)
        {
            Seat = seat;
            Tick = tick;
            Move = move;
            Buttons = buttons;
            LookYaw = lookYaw;
        }

        /// <summary>A ship-plane vector of length 0…1 (longer is clamped) as whole-number axes.</summary>
        public static Vec2i Quantize(Vec2 direction)
        {
            Vec2 unit = direction.LimitLength(1.0);
            return ClampAxes(new Vec2i(SimMath.RoundToInt(unit.X * AxisMax), SimMath.RoundToInt(unit.Y * AxisMax)));
        }

        /// <summary>
        /// Shortens a whole-number vector, one step at a time on its longer axis, until its
        /// length is at most AxisMax: the same answer on every platform.
        /// </summary>
        public static Vec2i ClampAxes(Vec2i axes)
        {
            int x = SimMath.Clamp(axes.X, -AxisMax, AxisMax);
            int y = SimMath.Clamp(axes.Y, -AxisMax, AxisMax);
            while ((x * x) + (y * y) > AxisMax * AxisMax)
            {
                if (SimMath.Abs(x) >= SimMath.Abs(y))
                {
                    x -= SimMath.Sign(x);
                }
                else
                {
                    y -= SimMath.Sign(y);
                }
            }

            return new Vec2i(x, y);
        }

        /// <summary>A ship-plane angle in radians (from the bow toward starboard) as a look yaw.</summary>
        public static int QuantizeYaw(double angle) =>
            SimMath.PosMod(SimMath.RoundToInt(angle / SimMath.Tau * YawSteps), YawSteps);

        /// <summary>A look yaw as a ship-plane angle in radians, within -Pi…Pi.</summary>
        public static double YawAngle(int yaw)
        {
            int steps = SimMath.PosMod(yaw, YawSteps);
            if (steps * 2 >= YawSteps)
            {
                steps -= YawSteps;
            }

            return steps * SimMath.Tau / YawSteps;
        }

        /// <summary>
        /// The one place a stick becomes a ship-plane move. The stick is screen-relative
        /// (x right, y down) and the yaw the look it is relative to, already quantized so
        /// both ends of a wire turn it alike: stick up walks where you look. The ship never
        /// yaws, so this rotation is the whole conversion.
        /// </summary>
        public static Vec2i FromScreen(Vec2 stick, int yaw)
        {
            Vec2 ahead = Vec2.FromAngle(YawAngle(yaw));
            Vec2 right = new Vec2(-ahead.Y, ahead.X);
            return Quantize((right * stick.X) - (ahead * stick.Y));
        }

        /// <summary>The move as a ship-plane vector of length 0…1.</summary>
        public Vec2 MoveVector() => Move.ToVec2() / AxisMax;

        public bool IsHeld(int button) => (Buttons & button) != 0;

        /// <summary>
        /// The frame the sim acts on: axes clamped, the look wrapped into one turn, nothing
        /// trusted (a frame is a request).
        /// </summary>
        public InputFrame Validated(int forSeat, int forTick) =>
            new InputFrame(forSeat, forTick, ClampAxes(Move), Buttons, SimMath.PosMod(LookYaw, YawSteps));
    }
}
