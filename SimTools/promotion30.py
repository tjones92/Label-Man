"""Campaign renewal, familiar demand and reporter airplay on the #30 screens."""
import argparse
import re

import pandas as pd

from career30_screen import SIMLOGS, benchmark, entries, launches, read, read_sim, score

ARMS = {"control": "demand26-30", "renew": "career30-renew", "familiar": "career30-familiar"}


def climb(chart):
    """First strict climb through 41-60 before a hit, with eight later charts."""
    c = chart.sort_values(["rec", "week"])
    by = c.groupby("rec")
    prev = by.position.shift()
    prior_best = by.position.cummin()
    rising = (by.week.diff().eq(1) & c.position.between(41, 60) & (prev > c.position)
              & (prior_best > 40) & c.week.between(2, 97))
    anchor = c[rising].drop_duplicates("rec").set_index("rec")[["week", "position"]]
    after = c[(c.week - c.rec.map(anchor.week)).between(1, 8)]
    anchor["hit8"] = anchor.index.isin(after[after.position <= 40].rec)
    anchor["weeks8"] = after.position.le(40).groupby(after.rec).sum().reindex(anchor.index, fill_value=0)
    anchor["prior"] = entries(c).set_index("rec").prior
    return anchor


def chart_results(c, arm, seed):
    summary = score(c, arm, seed, "title")
    b = benchmark(c, arm)
    multi = b[b.prior >= 2]
    for tag, cohort in [("multi", multi), ("all", b)]:
        middle = cohort[cohort.middle]
        summary[tag+"Weeks"] = middle.weeks40in13.sum()
        summary[tag+"FourWeeks"] = (middle.weeks40in13 >= 4).sum()
        summary[tag+"HitWeeks"] = cohort.weeks40in13.sum()
    a = climb(c)
    # Same 13-week debut window, without the eight-week follow-up restriction.
    ordered = c.sort_values(["rec", "week"])
    groups = ordered.groupby("rec")
    strict = ordered.position.between(41, 60) & groups.week.diff().eq(1) & groups.position.diff().lt(0)
    pre = ordered[strict & groups.position.cummin().gt(40)
                  & (ordered.week - ordered.rec.map(multi.debut_week)).between(0, 11)]
    reached = multi[multi.index.isin(pre.rec)]
    summary["multiPre"] = len(reached)
    summary["multiPreMiss"] = (~reached.hit).sum()
    summary["multiPreWin"] = reached.hit.sum()
    for tag, cohort in [("multi", a[a.prior >= 2]), ("all", a)]:
        summary[tag+"Climbs"] = len(cohort)
        summary[tag+"Cross"] = cohort.hit8.sum()
        summary[tag+"CrossWeeks"] = cohort.weeks8.sum()
    return summary


def reviews(run, arm, seed):
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    pattern = r"^CLIMBER_REVIEW week=(\d+) record=(\S+) rank=(\d+) previous=(\d+) result=(\w+)"
    rows = pd.DataFrame(re.findall(pattern, log, re.M),
                        columns=["week", "recordId", "position", "previous", "result"])
    rows = rows.astype({"week": int, "position": int, "previous": int})
    paid = read(run, "record-campaigns")
    paid = paid[paid.kind == "Renewal"]
    assert paid.spend.gt(0).all() and paid.cashAfter.ge(0).all()
    assert rows.position.between(41, 60).all() and (rows.previous > rows.position).all()
    keys = ["week", "recordId", "position"]
    joined = rows.merge(paid[keys + ["spend", "weeksSinceRelease"]], on=keys,
                        how="outer", validate="one_to_one")
    assert joined.result.notna().all() and joined.spend.notna().equals(joined.result.eq("funded"))
    joined["arm"], joined["seed"] = arm, seed
    return joined


