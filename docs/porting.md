# Porting the sim from the Godot game

The sim here is a translation of `../sinking_ship/core` and `../sinking_ship/ai` (about
34,000 lines of GDScript in 150 files), not a redesign. These are the rules every port PR
follows. `CLAUDE.md` holds the decisions, `docs/sim.md` what has been ported and
`docs/presentation.md` how it is drawn; this file holds the mechanics.

## Translate, do not redesign

- One GDScript file becomes one C# file of the same name in PascalCase
  (`sink_schedule.gd` → `SinkSchedule.cs`), with the same functions in the same order, the
  same branches and the same arithmetic in the same order of operations. A reader should
  be able to hold the two side by side.
- Carry the doc comments over, reworded only where they name a Godot type.
- A rule that looks wrong is ported as it is and reported in an issue on the Godot repo's
  behaviour; it is not fixed in passing.
- Do not port `native/` (the C++ GDExtension) or the `*_native.gd` shims that call it: the
  GDScript paths they replace are the reference, and C# is fast enough to be the only path.
- An enum declared in a class is nested in it here too, named for what it is of where
  C# would not let a field take the enum's own name (`ShipOpening.Kind` →
  `ShipOpening.OpeningKind`, field `Kind`), with a `KindCount` beside it where a loader
  or a loop needs how many there are.
- A function that only hands data to the extension (`CellMap.chains_under`, `_flattened`)
  is not ported, nor a switch that only picks the extension over GDScript, nor a mechanism
  only the extension's path uses (`TiltedBox.Turning`, which `SinkStepper` makes only
  where the extension is loaded).
- Subfolders are kept: `core/sinking/x.gd` → `Runtime/Sinking/X.cs`, namespace
  `SinkingShip.Core.Sinking`; `ai/x.gd` → `Runtime/Ai/X.cs`, namespace `SinkingShip.Core.Ai`.
- A class a Godot test extends to put a function of its own in one's place
  (`SinkStepper._solve_together`, `SinkAir.lift`) is not `sealed` here, and that function
  is `virtual` (`protected` where it was private by its underscore); nothing else is opened
  for a test. Where a Godot test sets a private field (`SinkFailures._air`), the C# test
  reaches it by reflection and the field stays private.
- A packed array compared with `==` in GDScript is compared number for number here
  (`SinkStepper.Same`), and one the Godot code keeps by reference is kept by reference.
- A `static var` the Godot code keeps as a switch (`Hazards.never_rest`) is a field of the
  object here, and a class handed over to be made (`MatchConfig.schedule_as(script)`) is
  a delegate that makes one (`SinkSchedule.Maker`).
- Where the Godot code reads a field by its name (`get(field)` over a list of names in
  `BrawlRules.problems`), the list here pairs each name with its value: no reflection in
  the sim but the one walk below.
- **The data root is the match's.** The Godot game loads `res://data` from anywhere; the
  sim has no statics, so `MatchConfig` is made with the data root and owns what is read
  from it — `Sea()`, `Grid()`, `Kinds()` — and hands each down to what it makes
  (`SinkSchedule.ForMatch`, `Falls.OfPiece`, `Hazards`); `Movement` takes the grid.
  `MatchRules.Load` reads a match's file whole, each resource it names loaded anew: two
  loads are two ships, where Godot hands out one resource a file. A test that asks
  whether two configs share a ship makes both from one `MatchRules`.
- **The data hash is the sim's own.** `MatchConfig.DataHash` walks the match's data as
  the Godot walk does — every number that could change a match, nothing that could not —
  but over the C# classes: every public field in the order of its name, a double as its
  bits, a field no file holds marked `[Unsaved]` and left out, an unknown type refused.
  The text it hashes is not Godot's, so the hash is not either, and no replay crosses
  between the two games. It is the one use of reflection in the sim, and has only run
  under .NET: whether an IL2CPP build keeps every field it walks is to be checked with
  the first player build, before a replay or an online match leans on the hash.
- **A match's choices name files, not `res://` paths.** `MatchChoices` holds its fields as
  the Godot class does and gives them as name and value (`Fields()`, `Set`) where Godot
  walks its property list; a scenario ending `.json` and a hit with a `/` in it are paths,
  a hit by name is a fixture under its `Fixtures` folder (not a choice, not saved), and
  `Config` answers null where Godot's pushes an error.
- **A replay's bytes are the sim's own.** `ByteCursor.PutVar` writes a choice as a tag
  and a bool, a whole number or a text — not Godot's `var_to_bytes` — and the data hash
  in an `InputLog` is the sim's, so no replay crosses between the two games. A
  `ReplayFile` is always given the match's rules (Godot loads the default from `res://`),
  and `ReplayNames.FileName` takes the moment as numbers: the sim reads no clock.
- **A text the sim prints is formatted by the sim.** `SimText.Fixed` writes a number to so
  many decimals as Godot's `%.Nf` does (the half rounded to even on the exact value), the
  same text on every runtime and under every culture; `MatchTranscript` uses nothing else.
- **The bots (`ai/`).** A profile's knob is read and set by its Godot name where the
  Godot code does (`BotProfile.Get`, `Set`: a list pairing each name with its field, no
  reflection); `BotProfile.ForTier` and `Tiers` take the data root, and `Tiers` sorts on a
  total order. A bonus's worth is looked up by the file its kind was loaded from
  (`BonusKind.ResourcePath`, which the loader sets as Godot's `load` sets a resource's
  path; `BotProfile.WorthOf`). `BotTargeting` breaks a tie of two marks as near by their
  seats. `BotBrain.intent` is `Does` (a field cannot take its enum's name) and `_steer` is
  `SteerFor`. A snapshot's entry a bot has none of is `null` where Godot hands an empty
  dictionary. Nothing of the extension's twin paths is ported (those of `WalkGraph`, `WalkSearch`, `BotReckoning`, `BotRefuge`,
  `BotFloorWay` and `WalkPieces`, and what only feeds them).
