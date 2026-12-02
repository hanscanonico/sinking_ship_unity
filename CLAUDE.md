# CLAUDE.md

**Sinking Ship — Unity** (working title; release name *Last One Dry*) — a first-person 3D
battle-royale survival brawl on a sinking ship with rooms, rebuilt in Unity 6 (HDRP) and
C# with a realistic look. Bots first; online play later.

This is a port of the Godot game in `../sinking_ship` (GitHub `hanscanonico/sinking_ship`).
That repo is the reference for behaviour: its design of record is
`../sinking_ship/.lavish/sinking-ship-plan.html`, and its `core/`, `ai/` and `data/` are
what the sim here is ported from. Read the Godot source for a rule before inventing one;
never edit that repo from a session working here.

## Status

The repo holds the Unity project (Unity 6000.6.11f1, HDRP, the three HDRP quality assets
in `Assets/Settings/`), the first scene (below), and the sim
with its tests: `Ticks`, `SimMath` over `ExactMath` (the sim's own trigonometry and
power), `SimRng`, `SeedStreams`, `InputFrame`; the
maths kit (`Vec2`, `Vec3`, `Vec4`, `Rect2`, `Aabb`, `Basis`, `Quat`, `Transform3D`,
`Geometry2D`); a ship's parts (`ShipPlatform`,
`ShipRamp`, `ShipBlocker`, `ShipRailing`, `ShipLadder`, `ShipBonusSpot`) and, in `Sinking/`,
her `ShipStructure` with everything it holds, `CellMap`, `SeaPhysics`, `HitBands`,
`IcebergHit` and the sinking physics' leaves: `Attitude`, `FloodState`, `HitDamage`,
`TiltedBox`, `ShipMotion` over a `Seabed`, `LevelHull`, `HullGirder`, `LinearSystem`,
`OpeningFlow` and `ShippedWater`; and the physics itself, `SinkStepper`, with her air
(`SinkAir`), what gives way (`SinkFailures`, `FunnelStays`, `ShipPower`) and the openings it
compiles (`SinkOpenings`): a hit's `HitDamage` and a `FloodState` in, the next `FloodState`
out, to the last bit of the Godot game's on a ship as loaded. And what makes the
hit and bakes the flood into a timeline: `SinkScenario` with its `SinkKeyframe`s, `SinkEvent`s
and `SinkPacing` (the `PacedClock`), `HitMapper`, `Hydrostatics`, `PieceStructure`, the bake
(`SinkBake` over `BakePiece`s, parted by `HullBreak`), `SinkTimeline`, the must-sink rule
(`MustSink`), the flooding's invariants (`FloodWatch`, `WatchedStepper`) and what names
a timeline's outcome (`OutcomeClassifier`): a ship, a scenario and a seed in, Godot's hit
and Godot's timeline out, number for number until her hull parts once the test rounds what
Godot rounds as it bakes (`SinkBakeGoldenTests`). The sinking's Godot tests are ported
with it: the six ships' flooding, the wrecks, the Titanic's night and her sisters.
And the ship as the sim sees her: `ShipLayout` with her `ShipRoom`s and `ShipProp`s (their
`PropKind`s through `PropKinds`), `Surfaces` — the one door to spatial questions — over
`SpatialIndex`, `PlaneShapes`, `FloorClearances`, `DoorLeaves`, `PropStands`,
`FallenFunnels` (`FunnelFall`, `FunnelRest`), `ObstacleContacts` and `RailContacts`, with
`RoomIndex` and `ShapeStock`; her `Faces` and `Pieces`; `SinkSchedule`, the one water
authority, with `ShipPose`, `WaterFronts`, `Currents` and `AirVents`; `SimEvent`; and
`Fleet`. `Surfaces` and `SinkSchedule` are held to the Godot game's answers at seeded
points and sampled ticks (`SurfacesGoldenTests`, `SinkScheduleGoldenTests`): what is
counted or chosen the same, what Godot works in 32-bit vectors to a float's precision.
And the bodies and the brawl: `Movement` (with `BodyHeadroom`, `BodyHold`, `BodyWater`),
`Hazards`, `Falls`, `ShoveResolver`, `SeatRules`, `BonusKind` and `BonusRules`, the whole
of `BrawlRules`, `PlayerState` and `PropState`, and the match's data and state —
`MatchRules`, `MatchConfig` (which owns the data root and hands the sea, the grid and the
prop kinds down) and `MatchState` with `SnapshotField` and `BonusState`. `Movement` and
`Hazards` are held to the Godot game's over seeded episodes on the steamer and
`ShoveResolver` over seeded crowds (`MovementGoldenTests`, `ShoveResolverGoldenTests`).
And the match itself: `MatchSim` — the one tick, `Create`, `Snapshot` and `FromSnapshot` —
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
`BotSwim`, `BotSearch`, `BotRefuge`, `BotPockets`), what it goes for (`BotTargeting`,
`BotBonuses`, `BotProps`, `CargoDodge`), its `BotProfile` and `BotPacing`, and the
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
of `Data/net` and the `TimelineStream` a server sends the sinking by; and the rooms over
it (`RoomServer` with its `Room`s, `RoomCodec` and `RoomRoster`, `RoomClient` with the
`RemoteMatch` it hands a scene and its `ClientSeat`, and the `Draws` codes and seeds come
from, `SeededDraws`). Every Godot test of `net/` is ported. And the wire between
processes beside the sim, not in it: `WebSocketTransport`, in its own package
`Packages/com.sinkingship.socket` (asmdef `SinkingShip.Socket`, engine-free, built as
`sim/Socket/Socket.csproj`), since a socket runs on threads and the sim may not, with the
`SecureDraws` a server's room codes come from; its tests play over this machine's loopback,
RoomServer's rooms among them. And the server, `sim/Server` (`make serve`, the Godot game's
`--server`): `ServerLoop` steps RoomServer's rooms at 30 Hz over that socket, headless,
with no Unity, as told by `ServerArgs`. And the game plays over it: the menu's Online
(Architecture below).
Not ported: the bulk of the bodies'
Godot tests that play a `MatchSim` (`docs/porting.md` lists what is ported and what waits).
`Data/` holds every `data/**/*.tres` of the Godot game as JSON (and its `locale/fr.po` and
`es.po` as they are, in `Data/locale`, beside this port's own words), and
`Runtime/Data/` the JSON reader and the loaders of the classes ported so far (`DataFiles`
reads a resource written as a file of its own); a number Godot keeps in a 32-bit float
is loaded as that float.
`sim/Core.Tests/Fixtures/` holds the Godot tests' fixtures the same way, the test-only
ships whole.
And the first scene, `Assets/Scenes/Match.unity`, the build's only one, with the
presentation layer that draws it, `Assets/Game/` (asmdef `SinkingShip.Game`; Architecture
below): the steamer, or any ship of `Data/ships`, drawn from her data under a physically
based sky and the HDRP ocean, a match of the sim's played in it in first person — you at
seat 0, a bot at every other, each a person of 1912 (Architecture below). Her generated meshes are painted in scanned
CC0 materials at real size (`Assets/Art/Textures`, `Assets/Art/SOURCES.md`) and lit in
HDRP's high-fidelity tier without ray tracing (Realistic look, below), and dressed with
the first models (`Assets/Art/Models`, Architecture below): a lamp fitting to each room,
her deck lights, her doors and their frames, her stairs, her portholes and deckhouse windows,
her deck gear, what stands on her open decks, her mooring gear and her rigging, her engines,
turbine and boilers, the main steam pipes between them (`SteamLines`) and her galleries' gratings
(`EngineGratings`), her holds, shaft tunnel, steering gear and chain locker, a ferry's car deck. Everything
else is still a box, a cylinder or her lofted shell. The HUD is the Godot game's `Hud` so
far (`MatchHud` over `HudText`, `Assets/UI`: seats left, the clock, the countdown, the
goal and the keys, the line once you are out) and its results (`MatchResults` over
`ResultsText`: the verdict, a row a seat, her fate, a rematch on a fresh seed) and the
first of its `FirstPersonHud` (`DialText`: her heel and trim, the phase, the chips of a
lurch or a deck going, the crosshair lit as a shove would land, the height over the sea,
stamina and warmth; and `SeatMarks`: a chevron, a ring and a name over each brawler in sight,
the wedges of a shove winding up out of view, the grab and climb prompts, the place's name), the bonuses held as badges and a strip for each spare cold meter; and the sea in the eyes,
`SwimVeil`'s frost as the cold comes and dark as the breath goes, with the breath's bar); and its
`MainMenu` and `PauseMenu` (`MenuText`, `Assets/UI/Menu.uss` in her livery, Playfair
Display): the game opens on the menu over the data's ship held `MatchLoop.MenuSeconds` into
her sinking — while it or the results show, the next blank-seed match's seed is drawn on
the choices that shape her sinking and baked on a worker thread (`NextMatch`), which Play
takes, the countdown held with a bar while a bake still runs (`BakeHold`) —, and Escape
pauses an offline match; `SettingsMenu`, from either, keeps the
player's `GameSettings` (volumes, mouse sensitivity, invert Y, field of view, window mode,
VSync, a frame-rate cap, the frame rate shown on the HUD, and the graphics: a preset of
`GraphicsQuality` — Low, Medium, High, the look as tuned and the default — that turns the
costliest parts of the look off in the eyes' frame settings, and a render scale HDRP's dynamic
resolution draws the 3D at, both put on the camera by `GraphicsLook`) in `settings.json` under
the player's data folder — none of it the sim's, and a capture keeps its own field of view
and graphics — and on its Keys page the player's `KeyBindings` (the
Godot game's: one key or mouse button for each action of play and of spectating, heading
the action's keys in place of the game's first of its kind, a pad's never touched, a bind
that would leave a switch of view on a replay's key refused) in `key_bindings.json` beside
it, plain JSON of at most 4096 bytes, every entry checked as it is read; `LocalInputSource`
reads each action by the keys bound to it, and the hints name them as bound — or, once a pad was the last thing used, that pad's buttons as it labels them, an Xbox's or a PlayStation's (`InputPrompts`); and `CreditsMenu` reads `Assets/Art/SOURCES.md`, carried
into the build, as the credits (`CreditsText`).
Every word of it is said in English, French or Spanish, as the Godot game's `Language` says
it: `Language` looks each text up by its English in `Data/locale` — the Godot game's
`fr.po` and `es.po` copied unchanged (`PoCatalog` reads them), and over them `fr.unity.po`
and `es.unity.po`, the words only this port has; a text no catalog has stays English. The
code asks `Language.T` or `Language.F` (a Godot pattern, `%s`, `%d`, `%.0f`, filled in) for
what it composes, and `UiWords` words a document's own labels, buttons, tooltips and
placeholders; `Language.Changed` has every screen say itself again. The language is the
command line's (`--language=fr`), else the one the settings saved (`GameSettings.language`,
picked under every page of `SettingsMenu`), else the system's, English in batch mode; the
edit-mode tests read English, and hold every text the code and the documents ask for to
both catalogs (`LanguageTests`). The asset register the credits read stays English.
The match is heard as the Godot game's (`MatchAudio` over `CuePlanner`, `SoundBank`,
`AmbienceMix`, `BonusSeeker`, `MusicPlayer`, `UiSounds`; the sounds in `Assets/Audio`, named
in the `SoundKit` `make scene` writes): a cue a step for each footfall, shove, splash, creak,
flood and pour, an open deck heard as the sea crosses it, beds of sea, wind and rushing
water by the ears' height, her pace and the room they stand in, the menu's tune and the
match's; once her hull parts, each cue from the piece of her it happens on (`FxPieces`),
her water read piece by piece, and her breaking heard where she breaks; the

