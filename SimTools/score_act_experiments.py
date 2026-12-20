"""Score 105-week p55 comparisons. Pass completed run names, excluding the .log suffix."""
import argparse
import re
from pathlib import Path

import numpy as np
import pandas as pd

from audit_artist_songwriting import GROUPS, OUTSIDE, OWN, REUSED, TEEN_GENRES
from fan_attachment_screen import read
from score_followup_airplay_live import SIMLOGS, chart_history, cleared_sales, third_hit_outcomes


def third_hit_detail(run, chart, history):
    """One row per eligible artist. Follow-up opportunities end at the same date as the fourth-hit test."""
    launches = read(run, "single-launch-attribution", [
        "week", "artistId", "artistName", "singleId", "quality", "effectiveRecognition",
        "initialAwareness", "launchCampaignImpact"])
    rows = []
    for act, weeks in history.items():
        if len(weeks) < 3 or not 2 <= weeks[2] <= 79:
            continue
        third = int(weeks[2])
        batch = launches[launches.artistId.eq(act) & launches.week.between(third + 1, third + 26)]
        positions = chart[chart.rec.isin(batch.singleId) & chart.week.le(third + 26)]
        fourth = len(weeks) >= 4 and third < weeks[3] <= third + 26
        names = launches.loc[launches.artistId.eq(act), "artistName"]
        rows.append(dict(run=run, act=act, name=names.iloc[0] if len(names) else None,
                         third=third, fourth=int(fourth), singles=len(batch), delay=batch.week.min()-third,
                         peak=positions.position.min(), quality=batch.quality.mean(),
                         recognition=batch.effectiveRecognition.mean(), awareness=batch.initialAwareness.mean(),
                         push=batch.launchCampaignImpact.mean()))
    return pd.DataFrame(rows)


