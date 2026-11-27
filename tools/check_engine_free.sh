#!/usr/bin/env bash
# The engine-free rule: the sim in Packages/com.sinkingship.core is plain, deterministic
# C#. Fails on any use of the engine, a clock, a thread, unseeded randomness, or
# System.Math outside SimMath.cs. Comment lines are not read.
set -u
cd "$(dirname "$0")/.."
core=Packages/com.sinkingship.core
status=0

if ! grep -q '"noEngineReferences": true' "$core/Runtime/SinkingShip.Core.asmdef"; then
	echo "check: $core/Runtime/SinkingShip.Core.asmdef must set noEngineReferences to true"
	status=1
fi

deny() { # deny <what it is> <regex> [file to exempt]
	local hits
	hits=$(grep -rnE --include='*.cs' "$2" "$core" | grep -vE '^[^:]+:[0-9]+:\s*//' || true)
	if [ -n "${3:-}" ]; then
		hits=$(printf '%s\n' "$hits" | grep -v "/$3:" || true)
	fi
	if [ -n "$hits" ]; then
		echo "check: $1 in the sim:"
		printf '%s\n' "$hits" | sed 's/^/  /'
		status=1
	fi
}

deny "the engine" '\bUnity(Engine|Editor)\b'
deny "a clock" '\b(DateTime|DateTimeOffset|Stopwatch|TimeProvider)\b|Environment\.TickCount'
deny "a thread" 'System\.Threading|\b(Thread|Task|Parallel)\.'
deny "unseeded randomness" 'new (System\.)?Random\(\)|Random\.Shared|\bGuid\.NewGuid'
deny "System.Math outside SimMath" '\bMathF?\.' 'SimMath.cs'

[ "$status" -eq 0 ] && echo "check: PASS"
exit "$status"
