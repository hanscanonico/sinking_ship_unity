using System;
using SinkingShip.Core;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SinkingShip.Game
{
    /// <summary>
    /// The local player's seat: the keyboard, the mouse and a pad read as held state through
    /// the Input System, and the look the mouse and the right stick turn. The look is kept
    /// here unquantized, so the camera turns without lag, and quantized into each frame,
    /// whose move is relative to it (D3); the pitch never leaves this side (D14). Nothing
    /// past here knows a key, a mouse or a stick exists. The Godot game's LocalInputSource,
    /// with its bindings: WASD or the arrows walk, Space jumps, F or the left button shoves,
    /// Shift or the right button braces, G grabs; and what is pressed rather than held — Q / E
    /// or the d-pad to switch eyes once out, C or North into the free camera and V or the right
    /// stick to have it follow, the wheel to bring the observer in, R or Start to play again and Q to quit on the
    /// results — asked of it by the view and the results (CyclePressed, AgainPressed, QuitPressed).
    /// </summary>
    public sealed class LocalInputSource : InputSource
    {
        public const double PitchLimit = 80.0 * Math.PI / 180.0;
        public const double MouseRadiansPerPixel = 0.12 * Math.PI / 180.0;
        public const double StickRadiansPerSecond = 180.0 * Math.PI / 180.0;

        /// <summary>A trigger pulled this far is held.</summary>
        public const float TriggerHeld = 0.5f;

        /// <summary>
        /// Q or E, or a pad's d-pad left or right, pressed this frame: the seat before or after
        /// the one looked through (SpectateOrder.Cycle), -1 or 1; 0 for none.
        /// </summary>
        public static int CyclePressed()
        {
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((keys != null && keys.qKey.wasPressedThisFrame) || (pad != null && pad.dpad.left.wasPressedThisFrame))
            {
                return -1;
            }

            if ((keys != null && keys.eKey.wasPressedThisFrame) || (pad != null && pad.dpad.right.wasPressedThisFrame))
            {
                return 1;
            }

            return 0;
        }

        /// <summary>R, or a pad's Start, pressed this frame: the results' play again.</summary>
        public static bool AgainPressed()
        {
            return (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        }

        /// <summary>Escape, or a pad's Start, pressed this frame: the match's pause, or out of it.</summary>
        public static bool PausePressed()
        {
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        }

        /// <summary>Escape, or a pad's East button, pressed this frame: back out of a screen.</summary>
        public static bool BackPressed()
        {
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        }

        /// <summary>What a key does while a replay is watched (MatchLoop.Watching).</summary>
        public enum ReplayKey
        {
            None,
            Pause,
            StepBack,
            StepOn,
            Slower,
            Faster,
            ToStart,
            ToEnd,
            Leave,
        }

        /// <summary>
        /// The words for the replay's keys, in the order its hint line reads (MatchHud), in the
        /// language in use: "Space pause  ·  ← → a tick  ·  − + speed  ·  Home End start, end  ·  Q E seat  ·  Esc menu".
        /// </summary>
        public static string ReplayHints()
        {
            static string Hint(string keys, string action) => keys + " " + Language.T(action);
            return string.Join(
                "  ·  ",
                Hint(Language.Key("Space"), "pause"),
                Hint("← →", "a tick"),
                Hint("− +", "speed"),
                Hint(Language.Key("Home") + " " + Language.Key("End"), "start, end"),
                Hint("Q E", "seat"),
                Hint(Language.Key("Esc"), "menu"));
        }

        /// <summary>
        /// The replay's key pressed this frame: Space or a pad's South pauses, the arrows or the
        /// shoulders step a tick back or on, minus and plus or the d-pad down and up change the
        /// speed, Home and End go to the start and the end, Escape or a pad's East leaves.
        /// </summary>
        public static ReplayKey ReplayPressed()
        {
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Typed(Key key) => keys != null && keys[key].wasPressedThisFrame;
            bool Pad(Func<Gamepad, ButtonControl> button) => pad != null && button(pad).wasPressedThisFrame;
            if (Typed(Key.Escape) || Pad(p => p.buttonEast) || Pad(p => p.startButton))
            {
                return ReplayKey.Leave;
            }

            if (Typed(Key.Space) || Pad(p => p.buttonSouth))
            {
                return ReplayKey.Pause;
            }

            if (Typed(Key.LeftArrow) || Typed(Key.Comma) || Pad(p => p.leftShoulder))
            {
                return ReplayKey.StepBack;
            }

            if (Typed(Key.RightArrow) || Typed(Key.Period) || Pad(p => p.rightShoulder))
            {
                return ReplayKey.StepOn;
            }

            if (Typed(Key.Minus) || Typed(Key.NumpadMinus) || Pad(p => p.dpad.down))
            {
                return ReplayKey.Slower;
            }

            if (Typed(Key.Equals) || Typed(Key.NumpadPlus) || Pad(p => p.dpad.up))
            {
                return ReplayKey.Faster;
            }

            if (Typed(Key.Home))
            {
                return ReplayKey.ToStart;
            }

            return Typed(Key.End) ? ReplayKey.ToEnd : ReplayKey.None;
        }

        /// <summary>Q pressed this frame: the results' quit.</summary>
        public static bool QuitPressed()
        {
            return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
        }

        /// <summary>C, or a pad's North button, pressed this frame: into the free camera, or back to the eyes (ViewCameras).</summary>
        public static bool FreePressed()
        {
            return (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
        }

        /// <summary>V, or a pad's right stick pressed in, pressed this frame: the free camera follows the seat watched, or lets go.</summary>
        public static bool FollowPressed()
        {
            return (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.rightStickButton.wasPressedThisFrame);
        }

        /// <summary>How many notches the wheel turned this frame: one in (up) or out (down), none for no turn (the observer's zoom).</summary>
        public static int WheelNotches()
        {
            float turned = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            return turned > 0f ? 1 : turned < 0f ? -1 : 0;
        }

        /// <summary>The move held, as the free camera flies by it: x right, y back, no longer than one.</summary>
        public static Vec2 FlyMove()
        {
            return Stick();
        }

        /// <summary>The rise held, as the free camera climbs by it: up by the jump, down by the brace, -1…1.</summary>
        public static double FlyRise()
        {
            int buttons = Buttons();
            return ((buttons & InputFrame.Jump) != 0 ? 1.0 : 0.0) - ((buttons & InputFrame.Brace) != 0 ? 1.0 : 0.0);
        }

        /// <summary>
        /// How far the mouse moved this frame and the right stick held for delta seconds turn a
        /// look, in radians: x right, y up, the settings' sensitivity and invert-Y taken in.
        /// </summary>
        public static Vec2 LookTurn(double delta)
        {
            double right = 0.0;
            double up = 0.0;
            if (Mouse.current != null)
            {
                UnityEngine.Vector2 moved = Mouse.current.delta.ReadValue();
                double turn = GameSettings.Current.MouseRadians();
                right += moved.x * turn;
                up += moved.y * turn;
            }

            if (Gamepad.current != null)
            {
                UnityEngine.Vector2 stick = Gamepad.current.rightStick.ReadValue();
                right += stick.x * StickRadiansPerSecond * delta;
                up += stick.y * StickRadiansPerSecond * delta;
            }

            return new Vec2(right, GameSettings.Current.invertY ? -up : up);
        }

        /// <summary>Radians from her bow toward starboard, in the plane of the face the seat stands on.</summary>
        public double Yaw;

        /// <summary>Radians above the horizon: presentation only, never in a frame.</summary>
        public double Pitch;

        /// <summary>While set the seat stands still — no move, no button, its look kept.</summary>
        public bool Held;

        private readonly int _seat;

        public LocalInputSource(int seat, double startYaw)
        {
            _seat = seat;
            Yaw = startYaw;
        }

        /// <summary>
        /// Turns the look by what the mouse moved this frame and by the right stick, held for
        /// delta seconds: right turns toward starboard when looking at her bow, up looks up.
        /// </summary>
        public void Look(double delta)
        {
            Vec2 turned = LookTurn(delta);
            Yaw = Math.IEEERemainder(Yaw + turned.X, 2.0 * Math.PI);
            Pitch = Math.Min(PitchLimit, Math.Max(-PitchLimit, Pitch + turned.Y));
        }

        /// <summary>
        /// Carries the look from the plane of one frame's faces to another's (Faces.Up) as the
        /// seat's floor changes on a ship turning over: it looks the same way across her.
        /// </summary>
        public void TurnFace(int from, int to)
        {
            Vec3 ahead = Faces.ToFrame(to) * (Faces.ToShip(from) * Axes.Ahead(Yaw));
            Yaw = Math.Atan2(ahead.Z, ahead.X);
        }

        public override InputFrame? NextFrame(int tick)
        {
            int look = InputFrame.QuantizeYaw(Yaw);
            if (Held)
            {
                return new InputFrame(_seat, tick, new Vec2i(0, 0), 0, look);
            }

            return new InputFrame(_seat, tick, InputFrame.FromScreen(Stick(), look), Buttons(), look);
        }

        /// <summary>The move as a screen-relative stick: x right, y down, as InputFrame.FromScreen takes it.</summary>
        private static Vec2 Stick()
        {
            double x = 0.0;
            double y = 0.0;
            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                x += (keys.dKey.isPressed || keys.rightArrowKey.isPressed) ? 1.0 : 0.0;
                x -= (keys.aKey.isPressed || keys.leftArrowKey.isPressed) ? 1.0 : 0.0;
                y += (keys.sKey.isPressed || keys.downArrowKey.isPressed) ? 1.0 : 0.0;
                y -= (keys.wKey.isPressed || keys.upArrowKey.isPressed) ? 1.0 : 0.0;
            }

            if (Gamepad.current != null)
            {
                UnityEngine.Vector2 stick = Gamepad.current.leftStick.ReadValue();
                x += stick.x;
                y -= stick.y;
            }

            return new Vec2(x, y).LimitLength(1.0);
        }

        private static int Buttons()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            int buttons = 0;
            if ((keys != null && keys.fKey.isPressed)
                || (mouse != null && mouse.leftButton.isPressed)
                || (pad != null && (pad.buttonWest.isPressed || pad.rightTrigger.ReadValue() > TriggerHeld)))
            {
                buttons |= InputFrame.Shove;
            }

            if ((keys != null && keys.shiftKey.isPressed)
                || (mouse != null && mouse.rightButton.isPressed)
                || (pad != null && (pad.rightShoulder.isPressed || pad.leftTrigger.ReadValue() > TriggerHeld)))
            {
                buttons |= InputFrame.Brace;
            }

            if ((keys != null && keys.spaceKey.isPressed) || (pad != null && pad.buttonSouth.isPressed))
            {
                buttons |= InputFrame.Jump;
            }

            if ((keys != null && keys.gKey.isPressed) || (pad != null && pad.leftShoulder.isPressed))
            {
                buttons |= InputFrame.Grab;
            }

            return buttons;
        }
    }
}
