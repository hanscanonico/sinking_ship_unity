using System;
using System.Collections.Generic;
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
    /// with its bindings — the keyboard's and the mouse's as the player chose them
    /// (KeyBindings.Local), a pad's its own: WASD or the arrows walk, Space jumps, F or the
    /// left button shoves, Shift or the right button braces, G grabs, Escape pauses; and what
    /// is pressed rather than held — Q / E or the d-pad to switch eyes once out, C or North
    /// into the free camera and V or the right stick to have it follow, B or the left stick into
    /// the ghost (GhostWalk, whose look and frames are a LocalInputSource of its own), the wheel to bring the
    /// observer in, R or Start to play again and Q to quit on the results — asked of it by the
    /// view and the results (CyclePressed, AgainPressed, QuitPressed).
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
            Gamepad pad = Gamepad.current;
            if (Pressed("spectate_previous") || (pad != null && pad.dpad.left.wasPressedThisFrame))
            {
                return -1;
            }

            if (Pressed("spectate_next") || (pad != null && pad.dpad.right.wasPressedThisFrame))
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

        /// <summary>The pause's key (Escape unless rebound), or a pad's Start, pressed this frame: the match's pause, or out of it.</summary>
        public static bool PausePressed()
        {
            return Pressed("pause") || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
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
        /// language in use, the switches of view as bound (KeyBindings.Local): "Space pause  ·  ← → a tick  ·  − + speed  ·  Home End start, end  ·  Q E seat  ·  Esc menu".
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
                Hint(KeyBindings.Local.Word("spectate_previous") + " " + KeyBindings.Local.Word("spectate_next"), "seat"),
                Hint(Language.Key("Esc"), "menu"));
        }

        /// <summary>
        /// The keys a replay hears and what each does: Escape leaves, Space pauses, the arrows
        /// (or comma and period) step a tick back or on, minus and plus change the speed, Home
        /// and End go to the start and the end. They are heard before the switches of view,
        /// which may not take one (KeyBindings.InReplays).
        /// </summary>
        public static readonly IReadOnlyList<(Key Key, ReplayKey Does)> ReplayKeys = new[]
        {
            (Key.Escape, ReplayKey.Leave),
            (Key.Space, ReplayKey.Pause),
            (Key.LeftArrow, ReplayKey.StepBack),
            (Key.Comma, ReplayKey.StepBack),
            (Key.RightArrow, ReplayKey.StepOn),
            (Key.Period, ReplayKey.StepOn),
            (Key.Minus, ReplayKey.Slower),
            (Key.NumpadMinus, ReplayKey.Slower),
            (Key.Equals, ReplayKey.Faster),
            (Key.NumpadPlus, ReplayKey.Faster),
            (Key.Home, ReplayKey.ToStart),
            (Key.End, ReplayKey.ToEnd),
        };

        /// <summary>
        /// The replay's key pressed this frame (ReplayKeys), or a pad's: East or Start leaves,
        /// South pauses, the shoulders step a tick back or on, the d-pad down and up change the speed.
        /// </summary>
        public static ReplayKey ReplayPressed()
        {
            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool Pad(Func<Gamepad, ButtonControl> button) => pad != null && button(pad).wasPressedThisFrame;
            if (Pad(p => p.buttonEast) || Pad(p => p.startButton))
            {
                return ReplayKey.Leave;
            }

            if (keys != null)
            {
                foreach ((Key key, ReplayKey does) in ReplayKeys)
                {
                    if (keys[key].wasPressedThisFrame)
                    {
                        return does;
                    }
                }
            }

            if (Pad(p => p.buttonSouth))
            {
                return ReplayKey.Pause;
            }

            if (Pad(p => p.leftShoulder))
            {
                return ReplayKey.StepBack;
            }

            if (Pad(p => p.rightShoulder))
            {
                return ReplayKey.StepOn;
            }

            if (Pad(p => p.dpad.down))
            {
                return ReplayKey.Slower;
            }

            return Pad(p => p.dpad.up) ? ReplayKey.Faster : ReplayKey.None;
        }

        /// <summary>Q pressed this frame: the results' quit.</summary>
        public static bool QuitPressed()
        {
            return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
        }

        /// <summary>C (unless rebound), or a pad's North button, pressed this frame: into the free camera, or back to the eyes (ViewCameras).</summary>
        public static bool FreePressed()
        {
            return Pressed("spectate_free") || (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
        }

        /// <summary>V (unless rebound), or a pad's right stick pressed in, pressed this frame: the free camera follows the seat watched, or lets go.</summary>
        public static bool FollowPressed()
        {
            return Pressed("spectate_follow") || (Gamepad.current != null && Gamepad.current.rightStickButton.wasPressedThisFrame);
        }

        /// <summary>B (unless rebound), or a pad's left stick pressed in, pressed this frame: into the ghost, or back to the eyes (ViewCameras.ToggleGhost).</summary>
        public static bool GhostPressed()
        {
            return Pressed("spectate_ghost") || (Gamepad.current != null && Gamepad.current.leftStickButton.wasPressedThisFrame);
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
            Gamepad pad = Gamepad.current;
            return Stick(KeyBindings.Local, IsHeld, pad != null ? pad.leftStick.ReadValue() : UnityEngine.Vector2.zero);
        }

        /// <summary>
        /// The move from the keys each of its ways answers to (KeyBindings.KeysOf), each held as
        /// held says, and a pad's left stick: x right, y down, no longer than one.
        /// </summary>
        public static Vec2 Stick(KeyBindings bindings, Func<KeyInput, bool> held, UnityEngine.Vector2 stick)
        {
            double x = (Holding(bindings, "move_right", held) ? 1.0 : 0.0) - (Holding(bindings, "move_left", held) ? 1.0 : 0.0);
            double y = (Holding(bindings, "move_down", held) ? 1.0 : 0.0) - (Holding(bindings, "move_up", held) ? 1.0 : 0.0);
            return new Vec2(x + stick.x, y - stick.y).LimitLength(1.0);
        }

        private static int Buttons()
        {
            return Buttons(KeyBindings.Local, IsHeld, Gamepad.current);
        }

        /// <summary>
        /// The buttons held, as a frame carries them: the keys and mouse buttons each action
        /// answers to (KeyBindings.KeysOf), held as held says, or the pad's own button for it.
        /// </summary>
        public static int Buttons(KeyBindings bindings, Func<KeyInput, bool> held, Gamepad? pad)
        {
            int buttons = 0;
            if (Holding(bindings, "shove", held)
                || (pad != null && (pad.buttonWest.isPressed || pad.rightTrigger.ReadValue() > TriggerHeld)))
            {
                buttons |= InputFrame.Shove;
            }

            if (Holding(bindings, "brace", held)
                || (pad != null && (pad.rightShoulder.isPressed || pad.leftTrigger.ReadValue() > TriggerHeld)))
            {
                buttons |= InputFrame.Brace;
            }

            if (Holding(bindings, "jump", held) || (pad != null && pad.buttonSouth.isPressed))
            {
                buttons |= InputFrame.Jump;
            }

            if (Holding(bindings, "grab", held) || (pad != null && pad.leftShoulder.isPressed))
            {
                buttons |= InputFrame.Grab;
            }

            return buttons;
        }

        /// <summary>Whether a key or mouse button is held now on the keyboard and mouse in use: either of a pair of shifts for the pair's one.</summary>
        public static bool IsHeld(KeyInput input)
        {
            ButtonControl? control = Control(input);
            ButtonControl? pair = Pair(input);
            return (control != null && control.isPressed) || (pair != null && pair.isPressed);
        }

        /// <summary>Whether a key or mouse button went down this frame: either of a pair for the pair's one.</summary>
        public static bool WentDown(KeyInput input)
        {
            ButtonControl? control = Control(input);
            ButtonControl? pair = Pair(input);
            return (control != null && control.wasPressedThisFrame) || (pair != null && pair.wasPressedThisFrame);
        }

        /// <summary>The key that went down this frame and could be bound, if any: the settings screen's next key (SettingsMenu).</summary>
        public static KeyInput? KeyWentDown()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null)
            {
                return null;
            }

            foreach (KeyControl key in keys.allKeys)
            {
                if (key.wasPressedThisFrame && KeyInput.Bindable(key.keyCode))
                {
                    return KeyInput.Of(key.keyCode);
                }
            }

            return null;
        }

        /// <summary>Whether a key or mouse button an action answers to went down this frame (KeyBindings.Local).</summary>
        private static bool Pressed(string action)
        {
            foreach (KeyInput key in KeyBindings.Local.KeysOf(action))
            {
                if (WentDown(key))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any key or mouse button an action answers to is held, as held says.</summary>
        private static bool Holding(KeyBindings bindings, string action, Func<KeyInput, bool> held)
        {
            foreach (KeyInput key in bindings.KeysOf(action))
            {
                if (held(key))
                {
                    return true;
                }
            }

            return false;
        }

        private static ButtonControl? Control(KeyInput input)
        {
            if (!input.IsMouse)
            {
                return Keyboard.current?[input.Key];
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return null;
            }

            return input.Button switch
            {
                UnityEngine.InputSystem.LowLevel.MouseButton.Left => mouse.leftButton,
                UnityEngine.InputSystem.LowLevel.MouseButton.Right => mouse.rightButton,
                UnityEngine.InputSystem.LowLevel.MouseButton.Middle => mouse.middleButton,
                UnityEngine.InputSystem.LowLevel.MouseButton.Forward => mouse.forwardButton,
                _ => mouse.backButton,
            };
        }

        /// <summary>The right of a pair of shifts, ctrls, alts or metas a binding names by the left, or none.</summary>
        private static ButtonControl? Pair(KeyInput input)
        {
            Keyboard keys = Keyboard.current;
            if (input.IsMouse || keys == null)
            {
                return null;
            }

            return input.Key switch
            {
                Key.LeftShift => keys[Key.RightShift],
                Key.LeftCtrl => keys[Key.RightCtrl],
                Key.LeftAlt => keys[Key.RightAlt],
                Key.LeftMeta => keys[Key.RightMeta],
                _ => null,
            };
        }
    }
}