- **The net layer (`net/`).** `net/x.gd` → `Runtime/Net/X.cs`, namespace
  `SinkingShip.Core.Net`. A `Transport` there is the interface and the in-process ends the
  tests and a local match need (`LoopbackTransport`, `SharedTransport`).
  `web_socket_transport.gd` is the engine's (`WebSocketMultiplayerPeer`), so its port is
  written over .NET's sockets — `ClientWebSocket` to dial, a `TcpListener` and the RFC 6455
  handshake to listen, `WebSocket.CreateFromStream` after it — in a package of its own,
  `Packages/com.sinkingship.socket` (`SinkingShip.Socket.WebSocketTransport`): it works on
  the thread pool, which `make check` keeps out of the sim, and hands nothing to its owner
  until `Poll`, as the engine's peer does after its `poll()`. It keeps the engine's buffers
  (a peer read no further while a buffer's worth is unread, a larger message ending its
  connection, a packet past the way out's bytes or packets not sent); its server numbers
  peers from 2 as they connect, where the engine draws them, and speaks no handshake of its
  own past the WebSocket one, no packet crossing between the two games anyway.
  A packet is a `byte[]`, a `PackedInt32Array` of peers a `List<int>`, and a dictionary the
  Godot code walks for an order that reaches the wire (`MatchHost`'s clients, the order
  snapshots go out in, which is the order a lying loopback draws its losses in) keeps a
  list of its keys beside it. **The wire's bytes are the sim's own**: a snapshot's numbers
  are Godot's, each a zigzag varint behind their count where Godot packs 64-bit words and
  compresses them with the engine's Zstandard (the sim has no compressor), and a match's
  hash is the sim's (`MatchConfig.DataHash`, each `NetRules` number by its bits), so no
  packet crosses between the two games. A whole number the snapshot keeps as an `int`
  that comes off the wire past an `int`'s range breaks the packet, as an ack does; a record
  a snapshot lists, read as hostile, never throws (`SnapshotHistory` holds a seat it
  cannot place, or a crate a shorter list leaves out). Godot compares two snapshot entries
  with `==`, by what they hold; so does `SnapshotEntries.Same`. What the codec could not
  put goes to `WireCodec.Pushed`, where Godot pushes an error. The server reads no clock
  of its own: `RoomServer` and `Room` take one in microseconds, none by default, so its
  log's tick times and round trips are 0 in the tests where Godot's are the engine's; a
  Godot signal is a C# event, and an enum a field of the same name would hide is renamed
  (`RoomClient.ClientState`, `Room.RoomPhase`).
- **Online play parts from the Godot game's where the Rust port of this game
  (`../sinking_ship_engine`, its ADRs 0118 to 0131) parted from it**, its wire kept to the
  Rust port's protocol numbers and layout:
  - *Each player bakes her sinking* (its ADR 0118, amended): no `TIMELINE` travels — the
    Godot game's stream of a liner's timeline could not be whole by the countdown's end, its
    pages past the socket's limits —, its kind's number reserved. `BEGIN` still carries her
    timeline's digest, and a client holds its own bake to it (`TIMELINE` refused
    otherwise). A server makes each room's match ready apart from its beat (`MatchWork`;
    the socket package's `ThreadWork`, on threads, in `make serve`): the room `Starting`
    meanwhile, at most `max_bakes` at once, a `START` past them `BUSY`; a room whose making
    or step throws is closed alone. A match steps once its players have each sent a frame,
    or `load_timeout` after `BEGIN`, so a slow baker plays from the first tick; one still
    loading then is let go. The game's client bakes on a thread too.
  - *The host's choices travel* (protocol 14, its ADR 0118's second amendment): a room's
    host chooses its match (`CHOICES`: ship, scenario, bots, seats, pace, bonuses, time of
    day — `RoomChoices`), checked as hostile input (`RoomOffer`) and refused `CHOICES`;
    every `ROSTER` and `BEGIN` carries the room's, `BEGIN` with the match's hash, which a
    client holds the match it makes of them to (`DATA` otherwise). A room holds no more
    players than its seats (`ROOM_FULL`). Quick games play `quick_ships` in turn; at most
    `max_heavy_rooms` of `heavy_ships` start or play at once (`BUSY`). `HELLO`'s hash covers
    every file of `Data/` but `locale/` and `net/server.json` (`RoomServer.FilesHash`), so
    the same build and the same data play together.
  - *Snapshots told against one the client holds* (protocol 15, its ADR 0130): an `INPUT`
    carries, after its newest tick, the tick of the newest snapshot its client's codec holds
    (`WireCodec.NewestTaken`); the host keeps the highest a seat said (`SeatBuffer.Held`) and
    sends the next `SNAPSHOT` with a base tick, a mask of a bit for each `DeltaChunk` (8)
    numbers changed since that tick's body and those chunks' numbers alone — or the whole
    body, base -1, where it no longer holds that tick among its last `BodiesHeld` (32) or it
    is not as long. A client lacking the base drops the packet. Watchers send no input, so
    they are sent whole snapshots. Each snapshot decodes to the same numbers as before.
  - *The server bounded* (its ADR 0129): the socket holds `SocketsPerConnection` (2) sockets
    for each of `max_connections`, those shaking hands among them, and `players_per_room`
    from one address but loopback (`Admission`; the Rust port holds the address at its
    proxy), the next closed as it is accepted; a message past the inbound buffer already
    ended its connection. `make crowd` is its crowd, how the server's load is measured.
    Its allocator and deploy stack are its own, not ported.
- **A snapshot is a `Dictionary<string, object>`** with the keys of its record's `Fields`
  in their order: a whole number an `int` (the match's seed and its rng's state a
  `long`), an enum its `int`, a point or a speed a `Vec3`, amounts a `double[]`, ints a
  `List<int>`, records a `List<Dictionary<string, object>>`.

## Types

