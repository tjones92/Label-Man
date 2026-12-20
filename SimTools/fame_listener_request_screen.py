"""Score a listener-request arm against the archived F4 name-trial arm."""
import argparse

import pandas as pd

from fame_gatekeeper_screen import metrics, rates
from fan_attachment_screen import read


def trial_follow_up(run):
    seats = read(run, "gatekeeper-seats", ["week", "stationId", "recordId", "source"])
    trials = seats[seats.source.eq("name-trial") & seats.week.lt(seats.week.max())].copy()
    trials["week"] += 1
    key = ["week", "stationId", "recordId"]
    trials = trials[key].merge(seats, on=key, how="left", validate="one_to_one")
    return trials


def retention(run, treatment):
    trials = trial_follow_up(run)
    result = {
        "name trials with a following meeting": len(trials),
        "kept at next meeting": trials.source.notna().sum(),
        "graduated at next meeting": trials.source.eq("graduated").sum(),
        "continued on requests": trials.source.eq("request-continued").sum(),
    }
    if not treatment:
        return result

    evidence = read(run, "listener-requests")
    keys = ["week", "stationId", "recordId"]
    linked = evidence.merge(trials, on=keys, how="left", validate="one_to_one", indicator=True)
    if not linked._merge.eq("both").all() or not linked.seat.fillna("").eq(linked.source.fillna("")).all():
        raise ValueError(f"{run} request evidence does not match the recorded follow-up meetings")
    held = evidence[evidence.seat.eq("request-continued")]
    if (len(held) != result["continued on requests"] or not held.supported.eq(1).all()
            or held[["stationId", "recordId"]].duplicated().any()):
        raise ValueError(f"{run} has a repeated or unsupported extension")
    if held.empty:
        raise ValueError(f"{run} has no request continuations")
    extra = evidence[evidence.seat.notna() & evidence.seatWithoutRequests.isna()]
    displaced = evidence[evidence.seat.isna() & evidence.seatWithoutRequests.notna()]
    chart = read(run, "records", ["week", "recordId", "currentPosition"])
    chart = chart[chart.currentPosition.between(1, 100)]
    titles = extra.groupby("recordId").week.min()
    after = chart[chart.week.ge(chart.recordId.map(titles))]
    debuts = chart.groupby("recordId").week.min()
    source = read(run, "song-material", ["recordId", "songSource"]).set_index("recordId").songSource
    next_week = trial_follow_up_after_hold(run, held)
    result.update({
        "next meetings with observable response": len(evidence),
        "trial audiences with enough requests": evidence.supported.sum(),
        "extra holds on identical meeting inputs": len(extra),
        "other name trials displaced on identical inputs": len(displaced),
        "unique titles with extra holds": extra.recordId.nunique(),
        "extra holds for records sourced as recent hit covers": extra.recordId.map(source).eq("CoverRecentHit").sum(),
        "those titles debuting on or after the hold": debuts.ge(titles.reindex(debuts.index)).sum(),
        "those titles charting on or after the hold": after.recordId.nunique(),
        "those titles reaching Top 40 on or after the hold": after[after.currentPosition.le(40)].recordId.nunique(),
        "graduated at meeting after request continuation": next_week.source.eq("graduated").sum(),
    })
    for label, group in evidence.groupby(evidence.regionalConversion.gt(evidence.regionalConversion.median())):
        band = "above median conversion" if label else "at or below median conversion"
        result[f"{band}: meetings"] = len(group)
        result[f"{band}: enough requests"] = group.supported.sum()
    return result


def trial_follow_up_after_hold(run, held):
    keys = ["week", "stationId", "recordId"]
    following = held[keys].copy()
    following.week += 1
    seats = read(run, "gatekeeper-seats", keys + ["source"])
    return following.merge(seats, on=keys, how="left", validate="one_to_one")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="f4-listener-v1")
    parser.add_argument("--control-tag", default="f4-isolation-v2")
    parser.add_argument("--seeds", nargs="+", type=int, default=[1001, 2002])
    args = parser.parse_args()
    for arm, tag in (("radio", args.control_tag), ("requests", args.tag)):
        rows, station = {}, {}
        for seed in args.seeds:
            run = f"{tag}-{arm}-{seed}"
            rows[seed] = metrics(run, detailed=True)
            station[seed] = retention(run, treatment=arm == "requests")
        per_seed = pd.DataFrame(rows)
        station_table = pd.DataFrame(station)
        sums = station_table.sum(axis=1)
        print(f"\n{arm}\n{per_seed.round(3).to_string()}")
        print(f"\nStation follow-up\n{station_table.to_string()}")
        pooled = per_seed.sum(axis=1)
        pooled_rates = rates(pooled)
        for rank in (40, 10):
            pooled_rates[f"2-3 prior Top {rank} %"] = 100 * pooled[f"2-3 prior Top {rank}"] / pooled["2-3 prior releases"]
        print(f"\nPooled rates\n{pooled_rates.round(2).to_string()}")
        print(f"Pooled station retention %  {100 * sums['kept at next meeting'] / sums['name trials with a following meeting']:.2f}")


if __name__ == "__main__":
    main()