seat looked out of has no body of its own but its arms before its eyes (`FirstPersonArms`), and a
shove coming shows on people and arms alike — hands glowing through a wind-up, sparks and speed
lines off a charge —, a bonus held as a band round the chest (`SeatCharge`, `ChargeLook`). The iceberg she strikes
looms off her struck side, grinds along her gash and falls astern (`Iceberg`,
`IcebergPlanner`, the Godot game's bergs as models). Her crates of cargo and her saloons' tables and chairs are their models where the match has them, turned as they drift (`PropModels`). Her lifebuoys and the
bonuses aboard are drawn (`LooseView`), each bonus with its kind's badge floating over it, turned
to the eye — the HUD's badge drawn into a picture (`BonusIcons` through a `BadgePen`,
`BadgeRaster`) —, her door leaves, falling funnels and collapsing
decks (`StructureView`; a deck breaking as it lands, its rim torn off the walls and its
shards tipped up on one another, `DeckWreck`), a broken railing span's stubs, snapped post
and bent stanchion (`RailingRemains`) — a deck giving way throwing up a cloud, its planks raining on the
open decks round it and before the eye and its wreckage falling, and a lurch or the plunge
sliding loose gear down the deck the eye stands on (`CollapsePlanner`, `DeckDebris`), round
an eye out on deck the grit of a deck giving way blowing past from behind and water streaming
down the planks before it (`GashFx`) —, and a hull that parts piece by piece, each from its own cut layout
and pose, open at its torn ends (`MatchView`, `HullShape`) — the sea's waterlines, spray and
splashes, her machinery's steam, what gives way, a deck giving way and loose gear sliding,
the sea in through her gash and her soaked decks then on each piece as it stands, her
plating wet a lap over where the sea meets it and drying slowly as she lifts out of it, by the
pose alone (`HullWetness`, `WetHull`, a decal each side), a deck
across the cut on both, each piece's wreckage on its own decks, and her lifebuoys and
bonuses on the piece each
lies along (`FxPieces`) —, and a cell's first water only as
far across its floor as its fronts have run, a lip of froth at each (`InnerWater`,
`FrontMask`), and water pouring through an opening wherever one side's stands higher —
a sheet falling and arcing out of a door, over a wall, down a hatch, a jet through a
porthole hung off the lining of the room inside her plating (`ShellLining`), froth where
it lands, and a cell's air bursting out as its water reaches an opening's top; and her
pockets' air — bubbles over a pocket leaking its air, a burst where one goes free, its
water glowing and the pocket lit from under round an eye in it (`PocketPlan`) —
(`PourPlan`, `InnerPours`, drawn by `Assets/Game/Shaders/Pour.shadergraph`,
which `tools/shaders/pour_graph.py` writes, over `Pour.hlsl`) —, a window or porthole the
sinking gives way shown broken, shards left round its rim and the bore dark, on each face
of its wall (`BrokenGlass`, the ports model's broken parts), and the scuffs a bracing
body's boots leave on her decks (`BrawlMarks`); and the view from under a flooded cell's
own water — a murk closing in to a few metres, lit as her lamps light that cell, the
light filtered green, its surface seen from below (`EyeWater`) — and the faint light the
eye's own sight lends a room whose lamps have failed (`EyeFill`).
`Assets/Tests/EditMode` plays the golden match under the editor's Mono
(`make test-unity`) and holds it to the golden .NET is held to on Windows and on Linux,
and works the table of the sim's maths and reads every number of `Data/` again, to the
bit. It also holds what is drawn to her data's box, and the axes to their handedness.
`docs/porting.md` is the rulebook for the port; read it before porting a file. The
bootstrap list at the end is done. Do not describe a command in this file before it runs.

## Commands

```sh
make verify                              # the bar for done on sim work: check, format-check, test; ends on "verify: PASS"
make test                                # the sim suite under dotnet test, no Unity; built optimised (CONFIG=Debug for a debugger)
make test FILTER=TicksTests              # one test class (any dotnet test --filter expression)
make test-quick                          # the suite without the tests of any category below
make test-bots                           # the Bots category: the bots' own tests
make test-long                           # the Long category: a whole ship walked or linted
make test-matches                        # the Matches category: whole matches played, their digests and stats
make test-brains                         # the Brains category: the bots' brains and bonuses
make test-stairs                         # the Stairs category: the bots down the Titanic's stairs and through her doorways
make test-walks                          # the Walks category: the bots up her ladders and along her shell
make test-slow                           # the Slow category: a whole bake of a Titanic
make test-quick HALF=1                   # test-quick or test-slow, only the classes of that half of their alphabet (QUICK_1, SLOW_2 and the like in the Makefile), as CI runs them
make test-long TIMES=1                   # any of them with each test's time printed, as CI runs them (ANALYZERS=0 builds without the analyzers, as CI's test jobs do)
make match SEED=1701                     # one bots-only match, headless, as a transcript in the Godot game's format; how fast it stepped goes to stderr
make match SEED=7 SHIP=trawler FAST=1    # another ship, her sinking on the fast clock (SEATS=, SCENARIO=, HIT=, GOAL=survival, BONUSES=0, SECONDS=, STOP=mm:ss)
make serve                              # the game's rooms served over WebSocket, headless, on Data/net/server.json's port (PORT=, BIND=0.0.0.0, MATCHES=N then quit, SEED= repeating seeds); Ctrl+C stops it
make match SEED=1701 TRACE=out.trace     # the same, with every tick's running digest and every seat's frame written to a file, to find the tick two builds part on
make goldens PYTHON=python               # write sim/Core.Tests/Golden/*.txt, one file for every platform, from what the golden tests print here; RUN=<verify run id> writes what CI printed in that run
make check                               # the engine-free rule over Packages/com.sinkingship.core (tools/check_engine_free.sh)
make format                              # dotnet format over the sim and its tests; format-check only verifies
make import UNITY="/path/to/Unity"       # import this checkout in batch mode and compile every assembly; ends on "import: PASS"
make textures PYTHON=python              # fetch the CC0 sets of Assets/Art/SOURCES.md from Poly Haven and pack them for HDRP into Assets/Art/Textures (tools/fetch_textures.py; needs Pillow; SETS="deck_planks …" for some)
make models BLENDER="/path/to/blender"   # write every Assets/Art/Models/NAME/Source~/NAME.blend out again as its NAME.fbx (tools/export_model.py; Blender 4.5; MODELS="lamps doors" for some); ends on "models: PASS"
make figures BLENDER="/path/to/blender"  # write every Assets/Art/Figures/NAME/Source~/NAME.blend out again as its NAME.fbx (tools/export_figure.py); ends on "figures: PASS"
make scene UNITY="/path/to/Unity"        # rewrite Assets/Scenes/Match.unity, its paints, its model kit, its figure kit and its volume profiles from Assets/Game/Editor/SceneAuthoring.cs; ends on "scene: PASS"
make test-unity UNITY="/path/to/Unity"   # the edit-mode tests under the editor's Mono: the golden match, the maths table and the data's numbers against the goldens of every platform; ends on "test-unity: PASS"
make build UNITY="/path/to/Unity"        # a Windows player in Build/Windows (Mono), Data copied into its StreamingAssets; fails on a player built without its scripts; ends on "build: PASS"
make play SEED=7 SHIP=trawler            # the game from a terminal: that player on the match asked for, built first when there is none (SEATS=, SCENARIO=, GOAL=survival, FAST=1, BONUSES=0, WATCH=1, LANGUAGE=fr, TIME=dusk, W= H= a window, REBUILD=1; CONNECT=ws://HOST:PORT CREATE=1 or ROOM=CODE, NAME= to play online)
make capture                             # that player shoots itself into captures/ at a few moments of a match, with captures.txt (SEED=, SHIP=, LATE=seconds, FAST=1, TIME=dusk, LANGUAGE=fr, English unless told, W= H= the window, CAPTURES=folder, SHOTS=50,51 only the shots whose names begin so, MINUTES=60 before a player still running is stopped, MAXGB=10 before one that grows is; a player whose scripts are missing is stopped at once); ends on "capture: PASS"
make export-data GODOT="/path/to/godot"  # rewrite Data/ from the Godot game's data/**/*.tres (GODOT_REPO=../sinking_ship); ends on "export: PASS"
make export-fixtures GODOT="/path/to/godot"  # rewrite sim/Core.Tests/Fixtures/ from the Godot game's tests/fixtures the same way
```

CI (`.github/workflows/verify.yml`) runs `make verify` on every PR and on `main` as eleven
jobs side by side — `gates` (check, format-check: the only job that runs the analyzers),
`quick 1`, `quick 2`, `slow 1`, `slow 2` (`make test-quick` and `make test-slow` by
`HALF=`), `bots`, `long`, `matches`, `brains`, `stairs` and `walks` (each its
`make test-…`) — each kept to about a minute, of which checkout and build are half. The
suite runs its fixtures side by side, a fixture's own tests one after another
(`sim/Core.Tests/Parallel.cs`), under the server GC and without tiered compilation: what
tests keep in statics is locked, and a fixture that cannot share the machine takes
`[NonParallelizable]`. A test of the bots takes
`[Category("Bots")]`, a test class that walks or lints a whole ship `[Category("Long")]`,
one that plays whole matches `[Category("Matches")]`, the bots' brains and bonuses
`[Category("Brains")]`, the bots down the Titanic's stairs and through her doorways
`[Category("Stairs")]`, up her ladders and along her shell `[Category("Walks")]`, a
test that bakes a Titanic `[Category("Slow")]`. A test of two of them runs in the later
as this list has them. The jobs print each test's time (`TIMES=1`), and a runner takes half
as long again on a bad day: when a job stays past a minute and a half, move a class to a job
with room, move a letter between halves, or add a job. Nothing merges until all eleven are
green on the PR head
(`gh pr checks N --watch`). A match's
digests are recorded once for every platform and runtime (`sim/Core.Tests/Golden/NAME.txt`,
`[Category("Golden")]`): Windows, Linux and the editor's Mono are held to the same file. A
change that moves them re-records them with `make goldens` (a change to `Data/` moves
`data_numbers.txt`, every number of the data as it is read), and CI must then pass on what
this machine wrote. A golden test whose text is not the golden fails and prints the text it
worked out, which the run's log carries: when CI fails on a golden that passes here, two
platforms have parted — a determinism bug to find (`make goldens RUN=<that run>` writes
CI's text to diff, `make match TRACE=` finds the tick; `docs/porting.md`, One answer on
every machine), never a second golden to record.

The gates that start Unity run in `.github/workflows/unity.yml`, one job `editor` on the
owner's Windows machine as a self-hosted runner (labels `self-hosted`, `windows`, `unity`;
its licensed editor, its own checkout and `Library` kept between runs): `make import`, then
`make test-unity`, then a check that the editor left the checkout as it found it — the
emptied `m_RuntimeSettings`, a dropped line of `GraphicsSettings.asset`, a `.meta` nobody
committed. It runs only while that machine is on, one job at a time; its logs are the
run's `unity-logs`. With the `Library` kept the import is seconds and the job about a
minute; an import that reports thousands of imports in `import.log` ("Imports: total=")
on a change that touched few assets means the `Library` was lost.