| GDScript | Here |
| --- | --- |
| `float` | `double` |
| `int` | `int`; `long` for ticks-times-rates, seeds, RNG state and anything hashed |
| `Vector2`, `Vector3`, `Vector2i` | `Vec2`, `Vec3`, `Vec2i`: the sim's own, components `double` |
| `Rect2`, `AABB`, `Basis`, `Transform3D`, `Plane` | the sim's own, added by the first PR that needs one, with only the methods the sim calls |
| `PackedFloat64Array`, `PackedInt32Array`, `PackedByteArray` | `double[]`, `int[]`, `byte[]` (or `List<T>` where it grows) |
| `PackedVector3Array` | `Vec3[]` |
| `Array[T]`, `Dictionary` | `List<T>`, `Dictionary<K, V>`; a dictionary that is iterated must keep insertion order, as Godot's does, so iterate a `List` of keys or use the sim's ordered map |
| `Resource` with `@export` fields | a plain class with public fields of the same names in PascalCase and the same defaults, loaded from JSON |
| `Array[SomeResource]` | `List<SomeResource>`, not `List<SomeResource?>`: a null in one is a fault `Problems()` tells, and a test puts one there with `null!` |
| `PackedStringArray` of problems | `List<string>`; a float in a message goes through `SimText.Num` |
| `RefCounted` class | `sealed class`; a small immutable one may be a `readonly struct` |
| `RandomNumberGenerator` | `SimRng` (the same PCG32, draw for draw) |
| `StringName`, `String` | `string` |
| `enum` | `enum` with the same values |

Godot's vectors hold 32-bit floats and its scalars 64-bit; the sim here is 64-bit
throughout, because 64-bit arithmetic is the same on every C# runtime the game uses and
32-bit is not. Data is held as Godot holds it: a loader rounds every number Godot keeps
in a 32-bit float to that float (see Data), so a ship, a scenario or a hit as loaded is
Godot's to the last bit. What it does not cover is a vector the Godot code works out and
keeps while it runs — a wall's panels, a gash, a parted hull's pieces, a player's position —
which is rounded to 32 bits there and stays a double here. So results agree with Godot's to
about a float's precision, bit for bit only where a test says so, and a long match drifts
apart. Parity is judged as below.

Two things round as Godot rounds, because there a float's last digit decides something of
the ship's own shape and not a body's place. `Rect2` holds 32-bit floats and adds them as
one (its end, its middle, what it merges and holds): a deck's end is where the next deck
starts only as Godot adds them, and with the sums left in doubles a stair stopped joining
the deck at its head. And `Vec2.Held()`/`Vec3.Held()` round a vector as a Godot vector
holds it, used only at the expression a golden showed to decide an answer, with a
comment: the points either side of a wall's top that say which deck it is walked as
(`Surfaces.Footing`), a surface's middle that says which cell it lies in
(`Surfaces.Centre`), and the stretches a line crosses blockers over, which leave no gap
between two walls that meet (`PlaneShapes.SegmentInRect`, `Surfaces.ClearStretches`),
the point on a room's floor that says which cell wets it (`Surfaces.FloorWet`), the
point moved off a railing, which then stands clear of it (`Surfaces.OffRailings`), and
the solids, door leaves and cut edges of `Faces`, `Pieces.CutEdge` and
`PropStands.Covers`, and the point a body or a crate is moved to out of what holds it
(`Movement.Hold`, `Hazards.Hold`, `Hazards.Knock`): it then just touches the wall or the
crate, and the float's last digit says which deck is under it at a seam and whether the
next pass still finds the two meeting; and a body in the air — the feet stopped under a
deck (`Movement.Ceilings`), and its speed and its point each tick it falls
(`Movement.Forces`, `Movement.Move`): a jump stopped by the steamer's deck head falls to
her deck in eight ticks to the last digit, and the float says whether it lands on the
eighth or the ninth (`MatchSimGoldens`); and where the bots' searches break a tie: a way's
cost over the walk graph is a sum of 32-bit distances between 32-bit points
(`WalkSearch.Apart`, a portal's ends and the point a zone is entered at held: with them in
doubles 21 of 2,700 seeded routes took the other of two ways as long,
`WalkGraphGoldenTests`), the way round over the floor is searched on a 32-bit grid with
32-bit distances (`BotFloorWay.Find`: of two ways as long over its squares the other was
taken, and a bot turned otherwise four seconds into a match, `BotFloorWayGoldenTests`),
and a still point lies in the cell its 32-bit self lies in (`StillPoints.Locate`: a
room's middle on its floor is at the very height of its cell's floor,
`test_walk_graph`'s crawl space). The heights `StillPoints` then works with stay doubles:
held, two zones as high changed places on three ships. A new one is added the same way — pinned by a golden or a ported
test, never on a guess.

The tests that play a match pinned these, each named with the test that showed it: a body
afloat — her origin under the sea (`SinkSchedule.TransformOf`: `test_swimming`, a deck
exactly `stand_depth` under), a swimmer's speed, the point it is moved to and where it
comes to rest, and the point of the floor under it (`Movement.Swim`, `Movement.Move`,
`Movement.ComeToRest`, `BodyWater.OverFloor`: `test_swimming`'s ferry quarters and a
swimmer lifted under the sky); a standing body's height on its deck (`Movement`'s snap to
its surface: `test_surfaces`, three bodies one over another, the lowest on a deck 2.6 m
down); a crate pushed back from the body leaning on it (`Hazards.Collide`:
`test_cargo_momentum`, where a walk never moves a laden crate) and the speed a shove sends
a crate at, each product and the quotient a 32-bit one (`Hazards.Shove`: `test_furniture`,
a laden crate sent to the bit).

