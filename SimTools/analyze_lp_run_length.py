"""How long LPs last by how high they peak: Billboard (real weeks from 17 Aug 1963) and game runs made with --album-chart-history.

  analyze_lp_run_length.py [RUN_PREFIX ...]
Weeks are counted inside the top 50 only (the game's chart is 50 deep to Aug 1963), over a title's first 78 weeks.
Titles first seen in the opening 8 weeks are left out, as are titles without 78 weeks of data after they enter.
"""
import os, sqlite3, sys
import pandas as pd
CAP = int(os.environ.get("ENTER_BY", 9999))  # last entry week counted, to pair runs of different lengths
DB = "C:/Project/Label-Man/SimLogs/Research/billboard200-kaggle/raw/billboard-200.db"

def history():
    c = sqlite3.connect(f"file:{DB}?mode=ro", uri=True)
    d = pd.read_sql("select date, artist, album, rank from albums where date >= '1963-08-17' and date < '1968-01-01'", c)
    d["position"] = pd.to_numeric(d["rank"], errors="coerce")
    d["id"] = d.artist.str.lower().str.strip() + "|" + d.album.str.lower().str.strip()
    d["week"] = d.date.rank(method="dense").astype(int); d["film"] = d.artist.str.contains("soundtrack|original cast|original broadway|various", case=False)
    return d.dropna(subset=["position"]).drop_duplicates(["week", "id"])

def game(p):
    d = pd.read_csv(p + "-album-chart.csv.gz", usecols=["week", "position", "recordId", "artistId", "albumFormat"]).rename(columns={"recordId": "id"})
    d["film"] = d.artistId.isna() | d.albumFormat.astype(str).str.contains("Soundtrack|Cast")
    return d

def show(name, d, enter):
    d = d[(d.position <= 50)]; first = d.groupby("id").week.min(); last = d.week.max()
    keep = first[(first > 8) & (first >= enter[0]) & (first <= min(enter[1], last - 77, CAP))].index
    x = d[d.id.isin(keep)]; x = x[x.week < x.id.map(first) + 78]
    g = x.groupby("id").agg(peak=("position", "min"), weeks=("week", "size"), film=("film", "first"))
    pw = x.sort_values(["position", "week"]).groupby("id").week.first()
    print(f"== {name}: {len(g)} titles, a year {52*len(g)/(min(enter[1], last-77, CAP)-max(9, enter[0])+1):.0f}, soundtrack/cast {g.film.sum()}")
    for lo, hi in ((1, 1), (2, 5), (6, 10), (11, 20), (21, 50)):
        for f, lab in ((False, "acts"),) + (((True, "film/cast"),) if hi <= 10 else ()):
            s = g[(g.peak >= lo) & (g.peak <= hi) & (g.film == f)]
            if len(s) < 3: continue
            y = x[x.id.isin(s.index)]; rel = y.week - y.id.map(pw)
            still = [100 * y[rel == k].id.nunique() / len(s) for k in (10, 20, 30, 40)]
            print(f"  peak {lo}-{hi} {lab:9s} n {len(s):3d} median weeks {s.weeks.median():4.0f}, top quarter {s.weeks.quantile(.75):3.0f}, 40+ weeks {100*(s.weeks>=40).mean():3.0f}% | in top 50 at 10/20/30/40 weeks past peak " + "/".join(f"{v:.0f}" for v in still))

show("Billboard, entered Oct 1963 to end 1965", history(), (9, 124))
for p in sys.argv[1:]: show(os.path.basename(p) + ", entered 1960-63", game(p), (9, 182))
