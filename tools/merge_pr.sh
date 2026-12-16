#!/bin/sh
# Usage: sh tools/merge_pr.sh N [N ...]
# Squash-merges each pull request in turn, as the owner's "main: only me" ruleset asks
# (--admin), and only while it is ready, mergeable and green on every check; then
# fast-forwards the main checkout. Stops at the first one that is not, saying why. Give
# stacked PRs parent first: a child left on a merged parent's branch is refused. Then
# removes the worktrees that are finished (tools/prune_worktrees.sh).
main=$(git rev-parse --path-format=absolute --git-common-dir)
main=${main%/.git}
for n in "$@"; do
  while :; do
    read -r st mg draft base <<EOF2
$(gh pr view "$n" --json mergeable,isDraft,state,baseRefName -q '.state+" "+.mergeable+" "+(.isDraft|tostring)+" "+.baseRefName')
EOF2
    [ "$st" = OPEN ] && [ "$mg" = UNKNOWN ] || break; sleep 5
  done
  [ "$st" = OPEN ] || { echo "merge: #$n is $st"; exit 1; }
  [ "$mg" = MERGEABLE ] || { echo "merge: #$n is $mg (rebase it on main)"; exit 1; }
  [ "$draft" = false ] || { echo "merge: #$n is a draft"; exit 1; }
  [ "$base" = main ] || { echo "merge: #$n is based on $base, not main (retarget it once its parent is in)"; exit 1; }
  pending=$(gh pr checks "$n" 2>/dev/null | awk -F'\t' '$2 != "pass"' )
  [ -z "$pending" ] || { echo "merge: #$n has checks not passed:"; echo "$pending" | cut -f1,2; exit 1; }
  gh pr merge "$n" --squash --delete-branch --admin || { echo "merge: #$n refused"; exit 1; }
  git -C "$main" pull -q --ff-only && echo "merge: #$n in, main at $(git -C "$main" log --oneline -1)"
done
sh "$main/tools/prune_worktrees.sh"  # main's copy: gh may have removed the worktree this ran from
