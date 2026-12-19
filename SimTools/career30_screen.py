"""Compare Circle resilience and release spacing to the archived #30 control.

Run with no arguments for all arms, or --control for an archive-only check.
"""
import argparse
import re

import numpy as np
import pandas as pd

from cell_fandom_screen import SIMLOGS, benchmark, read
from fame_scorer import entries
from career30 import live_appeal

ARMS = {"control": "demand26-30", "resilient": "career30-resilient", "gap9": "career30-gap9"}


def event_chart(chart):
    """Same-act debuts less than four weeks apart form one event, including chains."""
    d = chart.groupby(["act", "rec"], as_index=False).week.min().sort_values(["act", "week"])
    d["event"] = (~d.groupby("act").week.diff().lt(4)).cumsum()
    mapped = chart.merge(d[["act", "rec", "event"]], validate="many_to_one")
    return (mapped.groupby(["act", "event", "week"], as_index=False).position.min()
            .rename(columns={"event": "rec"}))


def score(chart, source, seed, unit):
    e = entries(chart)
    h = e[e.top40].sort_values(["t40_week", "debut_week"])
    n = h.groupby("act").size()
    b = benchmark(chart, source)
    result = dict(arm=source, seed=seed, unit=unit)
    for k in range(1, 7):
        result[f"acts{k}"] = (n >= k).sum()
    for k in (2, 3, 4, 5):
        milestone = h[h.groupby("act").cumcount() == k-1].set_index("act").t40_week
        horizon = milestone[milestone <= 79] + 26
        result[f"eligible{k}"] = len(horizon)
        result[f"advance{k}"] = (h.t40_week <= h.act.map(horizon)).groupby(h.act).sum().gt(k).sum()
        anchor = e.act.map(milestone[milestone <= 67])
        follow = e[(e.debut_week - anchor).between(1, 26)]
        result[f"full{k}"] = (milestone <= 67).sum()
        result[f"returns{k}"] = len(follow)
        result[f"convert{k}"] = (follow.t40_week <= follow.debut_week+12).sum()
    for band, group in [("all", b), ("multi", b[b.prior >= 2]), ("two", b[b.prior == 2]),
                        ("three", b[b.prior == 3]), ("fourPlus", b[b.prior >= 4]),
                        ("zero", b[b.prior == 0])]:
        result[band+"Entries"] = len(group)
        result[band+"Mid"] = group.middle.sum()
        result[band+"Ten"] = group.best.le(10).sum()
        result[band+"Deep"] = group.best.gt(60).sum()
    return result


def read_sim(arm, seed, arms=ARMS):
    run = f"{arms[arm]}-requests-{seed}"
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    if (f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log or "FANDOM_ARM circle" not in log
            or ("CELL_CIRCLE_RESILIENCE on" in log) != (arm == "resilient")
            or ("CAMPAIGN_RENEW_CLIMBERS on" in log) != (arm == "renew")
            or ("CELL_FAMILIAR_TRIAL on" in log) != (arm == "familiar")
            or (SIMLOGS / f"{run}-errors.log").stat().st_size):
        raise ValueError(f"Check settings or failed run {run}")
    market = read(run, "market-clearing-weekly", ["week", "regionId", "inventoryViolationCount",
                  "allocationViolationCount", "reconciliationDelta", "settlementDelta"])
    assert len(market) == 735 and not market.duplicated(["week", "regionId"]).any()
    assert market.drop(columns=["week", "regionId"]).eq(0).all().all()
    c = read(run, "records", ["recordId", "artistId", "week", "currentPosition", "radioHeat",
             "weeksSinceRelease", "previousPosition", "momentum", "chartPoints"])
    c = c[c.currentPosition.between(1, 100)].rename(
        columns=dict(recordId="rec", artistId="act", currentPosition="position"))
    assert len(c) == 10600 and not c.duplicated(["week", "position"]).any()
    plugs = dict(re.findall(r"^PROMO_PLUG .*?record=(\S+) .*?outcome=(\w+)", log, re.M))
    return run, c, plugs, live_appeal(log)


