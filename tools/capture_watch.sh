#!/bin/sh
# Usage: tools/capture_watch.sh LOG MINUTES PLAYER ARGS...
# Runs a capture's player and watches its log: a player built from a Library whose scripts
# did not import ("The referenced script on this Behaviour ... is missing!") never takes a shot
# and never quits, so it is stopped at once with the cure named; any player still running
# after MINUTES is stopped; and one whose memory grows past MAXGB (default 10; a Titanic
# capture once grew to 17 GB and starved the machine) is stopped. The player's own exit
# status is passed through otherwise.
log=$1; minutes=$2; shift 2
maxgb=${MAXGB:-10}
rm -f "$log"
"$@" &
pid=$!
start=$(date +%s)
# the player's working set in GB, from Windows' own count (0 where it cannot be read)
player_gb() {
  winpid=$(cat "/proc/$pid/winpid" 2>/dev/null) || { echo 0; return; }
  tasklist //FI "PID eq $winpid" //FO CSV //NH 2>/dev/null \
    | awk -F'","' 'NF >= 5 { gsub(/[^0-9]/, "", $5); printf "%d", $5 / 1048576; found = 1; exit } END { if (!found) print 0 }'
}
ticks=0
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
  ticks=$((ticks + 1))
  if [ $((ticks % 3)) = 0 ]; then
    gb=$(player_gb)
    if [ "${gb:-0}" -ge "$maxgb" ]; then
      kill "$pid" 2>/dev/null; wait "$pid" 2>/dev/null
      echo "capture: the player grew past $maxgb GB of memory ($gb GB), stopped; MAXGB= raises the cap"
      exit 5
    fi
  fi
  sleep 5
done
wait "$pid"
