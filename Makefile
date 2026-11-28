# The sim's gates need only the .NET SDK; `import` is the one target that starts Unity.
DOTNET ?= $(shell command -v dotnet 2>/dev/null || echo "/c/Program Files/dotnet/dotnet.exe")
SLN := sim/Sim.slnx
# The tests run optimised: the suite takes under half the time, to the same bits. CONFIG=Debug for a debugger.
CONFIG ?= Release
# The Godot game the data is exported from, and the engine that reads it.
GODOT_REPO ?= ../sinking_ship
HERE := $(shell cygpath -m "$(CURDIR)" 2>/dev/null || echo "$(CURDIR)")

.PHONY: match test test-quick test-long test-bots test-matches test-brains test-stairs test-walks test-slow format format-check check verify import export-data export-fixtures goldens

# One match, headless, as the Godot game's `make match` transcript, every seat a bot of the
# match's tier. SEED=, SHIP=, SEATS=, SCENARIO=, HIT=, FAST=1, GOAL=, BONUSES=0, SECONDS=, STOP=, TRACE=.
match:
	@"$(DOTNET)" run --project sim/Match -c $(CONFIG) -v q -- --data=Data --fixtures=sim/Core.Tests/Fixtures 		$(if $(SEED),--seed=$(SEED)) $(if $(SHIP),--ship=$(SHIP)) $(if $(SEATS),--seats=$(SEATS)) 		$(if $(SCENARIO),--scenario=$(SCENARIO)) $(if $(HIT),--hit=$(HIT)) $(if $(FAST),--fast) 		$(if $(GOAL),--goal=$(GOAL)) $(if $(BONUSES),--bonuses=$(BONUSES)) 		$(if $(SECONDS),--seconds=$(SECONDS)) $(if $(STOP),--stop=$(STOP)) $(if $(TRACE),--trace=$(TRACE))

# TIMES=1 prints every test with the time it took, as CI does: what to split a job by.
LOGGER := $(if $(TIMES),--logger "console;verbosity=normal")

test:
	"$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) $(if $(FILTER),--filter "$(FILTER)") $(LOGGER)

# The suite in the eight parts CI runs side by side, a test in the first of these its
# categories name: the Titanic's bakes (Slow), the bots walked up her ladders and along her
# shell (Walks), down her stairs and through her doorways (Stairs), their brains and
# bonuses (Brains), whole matches played (Matches), a whole ship walked or linted (Long),
# the bots' own (Bots), and the tests of no category (test-quick).
T := "$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) $(LOGGER) --filter
NOT_SLOW := TestCategory!=Slow
NOT_WALKS := $(NOT_SLOW)&TestCategory!=Walks
NOT_STAIRS := $(NOT_WALKS)&TestCategory!=Stairs
NOT_BRAINS := $(NOT_STAIRS)&TestCategory!=Brains
NOT_MATCHES := $(NOT_BRAINS)&TestCategory!=Matches
NOT_LONG := $(NOT_MATCHES)&TestCategory!=Long

test-quick:
	$(T) "$(NOT_LONG)&TestCategory!=Bots"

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
	$(T) "TestCategory=Slow"

# The goldens (R6), sim/Core.Tests/Golden/NAME.<os>-<arch>.txt: a golden test prints the text
# it worked out whenever its platform has none or it is not the golden's (Goldens.Check), and
# tools/goldens.py writes it. RUN=<verify run id> takes CI's from that run's logs; without it
# the golden tests run here and this machine's are written. PYTHON= names the Python 3.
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
	"$(UNITY)" -batchmode -quit -projectPath "$$(cygpath -w . 2>/dev/null || pwd)" -logFile Logs/import.log; \
	status=$$?; grep -E "error CS" Logs/import.log | sort -u; \
	[ $$status -eq 0 ] && echo "import: PASS" || { echo "import: FAIL (Logs/import.log)"; exit 1; }

export-data:
	@test -n "$(GODOT)" || { echo "export-data: set GODOT to the Godot 4 engine the game in GODOT_REPO runs on"; exit 1; }
	"$(GODOT)" --headless --path "$(GODOT_REPO)" -s "$(HERE)/tools/export_godot_data.gd" -- res://data "$(HERE)/Data"

# The Godot tests' fixtures the ported tests read, the test-only ships whole (Fleet).
export-fixtures:
	@test -n "$(GODOT)" || { echo "export-fixtures: set GODOT to the Godot 4 engine the game in GODOT_REPO runs on"; exit 1; }
	"$(GODOT)" --headless --path "$(GODOT_REPO)" -s "$(HERE)/tools/export_godot_data.gd" -- res://tests/fixtures "$(HERE)/sim/Core.Tests/Fixtures"
