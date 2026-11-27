# The sim's gates need only the .NET SDK; `import` is the one target that starts Unity.
DOTNET ?= $(shell command -v dotnet 2>/dev/null || echo "/c/Program Files/dotnet/dotnet.exe")
SLN := sim/Sim.slnx
# The tests run optimised: the suite takes under half the time, to the same bits. CONFIG=Debug for a debugger.
CONFIG ?= Release
# The Godot game the data is exported from, and the engine that reads it.
GODOT_REPO ?= ../sinking_ship
HERE := $(shell cygpath -m "$(CURDIR)" 2>/dev/null || echo "$(CURDIR)")

.PHONY: test test-quick test-slow format format-check check verify import export-data export-fixtures

test:
	"$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) $(if $(FILTER),--filter "$(FILTER)")

# The suite in the two halves CI runs side by side: every test but the Titanic's bakes, and those.
test-quick:
	"$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) --filter "TestCategory!=Slow"

test-slow:
	"$(DOTNET)" test $(SLN) --nologo -c $(CONFIG) --filter "TestCategory=Slow"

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

# The Godot tests' fixtures the ported tests read: every one but the weak steamer, and of
# the Titanic's sisters their structures alone (their layouts wait for ShipLayout).
export-fixtures:
	@test -n "$(GODOT)" || { echo "export-fixtures: set GODOT to the Godot 4 engine the game in GODOT_REPO runs on"; exit 1; }
	"$(GODOT)" --headless --path "$(GODOT_REPO)" -s "$(HERE)/tools/export_godot_data.gd" -- res://tests/fixtures "$(HERE)/sim/Core.Tests/Fixtures" skip=ships/steamer_weak.tres part=ships:structure
