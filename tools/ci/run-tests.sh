#!/usr/bin/env bash
# Run 611: one CI machine's share of the tests, in two test programs side by side. A test program runs its UI tests and the shared
# collection one at a time, so it used about two of a machine's four processors; two programs halve that queue.
#
#   run-tests.sh <machine, from 1> <machines> [results folder]
#
# Each program gets its own temporary, settings, log and documents folders (the game keeps its settings, log and careers there). Every
# line of its output starts with its number, [1] or [2]. Ends with an error if either program does.
set -euo pipefail
machine=$1 machines=$2 results=${3:-test-results}
programs=2
here=$(cd "$(dirname "$0")" && pwd)
tests=$here/../../tests/Hardwood.Tests
list=$(mktemp)
dotnet test "$tests" --no-build -c Release --list-tests > "$list"
echo "$(nproc) processors, $(free -g | awk '/^Mem/ {print $2}') GB"

run() {
  local n=$1 part=$(( (machine - 1) * programs + $1 - 1 )) own filter
  filter=$(python3 "$here/shard.py" "$part" $(( machines * programs )) "$list") || return 1
  own=$(mktemp -d)
  mkdir -p "$own/tmp" "$own/data" "$own/config" "$own/docs"
  # Run 610: if the program dies or a test stands still for 15 minutes, the log names the tests that were running.
  TMPDIR=$own/tmp XDG_DATA_HOME=$own/data XDG_CONFIG_HOME=$own/config XDG_DOCUMENTS_DIR=$own/docs \
    dotnet test "$tests" --no-build -c Release --filter "$filter" \
    --blame-crash --blame-crash-dump-type mini --blame-hang --blame-hang-timeout 15m --blame-hang-dump-type mini \
    --logger "trx;LogFileName=results-$machine-$n.trx" --results-directory "$results/$n"
}

pids=()
for n in $(seq $programs); do
  (run "$n" 2>&1 | sed -u "s/^/[$n] /") &
  pids+=($!)
done
bad=0
for i in "${!pids[@]}"; do
  wait "${pids[$i]}" || { echo "Test program $((i + 1)) failed: its lines start with [$((i + 1))]."; bad=1; }
done
exit $bad
