using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The views detached from a seat's eyes (D14), as the Godot game's match scene switches
    /// them: the observer camera, a tool for QA that --observer puts in place of the eyes for
    /// the whole match, and the free camera, flown once the local seat is out — or all match
    /// long by a watcher, and in a replay — while the match goes on; and the ghost (GhostWalk),
    /// walked on her decks whenever the free camera may be flown. C (a pad's North) goes into
    /// the free camera and back to the eyes, V (the right stick pressed in) has it follow the
    /// seat watched or let go, B (the left stick pressed in) goes into the ghost — where the
    /// local seat went out while that spot is still on her, else at the seat watched — and
    /// back to the eyes, the free camera instead with nowhere of her to stand it on; Q / E to
    /// another seat leaves both unless the free camera follows, and the wheel brings the
    /// observer in. MatchView asks it before it stands the eyes, and draws from where it says;
    /// MatchHud says what its keys do. Its keys are LocalInputSource's to read; it reads no
    /// snapshot but the one it is handed.
    /// </summary>
    public sealed class ViewCameras
    {
        /// <summary>The observer camera, under --observer; null otherwise.</summary>
        public ObserverCamera? Observer { get; }

        public FreeCamera Free { get; } = new FreeCamera();

        /// <summary>The ghost walked on her decks in place of a seat's eyes or the free camera.</summary>
        public GhostWalk Ghost { get; }

        /// <summary>Whether the view is the ghost's now.</summary>
        public bool Walking => Ghost.Active;

        private readonly SinkSchedule _schedule;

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
            _schedule = config.Schedule();
            Ghost = new GhostWalk(config, _schedule);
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
        /// eyes did; a watcher's where it was left —, into the ghost or out of it
        /// (ToggleGhost), following or letting go, back to the eyes on a switch of seat
        /// (cycled), and the observer's wheel. The seat watched is viewed; its head and the
        /// eyes' look are in the world.
        /// </summary>
        public void Press(Dictionary<string, object> snapshot, int localSeat, int viewed, int cycled, Vec3 head, Vec3 ahead)
        {
            CanFly = MayFly(snapshot, localSeat, Observer != null);
            Free.Keep(CanFly);
            Ghost.Keep(CanFly);
            if (LocalInputSource.FreePressed() && CanFly)
            {
                Ghost.Leave();
                Free.Toggle(true);
                if (Free.Active && !Watcher)
                {
                    Free.Start(head, ahead);
                }
            }
            else if (LocalInputSource.GhostPressed() && CanFly)
            {
                ToggleGhost(snapshot, localSeat, viewed, head, ahead);
            }
            else if (LocalInputSource.FollowPressed() && Free.Active)
            {
                Free.ToggleFollow(head);
            }
            else if (cycled != 0)
            {
                Ghost.Leave();
                Free.Leave();
            }

            int notches = LocalInputSource.WheelNotches();
            if (Observer != null && notches != 0)
            {
                Observer.Zoom(notches);
            }
        }

        /// <summary>
        /// Into the ghost — where the local seat (localSeat, -1 for none) went out while that
        /// spot is still on her, else at the seat watched, looking where the eyes did (ahead, in
        /// the world) —; or back to a seat's eyes from it. With nowhere of her to stand it on,
        /// the free camera, as its own key opens it. The Godot game's match scene's toggle.
        /// </summary>
        public void ToggleGhost(Dictionary<string, object> snapshot, int localSeat, int viewed, Vec3 head, Vec3 ahead)
        {
            if (Ghost.Active)
            {
                Ghost.Leave();
                return;
            }

            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            int tick = (int)snapshot["tick"];
            foreach (int seat in localSeat >= 0 ? new[] { localSeat, viewed } : new[] { viewed })
            {
                Dictionary<string, object>? entry = seat < 0 ? null : MatchState.EntryOf(seats, seat);
                if (entry == null)
                {
                    continue;
                }

                int piece = (int)entry["piece"];
                Basis toPiece = _schedule.PoseAt(tick).OfPiece(piece).Transform.Basis.Transposed();
                if (Ghost.Start(snapshot, (Vec3)entry["pos"], piece, toPiece * ahead))
                {
                    Free.Active = false;
                    Free.Following = false;
                    return;
                }
            }

            if (!Free.Active)
            {
                Free.Toggle(true);
                if (!Watcher)
                {
                    Free.Start(head, ahead);
                }
            }
        }

        /// <summary>
        /// Walks the ghost so many seconds on as a snapshot has her while the view is the
        /// player's to turn (turning): its look turned and its frames made by the keys and the
        /// pad; else it stands where it is. Walked off her, the view goes to the free camera,
        /// standing behind and over where the eye was (eye, looking along ahead, in the world):
        /// false then.
        /// </summary>
        public bool Walk(Dictionary<string, object> snapshot, bool turning, double delta, Vec3 eye, Vec3 ahead)
        {
            Ghost.Look.Held = !turning;
            if (!turning)
            {
                return true;
            }

            Ghost.Look.Look(delta);
            if (Ghost.Advance(snapshot, delta))
            {
                return true;
            }

            Free.Toggle(true);
            Free.Start(eye, ahead);
            return false;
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
