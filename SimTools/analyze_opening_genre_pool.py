"""--opening-rock-pool against its controls (OpeningGenrePoolNotes.md). Reads saved run files only.

  analyze_opening_genre_pool.py CONTROL_PREFIX=ARM_PREFIX ...     (paired by seed; years 1960 and 1961)
"""
import re, sys
from pathlib import Path
import pandas as pd
ROOT = Path(__file__).resolve().parents[1]

def key(s):
    s = re.sub("[^a-z0-9]", "", re.sub(r"\(.*?\)", "", s).lower()); return {"rb": "rnb"}.get(s, s)

def targets():
    t = pd.read_csv(ROOT / "SimTools/AdjustedHistoricalGenreShareTargets.csv"); t.index = t.genre.map(key)
    block = (ROOT / "Data/GenreCatalog.cs").read_text(encoding="utf-8-sig").split("ChartSlotBenchmark = new() {", 1)[1].split("};", 1)[0]
    s = pd.DataFrame({key(g): [int(x) for x in n.split(",")] for g, n in re.findall(r"\[Genre\.(\w+)\]\s*=\s*new\[\]\s*\{([^}]+)\}", block)}, index=range(1960, 1970)).T
    return t, s / s.sum() * 100

def run(p):
    d = pd.read_csv(p + "-genre-decade-shape.csv.gz"); y = pd.read_csv(p + "-year-end-hot100.csv.gz")
    a = pd.read_csv(p + "-single-launch-attribution.csv", usecols=["year", "genre"]); out = {}
    for yr in (1960, 1961):
        x = d[d.year == yr].assign(g=lambda q: q.genre.map(key)).set_index("g")
        out[yr] = {"singles": a[a.year == yr].genre.map(key).value_counts(normalize=True) * 100, "market": x.marketUnitsShare * 100,
                   "weeks": x.chartWeekShare * 100, "top10": x.top10RecordWeeks / x.top10RecordWeeks.sum() * 100,
                   "slots": y[y.year == yr].assign(g=lambda q: q.genre.map(key)).set_index("g").yearEndSlots}
    out["units"] = {yr: d[d.year == yr].marketUnits.sum() / 1e6 for yr in (1960, 1961)}
    return out

T, S = targets(); pairs = [a.split("=", 1) for a in sys.argv[1:]]; R = [(run(c), run(a)) for c, a in pairs]
print("units M (control, arm)", [[(round(c["units"][y], 1), round(a["units"][y], 1)) for y in (1960, 1961)] for c, a in R])
G = ["rockandroll", "traditionalpop", "teenpop", "rnb", "soul", "country", "doowop", "easylistening", "jazz", "folk", "blues", "gospel", "latinpop", "childrens", "comedy", "surfrock"]
for m in ("singles", "market", "weeks", "slots", "top10"):
    for yr in (1960, 1961):
        c = pd.DataFrame([r[0][yr][m] for r in R]).fillna(0).reset_index(drop=True); a = pd.DataFrame([r[1][yr][m] for r in R]).fillna(0).reset_index(drop=True)
        allg = c.columns.union(a.columns); c, a = c.reindex(columns=allg).fillna(0), a.reindex(columns=allg).fillna(0); d = a - c
        o = pd.DataFrame({"ctl": c.mean(), "arm": a.mean(), "diff": d.mean(), "seeds": [" ".join(f"{v:+.1f}" for v in d[g]) for g in allg]}, index=allg)
        if m in ("market", "slots"):
            t = T[str(yr)] if m == "market" else S[yr]; o["hist"] = t.reindex(o.index).fillna(0)
            f = lambda z: (z.reindex(columns=allg.union(t.index)).fillna(0) - t.reindex(allg.union(t.index)).fillna(0)).abs().sum(axis=1)
            print(f"\n{m} {yr} total error by seed: ctl {f(c).round(1).tolist()} arm {f(a).round(1).tolist()}")
        else: print(f"\n{m} {yr}")
        print(o.reindex([g for g in G if g in o.index]).round(1).to_string())
