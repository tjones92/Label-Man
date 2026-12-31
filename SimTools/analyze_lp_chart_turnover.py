"""LP chart turnover, history and game by the same rules.

  analyze_lp_chart_turnover.py                 Billboard from 17 Aug 1963 (SimLogs/Research/billboard200-kaggle/raw/billboard-200.db)
  analyze_lp_chart_turnover.py RUN_PREFIX ...  game runs made with --album-chart-history

For the top N places: new titles a week (first time in the top N), share still there four weeks later, distinct titles
in the year, median weeks a title spends in the top N (titles entering in the first half-year, followed 26 weeks). "Fresh" is the 1960 scans' measure: titles on the chart 39 weeks or less, as in Billboard's
Action Albums, and the share of the top 40 of them that were on four weeks earlier or are four weeks old at most.
"""
import os, sqlite3, sys
import pandas as pd

ROOT = "C:/Project/Label-Man/SimLogs/Research/billboard200-kaggle/raw/billboard-200.db"

def history():
    # The file's weeks from 5 Jan to 10 Aug 1963 are one chart copied 32 times; the real weekly charts start on 17 August.
    c = sqlite3.connect(f"file:{ROOT}?mode=ro", uri=True)
    d = pd.read_sql("select date, artist, album, rank from albums where date < '1965-07-10' and date >= '1963-08-17'", c)
    d["position"] = pd.to_numeric(d["rank"], errors="coerce"); d = d.dropna(subset=["position"])
    d["id"] = d.artist.str.lower().str.strip() + "|" + d.album.str.lower().str.strip()
    d["year"] = d.date.str[:4].astype(int); d["week"] = d.date.rank(method="dense").astype(int)
    return d[["week", "year", "id", "position"]].drop_duplicates(["week", "id"])

def game(p):
    d = pd.read_csv(p + "-album-chart.csv.gz", usecols=["week", "year", "recordId", "position"]).rename(columns={"recordId": "id"})
    return d

def action(name, d, warm):
    """Billboard's 1960 rule: the best 40 titles on the chart 39 weeks or less."""
    d = d.sort_values(["week", "position"]).copy(); d["age"] = d.groupby("id").cumcount() + 1
    a = d[d.age <= 39].groupby("week").head(40); sets = {w: set(x) for w, x in a.groupby("week").id}
    for y in sorted(d.year.unique()):
        ws = [w for w in sorted(d[d.year == y].week.unique()) if w > warm and w - 4 in sets]
        if len(ws) < 26: continue
        x = a[a.week.isin(ws)]
        kept = sum(len(sets[w] & sets[w - 4]) / len(sets[w - 4]) for w in ws) / len(ws)
        print(f"  action rule {y}: {x.groupby('week').size().mean():.0f} titles | still there 4 weeks on {100*kept:.0f}% | 4 weeks old or less {100*(x.age <= 4).mean():.0f}% | median weeks so far {x.age.median():.0f}")

def table(name, d, warm):
    print("==", name)
    last = d.week.max()
    for n in (10, 40, 50, 150):
        t = d[d.position <= n]; first = t.groupby("id").week.min(); sets = {w: set(x) for w, x in t.groupby("week").id}
        for y in sorted(d.year.unique()):
            ws = [w for w in sorted(d[d.year == y].week.unique()) if w > warm]
            if len(ws) < 26 or t[t.year == y].groupby("week").size().median() < .95 * n: continue
            keep = [len(sets[w] & sets[w + 4]) / len(sets[w]) for w in ws if w + 4 in sets]
            new = first[first.isin(ws)]
            half = first[first.isin([w for w in ws if w + 25 <= last])].index
            f = t[t.id.isin(half)]; run = f[f.week < f.id.map(first) + 26].groupby("id").size()
            print(f"  top {n:3d} {y}: new/week {len(new)/len(ws):4.1f} ({100*len(new)/len(ws)/n:4.1f}% of places) | still there 4 weeks on {100*sum(keep)/max(1,len(keep)):3.0f}%"
                  f" | distinct a year {52*t[t.week.isin(ws)].id.nunique()/len(ws):4.0f} | median weeks of first 26 {run.median() if len(run) else float('nan'):4.1f} (n {len(run)})")

if len(sys.argv) == 1: table("Billboard mono/merged Top LPs", history(), 8)
for p in sys.argv[1:]:
    table(os.path.basename(p), game(p), 8); action(p, game(p), 8)
