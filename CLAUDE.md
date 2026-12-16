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

- **The sim** (`Packages/com.sinkingship.core`, built as `sim/Core/Core.csproj`): every file
  of the Godot game's `core/`, `ai/` and `net/` but its WebSocket, held to the Godot game's
  answers by golden tests; `make match` plays one match headless, every seat a bot. Beside
  it `WebSocketTransport` (`Packages/com.sinkingship.socket`: threads, so not in the sim)
  and the server, `sim/Server` (`make serve`). Not ported: the bulk of the bodies' Godot
  tests that play a `MatchSim`.
- **The data**: `Data/` is the game's own, JSON with its `.po` files, begun as the Godot
  game's `data/**/*.tres` and parted from it since; `sim/Core.Tests/Reference/` that export
  frozen, the reference the tests held to the Godot game read; `sim/Core.Tests/Fixtures/`
  its tests' fixtures.
- **The game**: `Assets/Scenes/Match.unity`, drawn by `Assets/Game/`: any ship of
  `Data/ships` under an HDRP sky and ocean, a match in first person (you at seat 0, bots at
  the rest), with its HUD, menus, settings, replays, online rooms, sound, three languages
  and the sinking's effects.

## Where to read more

- Before porting or changing a file of the sim: `docs/porting.md` (the rules; what waits)
  and `docs/sim.md` (every type of the sim, the data, which goldens hold what).
