# What the sim holds

An inventory of the sim and its tests, the data it reads, and what holds it to the Godot
game. `CLAUDE.md` has the decisions and the commands; `docs/porting.md` the rules a port
follows; `docs/presentation.md` how the game draws it.

## The sim and its tests

The repo holds the Unity project (Unity 6000.6.11f1, HDRP, the three HDRP quality assets
in `Assets/Settings/`), the first scene (`docs/presentation.md`), and the sim
with its tests: `Ticks`, `SimMath` over `ExactMath` (the sim's own trigonometry and
power), `SimRng`, `SeedStreams`, `InputFrame`; the
maths kit (`Vec2`, `Vec3`, `Vec4`, `Rect2`, `Aabb`, `Basis`, `Quat`, `Transform3D`,
`Geometry2D`); a ship's parts (`ShipPlatform`,
`ShipRamp`, `ShipBlocker`, `ShipRailing`, `ShipLadder`, `ShipBonusSpot`) and, in `Sinking/`,
her `ShipStructure` with everything it holds, `CellMap`, `SeaPhysics`, `HitBands` with
its `WoundCause`s, `IcebergHit` and the sinking physics' leaves: `Attitude`, `FloodState`, `HitDamage`,
`TiltedBox`, `ShipMotion` over a `Seabed`, `LevelHull`, `HullGirder`, `LinearSystem`,
`OpeningFlow` and `ShippedWater`; and the physics itself, `SinkStepper`, with her air
(`SinkAir`), what gives way (`SinkFailures`, `FunnelStays`, `ShipPower`; in the game, not the
reference, her parting spends her emergency power, `SeaPhysics.PartingSpendsEmergency`, so
the Titanic's emergency sets last the fleet's half hour and her lights still fail as she
breaks) and the openings it
compiles (`SinkOpenings`): a hit's `HitDamage` and a `FloodState` in, the next `FloodState`
out, to the last bit of the Godot game's on a ship as loaded. And what makes the
hit and bakes the flood into a timeline: `SinkScenario` with its `SinkKeyframe`s, `SinkEvent`s
and `SinkPacing` (the `PacedClock`), `HitMapper`, `Hydrostatics`, `PieceStructure`, the bake
(`SinkBake` over `BakePiece`s, parted by `HullBreak`), `SinkTimeline`, the must-sink rule
(`MustSink`, whose `Choosing` hands out its bakes — `MustSink.Bake`, each made as if every
bake before it left her afloat — and weighs them in its order as they come back, so a host
can bake them side by side and choose to the bit what one after another chooses), the flooding's invariants (`FloodWatch`, `WatchedStepper`) and what names
a timeline's outcome (`OutcomeClassifier`): a ship, a scenario and a seed in, Godot's hit
and Godot's timeline out, number for number until her hull parts once the test rounds what
Godot rounds as it bakes (`SinkBakeGoldenTests`). Past the Godot game, the game's own scenarios draw a match's
wounds from realistic causes (the Rust game's ADR 0146): `HitBands.Causes`, each a
`WoundCause` — a scrape, a bow crushed head-on, a spur raking her bottom, her stern swung
into the berg, sprung seams, a boiler burst, a ram, a fire that weakens a bulkhead —, 1 to 4
wounds drawn by `IcebergHit.DrawWounds` and mapped together by `HitMapper.MapWounds`, kept
in `MustSink.Choice.Wounds` and drawn again by a client from the origin; a bake gone sooner
than `SinkScenario.SinksAfter` drawn again, a swell only with `SwellChance`, and her match
as long as `SinkPacing.LengthOf` says against `SinksTypically`. The results tell the wounds
and the compartments they opened (`MatchTranscript.WoundsTold`, `HitDamage.Compartments`).
The reference's bands have no causes and draw one hit as before; the ported tests timed on
it read the reference's scenario (`TestData.ReferenceScenario`). `sim/Match`'s census
(`make census`, `SinkVariety`) counts how a ship's sinkings go over many seeds. The sinking's Godot tests are ported
with it: the six ships' flooding, the wrecks, the Titanic's night and her sisters.
And the ship as the sim sees her: `ShipLayout` with her `ShipRoom`s and `ShipProp`s (their
`PropKind`s through `PropKinds`), `Surfaces` — the one door to spatial questions — over
`SpatialIndex`, `PlaneShapes`, `FloorClearances`, `DoorLeaves`, `PropStands`,
`FallenFunnels` (`FunnelFall`, `FunnelRest`), `ObstacleContacts` and `RailContacts`, with
`RoomIndex` and `ShapeStock`; her `Faces` and `Pieces`; `SinkSchedule`, the one water
authority, with `ShipPose`, `WaterFronts`, `Currents` and `AirVents`; `SimEvent`; and
`Fleet`; and how high a seat's eye may stand under what is low over it, the sim's rule the
eye is drawn by (`EyeClearance`, `EyeRoom` and its cache `EyeRooms`; the Rust game's ADR
0054 and 0079), held by a ratchet over every ship of `Data/` (`EyeHeadroomTests`).
`Surfaces` and `SinkSchedule` are held to the Godot game's answers at seeded
points and sampled ticks (`SurfacesGoldenTests`, `SinkScheduleGoldenTests`): what is
counted or chosen the same, what Godot works in 32-bit vectors to a float's precision.
And the bodies and the brawl: `Movement` (with `BodyHeadroom`, `BodyHold`, `BodyWater`,
and `HangHolds`, the railings and open deck edges a seat catches and hangs by),
`Hazards`, `Falls`, `ShoveResolver`, `SeatRules`, `BonusKind` and `BonusRules` — eleven
kinds of bonus, the Rust game's six passive powers among them (its ADRs 0109 and 0142:
Sprint, Slide tackle, Brace kick, Undertow, Heavy hands and Finder, each copy adding the
whole of what one gives to `SeatRules`; `PowersTests`) — the whole of `BrawlRules`, `PlayerState` and `PropState`, and the match's data and state —
`MatchRules`, `MatchConfig` (which owns the data root and hands the sea, the grid and the
prop kinds down) and `MatchState` with `SnapshotField` and `BonusState` (a bonus at a spot,
or loose on a deck or afloat, with `LooseWaits`, the ticks one knocked loose lies before it is
taken: the Rust game's ADRs 0105 and 0113). A tick that moves a body past `fast_radii` of
its radius, any way, falls too, goes fine (`Movement.Move`, the Rust game's ADR 0110): in
steps of `fine_step` of a radius, each meeting walls at its own feet, heads and the ground
as a tick does, so no speed a stack of bonuses gives passes a wall, a floor, a deck's edge
or a railing (`FastBodiesTests`). `Movement` and
`Hazards` are held to the Godot game's over seeded episodes on the steamer and
`ShoveResolver` over seeded crowds (`MovementGoldenTests`, `ShoveResolverGoldenTests`).
And the match itself: `MatchSim` — the one tick, `Create`, `Snapshot` and `FromSnapshot`;
its bonuses' upkeep, where they come, lie, drift, are knocked loose, dropped and spilled, in
`MatchSim.BonusUpkeep.cs` —
under `MatchRunner`, the one loop, with its `InputSource`s, `InputLog` and
`SnapshotDigest`; what decides it and counts it (`MatchVerdict`, `MatchStats`,
`SwimMeters`, `BonusPlan`, `GrabReach`, `StillPoints`, `SpectateOrder`); a match's
`MatchChoices`, a match begun midway (`MatchJump`), its `MatchTranscript`, and the replay
(`ByteCursor`, `ReplayFile`, `ReplayInputSource`, `ReplayTimeline`, `ReplayClock`,
`ReplayRules`, `ReplayNames`, `ReplayListing`). `MatchSim` is
held to the Godot game's with scripted seats (`MatchSimGoldenTests`): twenty-four brawls
and the default match's first 750 ticks, event for event; and in the water on the trawler
(`WetMatchGoldenTests`): twelve brawls as her deck goes under, a lifebuoy grabbed, a bonus
taken and swimmers lost to the cold. Every Godot test of the sim's is ported with it, the
tests that play a match among them; what is left belongs to the Godot game's scenes (`docs/porting.md`).
And the bots, in `Runtime/Ai/` (namespace `SinkingShip.Core.Ai`), every file of the Godot
game's `ai/`: the walk graph (`WalkGraph` with `WalkSearch`, `WalkDoors`, `WalkDoorLeaves`,
`WalkPieces`, `WayThrough`), what a bot sees and stands on (`BotView`, `BotFloors`,
`BotFooting`, `BotReckoning`), how it gets there (`BotFloorWay`, `BotStair`, `BotHeadway`,
`BotSwim`, `BotRefuge`, `BotPockets`; the Godot game's `BotSearch`, the last bot's hunt
for a hidden seat, went with the battle royale), what it goes for (`BotTargeting`, which
takes no seat on another piece for a target and checks a sparring shove as the sim throws
it, the Rust game's ADR 0081; `BotBonuses`, `BotProps`, `CargoDodge`, which dodges no crate
behind a wall), its `BotProfile` and `BotPacing`, and the
`BotBrain` under `BotInputSource`. The walk graph and the ways round over the floor are
held to the Godot game's on seeded walks (`WalkGraphGoldenTests`,
`BotFloorWayGoldenTests`), and the bots' own Godot tests are ported. `sim/Match` is the
console that plays one match headless (`make match`), every seat a bot: its transcript is
the Godot game's in kind — the same hit, the same sinking, bots out by the same causes at
like times — never tick for tick (`docs/porting.md`, Transcripts).
And the wire, in `Runtime/Net/` (namespace `SinkingShip.Core.Net`), the Godot game's `net/`
but its WebSocket: a `Transport` (`LoopbackTransport` with its `NetClock` and
`NetConditions`, `SharedTransport`), the `WireCodec` with its `SnapshotPacket`, the host
(`MatchHost` over `SeatBuffer`s) and the client (`MatchClient` with its `SnapshotHistory`
and `ContactWatch`), `LoopbackMatch` (a `PlayedMatch`), the `NetRules` and `ServerRules`
of `Data/net`; and the rooms over
it (`RoomServer` with its `Room`s, `RoomCodec` and `RoomRoster`, `RoomClient` with the
`RemoteMatch` it hands a scene and its `ClientSeat`, and the `Draws` codes and seeds come
from, `SeededDraws`), each room's match its host's `RoomChoices`, checked by the server's
`RoomOffer`, and made ready where a `MatchWork` runs it (a `Making`, a
server's a `ReadyMatch`). Every Godot test of `net/` is ported, and where online play
parts from the Godot game's — as the Rust port of this game parted, `docs/porting.md`
says how — its tests are the Rust port's (`BakedSinkingTests`, `RoomChoicesTests`,
`DeltaSnapshotTests`). And the wire between
processes beside the sim, not in it: `WebSocketTransport`, in its own package
`Packages/com.sinkingship.socket` (asmdef `SinkingShip.Socket`, engine-free, built as
`sim/Socket/Socket.csproj`), since a socket runs on threads and the sim may not, with the
`SecureDraws` a server's room codes come from, and `SideBySideBakes`, which runs the
must-sink rule's bakes on workers, so many at once (`SideBySideBakesTests` holds it to one
after another), and `ThreadWork`, the `MatchWork` that makes a match ready on a thread of
its own, the server's and the game's; its tests play over this machine's loopback,
RoomServer's rooms among them; and `Admission`, which holds a server to
`SocketsPerConnection` sockets for each of `max_connections` and `players_per_room` from one
address but loopback, those shaking hands counted, the next closed as it is accepted. And the server, `sim/Server` (`make serve`, the Godot game's
`--server`): `ServerLoop` steps RoomServer's rooms at 30 Hz over that socket, headless,
with no Unity, as told by `ServerArgs`; and `sim/Crowd` (`make crowd`), the Rust port's
crowd: headless players against a server, a thread a room, each room made, chosen and
started by its first player, its seats walked by `Wanderer`s or bots through the client's own
prediction, reporting what they see. And the game plays over it: the menu's Online
(`docs/presentation.md`, Architecture).
Not ported: the bulk of the bodies'
Godot tests that play a `MatchSim` (`docs/porting.md` lists what is ported and what waits).
`Data/` holds the game's data as JSON, begun as every `data/**/*.tres` of the Godot game
and the game's own since (and the Godot game's `locale/fr.po` and `es.po`, in
`Data/locale`, beside this port's own words), and `Runtime/Data/` the JSON reader and the
loaders (`DataFiles` reads a resource written as a file of its own); a number Godot keeps
in a 32-bit float is loaded as that float. A field the game has dropped and the reference
still writes is read and let be (`DataReader.Gone`).
`sim/Core.Tests/Fixtures/` holds the Godot tests' fixtures the same way, the test-only
ships whole.

