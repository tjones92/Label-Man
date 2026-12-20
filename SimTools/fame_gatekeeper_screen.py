"""Compare F4 isolation arms against the archived 4% F3 and bundled F4 anchors."""
import argparse
import re

import pandas as pd

from fan_attachment_screen import SIMLOGS, cover_counts, read, score


def known_hit_versions(run, records, hit_songs, material):
    charted = records.groupby(["recordId", "artistId"]).agg(
        debut=("week", "min"), peak=("currentPosition", "min")).reset_index()
    charted = charted[charted.debut.gt(1)].merge(material[["recordId", "songId"]], on="recordId")
    # Preserve the archived scorer's choice of first version, including tied debut weeks.
    originals = charted.sort_values("debut").groupby("songId").head(1)
    eligible = originals[originals.peak.le(40) & originals.debut.le(charted.debut.max() - 52)].copy()
    if len(eligible) != hit_songs:
        raise ValueError(f"{run} has {len(eligible)} first-hit songs, expected {hit_songs}")
    top40 = records[records.currentPosition <= 40].groupby("recordId").week.min()
    material["debut"] = material.recordId.map(records.groupby("recordId").week.min())
    eligible["top40"] = eligible.recordId.map(top40)
    candidates = eligible[["songId", "artistId", "debut", "top40"]].rename(columns={"top40": "top40_original"}).merge(
        material, on="songId", suffixes=("_original", ""))
    # Keep the published repeat window, and require the original to be a known hit at issue.
    candidates = candidates[candidates.artistId.ne(candidates.artistId_original)
                            & candidates.week.gt(candidates.top40_original)
                            & candidates.week.le(candidates.debut_original + 52)]
    return candidates


def issue_and_seat_counts(run, records, hit_songs, launches):
    seats = read(run, "gatekeeper-seats")
    material = read(run, "song-material", ["week", "recordId", "artistId", "songId", "isCover"])
    if material.recordId.duplicated().any():
        raise ValueError(f"{run} has duplicate composition rows")
    issued = read(run, "single-launch-quality", ["singleId"])
    missing = issued[~issued.singleId.isin(material[material.songId.notna()].recordId)]
    if not missing.empty:
        raise ValueError(f"{run} is missing composition IDs for {len(missing)} logged single launches")

    candidates = known_hit_versions(run, records, hit_songs, material)
    charted_candidates = candidates[candidates.debut.le(candidates.debut_original + 52)]
    trials = seats[seats.source.eq("name-trial")]
    with (SIMLOGS / f"{run}.log").open(encoding="utf-8") as log:
        totals = re.search(r"FAME_GATEKEEPERS nameTrials=(\d+) orderRegions=(\d+)", log.read())
    reported_trials, order_regions = map(int, totals.groups()) if totals else (0, 0)
    if reported_trials != len(trials):
        raise ValueError(f"{run} has {len(trials)} name seats, expected {reported_trials}")
    hit_cover_seats = seats[seats.recordId.isin(candidates.recordId)]
    hit_cover_trials = hit_cover_seats[hit_cover_seats.source.eq("name-trial")]
    demand = read(run, "single-demand-stages", ["recordId", "age", "weekStartStock", "clearedUnits"])
    cover_launch = (demand[demand.age.eq(1) & demand.recordId.isin(candidates.recordId)]
                    .groupby("recordId")[["weekStartStock", "clearedUnits"]].sum())
    prior = launches.set_index("rec").priors
    trial_bands = trials.recordId.map(prior).value_counts()
    return {
        "launches with composition audited": len(issued),
        "covers in launch window": material[material.recordId.isin(launches.rec)].isCover.sum(),
        "eligible recent hit songs": hit_songs,
        "recent hit versions issued": len(candidates),
        "recent hit versions median opening stock": cover_launch.weekStartStock.median(),
        "recent hit versions median opening sales": cover_launch.clearedUnits.median(),
        "recent hit versions with seats": hit_cover_seats.recordId.nunique(),
        "recent hit versions charted": len(charted_candidates),
        "recent hit versions trialed": hit_cover_trials.recordId.nunique(),
        "recent hit versions trialed and charted": charted_candidates.recordId.isin(hit_cover_trials.recordId).sum(),
        "discounted recent hit seats": hit_cover_seats.sameSongMultiplier.lt(1).sum(),
        "discounted recent hit name seats": hit_cover_trials.sameSongMultiplier.lt(1).sum(),
        "name seats": len(trials),
        "opening orders scaled": order_regions,
        **{f"name seats at priors {band}, weeks 53–93": trial_bands.get(band, 0) for band in ("0", "1", "2-3", "4+")},
    }