def score(run, details):
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8-sig")
    seed = int(run.split("-")[-1])
    if (f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log
            or f"SIMULATION_SEED_APPLIED seed={seed} " not in log
            or "PROMOTION_VISITS scope=all reference=False targeting=Recent" not in log
            or (SIMLOGS / f"{run}-errors.log").stat().st_size):
        raise ValueError(f"Check run settings or logs for {run}")
    checks = ["inventoryViolationCount", "allocationViolationCount", "reconciliationDelta", "settlementDelta"]
    settlement = read(run, "market-clearing-weekly", ["week", "regionId", *checks])
    if (len(settlement) != 735 or settlement.duplicated(["week", "regionId"]).any()
            or not settlement[checks].eq(0).all().all()):
        raise ValueError(f"Settlement failure in {run}")
    chart, outcomes, history = chart_history(run)
    detail = third_hit_detail(run, chart, history)
    details.append(detail)
    if len(chart) != 10600 or chart.duplicated(["week", "position"]).any():
        raise ValueError(f"Incomplete Hot 100 in {run}")
    issues = read(run, "single-launch-quality", ["week", "singleId", "artistId"]).rename(
        columns={"singleId": "recordId", "week": "launchWeek"})
    if issues.recordId.duplicated().any():
        raise ValueError(f"Duplicate launch in {run}")
    issues["prior"] = [np.searchsorted(history.get(a, []), w) for a, w in zip(issues.artistId, issues.launchWeek)]
    late = issues[issues.launchWeek.between(53, 79) & issues.prior.between(2, 3)].copy()
    windows = chart.merge(late, left_on="rec", right_on="recordId", validate="m:1")
    windows = windows[(windows.week - windows.launchWeek).between(0, 25)]
    late["hit"] = late.recordId.isin(windows[windows.position <= 40].rec)
    late["units"] = late.recordId.map(cleared_sales(run, late, 26))
    stats = dict(run=run, seed=seed, **third_hit_outcomes(outcomes, issues, 105, 26),
                 launches=len(late), converted=late.hit.sum(), sales_records=late.units.count(),
                 median_sales=late.units.median())
    if (len(detail) != stats["third_hit_acts"] or detail.fourth.sum() != stats["fourth_top40"]
            or detail.singles.gt(0).sum() != stats["issued_followup"]):
        raise ValueError(f"Third-hit attribution disagrees with launch history in {run}")

    hits = outcomes[outcomes.top40]
    observed = read(run, "records", ["recordId", "week", "labelId", "currentPosition"])
    # Reproduce the p55 IN cut, excluding the opening snapshot and week-one stock.
    first_seen = observed.groupby("recordId").week.min()
    launched = outcomes[outcomes.rec.isin(first_seen[first_seen > 1].index)]
    new = launched[launched.prior == 0]
    tiers = read(run, "label-directory", ["labelId", "initialTier"]).set_index("labelId").initialTier
    labels = observed[observed.currentPosition.between(1, 40)].drop_duplicates("recordId").set_index("recordId").labelId
    hit_tiers = hits.rec.map(labels).map(tiers)
    accounts = read(run, "company-monthly", ["pretaxEarnings", "inventoryWriteOffs"])
    stats.update(charted=len(outcomes), t40=len(hits), new_entries=len(new), new_hits=new.top40.sum(),
                 major_hits=hit_tiers.eq("Major").sum(), unknown_tier=hit_tiers.isna().sum(),
                 chart_units=read(run, "weeks", ["totalChartUnits"]).totalChartUnits.sum(),
                 pretax=accounts.pretaxEarnings.sum(), writeoffs=accounts.inventoryWriteOffs.sum())
    for tag, cohort in [("all", hits), ("in", launched[launched.top40])]:
        counts = cohort.groupby("act").size()
        for k in range(2, 7):
            stats[f"{tag}{k}"] = counts.ge(k).sum()

    # Use known artist types only, following audit_artist_songwriting's source priority.
    types = read(run, "lineup-credits", ["artistId", "type"]).set_index("artistId").type.to_dict()
    events = read(run, "artist-population-events", ["artistId", "artistType"]).drop_duplicates("artistId")
    types.update(events.set_index("artistId").artistType.to_dict())
    for line in log.splitlines():
        if line.startswith("OPENING_CAREER artist="):
            fields = dict(re.findall(r"(\w+)=(\S+)", line))
            types[fields["artist"]] = fields["type"]
    identity = read(run, "artist-project-identity", ["recordId", "formationPrimaryGenre", "format"])
    identity = identity[identity.format.eq("Single")].drop_duplicates().set_index("recordId")
    material = read(run, "song-material", ["recordId", "songSource", "compositionHook"]).set_index("recordId")
    launches = issues.join(material, on="recordId", validate="1:1").join(identity, on="recordId", validate="1:1")
    launches["type"] = launches.artistId.map(types)
    launches["own"] = launches.songSource.isin(OWN)
    launches["hit"] = launches.recordId.isin(hits.rec)
    launches["ten"] = launches.recordId.isin(outcomes[outcomes.top10].rec)
    stats.update(untyped=launches.type.isna().sum(), missing_source=launches.songSource.isna().sum(),
                 issued=len(launches), missing_genre=launches.formationPrimaryGenre.isna().sum())
    youth = launches[launches.type.isin(GROUPS) & launches.formationPrimaryGenre.isin(TEEN_GENRES)]
    repeat = youth[youth.ten].groupby("artistId").size()
    stats.update(youth_total_hits=youth.hit.sum(), youth_tens=youth.ten.sum(), tens=launches.ten.sum(),
                 youth_ten_acts=len(repeat), youth_repeat=repeat.ge(2).sum(),
                 unknown_tens=launches[launches.type.isna()].ten.sum())
    reviews = read(run, "programme-projects", ["artistId", "action", "routineRead"])
    reviews = reviews[reviews.artistId.map(types).eq("VocalGroup")]
    stats.update(reviews=len(reviews), holds=reviews.action.eq("hold-for-stronger-material").sum(),
                 routine=reviews.routineRead.mean())
    solos = launches[launches.type.isin(["SoloMale", "SoloFemale"]) & launches.formationPrimaryGenre.isin(TEEN_GENRES)]
    for name, group in [("vocal", launches[launches.type.eq("VocalGroup")]), ("youth", youth), ("solo", solos)]:
        # Through week 79 for an equal opportunity to reach the Top 40 within 26 weeks.
        g = group[group.launchWeek.between(1, 79) & group.songSource.notna()]
        professional = g[g.songSource.isin(OUTSIDE)]
        outside = professional[professional.prior.gt(0)]
        charted = chart.merge(g, left_on="rec", right_on="recordId")
        peaks = charted[(charted.week - charted.launchWeek).between(0, 25)].groupby("rec").position.min()
        converted = peaks[peaks.le(40)].index
        stats.update({f"{name}_n": len(g), f"{name}_own": g.own.sum(),
                      f"{name}_own_hook": g.loc[g.own, "compositionHook"].mean(),
                      f"{name}_pro": len(professional), f"{name}_pro_hook": professional.compositionHook.mean(),
                      f"{name}_reused": g.songSource.isin(REUSED).sum(),
                      f"{name}_charted": len(peaks), f"{name}_ten": peaks.le(10).sum(),
                      f"{name}_outside": len(outside), f"{name}_outside_hits": outside.recordId.isin(converted).sum(),
                      f"{name}_hits": g.recordId.isin(converted).sum()})
    return stats


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    details = []
    result = pd.DataFrame([score(run, details) for run in args.runs])
    if args.output:
        result.to_csv(args.output, index=False)
        pd.concat(details).to_csv(args.output.with_name(args.output.stem + "-acts.csv"), index=False)
    print(result.to_string(index=False))
