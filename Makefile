# The sim's gates need only the .NET SDK; import, scene, test-unity and build start Unity (UNITY=), capture the built player.
DOTNET ?= $(shell command -v dotnet 2>/dev/null || echo "/c/Program Files/dotnet/dotnet.exe")
SLN := sim/Sim.slnx
# The tests run optimised: the suite takes under half the time, to the same bits. CONFIG=Debug for a debugger.
CONFIG ?= Release
# The Godot game the data is exported from, and the engine that reads it.
GODOT_REPO ?= ../sinking_ship
HERE := $(shell cygpath -m "$(CURDIR)" 2>/dev/null || echo "$(CURDIR)")
UNITY_PROJECT = $$(cygpath -w . 2>/dev/null || pwd)
PLAYER := Build/Windows/SinkingShip.exe
# Every Unity job queues for this machine's shared slots (tools/unity_lock.sh): at most three
# at once, none while RAM is short, no player while the card's memory is, one per worktree;
# CAPTURE_EXCLUSIVE=1 takes them all.
LOCK := sh tools/unity_lock.sh
PLAYER_SCRIPTS := Build/Windows/SinkingShip_Data/Managed/SinkingShip.Game.dll
CAPTURES ?= $(HERE)/captures
# The editor ProjectSettings/ProjectVersion.txt names, where Unity Hub puts it on Windows; UNITY= for any other place.
HUB_UNITY := C:/Program Files/Unity/Hub/Editor/$(shell sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)/Editor/Unity.exe
UNITY ?= $(shell test -f "$(HUB_UNITY)" && echo "$(HUB_UNITY)")

.PHONY: scene test-unity build desktop play capture bench profile need-unity textures models figures
.PHONY: match census serve crowd test test-quick test-long test-bots test-matches test-brains test-stairs test-walks test-slow format format-check check verify import export-data export-fixtures goldens

# One match, headless, as the Godot game's `make match` transcript, every seat a bot of the
# match's tier. SEED=, SHIP=, SEATS=, SCENARIO=, HIT=, FAST=1, BONUSES=0, SECONDS=, STOP=, TRACE=, WARM=1 her shapes built ahead as the game builds them.
match:
	@"$(DOTNET)" run --project sim/Match -c $(CONFIG) -v q -- --data=Data --fixtures=sim/Core.Tests/Fixtures 		$(if $(SEED),--seed=$(SEED)) $(if $(SHIP),--ship=$(SHIP)) $(if $(SEATS),--seats=$(SEATS)) 		$(if $(SCENARIO),--scenario=$(SCENARIO)) $(if $(HIT),--hit=$(HIT)) $(if $(FAST),--fast) 		$(if $(BONUSES),--bonuses=$(BONUSES)) 		$(if $(SECONDS),--seconds=$(SECONDS)) $(if $(STOP),--stop=$(STOP)) $(if $(TRACE),--trace=$(TRACE)) $(if $(WARM),--warm)

# How a ship's sinkings go over many seeds, the must-sink rule's choice for each (the Rust
# game's ADR 0146): a line a seed, then the census; fails where one way takes over MOST of them.
census:
	@"$(DOTNET)" run --project sim/Match -c $(CONFIG) -v q -- --data=Data --census=$(or $(SEEDS),1..200) \
		$(if $(SHIP),--ship=$(SHIP)) $(if $(SCENARIO),--scenario=$(SCENARIO)) $(if $(MOST),--most=$(MOST))

# The game's rooms served over WebSocket, headless, until MATCHES= matches have finished
# (forever without it) or Ctrl+C. PORT= and BIND= over Data/net/server.json's; SEED= makes
# every match's seed repeat, never on a public server.
serve:
	@"$(DOTNET)" run --project sim/Server -c $(CONFIG) -v q -- --data=Data 		$(if $(PORT),--port=$(PORT)) $(if $(BIND),--bind=$(BIND)) $(if $(MATCHES),--matches=$(MATCHES)) $(if $(SEED),--seed=$(SEED))