def metrics(run, detailed=False):
    launches, guards = score(run, 53, 12)
    records = read(run, "records", ["week", "recordId", "artistId", "weeksSinceRelease", "currentPosition"])
    records = records[records.currentPosition.between(1, 100)]
    regular = launches[launches.priors.eq("2-3")]
    week1 = regular.rec.isin(records[records.weeksSinceRelease.eq(1)].recordId)
    week2 = regular.rec.isin(records[records.weeksSinceRelease.eq(2)].recordId)
    hit_songs, repeats, top40_repeats = cover_counts(run)
    detail = issue_and_seat_counts(run, records, hit_songs, launches) if detailed else {}
    return {
        "2-3 prior releases": len(regular), "chart at age 1": week1.sum(),
        "chart ages 1 and 2": (week1 & week2).sum(),
        "first chart after age 1": (regular.peak.notna() & ~week1).sum(),
        "2-3 prior charted": regular.peak.notna().sum(), "2-3 prior Top 40": regular.peak.le(40).sum(),
        "2-3 prior Top 10": regular.peak.le(10).sum(),
        "2-3 prior median chart weeks": regular.weeks.median(),
        "Top 40 songs": hit_songs, "songs charted twice": repeats, "songs reached Top 40 twice": top40_repeats,
        **guards, **detail,
    }


def rates(row):
    return pd.Series({
        "2-3 prior chart %": 100 * row["2-3 prior charted"] / row["2-3 prior releases"],
        "week 1 chart %": 100 * row["chart at age 1"] / row["2-3 prior releases"],
        "week 2 retention %": 100 * row["chart ages 1 and 2"] / max(1, row["chart at age 1"]),
        "repeat chart %": 100 * row["songs charted twice"] / row["Top 40 songs"],
        "repeat Top 40 %": 100 * row["songs reached Top 40 twice"] / row["Top 40 songs"],
    })


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="f4-isolation-v2")
    parser.add_argument("--anchor-tag", default="f4-gatekeepers-v1")
    parser.add_argument("--detail-anchor-seeds", nargs="*", type=int, default=[])
    parser.add_argument("--arms", nargs="+", default=["attachment", "retire", "radio", "orders", "gatekeepers"])
    parser.add_argument("--seeds", nargs="+", type=int, default=[1001, 2002])
    args = parser.parse_args()
    for arm in args.arms:
        anchor = arm in ("attachment", "gatekeepers")
        tag = args.anchor_tag if anchor else args.tag
        table = pd.DataFrame({seed: metrics(f"{tag}-{arm}-{seed}", detailed=not anchor) for seed in args.seeds})
        if not anchor:
            if not table.loc["name seats"].gt(0).eq(arm == "radio").all():
                raise ValueError(f"{arm} name-trial activity does not match its configuration")
            if not table.loc["opening orders scaled"].gt(0).eq(arm == "orders").all():
                raise ValueError(f"{arm} opening-order activity does not match its configuration")
        counts = table.sum(axis=1, min_count=1)
        print(f"\n{arm}\n{table.round(3).to_string()}")
        print(f"\nPooled rates\n{rates(counts).round(2).to_string()}")
        if anchor and args.detail_anchor_seeds:
            details = {}
            for seed in args.detail_anchor_seeds:
                original = table[seed]
                replayed = pd.Series(metrics(f"{args.tag}-{arm}-{seed}", detailed=True))
                pd.testing.assert_series_equal(original, replayed[original.index], check_names=False)
                details[seed] = replayed.drop(original.index)
            print(f"\nMatched anchor replay telemetry\n{pd.DataFrame(details).round(3).to_string()}")


if __name__ == "__main__":
    main()
