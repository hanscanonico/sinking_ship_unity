using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// The HUD over the match (the Godot game's Hud and FirstPersonHud): seats left and the
    /// match clock along the top, the sinking's phase under the clock as it begins, and two
    /// dials top right — her heel seen from astern and her trim from starboard, warning past
    /// the grip angle —; the countdown with what the match is played for and the keys while
    /// play begins; from a seat's eyes a crosshair, lit while a shove now would land, a chip
    /// over it for each telegraph running — a lurch, a deck giving way — and bottom left how
    /// high the seat stands over the sea, its stamina and its warmth; and along the bottom,
    /// once the local seat is out, how it went and whose eyes the view is in. It reads the
    /// latest snapshot and the schedule's pose and nothing live (D5), says what HudText and
    /// DialText have it say, and is hidden over a capture's station — a shot is of her, not
    /// of the HUD — and once the match has ended.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(50)]
    public sealed class MatchHud : MonoBehaviour
    {
        /// <summary>How long the phase's name stays up once it begins, in seconds.</summary>
        public const double BannerSeconds = 4.0;

        /// <summary>How many ticks the chips stand on, and then off.</summary>
        public const int BlinkTicks = 6;

        /// <summary>Under so much of a full meter, warmth reads as freezing.</summary>
        public const double ColdLow = 0.35;

        /// <summary>Under so many metres over the sea, the height readout warns.</summary>
        public const double LowOverSea = 1.0;

        private static readonly Color Ink = new Color(0.06f, 0.09f, 0.13f, 0.9f);
        private static readonly Color Text = Color.white;
        private static readonly Color Steep = new Color(1f, 0.72f, 0.2f);
        private static readonly Color Aim = new Color(1f, 1f, 1f, 0.75f);
        private static readonly Color AimLit = new Color(1f, 0.85f, 0.3f);

        // The hulls the dials turn, as the Godot game draws them, in shares of a dial's radius:
        // her section seen from astern, and her profile seen from starboard, her bow to the right.
        private static readonly Vector2[] Section =
        {
            new Vector2(-0.8f, 0f), new Vector2(-0.55f, 0.45f), new Vector2(0.55f, 0.45f), new Vector2(0.8f, 0f), new Vector2(-0.8f, 0f),
        };

        private static readonly Vector2[] Profile =
        {
            new Vector2(-0.8f, -0.05f), new Vector2(-0.7f, 0.3f), new Vector2(0.6f, 0.3f), new Vector2(0.9f, -0.05f), new Vector2(-0.8f, -0.05f),
        };

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private VisualElement? _root;
        private Label? _seatsLeft;
        private Label? _clock;
        private Label? _phase;
        private Label? _countdown;
        private Label? _goal;
        private Label? _controls;
        private Label? _spectating;
        private VisualElement? _dials;
        private VisualElement? _heelDial;
        private VisualElement? _trimDial;
        private Label? _heelText;
        private Label? _trimText;
        private VisualElement? _chips;
        private VisualElement? _crosshair;
        private VisualElement? _readouts;
        private Label? _height;
        private VisualElement? _stamina;
        private VisualElement? _warmth;
        private Label? _place;
        private VisualElement? _frost;
        private VisualElement? _dark;
        private VisualElement? _breath;
        private VisualElement? _breathFill;
        private VisualElement? _spares;
        private VisualElement? _badges;
        private readonly List<(BonusKind Kind, int Count)> _held = new List<(BonusKind Kind, int Count)>();
        private int _frostStep = -1;
        private int _darkStep = -1;
        private SeatMarks? _marks;
        private FinderLayer? _finder;
        private LooseView? _loose;
        private VisualElement? _feedBox;
        private Label? _prompt;
        private Label? _fps;
        private readonly List<Rect> _boxes = new List<Rect>();
        private static readonly List<(int Kind, Vector3 At)> NoBonuses = new List<(int Kind, Vector3 At)>();

        /// <summary>How tall a line of the knockout feed stands, its margin with it: the feed's room for its MaxLines, which the Finder's marks keep clear of whether or not they stand.</summary>
        public const float FeedLine = 32f;

        /// <summary>Her cells over the observer's view (--observer-cells), made the first frame there is a match with a structure to draw.</summary>
        private CellOverlay? _cells;
        private ReplayPlate? _replay;
        private KnockoutFeed? _feed;
        private MatchSim? _fed;
        private RoomIndex? _rooms;
        private int _shownTick = -1;
        private double _heelDeg;
        private double _trimDeg;
        private bool _steep;
        private bool _lit;
        private string _chipsShown = string.Empty;
        private string _placeShown = string.Empty;
        private int _placeSeat = -1;
        private UiWords? _words;

        /// <summary>The hold shown while her drawing is made (MatchLoop.Loading), beside the HUD so it shows while the HUD does not; and how long it has been made so far.</summary>
        private BakeHold? _building;
        private float _buildingFor = -1f;

        /// <summary>What the hold says while her drawing is made.</summary>
        public const string Building = "Her decks are being laid out";

        private void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _seatsLeft = _root.Q<Label>("seatsLeft");
            _clock = _root.Q<Label>("clock");
            _phase = _root.Q<Label>("phase");
            _countdown = _root.Q<Label>("countdown");
            _goal = _root.Q<Label>("goal");
            _controls = _root.Q<Label>("controls");
            _spectating = _root.Q<Label>("spectating");
            _dials = _root.Q<VisualElement>("dials");
            _heelDial = _root.Q<VisualElement>("heelDial");
            _trimDial = _root.Q<VisualElement>("trimDial");
            _heelText = _root.Q<Label>("heelText");
            _trimText = _root.Q<Label>("trimText");
            _chips = _root.Q<VisualElement>("chips");
            _crosshair = _root.Q<VisualElement>("crosshair");
            _readouts = _root.Q<VisualElement>("readouts");
            _height = _root.Q<Label>("height");
            _stamina = _root.Q<VisualElement>("stamina");
            _warmth = _root.Q<VisualElement>("warmth");
            _place = _root.Q<Label>("place");
            _frost = _root.Q<VisualElement>("frost");
            _dark = _root.Q<VisualElement>("dark");
            _breath = _root.Q<VisualElement>("breath");
            _breathFill = _root.Q<VisualElement>("breathFill");
            _spares = _root.Q<VisualElement>("spares");
            _badges = _root.Q<VisualElement>("badges");
            _badges.generateVisualContent += DrawBadges;
            _marks = new SeatMarks(_root.Q<VisualElement>("marks"), _root.Q<Label>("prompt"));
            _finder = new FinderLayer(_root.Q<VisualElement>("finder"));
            _feedBox = _root.Q<VisualElement>("feed");
            _prompt = _root.Q<Label>("prompt");
            _fps = _root.Q<Label>("fps");
            _words = new UiWords(_root);
            _controls.text = HudText.Controls();
            _heelDial.generateVisualContent += context => Dial(context, Section, _heelDeg);
            _trimDial.generateVisualContent += context => Dial(context, Profile, _trimDeg);
            _crosshair.generateVisualContent += Crosshair;
            _replay = new ReplayPlate(_root, loop);
            _feed = new KnockoutFeed(_root.Q<VisualElement>("feed"));
            _fed = null;
            loop.Counted += Feed;
            Language.Changed += Reword;
            InputPrompts.Changed += Reword;
            _shownTick = -1;
        }

        private void OnDisable()
        {
            loop.Counted -= Feed;
            Language.Changed -= Reword;
            InputPrompts.Changed -= Reword;
        }

        /// <summary>Everything said again in the language now in use, the next tick's words among it.</summary>
        private void Reword()
        {
            _words?.Reword();
            _replay?.Reword();
            if (_controls != null)
            {
                _controls.text = HudText.Controls();
            }

            _fed = null;
            _shownTick = -1;
            _chipsShown = string.Empty;
            _placeShown = string.Empty;
            _placeSeat = -1;
        }

        /// <summary>A stepped tick's events into the knockout feed: set up again for each new match.</summary>
        private void Feed(Dictionary<string, object> previous, Dictionary<string, object> current, List<SimEvent> events)
        {
            MatchSim? sim = loop.Sim;
            if (_feed == null || sim == null)
            {
                return;
            }

            if (sim != _fed)
            {
                _fed = sim;
                _feed.Setup(sim, loop.LocalSeat);
            }

            _feed.Add(current, events);
        }

        private void LateUpdate()
        {
            if (_root == null)
            {
                return;
            }

            MatchSim? sim = loop.Sim;

            // While her drawing is made the match waits on its first number, and the hold says
            // why over a screen with nothing of her on it yet (#298); the menu has its own.
            bool building = loop.Loading && !loop.InMenu && sim != null;
            _buildingFor = building ? Math.Max(0f, _buildingFor) + Time.unscaledDeltaTime : -1f;
            if (_building == null && _root.parent != null)
            {
                _building = new BakeHold(_root.parent);
            }

            _building?.Show(sim != null ? sim.Config.CountdownTicks / (double)Ticks.Rate : 0.0, _buildingFor, view.Built, Building);
            if (building)
            {
                Show(_root, false);
                return;
            }

            Dictionary<string, object> snapshot = loop.Current;
            // A replay keeps its plate up to its last tick, the match's end among them.
            // A picture's station hides it, but for one of the Finder's marks (StagedFinds).
            bool shown = sim != null && snapshot.Count != 0 && (view.Station == null || StagedFinds > 0)
                && (loop.Replay != null || (MatchState.MatchPhase)(int)snapshot["phase"] != MatchState.MatchPhase.Ended);
            Show(_root, shown);
            if (!shown || sim == null)
            {
                return;
            }

            _replay!.Show(view.EyeSeatShown);
            _feed?.Tick(Time.deltaTime);

            // The marks move with the eye, frame by frame; the rest is the tick's.
            _marks!.Show(loop, view, sim, Camera.main);
            if (loop.Arguments.ObserverCells && _cells == null && sim.Config.Ship.Structure != null)
            {
                _cells = new CellOverlay(_root, sim.Config.Ship.Structure, sim.Config.Sea());
            }

            _cells?.Show(view.Cameras?.Observer != null, Camera.main, view.Ship, sim.Schedule.PoseAt((int)snapshot["tick"]));
            _loose ??= view.GetComponent<LooseView>();
            IReadOnlyList<(int Kind, Vector3 At)> lying = _loose != null ? _loose.Drawn : NoBonuses;
            if (view.Station != null)
            {
                _finder!.ShowStaged(view, sim, Camera.main, StagedFinds, view.Staged ?? Array.Empty<SeatFigures.Staged>(), lying, Boxes());
            }
            else
            {
                _finder!.Show(loop, view, sim, Camera.main, lying, Boxes());
            }
            int tick = (int)snapshot["tick"];
            if (tick == _shownTick)
            {
                return;
            }

            _shownTick = tick;
            MatchConfig config = sim.Config;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            int local = loop.LocalSeat;
            _seatsLeft!.text = HudText.SeatsLeft(seats);
            _clock!.text = MatchTranscript.Clock(tick);

            string countdown = HudText.Countdown(tick, config.CountdownTicks);
            _countdown!.text = countdown;
            Show(_countdown, countdown.Length != 0);
            _goal!.text = HudText.Goal(local >= 0);
            Show(_goal, countdown.Length != 0);
            Show(_controls!, local >= 0 && HudText.Hinting(tick, config.CountdownTicks));

            string line = string.Empty;
            ViewCameras? cameras = view.Cameras;
            bool free = cameras != null && cameras.Free.Active;
            bool following = free && cameras!.Free.Following;
            bool ghost = cameras != null && cameras.Walking;
            if (local >= 0 && local < seats.Count && (bool)seats[local]["out"])
            {
                Dictionary<string, object> mine = seats[local];
                line = HudText.Spectating(
                    (PlayerState.Cause)(int)mine["out_cause"], (int)mine["place"], seats.Count, view.Viewed, false,
                    cameras?.Observer != null, free, following, ghost);
            }
            else if (local < 0 && cameras != null && view.Viewed >= 0 && loop.Arguments.Capture.Length == 0)
            {
                line = HudText.Watching(view.Viewed, free, following, cameras.Observer != null, ghost);
            }

            _spectating!.text = line;
            Show(_spectating, line.Length != 0 && view.Viewed >= 0);
            _spectating.EnableInClassList("over-replay", loop.Replay != null);

            SinkSchedule schedule = sim.Schedule;
            ShipPose pose = schedule.PoseAt(tick);
            ShowDials(pose, config.Rules);
            ShowPhase(schedule, tick);

            int eyes = view.EyeSeatShown;
            bool seeing = eyes >= 0 && eyes < seats.Count && !(bool)seats[eyes]["out"];
            ShowChips(pose, tick, seeing && eyes == local);
            Show(_crosshair!, seeing);
            Show(_readouts!, seeing);
            if (seeing)
            {
                ShowSeat(sim, snapshot, seats[eyes], pose, config.Rules);
            }

            ShowVeil(seeing ? seats[eyes] : null, config.Rules);
        }

        /// <summary>The dials: her heel and trim, each steep past the grip angle.</summary>
        private void ShowDials(ShipPose pose, BrawlRules rules)
        {
            _heelDeg = pose.HeelDeg;
            _trimDeg = pose.TrimDeg;
            _steep = pose.SlopeDeg() > rules.GripAngleDeg;
            _heelText!.text = DialText.Heel(pose.HeelDeg);
            _trimText!.text = DialText.Trim(pose.TrimDeg);
            _heelText.EnableInClassList("steep", _steep);
            _trimText.EnableInClassList("steep", _steep);
            _heelDial!.MarkDirtyRepaint();
            _trimDial!.MarkDirtyRepaint();
        }

        /// <summary>The name of the sinking's phase, for BannerSeconds after it begins.</summary>
        private void ShowPhase(SinkSchedule schedule, int tick)
        {
            string phase = schedule.PhaseAt(tick);
            bool fresh = phase.Length != 0 && phase != schedule.PhaseAt(tick - Ticks.FromSeconds(BannerSeconds));
            _phase!.text = fresh ? Heading(phase) : string.Empty;
            Show(_phase, fresh);
        }

        /// <summary>A chip a telegraph — a lurch, a deck giving way —, blinking; the lurch's names the key only for the local seat's own eyes.</summary>
        private void ShowChips(ShipPose pose, int tick, bool prompted)
        {
            List<string> chips = new List<string>();
            if (pose.LurchWarning != 0.0)
            {
                chips.Add(DialText.Lurch(pose.LurchWarning, prompted ? InputPrompts.Word("brace") : string.Empty));
            }

            foreach (string going in pose.Collapsing)
            {
                chips.Add(Language.F("THE %s IS GOING", Language.Named(going.Replace('_', ' ')).ToUpperInvariant()));
            }

            string said = string.Join("\n", chips);
            if (said != _chipsShown)
            {
                _chipsShown = said;
                _chips!.Clear();
                foreach (string chip in chips)
                {
                    Label label = new Label(chip) { pickingMode = PickingMode.Ignore };
                    label.AddToClassList("chip");
                    _chips.Add(label);
                }
            }

            _chips!.EnableInClassList("blink", tick / BlinkTicks % 2 == 1);
        }

        /// <summary>The seat looked out of: whether a shove now would land, its height over the sea, its stamina and warmth.</summary>
        private void ShowSeat(
            MatchSim sim, Dictionary<string, object> snapshot, Dictionary<string, object> seat, ShipPose pose, BrawlRules rules)
        {
            int piece = (int)seat["piece"];
            ShipPose own = pose.OfPiece(piece);
            Vec3 feet = (Vec3)seat["pos"];

            // Whether a shove would land is the whole ship's Surfaces' question: asked while she is whole and the seat on her decks.
            bool whole = PoseParts.Whole(pose) && MatchState.UpOf(snapshot, seat) == (int)Faces.Up.Deck;
            bool lit = whole && ShoveResolver.WouldHit(snapshot, (int)seat["seat"], rules, sim.Surfaces);
            if (lit != _lit)
            {
                _lit = lit;
                _crosshair!.MarkDirtyRepaint();
            }

            double above = own.WorldHeight(feet);
            bool swimming = (PlayerState.PlayerBody)(int)seat["state"] == PlayerState.PlayerBody.Swimming;
            ShowPlace(sim.Config, snapshot, seat, swimming);
            _height!.text = swimming ? DialText.Swimming(own.CellAt(feet) != CellMap.None) : DialText.Height(above);
            _height.EnableInClassList("low", above < LowOverSea);

            double stamina = Math.Max(0.0, Math.Min(1.0, (double)seat["stamina"] / rules.StaminaMax));
            _stamina!.style.width = Length.Percent((float)(stamina * 100.0));
            _stamina.EnableInClassList("exhausted", (bool)seat["exhausted"]);
            double warmth = Math.Max(0.0, Math.Min(1.0, (double)seat["cold"] / rules.ColdMeter));
            _warmth!.style.width = Length.Percent((float)(warmth * 100.0));
            _warmth.EnableInClassList("freezing", warmth < ColdLow);
            ShowBonuses(sim.Config.BonusRules, snapshot, (int)seat["seat"]);
        }

        /// <summary>
        /// The bonuses a seat holds, as badges under its readouts, one to a kind with how many
        /// past one; and a strip under its warmth for each spare cold meter it has (Double
        /// life), as the Godot game's FirstPersonHud shows them.
        /// </summary>
        private void ShowBonuses(BonusRules? bonusRules, Dictionary<string, object> snapshot, int seat)
        {
            List<(BonusKind Kind, int Count)> held = HudText.Held(BonusRules.OfSeat(bonusRules, snapshot, seat));
            int spares = 0;
            foreach ((BonusKind kind, int count) in held)
            {
                spares += kind.SpareMeter ? count : 0;
            }

            while (_spares!.childCount < spares)
            {
                VisualElement strip = new VisualElement { pickingMode = PickingMode.Ignore };
                strip.AddToClassList("spare");
                _spares.Add(strip);
            }

            while (_spares.childCount > spares)
            {
                _spares.RemoveAt(_spares.childCount - 1);
            }

            bool same = held.Count == _held.Count;
            for (int index = 0; same && index < held.Count; index++)
            {
                same = held[index] == _held[index];
            }

            if (!same)
            {
                _held.Clear();
                _held.AddRange(held);
                Show(_badges!, held.Count != 0);
                _badges!.MarkDirtyRepaint();
            }
        }

        private void DrawBadges(MeshGenerationContext context)
        {
            const float Radius = 13f;
            Painter2D paint = context.painter2D;
            float x = Radius;
            float y = context.visualElement.contentRect.height * 0.5f;
            foreach ((BonusKind kind, int count) in _held)
            {
                Color mark = new Color((float)kind.Mark.X, (float)kind.Mark.Y, (float)kind.Mark.Z, (float)kind.Mark.W);
                BonusIcons.Draw(paint, kind.Icon, new Vector2(x, y), Radius, mark);
                x += Radius * 2f;
                if (count > 1)
                {
                    // The count as tally strokes beside the badge: Painter2D draws no text.
                    paint.strokeColor = mark;
                    paint.lineWidth = 2f;
                    for (int tally = 0; tally < count; tally++)
                    {
                        paint.BeginPath();
                        paint.MoveTo(new Vector2(x + 4f + (tally * 5f), y - 7f));
                        paint.LineTo(new Vector2(x + 4f + (tally * 5f), y + 7f));
                        paint.Stroke();
                    }

                    x += 4f + (count * 5f);
                }

                x += 10f + Radius;
            }
        }

        /// <summary>
        /// What the water does to the eyes looked out of (SwimVeil): frost in from the edges as
        /// a swimmer's cold meter empties, the dark as its breath runs out, and while that breath
        /// is not full a bar of it under the crosshair.
        /// </summary>
        private void ShowVeil(Dictionary<string, object>? seat, BrawlRules rules)
        {
            float cold = 0f;
            float breath = 1f;
            if (seat != null)
            {
                bool swimming = (PlayerState.PlayerBody)(int)seat["state"] == PlayerState.PlayerBody.Swimming;
                bool isOut = (bool)seat["out"];
                cold = SwimVeil.ColdGone(swimming, isOut, (double)seat["cold"], rules.ColdMeter);
                breath = SwimVeil.BreathLeft(isOut, (double)seat["breath"], rules.BreathMeter);
            }

            int frost = SwimVeil.Step(cold);
            if (frost != _frostStep)
            {
                _frostStep = frost;
                Show(_frost!, frost != 0);
                _frost!.style.backgroundImage = frost != 0 ? new StyleBackground(SwimVeil.Frost(frost)) : new StyleBackground(StyleKeyword.None);
            }

            int dark = SwimVeil.Step(1f - breath);
            if (dark != _darkStep)
            {
                _darkStep = dark;
                Show(_dark!, dark != 0);
                _dark!.style.backgroundImage = dark != 0 ? new StyleBackground(SwimVeil.Dark(dark)) : new StyleBackground(StyleKeyword.None);
            }

            Show(_breath!, breath < 1f);
            _breathFill!.style.width = Length.Percent(breath * 100f);
            _breathFill.EnableInClassList("gasping", breath < SwimVeil.BreathLow);
        }

        /// <summary>A dial: the hull turned by its angle against a level line, as the Godot game's _draw_dial.</summary>
        private void Dial(MeshGenerationContext context, Vector2[] hull, double angleDeg)
        {
            Painter2D paint = context.painter2D;
            Rect box = context.visualElement.contentRect;
            Vector2 centre = box.center;
            float radius = (Mathf.Min(box.width, box.height) * 0.5f) - 4f;
            Color colour = _steep ? Steep : Text;
            paint.fillColor = Ink;
            paint.BeginPath();
            paint.Arc(centre, radius + 4f, Angle.Degrees(0f), Angle.Degrees(360f));
            paint.Fill();

            paint.lineWidth = 1.5f;
            paint.strokeColor = new Color(colour.r, colour.g, colour.b, 0.5f);
            paint.BeginPath();
            paint.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            paint.Stroke();

            paint.lineWidth = 1f;
            paint.strokeColor = new Color(1f, 1f, 1f, 0.35f);
            paint.BeginPath();
            paint.MoveTo(centre - new Vector2(radius, 0f));
            paint.LineTo(centre + new Vector2(radius, 0f));
            paint.Stroke();

            // A turn the screen's way round, y down: a positive heel puts her starboard side, on the right, down.
            float angle = (float)(angleDeg * Math.PI / 180.0);
            paint.lineWidth = 2.5f;
            paint.lineJoin = LineJoin.Round;
            paint.strokeColor = colour;
            paint.BeginPath();
            for (int at = 0; at < hull.Length; at++)
            {
                Vector2 point = centre + Turned(hull[at] * radius, angle);
                if (at == 0)
                {
                    paint.MoveTo(point);
                }
                else
                {
                    paint.LineTo(point);
                }
            }

            paint.Stroke();
            paint.lineWidth = 2f;
            paint.BeginPath();
            paint.MoveTo(centre);
            paint.LineTo(centre + Turned(new Vector2(0f, -radius * 0.6f), angle));
            paint.Stroke();
        }

        /// <summary>The crosshair: four ticks round the centre and a dot, ringed and wider apart while a shove would land.</summary>
        private void Crosshair(MeshGenerationContext context)
        {
            Painter2D paint = context.painter2D;
            Vector2 centre = context.visualElement.contentRect.center;
            Color colour = _lit ? AimLit : Aim;
            float gap = _lit ? 7f : 5f;
            paint.lineCap = LineCap.Round;
            foreach (Vector2 direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                Vector2 from = centre + (direction * gap);
                Vector2 to = from + (direction * 7f);
                paint.lineWidth = 4f;
                paint.strokeColor = Ink;
                paint.BeginPath();
                paint.MoveTo(from);
                paint.LineTo(to);
                paint.Stroke();
                paint.lineWidth = 2f;
                paint.strokeColor = colour;
                paint.BeginPath();
                paint.MoveTo(from);
                paint.LineTo(to);
                paint.Stroke();
            }

            paint.fillColor = colour;
            paint.BeginPath();
            paint.Arc(centre, 1.5f, Angle.Degrees(0f), Angle.Degrees(360f));
            paint.Fill();
            if (_lit)
            {
                paint.lineWidth = 2.5f;
                paint.strokeColor = colour;
                paint.BeginPath();
                paint.Arc(centre, 16f, Angle.Degrees(0f), Angle.Degrees(360f));
                paint.Stroke();
            }
        }

        private static Vector2 Turned(Vector2 point, float angle)
        {
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            return new Vector2((point.x * cos) - (point.y * sin), (point.x * sin) + (point.y * cos));
        }

        /// <summary>A phase's name as a banner says it: its first letter up, in the language in use.</summary>
        private static string Heading(string phase)
        {
            return Language.T(char.ToUpperInvariant(phase[0]) + phase.Substring(1));
        }

        /// <summary>
        /// Where the seat is, over its readouts: the room it is in, else the deck under it —
        /// or, while that has no name and it is not swimming, the last place it had, so the
        /// plate does not go blank at every jump or stair (the Godot game's SeatRoom.held).
        /// </summary>
        private void ShowPlace(MatchConfig config, Dictionary<string, object> snapshot, Dictionary<string, object> seat, bool swimming)
        {
            bool decks = MatchState.UpOf(snapshot, seat) == (int)Faces.Up.Deck;
            _rooms ??= new RoomIndex(config.Ship);
            string place = HudText.SeatPlace(config.Ship, _rooms, snapshot, seat, config.Rules.StepHeight);

            if (place.Length != 0 || swimming || !decks || (int)seat["seat"] != _placeSeat)
            {
                _placeShown = place;
                _placeSeat = (int)seat["seat"];
            }

            _place!.text = _placeShown;
            Show(_place, _placeShown.Length != 0);
        }

        private static void Show(VisualElement element, bool shown)
        {
            element.EnableInClassList("hidden", !shown);
        }

        /// <summary>
        /// The finds a picture's eyes hold (CaptureRun): over a station the HUD is drawn with
        /// the Finder's marks of its people (MatchView.Staged) and its bonuses; 0, and a station
        /// hides the HUD.
        /// </summary>
        public int StagedFinds { get; set; }

        /// <summary>The Finder's marks of this frame: the tests' and the captures' look.</summary>
        public FinderMarks.Marks? Finder => _finder?.Shown;

        /// <summary>
        /// The boxes the HUD draws, on the Finder's layer, that its marks keep clear of (the Rust
        /// game's ADR 0112): seats left, the clock and its phase, the dials, the feed's room for
        /// its MaxLines whether or not they stand, the readouts' plate, the countdown, goal and
        /// keys, the chips, the breath, the prompt, the line watching and the frame rate; each
        /// label as wide as its words.
        /// </summary>
        private List<Rect> Boxes()
        {
            _boxes.Clear();
            VisualElement layer = _root!.Q<VisualElement>("finder");
            foreach (Label? label in new[] { _seatsLeft, _clock, _phase, _countdown, _goal, _controls, _prompt, _spectating, _fps })
            {
                if (label != null && Seen(label) && label.text.Length != 0)
                {
                    _boxes.Add(layer.WorldToLocal(Tight(label)));
                }
            }

            foreach (VisualElement? element in new[] { _dials, _readouts })
            {
                if (element != null && Seen(element))
                {
                    _boxes.Add(layer.WorldToLocal(element.worldBound));
                }
            }

            // The breath stands across the whole screen: its name and bar alone.
            if (_breath != null && Seen(_breath))
            {
                foreach (VisualElement part in _breath.Children())
                {
                    _boxes.Add(layer.WorldToLocal(part is Label words ? Tight(words) : part.worldBound));
                }
            }

            if (_chips != null && Seen(_chips))
            {
                foreach (VisualElement chip in _chips.Children())
                {
                    _boxes.Add(layer.WorldToLocal(chip is Label words ? Tight(words) : chip.worldBound));
                }
            }

            if (_feedBox != null && Seen(_feedBox, false))
            {
                Rect feed = _feedBox.worldBound;
                _boxes.Add(layer.WorldToLocal(new Rect(feed.xMin, feed.yMin, feed.width, FeedLine * KnockoutFeed.MaxLines)));
            }

            return _boxes;
        }

        /// <summary>Whether an element is drawn: neither it nor anything over it hidden, and of some size unless asked otherwise.</summary>
        private bool Seen(VisualElement element, bool sized = true)
        {
            for (VisualElement? at = element; at != null && at != _root; at = at.parent)
            {
                if (at.ClassListContains("hidden") || at.resolvedStyle.display == DisplayStyle.None)
                {
                    return false;
                }
            }

            Rect bound = element.worldBound;
            return !float.IsNaN(bound.width) && (!sized || (bound.width > 0f && bound.height > 0f));
        }

        /// <summary>A label's box as wide as its words, where its alignment puts them in it.</summary>
        private static Rect Tight(Label label)
        {
            Rect bound = label.worldBound;
            Vector2 words = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
            float wide = Mathf.Min(bound.width, words.x + label.resolvedStyle.paddingLeft + label.resolvedStyle.paddingRight);
            switch (label.resolvedStyle.unityTextAlign)
            {
                case TextAnchor.UpperCenter:
                case TextAnchor.MiddleCenter:
                case TextAnchor.LowerCenter:
                    return new Rect(bound.center.x - (wide * 0.5f), bound.yMin, wide, bound.height);
                case TextAnchor.UpperRight:
                case TextAnchor.MiddleRight:
                case TextAnchor.LowerRight:
                    return new Rect(bound.xMax - wide, bound.yMin, wide, bound.height);
                default:
                    return new Rect(bound.xMin, bound.yMin, wide, bound.height);
            }
        }
    }
}