def radio(run, singles):
    # Every region contributes equally. Panellists report last week's rotation.
    columns = ["recordId", "region", "age", "listenerPanel", "afterContactAwareness",
               "clearedUnits", "dieHardCleared", "likeRaw", "fanAnonymousRaw",
               "serviceableDemand", "rawDemand", "weekStartStock"]
    x = read(run, "single-demand-stages", columns)
    x = x[x.recordId.isin(singles.index) & x.age.between(1, 12)].copy()
    assert not x.duplicated(["recordId", "region", "age"]).any()
    # Inactive releases can leave the archive early. Keep missing later ages missing.
    assert x.groupby(["recordId", "age"]).size().eq(7).all()
    counts = x.groupby("recordId").age.agg(["size", "max"]).reindex(singles.index)
    assert counts["max"].ge(4).all() and counts["size"].eq(7 * counts["max"]).all()
    assert x.listenerPanel.between(0, 1).all()
    x["on"] = x.listenerPanel.gt(0)
    x["ordinary"] = x.clearedUnits - x.dieHardCleared
    x = x.sort_values(["recordId", "region", "age"])
    x["gaining"] = x.groupby(["recordId", "region"]).ordinary.diff().gt(0)
    x["stocked"] = x.weekStartStock.gt(0)
    x["converting"] = x.gaining & x.on & x.stocked
    metrics = dict(panel=("listenerPanel", "mean"), markets=("on", "sum"),
                   aware=("afterContactAwareness", "mean"), sales=("clearedUnits", "sum"),
                   ordinary=("ordinary", "sum"), likes=("likeRaw", "sum"),
                   broad=("fanAnonymousRaw", "sum"), demand=("rawDemand", "sum"),
                   serviceable=("serviceableDemand", "sum"), stocked=("stocked", "sum"),
                   gaining=("gaining", "sum"), converting=("converting", "sum"))
    weekly = x.groupby(["recordId", "age"]).agg(**metrics).unstack()
    weekly.columns = [f"{key}{age}" for key, age in weekly.columns]
    return singles.join(weekly)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--control", action="store_true")
    control = parser.parse_args().control
    h = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv", parse_dates=["chartDate"])
    h["week"] = h.chartDate.rank(method="dense").astype(int)
    h["rec"] = h.artist + "\x1f" + h.title
    h = h.rename(columns={"artist": "act"})
    results, detail, decisions = [], [], []
    for start in (1, 106):
        sample = h[h.week.between(start, start + 104)].copy()
        sample.week -= start - 1
        results.append(chart_results(sample, "history", start))
    for arm in (["control"] if control else ARMS):
        for seed in (1001, 2002):
            run, c, plugs, appeal = read_sim(arm, seed, ARMS)
            results.append(chart_results(c, arm, seed))
            s = launches(run, c, arm, seed, plugs, appeal)
            # Include all multi-hit launches and all top-100 entries for other acts.
            s = s[s.entered | s.prior.ge(2)].copy()
            for age in (3, 4, 5, 6):
                at_age = c[(c.week - c.rec.map(s.week)).eq(age-1)].set_index("rec")
                s[f"rank{age}"] = at_age.position
            s["weeks40"] = c[(c.week - c.rec.map(s.week)).between(0, 25)
                             & c.position.le(40)].groupby("rec").size().reindex(s.index, fill_value=0)
            if arm == "renew":
                r = reviews(run, arm, seed)
                decisions.append(r)
                s["review"] = r.groupby("recordId").week.min()
                s["renew"] = r[r.result == "funded"].groupby("recordId").week.min()
            detail.append(radio(run, s))
            print(run, "OK", flush=True)
    prefix = "promotion30-control" if control else "promotion30"
    pd.DataFrame(results).to_csv(SIMLOGS / f"{prefix}-summary.csv", index=False)
    pd.concat(detail).to_csv(SIMLOGS / f"{prefix}-titles.csv")
    if decisions:
        pd.concat(decisions).to_csv(SIMLOGS / f"{prefix}-reviews.csv", index=False)


if __name__ == "__main__":
    main()
