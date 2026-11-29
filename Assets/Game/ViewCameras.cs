using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The views detached from a seat's eyes (D14), as the Godot game's match scene switches
    /// them: the observer camera, a tool for QA that --observer puts in place of the eyes for
    /// the whole match, and the free camera, flown once the local seat is out — or all match
    /// long by a watcher — while the match goes on. C (a pad's North) goes into the free camera
    /// and back to the eyes, V (the right stick pressed in) has it follow the seat watched or
    /// let go, Q / E to another seat leaves it unless it follows, and the wheel brings the
    /// observer in. MatchView asks it before it stands the eyes, and draws from where it says;
    /// MatchHud says what its keys do. Its keys are LocalInputSource's to read; it reads no
    /// snapshot but the one it is handed.
    /// </summary>
    public sealed class ViewCameras
    {
        /// <summary>The observer camera, under --observer; null otherwise.</summary>
        public ObserverCamera? Observer { get; }

        public FreeCamera Free { get; } = new FreeCamera();

        /// <summary>Whether nobody plays the match: the free camera opens framing the whole ship, and is a watcher's to fly all match long.</summary>
        public bool Watcher { get; }

        /// <summary>Whether the view is detached from every seat's eyes now: the observer's, or the free camera's.</summary>
        public bool Detached => Observer != null || Free.Active;

        /// <summary>Whether the free camera may be flown in the snapshot last handed to Press.</summary>
        public bool CanFly { get; private set; }

        private readonly Rect2 _deck;
        private bool _observerSet;

        public ViewCameras(MatchConfig config, bool observer, ObserverCamera.Beam side, bool watcher)
        {
            _deck = DeckBounds(config.Ship);
            Watcher = watcher;
            Free.SetBounds(_deck, FreeCamera.FloorOf(config.Ship, config.Sea(), config.Scenario));
            if (watcher)
            {
                Free.FrameShip(_deck);
            }

            if (observer)
            {
                Observer = new ObserverCamera { Side = side };
            }
        }

        /// <summary>Every platform's area of a ship, merged: her decks in the ship plane, x along her, y across.</summary>
        public static Rect2 DeckBounds(ShipLayout layout)
        {
            Rect2 bounds = layout.Platforms[0].Area;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                bounds = bounds.Merge(platform.Area);
            }

            return bounds;
        }

        /// <summary>
        /// Whether the free camera may be flown — and its key said — in a snapshot: the match
        /// going on and only watched, or the local seat out of it; never from the observer's.
        /// </summary>
        public static bool MayFly(Dictionary<string, object> snapshot, int localSeat, bool observer)
        {
            if (observer || snapshot.Count == 0 || (MatchState.MatchPhase)(int)snapshot["phase"] == MatchState.MatchPhase.Ended)
            {
                return false;
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            return localSeat < 0 || (localSeat < seats.Count && (bool)seats[localSeat]["out"]);
        }

        /// <summary>
        /// This frame's presses, before the eyes are stood: into the free camera or out of it
        /// — an out seat's behind and over the head of the seat watched, looking the way the
        /// eyes did; a watcher's where it was left —, following or letting go, back to the
        /// eyes on a switch of seat (cycled), and the observer's wheel.
        /// </summary>
        public void Press(Dictionary<string, object> snapshot, int localSeat, int cycled, Vec3 head, Vec3 ahead)
        {
            CanFly = MayFly(snapshot, localSeat, Observer != null);
            Free.Keep(CanFly);
            if (LocalInputSource.FreePressed() && CanFly)
            {
                Free.Toggle(true);
                if (Free.Active && !Watcher)
                {
                    Free.Start(head, ahead);
                }
            }
            else if (LocalInputSource.FollowPressed() && Free.Active)
            {
                Free.ToggleFollow(head);
            }
            else if (cycled != 0)
            {
                Free.Leave();
            }

            int notches = LocalInputSource.WheelNotches();
            if (Observer != null && notches != 0)
            {
                Observer.Zoom(notches);
            }
        }

        /// <summary>
        /// Where the detached view looks from this frame, in the world on the sim's axes, with
        /// its yaw and pitch: the observer following the feet of the seat watched, or the free
        /// camera flown — while the view is the player's to turn (turning) — and trailing its
        /// head, so many seconds on.
        /// </summary>
        public void Place(Vec3 feet, Vec3 head, bool turning, double delta, out Vec3 eye, out double yaw, out double pitch)
        {
            if (Observer != null)
            {
                if (!_observerSet)
                {
                    Observer.Reset(feet, _deck);
                    _observerSet = true;
                }

                Observer.Follow(feet, delta);
                eye = Observer.Eye;
                yaw = Observer.Yaw;
                pitch = Observer.Pitch;
                return;
            }

            if (turning)
            {
                Vec2 turned = LocalInputSource.LookTurn(delta);
                Free.Turn(turned.X, turned.Y);
                Free.Fly(LocalInputSource.FlyMove(), LocalInputSource.FlyRise(), delta);
            }

            Free.Trail(head, delta);
            eye = Free.Position;
            yaw = Free.Yaw;
            pitch = Free.Pitch;
        }
    }
}
