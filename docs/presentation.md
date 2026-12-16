# How the match is drawn

The presentation layer, `Assets/Game/` (asmdef `SinkingShip.Game`), and the look it is held
to. `CLAUDE.md` keeps the hard rules of both in short; this file holds them whole, with
what the game has so far, how it is played, and how a look is judged. `docs/sim.md` is the
sim it draws.

## What the game has

The first scene, `Assets/Scenes/Match.unity`, the build's only one, with the
presentation layer that draws it, `Assets/Game/` (asmdef `SinkingShip.Game`; Architecture,
below): the steamer, or any ship of `Data/ships`, drawn from her data under a physically
based sky and the HDRP ocean, a match of the sim's played in it in first person — you at
seat 0, a bot at every other, each a person of 1912 (Architecture, below). Her generated meshes are painted in scanned
CC0 materials at real size (`Assets/Art/Textures`, `Assets/Art/SOURCES.md`) and lit in
HDRP's high-fidelity tier without ray tracing (Realistic look, below), and dressed with
the first models (`Assets/Art/Models`, Architecture, below): a lamp fitting to each room,
her deck lights, her doors and their frames, her stairs, her portholes and deckhouse windows,
her deck gear, what stands on her open decks, her mooring gear and her rigging, her engines,
turbine and boilers, the main steam pipes between them (`SteamLines`) and her galleries' gratings
(`EngineGratings`), her holds, shaft tunnel, steering gear and chain locker, a ferry's car deck. Everything
else is still a box, a cylinder or her lofted shell. The HUD is the Godot game's `Hud` so
far (`MatchHud` over `HudText`, `Assets/UI`: seats left, the clock, the countdown, the
goal and the keys, the line once you are out) and its results (`MatchResults` over
`ResultsText`: the verdict, a row a seat, what struck her and the compartments it opened —
nothing tells it during the match, the Rust game's ADR 0146 —, her fate, a rematch on a fresh seed; before them
the out plate — Keep watching, Skip to result, Rematch, Menu — and the win's plate; these
plates and the results wear the menus' look, `MatchResults.uss`, the tables in the HUD's sans)
and the
first of its `FirstPersonHud` (`DialText`: her heel and trim, the phase, the chips of a
lurch or a deck going, the crosshair lit as a shove would land, the height over the sea,
stamina and warmth; and `SeatMarks`: a chevron, a ring and a name over each brawler in sight,
the wedges of a shove winding up out of view, the grab and climb prompts — and the hands'
on her decks: scramble, catch hold, let go (the Rust game's ADR 0106) —, the place's name), the bonuses held as badges and a strip for each spare cold meter;
for eyes holding a Finder its marks through her decks and walls (`FinderLayer` over `FinderMarks`, the Rust game's ADR 0112):
an arrow to each of the bonuses nearest them, a copy an arrow — its kind's badge, a chevron and its distance over one in view, at the
screen's edge the way to turn for one out of it — and a row of badges over every other seat within the rules' `finder_seat_range`
holding any, a tally stroke a copy, smaller farther off, over its chevron and name where `SeatMarks` draws them; none over a box of the HUD, an arrow sliding along the edge or standing aside
to clear one (`MatchHud.Boxes`); the feed says a slide tackle, a brace kick or an undertow's pull the own seat is in, inked in the
colour of the kind that gives it; and the sea in the eyes,
`SwimVeil`'s frost as the cold comes and dark as the breath goes, with the breath's bar); and its
`MainMenu` and `PauseMenu` (`MenuText`, `Assets/UI/Menu.uss` in her livery, Playfair
Display): the game opens on the menu over the data's ship held `MatchLoop.MenuSeconds` into
her sinking, its tagline "Sink or shove.", the whole fleet and the bot tiers on it as tiles
(`TilePicker`) — while it or the results show, the next blank-seed match's seed is drawn on
the choices that shape her sinking and baked on a worker thread (`NextMatch`), its hits side
by side on workers of their own (`SideBySideBakes`, as a match from the command line bakes
them too), which Play
takes, the countdown held with a bar while a bake still runs (`BakeHold`), her fittings
dressed on another as soon as its config is made (`MatchLoop.DressNextAhead`,
`FittingsAhead`), and, once her sinking is baked, the match itself a Play on the choices
standing makes, the shapes of her first minutes warmed, made ahead on a thread below the
frames' priority (`NextMatch.Sinking.MakeAhead`), then, the menu's only, the rest of her
drawing worked out ahead — her pieces cut, their bodies, their fittings, their deck lights,
lamps and lids — on others, a body's runs on a quarter of the machine's threads
(`MatchLoop.DrawNextAhead`, `DrawingAhead`, `DrawingWork`, `ShipDrawing.BelowShare`), never
beside her making, which it slowed, and taken only by a match on that very layout and sinking
—, and Escape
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
`AmbienceMix`, `BonusSeeker` — pinging only for a bonus on the floor underfoot —, `MusicPlayer`, `UiSounds`; the sounds in `Assets/Audio`, named
in the `SoundKit` `make scene` writes): a cue a step for each footfall, shove, splash, creak,
flood and pour, an open deck heard as the sea crosses it, beds of sea, wind and rushing
water by the ears' height, her pace and the room they stand in, the menu's tune and the
match's; once her hull parts, each cue from the piece of her it happens on (`FxPieces`),
her water read piece by piece, and her breaking heard where she breaks; the
seat looked out of has no body of its own but its arms before its eyes (`FirstPersonArms`), and a
shove coming shows on people and arms alike — hands glowing through a wind-up, sparks and speed
lines off a charge —, a band round the chest for every kind of bonus held, deeper for its copies (three times at five),
three lying apart as they always did and more closing up toward the hips, thinner alike so none touch (`SeatCharge.BandRows`,
`ChargeLook.Bands`; the Rust game's ADR 0112). The iceberg she strikes
looms off her struck side, grinds along her gash and falls astern (`Iceberg`,
`IcebergPlanner`, the Godot game's bergs as models). Her crates of cargo and her saloons' tables and chairs are their models where the match has them, turned as they drift (`PropModels`). Her lifebuoys and the
bonuses aboard are drawn (`LooseView`) where each lies — its spot, loose on a deck, afloat
on the sea alongside her —, each bonus its kind's model — the part named for its kind's file,
else for its icon (`BonusModels`, `tools/models/bonuses.py`), fitted into its size, its painted pieces in
its kind's colour; a kind with neither the cylinder of that colour — with its kind's badge floating over it, turned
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

## Playing

To play: press Play on `Match.unity` in the editor, or `make play` from a terminal, which
runs `Build/Windows/SinkingShip.exe` (`--seed=N --ship=NAME --seats=N --fast
--watch`, `--language=fr|es|en` for the run's language, `make play
LANGUAGE=fr`, and `--time=afternoon|dusk` for its light, `make play TIME=dusk`; the scene's `Match` object has the same choices as fields),
building it first when there is none and saying when it was built from other sources
(`FRESH=1` builds it again then). `./play` (Git Bash or PowerShell) plays the latest game:
on `main` it fast-forwards the checkout to `origin/main` first, never over work of yours,
then runs `make play FRESH=1` with its arguments (`./play SEED=7 SHIP=trawler`). With
none of those choices given it opens on the menu (`MatchLoop.Naming`); with any, or with
`--capture`, straight on that match. Every match played (not a capture's or a bench's) is kept as a replay,
the newest 20, under the player's data folder (`ReplayStore`): watched from the menu's
Replays, the results' Watch replay or `--replay=PATH`, with a plate of controls
(`ReplayPlate`; Space, the arrows, − +, Home End, Q E, Escape; its pace a button too, stepping
it faster and from the fastest back to 1×). A click takes the pointer and Escape or Start pauses
and gives it back; the match plays on when the window loses its focus, its seat letting go of
its keys until the focus comes back and the pointer taken again then, if the look had it
(`MatchLoop.OnApplicationFocus`); WASD or the arrows walk, Space jumps, F or the left button shoves, Shift or the right
button braces, G grabs; once you are out — or all match long under `--watch` — Q / E (the
d-pad) switch whose eyes you watch through, C (North) flies the free camera instead (WASD
along the look, Space up, Shift down, the mouse to turn; C again back to the eyes), V
(the right stick pressed) has it follow the seat watched or let go, and B (the left stick
pressed) walks her decks as the ghost (`GhostWalk`: where you went out while that spot is
still on her, else at the seat watched; WASD, Space and the mouse as a seat's; B again back
to the eyes; walked off her, the free camera) — the free camera and the ghost in a replay
too, where they take the pointer; and on the results R
(Start) plays again and Q quits; a pad works too. A match is won the tick one seat is left
in (the Rust game's ADR 0107): played from another seat, or watched, it stops there and the
results come, the win's (`MatchLoop.StopsAtItsResult`); the winner gets the win's plate
instead, the match playing on behind it until its winner is out or her sinking is over,
nothing in it changing the result — Continue (Escape) plays on, "You won · Esc — results"
over the match and Escape bringing the plate back, and Results (R) steps it no further
(`MatchLoop.Finish`) and shows them. Out while two or more are in, the out plate's Skip to
result (the Rust game's ADR 0108) steps the match flat out, a slice of
`MatchLoop.SkipSliceMs` a frame, unseen and unheard (`MatchLoop.Skipping`: what draws and
sounds is told no tick of it but the last, the HUD's feed every tick, `Counted`), the plate
saying how far it has got, until the result; Keep watching calls it off. Online there is no
skip, the server setting the pace, and the win's plate plays on with the room's match. `--autopilot` (`make play AUTOPILOT=1`) has a bot play seat 0, the
seat still yours to see and be told of, so a driven script reaches the win's plate: its
match is `make match`'s on the same choices (the tug's seed 24 on four seats, `FAST=1`, is
won by seat 0 at 06:38.3 and played on to 07:22.3). Every key of play and of spectating
named here is the default and can be rebound on the settings' Keys page (click a row, press
the key or mouse button, Escape to leave it as it was); `--settings=keys` (or `sound`,
`controls`, `graphics`) opens the settings on that page over the menu, to see it. `--observer` (`--observer-side=port`)
watches the whole match from the observer camera, a QA tool high off her starboard (port)
beam that follows the seat watched, the wheel bringing it in (`ViewCameras`); with
`--observer-cells` her cells are drawn over it (`CellOverlay`, on the HUD): each box in its
kind's colour (a void's dashed), its water to the level the pose has, a trapped pocket pale
over it, its name, depth and pocket's pressure.

## Captures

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
batches, draw calls, triangles). Read the PNGs; hold each to its line. `SHOTS=1400` alone skips the
match to its end and shoots the results plate over it (`CaptureRun.ResultsShot`): what struck
her, her fate, the table.

## Speed

`make bench` is how a change made for speed is judged, as `make capture` judges a look: it
needs a `make build` of the head it times, takes the Titanic on seed 1701 unless told
(`SHIP=`, `SEED=`, `SECONDS=`, `W=` `H=`, `FAST=1`, `TIME=dusk`, and `LATE=` seconds of her
match played ahead, held, before the timing, for her sinking rather than the calm before
her hit), and takes every slot of the
machine's queue, since a frame's time means nothing while another player shares the card.
The player says its load in `load:` lines as it goes (`LoadClock`): the scene loaded, her
sinking baked and the shapes of her first minutes warmed (`ShapeWarmer.Ahead`), then each
piece of her drawing — its body worked out
on a worker, step by step of `ShipDrawing.Body`, and made on the main thread, part by part
of `MatchView.Make` and over how many frames —, her railings and crates drawn and her effects
made while she is hidden, ready, and her first frames, each line with
the seconds since the player started and its memory; the rest of her shapes, her break's,
is begun on a worker once she is ready and taken in between her steps when it is done
(`MatchLoop.TakeRest`), a line each. Then, her countdown over and three
seconds played, it times `SECONDS` (30) of the match from the watched seat's eyes with VSync
and the cap off (`BenchRun`) and says it in `bench:` lines — frames a second; the frame's,
the main thread's, the render thread's and the graphics card's median, 95th and 99th
percentiles and worst, and how much of the main thread's waited on the card to show a frame
(a frame bound by the card waits there); the sim's steps and the drawing of the match;
garbage collections; the set-pass calls, draw calls, shadow casters, triangles and vertices
of a frame, and in a development player the bytes of garbage it made — and quits. Run it on the same seed before and
after a change, and put both in its PR, each
taken while no `unity` run of the repository's is in progress (`gh run list`): its `editor`
job runs on this machine as a self-hosted runner, outside the queue, and a bench beside it
is noise.
`MENU=SECONDS` loads her as a Play from the menu does instead (`--menu`,
`MatchLoop.PlayFromMenu`): the menu stands that long on her choices, her sinking baked, her
match made and her drawing worked out ahead meanwhile on SEED, drawn as the menu draws its own,
then plays them, and her load is timed from the Play — on the Titanic, the load most who play
her see. The menu's frames while it stood are said first, in `bench: the menu's frames` lines:
each frame's time, its main thread's work (the wait for the screen left out), its render
thread's and the card's, and the garbage collections among them (and among those over twice a
missed frame's time), all of them once the menu stood made and then by what was worked out
ahead as each was drawn (her sinking baked, her match made, her drawing, nothing), and those the
menu itself was made in apart.

What a slow frame was spent on is said beside it. Each of the slowest frames, over twice a
missed frame's time, has a line of its own: when it came, by the timing's seconds and the
match's tick (the line after them says the tick of her hit), the steps and drawing in it, and
whether it had a garbage collection, her lamps' kept shadows drawn again or the eye's room
mirrored anew (`EyeReflection`, whose render once held such a frame for half a second). A
development player says the engine's costliest markers of every hitch, any frame over a
missed frame's time, and of her drawing's parts each frame (`MatchView.Props`, `.Seats`,
`.Shade` and the rest), and adds every marker up over her load's frames. Her first frames are said as
the engine timed them, each one's main thread, render thread and graphics card, and in a
development player with each one's costliest markers, waits and all: her first frame once
held two seconds of her funnels made on it, a frame of her body worked out again for each of
their parts — what is drawn apart of her is now made as her load's last step
(`StructureView.Make`). It then held near a second of her railings and crates drawn for the
first time and her effects made: these are now done while she is still hidden, the same, her
crates asking her lamps to draw their kept shadows again only once she is shown, and her decks'
wetness (`DeckWetness`) is worked out on a worker meanwhile (#312). Each part of a step is timed apart
(`MatchLoop.StepParts`): the sim's step, its stats and snapshot, and each of what is told of
it by its type and method — a frame's "sim steps" were mostly the sinking's effects, not the
sim. The process's private memory is read every ten seconds of the timing, and the engine's
objects counted as it begins and ends (meshes and textures with their size, materials, game
objects, lights, renderers, and what the engine, the graphics driver and the managed heap
hold); the scene's renderers, lights and nodes are counted by name, and the shadow casters
not kept in her lamps' kept shadows, which every lamp casting its shadow draws again each
frame. It says how many times her lamps' kept shadows were asked drawn again, and how many
of them as she turned, and the spread of a frame's triangles: a lamp keeps its shadow (HDRP's
cached shadows, drawn on demand) but where what it keeps changed within its light's reach
(`ShipLamps.Recache`) or she has turned it past `ShipLamps.ShadowTurn`. Those she turned are
drawn again `ShipLamps.TurnedAFrame` a frame, the furthest turned first
(`ShipLamps.TurnShadows`): left to HDRP, every shadowed lamp turns with her and drew its six
faces again in the one frame she passed the turn, a tenth of a second of that frame. A lamp
newly among the nearest `ShipLamps.Shadowed` is placed in the atlas and drawn whole as it is,
`ShipLamps.PlacedAFrame` a frame, the nearest first, those waiting lit a frame or two longer
without as every lamp past the nearest is; where the eye has jumped past
`ShipLamps.JumpMetres` (a cut, a picture's station), all of them at once. And
a run of frames each drawing all of them again — most of a frame's triangles, the graphics
card's time near doubled — once came of every lamp drawing its own for every group the far
culling drew anew anywhere in her (`FarCull`). `COSTS=1` then weighs what each costly part
of the look takes of a frame, each against everything on in the same state: while she plays,
her props never kept in her lamps' shadows and their kept shadows never drawn again as she
turns; then, the match held where the timing ended, every lamp's kept shadow drawn again
every frame, each of the camera's costly frame settings off in turn, her lamps' shadows
past a quarter and a half of `Shadowed`, what moves drawn into their kept shadows every
frame, each kind of light by name, the sun's shadows, the shadows of what is inside her,
and every light but the sun. Its lines say the triangles, draws and shadow casters of a
frame as well as its times. A development
player (`make build DEV=1`) also ranks every timed marker of the engine by what it costs a
frame, every thread's samples summed: where a release player's main thread goes.
A sum over every thread says neither whose time it was nor what asked for it: with `RAW=1` a
development player's bench also writes the engine's profile (`Profiler.enableBinaryLog`), her
load to her first frames shown in `Logs/bench-load.raw` and the timing in
`Logs/bench-play.raw`, and `make profile` reads them in the editor (`Editor/BenchProfile`) into
`Logs/bench-profile.txt`: each profile's frames' times; every sample of a name
`PROFILE_FIND` holds a word of (`|` between them; the graphics device's tasks by default), with
its thread and the chain of samples it ran under; each frame slower than `PROFILE_MS` (33.4)
as its main thread's and render thread's trees; and the main thread's tree summed over the
profile. `Render/GfxTask_ReadValue`, which the sums put at a second of her first frame and in
every hitch, is a task of the D3D12 submission thread (`D3D12 Task/Worker`) waiting out the
frame, as long as the frame whatever held it: never a wait of the main thread's, and left out
of a hitch's markers with the other waits (#312).

A change made for speed to her drawing draws the same: her body is worked out the same
to the bit, which a digest of every ship's builders before and after the change shows.
Most of a Titanic's body is asking, of the points of her faces, whether they look into
her or out of her (`Eaves`), and `RoomSpace` answers whether a point is in a room without
working out a deckhead it need not: between the two heights a room's deckhead stands at
over all its area (`RoomSpace.Bounds`), from the few decks and slabs that can be it
(`RoomWalls.Roofing`), held to the long way at a million points by `RoomSpaceTests` (#312).
Her eaves ask first what is cheapest and settles most: her shell before her cells, and,
looking down her promenade, whether a wall stands in the way — her blockers filed by squares
of her plan — before walking out across it. A large ship's body is shared out between
workers in hundreds of runs of about the same weight (`BodyRun`) — runs of her decks, of her
rooms' beams and cornices, her stairs, runs of her blockers, stretches of her shell's lofts
and her stern, in `ShipDrawing.Body`'s order —, each worker, the one working her out among
them, taking the dearest left as it is free and sorting with what it set up once
(`ShipDrawing.Sorting`), each run into builders of its own over what they share worked out
once (her shell, her cells, her rooms' space and her seams, found on workers too:
`ShipDrawing.BodyFrame`), and appended in turn into the faces one builder draws, to the bit
(`Bodywork`, `BodyworkTests`). Each piece's
fittings are dressed from the start of her drawing, into fittings of their own — every
family's work is arithmetic over her layout and the kit's corners, read off its meshes on
the main thread first (`ModelKit.Load`) —, each family on a worker of its own beside the
others, sorting indoors or out over one frame of hers with eaves of its own
(`ShipFittings.OnAWorker`, `ShipDrawing.BodyFrame.Bare`): her doors a run of doorways at a
time once where every leaf lies is laid out in turn (`DoorFittings.Lay`), the families that
keep clear of those leaves given them then, the rest begun at once. Each is appended in turn
as it is done, what it gathered taken whole and not copied — a mesh is made of the runs laid
one after another (`MeshBatch.Run`) —, and all of them appended, on a worker too, after those
her lamps set down, as if set down there in turn (`Fittings.Append`, held to the bit by
`FittingsTests` and `MeshBatchTests`). On one worker a Titanic's took twelve seconds, and her
making waited on them. Those dressed ahead (`FittingsAhead`) are dressed while her sinking is
baked, and only `ShipFittings.AheadAtOnce` families at once: every family at once slowed her
bake by a quarter of a second and more. Her other pieces', dressed ahead while the menu shows
(`DrawingAhead`), are dressed each on a thread of its own below the frames' priority, a family
after another (`ShipFittings.Dressed`): what they set down side by side, to the bit. Where
each piece's deck lights and lamps hang
(`DeckLightPlaces.All`, `ShipLamps.Plan`) and the tiles its open decks are lidded in
(`DeckLids.Tiles`) are worked out on workers beside its body too, and every lid is the one square set over its tile and stretched to it
(`DeckLids.Square`), not a mesh of its own. A room's boxes of light, what its floor gives back
up and onto its four walls, five lights, are made only as the room first comes among the
`ShipLamps.MostRooms` nearest the eye (`ShipLamps.Make`), and kept: a Titanic's are some
twenty-three thousand, all made as she was drawn, and only those few rooms' are ever on. Her
lamps are made off, and she is shaded for the eye once before she is first shown lit
(`ShipLamps.Shaded`), so only the lamps near it come on: made on, every lamp of hers was held by
HDRP as she was shown, and all but the nearest switched off again in that frame. A part set
loose to move or to light apart, a lamp's globe or glow, a door's leaf, a boat, is built once a
node at a time (`Fittings.Built`) and cloned whole for each (`Fittings.Loose`): her lamps' own
lights cost little while her pieces are hidden, and a Titanic's five and a half thousand lamps'
fittings, built each, were most of her lamps' time on the main thread. Her pieces are made on the main thread side by side, each
begun as its body comes and stepped a frame's share at a time, so one is made while another
waits on its fittings; once a piece is made its body's builders and its fittings' lists,
gigabytes for a Titanic, are collected at once, since the managed heap never gives back
what it grew to. Of her meshes the main thread makes only the engine's calls: the stretches
her body is cut into are worked out on workers as each piece is begun
(`MeshBuilder.ChunkAhead`), and each piece's body and fittings are made in batches
(`MeshBatch`), a slice of 64 MB a frame.
The main thread makes a slice's mesh data with all its room, workers write every mesh's
corners, triangles, ranges and bounds into it while the main thread makes her other pieces,
and the slice is handed to its meshes in one call and put on the card. Room made on a worker
the engine never took back once the meshes let it go, a gigabyte and a half of a Titanic's.
A piece drawn with meshes another piece's batch is still making waits on that batch. Every
mesh is the one the simple calls made of the same numbers a mesh at a time, to the bit
(`MeshBatchTests`).

## The Unity CLI

`Packages/manifest.json` is kept to what the game uses, and one tool: `com.unity.pipeline`,
which lets the Unity CLI (`unity`, in `%LOCALAPPDATA%\Unity\bin` on the Windows machine)
drive an open editor — `unity command editor.playmode start --project-path .`, `unity
command console status`, `unity command capture game_view --output-path shot.png`,
`unity command script eval --file x.cs`. Its runtime
server stays off (no `ENABLE_RUNTIME_PIPELINE*` define, Project Settings → Pipeline →
Runtime), so a player carries none of its code. When the editor adds packages on its own
(it added analytics, purchasing and the 2D set at creation), remove them in the same PR.

## Architecture

`Assets/Game/` draws the match and decides nothing of it.

- **`MatchLoop` is the only thing that steps the match**: it makes it as `make match`
  does, seats `LocalInputSource` at seat 0 and a `BotInputSource` at every other, and
  steps `MatchRunner` at 30 Hz on an accumulator, keeping the last two snapshots.
  `LocalInputSource` is the only place a key, a mouse or a pad is read (the Input System),
  one quantized `InputFrame` a tick; the pitch never leaves it.
- **`MatchView` reads snapshots and the schedule's pose, nothing live**: her meshes follow
  the pose between two ticks, a seat stands in the space of its piece of her and up the
  frame its piece stands in (`Faces.Up`), and the camera is a seat's eyes, 1.6 m over its
  feet along the world's up with the horizon level — ducked under what is low over it, a
  deck's edge or a stair's underside, by the sim's rule (`EyeRoom`, the Rust game's ADR 0079),
  and to a crawler's eye where the sim has it crawl, eased down in 0.07 s and up in 0.15 s
  and never above the room it has (`EyeDuck`), on its feet only — or, detached, where `ViewCameras` has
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
  props' and the inner water's few quads. Her railings are drawn in bins 24 m along her
  (`RailingBins`, the Rust game's railings), each its own meshes, and only a bin where a span
  breaks, fails or stands on a deck that has collapsed — drawn then as nothing, gone with its
  deck — is built again; her lamps near it alone draw their kept shadows again. Her body is drawn in stretches of `Fittings.Along`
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
  weight comes up (`MatchView`): indoors' exposure and white balance, over the open air's,
  and its fog lit by no more of the sky than her faces inside are (`IndoorSky`), so the
  open air's haze does not fill a dark room under the eye opened for lamplight.
  HDRP's underwater is the sea's and is off in her cells: while the eye is under its cell's
  water (`EyeWater.UnderCell`, by the pose's level) the `Under her water` volume is on —
  a fog of `SceneAuthoring.UnderWaterMetres`, its colour her lamps' in that cell —, and
  the water's paints are two-sided. In a cell her emergency power or nothing lights, a
  cool shadowless light of `EyeFill.Lumens` hung `EyeFill.Back` behind the eye, so the
  eye's hands are not lit white, on `Inside` only, fades in, under the water too.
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
  rooms people live in, the watertight ones' leaves `StructureView`'s to slide; a leaf
  folded back on its own wall, or — once every such leaf is laid, so none is put off its
  wall — a wooden one with no wall to fold on stood open square against a wall beside its
  jamb or hung as a pair, one leaf folded back from each jamb, into its room rather than
  its passage and clear of its windows, the Rust game's ADR 0149),
  `StairFittings` (a stair to each ramp's rise, run and width, its handrails standing for
  the stepped boxes her data holds a body on it by, which are not drawn), `PortFittings` (her
  structure's portholes and windows: fittings on a wall, no hole cut; a pane seen from inside her
  with the open air behind it shows the day, `Finish.Daylight` — `Pane.shadergraph`, written by
  `tools/shaders/pane_graph.py`: the sky's light as HDRP's ambient probe has it the way the pane
  looks out, the sea's green under the sea's face, so it follows her heel and the hour; over each pane that
  can break its broken look, set down apart — `Fittings.Apart`, hung hidden — for
  `BrokenGlass` to show), `FurnitureFittings`
  (each low box `RoomFurniture` finds on a room's floor, by the Godot game's rule, as the
  table, seat, counter, range, stores or berth its shape and its room say — or, whatever its
  shape, the kind its name names (`RoomFurniture.Named`, the Rust game's furniture by name: a
  WC, a bath, a basin, linen shelves and a baker's oven are only ever named, and stand with
  their backs to the wall nearest, `tools/models/furnishings.py`) —, filling the box, and a
  box named `wc_partition` as a panelled partition between two WCs; `ShipDrawing` draws
  those boxes no more. The Titanic's plain rooms are furnished so in her data — berths, some
  cut short, writing desks, mess tables and benches, baths, WCs in cubicles, basins, linen
  presses, ovens and counters —, written by the Rust game's furnisher (its ADRs 0134, 0149 to
  0151) and taken from its data whole: her furniture is changed there, never by hand here), `GearFittings` (each blocker her data names for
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
  LinerBerths: a berth slung on chains over a head's height — lower under a low deckhead,
  never under a body's height, and in a room too small to keep its corners clear, from its
  corners and cut short to fit, down to 1.5 m —, a stateroom's upper berths on
  their posts, a berth folded flat, a washstand, a locker, a coat, a picture, a luggage rack
  and curtains at the windows, each flat on a stretch of wall nothing stands before, no door's
  leaf among it; and a cabin with no berth on its floor, over it or folded, in any piece of it
  (`RoomWalls.WholeRooms`), given as many slung as its name says: the Rust game's ADR 0149), and `CorridorFittings` (her passages and first-class corridors, by the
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
  `Celadon` finishes), and `RoomDressing` (the Rust game's: the walls of her plain rooms no
  other family dresses, on a ship whose looks ask for it — the Titanic's —: a mess's notice
  board, two pictures and a coat; a washroom's mirror, the public rooms' at half their size,
  and a coat; a store's or a pantry's two shelves of tins and jars high on the wall; a crew's or an
  officer's cabin's picture and coat; each on the longest wall with room for it, flat on a
  stretch nothing stands before; `CaptureRun`'s shots 230 to 232). A model is never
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
  staggered, winding up, shoving, braced, on all fours where the sim has it crawl or scramble
  up a face too steep to stand on, climbing out of the sea or hanging by a railing or a deck
  edge — turned to face its hold, whatever its look (`MatchView.HoldFacing`) —, treading
  water or swimming with the sea's face at its collar. On its feet it is stood back,
  level, from a wall its crown would pass as it is posed — a shove's lunge carries its head
  past the body's radius, which is all the sim holds it off her walls —, held at once and let
  go gently (`SeatFigures.StandBack`, `EyeHold.CrownBack`): drawn only. Every clip is under one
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
  (`ArmPoses`: loose fists low at rest, knuckles ahead, drawn up in a wind-up turned a
  quarter in, palms out in a shove, a guard in a
  brace, knocked aside, spread in the air, a breaststroke, a climb — out of the sea, by a
  hold it hangs from, up a face it scrambles), read off the seat's
  entry and nothing else; each hand is put at its place by the humanoid's own reach
  (`ArmsJob`, an animation job over the standing clip), its fingers closed by the rig's
  muscles, a fist's thumb swung across its front over the index finger. They ride the body:
  the fists pump with a stride, the arms dip at each footfall and sway with it at the seat's
  pace across the deck, breathe standing still, and trail the eye a few degrees as it turns
  (`FirstPersonArms.Ride`, `ArmPoses.Ride`). No pose covers the crosshair, the prompt under it or the readouts. It is drawn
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
  a room the menu shows it (`RoomScreen`, its words `RoomText`) and its match beside it, on
  the main menu's fields — the fleet and the bot tiers as tiles, seats, rules, time of day —
  for the host of a room of its own while it waits, and as lines to read for everyone else
  (`RoomText.Choices`), and the host's Start has
  the server begin the match, whose sinking the session bakes on a thread of its own
  (`ThreadWork`) while the room says it is coming, then `MatchLoop` plays on a scene loaded for it, in
  the time of day its room chose (`MatchLoop.OnlineTime`, over the player's own) — the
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
