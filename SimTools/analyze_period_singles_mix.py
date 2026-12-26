"""--period-singles-mix against its controls (PeriodSinglesMixNotes.md). Reads saved run files only.

  analyze_period_singles_mix.py CONTROL_PREFIX=ARM_PREFIX ...     (paired by seed)
Every full year both runs share is compared: singles released, market share, LP units and LP chart are per cent; slots are year-end places.
"""
import re, sys
from pathlib import Path
import pandas as pd
ROOT = Path(__file__).resolve().parents[1]
G = ["rockandroll", "traditionalpop", "teenpop", "rnb", "soul", "country", "doowop", "easylistening", "folk", "jazz", "britishbeat", "surfrock"]

def key(s):
    s = re.sub("[^a-z0-9]", "", re.sub(r"\(.*?\)", "", s).lower()); return {"rb": "rnb"}.get(s, s)

def targets():
    t = pd.read_csv(ROOT / "SimTools/AdjustedHistoricalGenreShareTargets.csv"); t.index = t.genre.map(key)
    block = (ROOT / "Data/GenreCatalog.cs").read_text(encoding="utf-8-sig").split("ChartSlotBenchmark = new() {", 1)[1].split("};", 1)[0]
    s = pd.DataFrame({key(g): [int(x) for x in n.split(",")] for g, n in re.findall(r"\[Genre\.(\w+)\]\s*=\s*new\[\]\s*\{([^}]+)\}", block)}, index=range(1960, 1970)).T
    return t, s / s.sum() * 100

def run(p):
    d = pd.read_csv(p + "-genre-decade-shape.csv.gz"); d["g"] = d.genre.map(key)
    y = pd.read_csv(p + "-year-end-hot100.csv.gz"); y["g"] = y.genre.map(key)
    a = pd.read_csv(p + "-single-launch-attribution.csv", usecols=["year", "genre"]); a["g"] = a.genre.map(key)
    full = [int(k) for k, v in d.groupby("year").chartRecordWeeks.sum().items() if v > 4900]
    try:
        c = pd.read_csv(p + "-album-chart.csv.gz", usecols=["year", "genre", "albumFormat"]); c["g"] = c.genre.map(key).where(c.albumFormat != "Soundtrack", "soundtrack")
    except ValueError: c = None
    out = {}
    for yr in full:
        x = d[d.year == yr].set_index("g")
        out[yr] = {"singles": a[a.year == yr].g.value_counts(normalize=True) * 100, "market": x.marketUnitsShare * 100, "weeks": x.chartWeekShare * 100,
                   "slots": y[y.year == yr].set_index("g").yearEndSlots, "top10": x.top10RecordWeeks / x.top10RecordWeeks.sum() * 100,
                   "units": pd.Series({"all": x.marketUnits.sum() / 1e6})}
        if c is not None and (c.year == yr).any(): out[yr]["lpchart"] = c[c.year == yr].g.value_counts(normalize=True) * 100
    return out

T, S = targets(); R = [tuple(map(run, a.split("=", 1))) for a in sys.argv[1:]]
years = sorted(set.intersection(*[set(c) & set(a) for c, a in R]))
for yr in years:
    print(f"\n=== {yr}: units M control/arm", [f"{c[yr]['units']['all']:.0f}/{a[yr]['units']['all']:.0f}" for c, a in R])
    o = pd.DataFrame(index=G)
    for m in ("singles", "market", "weeks", "slots", "lpchart"):
        if not all(m in r[yr] for p in R for r in p): continue
        c = pd.DataFrame([p[0][yr][m] for p in R]).fillna(0).reset_index(drop=True); a = pd.DataFrame([p[1][yr][m] for p in R]).fillna(0).reset_index(drop=True)
        allg = c.columns.union(a.columns); c, a = (z.reindex(columns=allg).fillna(0) for z in (c, a))
        o[m], o[m + "+"] = c.mean(), a.mean()
        if m == "slots":
            o["by seed"] = [" ".join(f"{int(v):+d}" for v in (a - c)[g]) if g in allg else "" for g in G]; o["hist"] = S[yr]
            u = allg.union(S.index); e = lambda z: (z.reindex(columns=u).fillna(0) - S[yr].reindex(u).fillna(0)).abs().sum(axis=1).round(0).astype(int).tolist()
            err = f"slot error by seed: control {e(c)} arm {e(a)}"
        if m == "market": o["table"] = T[str(yr)]
    print(o.fillna(0).round(1).to_string()); print(err)
