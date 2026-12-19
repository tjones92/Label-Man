"""Within the same two releases, compare markets with differing early uptake."""
import argparse
import pandas as pd

from promotion30_meeting import LOGS, source


def consecutive(launches):
    # Discard ambiguous neighbours, including either side of a simultaneous release.
    x = launches.sort_values(["artistId", "week"]).copy()
    x["unique"] = ~x.duplicated(["artistId", "week"], keep=False)
    by = x.groupby("artistId")
    x["previous"] = by.singleId.shift()
    x["gap"] = by.week.diff()
    return x[x.unique & by.unique.shift().eq(True) & x.gap.ge(4) & x.week.le(105)]


def contrast(x):
    # Match within issue and split on prior sales only. Exclude ties at the median.
    middle = x.groupby("singleId").uptake.transform("median")
    metrics = ["uptake", "recognitionChange", "likeGrowth", "fanGrowth",
               "likeIntent", "fanIntent", "priorityIntent", "contact"]
    high = x[x.uptake > middle].groupby("singleId")[metrics].mean()
    low = x[x.uptake < middle].groupby("singleId")[metrics].mean()
    return (high - low).dropna()


def study(tag, seed):
    run = f"{tag}-requests-{seed}"
    if f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in (LOGS/f"{run}.log").read_text(encoding="utf8"):
        raise ValueError("Incomplete simulation")
    issues = consecutive(source(run,"single-launch-quality"))
    cols = ["recordId","region","age","week","clearedUnits","potentialAudience","weekStartStock",
            "knowsShare","likeLaunchHeads","fanLaunchHeads","likeRaw","fanRaw","dieHardIntent",
            "afterContactAwareness","fitExposureAge"]
    d = source(run, "single-demand-stages", cols)
    keys = ["recordId","region"]
    d = d[d.age.between(1,4) & d.recordId.isin(set(issues.singleId) | set(issues.previous))]
    if d.duplicated(keys+["age"]).any():
        raise ValueError("Duplicate observation")
    launch = d[d.age.eq(1)].set_index(keys)
    previous = d.groupby(keys).agg(units=("clearedUnits","sum"), reports=("age","size"),
                                   minStock=("weekStartStock","min")).join(launch)
    previous = previous[(previous.reports == 4) & (previous.minStock > 0) & (previous.fitExposureAge == 0)]
    x = issues.merge(launch.reset_index(),left_on=["singleId","week"],right_on=["recordId","week"])
    x = x.join(previous,on=["previous","region"],rsuffix="Prev")
    x = x[(x.fitExposureAge == 0) & (x.weekStartStock > 0) & (x.weekPrev == x.week - x.gap)
          & (x.likeLaunchHeads > 0) & (x.fanLaunchHeads > 0) & (x.potentialAudiencePrev > 0)].copy()
    scale = 1000 / x.potentialAudiencePrev
    x["uptake"] = x.units * scale
    x["recognitionChange"] = 100 * (x.knowsShare - x.knowsSharePrev)
    for kind in ["like","fan"]:
        heads = kind+"LaunchHeads"
        x[kind+"Growth"] = (x[heads] - x[heads+"Prev"]) * scale
        x[kind+"Intent"] = 1000 * x[kind+"Raw"] / x[heads]
    x["priorityIntent"] = 1000 * x.dieHardIntent / x.fanLaunchHeads
    x["contact"] = 100 * x.afterContactAwareness
    return contrast(x).join(issues.set_index("singleId")[["artistId","previous","gap"]]).assign(seed=seed)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag",default="p30g-live")
    parser.add_argument("--seeds",type=int,nargs="+",default=[1001,2002])
    args = parser.parse_args()
    out = pd.concat([study(args.tag,s) for s in args.seeds])
    out.to_csv(LOGS/f"{args.tag}-relationships.csv")
    print(out.groupby("seed").size())
    print(out.groupby("seed").median(numeric_only=True).to_string())
