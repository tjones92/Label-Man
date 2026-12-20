"""Fame scorer (GenreRollAndFameHandoff.md, Part 2 and phase F0).

Prints, for the recovered 1960-64 Hot 100 and for any run, how an act's chart record before a single changes what the
single does: per Hot 100 entry (reach Top 40, Top 10, debut, debut in the top 60, weeks to peak), the Top 10 share of
Top 40 records, and for a run the per-release chart rates.

"Prior Top 40s" counts the act's earlier records that had reached the Top 40 before this record's debut week, from the
data start (the 1959-12-28 chart in history, run week 1 in a run). Records already on the first chart are not entries,
but count toward later priors. "Weeks to peak" counts the debut week as week 0. A run's entries are its AI singles
launched in the years (single-launch-quality), so a late launch charting the next year still counts. History artist credits are as printed,
so duet credits are separate acts.

    python fame_scorer.py                         history only, entries 1961-64
    python fame_scorer.py fs52fc-1001 fc2-arm-1001 history, then each run (entries 1961-62 by default)
    --hist-years=1961-1964 --run-years=1961-1962 --simlogs=PATH --uncensored=N
--uncensored=N keeps only entries that debut at least N chart weeks before the data end (default 0, all entries).
"""
import sys
from pathlib import Path

import numpy as np
import pandas as pd

HERE = Path(__file__).resolve().parent
SIMLOGS = HERE.parent / "SimLogs"
BANDS = [(0, 0, "0"), (1, 1, "1"), (2, 3, "2-3"), (4, 10**6, "4+")]


def band(n):
    for lo, hi, name in BANDS:
        if lo <= n <= hi:
            return name


def entries(weekly):
    """weekly: week (int, consecutive), position (1-100), rec, act. One row per record with its chart run and the act's
    Top 40s before its debut."""
    w = weekly.sort_values(["rec", "week"])
    g = w.groupby("rec")
    e = g.agg(act=("act", "first"), debut_week=("week", "min"), debut=("position", "first"), peak=("position", "min"),
              weeks=("position", "size")).reset_index()
    e["peak_week"] = w.loc[w.groupby("rec").position.idxmin(), ["rec", "week"]].set_index("rec").week.reindex(e.rec).values
    t40 = w[w.position <= 40].groupby("rec").week.min()
    e["t40_week"] = e.rec.map(t40)
    e["first_week"] = e.debut_week == w.week.min()
    # Prior Top 40s: the act's other records whose first Top 40 week is before this record's debut.
    hits = e.dropna(subset=["t40_week"])[["act", "t40_week"]]
    by_act = {a: np.sort(v.t40_week.values) for a, v in hits.groupby("act")}
    e["prior"] = [int(np.searchsorted(by_act.get(a, np.array([])), d, side="left")) for a, d in zip(e.act, e.debut_week)]
    e["band"] = e.prior.map(band)
    e["top40"] = e.peak <= 40
    e["top10"] = e.peak <= 10
    e["to_peak"] = e.peak_week - e.debut_week
    e["end_week"] = w.week.max()
    return e


def entry_table(e):
    rows = []
    for _, _, name in BANDS:
        s = e[e.band == name]
        if len(s) == 0:
            rows.append((name, 0, np.nan, np.nan, np.nan, np.nan, np.nan, 0, np.nan)); continue
        t = s[s.top40]
        rows.append((name, len(s), 100 * s.top40.mean(), 100 * s.top10.mean(), s.debut.median(), 100 * (s.debut <= 60).mean(),
                     s.to_peak.median(), len(t), 100 * t.top10.mean() if len(t) else np.nan))
    return pd.DataFrame(rows, columns=["prior", "n", "top40%", "top10%", "medDebut", "debut<=60%", "wksToPeak",
                                       "nTop40", "top10|top40%"])


def show(title, df):
    print(f"\n{title}")
    print(df.to_string(index=False, float_format=lambda v: f"{v:.1f}"))


def years(arg, default):
    a, _, b = (arg or default).partition("-")
    return int(a), int(b or a)


