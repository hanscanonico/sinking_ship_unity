#!/bin/sh
# Usage: tools/capture_watch.sh LOG MINUTES PLAYER ARGS...
# Runs a capture's player and watches its log: a player built from a Library whose scripts
# did not import ("The referenced script on this Behaviour ... is missing!") never takes a shot
# and never quits, so it is stopped at once with the cure named; and any player still running
# after MINUTES is stopped. The player's own exit status is passed through otherwise.
log=$1; minutes=$2; shift 2
rm -f "$log"
"$@" &
pid=$!
start=$(date +%s)
while kill -0 "$pid" 2>/dev/null; do
  if grep -q "The referenced script on this Behaviour" "$log" 2>/dev/null; then
    kill "$pid" 2>/dev/null; wait "$pid" 2>/dev/null
    echo "capture: the player's scripts are missing (its Library did not import them): run make import, then make build"
    exit 3
  fi
  if [ $(( $(date +%s) - start )) -ge $(( minutes * 60 )) ]; then
    kill "$pid" 2>/dev/null; wait "$pid" 2>/dev/null
    echo "capture: still running after $minutes minutes, stopped"
    exit 4
  fi
  sleep 5
done
wait "$pid"
