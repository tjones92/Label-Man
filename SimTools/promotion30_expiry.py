"""First-signing access and the isolated Promotion 30 expiry screen."""
import argparse
import numpy as np
import pandas as pd
from promotion30_meeting import LOGS, CHECKS, source, analyze


def access(run, verbose=True):
    events = source(run, "artist-population-events")
    cohort = events.loc[events.eventType.eq("signing") & events.week.between(1, 80),
                        ["artistId", "labelId", "labelTier", "week"]].rename(
        columns=dict(artistId="artist", labelId="label", labelTier="tier", week="signed"))
    cohort = cohort.set_index("artist")
    if not cohort.index.is_unique:
        raise ValueError("Duplicate first signing")
    keys = ["artist", "label"]

    def since(frame):
        rows = frame.merge(cohort.reset_index(), on=keys, validate="m:1")
        rows["elapsed"] = rows.week - rows.signed
        return rows[rows.elapsed.ge(0)]

    launches = source(run, "single-launch-quality", ["artistId", "labelId", "week"])
    singles = since(launches.rename(columns=dict(artistId="artist", labelId="label")))
    projects = source(run, "album-projects")
    albums = projects[projects.terminalState.eq("Released")].merge(
        source(run, "album-composition", ["artistId", "recordId", "week"]).drop_duplicates(),
        left_on="albumRecordId", right_on="recordId", validate="1:1", how="left")
    if albums.artistId.isna().any() or not albums.week.eq(albums.dropWeek).all():
        raise ValueError("Album artist or release date mismatch")
    lps = since(albums.rename(columns=dict(artistId="artist", currentLabelId="label")))
    slots = source(run, "p30-slate")
    clock = source(run, "p30-clock").set_index("programmeWeek").week
    slots["week"] = slots.week.map(clock)
    reviews = since(slots)
    window = reviews[reviews.elapsed.lt(26)]
    roster = source(run, "p30-roster")
    closes = since(roster)
    result = cohort.copy()
    for name, rows in [("single", singles), ("lp", lps)]:
        result[name] = rows.groupby("artist").elapsed.min()
    for event in ["chosen", "passed", "Ready", "Postponed", "Cancelled"]:
        result[event] = window[window.event.eq(event)].groupby("artist").size().reindex(result.index, fill_value=0)
    result["closes"] = closes[closes.elapsed.lt(26)].groupby("artist").size()
    choices = window[window.event.eq("chosen")]
    result["firstIntended"] = (choices.intended.map(clock).fillna(106) - choices.signed).groupby(choices.artist).min()
    year = reviews[reviews.elapsed.lt(52)]
    result["chosen52"] = result.index.isin(year.loc[year.event.eq("chosen"), "artist"])
    result["closes52"] = closes[closes.elapsed.lt(52)].groupby("artist").size()
    for reason in ["promotion-congestion", "hold-for-stronger-material", "insufficient-unreserved-cash",
                   "preparation-material-economics-or-funding", "window-expired"]:
        result[reason] = result.index.isin(window.loc[window.reason.eq(reason), "artist"])
    result["stage"] = np.select([result.single.lt(26), result.chosen.gt(0), result.passed.gt(0)],
                                ["issued", "chosen", "passed"], default="unscored")
    result.to_csv(LOGS / f"{run}-access.csv")
    if not verbose:
        return
    resources = source(run, "programme-resources")
    winners = slots[slots.event.eq("chosen")].merge(roster, on=keys + ["week"], how="left", validate="m:1")
    for tier in ["Major", "MidTier", "Independent"]:
        group = result[result.tier.eq(tier)]
        idle = group[group.stage.ne("issued")]
        selected = idle[idle.stage.eq("chosen")]
        passed = idle[idle.stage.eq("passed")]
        r = resources[resources.tier.eq(tier)]
        wins = winners.merge(r[["week", "labelId"]].rename(columns={"labelId":"label"}), on=["week","label"])
        full = group[group.signed.le(54)]
        neither = full[~full.single.lt(52) & ~full.lp.lt(52)]
        print(run, tier, dict(total=len(group), idle=len(idle), lpOnly=idle.lp.lt(26).sum(),
              full=idle.closes.eq(26).sum(), passed=len(passed), medianLoss=passed.passed.median(),
              selected=len(selected), late=selected.firstIntended.ge(26).sum(), ready=selected.Ready.gt(0).sum(),
              postponed=selected.Postponed.gt(0).sum(), halfYearNoSingle=full.single.lt(26).eq(False).sum(),
              yearCohort=len(full), yearNoSingle=(~full.single.lt(52)).sum(),
              yearNeither=len(neither), yearNoChoice=(~neither.chosen52).sum(),
              yearStillHere=neither.closes52.eq(52).sum(),
              lpSlotsPer26=round(26*r.albumWeeklyRate.sum()/r.rosterActs.sum(), 2),
              slotsPer26=round(26*r.singleWeeklyRate.sum()/r.rosterActs.sum(), 2),
              wins=len(wins), priorHits=wins.hits.gt(0).sum(), priorIssues=wins.releases.gt(0).sum()))
        print(selected.loc[:, "promotion-congestion":"window-expired"].sum().to_dict(), flush=True)


def validate_run(run):
    log = (LOGS / f"{run}.log").read_text(encoding="utf-8")
    if (f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log.splitlines()
            or (LOGS / f"{run}-errors.log").stat().st_size):
        raise ValueError(f"Incomplete audit {run}")
    regional = source(run, "market-clearing-weekly", ["week", "regionId", *CHECKS])
    if (regional.duplicated(["week", "regionId"]).any() or not regional[CHECKS].eq(0).all().all()
            or regional.groupby("week").size().to_dict() != dict.fromkeys(range(1,106), 7)):
        raise ValueError(f"Regional reconciliation failed for {run}")


def screen(run, treatment):
    validate_run(run)
    age4 = LOGS / f"{run}-p30-age4.csv"
    if not age4.exists():
        analyze(run, 105)
    early = pd.read_csv(age4)
    result = dict(run=run, cohort=len(early), hits=early.hit.sum(), wide6=early.tested6.ge(4).sum(),
                  singles=len(source(run, "single-launch-quality")),
                  launchMarketing=source(run, "release-campaign-costs").marketingCost.sum(),
                  followUp=source(run, "record-campaigns").spend.sum(),
                  marketUnits=source(run, "weeks").totalMarketUnits.sum(), extraWeeks=0, addedPush=0.)
    if treatment:
        e = source(run, "p30-expiry")
        if (e.empty or e.duplicated(["record", "booking"]).any() or
                not (e.programmeWeek - e.booking).eq(4).all() or
                not np.allclose(e.addedPush, .5 * e.lastIntensity * e.ageFactor)):
            raise ValueError("Invalid residual")
        result.update(extraWeeks=e.addedPush.gt(0).sum(), addedPush=e.addedPush.sum())
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", default="p30a-meeting")
    parser.add_argument("--expiry", default="p30b-expiry")
    args = parser.parse_args()
    rows = []
    for seed in (1001, 2002):
        base, trial = [f"{arm}-requests-{seed}" for arm in (args.baseline, args.expiry)]
        for stream in ["weeks", "p30-clock"]:
            pd.testing.assert_frame_equal(source(base, stream).head(4), source(trial, stream).head(4))
        rows.extend([screen(base, False), screen(trial, True)])
        access(base)
    summary = pd.DataFrame(rows)
    summary.to_csv(LOGS / f"{args.expiry}-summary.csv", index=False)
    print(summary.to_string(index=False))