# Players played by a program against a server (`make serve` on this machine unless SERVER=),
# a thread a room, reporting every EVERY= seconds what they see: PLAYERS= (8) in rooms of
# PER_ROOM= (8), made and chosen by their first (SHIP=, SEATS=) or QUICK=1 games, walked in
# circles or BOTS=1, for SECONDS= (60), STAGGER= seconds between rooms.
crowd:
	@"$(DOTNET)" run --project sim/Crowd -c $(CONFIG) -v q -- --data=Data $(if $(SERVER),--server=$(SERVER)) \
		$(if $(PLAYERS),--players=$(PLAYERS)) $(if $(PER_ROOM),--per-room=$(PER_ROOM)) $(if $(SHIP),--ship=$(SHIP)) \
		$(if $(SEATS),--seats=$(SEATS)) $(if $(QUICK),--quick) $(if $(BOTS),--bots) $(if $(SECONDS),--seconds=$(SECONDS)) \
		$(if $(EVERY),--every=$(EVERY)) $(if $(STAGGER),--stagger=$(STAGGER))

# TIMES=1 prints every test with the time it took, as CI does: what to split a job by.
LOGGER := $(if $(TIMES),--logger "console;verbosity=normal")
# ANALYZERS=0 builds without the analyzers, as CI's test jobs do: its gates job runs them
# all (dotnet format), and the build is a fifth shorter without them on CI's two threads.
NO_ANALYZERS := $(if $(filter 0,$(ANALYZERS)),-p:RunAnalyzers=false)

test:
	"$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) $(NO_ANALYZERS) $(if $(FILTER),--filter "$(FILTER)") $(LOGGER)

# The suite in the eight parts CI runs side by side, a test in the first of these its
# categories name: the Titanic's bakes (Slow), the bots walked up her ladders and along her
# shell (Walks), down her stairs and through her doorways (Stairs), their brains and
# bonuses (Brains), whole matches played (Matches), a whole ship walked or linted (Long),
# the bots' own (Bots), and the tests of no category (test-quick). HALF=1 or HALF=2 runs
# only the test classes whose names begin with a letter of that half of test-quick's or
# test-slow's alphabet (QUICK_1 and QUICK_2, SLOW_1 and SLOW_2): CI runs each of those two
# parts as two jobs, ten in all. When one half grows past the other, move a letter across,
# judged on the share of the part's time each letter has in CI's logs (TIMES=1), not on
# one run's job times: runners differ in speed by half again.
T := "$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) $(NO_ANALYZERS) $(LOGGER) --filter
QUICK_1 := A B C D E F G H I J K L M N O P Q R
QUICK_2 := S T U V W X Y Z
SLOW_1 := A B C D E F G H I J K L M N O P Q R S
SLOW_2 := T U V W X Y Z
empty :=
space := $(empty) $(empty)
# The filter of the half HALF names: every class of the suite's one namespace whose name begins so.
half = $(if $(HALF),&($(subst $(space),|,$(foreach letter,$($(1)_$(HALF)),FullyQualifiedName~Core.Tests.$(letter)))))
NOT_SLOW := TestCategory!=Slow
NOT_WALKS := $(NOT_SLOW)&TestCategory!=Walks
NOT_STAIRS := $(NOT_WALKS)&TestCategory!=Stairs
NOT_BRAINS := $(NOT_STAIRS)&TestCategory!=Brains
NOT_MATCHES := $(NOT_BRAINS)&TestCategory!=Matches
NOT_LONG := $(NOT_MATCHES)&TestCategory!=Long

test-quick:
	$(T) "$(NOT_LONG)&TestCategory!=Bots$(call half,QUICK)"

test-bots:
	$(T) "TestCategory=Bots&$(NOT_LONG)"

test-long:
	$(T) "TestCategory=Long&$(NOT_MATCHES)"

test-matches:
	$(T) "TestCategory=Matches&$(NOT_BRAINS)"

test-brains:
	$(T) "TestCategory=Brains&$(NOT_STAIRS)"

test-stairs:
	$(T) "TestCategory=Stairs&$(NOT_WALKS)"

test-walks:
	$(T) "TestCategory=Walks&$(NOT_SLOW)"

test-slow:
	$(T) "TestCategory=Slow$(call half,SLOW)"

