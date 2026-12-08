"""Score the live follow-up airplay experiment from its completed audit files."""

import argparse
from pathlib import Path

import numpy as np
import pandas as pd

from fame_scorer import SIMLOGS, band, entries
from fan_attachment_screen import cover_counts, read


def chart_history(run):
    records = read(run, "records", ["week", "recordId", "artistId", "currentPosition"])
    chart = records.loc[records.currentPosition.between(1, 100)].rename(
        columns={"recordId": "rec", "artistId": "act", "currentPosition": "position"})
    outcomes = entries(chart)
    histories = {act: np.sort(group.t40_week.dropna().to_numpy())
                 for act, group in outcomes.groupby("act")}
    return chart, outcomes, histories


def station_evidence(run, end_week):
    keys = ["week", "stationId", "recordId"]
    seats = read(run, "gatekeeper-seats", keys + ["age", "source"])
    if seats.duplicated(keys).any() or seats.week.nunique() != end_week:
        raise ValueError(f"{run} has duplicated seats or missing playlist weeks")
    seats = seats.sort_values("week")
    retained = seats[keys + ["source"]].rename(columns={"source": "nextSource"})
    retained["week"] -= 1
    first = seats.drop_duplicates(["stationId", "recordId"])
    early = first[first.age.between(1, 2) & first.week.lt(end_week)]
    early = early.merge(retained, on=keys, how="left", validate="one_to_one")
    requests = read(run, "listener-requests", keys + ["supported", "regionalConversion", "seat"])
    requests["week"] -= 1
    early = early.merge(requests, on=keys, how="left", validate="one_to_one")
    if not early.loc[early.supported.notna(), "nextSource"].fillna("").eq(
            early.loc[early.supported.notna(), "seat"].fillna("")).all():
        raise ValueError(f"{run} request evidence disagrees with the following station meeting")
    return early


def station_counts(first):
    names = first[first.source.eq("name-trial")]
    return dict(releases_with_first_play=first.recordId.nunique(), first_plays=len(first),
                retained_first_plays=int(first.nextSource.notna().sum()), name_trials=len(names),
                retained_name_trials=int(names.nextSource.notna().sum()),
                request_observations=int(names.supported.notna().sum()),
                request_support=int(names.supported.eq(1).sum()),
                request_continuations=int(names.nextSource.eq("request-continued").sum()),
                graduations=int(names.nextSource.eq("graduated").sum()))


def cleared_sales(run, launches, followup_weeks):
    if not (path := SIMLOGS / f"{run}-single-demand-stages.csv.gz").exists():
        path = SIMLOGS / f"{run}-single-demand-stages.csv"
    columns = ["week", "recordId", "age", "clearedUnits"]
    totals = []
    for chunk in pd.read_csv(path, usecols=columns, chunksize=100_000):
        selected = chunk[chunk.age.between(1, followup_weeks)]
        selected = selected.merge(launches[["recordId", "launchWeek"]], on="recordId")
        selected = selected[selected.week.between(selected.launchWeek, selected.launchWeek + followup_weeks - 1)]
        if not selected.empty:
            totals.append(selected.groupby("recordId").clearedUnits.sum())
    if not totals:
        raise ValueError(f"{run} has no cleared sales in the launch cohort")
    return pd.concat(totals).groupby(level=0).sum()


def third_hit_outcomes(outcomes, launches, end_week, followup_weeks):
    totals = dict(third_hit_acts=0, issued_followup=0, new_hot100_debut=0, fourth_top40=0)
    for act, charted in outcomes.groupby("act"):
        top40s = charted.t40_week.dropna().sort_values()
        if len(top40s) < 3:
            continue
        third_hit = top40s.iloc[2]
        if not 2 <= third_hit <= end_week - followup_weeks:
            continue
        end = third_hit + followup_weeks
        totals["third_hit_acts"] += 1
        totals["issued_followup"] += bool(launches.loc[launches.artistId.eq(act), "launchWeek"].between(third_hit + 1, end).any())
        totals["new_hot100_debut"] += bool(charted.debut_week.between(third_hit + 1, end).any())
        totals["fourth_top40"] += len(top40s) >= 4 and third_hit < top40s.iloc[3] <= end
    return totals


def score(run, start_week, followup_weeks):
    weeks = read(run, "weeks", ["week", "totalMarketUnits"])
    end_week = int(weeks.week.max())
    if f"CHART_AUDIT_COMPLETE run={run} weeks={end_week}" not in (SIMLOGS / f"{run}.log").read_text(encoding="utf-8"):
        raise ValueError(f"{run} has no completion marker matching its weekly data")
    chart, outcomes, histories = chart_history(run)
    all_launches = read(run, "single-launch-quality", ["week", "singleId", "artistId"]).rename(
        columns={"week": "launchWeek", "singleId": "recordId"})
    if all_launches.recordId.duplicated().any():
        raise ValueError(f"{run} has duplicate release IDs")
    launches = all_launches[all_launches.launchWeek.between(start_week, end_week - followup_weeks)].copy()
    launches["priors"] = [band(np.searchsorted(histories.get(artist, []), week, side="left"))
                          for artist, week in zip(launches.artistId, launches.launchWeek)]
    windows = chart.merge(launches[["recordId", "launchWeek"]], left_on="rec", right_on="recordId")
    windows = windows[windows.week.between(windows.launchWeek, windows.launchWeek + followup_weeks - 1)]
    launches["peak"] = launches.recordId.map(windows.groupby("rec").position.min())
    launches["sales"] = launches.recordId.map(cleared_sales(run, launches, followup_weeks))
    market_early = station_evidence(run, end_week)
    early = market_early.merge(launches[["recordId", "priors"]], on="recordId", validate="many_to_one")
    rows = []
    for priors in ("0", "1", "2-3", "4+"):
        cohort = launches[launches.priors.eq(priors)]
        first = early[early.priors.eq(priors)]
        rows.append(dict(run=run, priors=priors, releases=len(cohort), hot100=int(cohort.peak.notna().sum()),
                         top40=int(cohort.peak.le(40).sum()), top10=int(cohort.peak.le(10).sum()),
                         median_cleared_sales=cohort.sales.median(), releases_with_sales_rows=int(cohort.sales.notna().sum()),
                         **station_counts(first)))
    songs, repeats, top40_repeats = cover_counts(run)
    market = dict(run=run, weeks=end_week, market_units=int(weeks.totalMarketUnits.sum()),
                  hit_songs=songs, repeat_charting=repeats, repeat_top40=top40_repeats,
                  **third_hit_outcomes(outcomes, all_launches, end_week, followup_weeks),
                  **station_counts(market_early))
    return rows, market


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    parser.add_argument("--first-week", type=int, default=53)
    parser.add_argument("--followup-weeks", type=int, default=26)
    parser.add_argument("--output-prefix", required=True, type=Path)
    args = parser.parse_args()
    cohort_rows, market_rows = [], []
    for run in args.runs:
        cohorts, market = score(run, args.first_week, args.followup_weeks)
        cohort_rows.extend(cohorts)
        market_rows.append(market)
    cohorts = pd.DataFrame(cohort_rows)
    market = pd.DataFrame(market_rows)
    cohorts.to_csv(f"{args.output_prefix}-cohorts.csv", index=False)
    market.to_csv(f"{args.output_prefix}-market.csv", index=False)
    print(cohorts[cohorts.priors.eq("2-3")].to_string(index=False))
    print(market.to_string(index=False))


if __name__ == "__main__":
    main()
