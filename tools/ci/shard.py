#!/usr/bin/env python3
"""Split the test classes into CI shards (Danny, Nov 21, 2026: shard CI's tests three ways).

Usage: shard.py <index> <count> <list-tests output file> [timings.json]
Prints a dotnet test --filter expression that selects every test class in shard <index> (0-based).
Classes are balanced by their recorded seconds (tools/ci/timings.json, from a full run's .trx;
unknown classes count as the median), largest first. Every class lands in exactly one shard, so the
shards together run the whole suite.

Run 610: a shard can't end before its one-at-a-time classes have: the UI tests share one thread, and
[Collection(SharedUiState.Name)] runs class after class. On run 609's CI the slowest shard had 31
minutes of them and the quickest 19, and both took just that long. So those classes are read from the
test sources and spread first, and the rest fill up beside them.

Run 611: a shard is now one of the two test programs on a machine (run-tests.sh asks for 18 of them for 9 machines).
"""
import glob, json, os, re, statistics, sys

# How much of a class's recorded time a shard gets through at once (run 609's eight shards: 2.1 to 2.3).
AT_ONCE = 2.1
TESTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "tests", "Hardwood.Tests")
CLASS = re.compile(r"((?:^(?:\[|//)[^\n]*\n)*)^(?:public |internal |sealed |static |partial |abstract )*class (\w+)", re.M)

def one_at_a_time(folder=TESTS):
    """The test classes that wait for one another, by full name. Only the balance leans on it: a class missed here still runs."""
    found = set()
    for path in glob.glob(os.path.join(folder, "**", "*.cs"), recursive=True):
        text = open(path, encoding="utf-8-sig").read().replace("\r\n", "\n")
        space = re.search(r"^namespace ([\w.]+)", text, re.M)
        heads = list(CLASS.finditer(text))
        for i, head in enumerate(heads):
            body = text[head.end():heads[i + 1].start() if i + 1 < len(heads) else len(text)]
            if "[Collection(" in head.group(1) or "AvaloniaFact" in body or "AvaloniaTheory" in body:
                found.add((space.group(1) + "." if space else "") + head.group(2))
    return found

def classes(listing):
    found = []
    listed = False
    for line in open(listing, encoding="utf-8"):
        if line.startswith("The following Tests are available"):
            listed = True
            continue
        name = line.strip()
        if not listed or not name:
            continue
        # A test the filter can't name (a DisplayName, another namespace) would silently never run: stop instead.
        if not line.startswith("    ") or not name.startswith("Hardwood.") or "." not in name.split("(", 1)[0]:
            sys.exit(f"shard.py: can't map listed test to a class: {name!r}")
        cls = name.split("(", 1)[0].rsplit(".", 1)[0]
        if cls not in found:
            found.append(cls)
    return found

def shards(names, count, timings, single=frozenset()):
    known = [timings[n] for n in names if n in timings]
    default = statistics.median(known) if known else 1.0
    load, queue = [0.0] * count, [0.0] * count
    out = [[] for _ in range(count)]
    def ends(k, n):
        cost = timings.get(n, default)
        return max(queue[k] + (cost if n in single else 0), (load[k] + cost) / AT_ONCE)
    for n in sorted(names, key=lambda n: (n not in single, -timings.get(n, default), n)):
        i = min(range(count), key=lambda k: (ends(k, n), load[k], k))
        out[i].append(n)
        load[i] += timings.get(n, default)
        if n in single:
            queue[i] += timings.get(n, default)
    return out, load, queue

def main():
    index, count, listing = int(sys.argv[1]), int(sys.argv[2]), sys.argv[3]
    path = sys.argv[4] if len(sys.argv) > 4 else os.path.join(os.path.dirname(__file__), "timings.json")
    timings = json.load(open(path)) if os.path.exists(path) else {}
    names = classes(listing)
    if not names:
        sys.exit("no tests listed")
    out, load, queue = shards(names, count, timings, one_at_a_time())
    note = f"about {load[index] / 60:.1f} min recorded, {queue[index] / 60:.1f} of them one at a time" if timings else "no timings.json: split by class count"
    sys.stderr.write(f"shard {index + 1}/{count}: {len(out[index])} classes, {note}\n")
    # The trailing dot keeps "Run6Tests." from matching "Run68Tests.".
    print("|".join(f"FullyQualifiedName~{n}." for n in sorted(out[index])))

if __name__ == "__main__":
    main()
