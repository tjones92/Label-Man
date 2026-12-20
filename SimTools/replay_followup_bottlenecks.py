"""Trace Top 10 climbs and reprice dealer evidence on completed, unchanged runs."""

import argparse
from collections import defaultdict
from pathlib import Path

import numpy as np
import pandas as pd

from fame_scorer import SIMLOGS, entries
from fan_attachment_screen import read


CHART_COLUMNS = ["week", "recordId", "artistId", "title", "currentPosition", "weeksSinceRelease",
                 "coveredRegionCount", "unitsThisWeek", "chartPoints", "unsampledChartPoints",
                 "surveySample", "radioHeat", "radioPanelShare"]
DEMAND_COLUMNS = ["week", "recordId", "region", "age", "weekStartStock", "rawDemand", "serviceableDemand",
                  "clearedUnits", "potentialAudience", "baselineAwareness", "awareBuyers", "chartSignal",
                  "momentumSignal", "afterContactAwareness", "listenerPanel", "intrinsicConversionRate"]


def demand_chunks(run):
    path = SIMLOGS / f"{run}-single-demand-stages.csv.gz"
    return pd.read_csv(path, usecols=DEMAND_COLUMNS, chunksize=125_000)


def chart_cohort(run):
    chart = read(run, "records", CHART_COLUMNS).rename(
        columns={"recordId": "rec", "artistId": "act", "currentPosition": "position"})
    chart = chart[chart.position.between(1, 100)].copy()
    live = chart[chart.week.gt(0)]
    if (live.unsampledChartPoints - live.unitsThisWeek).min() < -1:
        raise ValueError(f"{run}: national units are inconsistent with the archived score")
    error = (live.unsampledChartPoints * live.surveySample - live.chartPoints).abs().max()
    if error > 2:
        raise ValueError(f"{run}: sampled points do not reproduce after CSV rounding ({error})")
    chart["salesPoints"] = chart.unitsThisWeek * chart.surveySample
    chart["airplayPoints"] = (chart.unsampledChartPoints - chart.unitsThisWeek) * chart.surveySample
    cutoff = chart[chart.position.eq(10)].set_index("week").chartPoints
    chart["number10Points"] = chart.week.map(cutoff)
    chart["margin"] = chart.chartPoints - chart.number10Points
    history = entries(chart[["rec", "act", "week", "position"]])
    # Compare entrants with a complete twelve-week calendar window after their first Top 40.
    entrants = history[~history.first_week & history.t40_week.le(chart.week.max() - 12)].copy()
    winners = chart[chart.position.le(10)].groupby("rec").week.min()
    entrants["crossWeek"] = entrants.rec.map(winners).where(lambda w: w.le(entrants.t40_week + 12))
    observation = chart.merge(entrants[["rec", "t40_week"]], on="rec")
    observation = observation[observation.week.between(observation.t40_week, observation.t40_week + 12)]
    peaks = observation.sort_values(["position", "week"]).drop_duplicates("rec").set_index("rec").week
    entrants["traceEnd"] = entrants.rec.map(peaks)
    at_entry = chart[["rec", "week", "position", "weeksSinceRelease", "coveredRegionCount"]].rename(
        columns={"week": "t40_week", "position": "entryRank"})
    entrants = entrants.merge(at_entry, on=["rec", "t40_week"], validate="one_to_one")
    return chart, history, entrants, error


def match_entrants(entrants):
    matches = []
    compare = entrants[entrants.entryRank.gt(10)]
    for band in ("1", "2-3"):
        available = compare[compare.band.eq("0")].copy()
        for case in compare[compare.band.eq(band)].sort_values(["t40_week", "rec"]).itertuples():
            candidates = available[available.weeksSinceRelease.eq(case.weeksSinceRelease)
                                   & available.coveredRegionCount.eq(case.coveredRegionCount)].copy()
            candidates["rankGap"] = (candidates.entryRank - case.entryRank).abs()
            candidates["weekGap"] = (candidates.t40_week - case.t40_week).abs()
            candidates = candidates[candidates.rankGap.le(2) & candidates.weekGap.le(13)]
            if candidates.empty:
                continue
            best = candidates.sort_values(["rankGap", "weekGap", "rec"]).iloc[0]
            available = available.drop(best.name)
            matches.append(dict(band=band, case=case.rec, control=best.rec, caseWeek=case.t40_week,
                                 controlWeek=best.t40_week, caseRank=case.entryRank, controlRank=best.entryRank,
                                 age=case.weeksSinceRelease, coverage=case.coveredRegionCount,
                                 caseCrossed=int(pd.notna(case.crossWeek)), controlCrossed=int(pd.notna(best.crossWeek))))
    return pd.DataFrame(matches)