## The reference

`sim/Core.Tests/Reference/` is the Godot game's `data/` as `make export-data` writes it,
frozen: what the Godot game played, and what its answers were printed from. `Data/` parts
from it where the game chose to, and `ReferenceDataTests` holds the two to that: a file
the game dropped (`Dropped`: the small Titanic, her sinking, the survival match's data) is
the reference's alone, a ship it reworked (`Reworked`: the barque, the freighter, the
steamer and the trawler, whose spaces lead somewhere, and the Titanic, her plain rooms
furnished in her data, all as the Rust game's ADRs 0117, 0134 and 0149 to 0151 have them,
its data taken whole) is the game's own from end to end, a field it dropped (`Gone`: the goal, the bots' battle-royale knobs)
is struck from the game's file, and every other file is the reference's to the byte. A
change to `Data/` adds its line there.

A test is held to the reference by `[Reference]` (`ReferenceAttribute`), on its class or
its method: within it `TestData.Root` is the reference's folder, on every thread the test
starts, its `OneTimeSetUp` too, and `TestData.Config` makes the reference's match
(`TestData.AsReference`). `TestData.FromReference(() => …)` loads from it within a test
of the game's (the small Titanic's spaces). Marked so: every golden test printed from the
Godot game (`…GoldenTests`, `IcebergHitTests`, `ShipDataTests`' structures) and the tests
of the small Titanic. Every other test, the game and the goldens of
`sim/Core.Tests/Golden/`, which are this sim's own, read `Data/`.

The game's rules part from the reference's behind switches of `MatchConfig`, each off for
the game and turned on by `TestData.AsReference`, so the tests held to the Godot game play
its rules on its data: `LastStanding`, the battle royale's end (a match over once one seat
is left), where every match of the game is played for survival — won the tick one seat of
two or more is left in, placed first and told then, and played on until it is out or her
sinking is over, nothing in it changing the result (`MatchVerdict.Place`,
`MatchState.Decided`, the Rust game's ADR 0107; the data hash says the rule, so a log of
before it is refused). A rule the game changes
later adds its switch there. A rule its data turns on needs none: `ScrambleAndHang`
(`scramble_and_hang` in `rules/brawl.json`, the Rust game's ADR 0106) — Grab held on a face
too steep to stand on scrambles up it, a Grab press falling or sliding catches a railing or
an open deck edge and hangs by it, and the bots do both — is read with its numbers by
`DataReader.Added`, so the reference's `brawl.json`, which has none of them, plays without;
`TestData.AsReference` switches it off all the same for a reference config built on the
game's rules. So too the fine steps (`fast_radii` in `rules/brawl.json`, infinite where a
file has none, the Rust game's ADR 0110). The powers need no switch: the reference's bonus
rules hold none of their kinds, and a kind of its own reads each as giving nothing. A
number no match plays — the Finder's range over the other seats, which only the game's
drawing reads — is `[Unhashed]`: `MatchConfig.DataHash` leaves it out, as it does
`[Unsaved]`. A field the game adds to a file the reference shares is listed in
`ReferenceDataTests`' `Added`, as a field it drops is in its `Gone`. A fixture's sinking of keyframes, over in seconds or at once,
is held at its last for an hour (`TestData.Held`) outside the reference, so a match of one
seat plays on as under the battle royale; `TestData.ConfigOver` plays one as given, a
scene after her plunge.

## Held to the goldens under Unity

`Assets/Tests/EditMode` plays the golden match under the editor's Mono
(`make test-unity`) and holds it to the golden .NET is held to on Windows and on Linux,
and works the table of the sim's maths and reads every number of `Data/` again, to the
bit. It also holds what is drawn to her data's box, and the axes to their handedness.