# The goldens (R6), sim/Core.Tests/Golden/NAME.txt, one file for every platform: a golden test
# prints the text it worked out whenever none is recorded or it is not the golden's
# (Goldens.Check), and tools/goldens.py writes it. Without RUN the golden tests run here and
# what this machine works out is written; RUN=<verify run id> writes what CI worked out in
# that run, to see a platform that parts from this one. PYTHON= names the Python 3.
PYTHON ?= python3
goldens:
	$(if $(RUN),$(PYTHON) tools/goldens.py --run $(RUN),"$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) --filter "TestCategory=Golden" --logger "console;verbosity=normal" | $(PYTHON) tools/goldens.py --log -)

format:
	"$(DOTNET)" format $(SLN)

format-check:
	"$(DOTNET)" format $(SLN) --verify-no-changes

check:
	bash tools/check_engine_free.sh

verify: check format-check test
	@echo "verify: PASS"

import:
	@test -n "$(UNITY)" || { echo "import: set UNITY to the editor named in ProjectSettings/ProjectVersion.txt"; exit 1; }
	@mkdir -p Logs
	$(LOCK) "$(UNITY)" -batchmode -quit -projectPath "$$(cygpath -w . 2>/dev/null || pwd)" -logFile Logs/import.log; \
	status=$$?; grep -E "error CS" Logs/import.log | sort -u; \
	[ $$status -eq 0 ] && echo "import: PASS" || { echo "import: FAIL (Logs/import.log)"; exit 1; }

need-unity:
	@test -n "$(UNITY)" || { echo "set UNITY to the editor named in ProjectSettings/ProjectVersion.txt"; exit 1; }
	@mkdir -p Logs

# The scanned CC0 sets her paints are made of, fetched from Poly Haven and packed for HDRP
# into Assets/Art/Textures (tools/fetch_textures.py; Assets/Art/SOURCES.md records them).
# Needs Pillow; PYTHON= the interpreter, SETS= to pack only some.
textures:
	$(or $(PYTHON),python3) tools/fetch_textures.py $(SETS) && echo "textures: PASS"

# The models she is dressed with: each Assets/Art/Models/NAME/Source~/NAME.blend written out
# again as the NAME.fbx beside it, the one way every export is made (tools/export_model.py).
# BLENDER= the Blender 4.5 to run; MODELS="lamps doors" for some. An .fbx carries the time it
# was written, so one re-exported unchanged still differs: commit only what was remodelled.
models:
	@test -n "$(BLENDER)" || { echo "models: set BLENDER to a Blender 4.5"; exit 1; }
	@for source in $(if $(MODELS),$(foreach model,$(MODELS),Assets/Art/Models/$(model)/Source~/$(model).blend),Assets/Art/Models/*/Source~/*.blend); do 		"$(BLENDER)" -b "$$source" --python tools/export_model.py 2>&1 | grep -E "^export: |Error" || { echo "models: FAIL ($$source)"; exit 1; }; 	done; echo "models: PASS"

# The people her seats are drawn as: each Assets/Art/Figures/NAME/Source~/NAME.blend written
# out again as the NAME.fbx beside it (tools/export_figure.py): its rig, its meshes, its takes.
# BLENDER= the Blender 4.5 to run. The file itself is built by tools/figures/person.py in a
# Blender that has MPFB and MakeHuman's system assets (tools/fetch_figures.py fetches both).
figures:
	@test -n "$(BLENDER)" || { echo "figures: set BLENDER to a Blender 4.5"; exit 1; }
	@for source in Assets/Art/Figures/*/Source~/*.blend; do \
		"$(BLENDER)" -b "$$source" --python tools/export_figure.py 2>&1 | grep -E "^export: |Error" || { echo "figures: FAIL ($$source)"; exit 1; }; \
	done; echo "figures: PASS"

# The match scene, its paints and its sky, written from Assets/Game/Editor/SceneAuthoring.cs.
scene: need-unity
	$(LOCK) "$(UNITY)" -batchmode -quit -projectPath "$(UNITY_PROJECT)" -executeMethod SinkingShip.Game.Editor.SceneAuthoring.Build -logFile Logs/scene.log; \
	status=$$?; grep -E "error CS|Exception" Logs/scene.log | sort -u; \
	[ $$status -eq 0 ] && echo "scene: PASS" || { echo "scene: FAIL (Logs/scene.log)"; exit 1; }

# The edit-mode tests (Assets/Tests/EditMode) under the editor's Mono: the sim's golden match.
# FILTER= only the tests whose full names it matches (Unity's -testFilter: a name, a regex, ;-separated).
test-unity: need-unity
	$(LOCK) "$(UNITY)" -batchmode -projectPath "$(UNITY_PROJECT)" -runTests -testPlatform EditMode $(if $(FILTER),-testFilter "$(FILTER)") -testResults "$(HERE)/Logs/test-unity.xml" -logFile Logs/test-unity.log; \
	status=$$?; grep -E "error CS|^mono match:" Logs/test-unity.log | sort -u; \
	grep -oE '<test-run [^>]*' Logs/test-unity.xml | grep -oE '(result|total|passed|failed|inconclusive)="[^"]*"' | tr '\n' ' '; echo; \
	[ $$status -eq 0 ] && echo "test-unity: PASS" || { echo "test-unity: FAIL (Logs/test-unity.xml, Logs/test-unity.log)"; exit 1; }

# A Windows player in Build/Windows, Data copied into its StreamingAssets (PlayerBuild); DEV=1 a
# development one, whose bench also ranks every timed marker of the engine (BenchRun).
# What it was built from is kept beside it (STAMP: the commit's trees and whatever the
# checkout has over them, by content, since a file git restores is new by its date).
BUILT_FROM := Assets Packages Data ProjectSettings
STAMP = { for tree in $(BUILT_FROM); do git rev-parse HEAD:$$tree; done; git status --porcelain -- $(BUILT_FROM); git diff HEAD -- $(BUILT_FROM); } | git hash-object --stdin
# The two files a batch run of the editor is known to rewrite are put back when they had no
# change of yours before it, so the player stays one of the checkout it was built from.
REWRITTEN := Assets/Settings/HDRPDefaultResources/HDRenderPipelineGlobalSettings.asset ProjectSettings/GraphicsSettings.asset
build: need-unity
	@stamp=$$($(STAMP)); rm -f $(PLAYER).sources; yours=$$(git status --porcelain -- $(REWRITTEN)); \
	$(LOCK) "$(UNITY)" -batchmode -quit -projectPath "$(UNITY_PROJECT)" -buildTarget Win64 -executeMethod SinkingShip.Game.Editor.PlayerBuild.Windows $(if $(DEV),-developmentPlayer) -logFile Logs/build.log; \
	status=$$?; grep -E "error CS|^build: " Logs/build.log | sort -u; \
	[ -n "$$yours" ] || git checkout -q -- $(REWRITTEN); \
	[ $$status -eq 0 ] && test -f $(PLAYER) || { echo "build: FAIL (Logs/build.log)"; exit 1; }; 	if ! test -f $(PLAYER_SCRIPTS) || grep -qE "referenced script.*is missing|Script attached to .* is missing" Logs/build.log; then 		echo "build: FAIL: the player has no scripts (a copied Library that did not import them): delete Library/Bee and Library/ScriptAssemblies, make import, make build"; exit 1; fi; 	echo "$$stamp" > $(PLAYER).sources && echo "build: PASS"

# The player put on the Desktop, to start with a double-click: built first unless Build/Windows
# already holds one of this checkout as it is (REBUILD=1 builds it again), then its folder copied
# to "Last One Dry" on the Desktop (DEST= another folder), the copy there before replaced. Only a
# folder holding a player, or none, is replaced; Unity's do-not-ship folder stays behind.
DESKTOP = $(shell powershell.exe -NoProfile -Command "[Environment]::GetFolderPath('Desktop')" 2>/dev/null | tr -d '\r')
desktop:
	@if [ -n "$(REBUILD)" ] || [ "$$(cat $(PLAYER).sources 2>/dev/null)" != "$$($(STAMP))" ]; then \
		echo "desktop: building $(PLAYER), some minutes"; $(MAKE) --no-print-directory build || exit 1; fi
	@dest="$$(cygpath -u "$(or $(DEST),$(DESKTOP)/Last One Dry)" 2>/dev/null || echo "$(or $(DEST),$(DESKTOP)/Last One Dry)")"; \
	[ -n "$(or $(DEST),$(DESKTOP))" ] || { echo "desktop: FAIL: no Desktop folder found: DEST= one"; exit 1; }; \
	if [ -e "$$dest" ] && [ ! -f "$$dest/SinkingShip.exe" ]; then \
		echo "desktop: FAIL: $$dest is there and holds no player: DEST= another folder"; exit 1; fi; \
	rm -rf "$$dest" && mkdir -p "$$dest" && \
	for f in Build/Windows/*; do case "$$f" in *_DoNotShip*|*_ButDontShipItWithYourGame|*.sources) ;; *) cp -r "$$f" "$$dest/" || exit 1;; esac; done && \
	echo "desktop: PASS: $$(cygpath -w "$$dest/SinkingShip.exe" 2>/dev/null || echo "$$dest/SinkingShip.exe")"

# The game from a terminal: the built player on the match asked for, you at seat 0 and a bot
# at every other. It builds the player first when there is none (REBUILD=1 builds it again)
# and says when the one it starts was built from other sources than the checkout has (FRESH=1
# builds it again then, as ./play does). SEED=, SHIP=, SEATS=,
# SCENARIO=, FAST=1, BONUSES=0, WATCH=1 a bot at seat 0 too, AUTOPILOT=1 a bot playing
# seat 0 that stays yours to see (its plates), LANGUAGE=fr, TIME=dusk; W= and H= a
# window of that size, full screen without. What the match was is printed when it is quit.
# DRIVE=dir has an agent play seat 0 from batches of commands in dir/in (PlayDriver): windowed,
# unfocused, the machine's own keys and mouse left alone.
play:
	@if [ -n "$(REBUILD)" ] || [ ! -f $(PLAYER) ] \
		|| { [ -n "$(FRESH)" ] && [ "$$(cat $(PLAYER).sources 2>/dev/null)" != "$$($(STAMP))" ]; }; then \
		echo "play: building $(PLAYER), some minutes"; $(MAKE) --no-print-directory build || exit 1; fi
	@[ "$$(cat $(PLAYER).sources 2>/dev/null)" = "$$($(STAMP))" ] \
		|| echo "play: $(PLAYER) was not built from this checkout as it is: make play REBUILD=1 builds it again"
	@mkdir -p Logs
	@$(PLAYER) $(if $(W)$(H),-screen-fullscreen 0 -screen-width $(or $(W),1920) -screen-height $(or $(H),1080),-screen-fullscreen 1) \
		-logFile "$(HERE)/Logs/play.log" \
		$(if $(SEED),--seed=$(SEED)) $(if $(SHIP),--ship=$(SHIP)) $(if $(SEATS),--seats=$(SEATS)) \
		$(if $(SCENARIO),--scenario=$(SCENARIO)) $(if $(FAST),--fast) \
		$(if $(BONUSES),--bonuses=$(BONUSES)) $(if $(WATCH),--watch) $(if $(AUTOPILOT),--autopilot) $(if $(LANGUAGE),--language=$(LANGUAGE)) $(if $(TIME),--time=$(TIME)) \
		$(if $(DRIVE),--play="$(DRIVE)") $(if $(CONNECT),--connect=$(CONNECT)) $(if $(CREATE),--create) 		$(if $(ROOM),--room=$(ROOM)) $(if $(NAME),--name="$(NAME)") > /dev/null; \
	status=$$?; grep -E "^match: |Exception" Logs/play.log | sort -u; \
	[ $$status -eq 0 ] || { echo "play: FAIL (Logs/play.log)"; exit 1; }

# The capture sweep from the running game (CaptureRun): the built player, windowed, shoots
# itself into captures/ with captures.txt beside the PNGs, and quits. Every seat a bot, the
# match played to her end, as every match is, so it lasts to the later shots. SEED=, SHIP=, LATE= seconds, FAST=1, TIME=dusk,
# W= and H= the window (1920 by 1080), CAPTURES= the folder, SHOTS=50,51 only the shots whose names begin so (no frames timed).
capture:
	@test -f $(PLAYER) || { echo "capture: no $(PLAYER): make build UNITY=… first"; exit 1; }
	@mkdir -p Logs
	$(LOCK) sh tools/capture_watch.sh Logs/capture.log $(or $(MINUTES),60) $(PLAYER) -screen-fullscreen 0 -screen-width $(or $(W),1920) -screen-height $(or $(H),1080) -logFile "$(HERE)/Logs/capture.log" \
		--capture="$(CAPTURES)" --watch --seed=$(or $(SEED),1701) \
		$(if $(SHIP),--ship=$(SHIP)) $(if $(LATE),--late=$(LATE)) $(if $(FAST),--fast) $(if $(SHOTS),--shots=$(SHOTS)) $(if $(CAPSULES),--capsules) $(if $(TIME),--time=$(TIME)) --language=$(or $(LANGUAGE),en); \
	status=$$?; grep -E "^(match|capture): |Exception" Logs/capture.log | sort -u; \
	[ $$status -eq 0 ] && test -f "$(CAPTURES)/captures.txt" && cat "$(CAPTURES)/captures.txt" && echo "capture: PASS" \
		|| { echo "capture: FAIL (Logs/capture.log)"; exit 1; }

# A match timed (BenchRun): the built player loads it, plays SECONDS (30) of it once her
# countdown is over, from the watched seat's eyes with VSync and the cap off, and quits; the
# load's steps and the frames' times are printed (its `load:` and `bench:` lines). SEED= (1701),
# SHIP= (titanic), W= H= the window (1920 by 1080), FAST=1, TIME=dusk, LATE= seconds of her match
# played ahead, held, before the timed ones (her sinking, not the calm before it); COSTS=1 then holds the
# match and weighs what each costly part of the look takes of a frame; RAW=1, in a development
# player, writes the engine's profile of her load and of the timing, every thread's samples,
# for `make profile` to read (Logs/bench-load.raw, Logs/bench-play.raw). MENU=SECONDS loads her as a
# Play from the menu does: the menu stands SECONDS on her choices, her sinking baked ahead on a seed
# of its own meanwhile, then plays them, her load timed from the Play. It takes every slot of
# the machine's queue (CAPTURE_EXCLUSIVE): a frame's time means nothing while another player
# shares the card. Run it on the same seed before and after a change made for speed.
bench:
	@test -f $(PLAYER) || { echo "bench: no $(PLAYER): make build UNITY=… first"; exit 1; }
	@mkdir -p Logs
	@CAPTURE_EXCLUSIVE=1 MAXGB=$(or $(MAXGB),24) $(if $(COSTS),BENCH_COSTS=1) $(if $(RAW),BENCH_RAW="$(HERE)/Logs") $(LOCK) sh tools/capture_watch.sh Logs/bench.log $(or $(MINUTES),20) $(PLAYER) -screen-fullscreen 0 -screen-width $(or $(W),1920) -screen-height $(or $(H),1080) -logFile "$(HERE)/Logs/bench.log" \
		--bench=$(or $(SECONDS),30) --watch --seed=$(or $(SEED),1701) --ship=$(or $(SHIP),titanic) $(if $(MENU),--menu=$(MENU)) $(if $(LATE),--late=$(LATE)) $(if $(FAST),--fast) $(if $(TIME),--time=$(TIME)) --language=en; \
	status=$$?; grep -E "^(load|bench|match|models|costliest models): |Exception" Logs/bench.log; \
	[ $$status -eq 0 ] && grep -q "^bench: " Logs/bench.log && echo "bench: PASS" || { echo "bench: FAIL (Logs/bench.log)"; exit 1; }

# The engine's profiles a development player's bench wrote (make bench RAW=1) read in the editor
# (BenchProfile): Logs/bench-profile.txt, every thread's samples of her load, her first frames
# and the timing. PROFILE_FIND="ReadValue|GC.Collect" the samples to find with their chains
# (by default the graphics device's waits), PROFILE_MS= a slow frame's milliseconds (33.4).
profile: need-unity
	$(LOCK) "$(UNITY)" -batchmode -quit -projectPath "$(UNITY_PROJECT)" -executeMethod SinkingShip.Game.Editor.BenchProfile.Read -logFile Logs/profile.log; \
	status=$$?; grep -E "error CS|^profile: " Logs/profile.log | sort -u; \
	[ $$status -eq 0 ] && echo "profile: PASS" || { echo "profile: FAIL (Logs/profile.log)"; exit 1; }

# The reference's data: the Godot game's data/ as JSON, frozen with the tests that hold the sim
# to its answers (sim/Core.Tests/Reference). The game's own data, Data, is never written here.
export-data:
	@test -n "$(GODOT)" || { echo "export-data: set GODOT to the Godot 4 engine the game in GODOT_REPO runs on"; exit 1; }
	"$(GODOT)" --headless --path "$(GODOT_REPO)" -s "$(HERE)/tools/export_godot_data.gd" -- res://data "$(HERE)/sim/Core.Tests/Reference"

# The Godot tests' fixtures the ported tests read, the test-only ships whole (Fleet).
export-fixtures:
	@test -n "$(GODOT)" || { echo "export-fixtures: set GODOT to the Godot 4 engine the game in GODOT_REPO runs on"; exit 1; }
	"$(GODOT)" --headless --path "$(GODOT_REPO)" -s "$(HERE)/tools/export_godot_data.gd" -- res://tests/fixtures "$(HERE)/sim/Core.Tests/Fixtures"
