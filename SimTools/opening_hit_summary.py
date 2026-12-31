"""Opening hit audit: did the player's singles chart, by run group and founding city, beside rivals' singles.
  python SimTools/opening_hit_summary.py TAG
Reads SimLogs/oh-TAG-*-opening.json (SimTools/run-opening-hit.sh). Report only."""
import glob, json, re, statistics as st, sys
from collections import defaultdict

tag = sys.argv[1]
runs = defaultdict(list); peers = {}
for path in sorted(glob.glob(f"SimLogs/oh-{tag}-*-opening.json")):
    r = json.load(open(path, encoding="utf-8"))
    name = re.match(rf"oh-{tag}-(.+?)-{r['seed']}-", r["run"]).group(1)
    runs[(name, r["town"])].append(r)
    if r["status"] == "done":
        for i, p in enumerate(r["hit"]["peers"]): peers[(r["run"], i)] = p

def med(v): return st.median(v) if v else float("nan")
print("| group | town | runs | released | charted | top 40 | top 10 | best peak | median copies | median hook | lines (cold) | first line day | P&D | closed | cash end |")
print("|---|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|")
for (name, town), rs in sorted(runs.items()):
    s = [x for r in rs for x in r["hit"]["singles"]]
    best = [min([x["peak"] for x in r["hit"]["singles"] if x["peak"] > 0], default=0) for r in rs]   # a run's best chart peak
    n = lambda cap: sum(0 < b <= cap for b in best)
    lines = [r["hit"]["linesPlaced"] for r in rs]; cold = [r["hit"]["linesPlacedCold"] for r in rs]
    first = [r["hit"]["firstLineDay"] for r in rs if r["hit"]["firstLineDay"] is not None]
    print(f"| {name} | {town} | {len(rs)} | {sum(bool(r['hit']['singles']) for r in rs)} | {n(100)} | {n(40)} | {n(10)} | {min([b for b in best if b], default='-')} "
          f"| {med([x['units'] for x in s]):,.0f} | {med([x['hookStrength'] for x in s]):.2f} | {med(lines):.0f} ({med(cold):.0f}) | {med(first):.0f} "
          f"| {sum(r['hit']['dealSignedDay'] is not None for r in rs)} | {sum(r['closed'] for r in rs)} | ${med([r['finalCash'] for r in rs]):,.0f} |")

# Rival singles released while the player was open, with at least eight weeks to show themselves.
by = defaultdict(list)
for (run, _), p in peers.items(): by[p[0]].append(p)
print("\n| rivals' singles | n | charted | top 40 | top 10 | median copies | median hook | median production |\n|---|--:|--:|--:|--:|--:|--:|--:|")
for tier in ("Small", "Independent", "Boutique", "MidTier", "Major"):
    v = by.get(tier, [])
    if not v: continue
    pct = lambda cap: 100 * sum(0 < p[4] <= cap for p in v) / len(v)
    print(f"| {tier} | {len(v)} | {pct(100):.1f}% | {pct(40):.1f}% | {pct(10):.1f}% | {med([p[5] for p in v]):,.0f} | {med([p[1] for p in v]):.2f} | {med([p[2] for p in v]):.2f} |")
