"""Score clock-off and F3 runs by prior Top 40s at release.

Usage: python SimTools/fan_attachment_screen.py --tag f3-attachment-v3
The launch window starts at week 53 and leaves 12 chart weeks after its last launch.
"""
import argparse

import numpy as np
import pandas as pd

from fame_scorer import SIMLOGS, band, entries
from named_appeal_screen import repeat_hit_songs


def read(run, stem, columns=None):
    for ext in (".csv.gz", ".csv"):
        path = SIMLOGS / f"{run}-{stem}{ext}"
        if path.exists():
            return pd.read_csv(path, usecols=columns)
    raise FileNotFoundError(f"{run}-{stem}")


def score(run, first_week, follow_up):
    weeks = read(run, "weeks", ["week", "totalMarketUnits", "numberOneUnitsThisWeek"])
    records = read(run, "records", ["week", "recordId", "artistId", "currentPosition", "labelId", "labelTier"])
    chart = records.loc[records.currentPosition.between(1, 100)].rename(
        columns={"recordId": "rec", "artistId": "act", "currentPosition": "position"})
    outcomes = entries(chart[["week", "position", "rec", "act"]])
    histories = {
        act: np.sort(group.t40_week.to_numpy())
        for act, group in outcomes.dropna(subset=["t40_week"]).groupby("act")
    }
    launches = read(run, "single-launch-quality").drop_duplicates("singleId").rename(columns={"singleId": "rec"})
    launches = launches[launches.week.between(first_week, weeks.week.max() - follow_up)].copy()
    launches["priors"] = [band(np.searchsorted(histories.get(act, []), week, side="left"))
                          for act, week in zip(launches.artistId, launches.week)]
    launches = launches.merge(outcomes[["rec", "peak", "debut", "to_peak", "weeks"]], on="rec", how="left", validate="one_to_one")

    demand = read(run, "single-demand-stages").rename(columns={"recordId": "rec"})
    demand = demand[demand.age == 1].copy()
    for column in ("dieHardIntent", "dieHardCleared"):
        if column not in demand:
            demand[column] = 0
    if (demand.dieHardCleared > demand[["clearedUnits", "weekStartStock", "dieHardIntent"]].min(axis=1) + 0.001).any():
        raise ValueError(f"{run} has a priority purchase beyond demand, settlement or opening stock")
    first_sales = demand.groupby("rec").agg(
        units=("clearedUnits", "sum"), stock=("weekStartStock", "sum"), raw=("rawDemand", "sum"),
        serviceable=("serviceableDemand", "sum"), ordinary_fan_intent=("fanRaw", "sum"),
        fan_units=("clearedFanUnits", "sum"), priority_intent=("dieHardIntent", "sum"),
        priority_units=("dieHardCleared", "sum"),
    )
    launches = launches.join(first_sales, on="rec")
    if launches.units.isna().any():
        raise ValueError(f"{run} is missing first-week demand rows for {launches.units.isna().sum()} launches")

    top10 = chart[chart.position <= 10]
    big5 = {f"label_000{i}" for i in range(1, 6)}
    retired = read(run, "lifecycles", ["recordId", "lifetimeUnitsSold"])
    active = read(run, "live-records-snapshot", ["recordId", "totalUnitsSold"]).rename(
        columns={"totalUnitsSold": "lifetimeUnitsSold"})
    lifetime = pd.concat([retired, active]).groupby("recordId").lifetimeUnitsSold.max()
    units = launches.rec.map(lifetime)
    if units.isna().any():
        raise ValueError(f"{run} is missing lifetime rows for {units.isna().sum()} launches")
    clearing = read(run, "market-clearing-weekly", ["inventoryViolationCount", "allocationViolationCount"])
    guards = {
        "market units M": weeks.totalMarketUnits.sum() / 1e6,
        "median #1 units": weeks.numberOneUnitsThisWeek.median(),
        "Big-5 Top 10 %": 100 * top10.labelId.isin(big5).mean(),
        "Major Top 10 %": 100 * top10.labelTier.eq("Major").mean(),
        "median units to date": units.median(),
        "units to date under 2k %": 100 * units.lt(2000).mean(),
        "inventory violations": clearing.inventoryViolationCount.sum(),
        "allocation violations": clearing.allocationViolationCount.sum(),
    }
    return launches, guards