Three places follow what GDScript itself does where C# would do otherwise. An array read
at −1 is its last element there and throws here: a prop hung on railing −1 asks whether
her last span is gone (`Hazards.SpanGone`, `test_grab`), and a body called grounded over
no surface, in water, is read at her last platform's height (`Surfaces.HeightAt`,
`WetMatchGoldenTests`). A Godot test overrides any method of a class of the sim's; here
the ones a ported test overrides are `virtual` (`SinkSchedule.Posed`, `PieceGoneTick`,
`Timeline`, `PhysicsTick`, `Passages`). And the Godot game's one shared switch for its
tests, `Hazards.never_rest`, is a match's own here (`MatchSim.NeverRest`), as a config
reads its own sea and its own grid (`MatchConfig.Sea`, `Grid`): a test changes its match's
and puts nothing back.

Every Godot built-in the sim calls (`lerp`, `clamp`, `move_toward`, `snapped`, `wrapf`,
`is_equal_approx`, `Vector3.slide`, …) is written once in `SimMath` or on the vector type
with Godot's own formula; read Godot's source for it, do not guess. `Math`/`MathF` are
called nowhere else (`make check`), and there only for `Sqrt`, `Floor`, `Ceiling` and
`Abs` (One answer on every machine, below).

## Order and determinism

- Anything Godot iterates in a defined order is iterated in that order here. Never iterate
  a `Dictionary<K, V>` or `HashSet<T>` where the order can reach the sim state.
- `Array.sort()` in Godot is not stable; `List<T>.Sort` is not either, and they do not
  agree on ties. Where the Godot code sorts, give the comparison a total order (add the
  tiebreak the data offers) and note it in the PR.
- No LINQ in the sim's tick path: it allocates and hides order. Loops.
- No `static` mutable state in the sim. Caches live on the object that owns them. Where
  the Godot code keeps a static counter to know a cache is stale (`HullSection.edits`),
  the cache here keeps what it was built from and is held to it when read
  (`ShipStructure.SectionEnds`).
- A cache a bot's thread may read is one immutable object swapped whole, never a
  structure changed in place: the sim takes no locks.

## One answer on every machine

A match's digest is the same on every platform and runtime the sim is held on: .NET 10
on Windows and on Linux (x86-64, CI) and the editor's Mono on Windows. The goldens are one
file each for that reason (`sim/Core.Tests/Golden/NAME.txt`), where the Godot game keeps
one a platform. Godot calls its platform's C library and so did this sim at first: a
Windows and a Linux build parted on a survival match (issue #24), a sine or an arc off
by a unit in the last place being enough. What keeps the answer one:

- **`System.Math` gives the sim four functions**, `Sqrt`, `Floor`, `Ceiling` and `Abs`,
  which IEEE 754 gives one answer each. `SimMath` works the rest from those and from
  arithmetic, the rounding too (`RoundHalfAway`, `RoundHalfEven`, `RoundToSingle`), and
  `make check` fails on any other call. `Fmod` is C#'s `%`, whose answer is exact by its
  definition.
- **The sine, cosine, tangent, arc tangent, arc sine and power are `ExactMath`'s**:
  FreeBSD msun's fdlibm kernels, written in C# in 64-bit arithmetic, their notice kept in
  the file. Nothing in them asks the platform. One constant pair is not fdlibm's: its
  `ivln2_h` has three bits more than its own comment counts on, and its `pow` is a hundred
  units in the last place out for a number within 2^-20 of one to a power past 2^31.
  `ExactMathTests` holds each to the platform's own within one unit in the last place
  over 200,000 seeded numbers a function (on Windows and on Linux the two differ at one
  call in eight at the most, the arc of two numbers, and never by two units), holds the
  edges to C99, and holds a table of 2,236
  answers to the bit (`Golden/exact_math.txt`), which the editor's Mono works again
  (`MonoMatchTests`).
- **Add a function the same way**: from fdlibm, in `ExactMath`, with rows in the table.
  Never `Math.Exp`, `Math.Log` or their kin, however briefly.
- **A NaN made by arithmetic has a sign that is the processor's** (set on x86-64, clear
  on ARM64). `ExactMath` answers one NaN always; nothing else in the sim should make one
  that reaches a snapshot.
- **A double cast to a whole number must be in its range**: out of it, the answer is the
  processor's and the runtime's.
- **A 32-bit float is made in doubles.** `SimMath.RoundToSingle` casts nothing to `float`:
  it cuts the double's significand to the float's 24 bits as a whole number, a half rounded
  to the even one, and writes the bits back, so a runtime that keeps a `float` wider than
  32 bits as it works (Mono has) has nothing to keep wide, and nothing is divided — the
  bots' floor searches ask it hundreds of thousands of times a think. The sim holds no
  `float` anywhere. Held to `(double)(float)x` to the bit over 200,000 numbers and at every
  float's edges under .NET, and to the table under Mono.
