"""Write a replay plan (ChartAuditRunner.Replay.cs --replay-plan) from a control run: every AI act whose single launches
in the window with at least --min-prior Top 40s before the launch week, at its first launch in the window.

    python replay_plan.py CONTROL_RUN --weeks=57-96 [--min-prior=1] [--simlogs=PATH] > SimLogs/<plan>.csv
    python replay_plan.py CONTROL_RUN --window=53 [--span=3] [--prior-run=RUN] ...   (window: strip every act at week 53)

A plan strips each act at its own launch week, so a strip early in the window changes the world before later acts
record: their next master is a different song and does not pair (pairing fails from about three weeks after the first
strip). A window strips every act launching in weeks W..W+span-1 at the start of week W, while those masters are
already cut; pair only that window. With --resume-world and --continue-checkpoint each window arm starts at W;
a resumed control's records start at W too, so --prior-run names the run it continues, for the prior Top 40s.

Prior Top 40s are counted as fame_scorer.py counts them. The plan also lists the launch's record id (ignored by the runner)
so replay_cohort.py knows which record each strip prices.
"""
import sys
from pathlib import Path

import numpy as np
import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fame_scorer import SIMLOGS, entries  # noqa: E402


def find(simlogs, run, stem):
    for ext in (".csv.gz", ".csv"):
        p = simlogs / f"{run}-{stem}{ext}"
        if p.exists(): return p
    raise FileNotFoundError(simlogs / f"{run}-{stem}.csv(.gz)")


def launches_with_priors(run, simlogs, prior_run=None):
    """prior_run: the run a resumed control continues; its chart weeks before the resume count towards priors."""
    cols = ["week", "recordId", "artistId", "currentPosition"]
    r = pd.read_csv(find(simlogs, run, "records"), usecols=cols)
    if prior_run:
        p = pd.read_csv(find(simlogs, prior_run, "records"), usecols=cols)
        r = pd.concat([p[p.week < r.week.min()], r], ignore_index=True)
    chart = r[(r.currentPosition >= 1) & (r.currentPosition <= 100)].rename(
        columns={"recordId": "rec", "artistId": "act", "currentPosition": "position"})
    e = entries(chart[["week", "position", "rec", "act"]])
    hits = e.dropna(subset=["t40_week"])
    by_act = {a: np.sort(v.t40_week.values) for a, v in hits.groupby("act")}
    l = pd.read_csv(find(simlogs, run, "single-launch-quality"), usecols=["week", "singleId", "artistId"]).drop_duplicates("singleId")
    l["prior"] = [int(np.searchsorted(by_act.get(a, np.array([])), wk, side="left")) for a, wk in zip(l.artistId, l.week)]
    return l


def main(argv):
    opts = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if a.startswith("--") and "=" in a}
    run = [a for a in argv if not a.startswith("--")][0]
    simlogs = Path(opts.get("--simlogs", SIMLOGS))
    if "--window" in opts:
        lo = int(opts["--window"]); hi = lo + int(opts.get("--span", 3)) - 1
    else:
        lo, _, hi = opts.get("--weeks", "57-96").partition("-")
    l = launches_with_priors(run, simlogs, opts.get("--prior-run"))
    l = l[l.week.between(int(lo), int(hi)) & (l.prior >= int(opts.get("--min-prior", 1)))]
    l = l.sort_values(["week", "singleId"]).drop_duplicates("artistId")
    print("week,artistId,recordId,prior,launchWeek")
    for row in l.itertuples():
        strip = int(lo) if "--window" in opts else row.week
        print(f"{strip},{row.artistId},{row.singleId},{row.prior},{row.week}")


if __name__ == "__main__":
    main(sys.argv[1:])
