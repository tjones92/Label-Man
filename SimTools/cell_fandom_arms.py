"""Score completed 105-week RunCellChannelScreen -Fandom batches against archived controls."""
import argparse
from io import StringIO

import numpy as np
import pandas as pd

from cell_fandom_screen import SEEDS, SIMLOGS, configuration, diagnose
from cell_candidate_screen import measure
from keyed_fit_draws import KINK

ARMS = ("control", "sustain", "calls", "both", "known")


def evaluate(arm, seed):
    config = configuration(arm)
    run = f"followup-cell-mh067-{config}-requests-{seed}"
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    markers = [line for line in log.splitlines() if line.startswith("FANDOM_ARM ")]
    if markers != ([] if arm == "control" else ["FANDOM_ARM " + arm]):
        raise ValueError(f"Wrong arm: {run}")
    if f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log:
        raise ValueError(f"Unfinished run: {run}")
    stats, bands = measure(arm, seed, config)
    captures = [line.split()[1] for line in log.splitlines() if line.startswith("FANDOM_CAPTURE ")]
    if arm in ("sustain", "calls", "both"):
        values = pd.read_csv(StringIO("\n".join(captures)), names=["fans", "share"])
        if not values.share.between(0, 1).all() or not values.share.gt(0).any():
            raise ValueError(f"Invalid commitment: {run}")
        stats["committed"] = np.average(values.share, weights=values.fans)
    chart, releases = diagnose(seed, arm)
    if releases.latePriority.gt(0).any() != (arm in ("sustain", "both")):
        raise ValueError(f"Wrong priority schedule: {run}")
    chart["arm"] = releases["arm"] = arm
    return stats, bands, chart, releases


def score(arms):
    stats, bands, charts, releases = zip(*(evaluate(a, s) for a in arms for s in SEEDS))
    prefix = SIMLOGS / "cell-fandom-arms"
    stats = pd.DataFrame(stats)
    bands = pd.DataFrame([row for batch in bands for row in batch])
    chart, pool = pd.concat(charts), pd.concat(releases)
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
    parser.add_argument("--arms", nargs="+", default=ARMS, choices=ARMS)
    score(parser.parse_args().arms)
