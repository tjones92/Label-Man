"""Compare replay-probe arms (ChartAuditRunner.Replay.cs): one act's records after the resume, arm by arm.

    python replay_compare.py ARTIST_ID CONTROL_RUN ARM_RUN [ARM_RUN ...] [--simlogs=PATH]

For every record by the act that is live after the resume in any arm: launch week, genre, quality, first-week units,
peak position, weeks on the Hot 100, total units. A record id missing from an arm means that arm's decisions diverged
(a different release). The last block checks the world outside the act: how many of the control's other records keep
the same peak in each arm (1.0 means the change stayed with the act).
"""
import sys
from pathlib import Path

import pandas as pd

SIMLOGS = Path(__file__).resolve().parent.parent / "SimLogs"
COLS = ["week", "recordId", "title", "artistId", "genre", "quality", "weeksSinceRelease", "currentPosition", "unitsThisWeek",
        "totalUnitsSold", "awareness", "initialLaunchAwareness", "launchArtistRecognition"]


def load(run, simlogs):
    for ext in (".csv.gz", ".csv"):
        p = simlogs / f"{run}-records{ext}"
        if p.exists():
            return pd.read_csv(p, usecols=lambda c: c in COLS)
    raise FileNotFoundError(p)


def summary(r, act):
    a = r[r.artistId == act]
    if a.empty: return pd.DataFrame()
    g = a.sort_values("week").groupby("recordId")
    on = a[(a.currentPosition >= 1) & (a.currentPosition <= 100)].groupby("recordId")
    s = pd.DataFrame({
        "title": g.title.first(), "genre": g.genre.first(), "quality": g.quality.first(),
        "launch": (g.week.first() - g.weeksSinceRelease.first()), "launchAware": g.initialLaunchAwareness.first(),
        "recog": g.launchArtistRecognition.first(), "wk1units": g.unitsThisWeek.first(), "units": g.totalUnitsSold.last(),
        "peak": on.currentPosition.min(), "hotWeeks": on.size()})
    s["peak"] = s.peak.fillna(0).astype(int)
    s["hotWeeks"] = s.hotWeeks.fillna(0).astype(int)
    return s


def peaks(r, exclude):
    on = r[(r.currentPosition >= 1) & (r.currentPosition <= 100) & (r.artistId != exclude)]
    return on.groupby("recordId").currentPosition.min()


def main(argv):
    opts = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if a.startswith("--") and "=" in a}
    pos = [a for a in argv if not a.startswith("--")]
    simlogs = Path(opts.get("--simlogs", SIMLOGS))
    act, runs = pos[0], pos[1:]
    data = {run: load(run, simlogs) for run in runs}
    pd.set_option("display.width", 200)
    for run, r in data.items():
        print(f"\n== {run}")
        s = summary(r, act)
        print(s.to_string(float_format=lambda v: f"{v:.3f}") if len(s) else "  (no records by the act)")
    control = peaks(data[runs[0]], act)
    print("\nOther records: share of the control's charting records with the same peak")
    for run in runs[1:]:
        p = peaks(data[run], act).reindex(control.index)
        print(f"  {run}: {(p == control).mean():.3f}  (n={len(control)})")


if __name__ == "__main__":
    main(sys.argv[1:])