def history(yrs, uncensored):
    w = pd.read_csv(HERE.parent / "SimLogs" / "historical-hot100-1960-64" / "hot100_weekly.csv", parse_dates=["chartDate"])
    dates = np.sort(w.chartDate.unique())
    w["week"] = np.searchsorted(dates, w.chartDate.values)
    w["rec"] = w.artist + "\x1f" + w.title
    w = w.rename(columns={"artist": "act"})
    e = entries(w[["week", "position", "rec", "act"]])
    e["year"] = pd.DatetimeIndex(dates[e.debut_week]).year
    e = e[~e.first_week & e.year.between(*yrs) & (e.end_week - e.debut_week >= uncensored)]
    show(f"HISTORY: Hot 100 entries {yrs[0]}-{yrs[1]} (n={len(e)})", entry_table(e))
    return e


def run(name, simlogs, yrs, uncensored):
    def path(stem):
        for ext in (".csv.gz", ".csv"):
            p = simlogs / f"{name}-{stem}{ext}"
            if p.exists(): return p
        raise FileNotFoundError(simlogs / f"{name}-{stem}.csv(.gz)")
    r = pd.read_csv(path("records"), usecols=["week", "year", "recordId", "artistId", "isPlayerOwned", "currentPosition"])
    chart = r[(r.currentPosition >= 1) & (r.currentPosition <= 100)].rename(
        columns={"recordId": "rec", "artistId": "act", "currentPosition": "position"})
    e = entries(chart[["week", "position", "rec", "act"]])
    meta = r.drop_duplicates("recordId").set_index("recordId")
    e["player"] = e.rec.map(meta.isPlayerOwned).astype(bool)
    year_of = r.drop_duplicates("week").set_index("week").year
    e["year"] = e.debut_week.map(year_of)
    launches = pd.read_csv(path("single-launch-quality"), usecols=["week", "year", "singleId", "artistId"])
    launches = launches[launches.year.between(*yrs)].drop_duplicates("singleId")
    cohort = e[~e.first_week & ~e.player & e.rec.isin(launches.singleId) & (e.end_week - e.debut_week >= uncensored)]
    show(f"RUN {name}: Hot 100 entries of AI singles launched {yrs[0]}-{yrs[1]} (n={len(cohort)})", entry_table(cohort))

    # Per release: every AI single launched in the years, by the act's Top 40s before its launch week.
    hits = e.dropna(subset=["t40_week"])
    by_act = {a: np.sort(v.t40_week.values) for a, v in hits.groupby("act")}
    launches["prior"] = [int(np.searchsorted(by_act.get(a, np.array([])), wk, side="left"))
                         for a, wk in zip(launches.artistId, launches.week)]
    launches["band"] = launches.prior.map(band)
    rec = e.set_index("rec")
    launches["charted"] = launches.singleId.isin(rec.index)
    launches["top40"] = launches.singleId.map(rec.top40).fillna(False).astype(bool)
    launches["top10"] = launches.singleId.map(rec.top10).fillna(False).astype(bool)
    rows = []
    for _, _, b in BANDS:
        s = launches[launches.band == b]
        rows.append((b, len(s), 100 * s.charted.mean() if len(s) else np.nan, 100 * s.top40.mean() if len(s) else np.nan,
                     100 * s.top10.mean() if len(s) else np.nan))
    show(f"RUN {name}: AI single launches {yrs[0]}-{yrs[1]} (n={len(launches)})",
         pd.DataFrame(rows, columns=["prior", "singles", "hot100%", "top40%", "top10%"]))
    return cohort


def main(argv):
    opts = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if a.startswith("--") and "=" in a}
    names = [a for a in argv if not a.startswith("--")]
    simlogs = Path(opts.get("--simlogs", SIMLOGS))
    unc = int(opts.get("--uncensored", 0))
    history(years(opts.get("--hist-years"), "1961-1964"), unc)
    for n in names:
        run(n, simlogs, years(opts.get("--run-years"), "1961-1962"), unc)


if __name__ == "__main__":
    main(sys.argv[1:])
