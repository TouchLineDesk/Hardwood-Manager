#!/usr/bin/env bash
# Run 610: has this commit on main been tested already? A squash merge of a branch that had taken main in leaves exactly the
# files its pull request was tested with, and the whole suite then ran a second time on them (about 30 minutes on 9 of the
# 20 machines we may use at once, while the next pull request waited for one).
#
#   tested.sh <owner/repo> <commit>     prints suite=seen or suite=run, and why on the error stream
#
# "seen" only when the merged pull request's last commit has the very same files, held all of main, and passed both checks, "test" and
# "windows-build". Anything else, an error included, is "run".
set -u
repo=$1 sha=$2
run() { echo "suite=run"; echo "The whole suite runs: $1" >&2; exit 0; }
api() { gh api "repos/$repo/$1" --jq "$2"; }

tree=$(api "git/commits/$sha" .tree.sha) && [ -n "$tree" ] || run "this commit's files can't be read"
head=$(api "commits/$sha/pulls" "[.[] | select(.merge_commit_sha == \"$sha\") | .head.sha][0] // \"\"") && [ -n "$head" ] || run "no pull request was merged as this commit"
theirs=$(api "git/commits/$head" .tree.sha) && [ "$theirs" = "$tree" ] || run "the files differ from the pull request's last commit ($head)"
# The pull request ran on its branch merged into main as main was then. Only a branch that holds everything main had before this
# merge was tested as these very files (review of #754: main could have gained a change and dropped it again in between).
parent=$(api "commits/$sha" '.parents[0].sha') && [ -n "$parent" ] || run "this commit's parent can't be read"
behind=$(api "compare/$parent...$head" .behind_by) && [ "$behind" = 0 ] || run "the pull request's branch didn't hold all of main"
for check in test windows-build; do
  ok=$(api "commits/$head/check-runs?check_name=$check&filter=latest" '[.check_runs[] | select(.app.slug == "github-actions") | .conclusion] | length > 0 and all(. == "success")') && [ "$ok" = true ] || run "\"$check\" isn't green on $head"
done
echo "suite=seen"
echo "The same files passed every test on $head: nothing to run again." >&2