def discovery_screen(regional):
    """Recover the effective reporter signal from the archived odds, then remove its rotation term."""
    base = regional.baselineAwareness
    observed = regional.awareBuyers / regional.potentialAudience.where(regional.potentialAudience.gt(0))
    chart_momentum = regional.chartSignal * regional.momentumSignal
    # demand-stage radioSignal contains national heat, while the live path can substitute the reporter signal.
    odds_ratio = observed * (1 - base) / (base * (1 - observed)).where(base.gt(0) & observed.lt(1))
    reporter = odds_ratio.pow(3) / chart_momentum
    after = regional.afterContactAwareness
    valid = (regional.observedLaunch & regional.age.between(1, 14) & base.between(.005, .995)
             & observed.between(.005, .995) & reporter.between(.749, 1.251) & after.ge(observed - .000002)
             & (regional.listenerPanel.gt(0) | reporter.sub(.75).abs().le(.001)))
    neutral_odds = (.75 * chart_momentum).pow(1 / 3)
    without_reporter = base * neutral_odds / (1 - base + base * neutral_odds)
    # Keep the archived opportunity to contact a still-unaware buyer, including peer contact.
    still_unaware = ((1 - after) / (1 - observed)).clip(0, 1)
    loss = ((observed - without_reporter) * still_unaware).clip(lower=0).where(valid)
    regional["discoveryScreenRows"] = valid.astype(int)
    regional["awareAfterContact"] = after.mul(regional.potentialAudience).where(valid)
    regional["overlapAwareLoss"] = loss * regional.potentialAudience
    regional["contactStageIntent"] = regional.awareAfterContact * regional.intrinsicConversionRate
    regional["overlapIntentLoss"] = regional.overlapAwareLoss * regional.intrinsicConversionRate
    return regional


def stock_scale(history, reader_week, earliest_age):
    if history is None:
        return 1.0
    observed, stock, sold = history
    age = reader_week - observed
    if not earliest_age <= age <= 52:
        return 1.0
    excess = (sold - .20 * stock) / (stock + 1000)
    return 1 + min(.25, max(0, excess)) * .5 ** (age / 26)


def dealer_replay(openings, evidence):
    """Estimate opening stock sensitivity on the archived no-order inventory."""
    def settle(history, row):
        week, stock, units = history.get((row.artistId, row.region), (row.week, 0, 0))
        if week != row.week:
            stock = units = 0
        history[row.artistId, row.region] = (row.week, stock + row.weekStartStock, units + row.clearedUnits)

    opening_history, completed_history = {}, {}
    completed = iter(evidence.sort_values("week").itertuples())
    pending = next(completed, None)
    output = []
    for launch in openings.sort_values(["week", "recordId", "region"]).itertuples():
        while pending is not None and pending.week < launch.week:
            if pending.age == 1:
                settle(opening_history, pending)
            settle(completed_history, pending)
            pending = next(completed, None)
        key = launch.artistId, launch.region
        reader_week = launch.week - 1
        opening = opening_history.get(key)
        latest = completed_history.get(key)
        legacy = stock_scale(opening, reader_week, 1)
        clock = stock_scale(opening, reader_week, 0)
        later = stock_scale(latest, reader_week, 0)
        stock = launch.weekStartStock
        legacy_stock, clock_stock, later_stock = (round(stock * scale) for scale in (legacy, clock, later))
        # A raw shortfall is only stock-consistent if the shelf actually served the archived stock.
        # If serviceable demand exceeds cleared sales, the purse was already binding as well.
        opening_intent = round(launch.rawDemand)
        unmet = max(0, opening_intent - stock)
        stock_bound = 0 < stock <= launch.serviceableDemand
        no_observed_rationing = stock_bound and launch.clearedUnits >= launch.serviceableDemand
        output.append(dict(recordId=launch.recordId, artistId=launch.artistId, week=launch.week,
                           region=launch.region, priors=launch.priors, priorOpeningWeek=opening[0] if opening else None,
                           latestCompletedWeek=latest[0] if latest else None,
                           priorOpeningStock=opening[1] if opening else None, priorOpeningSold=opening[2] if opening else None,
                           latestStock=latest[1] if latest else None, latestSold=latest[2] if latest else None,
                           stock=stock, rawIntent=launch.rawDemand, serviceable=launch.serviceableDemand, cleared=launch.clearedUnits,
                           legacyScale=legacy, clockScale=clock, completedScale=later,
                           legacyOrder=legacy_stock, correctedClockOrder=clock_stock, completedOrder=later_stock,
                           clockExtra=clock_stock - legacy_stock, laterExtra=later_stock - clock_stock,
                           extraVsLegacy=later_stock - legacy_stock,
                           stockShortfall=unmet if stock_bound else 0,
                           possibleExtraServed=min(max(0, later_stock - max(stock, legacy_stock)),
                                                   max(0, opening_intent - max(stock, legacy_stock))) if stock_bound else 0,
                           observedNoRationing=no_observed_rationing))
    return pd.DataFrame(output)


