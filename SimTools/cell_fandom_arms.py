"""Score completed 105-week RunCellChannelScreen -Fandom batches against archived controls."""
import argparse
from io import StringIO

import numpy as np
import pandas as pd

from cell_fandom_screen import SEEDS, SIMLOGS, benchmark, configuration, diagnose, read
from cell_candidate_screen import measure
from keyed_fit_draws import KINK

ARMS = ("control", "sustain", "calls", "both", "known")
HYPE = ("rush", "wave", "circle", "repeat", "confirm")


def evaluate(arm, seed):
    config = configuration(arm)
    run = f"followup-cell-mh067-{config}-requests-{seed}"
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    markers = [line for line in log.splitlines() if line.startswith("FANDOM_ARM ")]
    if markers != ([] if arm == "control" else ["FANDOM_ARM " + arm]):
        raise ValueError(f"Wrong arm: {run}")
    if f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log:
        raise ValueError(f"Unfinished run: {run}")
    exceptions = ["inventoryViolationCount", "allocationViolationCount", "reconciliationDelta", "settlementDelta"]
    market = read(run, "market-clearing-weekly", ["week", "regionId", *exceptions])
    if (len(market) != 105 * 7 or market.duplicated(["week", "regionId"]).any()
            or not market[exceptions].eq(0).all().all()):
        raise ValueError(f"Check market settlement in {run}")
    stats, bands = measure(arm, seed, config)
    captures = [line.split()[1] for line in log.splitlines() if line.startswith("FANDOM_CAPTURE ")]
    if arm in ("sustain", "calls", "both", *HYPE):
        values = pd.read_csv(StringIO("\n".join(captures)), names=["fans", "share"])
        if not values.share.between(0, 1).all() or not values.share.gt(0).any():
            raise ValueError(f"Invalid commitment: {run}")
        stats["committed"] = np.average(values.share, weights=values.fans)
    chart, releases = diagnose(seed, arm)
    if releases.latePriority.gt(0).any() != (arm in ("sustain", "both", *HYPE)):
        raise ValueError(f"Wrong priority schedule: {run}")
    chart["arm"] = releases["arm"] = arm
    return stats, bands, chart, releases


def trajectories(chart, prefix):
    history = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv", parse_dates=["chartDate"])
    history["week"] = history.chartDate.rank(method="dense").astype(int)
    history["rec"] = history.artist + "\x1f" + history.title
    h = benchmark(history.rename(columns={"artist": "act"}), "history")
    h["arm"] = "history"
    rows = pd.concat([chart, h])
    keys = [rows.arm, rows.prior.clip(upper=4)]
    g = rows.groupby(keys)
    result = g.agg(n=("hit", "size"), hits=("hit", "sum"), middle=("middle", "sum"), debut=("debut", "median"))
    mid = rows[rows.middle]
    group = mid.groupby(["arm", mid.prior.clip(upper=4)])
    result = result.join(group.agg(weeks40=("weeks40in13", "median"), hitAge=("hitAge", "median"),
                                   peakAge=("peakAge", "median")))
    result["singleWeek"] = group.weeks40in13.apply(lambda x: x.eq(1).sum())
    result["earlyPeak"] = group.peakAge.apply(lambda x: x.le(2).sum())
    result.to_csv(f"{prefix}-trajectories.csv")
    print("Entry outcomes and trajectory of #11-40 hits over 13 weeks")
    print(result.to_string())


def ordinary_releases(pool, prefix):
    bins = [-np.inf, -.35, .36, KINK, np.inf]
    groups = {}
    for minimum in (2, 3, 4):
        mature = pool[pool.prior.ge(minimum)].copy()
        mature["draw"] = pd.cut(mature.z, bins, labels=["weak", "ordinary", "upper", "connected"], right=False)
        mature["once"] = mature.weeks40.eq(1)
        mature["durable"] = mature.weeks40.ge(3)
        for seed, sub in [("all", mature), *mature.groupby("seed")]:
            groups[minimum, seed] = sub.groupby(["arm", "draw"], observed=True).agg(
                launches=("hit", "size"), hits=("hit", "sum"), middle=("middle", "sum"), top10=("top10", "sum"),
                singleWeek=("once", "sum"), threeWeeks=("durable", "sum"), afterSix=("hitAfterSix", "sum"),
                retention=("retention", "median"), sales=("sixWeekUnits", "median"), uptake=("fanUptake", "median"))
    results = pd.concat(groups, names=["minimum", "seed", "arm", "draw"])
    results.to_csv(f"{prefix}-ordinary.csv")
    print("Three or more priors by commercial draw")
    print(groups[3, "all"].round(3).to_string())


def attachment_by_release(pool, prefix):
    # diagnose() includes only launches after a Top 40. Count *all* earlier
    # observed singles when assigning release order, excluding opening stock.
    groups = []
    for (arm, seed), sub in pool.groupby(["arm", "seed"]):
        run = f"followup-cell-mh067-{configuration(arm)}-requests-{seed}"
        singles = read(run, "single-launch-quality", ["singleId", "artistId", "week"])
        observed = singles[singles.week.ge(1)].set_index("singleId")
        previous = observed.groupby("artistId").week.rank(method="min") - 1
        rows = sub.assign(previous=previous.reindex(sub.index).clip(upper=4))
        if rows.previous.isna().any():
            raise ValueError(f"Missing launch history: {run}")
        groups.append(rows)
    results = pd.concat(groups).groupby(["arm", "previous"]).agg(
        launches=("hit", "size"), hits=("hit", "sum"), late=("latePriority", "sum"),
        fans=("fanLaunchHeads1", "sum"))
    results["latePer1000"] = 1000 * results.late / results.fans.where(results.fans.gt(0))
    results.to_csv(f"{prefix}-attachment.csv")
    print("Weeks 4-6 priority units per 1,000 launch fans by previous releases (4 = 4+)")
    print(results.round(2).to_string())


