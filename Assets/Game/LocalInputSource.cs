using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;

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
    /// view and the results (CyclePressed, AgainPressed, QuitPressed). A pad's controls for
    /// each action are PadOf's, which the hints read too (InputPrompts); and it notices, after
    /// every update of the Input System, which device was used last (InputPrompts.Use).
    /// </summary>
    public sealed class LocalInputSource : InputSource
    {
        public const double PitchLimit = 80.0 * Math.PI / 180.0;
        public const double MouseRadiansPerPixel = 0.12 * Math.PI / 180.0;
        public const double StickRadiansPerSecond = 180.0 * Math.PI / 180.0;

        /// <summary>A trigger pulled this far is held.</summary>
        public const float TriggerHeld = 0.5f;

        /// <summary>
        /// A pad's controls for each action, the first the one the hints name (InputPrompts):
        /// the left stick moves and the right looks, South jumps, West or the right trigger
        /// shoves, the right shoulder or the left trigger braces, the left shoulder grabs, Start
        /// pauses and plays again, East backs out; once out the d-pad's left and right switch
        /// eyes, North flies the free camera, the right stick pressed has it follow and the left
        /// stick pressed walks the ghost.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, PadButton[]> PadOf = new Dictionary<string, PadButton[]>
        {
            ["move_up"] = new[] { PadButton.LeftStick },
            ["move_down"] = new[] { PadButton.LeftStick },
            ["move_left"] = new[] { PadButton.LeftStick },
            ["move_right"] = new[] { PadButton.LeftStick },
            ["look"] = new[] { PadButton.RightStick },
            ["jump"] = new[] { PadButton.South },
            ["shove"] = new[] { PadButton.West, PadButton.RightTrigger },
            ["brace"] = new[] { PadButton.RightShoulder, PadButton.LeftTrigger },
            ["grab"] = new[] { PadButton.LeftShoulder },
            ["pause"] = new[] { PadButton.Start },
            ["restart"] = new[] { PadButton.Start },
            ["back"] = new[] { PadButton.East },
            ["spectate_previous"] = new[] { PadButton.DpadLeft },
            ["spectate_next"] = new[] { PadButton.DpadRight },
            ["spectate_free"] = new[] { PadButton.North },
            ["spectate_follow"] = new[] { PadButton.RightStickPress },
            ["spectate_ghost"] = new[] { PadButton.LeftStickPress },
        };

        /// <summary>
        /// A pad's controls in a replay and what each does, in the order they are heard: East or
        /// Start leaves — before any key —, South pauses, the shoulders step a tick back or on,
        /// the d-pad's down and up change the speed.
        /// </summary>
        public static readonly IReadOnlyList<(PadButton Button, ReplayKey Does)> ReplayPads = new[]
        {
            (PadButton.East, ReplayKey.Leave),
            (PadButton.Start, ReplayKey.Leave),
            (PadButton.South, ReplayKey.Pause),
            (PadButton.LeftShoulder, ReplayKey.StepBack),
            (PadButton.RightShoulder, ReplayKey.StepOn),
            (PadButton.DpadDown, ReplayKey.Slower),
            (PadButton.DpadUp, ReplayKey.Faster),
        };

        /// <summary>
        /// Q or E, or a pad's d-pad left or right, pressed this frame: the seat before or after
        /// the one looked through (SpectateOrder.Cycle), -1 or 1; 0 for none.
        /// </summary>
        public static int CyclePressed()
        {
            if (Pressed("spectate_previous"))
            {
                return -1;
            }

            if (Pressed("spectate_next"))
            {
                return 1;
            }

            return 0;
        }

        /// <summary>R, or a pad's Start, pressed this frame: the results' play again.</summary>
        public static bool AgainPressed()
        {
            return (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) || PadPressed("restart");
        }

        /// <summary>The pause's key (Escape unless rebound), or a pad's Start, pressed this frame: the match's pause, or out of it.</summary>
        public static bool PausePressed()
        {
            return Pressed("pause");
        }

        /// <summary>Escape, or a pad's East button, pressed this frame: back out of a screen.</summary>
        public static bool BackPressed()
        {
            return (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || PadPressed("back");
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

        /// <summary>The replay's hint line on the device last used (InputPrompts).</summary>
        public static string ReplayHints() => ReplayHints(InputPrompts.Pad, InputPrompts.Family);

        /// <summary>
        /// The words for the replay's keys, in the order its hint line reads (MatchHud), in the
        /// language in use, the switches of view as bound (KeyBindings.Local): "Space pause  ·  ← → a tick  ·  − + speed  ·  Home End start, end  ·  Q E seat  ·  Esc menu";
        /// or a pad's own (ReplayPads, PadOf): "A pause  ·  LB RB a tick  ·  d-pad down d-pad up speed  ·  d-pad left d-pad right seat  ·  B menu".
        /// </summary>
        public static string ReplayHints(bool pad, PadFamily family)
        {
            static string Hint(string keys, string action) => keys + " " + Language.T(action);
            if (pad)
            {
                string Word(PadButton button) => InputPrompts.PadWord(button, family);
                return string.Join(
                    "  ·  ",
                    Hint(Word(PadButton.South), "pause"),
                    Hint(Word(PadButton.LeftShoulder) + " " + Word(PadButton.RightShoulder), "a tick"),
                    Hint(Word(PadButton.DpadDown) + " " + Word(PadButton.DpadUp), "speed"),
                    Hint(Word(PadButton.DpadLeft) + " " + Word(PadButton.DpadRight), "seat"),
                    Hint(Word(PadButton.East), "menu"));
            }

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
            foreach ((PadButton button, ReplayKey does) in ReplayPads)
            {
                if (does == ReplayKey.Leave && pad != null && PadControl(pad, button)!.wasPressedThisFrame)
                {
                    return does;
                }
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

            foreach ((PadButton button, ReplayKey does) in ReplayPads)
            {
                if (does != ReplayKey.Leave && pad != null && PadControl(pad, button)!.wasPressedThisFrame)
                {
                    return does;
                }
            }

            return ReplayKey.None;
        }

        /// <summary>Q pressed this frame: the results' quit.</summary>
        public static bool QuitPressed()
        {
            return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
        }

        /// <summary>C (unless rebound), or a pad's North button, pressed this frame: into the free camera, or back to the eyes (ViewCameras).</summary>
        public static bool FreePressed()
        {
            return Pressed("spectate_free");
        }

        /// <summary>V (unless rebound), or a pad's right stick pressed in, pressed this frame: the free camera follows the seat watched, or lets go.</summary>
        public static bool FollowPressed()
        {
            return Pressed("spectate_follow");
        }

        /// <summary>B (unless rebound), or a pad's left stick pressed in, pressed this frame: into the ghost, or back to the eyes (ViewCameras.ToggleGhost).</summary>
        public static bool GhostPressed()
        {
            return Pressed("spectate_ghost");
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
            if (Holding(bindings, "shove", held) || PadHolding(pad, "shove"))
            {
                buttons |= InputFrame.Shove;
            }

            if (Holding(bindings, "brace", held) || PadHolding(pad, "brace"))
            {
                buttons |= InputFrame.Brace;
            }

            if (Holding(bindings, "jump", held) || PadHolding(pad, "jump"))
            {
                buttons |= InputFrame.Jump;
            }

            if (Holding(bindings, "grab", held) || PadHolding(pad, "grab"))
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

        /// <summary>Whether a key or mouse button an action answers to (KeyBindings.Local), or its pad's control (PadOf), went down this frame.</summary>
        private static bool Pressed(string action)
        {
            foreach (KeyInput key in KeyBindings.Local.KeysOf(action))
            {
                if (WentDown(key))
                {
                    return true;
                }
            }

            return PadPressed(action);
        }

        /// <summary>Whether a control of the pad in use for an action (PadOf) went down this frame.</summary>
        private static bool PadPressed(string action)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null || !PadOf.TryGetValue(action, out PadButton[] buttons))
            {
                return false;
            }

            foreach (PadButton button in buttons)
            {
                ButtonControl? control = PadControl(pad, button);
                if (control != null && control.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a control of a pad for an action (PadOf) is held: a trigger pulled past TriggerHeld.</summary>
        private static bool PadHolding(Gamepad? pad, string action)
        {
            if (pad == null || !PadOf.TryGetValue(action, out PadButton[] buttons))
            {
                return false;
            }

            foreach (PadButton button in buttons)
            {
                ButtonControl? control = PadControl(pad, button);
                bool trigger = button == PadButton.LeftTrigger || button == PadButton.RightTrigger;
                if (control != null && (trigger ? control.ReadValue() > TriggerHeld : control.isPressed))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A pad's control for one of its buttons; none for a stick pushed, which is no button.</summary>
        public static ButtonControl? PadControl(Gamepad pad, PadButton button)
        {
            return button switch
            {
                PadButton.South => pad.buttonSouth,
                PadButton.East => pad.buttonEast,
                PadButton.West => pad.buttonWest,
                PadButton.North => pad.buttonNorth,
                PadButton.LeftShoulder => pad.leftShoulder,
                PadButton.RightShoulder => pad.rightShoulder,
                PadButton.LeftTrigger => pad.leftTrigger,
                PadButton.RightTrigger => pad.rightTrigger,
                PadButton.Start => pad.startButton,
                PadButton.Select => pad.selectButton,
                PadButton.LeftStickPress => pad.leftStickButton,
                PadButton.RightStickPress => pad.rightStickButton,
                PadButton.DpadUp => pad.dpad.up,
                PadButton.DpadDown => pad.dpad.down,
                PadButton.DpadLeft => pad.dpad.left,
                PadButton.DpadRight => pad.dpad.right,
                _ => null,
            };
        }

        /// <summary>Has the device last used noticed after every update of the Input System, from the first scene on.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void NoticeDevices()
        {
            InputSystem.onAfterUpdate -= NoticeDevice;
            InputSystem.onAfterUpdate += NoticeDevice;
        }

        /// <summary>
        /// The device used this update, if any, as the last used (InputPrompts.Next): a pad's
        /// button or a stick past drift; a key, a click, the wheel or the mouse moved past drift.
        /// </summary>
        private static void NoticeDevice()
        {
            if (InputState.currentUpdateType == InputUpdateType.Editor)
            {
                return;
            }

            Gamepad pad = Gamepad.current;
            bool padPressed = false;
            double stick = 0.0;
            if (pad != null)
            {
                foreach (PadButton button in (PadButton[])Enum.GetValues(typeof(PadButton)))
                {
                    ButtonControl? control = PadControl(pad, button);
                    padPressed |= control != null && control.wasPressedThisFrame;
                }

                stick = Math.Max(pad.leftStick.ReadValue().magnitude, pad.rightStick.ReadValue().magnitude);
            }

            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool keyPressed = keys != null && keys.anyKey.wasPressedThisFrame;
            double moved = 0.0;
            if (mouse != null)
            {
                keyPressed |= mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame
                    || mouse.middleButton.wasPressedThisFrame || mouse.scroll.ReadValue().y != 0f;
                moved = mouse.delta.ReadValue().magnitude;
            }

            bool used = InputPrompts.Next(InputPrompts.Pad, padPressed, stick, keyPressed, moved);
            InputPrompts.Use(used, pad is DualShockGamepad ? PadFamily.PlayStation : PadFamily.Xbox);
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
