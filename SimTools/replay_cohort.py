"""Price a replay plan (replay_plan.py, --replay-plan): each planned launch in the control against the same record in each
arm. A record is paired when the arm has the same id, title and act: the same song, so the same keyed draw. Quality is
not part of the key: it is settled at release and moves with the act's standing (dQual, qualMoved), so pairing on it
would drop exactly the records the strip changed. An unpaired launch means the strip changed a decision before the
release (a different song, week or none).

    python replay_cohort.py PLAN.csv CONTROL_RUN ARM_RUN [ARM_RUN ...] [--simlogs=PATH]

Per arm: pairing rate, then for paired records control -> arm Top 40 and Top 10 rates, median peak, mean change in log
total units and launch awareness, by prior Top 40s. "Unplanned" rows are the window's other AI launches, paired the
same way: what the world's drift alone does to a record whose act was not touched.
"""
import sys
from pathlib import Path

import numpy as np
import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from replay_plan import SIMLOGS, find  # noqa: E402

COLS = ["week", "recordId", "title", "artistId", "quality", "currentPosition", "unitsThisWeek", "totalUnitsSold",
        "initialLaunchAwareness"]


def summarise(run, simlogs, until=None):
    """Per record. until: drop rows after that week, so a control is read only as far as a shorter (resumed) arm ran."""
    r = pd.read_csv(find(simlogs, run, "records"), usecols=COLS).sort_values(["recordId", "week"])
    if until is not None: r = r[r.week <= until]
    s = _summary(r)
    s.attrs["last"] = int(r.week.max())
    return s


def _summary(r):
    g = r.groupby("recordId")
    on = r[(r.currentPosition >= 1) & (r.currentPosition <= 100)].groupby("recordId").currentPosition.min()
    s = pd.DataFrame({"title": g.title.first(), "act": g.artistId.first(), "quality": g.quality.first().round(4),
                      "aware": g.initialLaunchAwareness.first(), "wk1": g.unitsThisWeek.first(), "units": g.totalUnitsSold.last()})
    s["peak"] = on.reindex(s.index).fillna(999).astype(int)
    return s


def compare(ids, ctl, arm):
    c = ctl.reindex(ids).dropna(subset=["title"])
    a = arm.reindex(c.index)
    same = (a.title == c.title) & (a.act == c.act)
    c, a = c[same], a[same]
    pct = lambda x: 100 * x.mean() if len(x) else np.nan
    return dict(n=len(ids), paired=int(same.sum()),
                ctlT40=pct(c.peak <= 40), armT40=pct(a.peak <= 40), ctlT10=pct(c.peak <= 10), armT10=pct(a.peak <= 10),
                ctlHot=pct(c.peak <= 100), armHot=pct(a.peak <= 100),
                dLogUnits=float(np.mean(np.log1p(a.units) - np.log1p(c.units))) if len(c) else np.nan,
                dAware=float(np.mean(a.aware - c.aware)) if len(c) else np.nan,
                dQual=float(np.mean(a.quality - c.quality)) if len(c) else np.nan, qualMoved=int((a.quality != c.quality).sum()),
                lostT40=int(((c.peak <= 40) & (a.peak > 40)).sum()), gainedT40=int(((c.peak > 40) & (a.peak <= 40)).sum()))


def main(argv):
    opts = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if a.startswith("--") and "=" in a}
    pos = [a for a in argv if not a.startswith("--")]
    simlogs = Path(opts.get("--simlogs", SIMLOGS))
    plan = pd.read_csv(pos[0])
    control, arms = pos[1], pos[2:]
    full = summarise(control, simlogs)
    launches = pd.read_csv(find(simlogs, control, "single-launch-quality"), usecols=["week", "singleId", "artistId"]).drop_duplicates("singleId")
    lw = plan.launchWeek if "launchWeek" in plan else plan.week
    window = launches[launches.week.between(lw.min(), lw.max())]
    unplanned = window[~window.artistId.isin(plan.artistId)].singleId
    plan["band"] = pd.cut(plan.prior, [0, 1, 3, 10**6], labels=["1", "2-3", "4+"])
    pd.set_option("display.width", 220)
    for run in arms:
        arm = summarise(run, simlogs)
        ctl = full if arm.attrs["last"] >= full.attrs["last"] else summarise(control, simlogs, until=arm.attrs["last"])
        rows = [dict(group="planned, all", **compare(plan.recordId, ctl, arm))]
        for b, s in plan.groupby("band", observed=True):
            rows.append(dict(group=f"planned, prior {b}", **compare(s.recordId, ctl, arm)))
        rows.append(dict(group="unplanned (drift)", **compare(unplanned, ctl, arm)))
        print(f"\n== {run} against {control}")
        print(pd.DataFrame(rows).to_string(index=False, float_format=lambda v: f"{v:.2f}"))


if __name__ == "__main__":
    main(sys.argv[1:])
