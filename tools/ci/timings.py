#!/usr/bin/env python3
"""Seconds per test class from one or more .trx files, for shard.py.

    timings.py results-1.trx results-2.trx results-3.trx > tools/ci/timings.json
    timings.py --compact *.trx          (one line, for CI's "test timings" check)

CI's `timings` job runs this on every run's shard results and posts the merged JSON as
the "test timings" check run. To refresh the committed file from a green run (run 480; <sha> is a pull request's last commit: main seldom runs the suite):

    gh api "repos/TouchLineDesk/Hardwood-Manager/commits/<sha>/check-runs?check_name=test%20timings" --jq '.check_runs[0].output.text' | python3 tools/ci/timings.py --pretty > tools/ci/timings.json
"""
import collections, json, re, sys

def from_trx(paths):
    secs = collections.Counter()
    for path in paths:
        s = open(path, encoding="utf-8").read()
        for m in re.finditer(r'<UnitTestResult [^>]*?testName="([^"]+)"[^>]*?duration="(\d+):(\d+):([\d.]+)"', s):
            cls = m.group(1).split("(", 1)[0].rsplit(".", 1)[0]
            secs[cls] += int(m.group(2)) * 3600 + int(m.group(3)) * 60 + float(m.group(4))
    return {k: round(v, 1) for k, v in sorted(secs.items())}

def main(args):
    if args and args[0] == "--pretty":
        # Re-indent a JSON object read from stdin (the check run's one-line text).
        data = json.load(sys.stdin)
        if not isinstance(data, dict) or not data or not all(isinstance(v, (int, float)) for v in data.values()):
            sys.exit("timings.py: stdin isn't a {class: seconds} object")
        print(json.dumps(dict(sorted(data.items())), indent=1))
        return
    compact = bool(args) and args[0] == "--compact"
    paths = args[1:] if compact else args
    if not paths:
        sys.exit(__doc__)
    data = from_trx(paths)
    if not data:
        sys.exit("timings.py: no test results found")
    print(json.dumps(data, separators=(",", ":")) if compact else json.dumps(data, indent=1))

if __name__ == "__main__":
    main(sys.argv[1:])
