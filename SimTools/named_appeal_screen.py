"""F2 named-appeal screen (GenreRollAndFameHandoff.md, "F2 design"). Usage from the repo root:
py SimTools/named_appeal_screen.py RUN [RUN ...]       (RUN = e.g. na-ctl-1001; reads SimLogs/RUN-*)
Per run, for AI singles launched after week 1: launches, Top 40 / Top 10 rate, median units and share under 2k (the flop
bottom), total market units; Top 10 slot-week share of the Big-5 and of the Major tier; Top 40 rate by song source; and
how often a song that charted was charted again by another act within 52 weeks (history 1960-63 by title: 3.3% of all
charting songs, 3.6% of Top 40 songs; 1.1% / 1.5% reached the Top 40 again)."""
import sys
import pandas as pd

B5 = {f"label_000{i}" for i in range(1, 6)}


def load(run):
    p = f"SimLogs/{run}-"
    rec = pd.read_csv(p + "records.csv.gz", usecols=["week", "recordId", "artistId", "labelId", "labelTier", "currentPosition", "totalUnitsSold"])
    launch = pd.read_csv(p + "single-launch-quality.csv.gz", usecols=["week", "singleId"]).rename(columns={"singleId": "recordId"})
    mat = pd.read_csv(p + "song-material.csv.gz", usecols=["recordId", "songId", "songSource"])
    weeks = pd.read_csv(p + "weeks.csv.gz", usecols=["week", "totalMarketUnits"])
    return rec, launch, mat, weeks


def summary(run):
    rec, launch, mat, weeks = load(run)
    last = rec.groupby("recordId").agg(units=("totalUnitsSold", "max")).reset_index()
    ch = rec[rec.currentPosition > 0].groupby("recordId").agg(peak=("currentPosition", "min"), debut=("week", "min")).reset_index()
    s = launch[launch.week > 1].drop_duplicates("recordId").merge(last, on="recordId", how="left").merge(ch, on="recordId", how="left")
    s = s.merge(mat, on="recordId", how="left")
    s["t40"] = s.peak <= 40
    s["t10"] = s.peak <= 10
    t10 = rec[(rec.currentPosition > 0) & (rec.currentPosition <= 10)]
    out = {
        "launches": len(s), "Top 40 %": 100 * s.t40.mean(), "Top 10 %": 100 * s.t10.mean(),
        "median units": s.units.median(), "under 2k %": 100 * (s.units < 2000).mean(),
        "market units M": weeks.totalMarketUnits.sum() / 1e6,
        "Big-5 Top 10 %": 100 * t10.labelId.isin(B5).mean(), "Major Top 10 %": 100 * (t10.labelTier == "Major").mean(),
    }
    for src, g in s.groupby("songSource"):
        out[f"T40 {src} %"] = 100 * g.t40.mean()
    n, again, again40 = repeat_hit_songs(rec, mat)
    out["T40 songs charted again %"] = 100 * again / max(1, n)
    out["... again in Top 40 %"] = 100 * again40 / max(1, n)
    return out


def repeat_hit_songs(records, material):
    """First charting version reaches the Top 40, then another act's version debuts within 52 weeks."""
    c = records[records.currentPosition > 0].groupby(["recordId", "artistId"]).agg(
        debut=("week", "min"), peak=("currentPosition", "min")).reset_index()
    c = c[c.debut > 1].merge(material, on="recordId")
    first = c.sort_values("debut").groupby("songId").head(1)
    first = first[first.debut <= c.debut.max() - 52]
    again = again40 = 0
    for _, f in first[first.peak <= 40].iterrows():
        o = c[(c.songId == f.songId) & (c.artistId != f.artistId) & (c.debut > f.debut) & (c.debut <= f.debut + 52)]
        again += len(o) > 0
        again40 += (o.peak <= 40).any()
    return (first.peak <= 40).sum(), again, again40


if __name__ == "__main__":
    runs = sys.argv[1:]
    table = pd.DataFrame({r: summary(r) for r in runs})
    pd.set_option("display.width", 200)
    print(table.round(1).to_string())