def score(arms, seeds=SEEDS):
    stats, bands, charts, releases = zip(*(evaluate(a, s) for a in arms for s in seeds))
    hype = any(a in arms for a in HYPE)
    prefix = SIMLOGS / ("cell-fandom-hype" if hype else "cell-fandom-arms")
    if "confirm" in arms:
        prefix = SIMLOGS / "cell-fandom-confirm"
    elif "repeat" in arms:
        prefix = SIMLOGS / "cell-fandom-repeat"
    if tuple(seeds) != SEEDS:
        prefix = prefix.with_name(prefix.name + "-" + "-".join(map(str, seeds)))
    stats = pd.DataFrame(stats)
    bands = pd.DataFrame([row for batch in bands for row in batch])
    chart, pool = pd.concat(charts), pd.concat(releases)
    if "repeat" in arms or "confirm" in arms:
        attachment_by_release(pool, prefix)
    if hype:
        trajectories(chart, prefix)
        ordinary_releases(pool, prefix)
    for name, data in [("stats", stats), ("bands", bands), ("entries", chart), ("launches", pool)]:
        data.to_csv(f"{prefix}-{name}.csv")
    print(stats.groupby("arm")[["hotLaunches", "hot40", "hotMid", "hotTop10", "weak", "weak40",
                                "new", "new40", "trials", "supported"]].sum().to_string())
    if "committed" in stats:
        print(stats.groupby("arm").committed.mean())
    groups = bands.groupby(["arm", "draw"])[["launches", "mid", "top10"]].sum()
    weights = groups.loc["control"].launches if "control" in arms else groups.loc[arms[0]].launches
    print("Recent follow-ups, standardized by national draw band (%)")
    print((groups[["mid", "top10"]].div(groups.launches, axis=0)
           .mul(weights / weights.sum(), axis=0, level="draw").groupby("arm").sum() * 100).round(2))
    late = chart[chart.prior.ge(4)]
    summary = stats.groupby("arm")[["hotLaunches", "hot40", "hotMid", "hotTop10", "weak", "weak40",
                                    "new", "new40", "trials", "supported"]].sum()
    for minimum in (3, 4):
        eligible = chart[chart.prior.ge(minimum)]
        summary = summary.join(eligible.groupby("arm").agg(
            entries=("hit", "size"), hits=("hit", "sum"), middle=("middle", "sum"),
            debut=("debut", "median")).add_suffix(str(minimum)))
        launches = pool[pool.prior.ge(minimum)]
        summary = summary.join(launches.groupby("arm").agg(
            launches=("hit", "size"), launchHits=("hit", "sum"), fanHeads=("fanLaunchHeads1", "median"),
            recognitionPct=("knownPct1", "median"), retention=("retention", "median"),
            latePriority=("latePriority", "median")).add_suffix(str(minimum)))
    summary.loc[list(arms)].to_csv(f"{prefix}-summary.csv", float_format="%.5f")
    print("Youth styles, launches with 3+ prior hits")
    print(pool[pool.prior.ge(3) & pool["style"].eq("youth")].groupby("arm").hit.agg(["size", "sum"]))
    for keys in [["arm", "seed"], ["arm"]]:
        print(late.groupby(keys).agg(entries=("hit", "size"), hits=("hit", "sum"),
              middle=("middle", "sum"), debut=("debut", "median")).to_string())
    print(chart[chart.prior.ge(3)].groupby("arm").hit.agg(["size", "sum"]))
    for minimum in (3, 4):
        mature = pool[pool.prior.ge(minimum)]
        print(f"Launches with {minimum}+ prior hits")
        if "control" in arms:
            bins = pd.cut(mature.z, [-np.inf, 0, .36, KINK, np.inf], right=False)
            counts = mature.groupby(["arm", bins], observed=False).hit.agg(["size", "sum"])
            reference = counts.loc["control"]["size"]
            rates = (counts["sum"] / counts["size"]).unstack()
            print("Top 40 rate at control draw weights (%)")
            print((100 * (rates @ (reference / reference.sum()))).round(2))
            counts.to_csv(f"{prefix}-draws-{minimum}.csv")
        print(mature.groupby("arm").agg(n=("hit", "size"), entered=("entered", "sum"), hits=("hit", "sum"),
              middle=("middle", "sum"), tested=("tested", "sum"), supported=("supported", "sum"),
              openingPeak=("openingPeak", "sum")).to_string())
        print(mature.groupby("arm")[["knownPct1", "fanLaunchHeads1", "clearedUnits1", "latePriority",
              "sixWeekPriority", "sixWeekUnits", "clearedUnits4", "retention", "z"]].median().round(3).to_string())
        print(mature[mature.z.lt(0)].groupby("arm").hit.agg(["size", "sum"]))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arms", nargs="+", default=ARMS, choices=(*ARMS, *HYPE))
    parser.add_argument("--seeds", type=int, nargs="+", default=SEEDS)
    args = parser.parse_args()
    if len(set(args.seeds)) != len(args.seeds) or len(set(args.arms)) != len(args.arms):
        parser.error("Duplicate seed or arm")
    score(args.arms, args.seeds)