def launches(run, c, arm, seed, plugs, appeal):
    # Classify at launch, including records that never appear on the Hot 100.
    h = c[c.position <= 40].sort_values("week").drop_duplicates("rec")
    prior = h.groupby("act").week.apply(list)
    s = read(run, "single-launch-quality").set_index("singleId")
    s = s[s.week.between(2, 79)].copy()
    s["prior"] = [np.searchsorted(prior.get(a, []), w) for a, w in zip(s.artistId, s.week)]
    s["recent"] = [any(w-26 <= t < w for t in prior.get(a, [])) for a, w in zip(s.artistId, s.week)]
    s["arm"], s["seed"] = arm, seed
    s["plug"] = s.index.map(plugs)
    span = c[(c.week - c.rec.map(s.week)).between(0, 25)].copy()
    s["peak"] = span.groupby("rec").position.min()
    s["entered"] = s.peak.notna()
    s["middle"] = s.peak.between(11, 40)
    s["ten"] = s.peak.le(10)
    s["hit"] = s.peak.le(40)
    s["first40"] = span[span.position <= 40].groupby("rec").week.min()
    s["national"] = s.index.map(appeal)
    assert s.national.notna().all()
    campaigns = read(run, "record-campaigns")
    campaigns = campaigns[(campaigns.week - campaigns.recordId.map(s.week)).between(0, 25)]
    boost = campaigns[campaigns.kind == "FollowUp"]
    assert boost.position.between(1, 40).all()
    s["boost"] = s.index.isin(boost.recordId)
    s["cut"] = s.index.isin(campaigns[campaigns.kind == "Cut"].recordId)
    s["spend"] = boost.groupby("recordId").spend.sum().reindex(s.index, fill_value=0)
    s["firstBoost"] = boost.groupby("recordId").week.min()
    assert (s.loc[s.boost, "firstBoost"] >= s.loc[s.boost, "first40"]).all()
    # Mirror IsBreaking's age and chart direction, extending the rank band as a diagnostic.
    rising = span[span.weeksSinceRelease.between(2, 12) & span.position.between(41, 60)
                  & ((span.previousPosition == 0) | (span.position <= span.previousPosition))]
    s["near"] = rising.groupby("rec").week.min()
    s["nearBeforeHit"] = s.near < s.first40.fillna(999)
    s["nearBeforeHit"] &= s.near.notna()
    s["peakRadio"] = span.groupby("rec").radioHeat.max()
    cols = ["fanLaunchHeads", "dieHardCleared", "clearedUnits", "dieHardIntent"]
    stages = read(run, "single-demand-stages", ["recordId", "age", *cols])
    for age in (1, 4):
        rows = stages[(stages.age == age) & stages.recordId.isin(s.index)]
        assert rows.groupby("recordId").size().reindex(s.index).eq(7).all()
        s = s.join(rows.groupby("recordId")[cols].sum().add_suffix(str(age)))
    return s


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--control", action="store_true")
    control = parser.parse_args().control
    h = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv", parse_dates=["chartDate"])
    h["week"] = h.chartDate.rank(method="dense").astype(int)
    h["rec"] = h.artist + "\x1f" + h.title
    h = h.rename(columns={"artist": "act"})
    scores, releases = [], []

    def add(chart, arm, seed):
        scores.append(score(chart, arm, seed, "title"))
        scores.append(score(event_chart(chart), arm, seed, "event"))

    add(h[h.week <= 105], "history", 0)
    later = h[h.week.between(106, 210)].copy()
    later.week -= 105
    add(later, "history_later", 0)
    for arm in (["control"] if control else ARMS):
        for seed in (1001, 2002):
            run, c, plugs, appeal = read_sim(arm, seed)
            add(c, arm, seed)
            releases.append(launches(run, c, arm, seed, plugs, appeal))
    prefix = "career30-control" if control else "career30-screen"
    summary = pd.DataFrame(scores)
    summary.to_csv(SIMLOGS / f"{prefix}-summary.csv", index=False)
    pd.concat(releases).to_csv(SIMLOGS / f"{prefix}-launches.csv")
    print(summary.iloc[:, :9].to_string(index=False))


if __name__ == "__main__":
    main()