- Before drawing anything or changing `Assets/Game`, `Assets/Art` or the scene:
  `docs/presentation.md` (what the game has, how it is played and captured, how the match
  is drawn, the `Fittings` families, the look's rules and where its art comes from).

Do not describe a command in this file before it runs.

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
make match SEED=7 SHIP=trawler FAST=1    # another ship, her sinking on the fast clock (SEATS=, SCENARIO=, HIT=, BONUSES=0, SECONDS=, STOP=mm:ss)
make serve                              # the game's rooms served over WebSocket, headless, on Data/net/server.json's port (PORT=, BIND=0.0.0.0, MATCHES=N then quit, SEED= repeating seeds); Ctrl+C stops it
make crowd PLAYERS=16 PER_ROOM=8 SHIP=titanic  # headless players against a `make serve` (SERVER=ws://…), a thread a room, reporting the host's rate, stalls and refusals they see (QUICK=1, BOTS=1, SEATS=, SECONDS=60, EVERY=5, STAGGER=)
make match SEED=1701 TRACE=out.trace     # the same, with every tick's running digest and every seat's frame written to a file, to find the tick two builds part on
make census SHIP=titanic SEEDS=1..200    # how a ship's sinkings go over many seeds, the must-sink rule's choice for each: a line a seed (its way down, its wounds), then the census; fails where one way takes over MOST= (0.4) of them (SCENARIO= another setting)
make goldens PYTHON=python               # write sim/Core.Tests/Golden/*.txt, one file for every platform, from what the golden tests print here; RUN=<verify run id> writes what CI printed in that run
make check                               # the engine-free rule over Packages/com.sinkingship.core (tools/check_engine_free.sh)
make format                              # dotnet format over the sim and its tests; format-check only verifies
make import UNITY="/path/to/Unity"       # import this checkout in batch mode and compile every assembly; ends on "import: PASS"
make textures PYTHON=python              # fetch the CC0 sets of Assets/Art/SOURCES.md from Poly Haven and pack them for HDRP into Assets/Art/Textures (tools/fetch_textures.py; needs Pillow; SETS="deck_planks …" for some)
make models BLENDER="/path/to/blender"   # write every Assets/Art/Models/NAME/Source~/NAME.blend out again as its NAME.fbx (tools/export_model.py; Blender 4.5; MODELS="lamps doors" for some); ends on "models: PASS"
make figures BLENDER="/path/to/blender"  # write every Assets/Art/Figures/NAME/Source~/NAME.blend out again as its NAME.fbx (tools/export_figure.py); ends on "figures: PASS"
make scene UNITY="/path/to/Unity"        # rewrite Assets/Scenes/Match.unity, its paints, its model kit, its figure kit and its volume profiles from Assets/Game/Editor/SceneAuthoring.cs; ends on "scene: PASS"
make test-unity UNITY="/path/to/Unity"   # the edit-mode tests under the editor's Mono: the golden match, the maths table and the data's numbers against the goldens of every platform (FILTER=RoomSpaceTests only those it names); ends on "test-unity: PASS"
make build UNITY="/path/to/Unity"        # a Windows player in Build/Windows (Mono), Data copied into its StreamingAssets; fails on a player built without its scripts (DEV=1 a development player); ends on "build: PASS"
make desktop                             # that player copied to "Last One Dry" on the Desktop, to start with a double-click, built first unless Build/Windows holds one of this checkout (REBUILD=1, DEST= another folder); ends on "desktop: PASS"
make play SEED=7 SHIP=trawler            # the game from a terminal: that player on the match asked for, built first when there is none (SEATS=, SCENARIO=, FAST=1, BONUSES=0, WATCH=1, AUTOPILOT=1 a bot playing your seat, LANGUAGE=fr, TIME=dusk, W= H= a window, REBUILD=1, FRESH=1 rebuilt when not of this checkout; CONNECT=ws://HOST:PORT CREATE=1 or ROOM=CODE, NAME= to play online)
./play SEED=7                            # the latest game: on main, fast-forwarded to origin/main first, then make play FRESH=1 with the same arguments (from PowerShell too, by play.ps1)
make capture                             # that player shoots itself into captures/ at a few moments of a match, with captures.txt (SEED=, SHIP=, LATE=seconds, FAST=1, TIME=dusk, LANGUAGE=fr, English unless told, W= H= the window, CAPTURES=folder, SHOTS=50,51 only the shots whose names begin so, MINUTES=60 before a player still running is stopped, MAXGB=10 before one that grows is; a player whose scripts are missing is stopped at once); ends on "capture: PASS"
make bench                               # that player times a match's load and SECONDS (30) of its frames, VSync and the cap off, as its load: and bench: lines (SHIP=titanic, SEED=1701, W= H=, FAST=1, TIME=dusk unless told; LATE=seconds of her match played ahead first; MENU=seconds the menu stands before it plays her, her load timed from the Play; every slot of the machine's queue; COSTS=1 then weighs each costly part of the look, the match held); ends on "bench: PASS"
make export-data GODOT="/path/to/godot"  # rewrite the reference, sim/Core.Tests/Reference/, from the Godot game's data/**/*.tres (GODOT_REPO=../sinking_ship); ends on "export: PASS"
make export-fixtures GODOT="/path/to/godot"  # rewrite sim/Core.Tests/Fixtures/ from the Godot game's tests/fixtures the same way
```

CI (`.github/workflows/verify.yml`) runs `make verify` on every PR and on `main` as eleven
jobs side by side: `gates` (check, format-check; the only job that runs the analyzers),
`quick 1`, `quick 2`, `slow 1`, `slow 2` (`make test-quick` and `make test-slow` by
`HALF=`), and `bots`, `long`, `matches`, `brains`, `stairs`, `walks` (each its
`make test-…`), each kept to about a minute, half of it checkout and build. Fixtures run
side by side, a fixture's own tests in order (`sim/Core.Tests/Parallel.cs`), under the
server GC without tiered compilation: lock what tests keep in statics, and give a fixture
that cannot share the machine `[NonParallelizable]`. A test's `[Category("…")]` picks its
job as the Commands above describe each (`Bots`, `Long`, `Matches`, `Brains`, `Stairs`,
`Walks`, `Slow`); a test of two runs in the later of this list. Jobs print each test's
time (`TIMES=1`); a runner takes half as long again on a bad day, so when a job stays past
a minute and a half, move a class to a job with room, move a letter between halves, or add
a job. Nothing merges until all eleven are green on the PR head (`gh pr checks N --watch`).

A match's digests are recorded once for every platform and runtime
(`sim/Core.Tests/Golden/NAME.txt`, `[Category("Golden")]`): Windows, Linux and the
editor's Mono are held to the same file. A change that moves them re-records them with
`make goldens` (a change to `Data/` moves `data_numbers.txt`, every number of the data as
it is read), and CI must then pass on
what this machine wrote. A failing golden prints the text it worked out into the run's
log: when CI fails on a golden that passes here, two platforms have parted — a
determinism bug to find (`make goldens RUN=<that run>` writes CI's text to diff,
`make match TRACE=` finds the tick; `docs/porting.md`, One answer on every machine),
never a second golden to record.

The gates that start Unity run in `.github/workflows/unity.yml`, one job `editor` on the
owner's Windows machine as a self-hosted runner (labels `self-hosted`, `windows`, `unity`;
its licensed editor, checkout and `Library` kept between runs): `make import`, then
`make test-unity`, then a check that the editor left the checkout as it found it (the
emptied `m_RuntimeSettings`, a dropped line of `GraphicsSettings.asset`, a `.meta` nobody
committed). It runs only while that machine is on, one job at a time, its logs the run's
`unity-logs`; with the `Library` kept the import is seconds and the job about a minute, and
thousands of imports in `import.log` ("Imports: total=") on a small change mean the
`Library` was lost.

`make export-data` and `make export-fixtures` need the Godot engine the game runs on and
its imported checkout, which they only read; unchanged data re-exports with no diff. From
a worktree, give `GODOT_REPO` as an absolute path. `tools/godot_goldens/` holds the scripts
that print what the real engine answers, for the tests that hold the sim to it.

`make verify` needs only the .NET SDK. Run `make import` as well whenever a `.cs`, `.asmdef`
or package file is added, moved or removed under `Packages/` or `Assets/`: Unity writes the
`.meta` files then, and it is the only compiler that proves the code builds for the game.

`UNITY` is the editor named in `ProjectSettings/ProjectVersion.txt`; on the Windows
machine `C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe`, which is what
`UNITY` is when it is not given and that file is there. That machine has the Windows and
WebGL build modules only: add the Linux module in Unity Hub before the first build for it. The .NET SDK there is 10.0 (`C:\Program Files\dotnet`).

To play: Play on `Match.unity` in the editor, or `make play` (its flags, keys, replays and
observer views: `docs/presentation.md`, Playing). `make capture` is how a look is judged:
it needs a `make build` of the head it shoots (seven minutes the first time, three after);
read its PNGs and hold each to its line in `captures/captures.txt` (Captures, there).
`make bench` is how a change made for speed is, on the same seed before and after it (Speed, there).

`Packages/manifest.json` is kept to what the game uses and one tool, `com.unity.pipeline`
(the Unity CLI driving an open editor: `docs/presentation.md`, The Unity CLI), its runtime
server off so a player carries none of it. Remove in the same PR any package the editor
adds on its own (it added analytics, purchasing and the 2D set at creation).

### Unity gotchas

- `make scene`, `make test-unity` and `make build` each start an editor on this folder:
  run them one at a time and with no editor open on it. One Unity editor per project
  folder; batch-mode runs fail while an editor has the same folder open.
- Every Unity job of the Makefile (import, scene, test-unity, build, a capture's player)
  queues for this machine's shared slots (`tools/unity_lock.sh`, its header says how), so
  several sessions' jobs never run it out of memory: start them and wait.
  `CAPTURE_EXCLUSIVE=1` takes every slot, for frame times.
- A batch run of the editor (`make import` too) has been seen to empty the
  `m_RuntimeSettings` list of
  `Assets/Settings/HDRPDefaultResources/HDRenderPipelineGlobalSettings.asset` and drop
  lines from `ProjectSettings/GraphicsSettings.asset`: look at `git status` after every
  Unity run and `git checkout` both unless the change is one you made (`make build` does
  it itself when neither had a change before it).
- A `Library` whose imports have gone bad (HDRP throwing "Blitter is already initialized"
  every frame, "Failed to load 'VirtualArtifacts/…'") is rebuilt by closing the editor,
  deleting `Library` and running `make import`.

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
floats and this sim keeps doubles, so digests never match the Godot build's. Parity is
judged on transcripts (who goes out, when, where), not on hashes.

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
  needs them), never `UnityEngine.Vector3`: the asmdef forbids it and the server build
  does not load the engine's.
- **One scripting backend for everything that simulates.** Player builds and the server
  use the same backend and the same build, or D4 does not hold.
- **Balance numbers and ships are JSON in `Data/`**, read by both the .NET library and
  Unity. Never constants in code, and never a `ScriptableObject` the sim cannot load.
- **`Data/` is the game's own; the Godot game's is the reference.** The Godot export is
  frozen in `sim/Core.Tests/Reference/` (`make export-data` writes there, never to
  `Data/`), and `ReferenceDataTests` lists every way `Data/` parts from it. A test held to
  the Godot game's answers — its goldens, a ported test of a ship or rule the game has
  since changed — is marked `[Reference]` and reads the reference's data and rules
  (`TestData.AsReference`); every other test, the game and our own goldens
  (`sim/Core.Tests/Golden/`) read `Data/`. A rule the game changes keeps the reference's
  behind a switch of its config those tests turn on (`docs/sim.md`, The reference).
- **Every match is played for survival**: a lone seat left plays on until her sinking is
  over. The Godot game's battle royale, over once one seat was left, is the reference's
  alone (`MatchConfig.LastStanding`). The small Titanic is no ship of the game's fleet; the
  reference keeps her for its tests.
- **The data owns the form, the art the finish.** Everything the game measures — a
  blocker's footprint, a walkable surface, a height, an opening — is declared in the ship
  data. A model only dresses that envelope: never read gameplay from a mesh, a collider
  or a `Transform`, and the presentation layer uses no Unity physics for gameplay.

## The presentation layer in short

`Assets/Game/` draws the match and decides nothing of it (`docs/presentation.md`, whole).

- `MatchLoop` is the only thing that steps the match, `LocalInputSource` the only place a
  key, a mouse or a pad is read, and `MatchView` reads snapshots and the schedule's pose,
  nothing live.
- No collider, no `Rigidbody`, no raycast, no Unity physics for gameplay: a spatial
  question is `Surfaces`' or the pose's.
- **`Axes` is the one place the sim's axes become Unity's.** The sim is right-handed (x to
  her bow, y up, z to starboard) and Unity left-handed: Unity's +z is her bow and +x her
  starboard side. Never convert a vector anywhere else.
- **The scene is code**: `Assets/Game/Editor/SceneAuthoring.cs` writes `Match.unity`, its
  paints, volume profiles and frame settings (`make scene`); never edit the scene by hand,
  so a change to it is a diff there. HDRP's global settings are never edited.
- Every mesh is made from her data at load. **A model dresses a form her data declares
  and is placed by code from that data** (`Fittings`): a model is never read for the
  match, and nothing is placed where her data has nothing to carry it.
- **Where art may come from.** Textures: scanned, photo-sourced CC0 sets from Poly Haven
  and ambientCG (its photogrammetry, not its procedural sets), each a line in
  `tools/fetch_textures.py`. Sounds: any licence that lets them be bundled, CC0 first.
  Models: made here in Blender (no generator, asset library or store asset). People:
  MakeHuman's CC0 assets through MPFB, moved by the Quaternius library (CC0); no Mixamo.
  Never an AI-generated texture or model. Every texture set, sound and model is a row in
  `Assets/Art/SOURCES.md`, in the PR that adds it.
- A look change is judged on captures from the running game, never on the editor's scene
  view, with the same stations' captures from before the change beside the new ones.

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
- Every session works in its own worktree (`git worktree add
  ../sinking_ship_unity-worktrees/<slug> -b <branch> origin/main`), never in the main
  checkout, and never stashes. A Unity worktree needs its own `Library`
  import, which takes minutes and gigabytes: sim-only work needs no import at all, so
  open the editor only for work that draws.
- A worktree is removed when its work is done, a baseline or review checkout too
  (`git worktree remove --force`): each holds gigabytes of `Library` and `Build`, and the
  disk has filled with them before. Logs, captures and scripts of a session go in its own
  scratch directory, never loose in `../sinking_ship_unity-worktrees`.
  `sh tools/prune_worktrees.sh` (which `merge_pr.sh` runs after merging; `-n` only lists)
  removes every worktree already in `main` or on a merged or closed PR's branch, and the
  loose files there, keeping any with work git lacks, a process running from it, or a
  touch in the last 12 hours.
- Issues live in GitHub Issues on `hanscanonico/sinking_ship_unity`, driven with `gh`.

## Bootstrap

Done: the sim ported by `docs/porting.md`, then the first scene drawn, each its own PR.
