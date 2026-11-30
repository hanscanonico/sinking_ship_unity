using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The keys of play are the player's to choose (KeyBindings, the Godot game's
    /// test_key_bindings): a choice outlives the game, heads its action's keys in place of the
    /// game's first of its kind and leaves the other alternates and the pad's alone, swaps with
    /// an action shown with the key, never leaves a switch of view on a replay's key, and resets
    /// to the game's own; a file is kept only as far as the settings screen could have written
    /// it; and the key bound is the one LocalInputSource reads for the action.
    /// </summary>
    public class KeyBindingsTests
    {
        private string _path = "";

        [SetUp]
        public void MakePath()
        {
            _path = Path.Combine(Path.GetTempPath(), "sinking_ship_keys_" + System.Guid.NewGuid().ToString("N") + ".json");
            KeyBindings.Local = new KeyBindings();
        }

        [TearDown]
        public void RemovePath()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }

            KeyBindings.Local = new KeyBindings();
            Language.Reset();
        }

        [Test]
        public void BindingsRoundTripThroughAFile()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("jump", Typed(Key.J)));
            Assert.That(keys.Bind("shove", Click(MouseButton.Middle)));
            keys.Save(_path);

            KeyBindings back = KeyBindings.Read(_path);
            Assert.That(back, Is.Not.SameAs(keys));
            Assert.That(back.Chosen.Count, Is.EqualTo(2));
            Assert.That(back.Shown("jump"), Is.EqualTo(Typed(Key.J)));
            Assert.That(back.Shown("shove"), Is.EqualTo(Click(MouseButton.Middle)));
            Assert.That(back.Shown("brace"), Is.EqualTo(Typed(Key.LeftShift)), "unchosen");
            Assert.That(File.ReadAllText(_path), Is.EqualTo("{\"jump\": {\"key\": \"J\"}, \"shove\": {\"mouse\": \"Middle\"}}"));
        }

        [Test]
        public void GrabIsReboundLikeEveryKeyOfPlay()
        {
            Assert.That(KeyBindings.Actions, Does.Contain("grab"), "listed on the settings screen");
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Shown("grab"), Is.EqualTo(Typed(Key.G)), "G by default");
            Assert.That(keys.Bind("grab", Typed(Key.T)));
            Assert.That(keys.KeysOf("grab"), Is.EqualTo(new[] { Typed(Key.T) }), "T in G's place");
        }

        [Test]
        public void AChosenKeyTakesTheFirstOfItsKindsPlaceAndKeepsTheOthers()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("move_up", Typed(Key.Z)));
            Assert.That(keys.KeysOf("move_up"), Is.EqualTo(new[] { Typed(Key.Z), Typed(Key.UpArrow) }), "the chosen key in place of W, the arrow kept");
            Assert.That(keys.KeysOf("move_down").Count, Is.EqualTo(2), "an unchosen action keeps its keys");
            Assert.That(keys.Word("move_up"), Is.EqualTo("Z"));
        }

        [Test]
        public void AKeyAnotherActionShowsSwapsTheTwo()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("shove", Typed(Key.Space)));
            Assert.That(keys.Shown("shove"), Is.EqualTo(Typed(Key.Space)));
            Assert.That(keys.Shown("jump"), Is.EqualTo(Click(MouseButton.Left)), "jump takes shove's old click");
            Assert.That(keys.KeysOf("jump"), Has.No.Member(Typed(Key.Space)), "no key answers to two actions");
        }

        [Test]
        public void AKeyKeepsTheClickAndAClickKeepsTheKey()
        {
            KeyBindings keys = new KeyBindings();
            keys.Bind("shove", Typed(Key.H));
            keys.Bind("brace", Click(MouseButton.Middle));
            Assert.That(keys.KeysOf("shove"), Is.EqualTo(new[] { Typed(Key.H), Click(MouseButton.Left) }), "H in F's place, a click still shoves");
            Assert.That(keys.KeysOf("brace"), Is.EqualTo(new[] { Click(MouseButton.Middle), Typed(Key.LeftShift) }), "the middle button in the right's place");
            Assert.That(keys.Word("shove"), Is.EqualTo("H"));
        }

        [Test]
        public void AnAlternateAnotherActionIsGivenLeavesItWithoutASwap()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("jump", Typed(Key.UpArrow)));
            Assert.That(keys.Chosen.ContainsKey("move_up"), Is.False, "the arrow was not what forward showed");
            Assert.That(keys.KeysOf("move_up"), Is.EqualTo(new[] { Typed(Key.W) }), "W, the arrow gone to jump");

            Assert.That(keys.Bind("shove", Click(MouseButton.Right)));
            Assert.That(keys.KeysOf("brace"), Is.EqualTo(new[] { Typed(Key.LeftShift) }), "Shift, the right click gone to shove");
        }

        [Test]
        public void EitherShiftIsTheOneShift()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("jump", Typed(Key.RightShift)));
            Assert.That(keys.Shown("jump"), Is.EqualTo(Typed(Key.LeftShift)));
            Assert.That(keys.Shown("brace"), Is.EqualTo(Typed(Key.Space)), "brace swaps for the jump's Space");
        }

        /// <summary>An ESDF player's forward on E, or a brace on C, must not throw them out of the free camera once out.</summary>
        [Test]
        public void AKeyOfPlayNeverAnswersToASpectateActionToo()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("move_up", Typed(Key.E)));
            Assert.That(keys.Bind("brace", Typed(Key.C)));
            Assert.That(keys.KeysOf("spectate_next"), Has.No.Member(Typed(Key.E)));
            Assert.That(keys.Shown("spectate_next"), Is.EqualTo(Typed(Key.W)), "the next view took forward's W");
            Assert.That(keys.Shown("spectate_free"), Is.EqualTo(Typed(Key.LeftShift)), "the free camera took brace's Shift");
            Assert.That(Unsound(keys, "after"), Is.Empty);
        }

        [Test]
        public void TheSpectateKeysRebindAndSwapWithPlay()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("spectate_free", Typed(Key.G)));
            Assert.That(keys.Shown("grab"), Is.EqualTo(Typed(Key.C)), "grab takes C");
            Assert.That(keys.Bind("spectate_previous", Typed(Key.Z)));
            Assert.That(keys.Bind("spectate_follow", Typed(Key.X)));
            Assert.That(keys.KeysOf("spectate_follow"), Is.EqualTo(new[] { Typed(Key.X) }), "V no longer follows");
            Assert.That(keys.KeysOf("spectate_previous"), Is.EqualTo(new[] { Typed(Key.Z) }));
            Assert.That(keys.KeysOf("spectate_ghost"), Is.EqualTo(new[] { Typed(Key.B) }), "B into the ghost, as the Godot game's project has it");
            Assert.That(keys.Bind("spectate_ghost", Typed(Key.N)));
            Assert.That(keys.KeysOf("spectate_ghost"), Is.EqualTo(new[] { Typed(Key.N) }), "B no longer walks the ghost");
        }

        /// <summary>A replay hears its own keys and Escape before the switches of view: one left on a replay's key could never be used.</summary>
        [Test]
        public void ASwitchOfViewNeverTakesAReplaysKey()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("spectate_previous", Typed(Key.LeftArrow)), Is.False, "a step back");
            Assert.That(keys.Bind("spectate_next", Typed(Key.RightArrow)), Is.False, "a step on");
            Assert.That(keys.Bind("spectate_next", Typed(Key.Space)), Is.False, "the replay's pause");
            Assert.That(keys.Bind("spectate_free", Typed(Key.Minus)), Is.False, "the free camera's in replays");
            Assert.That(keys.Bind("spectate_follow", Typed(Key.Home)), Is.False, "and its follow");
            Assert.That(keys.Bind("spectate_ghost", Typed(Key.End)), Is.False, "nor the ghost's");
            Assert.That(keys.Bind("spectate_previous", Typed(Key.Escape)), Is.False, "Escape leaves the replay");
            Assert.That(keys.Chosen, Is.Empty, "nothing moved");
            Assert.That(keys.ClashesInReplays("spectate_previous", Typed(Key.LeftArrow)));
            Assert.That(keys.ClashesInReplays("spectate_previous", Typed(Key.Z)), Is.False);
        }

        /// <summary>Nor by the swap: the pause on E would hand the next view Escape, and a key of play on a replay's would hand it on.</summary>
        [Test]
        public void NoSwapLeavesASwitchOfViewOnAReplaysKey()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("pause", Typed(Key.E)), Is.False);
            Assert.That(keys.Bind("pause", Typed(Key.Q)), Is.False);
            Assert.That(keys.Bind("jump", Typed(Key.V)), Is.False, "the follow would take Space");
            Assert.That(keys.Chosen, Is.Empty, "nothing moved");

            Assert.That(keys.Bind("brace", Typed(Key.LeftArrow)), "a key of play may be a replay's");
            Assert.That(keys.Bind("brace", Typed(Key.Q)), Is.False, "but not hand it to the previous view");
            Assert.That(keys.Shown("spectate_previous"), Is.EqualTo(Typed(Key.Q)));
            Assert.That(keys.Bind("brace", Typed(Key.C)), Is.False, "nor to the free camera");
            Assert.That(keys.Shown("spectate_free"), Is.EqualTo(Typed(Key.C)));
        }

        /// <summary>No replay drags with the mouse: a switch of view may take a button of it.</summary>
        [Test]
        public void ASwitchOfViewMayTakeAMouseButton()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("spectate_next", Click(MouseButton.Middle)));
            Assert.That(keys.Shown("spectate_next"), Is.EqualTo(Click(MouseButton.Middle)));
        }

        [Test]
        public void AFileNeverPutsASwitchOfViewOnAReplaysKey()
        {
            File.WriteAllText(_path, "{\"spectate_next\": {\"key\": \"Escape\"}, \"spectate_previous\": {\"key\": \"Space\"}, \"spectate_free\": {\"key\": \"LeftArrow\"}}");
            KeyBindings back = KeyBindings.Read(_path);
            Assert.That(back.Chosen, Is.Empty, "none may take a replay's");
            Assert.That(Unsound(back, "the file"), Is.Empty);
        }

        /// <summary>Whatever is bound to whatever, from the game's keys or from a seeded jumble of them: no key answers to two actions, and no switch of view to a replay's key.</summary>
        [Test]
        public void NoBindBreaksTheKeysOfPlayOrOfReplays()
        {
            List<KeyInput> tried = new List<KeyInput>();
            foreach (Key key in new[]
            {
                Key.W, Key.A, Key.S, Key.D, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.Space, Key.P,
                Key.Escape, Key.E, Key.Q, Key.C, Key.V, Key.F, Key.R, Key.J, Key.Z, Key.LeftShift, Key.LeftCtrl, Key.Tab,
                Key.Comma, Key.Period, Key.Minus, Key.Equals, Key.LeftBracket, Key.Home, Key.End,
            })
            {
                tried.Add(Typed(key));
            }

            foreach (MouseButton button in new[] { MouseButton.Left, MouseButton.Right, MouseButton.Middle, MouseButton.Back })
            {
                tried.Add(Click(button));
            }

            KeyBindings jumbled = new KeyBindings();
            System.Random rng = new System.Random(257);
            for (int step = 0; step < 40; step++)
            {
                jumbled.Bind(KeyBindings.Actions[rng.Next(KeyBindings.Actions.Length)], tried[rng.Next(tried.Count)]);
            }

            Assert.That(jumbled.Chosen, Is.Not.Empty, "the jumble moved some");
            List<string> unsound = new List<string>();
            foreach (KeyBindings start in new[] { new KeyBindings(), jumbled })
            {
                unsound.AddRange(Unsound(start, "the start"));
                string saved = start.ToJson();
                foreach (string action in KeyBindings.Actions)
                {
                    foreach (KeyInput key in tried)
                    {
                        KeyBindings keys = KeyBindings.Parse(saved);
                        keys.Bind(action, key);
                        unsound.AddRange(Unsound(keys, action + " on " + key));
                    }
                }
            }

            Assert.That(unsound, Is.Empty);
        }

        [Test]
        public void OnlyKeysAndButtonsOfPlayBind()
        {
            KeyBindings keys = new KeyBindings();
            Assert.That(keys.Bind("jump", Typed(Key.None)), Is.False, "no key");
            Assert.That(keys.Bind("jump", Typed((Key)111)), Is.False, "the Input System's pseudo-key");
            Assert.That(keys.Bind("replay_pause", Typed(Key.P)), Is.False, "not an action of play");
            Assert.That(keys.Bind("spectate_ghost", Typed(Key.None)), Is.False, "the ghost's neither");
            Assert.That(keys.Chosen, Is.Empty);
        }

        [Test]
        public void TheHintsNameTheKeysAsRebound()
        {
            KeyBindings keys = new KeyBindings();
            keys.Bind("jump", Typed(Key.J));
            keys.Bind("move_up", Typed(Key.Z));
            keys.Bind("spectate_next", Typed(Key.R));
            KeyBindings.Local = keys;
            Assert.That(HudText.Controls(), Does.Contain("ZASD move"));
            Assert.That(HudText.Controls(), Does.Contain("J jump"));
            Assert.That(HudText.SwitchOnceOut(), Is.EqualTo("Q / R to switch once you are out"));
            Assert.That(HudText.Climb(), Is.EqualTo("Hold Z to climb"));
            Assert.That(LocalInputSource.ReplayHints(), Does.Contain("Q R seat"));
            keys.Bind("move_left", Typed(Key.LeftArrow));
            Assert.That(HudText.Controls(), Does.StartWith("Z Left S D move"), "a word that is no letter spaced");
        }

        [Test]
        public void ResetRestoresTheGamesKeys()
        {
            KeyBindings keys = new KeyBindings();
            keys.Bind("jump", Typed(Key.J));
            keys.Bind("brace", Typed(Key.C));
            keys.Reset();
            Assert.That(keys.Chosen, Is.Empty);
            foreach (string action in KeyBindings.Actions)
            {
                Assert.That(keys.KeysOf(action), Is.EqualTo(KeyBindings.DefaultsOf(action)), action);
            }
        }

        [Test]
        public void AMissingCorruptOrOversizedFileReadsAsTheDefaults()
        {
            Assert.That(KeyBindings.Read(_path).Chosen, Is.Empty, "nothing saved yet");

            File.WriteAllText(_path, "[gd_resource type=\"Resource\" format=3]\n[resource]\nscript = SubResource(\"1\")\n");
            Assert.That(KeyBindings.Read(_path).Chosen, Is.Empty, "no JSON");

            File.WriteAllText(
                _path,
                "{\"jump\": {\"pad\": \"A\"}, \"debug_nonsense\": {\"key\": \"K\"}, \"shove\": {\"key\": \"G\"},"
                + " \"brace\": {\"mouse\": \"Wheel\"}, \"pause\": {\"key\": 27}, \"move_up\": {\"key\": \"None\"},"
                + " \"move_down\": {\"key\": \"5\"}, \"move_left\": \"A\", \"move_right\": {\"key\": \"D\", \"mouse\": \"Left\"},"
                + " \"grab\": {\"key\": \"IMESelected\"}, \"spectate_free\": {\"key\": \"g\"}}");
            KeyBindings back = KeyBindings.Read(_path);
            Assert.That(back.Chosen.Keys, Is.EqualTo(new[] { "shove" }), "only a key or button of play is kept");
            Assert.That(back.Chosen["shove"], Is.EqualTo(Typed(Key.G)));

            File.WriteAllText(_path, "{\"jump\": {\"key\": \"J\"}, \"shove\": {\"key\": \"J\"}}");
            Assert.That(KeyBindings.Read(_path).Chosen.Keys, Is.EqualTo(new[] { "jump" }), "a key one entry holds is no other's");

            File.WriteAllText(_path, "{\"jump\": {\"key\": \"J\"}, \"jump\": {\"key\": \"K\"}}");
            Assert.That(KeyBindings.Read(_path).Chosen, Is.Empty, "a field named twice is no JSON the game wrote");

            File.WriteAllText(_path, "[1, 2]");
            Assert.That(KeyBindings.Read(_path).Chosen, Is.Empty, "not an object");

            File.WriteAllText(_path, "{\"jump\": {\"key\": \"J\"}}" + new string(' ', KeyBindings.MaxBytes));
            Assert.That(KeyBindings.Read(_path).Chosen, Is.Empty, "too long to be ours");
        }

        [Test]
        public void TheKeysPageNamesWhatItsRowsAreCalledInEachLanguage()
        {
            string dataRoot = Path.Combine(Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..")), "Data");
            Language.Use("fr", dataRoot);
            Assert.That(Language.T(KeyBindings.Titles["move_up"]), Is.EqualTo("Avancer"));
            Assert.That(Language.T("Press a key…"), Is.EqualTo("Appuyez sur une touche…"));
            Assert.That(new KeyBindings().Word("jump"), Is.EqualTo("Espace"));
            Assert.That(new KeyBindings().Word("pause"), Is.EqualTo("Échap"));
            Assert.That(KeyBindings.WordOf(Click(MouseButton.Middle)), Is.EqualTo("Clic molette"));
            Assert.That(KeyBindings.WordOf(Click(MouseButton.Back)), Is.EqualTo("Souris 8"));
        }

        /// <summary>LocalInputSource reads each action by the keys it answers to as bound: the new key drives it, the old one no longer does.</summary>
        [Test]
        public void TheBoundKeyDrivesItsActionAndTheOldOneNoLonger()
        {
            KeyBindings keys = new KeyBindings();
            keys.Bind("jump", Typed(Key.J));
            keys.Bind("move_up", Typed(Key.Z));
            keys.Bind("shove", Typed(Key.H));
            System.Func<KeyInput, bool> Holding(Key held) => input => input == Typed(held);
            Assert.That(LocalInputSource.Buttons(keys, Holding(Key.J), null), Is.EqualTo(InputFrame.Jump), "J jumps");
            Assert.That(LocalInputSource.Buttons(keys, Holding(Key.Space), null), Is.Zero, "Space no longer does");
            Assert.That(LocalInputSource.Buttons(keys, Holding(Key.H), null), Is.EqualTo(InputFrame.Shove));
            Assert.That(LocalInputSource.Buttons(keys, input => input == Click(MouseButton.Left), null), Is.EqualTo(InputFrame.Shove), "a click still shoves");
            Assert.That(LocalInputSource.Buttons(keys, Holding(Key.F), null), Is.Zero, "F no longer does");
            Assert.That(LocalInputSource.Stick(keys, Holding(Key.Z), UnityEngine.Vector2.zero).Y, Is.EqualTo(-1.0), "Z walks on");
            Assert.That(LocalInputSource.Stick(keys, Holding(Key.UpArrow), UnityEngine.Vector2.zero).Y, Is.EqualTo(-1.0), "and the arrow still");
            Assert.That(LocalInputSource.Stick(keys, Holding(Key.W), UnityEngine.Vector2.zero).Y, Is.Zero, "W no longer");
        }

        /// <summary>And on a keyboard the Input System has: a frame of the local seat holds the jump while J is down.</summary>
        [Test]
        public void AKeyboardsBoundKeyReachesTheFrame()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>("KeyBindingsTestKeyboard");
            try
            {
                keyboard.MakeCurrent();
                KeyBindings keys = new KeyBindings();
                keys.Bind("jump", Typed(Key.J));
                KeyBindings.Local = keys;
                LocalInputSource seat = new LocalInputSource(0, 0.0);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J));
                InputSystem.Update();
                Assert.That(LocalInputSource.IsHeld(Typed(Key.J)), "the Input System has J down");
                Assert.That(seat.NextFrame(1)!.Value.IsHeld(InputFrame.Jump), "J jumps");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                Assert.That(seat.NextFrame(2)!.Value.IsHeld(InputFrame.Jump), Is.False, "Space no longer does");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightShift));
                InputSystem.Update();
                Assert.That(seat.NextFrame(3)!.Value.IsHeld(InputFrame.Brace), "either shift braces");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>Each key of a set that answers to two actions, and each a switch of view holds that a replay hears first.</summary>
        private static List<string> Unsound(KeyBindings keys, string why)
        {
            List<string> found = new List<string>();
            List<KeyInput> held = new List<KeyInput>();
            IReadOnlyList<KeyInput> replays = KeyBindings.ReplayKeys();
            foreach (string action in KeyBindings.Actions)
            {
                foreach (KeyInput key in keys.KeysOf(action))
                {
                    if (held.Contains(key))
                    {
                        found.Add(why + ": " + key + " answers to two actions");
                    }

                    held.Add(key);
                    if (System.Array.IndexOf(KeyBindings.InReplays, action) >= 0 && new List<KeyInput>(replays).Contains(key))
                    {
                        found.Add(why + ": " + action + " holds the replay's " + key);
                    }
                }
            }

            return found;
        }

        private static KeyInput Typed(Key key) => KeyInput.Of(key);

        private static KeyInput Click(MouseButton button) => KeyInput.Click(button);
    }
}