- **No fused multiply-add.** `a * b + c` is a product rounded and a sum rounded; a compiler
  that fuses the two gives another last bit, and `ExactMath`'s polynomials are all of that
  shape. `make check` refuses `Math.FusedMultiplyAdd` and the vector types.
  - *Shown:* .NET 10's JIT on x86-64, Windows and Linux, and the editor's Mono on x86-64
    Windows, on processors that have the instruction: `AProductIsRoundedBeforeItIsAddedTo`
    (`ExactMathTests`, `MonoMatchTests`) answers 2^-54 where the two are fused, and the
    maths table and the goldens would part.
  - *Read, not run:* .NET's JIT fuses only where `Math.FusedMultiplyAdd` is called, on
    x86-64 and on ARM64 alike — its team closed the request to recognise the pattern
    (dotnet/runtime#10137: "isn't necessarily an equivalent transformation") and folds
    `a * b + c` on ARM64 for whole numbers only (dotnet/runtime#61037). So .NET on Apple
    silicon is expected to agree, and has not been run.
  - *Read, not run:* an IL2CPP player is C++ handed to the platform's compiler. Clang's
    default is `-ffp-contract=on`, a product and a sum of one expression fused wherever
    the target has the instruction — every ARM64 has it, Apple silicon with it; x86-64
    without `-mfma` has not, and MSVC fuses only under `/fp:contract` or `/fp:fast`.
    Whether IL2CPP's C++ puts the two in one expression, and what flags Unity hands
    clang, was not looked at. Unity promises no floating-point determinism between
    architectures under IL2CPP, and its tracker holds "(Apple Silicon) Floating point
    inconsistencies between mono and il2cpp". Take an IL2CPP build on ARM64 to part from
    the goldens until it is seen not to.
  - *Not looked at:* Mono's JIT on ARM64 (the editor on a Mac).
  - macOS is not a target, so ARM64 matters only if a target is added on it. Before a
    replay or an online match crosses to an IL2CPP build or to another architecture, run
    `MonoMatchTests` there (the table, the product, the data's numbers, the golden match):
    they are written to fail loudly. If a compiler fuses, the cure is its flag
    (`-ffp-contract=off`), not a change to the sim.
- **Numbers are read by `double.Parse` under the invariant culture** (`Json`), never the
  machine's culture. .NET rounds a decimal to the nearest double since Core 3.0; older
  readers did not always. *Shown:* every number written in `Data/` reads to the same bits
  under .NET on Windows and on Linux and under the editor's Mono
  (`Golden/data_numbers.txt`: `DataNumbersTests`, `MonoMatchTests`), and a match's
  `DataHash` — each number its bits — is in every replay, so a runtime that read a
  number otherwise is refused, not played wrong.
- **Numbers are written in whole-number arithmetic or by their bits**: a transcript by
  `SimText.Fixed` (the number's exact digits through `BigInteger`), a digest by quanta as
  whole numbers, a hash by bits, all under the invariant culture. `SimText.Num` alone is
  the runtime's own text of a double (`"R"`), which runtimes have not always written alike
  (.NET's changed at Core 3.0): it tells a scenario's clock in a transcript's first lines
  and `FloodWatch`'s findings, and must not reach anything hashed. The golden transcript
  under Mono shows it the same for the default clock; not for every double.
- **A sort's comparison is a total order** (Order and determinism), so no runtime's way
  with ties shows: `List.Sort` is not stable, and .NET's and Mono's need not leave ties
  alike. *Read:* each of the sim's sorts — whole numbers, doubles, names by their
  characters' numbers, or a comparison that ends on a seat, an index or a second
  coordinate — orders any two things that differ. *Shown* only as far as the goldens go.
- **A `Dictionary` or a `HashSet` is never walked for an order that matters** (Order and
  determinism): a string's hash differs from one run to the next under .NET.

When two platforms part all the same — a golden passes here and fails on CI — it is a
bug, never a second golden: `make goldens RUN=<that run>` writes the text CI worked out,
to diff; `make match TRACE=` on both gives every tick's digest, to find the tick; and
`exact_math.txt` failing on one of them names the function.

## Parity with Godot

Each ported unit is checked three ways, strongest first:

1. **Its Godot tests, ported.** `tests/unit/core/test_x.gd` → `sim/Core.Tests/XTests.cs`,
   test for test, with the same numbers. A test that needs a unit not ported yet is left
   out and named in a comment at the top of the file. A number the Godot test keeps in a
   `Vector2` or `Vector3` is rounded as Godot rounds it where it reaches an assertion
   (`BoxBarge.Held`; `BoxBarge` itself holds its vectors so). GUT's `pending(...)` is a
   line on the test's output starting `pending: ` (`TestContext.Out`), the test passing
   as it does in Godot.
2. **Goldens from Godot.** For a pure function with a large input space, a script under
   `tools/godot_goldens/` prints inputs and outputs from the real engine and the C# test
   asserts them: exactly for whole numbers and RNG draws, within a stated tolerance for
   anything that passed through a 32-bit float. Run one with
   `"$GODOT" --headless --path <an empty project> -s tools/godot_goldens/x.gd`, or with
   `--path` the Godot repo and the script's absolute path where it asks the game's
   classes; the Godot repo is read, never written. The expected values are pasted into
   the test (`XGoldens.cs`), and the script is committed so they can be regenerated.
   - **Print a 64-bit float as its bits** (sixteen hexadecimal digits, `GoldenText` reads
     them): `var_to_str` writes a 64-bit float that a 32-bit one holds exactly as that
     one's short text (`0.1` for both 0.1 and the 32-bit float nearest it), so its text
     reads back here up to 6e-8 off, and it drops the sign of -0.
   - **Bit for bit where the inputs can be the same bits.** Arithmetic of +, −, ×, ÷ and
     square roots on 64-bit floats in the same order gives the same bits in GDScript and
     in C#, so a golden whose inputs are doubles, or vectors of numbers a 32-bit float
     holds exactly, is asserted to the last bit. A real ship is loaded with her vectors
     as the 32-bit floats Godot keeps, so she answers to the last bit too
     (`SinkingPhysicsGoldenTests`, `TiltedBoxGoldenTests`).
   - **What Godot rounds on its own way.** A vector the Godot code works out itself and
     keeps (`SinkFailures.panels`: a panel's centre and size) is rounded to 32-bit floats
     there and not here, and no rounding of the ship's data stands in for it.
     `TestData.StructureAsGodotSteps` makes those panels in the test, rounds them and puts
     them among her openings where the stepper compiles them, so a stepped flood is still
     held to the last bit; a vector worked out and read at once (`ShipPower`: a cell's
     middle, where its lamps hang) stays a float's last digit off, and its answers are held
     within a tolerance beside the exact ones.
   - **A long run is held by a digest.** A run of many states (`sink_stepper.gd`: a flood
     stepped to its end) takes every number of every state into a running SHA-256, printed
     every so many steps, and prints the state itself only at keyframes: the test holds
     each digest, so every step is held to the last bit, and the pasted goldens stay small.
     As the sim loads a ship no tolerance holds a flood to Godot's to its end — what gives
     way does so at a threshold, a step sooner or later — so she is held within a share
     until another thing has given way in her than in Godot's, and after that to her
     outcome (the second she is gone).
   - **A bake is held where Godot's own rounding lets it be.** `sink_bake.gd` prints the
     must-sink rule's choice and its bake for every ship and scenario. Godot draws a hit in
     32-bit floats (`SimRng.RandfRange` scales in them too, exactly), keeps a gash's centre
     and size in a `Vector3`, and cuts a parted hull's pieces (`PieceStructure`) into
     32-bit vectors; the sim keeps all three as it works them out. A scenario's bands are
     loaded as Godot holds them, so the rule's draws and its choice are Godot's to the last
     bit as loaded; the test rounds the chosen damage (`TestData.DamageAsGodotHolds`) and
     her panels (`TestData.StructureAsGodotSteps`) and the whole bake is Godot's to the
     last bit — until her hull parts, from where a bake is held to its outcome. Two numbers
     of an unbroken bake stay a float's last digit off: the way a funnel falls and the
     second a cell's lamps short. With neither rounding — as a match here bakes her — the
     rule still chooses Godot's hit, every number of it and of its damage but a gash's
     centre and size (a float's last digit off), and ends as Godot's does, gone within a
     share of the same second; the test prints how far each bake then stands from Godot's.
   - **A timeline's bytes are not Godot's.** Godot compresses each section of
     `SinkTimeline.to_bytes()` with Zstandard; the sim has no packages and no such
     compressor, so a section here is its length and its raw bytes. The numbers a timeline
     keeps are Godot's; its bytes and its digest are the sim's own, the same on every
     runtime, and a timeline never crosses between the two games.
   - **Surfaces are held at seeded points.** `surfaces.gd` asks three ships everything
     `Surfaces` answers without water at a thousand points each, every point the 32-bit
     floats a `Vector3` holds. What is counted or chosen (the floor under a point, where
     it lands, a walk blocked, railed, dropping or seen along, which railing holds a body)
     is the same; a height and a ceiling, which Godot works in 64-bit scalars, are Godot's
     to the last bit; a contact's normal and depth and a clear stretch's ends, which Godot
     works in 32-bit vectors, are held within 2e-7 of their size.
   - **A schedule is held at sampled ticks, on Godot's bake.** `sink_schedule.gd` prints
     four runs' `SinkSchedule` over a baked timeline; the test hands the schedule the bake
     `SinkBakeGoldenTests` holds to Godot's bits, so every tick it works out and
     everything it only reads off the timeline is the same, and what it announces is held
     by a digest. A pose is not Godot's bits — Godot keeps her transform in 32-bit floats
     — and her transform, her cells' water and what is read off them at a point (the
     water there, the current, the way out of the sea, where her fronts stand) are held
     to between 1e-9 and 1e-5 of their size, each kind by what was measured
     (`SinkScheduleGoldenTests.Within`). The way a cell's air goes out is the first
     opening of the highest: two as high tie on a 32-bit transform's last digit, so there
     either is taken when their tops stand within 1e-5 m. Once a hinge forms in her hull the
     bakes differ (above): from there only her pieces and which of them stand are held.
   - **Bodies are held over short episodes.** `movement.gd` runs forty two-second episodes
     on the steamer as she heels, each world made as `MatchSim` makes its own, eight seats
     handed seeded walks, braces, jumps and knocks; `MovementGoldenTests` runs the same.
     Godot rounds a body's point and speed to 32 bits every tick and the sim does not, so
     one tick on every seat and prop is within 1e-6 m of Godot's and in the same state;
     after ten ticks 2 of 600 have gone another way, after thirty 10, after sixty 20, the
     others within 2e-5 m. Those that part do so at a threshold — a body just touching a
     wall as it meets a rail's end, a staggered body the next contact pass still finds
     against the crate it slammed into or does not — and the test caps how many, a few
     over what was measured. Draw a harness's starting points from a stream of their own
     and print them: a point just touching a wall takes another number of draws here
     than in Godot, and every later draw is then another.
   - **Shoves are held over seeded crowds.** `shove_resolver.gd` bends and throws six
     bodies' shoves at once, 250 crowds on each of two ships: who is hit by whom is the
     same, in the same order, and the facing a bent shove takes is within 1.2e-7 rad.
   - **A match is held with scripted seats.** `match_sim.gd` plays `MatchSim` itself, no
     bots: every seat handed a seeded frame a tick — a walk, a look, a shove tapped or
     held, a brace, a jump, a grab. Twenty-four brawls of ninety ticks on the steamer as
     she settles and heels, eight seats in two rows a shove's reach apart, tell Godot's
     events one for one (383 of them: shoves landed, bodies bowled, crates grabbed and
     lost, falls and landings) and after one tick stand within 2e-6 of Godot's; after
     ten ticks 4 of 360 seats and props have gone another way, after thirty 5, after
     sixty 8, after ninety 16, the others within 1e-4. The default match on seed 1701 as
     `MatchSim.Create` makes it — its hit as the transcript tells it, its spawns and
     looks the same to the last number — tells all 61 events of its first 750 ticks as
     Godot does and ends them with every seat and prop within 6e-6. It was this golden
     that showed a fall's landing tick to hang on the float (`Movement.Ceilings`, above).
   - **And in the water, on a second ship.** `wet_match.gd` plays the trawler the same
     way: twelve brawls of 120 ticks as an authored sinking takes her main deck a metre
     under and heels her, every seat with little of its cold meter left, tell Godot's
     events one for one (227 of them: bodies into the water and out of it, sixty-odd
     seats out by the cold, crates afloat and lost) and after one tick stand within
     5e-7 of Godot's; after ten ticks 4 of 144 seats and props have gone another way,
     after thirty 6, after sixty 5, after 120 6 — all but one in one brawl — the others
     within 2.5e-5. Three scenes on her, level and calm, their seats stood as
     `SimFixtures` stands them — a lifebuoy taken off her forecastle rail with a Grab
     press and let go again, a Double life taken at a bonus spot, four swimmers until
     the cold has taken three — tell every event of Godot's and keep every seat and prop
     within 3e-6 at every tick told (`WetMatchGoldenTests`).
   - **The walk graph is held on seeded walks.** `walk_graph.gd` prints, for each of the
     nine ships of `data/ships`, her graph's zones, decks and portals and three hundred
     walks from a point on one platform to the zone of another, her level and dry and
     with her main deck a metre under: what is counted or chosen — each zone's room, each
     platform's deck, each portal's zones and ramp, the zones of both points, whether a
     way is found, which portals it goes through, the highest zone reached — is the
     same, all 2,700 routes of it; a portal's ends, the point steered to and a way's
     cost are held within 5e-6 of their size. It does not hold her graph once she has
     broken or turned onto a side (`WalkPieces`, `Faces`' frames): those are held by the
     ported tests alone.
   - **Ways round over the floor are held square for square.** `floor_way.gd` asks
     `BotFloorWay` for 250 seeded walks on each of three ships, to a point within five
     metres: the way over its squares, over the finer ones and as far as it gets are
     Godot's squares, every one, and the point a bot is walked to is within 5e-6 m. A
     bot's walk on from there (`BotFooting`, `BotStair`, its reckoning) has no golden of
     its own: it is held by the ported tests and by the transcripts below.
   - Turn the extension off in the script (`X.native_off = true`, and
     `NativeVersion.expected = "off"` for a class with no switch of its own, such as
     `SinkNative`; `ContactsNative.off = true` for the contacts of `Surfaces`,
     `PropStands` and `Hazards`) so the GDScript path answers.
3. **Transcripts.** `make match SEED=n` here is compared with `make match SEED=n` in the
   Godot repo: the same ship, scenario and hit, and the same kind of match (who is out
   roughly when and why). Not the same ticks. With every seat standing still on both
   sides, seed 1701 on the steamer gives the same 121 lines in the same order — the same
   hit and must-sink lines, the same seats out by the same cause in the same places, the
   same winner at the same tenth of a second — ten of them up to 0.3 s apart and one
   seat out 5.6 s sooner here. With the bots at every seat a match is of the same kind
   and no more: `tools/godot_goldens/match_transcript.gd` plays the Godot game's match with
   its extension off and, with `--trace=FILE`, writes every tick's digest and every
   seat's frame as `make match TRACE=FILE` does here, so the first line two traces part
   on is the first tick the matches do. Every seat's frame is Godot's for the first three
   to six seconds (ticks 103 to 188 over thirteen matches), until one seat's look or walk
   comes out a single step of its quantum off — a 32-bit angle against a 64-bit one at a
   rounding's edge — and from there the brawl is another brawl. What holds, over
   twenty-one seeds on the steamer (1701, 1 to 20), two on the trawler and two on the
   Titanic, a fast match and a survival one:
   - the hit and the must-sink line are the same in every match, and the sinking's own
     lines the same in the same order to the tenth of a second on the steamer and on the
     trawler's seed 1701; the trawler's seed 7 and the survival match tell the same
     things up to 1.6 s apart and the Titanic's up to a minute apart over her fifteen
     minutes (her bake as a match here bakes it, above);
   - on the steamer the winner is found at 6:33 on average in Godot and 6:19 here
     (medians 7:04 and 6:49, from 2:28 to 11:26 and from 2:17 to 11:30), the first seat is
     out at 1:08 and 1:09, a match's middle exit falls at 2:46 in both, 146 of 147 exits
     are by the cold in both, and a match sees 3.3 and 3.2 bonuses taken, 2.9 and 2.2
     railings broken, 4.9 and 5.0 crates lost or afloat;
   - a match that lasts till she goes ends at the same moment in both (seed 17 at 11:26
     and 11:30, seed 18 at 7:03 and 7:04, seed 19 at 7:21 and 7:20), and a match the
     brawl ends sooner in one ends sooner by minutes: the winner is the same seat in six
     of the twenty-one.
   What turned up on the way was not chance and is the use of the trace: a bot four
   seconds into three matches turned by another square of its way round, which was the
   floor way's search summing its costs in doubles (`BotFloorWay.Find`, above).

### The Godot tests still to port

Every test of `tests/unit/core` and `tests/unit/ai` that asks the sim alone is ported,
test for test, the tests that play a `MatchSim` and the halves of tests that do among
them (#22). Where a Godot test plays a bots-only match, so does its port
(`TestData.Bots`, `BotsOnly`); `test_match_choices` reads the command line through
`sim/Match`'s `MatchArgs`, which `sim/Core.Tests` references for it. A test class takes
the category of the CI job that has room for it (`CLAUDE.md`, Commands). What is left:

- **The Godot game's online scenes:** of `tests/unit/online`, `test_server_loop` and
  `test_secure_draws` are ported with the server (`ServerLoopTests`, `SecureDrawsTests`;
  `--server` is `sim/Server` here, a .NET program, and `--crew` is not ported), and
  `test_online_link`'s native half with the game's Online screen (`Assets/Tests/EditMode`,
  `OnlineLinkTests`); its page's half waits for a web build, which this game has not. The
  rest are the Godot scenes', which the presentation layer replaces: `OnlineSessionTests`
  and `RoomTextTests` hold the session and the room's words instead. The rooms' own tests
  are ported, and the socket has tests of its own (`WebSocketTransportTests`).
- **The Godot game's scenes and art, which the presentation layer here replaces rather
  than ports** (`tests/unit/match`, `art`, `audio`, `game`; of `tests/unit/core`,
  `test_ship_scene_*` and `test_bench_config`), and the four tests of the sim's files that
  ask them: `test_ship_layout_lint`'s
  `test_lifebuoys_hang_on_sea_facing_spans_fewer_than_her_seats` (`ShipSpace`,
  `RailBuoys`, `ShipArt`), `test_water_fronts`' `test_inner_waters_mask_agrees_with_wet`
  (`FrontMask`), `test_walk_graph_titanic_spaces`'
  `test_every_boiler_room_s_aisles_join_on_the_floor_between_her_boilers` (`ShipSpace`'s
  machinery) and what `test_replay_listing` asks of `ReplaysMenu`.
- **Never ported:** the extension's (`test_*_native`, `test_native_version`,
  `test_sink_native*`, the four tests of `test_cells_under` and the one of
  `test_walk_pieces` that hold it to the GDScript; of `tests/unit/ai`,
  `test_blocked_native`, `test_water_native`, `test_bot_stepped_native`,
  `test_walk_search_native`, `test_floor_way_native`), and `test_match_config`'s
  `test_the_data_walk_describes_as_it_did_before_640`, which holds the Godot walk to its
  own history.
- **A match's digests are one golden for every platform.** `test_battle_royale_digests`
  (`FastHitDigestsTests`, its matches played for survival since the battle royale went),
  `test_determinism`'s `test_golden_for_this_platform` (`GoldenForEveryPlatform`) and
  `test_survival_transcript`'s golden hold a bots-only match to
  `sim/Core.Tests/Golden/NAME.txt` (`Goldens.Check`), recorded by `make goldens`. The
  Godot game keeps one file a platform, its maths library being the platform's; the sim's
  is its own (One answer on every machine). They are the sim's digests, never Godot's.
- **What a port says otherwise, its class comment says:** the Godot game hands out one
  resource a file and its tests ask whether two are the same object, where two reads are
  two objects here and are asked whether they hold the same numbers
  (`MatchConfig.Describe`); `assert_push_error` has nothing to hear, the sim logging no
  errors; and a part a Godot test finds by a blocker's id, which the exported data does
  not carry, is found by where it stands (`StairRailingsTests`).

## Data

Ships and balance numbers were exported from the Godot `.tres` files to JSON under `Data/`
by `tools/export_godot_data.gd`, which runs in Godot against `../sinking_ship`. `Data/` is
the game's own since: it changes a number, drops a ship or a field on purpose, and the
Godot files are no longer its source. `make export-data` writes the export to
`sim/Core.Tests/Reference/` instead, the reference the tests held to the Godot game read
(`docs/sim.md`, The reference); unchanged, it re-exports with no diff. The loader refuses
a file with a missing or unknown field, so a renamed field fails a test and not a match;
a field the game dropped that the reference still writes is let be by name
(`reader.Gone`).

- **A change to `Data/`** is the game's: it lists where `Data/` now parts from the
  reference in `ReferenceDataTests` (a file dropped, a field gone), re-records
  `data_numbers.txt` and the goldens it moves (`make goldens`), and leaves every test
  marked `[Reference]` passing on the reference unchanged. A rule changed with it goes
  behind a switch of `MatchConfig` that `TestData.AsReference` turns back.

- **The format.** One object per resource: `"class"` (its `class_name`) first, then every
  stored script property by its Godot name in declaration order, defaults included. A
  sub-resource is inline where it is used (one used twice is written twice); a resource
  with a file of its own is `{"external": "rules/brawl.json"}`. `Vector2` is `[x, y]`,
  `Vector3` `[x, y, z]`, `Rect2` `[x, y, width, height]`, an enum its number, a
  `Dictionary` an array of `[key, value]` pairs in its order, and a float that is no
  number the string `"inf"`, `"-inf"` or `"nan"` (`ShipLayout.white_above` is `"inf"`).
- **Floats.** A vector's components are written as the shortest text that reads back to
  the same 32-bit float (`0.1`), and read here as that float: `DataReader` rounds every
  number of a `Vector2`, `Vector3`, `Rect2`, packed vector array or `PackedFloat32Array`
  (`ReadFloat32Array`) to the nearest 32-bit float (`SimMath.RoundToSingle`), the value
  Godot computes with. A scalar is a 64-bit float in Godot and is read as written. Nothing
  32-bit reaches the sim through a plain number: `JsonTests` holds every vector of every
  ship to it.
- **A loader** is one static function per class in `Runtime/Data/` (`SinkingLoaders`,
  `ShipLoaders`), taking the `JsonValue` and where it is. It builds a `DataReader` for
  its class name, reads every field with the typed `Read…` calls, and ends on
  `reader.End()`, which refuses a field nobody read. A class holding another's calls
  that loader (`reader.ReadObjects("cells", ReadFloodCell)`, `reader.ReadObject(…)`).
  A new slice adds its classes' functions the same way; a field whose class is not
  ported yet is passed over by name with `reader.Skip`, never by ending early (no loader
  skips one now: a ship loads whole, `ReadShipLayout`). A field
  that may name a file of its own is read through `DataFiles.Read`, which takes the
  object inline or loads the file `{"external": …}` names from the `DataFiles` given
  (`ReadSinkScenario`: its hit's bands, its explicit hit, its pacing).
- **Test fixtures** (`tests/fixtures/` of the Godot game: explicit hits, wreck hulls,
  scenarios, pinned seeds, test ships) are exported the same way into
  `sim/Core.Tests/Fixtures/` by `make export-fixtures`, and read through
  `TestData.Fixture`, `Hit`, `FixtureScenario`, `FixtureLayout`, `FixtureStructure` and
  `PinnedSeed`. The exporter takes a source folder and an output folder, `skip=PATH` to
  leave a file out and `part=FOLDER:PROPERTY` to write only one property's resource of
  each file of a folder, as `NAME.PROPERTY.json`; the fixtures are exported whole, the
  test-only ships with them (megabytes each: the Titanic's sisters and the weak steamer),
  which `TestData.Fleet()` plays by name as the Godot game's `Fleet` does.
- **Goldens for data.** The export prints each file's array sizes and
  `tools/godot_goldens/ship_structure.gd` what the Godot classes answer on the loaded
  ships; `ShipDataTests` holds the loaded JSON to both.