`make export-data` and `make export-fixtures` need the Godot engine the game runs on and
its imported checkout, which they only read; unchanged data re-exports with no diff. From a worktree, give
`GODOT_REPO` as an absolute path. `tools/godot_goldens/` holds the scripts that print what
the real engine answers, for the tests that hold the sim to it.

`make verify` needs only the .NET SDK. Run `make import` as well whenever a `.cs`, `.asmdef`
or package file is added, moved or removed under `Packages/` or `Assets/`: Unity writes the
`.meta` files then, and it is the only compiler that proves the code builds for the game.

`UNITY` is the editor named in `ProjectSettings/ProjectVersion.txt`; on the Windows
machine `C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe`, which is what
`UNITY` is when it is not given and that file is there. That machine
has the Windows and WebGL build modules only: add the Linux module in Unity Hub before
the first build for it. The .NET SDK there is 10.0 (`C:\Program Files\dotnet`).

To play: press Play on `Match.unity` in the editor, or `make play` from a terminal, which
runs `Build/Windows/SinkingShip.exe` (`--seed=N --ship=NAME --seats=N --fast
--goal=survival --watch`, `--language=fr|es|en` for the run's language, `make play
LANGUAGE=fr`, and `--time=afternoon|dusk` for its light, `make play TIME=dusk`; the scene's `Match` object has the same choices as fields),
building it first when there is none and saying when it was built from other sources. With
none of those choices given it opens on the menu (`MatchLoop.Naming`); with any, or with
`--capture`, straight on that match. Every match played (not a capture's) is kept as a replay,
the newest 20, under the player's data folder (`ReplayStore`): watched from the menu's
Replays, the results' Watch replay or `--replay=PATH`, with a plate of controls
(`ReplayPlate`; Space, the arrows, − +, Home End, Q E, Escape). A click takes the pointer and Escape or Start pauses
and gives it back; WASD or the arrows walk, Space jumps, F or the left button shoves, Shift or the right
button braces, G grabs; once you are out — or all match long under `--watch` — Q / E (the
d-pad) switch whose eyes you watch through, C (North) flies the free camera instead (WASD
along the look, Space up, Shift down, the mouse to turn; C again back to the eyes), V
(the right stick pressed) has it follow the seat watched or let go, and B (the left stick
pressed) walks her decks as the ghost (`GhostWalk`: where you went out while that spot is
still on her, else at the seat watched; WASD, Space and the mouse as a seat's; B again back
to the eyes; walked off her, the free camera) — the free camera and the ghost in a replay
too, where they take the pointer; and on the results R
(Start) plays again and Q quits; a pad works too. Every key of play and of spectating
named here is the default and can be rebound on the settings' Keys page (click a row, press
the key or mouse button, Escape to leave it as it was); `--settings=keys` (or `sound`,
`controls`, `graphics`) opens the settings on that page over the menu, to see it. `--observer` (`--observer-side=port`)
watches the whole match from the observer camera, a QA tool high off her starboard (port)
beam that follows the seat watched, the wheel bringing it in (`ViewCameras`); with
`--observer-cells` her cells are drawn over it (`CellOverlay`, on the HUD): each box in its
kind's colour (a void's dashed), its water to the level the pose has, a trapped pocket pale
over it, its name, depth and pocket's pressure.

`make capture` is how a look is judged: it needs a `make build` of the head it shoots
(seven minutes the first time, three after), takes some minutes, and writes a PNG at
1920 by 1080 for each of `CaptureRun`'s shots — the eye metering each frame alone, nothing
of the last shot's exposure kept, and numbered as no other on any ship, those her data places
among them (`CaptureOrderTests`) — and `captures/captures.txt` — what the sim has at each shot (trim,
list, the water in each cell, where the eye is), the frame times of a stretch played with
the cap off (the median, the 99th percentile, the worst, and how many of the slow frames
were a step of the sim or had a garbage collection; `frames.txt` has every frame), and
under `costs` what a frame pays for each costly part of the look, each turned off in turn
inside the one run, every median split into the main thread's, the render thread's and the
graphics card's time, and what a frame has to draw (renderers, lights, shadowed lamps,
batches, draw calls, triangles). Read the PNGs; hold each to its line. `make scene` rewrites the scene from code: the scene is never
edited by hand, so a change to it is a diff in `SceneAuthoring.cs`. `make scene`,
`make test-unity` and `make build` each start an editor on this folder, so run them one
at a time and with no editor open on it. A batch run of the editor has been seen to
rewrite `Assets/Settings/HDRPDefaultResources/HDRenderPipelineGlobalSettings.asset` with
its `m_RuntimeSettings` list emptied, and to drop lines from
`ProjectSettings/GraphicsSettings.asset`: look at `git status` after every Unity run and
`git checkout` both unless the change is one you made (`make build` does it itself when
neither had a change before it).

`Packages/manifest.json` is kept to what the game uses, and one tool: `com.unity.pipeline`,
which lets the Unity CLI (`unity`, in `%LOCALAPPDATA%\Unity\bin` on the Windows machine)
drive an open editor — `unity command editor.playmode start --project-path .`, `unity
command console status`, `unity command capture game_view --output-path shot.png`,
`unity command script eval --file x.cs`. Its runtime server stays off (no
`ENABLE_RUNTIME_PIPELINE*` define, Project Settings → Pipeline → Runtime), so a player
carries none of its code. When the
editor adds packages on its own (it added analytics, purchasing and the 2D set at
creation), remove them in the same PR.

A batch import (`make import`) can empty `m_RuntimeSettings` in
`Assets/Settings/HDRPDefaultResources/HDRenderPipelineGlobalSettings.asset`: check
`git status` after any Unity run and restore that file before committing. A `Library`
whose imports have gone bad (HDRP throwing "Blitter is already initialized" every frame,
"Failed to load 'VirtualArtifacts/…'") is rebuilt by closing the editor, deleting
`Library` and running `make import`.

## Decisions carried over from the Godot game

The D-numbers are the plan's; they hold here unchanged.

- The match is an engine-free 30 Hz sim that scenes only draw (D1, D2).
- Every seat — human, bot, remote — enters as one quantized `InputFrame` per tick (D3).
- Same seed + same input log ⇒ same digest on the same build (D4) — and here on every
  platform that build runs on: .NET on Windows and on Linux and the editor's Mono are held
  to one golden. An IL2CPP player is not yet (`docs/porting.md`, One answer on every
  machine).
- `FromSnapshot(Snapshot())` continues exactly, and presentation reads snapshots only (D5).
- The ship is data in ship space, never mesh collision; `Surfaces` is the only door to
  spatial questions (D6).
- The sinking is physics baked from a seeded hit, a pure function of (ship, scenario,
  seed); `SinkSchedule` is the only water authority, answering per cell (D7).
- Bots are players reading a delayed `BotView` (D10).
- Online will be server-authoritative snapshots with client re-simulation (D11).
- `ShoveResolver` takes positions as data and `MatchRunner` is the one loop (D13).
- The game is first person; the elevated camera is only the observer tool (D14).

The port aims at the same behaviour, not the same bits: Godot keeps its vectors in 32-bit
floats and this sim keeps doubles, so digests never match the Godot build's. Parity is judged on
transcripts (who goes out, when, where), not on hashes.

## Decisions new to this repo

- **Unity 6 LTS, HDRP.** The editor version is the one in
  `ProjectSettings/ProjectVersion.txt`; every machine and CI use exactly it. HDRP is chosen
  for the look: its Water System (ocean, foam, underwater, water excluders for a dry
  hull), physically based sky, volumetric fog and physical light units. Targets are
  desktop: Windows and Linux on x86-64; no macOS, web or mobile build.
- **The sim is a plain .NET library.** It lives in `Packages/com.sinkingship.core/` under
  an asmdef with `noEngineReferences: true`, and the same sources build as
  `sim/Core/Core.csproj`, so `dotnet test` runs the whole sim suite with no Unity process.
  Nothing in it may use `UnityEngine`, `UnityEditor`, `System.Random` without a seed,
  `DateTime`, `Stopwatch`, threads, a fused or vector instruction, or `Math`/`MathF`
  anywhere but `SimMath.cs`, which admits only functions that give the same bits on every
  platform: of `System.Math` that is `Sqrt`, `Floor`, `Ceiling` and `Abs` and nothing else.
  The sine, cosine, tangent, arcs and power are the sim's own (`ExactMath`, fdlibm's
  kernels in C#), since the runtime's are its platform's C library's. `make check`
  enforces it.
- **The sim is written in C# 9**, the language this editor's compiler accepts; the .NET
  projects pin `LangVersion` 9.0 so a newer feature fails `make test` and not only Unity.
- **Sim numbers are `double`**, scalars and vector components alike: 64-bit arithmetic is
  the same on Mono, IL2CPP and .NET, and 32-bit is not.
- **Sim maths types are the sim's own** (`Vec2`, `Vec3` and the like, added as the port
  needs them),
  never `UnityEngine.Vector3`: the asmdef forbids it and the server build does not load
  the engine's.
- **One scripting backend for everything that simulates.** Player builds and the server
  use the same backend and the same build, or D4 does not hold.
- **Balance numbers and ships are JSON in `Data/`**, read by both the .NET library and
  Unity. Never constants in code, and never a `ScriptableObject` the sim cannot load.
- **The data owns the form, the art the finish.** Everything the game measures — a
  blocker's footprint, a walkable surface, a height, an opening — is declared in the ship
  data. A model only dresses that envelope: never read gameplay from a mesh, a collider
  or a `Transform`, and the presentation layer uses no Unity physics for gameplay.

## Architecture: the presentation layer

`Assets/Game/` draws the match and decides nothing of it.

- **`MatchLoop` is the only thing that steps the match**: it makes it as `make match`
  does, seats `LocalInputSource` at seat 0 and a `BotInputSource` at every other, and
  steps `MatchRunner` at 30 Hz on an accumulator, keeping the last two snapshots.
  `LocalInputSource` is the only place a key, a mouse or a pad is read (the Input System),
  one quantized `InputFrame` a tick; the pitch never leaves it.
- **`MatchView` reads snapshots and the schedule's pose, nothing live**: her meshes follow
  the pose between two ticks, a seat stands in the space of its piece of her and up the
  frame its piece stands in (`Faces.Up`), and the camera is a seat's eyes, 1.6 m over its
  feet along the world's up with the horizon level — or, detached, where `ViewCameras` has
  it: the free camera or the observer's, each kept in the world on the sim's axes
  (`FreeCamera`, `ObserverCamera`) — or the ghost's eyes (`GhostWalk`), a body of its own
  in a match of one on Surfaces of its own, moved by the sim's `Movement` with `Ghost` set
  (no water, slide, shove or damage), stepped at 30 Hz by the frames it is walked through
  and never in a snapshot, a digest or a replay. No collider, no `Rigidbody`, no
  raycast: a spatial question is `Surfaces`' or the pose's.
- **`Axes` is the one place the sim's axes become Unity's.** The sim is right-handed (x to
  her bow, y up, z to starboard) and Unity left-handed, so the sim's x and z change places:
  Unity's +z is her bow and +x her starboard side. Never convert a vector anywhere else.
- **Every mesh is made from her data at load** (`ShipDrawing`, `HullDrawing`) through
  `MeshBuilder`, which is told the way each face looks and winds it itself. Nothing is
  placed by hand, and no mesh is built on a tick but her railings', when one goes, and the
  props' and the inner water's few quads. Her body is drawn in stretches of `Fittings.Along`
  by `Fittings.Deck`, as her fittings are gathered (`MeshBuilder.ToChunks`), so a camera or
  a shadow draws only what of her it sees. `HullShape` is her drawn shell — each section's
  side, keel to sheer, lofted through every corner — and a deck or a wall that stands past
  it is cut small and brought in onto it (`MeshBuilder.Fit`), so nothing of her inside
  shows through her plating.
- **A face is painted as what it is** (`ShipPaint`), and its corners carry where they are
  on that paint in metres, with tangents (`MeshBuilder`): a flat face is laid out along
  the two of her axes it lies nearest, her shell along her and round her girth, so a
  material's tiling is one over the width of its scan and planks run fore and aft. Her
  shell is shaded as one skin (`HullDrawing`), and her ends are drawn as a ship's — a
  rounded counter under her poop, a bow up to her forecastle — where her data has only
  the pod she floats by (`HullShape.Lift`).
- **A face that looks into one of her cells is indoors** — not one that looks at the strip
  of a cell's box under its roof's eaves, outside its walls (`Eaves`, `ShipDrawing.Indoors`,
  which her models' parts are sorted by too): `MeshBuilder` sorts it into a
  second mesh on the rendering layer `MatchView.Inside`, which the sky does not light (the
  volume profile's indirect lighting controller) and her lamps do — `ShipLamps`, as the
  pose has each room lit, shadowed near the eye and off past `ShipLamps.Reach` of it, a great room's lamps electroliers of as
  many bulbs as light the square each hangs over as a cabin's one lights a cabin — its globe
  one bulb's light, the rest a shaded spot thrown down onto its floor — reaching past its
  corners (`LampPlaces.Great`), its hanging globes swinging as one as she
  turns, heels or lurches (`LampSwing`: one damped pendulum a piece, read off her drawn
  pose; `CaptureRun`'s shots 149 to 151) —, gives it the lining of the room it
  looks into (`ShipDrawing.Line` over `RoomLining`: each room's `RoomKind` by the Godot
  game's rule, `RoomKinds` — its name, else its machinery, else its shape —, and the
  lining that kind and its name take: grey-green plate over chequer plate in her engine
  and boiler rooms, rough timber in a hold, worn steel in a tank, white glazed tile over a
  quarry or chequered floor in a bath or a room of her service, mahogany, walnut or oak
  panelling in her public rooms, cream over a panelled dado on boards or carpet where
  people live, a wall cut along its dado rail and railed along the cut — her shell too,
  where it is a lined room's wall (`MeshBuilder.DadoRail`, `MeshBuilder.Curved`); in no
  room, her cell's), beams under each room's deckhead at its frames as its kind makes them
  — steel, timber in a hold, cased in her fine rooms — and never within a head's height
  of a floor or tread (`DeckheadBeams`), and a cornice where a fine room's walls meet its
  deckhead (`Cornices`; a room's neighbours by `Neighbourhood`; `CaptureRun`'s shots 600
  to 609), and copies it into the sea's excluder, so the HDRP ocean is not drawn inside her.
  Whatever else stands inside her needs its own copy in an excluder — her railings, her
  props, a body, a lamp's globe — or the sea is drawn over it once it is under the
  waterline. The water inside her is `InnerWater`'s: each cell's at the level the pose
  has, from the sim and nothing else, drawn again every frame within `InnerWater.Near` of
  the eye and further off one frame in `InnerWater.Every`, in turn; and `InnerPours`' through her openings, see-through
  and writing no depth, so the excluder of the faces behind it keeps the sea off it. As the eye goes into a cell the `Indoors` volume's
  weight comes up (`MatchView`): indoors' exposure and white balance, over the open air's.
  HDRP's underwater is the sea's and is off in her cells: while the eye is under its cell's
  water (`EyeWater.UnderCell`, by the pose's level) the `Under her water` volume is on —
  a fog of `SceneAuthoring.UnderWaterMetres`, its colour her lamps' in that cell —, and
  the water's paints are two-sided. In a cell her emergency power or nothing lights, a
  cool shadowless light of `EyeFill.Lumens` at the eye, on `Inside` only, fades in, under
  the water too.
- **A model dresses a form her data declares, and is placed by code from that data**
  (`Fittings`). `ModelKit` (an asset `make scene` writes) holds every mesh of every
  `Assets/Art/Models/NAME/NAME.fbx`, each named `PART.FINISH`, and one material to each
  `Finish` — her own paints where a finish is one of them. A part is set down at a place
  in her ship space by the axes it was modelled along (`Fittings.Stand`), scaled along
  them where the data's size is not the model's — a tread drawn out to its stair's width,
  a frame laid from short pieces to its doorway's height — and laid out on its paint again
  from where its corners come to lie, so nothing is stretched; everything that never moves
  is gathered into a few meshes at load, sorted indoors or out and copied into the sea's
  excluder as her body's faces are. One family to a file, each taking the `ShipLayout` it
  dresses from the `Fittings` it is given and hanging under the node it is given — the
  whole ship's or a piece's: `LampPlaces` and `LampFittings` (a lamp under its deckhead or
  on a wall, as `ShipLamps` makes it), `DeckLightPlaces` and `DeckLights` (the Godot
  game's deck lights: a caged lamp over each door out onto an open deck — a deck before
  the door, not a gap in the walls along her side with the sea beyond —, a helm's red and
  green sidelights in their screen boards, a stern light on her taffrail; each a light in
  lumens on the open air, burning as the cell it is wired from is lit, out once that
  cell's water reaches it; `CaptureRun`'s shots 134 to 139 at a dusk staged for them),
  `DoorFittings` (a doorway is a gap between two
  walls with a wall over it; steel to the weather and the working spaces, wood between
  rooms people live in, the watertight ones' leaves `StructureView`'s to slide),
  `StairFittings` (a stair to each ramp's rise, run and width, its handrails standing for
  the stepped boxes her data holds a body on it by, which are not drawn), `PortFittings` (her
  structure's portholes and windows: fittings on a wall, no hole cut; a pane seen from inside her
  with the open air behind it shows the day, `Finish.Daylight` — `Pane.shadergraph`, written by
  `tools/shaders/pane_graph.py`: the sky's light as HDRP's ambient probe has it the way the pane
  looks out, the sea's green under the sea's face, so it follows her heel and the hour; over each pane that
  can break its broken look, set down apart — `Fittings.Apart`, hung hidden — for
  `BrokenGlass` to show), `FurnitureFittings`
  (each low box `RoomFurniture` finds on a room's floor, by the Godot game's rule, as the
  table, seat, counter, range, stores or berth its shape and its room say, filling the box;
  `ShipDrawing` draws those boxes no more), `GearFittings` (each blocker her data names for
  a piece of her gear — a capstan, a crane, a winch, the windlass, a cable holder, the docking
  wheel — or a part of one, the part's model filling it, a crane's house facing its jib) and
  `DeckFittings` (each low box `DeckFurniture` finds on an open deck, by the Godot game's
  rule, as a hatch under its tarpaulin, a skylight, a seat locker, a bench or a towing post;
  a long one so many bays), `MooringFittings` (on the open deck at each of her ends,
  `EndDeck`: her anchor cable from each cable holder to its hawse pipe, or hawse to
  spurling pipe, a fathom at a time; a pair of bitts and a coil of line either side, where
  they lie bare and clear of a seat's start or a boarding ladder: none of it a blocker, all
  of it under a step), `RigFittings` (her halyards from each crosstree arm to its cleat,
  her stays from mast to spar, a two-masted ship's aerial and a cargo derrick over each hatch
  a mast works, every line a body's height and jump clear of what a body stands on under it,
  else not drawn; the one family `MatchView` dresses with her rules — and on a ship under sail,
  no funnel and a mast twice her breadth (`SailRig`), a barque's rig in their stead: tops,
  yards with their sails furled and their lifts on all but her aftmost mast, a spanker's boom
  and gaff on that, shrouds with ratlines and backstays down to deadeyes on channels at her
  side, stays forward to the next mast and out to a bowsprit and jib-boom, no steaming light
  and no screw at her stern) and `MachineryFittings`
  (each machinery box `Machinery` finds in an engine room, a stokehold or a boiler room, by
  the Godot game's EngineRoom and LinerBoiler: an engine in cylinders' bays, a condenser, a
  pump, a Scotch boiler fired from its aisles, every corner brought in onto her drawn shell
  where her data's box stands past it (`Fittings.Fit`, `ShipDrawing.Fitted`); boilers set in a stokehold's forward
  bulkhead — each front's furnaces glowing in the `Fire` finish and throwing one warm,
  wavering, shadowless spot into its stokehold, dimmed and put out as the water of its cell
  comes up to its grate, with a puff of steam (`Furnaces`, `FurnaceFires`,
  `MachineryPlanner`; `CaptureRun`'s shots 500 to 502) —, and on those rooms' walls — read as
  `RoomSides` — pipes, a gauge board, fire buckets and a bunker's coal face), `HoldFittings`
  (a hold's frames, stringers and racks of stowed cargo over a head's height up its hull
  sides, a lower space's frames; the Godot game's CargoHold and LowerSpaces), `LowerFittings`
  (her shaft on its plummer blocks, her steering engine and quadrant, her chain lockers' bins,
  a tank, each filling its box), `VehicleFittings` (a car deck's lane lines broken round
  its stairs, lashing points, stiffeners, hose boxes and its notices, the Godot game's
  VehicleDeck) and
  `CabinFittings` (the walls of the rooms people sleep in, read as `RoomWalls` — the Godot
  game's wall runs, their doorways and the room beyond each —, by its CabinDressing and
  LinerBerths: a berth slung on chains over a head's height, a stateroom's upper berths on
  their posts, a berth folded flat, a washstand, a locker, a coat, a picture, a luggage rack
  and curtains at the windows, each flat on a stretch of wall nothing stands before, no door's
  leaf among it), and `CorridorFittings` (her passages and first-class corridors, by the
  Godot game's RoomDressing._passage, Handrail and signs: a teak handrail on brass brackets
  at a hand's height along each long wall, up its stairs and broken at each door's leaf, a
  lifebelt, fire buckets over a head's height, and over each doorway out of one an enamel
  plate naming the room beyond in the player's language, lettered from `SignFont`, the
  glyphs of Playfair Display `make scene` bakes into `Assets/Art/Signs`: a quad a letter,
  gathered with the rest in the `Letters` finish), `PublicFittings` (her dining saloons,
  public rooms and grand staircase's landings, by the Godot game's LinerDining and
  LinerPublic and each room's name: pilasters from floor to deckhead, gilt capitals in the
  first-class saloon, sconces, gilt mirrors, a sideboard, a serving hatch, a clock, a notice
  board, glazed bookcases in the reading room, baskets of green in the café, the landings'
  carved clock panel, a chandelier round each of `LampPlaces`' lamps in a great room, and the
  boat-deck landing's glass dome; the coffered deckheads are left to her beams), and
  `ServiceFittings` (her baths, squash court, rooms of service and wheelhouse, by the Godot
  game's LinerBath, LinerSquash, LinerService and HelmDressing: the swimming bath's pool
  drawn in its box — tiled sides, a rim, blue-tiled water, its steps' handles — and a blue
  course of tile; the Turkish bath's blue dado in green borders, arched niches, a frieze and
  a brass lantern round each lamp; the squash court's red lines and its gallery's front; a
  galley's racks of pans, a dresser and fire buckets; a gymnasium's wall bars, mirror and
  plaque; an office's pigeonholes and a post office's mail sacks; a wheelhouse's wheel
  between binnacle and telegraph, voice pipes and a chart case; tiled in the `Faience` and
  `Celadon` finishes). A model is never
  read for the match, and nothing is placed where her data has nothing to carry it.
  Her hung lifeboats are the one fitting that moves (`HungBoats`, the Godot game's
  lifeboat runs): a run of boats beside each open, unrailed long edge of a deck standing a
  boat's headroom over the deck beneath, the boat model at a lifeboat's length under the
  boat davit's model turned out over the side, each run swinging plumb about its davits'
  heads as she lists, a lurch setting it going and her boats' list limit laying it in
  against her (`BoatSwing`); `CaptureRun`'s shots 310 to 312.
- **The scene is code**: `Assets/Game/Editor/SceneAuthoring.cs` writes `Match.unity`, the
  paints in `Assets/Art/Materials/` — each a line: which scanned set, how many metres to a
  tile, what tint —, the volume profiles `MatchSky` and `MatchIndoors`, the camera's frame
  settings and what the look needs turned on in the HDRP assets (`make scene`). Nothing of
  HDRP's global settings is edited: the camera overrides its frame settings itself.
- **A seat is drawn as a person** (`SeatFigures`, one `SeatFigure` a seat, from the
  `FigureKit` asset `make scene` writes): the rigged person of `Assets/Art/Figures`, a
  Unity humanoid, dressed as its seat's `FigureLook` has it — one of three sets of clothes,
  a cap or none, one of three skins, and the seat's colour as its coat or shirt —, stood by
  `MatchView` where the two snapshots have the seat (feet on the sim's point, turned by the
  sim's look) and posed from the seat's entry and nothing else (`FigureMoves`, the Godot
  game's `BrawlerAnimation`): standing, walking or running by how fast the sim has it
  going — a stride as long as the ground covered, so no foot skates —, in the air, landed,
  staggered, winding up, shoving, braced, on all fours where the sim has it crawl, climbing,
  treading water or swimming with the sea's face at its collar. Every clip is under one
  mixer of Unity's Playables, weighted and timed by the figure; no clip moves its root, and
  no state machine decides anything. The seat looked out of and a seat that is out are not
  drawn (the Godot game's rule). A figure is on the rendering layers of where it stands,
  and a capsule of the sim's body about it is its copy in the sea's excluder.
  Past about seven metres a figure is drawn in its thinned meshes (`_LOD1`, a `LODGroup`).
  A shove coming is drawn on it from the same entry (`SeatCharge` by `ChargeLook`, the Godot
  game's `BrawlerCharge` and `Brawler`'s hands and marks): its hands glow on its skin — the
  skins' emissive map is `HandsGlow.png`, where the hand bones move the skin, which `make
  scene` works out — through a wind-up, throbbing through a charge and flaring as the shove
  lands; a charge held streams sparks off its fists and shoulders and, at a walk, speed
  lines behind it, particles of its own riding the body; and a bonus held is a band round
  its chest in its kind's colour, one a kind, on the line from its hips to its neck.
  `CaptureRun` stands figures for its pictures the same way (`MatchView.Staged`, with a
  charge, a walk and bonuses: shots 167 and 162).
- **The seat looked out of has its own arms before its eyes** (`FirstPersonArms`, the Godot
  game's `FirstPersonArms`): its person again, dressed as its `FigureLook` (its coat, its
  skin), only its body and clothes kept and its head drawn at nothing, hung from the eyes
  by its shoulders and held upright under them. Its poses are its own, framed for the eye
  (`ArmPoses`: fists low at rest, drawn up in a wind-up, palms out in a shove, a guard in a
  brace, knocked aside, spread in the air, a breaststroke, a climb), read off the seat's
  entry and nothing else; each hand is put at its place by the humanoid's own reach
  (`ArmsJob`, an animation job over the standing clip), its fingers closed by the rig's
  muscles. No pose covers the crosshair, the prompt under it or the readouts. It is drawn
  squashed toward the eye (`ArmPoses.Squash`), so no wall within a body's radius cuts it,
  casts no shadow, and keeps the sea off itself inside her. It shows only from a seat's own
  eyes — not a station's, a detached view's or the menu's, nor once the seat is out —, and
  `CaptureRun` poses it for its pictures (`MatchView.StagedArms`, shots 90 to 95 and 166).
  A shove coming glows on its hands at a quarter of a figure's, through its skin's own colour, and a charge's sparks rise off its
  fists and spread away from the eye, never back through it (`SeatCharge`).
  `--capsules` (`make capture CAPSULES=1`) draws the capsules instead, to time what the
  people cost.
- **A brace scuffs the deck under it** (`BrawlMarks`, the Godot game's): while a seat's
  entry has it bracing, grounded on a floor of her whole ship that is no stair and out of
  the sea, a decal lies at its feet over the arc its brace covers — a dark smudge, skid
  marks dragged toward the feet, a pale ragged crescent at the far edge, one picture worked
  out in code —, turned by the seat's look and fitted short of a wall, a railing or the
  floor's edge (`Surfaces`), again only as the body moves or turns. One to a seat, never
  the seat looked out of; under her node, so it follows her pose; on the rendering layer
  `MatchView.Trodden`, which only her body's meshes and the decks `StructureView` draws
  carry, so it never lies on a person, a rail or a crate. Read off the snapshots alone,
  and cleared as a replay is sought (`SinkingFx`); `CaptureRun`'s shot 96 is two bots
  braced on her bridge.
- **Online is a session that outlives the scene** (`OnlineSession`, the Godot game's
  OnlinePlay): the menu's Online opens the Online screen (`OnlineMenu`: the server, this
  machine's own at first, a name, Create a room, Join by its code — typed, or a letter at a time pressed and turned on a pad (`CodePicker`) —, Quick game), whose
  choice is checked as an `OnlineLink` before a session dials it; while the session holds
  a room the menu shows it (`RoomScreen`, its words `RoomText`), and the host's Start has
  the server begin the match, which `MatchLoop` plays on a scene loaded for it — the
  session's `RemoteMatch` stepped at 30 Hz in place of the runner, nothing pausing it.
  Every presenter asks the loop for the match's sim, tick and end (`MatchLoop.Sim`,
  `Tick`, `Over`), never the runner, so both play the same. The results' Play again goes
  back to the room and Menu leaves it; the session's end, whatever it was, takes the scene
  back to the Online screen with its sentence. The flags `--connect`, `--create`,
  `--room` and `--name` start one from the command line; with `--autoplay` a bot plays
  that seat instead, headless and with no scene (`OnlineAutoplay`, a dev tool: `-batchmode
  -nographics`, its lines in the player's log), the room's creator starting the match once
  `--start-at=N` players are in, and the game quits as the match ends, 0, or as anything
  goes wrong, 1. A correction of the local seat's prediction is drawn away over the net
  rules' `correction_time` (`CorrectionSmoother`, D12): its body and eyes where they were,
  closing on the prediction; the sim never sees it.
- The Godot game's `scenes/match/` is the reference for what a presenter reads from a
  snapshot; its art code is not ported.

## Realistic look

- Real units: 1 unit = 1 m, real-world sizes for doors, rails, steps and people.
- Physical lighting: HDRP physical light units — the sun in lux, a lamp in lumens at its
  filament's colour, a globe in nits —, a physically based sky, exposure automatic from the
  scene within limits and never a hand multiplier.
- **A time of day** (`TimeOfDay`, `SkyClock`, `Dusk`): the afternoon — the look as tuned, the
  default — or the Godot game's dusk, picked in the menu's Custom match, on the settings'
  Graphics page (`GameSettings.timeOfDay`) or by `--time=`; a capture is the afternoon's
  unless told. The dusk is the scene's own sun set low off her port bow and lowered as the
  Godot game's gloom comes (`Dusk.GloomAt`, from the loop's tick and the schedule's end and
  nothing else), so the physically based sky reddens and dims it; and the `Dusk` volume
  (`MatchDusk`, `SceneAuthoring`) over the open air's: the exposure let open toward its
  last light, and its haze, reaching as far as her length asks. No sim, snapshot, digest or
  replay knows of it: a replay is seen at the time the settings have.
- **Surfaces are scanned, photo-sourced PBR materials under CC0** from Poly Haven
  (polyhaven.com) and ambientCG (ambientcg.com; its photogrammetry sets, not its
  procedural ones): the highest-fidelity sources that may be redistributed. Nothing else:
  no store asset, no AI-generated texture or model, nothing whose licence is not CC0.
  Every set is a line in `tools/fetch_textures.py` — which fetches it and packs it to
  HDRP's base, normal and mask maps (`make textures`) — and a row in
  `Assets/Art/SOURCES.md` (name, URL, author, licence, date fetched, what it is used on),
  in the PR that adds it. Two maps are derived from those scans (the slow blotches laid
  over large surfaces against tiling, the rust of the waterline decal) and one is
  arithmetic (the ripples of the water in her rooms); `SOURCES.md` says which.
- **Sounds may come from any source whose licence lets them be bundled** (the owner's
  rule): CC0 first; every file is a row in `Assets/Art/SOURCES.md` with its source, author
  and licence, in the PR that adds it. The first set is the Godot game's, all CC0.
- Texture budget: 2K maps, 4K only for the two or three largest surfaces if it shows; the
  whole of `Assets/Art/Textures` under about 250 MB of LFS (it is 35 MB). Texel density is
  real: a set is laid as wide as its scan was.
- **Models are made in Blender** (4.5; its files open in 5.x), in the live Blender through
  the Blender MCP and judged there with `look` before they are exported: no generator, no
  asset library, no store asset. A model is `Assets/Art/Models/NAME/`: `Source~/NAME.blend`,
  the source — in a folder Unity does not look into, since Unity imports a `.blend` it
  sees by starting a Blender —, and `NAME.fbx` beside it, the only thing the game imports,
  written by `tools/export_model.py` and never by hand (`make models` writes every one
  again). The scripts that built the first of them are kept in `tools/models/` (`kit.py`
  is what they share): exec one in Blender to rebuild its file, then export. A model's
  file is its parts: a part is an Empty — its pivot, where the game places it: a leaf's
  hinge pin, a lamp's mounting face — and under it a mesh to each finish, named
  `PART.FINISH`; metres, Z up, a part on a wall standing out of it toward -Y. The export
  leaves no scale and no turn on a node: a point (x, y, z) of a part in Blender is
  (x, z, y) in the mesh the game reads (`FittingsTests` holds it to that). Every part is
  modelled to the size most of her data has and fitted to the rest at placement, so a
  model's dimensions are in its script and in the `…Fittings` class that places it, both.
  `Assets/Art/SOURCES.md` lists the models; a model carries no texture of its own.
- **People are MakeHuman's, dressed and moved from CC0 sources**: the one exception to
  "modelled here", decided with the owner, since a believable body and face are not made
  in an afternoon. The body, its rig, its skins, eyes, hair, clothes and shoes are
  MakeHuman's own system assets (CC0), put together in Blender with MPFB (MakeHuman Plugin
  For Blender, a GPL tool whose output carries no licence of its own); the clothes are
  theirs, sorted into parts and written again as weave under a tint, so a seat's colours
  are the game's and the cut is plain enough for 1912; the flat cap and the braces are
  modelled here. The moves are the Quaternius Universal Animation Library's (CC0),
  retargeted by Unity's humanoid rig, and where it has none — a wind-up, a shove, a brace,
  a stagger, a crawl, a climb — keyed here. No Mixamo, no store asset, no generator: a
  community MakeHuman asset is used only if its own file says CC0. A figure is
  `Assets/Art/Figures/NAME/`: `Source~/NAME.blend`, `NAME.fbx` and `Textures/`, built by
  `tools/figures/` (`person.py` makes the file from nothing, `tools/fetch_figures.py`
  fetches what it needs by pinned address and checksum) and written by
  `tools/export_figure.py` (`make figures`); the library's file is committed as it came,
  `Assets/Art/Figures/moves/`. A figure, unlike a model, carries its own textures: skin
  and clothes are unwrapped, not tiled. Its size is the sim's: the crown of a bare head at
  `body_height`, eyes at the camera's 1.6 m.
- **Rendering is HDRP's high-fidelity tier without hardware ray tracing** (chosen when
  the owner's main machine was thought to be a Mac; it is a Windows gaming PC, and ray
  tracing as an option there is open): screen-space global illumination
  and reflections, contact shadows, high-quality shadow filtering, volumetric clouds and
  fog, the physically based sky, the Water System with foam at its finest simulation,
  temporal anti-aliasing, ACES tonemapping, a mild bloom. `SceneAuthoring.cs` is where
  each is turned on and how far.
- The sea is the HDRP Water System; the water inside the ship is drawn per cell from
  `SinkSchedule` and nothing else decides where water is.
- Period reference is the 1912 liner documented in `../sinking_ship/docs/titanic-1912.md`.
- A look change is judged on captures from the running game, never on the editor's scene
  view; keep the same stations' captures from before the change beside the new ones.

## Conventions

- C# with nullable reference types on (the package's `csc.rsp` turns them on for Unity),
  block namespaces (C# 9 has no file-scoped ones), one public type per file named for it,
  `PascalCase` types and members, `camelCase` locals. `make format` settles whitespace.
- Unity owns `.meta` files and GUIDs: commit every `.meta`, never write or edit one by
  hand, and move an asset with its `.meta`.
- Binary assets (textures, models, audio, `.blend`) go through Git LFS; `.gitattributes`
  lists the patterns. Add a pattern before the first file of a new type.
- Sim tests are NUnit in `sim/Core.Tests`, seed their RNG, and every bugfix comes with a
  failing test the fix makes pass. Unity-side tests use the Unity Test Framework, edit
  mode first.
- Small, focused commits with a present-tense imperative subject (`Add water level`).

## Working here

- Finished work ships without being asked: branch, push, open the PR as a draft at the
  first commit, mark it ready and merge it when CI is green (`sh tools/merge_pr.sh N`, which
  refuses a draft, a conflict or a check not passed). A red PR gets fixed, not merged.
- Every session works in its own worktree
  (`git worktree add ../sinking_ship_unity-worktrees/<slug> -b <branch> origin/main`),
  never in the main checkout, and never stashes. A Unity worktree needs its own `Library`
  import, which takes minutes and gigabytes: sim-only work needs no import at all, so
  open the editor only for work that draws.
- One Unity editor per project folder; batch-mode runs fail while an editor has the same
  folder open.
- Every Unity job of the Makefile (import, scene, test-unity, build, a capture's player)
  queues for this machine's shared slots (`tools/unity_lock.sh`, its header says how), so
  several sessions' jobs never run it out of memory: start them and wait.
  `CAPTURE_EXCLUSIVE=1` takes every slot, for frame times.
- Issues live in GitHub Issues on `hanscanonico/sinking_ship_unity`, driven with `gh`.

## Bootstrap

In order; each is its own PR.

1. ~~Port the sim by the rules in `docs/porting.md`, one issue per slice: ship data as JSON exported from `../sinking_ship/data/ships`, `Surfaces`,
   `SinkSchedule`, `MatchRunner`, then bots, which `make match` seats.~~ Done.
2. ~~The first scene: one ship drawn from her data under an HDRP sky and sea, first person.~~ Done.
