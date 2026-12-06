#!/bin/sh
# Usage: sh tools/prune_worktrees.sh [-n] [HOURS]
# Removes this checkout's worktrees that are finished, with their Library and Build, and the
# loose files left in ../sinking_ship_unity-worktrees beside them. A worktree is finished when
# its HEAD is already in origin/main (a baseline, a review checkout) or its branch's pull
# request is merged or closed. One is kept, and named, while it holds a change git does not
# have (a tracked edit, an untracked file that is not ignored, a detached commit), while a
# process runs from it (an editor, a player), or while it was touched within HOURS (12):
# another session may be using it. -n only says what it would remove. merge_pr.sh runs it.
dry=0
[ "$1" = -n ] && { dry=1; shift; }
hours=${1:-12}
main=$(git rev-parse --path-format=absolute --git-common-dir)
main=${main%/.git}
loose="$(dirname "$main")/sinking_ship_unity-worktrees"
git -C "$main" fetch -q origin main
git -C "$main" worktree prune
now=$(date +%s)
young() { # $1 a path: true when it changed within $hours
  [ -e "$1" ] && [ $((now - $(stat -c %Y "$1"))) -lt $((hours * 3600)) ]
}
running=""
if command -v powershell >/dev/null 2>&1; then
  running=$(powershell -NoProfile -Command \
    "Get-CimInstance Win32_Process | ForEach-Object { \$_.ExecutablePath; \$_.CommandLine }" \
    2>/dev/null | tr '\\' '/' | tr 'A-Z' 'a-z')
fi
git -C "$main" worktree list --porcelain | awk '/^worktree /{print substr($0, 10)}' |
while read -r w; do
  [ "$w" = "$main" ] && continue
  name=${w##*/}
  if [ -n "$(git --no-optional-locks -C "$w" status --porcelain 2>/dev/null)" ]; then
    echo "prune: keep $name: uncommitted changes"; continue
  fi
  lw=$(printf '%s' "$w" | tr 'A-Z' 'a-z')
  case "$running" in *"$lw/"*) echo "prune: keep $name: a process runs from it"; continue ;; esac
  if young "$(git -C "$w" rev-parse --path-format=absolute --git-dir)/index" ||
     young "$(git -C "$w" rev-parse --path-format=absolute --git-dir)/HEAD"; then
    echo "prune: keep $name: touched within ${hours}h"; continue
  fi
  branch=$(git -C "$w" symbolic-ref -q --short HEAD)
  why=""
  if git -C "$main" merge-base --is-ancestor "$(git -C "$w" rev-parse HEAD)" origin/main; then
    why="in main"
  elif [ -n "$branch" ]; then
    st=$(gh pr list --state all --head "$branch" --json state -q '.[0].state' 2>/dev/null)
    case "$st" in MERGED|CLOSED) why="PR $st" ;; esac
  fi
  [ -n "$why" ] || { echo "prune: keep $name: ${branch:-detached} has work in no merged PR"; continue; }
  echo "prune: remove $name ($why)"
  [ $dry = 1 ] && continue
  git -C "$main" worktree remove --force "$w" || { echo "prune: could not remove $name"; continue; }
  [ -n "$branch" ] && git -C "$main" branch -q -D "$branch" 2>/dev/null
done
# Loose files a session left beside the worktrees: scratch, which belongs in its own
# scratch directory. Anything there that is no worktree and old enough goes.
[ -d "$loose" ] || exit 0
wts=$(git -C "$main" worktree list --porcelain | awk '/^worktree /{print substr($0, 10)}')
for f in "$loose"/* "$loose"/.[!.]*; do
  [ -e "$f" ] || continue
  printf '%s\n' "$wts" | grep -qxF "$f" && continue
  young "$f" && continue
  echo "prune: remove loose ${f##*/}"
  [ $dry = 1 ] || rm -rf "$f"
done