def score(run, destination):
    chart, history, entrants, error = chart_cohort(run)
    matches = match_entrants(entrants)
    windows = entrants[["rec", "band", "entryRank", "t40_week", "crossWeek", "traceEnd"]]
    trace = chart.merge(windows, on="rec")
    trace = trace[trace.week.between(trace.t40_week - 1, trace.traceEnd)].sort_values(["rec", "week"]).copy()
    launches = read(run, "single-launch-quality", ["singleId", "artistId", "week"]).rename(columns={"singleId": "recordId"})
    hits = {key: np.sort(group.t40_week.dropna().to_numpy()) for key, group in history.groupby("act")}
    launches["priors"] = [np.searchsorted(hits.get(a, []), w, side="left") for a, w in zip(launches.artistId, launches.week)]
    launch_evidence, trace_evidence = [], []
    trace_keys = trace[["rec", "week"]].rename(columns={"rec": "recordId"})
    for chunk in demand_chunks(run):
        selected = chunk.merge(trace_keys, on=["recordId", "week"], validate="many_to_one").copy()
        selected["observedLaunch"] = selected.recordId.isin(launches.recordId)
        trace_evidence.append(discovery_screen(selected))
        launch_evidence.append(chunk[chunk.age.between(1, 6)].merge(
            launches[["recordId", "artistId", "priors"]], on="recordId", validate="many_to_one"))
    regional = pd.concat(trace_evidence, ignore_index=True)
    sales = pd.concat(launch_evidence, ignore_index=True)
    opening = sales[sales.age.eq(1)].copy()
    archived_week = launches.set_index("recordId").week
    if not opening.week.eq(opening.recordId.map(archived_week)).all():
        raise ValueError(f"{run}: opening demand and launch weeks do not align")
    orders = dealer_replay(opening, sales[sales.weekStartStock.gt(0)])

    columns = ["weekStartStock", "rawDemand", "serviceableDemand", "clearedUnits", "discoveryScreenRows",
               "awareAfterContact", "overlapAwareLoss", "contactStageIntent", "overlapIntentLoss"]
    retail = regional.groupby(["recordId", "week"])[columns].sum(min_count=1).reset_index()
    trace = trace.merge(retail, left_on=["rec", "week"], right_on=["recordId", "week"], how="left")
    drivers = ["salesPoints", "airplayPoints", "number10Points", "margin", "weekStartStock", "serviceableDemand",
               "clearedUnits", "radioHeat", "radioPanelShare"]
    previous = trace[["rec", "week"] + drivers].copy()
    previous["week"] += 1
    previous = previous.rename(columns={key: "prior_" + key for key in drivers})
    trace = trace.merge(previous, on=["rec", "week"], how="left", validate="one_to_one")
    for key in drivers:
        trace["change_" + key] = trace[key] - trace["prior_" + key]
    trace["relativeWeek"] = trace.week - trace.crossWeek
    trace["overlapIntentShare"] = trace.overlapIntentLoss / trace.contactStageIntent.where(trace.contactStageIntent.gt(0))
    for name, frame in [("trace", trace), ("matches", matches), ("dealer", orders)]:
        frame.to_csv(destination / f"{run}-{name}.csv.gz", index=False)

    print(run, "entrants", len(entrants), "matches", len(matches), "max score reconstruction error", round(error, 3))
    print(matches.groupby("band")[["caseCrossed", "controlCrossed"]].agg(["count", "sum"]).to_string())
    climbs = trace[trace.entryRank.gt(10) & trace.relativeWeek.between(-1, 0)].copy()
    climbs["cutoffRelief"] = -climbs.change_number10Points
    print(climbs.groupby(["band", "relativeWeek"])[
        ["change_salesPoints", "change_airplayPoints", "cutoffRelief", "change_margin", "overlapIntentShare"]].median().round(4).to_string())
    followups = orders[orders.priors.gt(0)]
    for label, frame in (("all", orders), ("follow-ups", followups)):
        print(label, "launch regions", len(frame), "clock changes", frame.clockExtra.ne(0).sum(),
              "completed changes vs clock", frame.laterExtra.ne(0).sum(),
              "raises vs legacy", frame.extraVsLegacy.gt(0).sum(),
              "lowers vs legacy", frame.extraVsLegacy.lt(0).sum(),
              "positive copies vs legacy", frame.extraVsLegacy.clip(lower=0).sum(),
              "regions with possible extra served", frame.possibleExtraServed.gt(0).sum(),
              "extra served ceiling", frame.possibleExtraServed.sum(),
              "ceiling with no observed rationing", frame.loc[frame.observedNoRationing, "possibleExtraServed"].sum())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    parser.add_argument("--output-dir", required=True, type=Path)
    args = parser.parse_args()
    args.output_dir.mkdir(parents=True, exist_ok=True)
    for run_name in args.runs:
        score(run_name, args.output_dir)
