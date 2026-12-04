#!/bin/sh
# Usage: sh tools/unity_lock.sh <command ...>
#
# The Makefile runs every Unity job through this (make import, scene, test-unity, build and a
# capture's player), so the agents and sessions sharing this machine queue for it instead of
# running it out of memory. Locks live in the worktrees folder beside the main checkout
# (../<repo>-worktrees, CLAUDE.md's Working here), shared with every worktree's copy of this file. A job runs in one of SLOTS shared slots:
#   - at most SLOTS jobs at once (CAPTURE_SLOTS, default 3);
#   - a job starts only while at least MINFREE_GB of RAM is free (CAPTURE_MINFREE_GB, default 6),
#     and no sooner than STAGGER seconds after the last start (CAPTURE_STAGGER, default 45),
#     so a job that has just started has taken its memory before the next one looks;
#   - a player (a capture's or a bench's) starts only while at least MINFREE_VRAM_GB of the
#     card's memory is free (CAPTURE_MINFREE_VRAM_GB, default 5; read from nvidia-smi, not
#     checked where there is none): the Titanic takes about 4 GB of this machine's 8, and two
#     or three players over its budget hung the card (DXGI_ERROR_DEVICE_HUNG), which kills
#     every player on it, the owner's own game among them. A game the owner plays counts too;
#   - one job at a time per worktree (Unity takes one editor per project folder);
#   - CAPTURE_EXCLUSIVE=1 takes every slot: use it for frame-time measurements, which are
#     meaningless while other players share the GPU. While one waits it drains the queue: no
#     new job starts (a .capture-drain.<pid> marker), so it is not starved of the last slot.
# A slot is a mkdir lock; one whose owner process is gone is taken back. A job run under a
# held lock (CAPTURE_LOCK_HELD, which this sets) runs at once, so a locked script that calls
# make capture does not wait on itself; so does any job on CI (CI=true) or where the
# worktrees folder does not exist. Change this file by writing a new one and moving it over
# this one: sh reads a script as it runs it, and a job waiting in a file edited in place dies.
if [ -n "$CAPTURE_LOCK_HELD" ] || [ "$CI" = true ]; then exec "$@"; fi
common=$(git rev-parse --path-format=absolute --git-common-dir 2>/dev/null)
D=${CAPTURE_LOCK_DIR:-${common:+${common%/.git}-worktrees}}
[ -n "$D" ] && [ -d "$D" ] || exec "$@"
export CAPTURE_LOCK_HELD=1
SLOTS=${CAPTURE_SLOTS:-3}
MINFREE_GB=${CAPTURE_MINFREE_GB:-6}
MINFREE_VRAM_GB=${CAPTURE_MINFREE_VRAM_GB:-5}
STAGGER=${CAPTURE_STAGGER:-45}
CMD="$*"
TREE=$(git rev-parse --show-toplevel 2>/dev/null || pwd)
TREE_LOCK="$D/.capture-tree-$(printf '%s' "$TREE" | md5sum | cut -c1-12)"

# slot 1 keeps the old single lock's path, so a job still waiting under the old script counts too
slot_path() { if [ "$1" = 1 ]; then echo "$D/.capture-lock"; else echo "$D/.capture-lock.$1"; fi; }

held=""
release() { for l in $held; do rm -rf "$l"; done; held=""; rm -f "$D/.capture-drain.$$"; }
trap 'release' EXIT
trap 'release; exit 130' INT TERM

# take a lock dir; free it first if its owner is dead (or, for an old-style owner with no pid line, older than 3 hours)
take() {
  if mkdir "$1" 2>/dev/null; then
    printf '%s\n%s\n%s\n' "$$" "$TREE" "$(date) $CMD" > "$1/owner"; held="$held $1"; return 0
  fi
  pid=$(head -1 "$1/owner" 2>/dev/null)
  case "$pid" in
    ''|*[!0-9]*) [ -n "$(find "$1" -maxdepth 0 -mmin +180 2>/dev/null)" ] && rm -rf "$1" ;;
    *) kill -0 "$pid" 2>/dev/null || rm -rf "$1" ;;
  esac
  return 1
}

# an exclusive job of a live process is waiting for the slots: hold back
draining() {
  for f in "$D"/.capture-drain.*; do
    [ -e "$f" ] || continue
    p=${f##*.}; [ "$p" = "$$" ] && continue
    if kill -0 "$p" 2>/dev/null; then return 0; else rm -f "$f"; fi
  done
  return 1
}

free_gb() { awk '/^MemFree:/ { printf "%d", $2 / 1048576 }' /proc/meminfo; }

# whether the card has room for this job: always for an editor's, which draws little; for a
# player, MINFREE_VRAM_GB free on the first card nvidia-smi lists (always, without one)
vram_ok() {
  case "$CMD" in *capture_watch.sh*) ;; *) return 0 ;; esac
  command -v nvidia-smi >/dev/null 2>&1 || return 0
  mb=$(nvidia-smi --query-gpu=memory.free --format=csv,noheader,nounits 2>/dev/null | awk 'NR == 1 { printf "%d", $1 }')
  [ -z "$mb" ] || [ $((mb / 1024)) -ge "$MINFREE_VRAM_GB" ]
}

until take "$TREE_LOCK"; do sleep 15; done

if [ "${CAPTURE_EXCLUSIVE:-0}" = 1 ]; then
  # in order, so two exclusive jobs never each hold half
  touch "$D/.capture-drain.$$"
  i=1; while [ $i -le "$SLOTS" ]; do until take "$(slot_path $i)"; do sleep 15; done; i=$((i + 1)); done
  rm -f "$D/.capture-drain.$$"
  until vram_ok; do sleep 15; done
else
  while :; do
    until mkdir "$D/.capture-start" 2>/dev/null; do
      [ -n "$(find "$D/.capture-start" -maxdepth 0 -mmin +10 2>/dev/null)" ] && rmdir "$D/.capture-start" 2>/dev/null
      sleep 5
    done
    got=""
    last=$(stat -c %Y "$D/.capture-last-start" 2>/dev/null || echo 0)
    if ! draining && [ $(( $(date +%s) - last )) -ge "$STAGGER" ] && [ "$(free_gb)" -ge "$MINFREE_GB" ] && vram_ok; then
      i=1; while [ $i -le "$SLOTS" ]; do
        if take "$(slot_path $i)"; then got=$i; touch "$D/.capture-last-start"; break; fi
        i=$((i + 1))
      done
    fi
    rmdir "$D/.capture-start"
    [ -n "$got" ] && break
    sleep 15
  done
fi

"$@"
