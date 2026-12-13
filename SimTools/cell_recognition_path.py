"""Recognition at successive launches on the four archived affinity controls."""
import numpy as np
import pandas as pd

from cell_fandom_screen import SEEDS, SIMLOGS, configuration, read
from cell_fame_screen import STYLES


def run_name(seed, arm="control"):
    return f"followup-cell-mh067-{configuration(arm)}-requests-{seed}"


def launches(seed, arm="control"):
    run = run_name(seed, arm)
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    markers = [line for line in log.splitlines() if line.startswith("FANDOM_ARM ")]
    if (f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log
            or markers != ([] if arm == "control" else [f"FANDOM_ARM {arm}"])
            or (SIMLOGS / f"{run}-errors.log").stat().st_size):
        raise ValueError(run)
    chart = read(run, "records", "recordId artistId week currentPosition chartPoints surveySample unitsThisWeek".split())
    chart = chart[chart.currentPosition.between(1, 100)]
    hits = chart[chart.currentPosition.le(40)].sort_values("week").drop_duplicates("recordId")
    history = hits.groupby("artistId").week.apply(list)
    d = read(run, "single-launch-quality", "week singleId artistId genre careerState".split()).rename(
        columns={"singleId": "recordId"})
    d = d[d.week.between(2, 100)].set_index("recordId")
    if not d.index.is_unique:
        raise ValueError("Duplicate release")
    d["prior"] = [np.searchsorted(history.get(a, []), w) for a, w in zip(d.artistId, d.week)]
    d["seed"] = seed
    d["youth"] = d.genre.isin(STYLES)
    d["band"] = d.prior.clip(upper=4)
    d["act"] = str(seed) + "/" + d.artistId
    return d, chart


def path(seed):
    d, _ = launches(seed)
    d = d[d.week.le(79) & d.prior.gt(0)].copy()
    cells = read(run_name(seed), "cell-knows-launch")
    cells = cells[cells.recordId.isin(d.index)].copy()
    if (cells.duplicated(["recordId", "ageGroup", "sex", "race"]).any()
            or not cells.groupby("recordId").size().reindex(d.index).eq(18).all()
            or not cells.knowsShare.between(0, 1).all()):
        raise ValueError("Missing or duplicated cell observations")
    cells["known"] = 100 * cells.persons * cells.knowsShare
    cells["group"] = cells.ageGroup + "/" + cells.sex
    g = cells.groupby(["recordId", "group"])[["known", "persons"]].sum()
    shares = (g.known / g.persons).unstack()
    # Fix the group at the first post-hit observation, before any later hearing.
    first = d.sort_values("week").drop_duplicates("act")
    core = shares.loc[first.index].idxmax(axis=1).set_axis(first.act)
    d["core"] = d.act.map(core)
    d["firstPrior"] = d.act.map(first.set_index("act").prior)
    cells["outside"] = cells.group.ne(cells.recordId.map(d.core))
    for key, sub in [("corePct", cells[~cells.outside]), ("outsidePct", cells[cells.outside]),
                     ("publicPct", cells), *cells.groupby("ageGroup")]:
        totals = sub.groupby("recordId")[["persons", "known"]].sum()
        d[key] = totals.known / totals.persons
    return d.join(shares)


def summarize():
    d = pd.concat(path(seed) for seed in SEEDS)
    d.to_csv(SIMLOGS / "cell-recognition-launches.csv")
    metrics = ["publicPct", "corePct", "outsidePct", "12-19", "20-29", "30plus"]
    for name, sub in [("all", d), ("youth", d[d.youth])]:
        g = sub.groupby("band")
        print(name, g[metrics].median().assign(n=g.size(), acts=g.act.nunique()).round(2).to_string(), sep="\n")
    # Use a single observation per act/week even for simultaneous releases.
    weeks = d.sort_values("week").drop_duplicates(["act", "week"]).copy()
    prev = weeks.groupby("act")[["week", "prior", *metrics]].shift()
    pairs = weeks.assign(gap=weeks.week - prev.week, before=prev.prior, gained=weeks.prior - prev.prior)
    for m in metrics:
        pairs[m + "Change"] = weeks[m] - prev[m]
    pairs = pairs[pairs.before.notna()]
    pairs.to_csv(SIMLOGS / "cell-recognition-steps.csv")
    for sub in (pairs, pairs[pairs.gap.between(5, 13)]):
        g = sub[sub.gained.le(1)].groupby(["before", "gained"])
        print(g[["gap", "corePctChange", "outsidePctChange", "30plusChange"]].median()
              .assign(n=g.size(), acts=g.act.nunique()).round(2).to_string())
    # Equal weight per act, first observation at each stage.
    for stage in (2, 3, 4):
        sub = weeks[weeks.firstPrior.eq(1)]
        a = sub[sub.prior.eq(1)].drop_duplicates("act").set_index("act")
        b = sub[sub.prior.eq(stage)].drop_duplicates("act").set_index("act")
        delta = b[metrics] - a.loc[b.index, metrics]
        print("1 to", stage, len(delta), "acts, outside up", delta.outsidePct.gt(0).sum())
        print(pd.DataFrame(dict(start=a.loc[b.index, metrics].median(), end=b[metrics].median(),
                                change=delta.median())).round(2).T.to_string())


if __name__ == "__main__":
    summarize()
