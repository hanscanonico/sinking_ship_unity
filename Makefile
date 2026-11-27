# The sim's gates need only the .NET SDK; `import` is the one target that starts Unity.
DOTNET ?= $(shell command -v dotnet 2>/dev/null || echo "/c/Program Files/dotnet/dotnet.exe")
SLN := sim/Sim.slnx

.PHONY: test format format-check check verify import

test:
	"$(DOTNET)" test $(SLN) --nologo $(if $(FILTER),--filter "$(FILTER)")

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
