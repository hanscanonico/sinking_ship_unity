using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The menu the game opens on (the Godot game's MainMenu over its MenuBackdrop): the
    /// wordmark in her livery — cream over a boot-top red rule between brass lines — over its
    /// tagline, and a plate of choices: every ship of the fleet and every bot tier as tiles, each
    /// one click from any other (TilePicker), the seat counts the picked ship takes, survival,
    /// and folded under Custom match the seed, the fast clock, the
    /// bonuses and the time of day it is seen in (SkyClock, kept in the settings); Play
    /// plays them (MatchLoop.Play), Watch plays them with a bot in every seat. The next match
    /// is baked ahead on a pick only once it has stood Settles, so stepping through the fleet
    /// bakes and dresses only the ship stopped on.
    /// Behind it the match data's ship as MatchLoop holds her, MatchLoop.MenuSeconds into
    /// her sinking, seen from a camera drifting slowly about her quarter, framed to the right
    /// of the plate. Shown only while the loop is InMenu.
    ///
    /// Online opens the Online screen (OnlineMenu) where the plate stands; while a session
    /// holds a room the room shows there instead (RoomScreen), and once the session is over
    /// the Online screen again, saying why.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        /// <summary>The camera's bearing off her bow toward starboard, and its height over the sea, in degrees and metres.</summary>
        public const float BearingDeg = 118f;
        public const float Height = 3.5f;

        /// <summary>How far above her middle the camera aims, in metres.</summary>
        public const float AimUp = 2f;

        /// <summary>The drift: its sway either side, in degrees and metres of height, and how long one sway takes, in seconds.</summary>
        public const float DriftDeg = 9f;
        public const float DriftRise = 1.2f;
        public const float DriftSeconds = 70f;

        /// <summary>How long a ship or a tier stays picked before the next match is baked ahead on it, in seconds.</summary>
        public const float Settles = 0.25f;

        /// <summary>The share of the window's width the plate and its shade keep on the left, and how much of the rest she spans.</summary>
        public const float Panel = 0.40f;
        public const float Fill = 0.7f;

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private VisualElement? _root;
        private TilePicker? _ship;
        private DropdownField? _seats;
        private TilePicker? _tier;
        private float _pickedAt = float.NegativeInfinity;
        private Toggle? _survival;
        private TextField? _seed;
        private Toggle? _fast;
        private Toggle? _bonuses;
        private DropdownField? _time;
        private Button? _custom;
        private VisualElement? _customChoices;
        private Label? _problem;

        /// <summary>What the menu says while the match asked for has its sinking made (MatchLoop.Baking): the Godot game's words.</summary>
        public const string Working = "Her sinking is being worked out";

        private bool _bakingShown;
        private BakeHold? _hold;
        private ReplaysMenu? _replays;
        private OnlineMenu? _online;
        private RoomScreen? _room;
        private VisualElement? _plate;
        private UiWords? _words;
        private Fleet? _fleet;
        private readonly List<string> _shipNames = new List<string>();
        private readonly List<string> _tierNames = new List<string>();
        private Vec3 _middle;
        private double _length;

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("menu");
            if (!loop.InMenu || loop.Rules == null || loop.Sim == null)
            {
                _root.AddToClassList("hidden");
                enabled = false;
                return;
            }

            _words = new UiWords(_root);
            Language.Changed += Reword;
            _ship = new TilePicker(_root.Q<VisualElement>("fleet"));
            _seats = _root.Q<DropdownField>("seats");
            _tier = new TilePicker(_root.Q<VisualElement>("tiers"));
            _tier.Picked += Settle;
            _survival = _root.Q<Toggle>("survival");
            _seed = _root.Q<TextField>("seed");
            _fast = _root.Q<Toggle>("fast");
            _bonuses = _root.Q<Toggle>("bonuses");
            _time = _root.Q<DropdownField>("timeOfDay");
            _time.RegisterValueChangedCallback(_ => PickTime());
            _custom = _root.Q<Button>("custom");
            _customChoices = _root.Q<VisualElement>("customChoices");
            _problem = _root.Q<Label>("problem");
            _root.Q<Label>("version").text = MenuText.Version(Application.version);
            _root.Q<Button>("play").clicked += () => Play(false);
            _root.Q<Button>("watch").clicked += () => Play(true);
            _root.Q<Button>("quit").clicked += Quit;
            Button settings = _root.Q<Button>("settings");
            settings.clicked += () => FindAnyObjectByType<SettingsMenu>()?.Open(() =>
            {
                OfferTimes();
                settings.Focus();
            });

            // The credits stand where the menu's plate does, which steps aside for them.
            Button credits = _root.Q<Button>("credits");
            VisualElement plate = _root.Q<VisualElement>(className: "menu-plate");
            credits.clicked += () =>
            {
                CreditsMenu? shown = FindAnyObjectByType<CreditsMenu>();
                if (shown != null)
                {
                    plate.AddToClassList("hidden");
                    shown.Open(() =>
                    {
                        plate.RemoveFromClassList("hidden");
                        credits.Focus();
                    });
                }
            };
            // The replays stand where the menu's plate does too.
            Button replays = _root.Q<Button>("replaysOpen");
            ReplaysMenu listed = new ReplaysMenu(_root, loop, loop.Rules, new ReplayStore());
            _replays = listed;
            replays.clicked += () =>
            {
                plate.AddToClassList("hidden");
                listed.Open(() =>
                {
                    plate.RemoveFromClassList("hidden");
                    replays.Focus();
                });
            };
            _plate = plate;
            _hold = new BakeHold(_root);
            _room = new RoomScreen(_root);
            string dataRoot = loop.Rules.DataRoot;
            if (System.IO.File.Exists(System.IO.Path.Combine(dataRoot, ServerRules.RulesPath)))
            {
                _online = new OnlineMenu(_root, ServerRules.LoadDefault(dataRoot), loop.Rules, NetRules.LoadDefault(dataRoot), OnlineSettings.Path());
            }

            Button online = _root.Q<Button>("onlineOpen");
            online.SetEnabled(_online != null);
            online.clicked += () => OpenOnline("", "");
            _custom.clicked += () => ShowCustom(_customChoices.ClassListContains("hidden"));
            _ship.Picked += () =>
            {
                OfferSeats(PickedSeats());
                Settle();
            };
            _seed.RegisterValueChangedCallback(typed =>
            {
                string kept = MenuText.SeedTyped(typed.newValue);
                if (kept != typed.newValue)
                {
                    _seed.SetValueWithoutNotify(kept);
                }
            });

            Offer(loop.Rules, loop.Sim.Config);
            Frame(loop.Sim.Config.Ship);
            _root.RemoveFromClassList("hidden");
            _root.Q<Button>("play").Focus();
            if (OnlineMenu.Launch != null && _online != null)
            {
                OnlineLink launched = OnlineMenu.Launch;
                OnlineMenu.Launch = null;
                OpenOnline("", "");
                _online.TakeLink(launched);
            }
        }

        /// <summary>The Online screen where the plate stands, saying a note and offering a room to rejoin; Back brings the plate again.</summary>
        private void OpenOnline(string note, string rejoin)
        {
            if (_online == null || _plate == null)
            {
                return;
            }

            _room?.Hide();
            _plate.AddToClassList("hidden");
            _online.Open(
                () =>
                {
                    _plate.RemoveFromClassList("hidden");
                    _root?.Q<Button>("onlineOpen").Focus();
                },
                note,
                rejoin);
        }

        /// <summary>The session's state where the plate stands: its room, its connecting, or its end and why.</summary>
        private void ShowSession()
        {
            OnlineSession? session = OnlineSession.Current;
            if (_online == null || _room == null || _plate == null)
            {
                return;
            }

            if (session == null)
            {
                if (_room.Up)
                {
                    _room.Hide();
                    OpenOnline("", "");
                }

                if (_online.Up && LocalInputSource.BackPressed() && !_online.DropSlot())
                {
                    _online.Close();
                }

                return;
            }

            if (session.Ended)
            {
                string note = session.EndNote;
                string rejoin = session.Rejoin;
                OnlineSession.Forget();
                OpenOnline(note, rejoin);
                return;
            }

            _plate.AddToClassList("hidden");
            if (session.Roster != null)
            {
                _online.Hide();
                _room.Show(session, OnlineMenu.Now());
                if (LocalInputSource.BackPressed())
                {
                    session.Leave();
                }

                return;
            }

            if (!_online.Up)
            {
                _online.ShowConnecting();
            }
        }

        private void OnDisable()
        {
            Language.Changed -= Reword;
        }

        /// <summary>Everything the menu says, said again in the language now in use, each choice kept.</summary>
        private void Reword()
        {
            if (_words == null || _ship == null || _tier == null || _customChoices == null)
            {
                return;
            }

            _words.Reword();
            ShowCustom(!_customChoices.ClassListContains("hidden"));
            _ship.Reword();
            _tier.Reword();
            OfferTimes();
            _replays?.Reword();
            _online?.Reword();
        }

        /// <summary>Offers the fleet's ships, the tiers and the rest, each chosen as the loop's choices have it.</summary>
        private void Offer(MatchRules rules, MatchConfig config)
        {
            MatchChoices full = loop.Choices.Filled(rules);
            _fleet = new Fleet(config.DataRoot);
            _shipNames.Clear();
            _shipNames.AddRange(_fleet.Names());
            _ship!.Offer(_shipNames, Math.Max(0, _shipNames.IndexOf(full.Ship)));
            OfferSeats(full.Seats);

            _tierNames.Clear();
            _tierNames.AddRange(BotProfile.Tiers(config.DataRoot));
            _tier!.Offer(_tierNames, Math.Max(0, _tierNames.IndexOf(full.BotTier)));

            _survival!.value = full.Goal == MatchChoices.Survival;
            _seed!.value = MenuText.SeedTyped(full.SeedText);
            _fast!.value = full.Fast;
            _bonuses!.value = full.Bonuses;
            OfferTimes();
            ShowCustom(full.SeedText.Trim().Length != 0 || full.Fast != MatchChoices.PlayersFast || !full.Bonuses || _time!.index != 0);
        }

        /// <summary>The times of day, the one matches are seen in now chosen (SkyClock).</summary>
        private void OfferTimes()
        {
            SkyClock? clock = FindAnyObjectByType<SkyClock>();
            TimeOfDay now = clock != null ? clock.Now : Dusk.Parse(GameSettings.Current.timeOfDay) ?? TimeOfDay.Afternoon;
            _time!.choices = new List<string>(Array.ConvertAll(Dusk.Names, name => Language.T(name)));
            _time.SetValueWithoutNotify(_time.choices[(int)now]);
        }

        /// <summary>The time of day picked: the light changes behind the menu, and the settings keep it.</summary>
        private void PickTime()
        {
            SkyClock.Picked((TimeOfDay)Math.Max(0, _time!.index));
            try
            {
                GameSettings.Current.Save(GameSettings.Path());
            }
            catch (System.IO.IOException failed)
            {
                Debug.LogWarning("settings: not saved: " + failed.Message);
            }
        }

        /// <summary>The seat counts the picked ship takes, a count chosen as near as she takes it.</summary>
        private void OfferSeats(int seats)
        {
            ShipLayout? layout = _fleet!.Layout(PickedShip());
            if (layout == null)
            {
                return;
            }

            List<int> counts = MenuText.SeatCounts(layout.MinSeats, layout.MaxSeats);
            _seats!.choices = counts.ConvertAll(count => count.ToString());
            _seats.index = counts.IndexOf(layout.SeatsNear(seats));
        }

        private string PickedShip()
        {
            return _ship!.Value;
        }

        /// <summary>A pick made now: the next match is baked ahead on the choices once they have stood Settles.</summary>
        private void Settle()
        {
            _pickedAt = Time.unscaledTime;
        }

        private int PickedSeats()
        {
            return int.TryParse(_seats!.value, out int seats) ? seats : 0;
        }

        private void ShowCustom(bool open)
        {
            _customChoices!.EnableInClassList("hidden", !open);
            _custom!.text = MenuText.Fold(open);
        }

        /// <summary>The choices as they stand, played — or only watched — or what is wrong with them shown.</summary>
        private void Play(bool watched)
        {
            MatchChoices picked = Picked(watched);
            List<string> problems = picked.Problems(loop.Rules!);
            if (problems.Count != 0)
            {
                _problem!.text = string.Join("\n", problems);
                _problem.RemoveFromClassList("hidden");
                return;
            }

            loop.Play(picked);
        }

        /// <summary>The choices as the menu has them.</summary>
        private MatchChoices Picked(bool watched)
        {
            return new MatchChoices
            {
                Ship = PickedShip(),
                Seats = PickedSeats(),
                BotTier = _tier!.Value,
                SeedText = _seed!.value,
                Fast = _fast!.value,
                Bonuses = _bonuses!.value,
                Goal = _survival!.value ? MatchChoices.Survival : MatchChoices.LastStanding,
                Watch = watched,
            };
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Her middle in her own space and her length, from the floors her data has.</summary>
        private void Frame(ShipLayout ship)
        {
            double aft = double.MaxValue;
            double fore = double.MinValue;
            double top = 0.0;
            foreach (ShipPlatform platform in ship.Platforms)
            {
                aft = Math.Min(aft, platform.Area.Position.X);
                fore = Math.Max(fore, platform.Area.End.X);
                top = Math.Max(top, platform.Height);
            }

            _length = Math.Max(10.0, fore - aft);
            _middle = new Vec3((aft + fore) * 0.5, top * 0.5, 0.0);
        }

        /// <summary>The camera, drifting about her quarter: set before the view draws (MatchView reads its station late).</summary>
        private void Update()
        {
            if (_root != null && loop.Baking != _bakingShown)
            {
                _bakingShown = loop.Baking;
                _root.Q<Button>("play").SetEnabled(!_bakingShown);
                _root.Q<Button>("watch").SetEnabled(!_bakingShown);
                _problem!.text = _bakingShown ? Language.T(Working) : string.Empty;
                _problem.EnableInClassList("working", _bakingShown);
                _problem.EnableInClassList("hidden", !_bakingShown);
            }

            // The next match's sinking baked as the choices stand, once a pick has settled; once Play waits on it, the held countdown.
            if (_plate != null && !_bakingShown && !_plate.ClassListContains("hidden") && Time.unscaledTime - _pickedAt >= Settles)
            {
                loop.AimNext(Picked(false));
            }

            if (_hold != null && _plate != null)
            {
                bool wasShown = _hold.Shown;
                _hold.Show(loop.Rules?.Countdown ?? 0.0, loop.BakeWaited, loop.BakeProgress);
                if (_hold.Shown != wasShown)
                {
                    _plate.EnableInClassList("hidden", _hold.Shown);
                }
            }

            if (_replays != null && _replays.Up && LocalInputSource.BackPressed())
            {
                _replays.Close();
            }

            ShowSession();

            MatchSim? sim = loop.Sim;
            Camera? camera = Camera.main;
            if (sim == null || camera == null)
            {
                return;
            }

            float sway = Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / DriftSeconds);
            float bearing = (BearingDeg + (DriftDeg * sway)) * Mathf.Deg2Rad;
            float height = Height + (DriftRise * sway);

            // She is framed in the room right of the plate: far enough off for her drawn length to span Fill of it.
            float halfWide = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * camera.aspect;
            float room = (1f - Panel) * Fill;
            double distance = _length * 0.5 * Math.Abs(Math.Sin(bearing)) / (room * halfWide) + (_length * 0.25);

            ShipPose pose = sim.Schedule.PoseAt(loop.Tick());
            Vec3 middle = pose.Transform * _middle;
            Vec3 eye = new Vec3(middle.X + (distance * Math.Cos(bearing)), height, middle.Z + (distance * Math.Sin(bearing)));
            Vec3 toward = new Vec3(middle.X - eye.X, middle.Y + AimUp - eye.Y, middle.Z - eye.Z);
            double flat = Math.Sqrt((toward.X * toward.X) + (toward.Z * toward.Z));

            // Looking left of her by as much as puts her in the middle of the room right of the plate.
            double right = Panel + ((1.0 - Panel) * 0.5);
            double aside = Math.Atan(((right * 2.0) - 1.0) * halfWide);
            view.Station = new Vec3(eye.X, eye.Y - MatchView.EyeHeight, eye.Z);
            view.StationInWorld = true;
            view.StationYaw = Math.Atan2(toward.Z, toward.X) - aside;
            view.StationPitch = Math.Atan2(toward.Y, flat);
        }
    }
}