def summarize(launches):
    rows = []
    for prior in ("0", "1", "2-3", "4+"):
        group = launches[launches.priors == prior]
        charted = group[group.peak.notna()]
        top40 = charted[charted.peak <= 40]
        rows.append({
            "priors": prior, "releases": len(group), "Hot 100 %": 100 * group.peak.notna().mean(),
            "Top 40/release %": 100 * group.peak.le(40).mean(),
            "Top 10/release %": 100 * group.peak.le(10).mean(),
            "Top 40/Hot 100 %": 100 * charted.peak.le(40).mean(),
            "Top 10/Top 40 %": 100 * top40.peak.le(10).mean(),
            "debut rank": charted.debut.median(), "debut <= 60 %": 100 * charted.debut.le(60).mean(),
            "weeks to peak": charted.to_peak.median(), "median chart weeks": charted.weeks.median(),
            "week 1 median units": group.units.median(),
            "week 1 median stock": group.stock.median(), "week 1 stock sold %": 100 * group.units.sum() / max(1, group.stock.sum()),
            "week 1 raw intent filled %": 100 * group.units.sum() / max(1, group.raw.sum()),
            "week 1 serviceable intent filled %": 100 * group.units.sum() / max(1, group.serviceable.sum()),
            "mean fan intent": (group.ordinary_fan_intent + group.priority_intent).mean(),
            "mean fan units": group.fan_units.mean(), "priority units": group.priority_units.sum(),
            "mean priority units": group.priority_units.mean(),
            "median priority share %": 100 * group.priority_units.div(group.units.where(group.units > 0)).median(),
        })
    return pd.DataFrame(rows).set_index("priors")


def cover_counts(run):
    records = read(run, "records", ["week", "recordId", "artistId", "currentPosition"])
    material = read(run, "song-material", ["recordId", "songId"])
    if material.empty:
        raise ValueError(f"{run} has no composition IDs for scoring repeat charting")
    return repeat_hit_songs(records, material)


def star_counts(launches):
    senior = launches[launches.careerState.isin(["Star", "Superstar"])]
    return len(senior), senior.peak.notna().sum(), senior.peak.le(40).sum()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="f3-attachment-v3")
    parser.add_argument("--control-tag", help="Read the control runs from an earlier tag.")
    parser.add_argument("--control-arm", default="clock-off")
    parser.add_argument("--treatment-arm", default="attachment")
    parser.add_argument("--covers", action="store_true", help="Compare repeat charting by composition ID.")
    parser.add_argument("--seeds", nargs="+", type=int, default=[1001, 2002])
    parser.add_argument("--first-week", type=int, default=53)
    parser.add_argument("--follow-up", type=int, default=12)
    args = parser.parse_args()
    guards = {}
    covers = {}
    stars = {}
    for arm, tag in ((args.control_arm, args.control_tag or args.tag), (args.treatment_arm, args.tag)):
        pooled_label = f"{tag}-{arm} pooled" if args.control_arm == args.treatment_arm else f"{arm} pooled"
        frames = []
        cover_rows = []
        for seed in args.seeds:
            run = f"{tag}-{arm}-{seed}"
            launches, guards[run] = score(run, args.first_week, args.follow_up)
            frames.append(launches)
            stars[run] = star_counts(launches)
            print(f"\n{run}\n{summarize(launches).round(2).to_string()}")
            if args.covers:
                covers[run] = cover_counts(run)
                cover_rows.append(covers[run])
        pooled = pd.concat(frames)
        stars[pooled_label] = star_counts(pooled)
        if cover_rows:
            covers[pooled_label] = tuple(map(sum, zip(*cover_rows)))
        print(f"\n{pooled_label}\n{summarize(pooled).round(2).to_string()}")
    print(f"\nGuards\n{pd.DataFrame(guards).round(2).to_string()}")
    senior = pd.DataFrame.from_dict(stars, orient="index", columns=["Releases", "Hot 100", "Top 40"])
    print(f"\nStar and Superstar at launch\n{senior.to_string()}")
    if covers:
        table = pd.DataFrame.from_dict(covers, orient="index", columns=["Top 40 songs", "charted again", "Top 40 again"])
        table["charted again %"] = 100 * table["charted again"] / table["Top 40 songs"]
        table["Top 40 again %"] = 100 * table["Top 40 again"] / table["Top 40 songs"]
        print(f"\nComposition repeats within 52 weeks\n{table.round(2).to_string()}")


if __name__ == "__main__":
    main()
