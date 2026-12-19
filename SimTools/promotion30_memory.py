"""Replay the local alternatives at each development scheduling meeting."""
import argparse

import numpy as np
import pandas as pd

from promotion30_development import compare, LOGS, source, replay, check_advances
from promotion30_meeting import CHECKS

KEY = ["week", "label", "slot"]


def decisions(rows):
    """Remove one signal at a time while keeping this meeting and its bids fixed."""
    r = rows.sort_values(KEY + ["rank"]).reset_index(drop=True)
    group = r.groupby(KEY, sort=False)
    if not group.selected.sum().eq(1).all() or not group.cumcount().add(1).eq(r["rank"]).all():
        raise ValueError("Missing winner or invalid ordinary ranking")
    oldest = group.wait.transform("max")
    due = group.due.transform("first")
    lp = r.format.eq("Album")
    r["total"] = r.score + (r.commitment + r.hits + r.retention + r.buzz - r.get("rightsRisk", 0)).where(~lp, 0)
    allowed = (r.wait.eq(oldest) | (r.wait.lt(0) & ~lp)) & ~due | (due & r["rank"].eq(1))
    result = r[r.selected].copy().set_index(KEY)
    result["oldest"] = group.wait.max()
    result["dueLeader"] = group.due.first()
    result["ordinary"] = group.artist.first()
    result["bidCount"] = r[r.wait.ge(0)].groupby(KEY).size().reindex(result.index, fill_value=0)
    result["priorBid"] = r[r.wait.ge(0)].groupby(KEY).artist.first()
    flexible = ~lp & ~due & r.get("secondPass", False)
    if not (allowed | flexible)[r.selected].all():
        raise ValueError("Ineligible choice or younger plan jumped the queue")
    terms = ["full", "hits", "retention", "commitment", "buzz", "ageOrder"]
    if flexible.any():
        terms.append("secondPass")
    for term in terms:
        valid = allowed
        if term == "ageOrder":
            valid = (~due & (~lp | r.wait.ge(0) | oldest.lt(0))) | (due & r["rank"].eq(1))
        score = r.total if term in {"full","ageOrder","secondPass"} else r.total - r[term].where(~lp, 0)
        alternative = r.assign(test=score.where(valid, -np.inf))
        if term not in {"ageOrder", "secondPass"} and flexible.any():
            first = alternative.loc[alternative.groupby(KEY).test.idxmax()].set_index(KEY)
            first_wait = r.set_index(KEY).index.map(first.wait)
            first_score = r.set_index(KEY).index.map(first.test)
            retry = flexible & (first_wait < 0) & r.wait.ge(0) & r.wait.lt(oldest) & score.gt(first_score)
            alternative.loc[retry, "test"] = score[retry]
        best = alternative.loc[alternative.groupby(KEY).test.idxmax()].set_index(KEY)
        if term == "full":
            if (best.test - result.total).abs().gt(.00001).any() or (best.artist.ne(result.artist) & best.test.eq(result.total)).any():
                raise ValueError("Choice did not maximize eligible score")
        else:
            result["without_" + term] = best.artist
    return result.reset_index()


def check_run(run):
    """Verify one uninterrupted run, including short trials without a full-year cohort."""
    clock = source(run, "p30-clock")
    weeks = list(range(1, len(clock) + 1))
    if not weeks or clock.week.tolist() != weeks or not clock.programmeWeek.eq(clock.week).all():
        raise ValueError("Incomplete programme clock")
    regional = source(run, "market-clearing-weekly", ["week", "regionId", *CHECKS])
    if (regional.duplicated(["week","regionId"]).any() or not regional[CHECKS].eq(0).all().all()
            or regional.groupby("week").size().to_dict() != dict.fromkeys(weeks, 7)):
        raise ValueError("Regional reconciliation failed")
    plans = source(run, "p30-development")
    replay(plans)
    check_advances(plans, source(run, "single-launch-quality"), source(run, "p30-slate"))
    meetings = decisions(source(run, "p30-memory"))
    singles = meetings[meetings.format.eq("Single")]
    print(run, "weeks", len(weeks), "regional closes", len(regional), "single decisions", len(singles),
          "via advance", plans.action.eq("fulfilled-via-advance").sum())
    if "without_secondPass" in singles:
        print("second pass changes", singles.artist.ne(singles.without_secondPass).sum())
    if "termWeek" in singles:
        print("at or beyond term", (singles.termWeek.gt(0) & singles.intended.ge(singles.termWeek)).sum(),
              "selected with rights risk", singles.rightsRisk.gt(0).sum())


def delivery(run):
    """Follow single slots through a complete expiry window, including work that failed."""
    slate = source(run, "p30-slate")
    roster = source(run, "p30-roster", ["week","artist","label","expires"])
    supply = source(run, "p30-resources", ["week","label","tier","room"])
    choice = slate[slate.event.eq("chosen") & slate.intended.le(97)].copy()
    choice = choice.merge(supply, on=["week","label"], validate="m:1")
    choice = choice[choice.tier.isin(["Major","MidTier"])]
    choice = choice.merge(roster, on=["week","label","artist"], how="left", validate="m:1")
    choice["termRisk"] = choice.expires.gt(0) & choice.intended.ge(choice.expires)
    choice["noRoomNow"] = choice.room.le(0)
    keys = ["label","slot","artist"]
    recorded = slate[slate.reason.eq("master-recorded-and-production-paid")].groupby(keys).week.min()
    choice["masterWeek"] = pd.MultiIndex.from_frame(choice[keys]).map(recorded)
    issues = slate[slate.event.eq("Issued")].set_index(keys).week
    choice["issueWeek"] = pd.MultiIndex.from_frame(choice[keys]).map(issues)
    choice["issued"] = choice.issueWeek.notna()
    for col, condition in {
        "rights": slate.reason.eq("rights-or-artist-unavailable"),
        "congestion": slate.reason.eq("promotion-congestion"),
        "material": slate.reason.isin(["hold-for-stronger-material","await-material-delivery"]),
        "capacity": slate.reason.eq("preparation-capacity-unavailable")
    }.items():
        choice[col] = pd.MultiIndex.from_frame(choice[keys]).isin(pd.MultiIndex.from_frame(slate.loc[condition,keys]))
    return choice


def buzz_outcomes(run, results):
    # Identify the runner-up under the same meeting without the newcomer buzz term.
    # Follow both artists in the actual world, with complete windows indicated separately.
    changes = results[results.without_buzz.ne(results.artist)].copy()
    if changes.empty:
        return changes
    slots = source(run, "p30-slate")
    picks = slots[slots.event.eq("chosen")]
    launches = source(run, "single-launch-quality", ["week","labelId","artistId"]).rename(
        columns={"artistId":"artist", "labelId":"label"})
    issued = slots[slots.event.eq("Issued")].set_index(["label","slot","artist"]).week
    changes["slotIssue"] = changes.set_index(["label","slot","artist"]).index.map(issued)
    changes["observed"] = 105 - changes.week
    for role in ["artist","without_buzz"]:
        for col, stream in [("Pick", picks), ("Single", launches)]:
            dates = stream.groupby(["label","artist"]).week.agg(list).to_dict()
            changes[role + col] = [min((w for w in dates.get((label, artist), []) if w > week), default=None)
                                   for label, artist, week in zip(changes.label, changes[role], changes.week)]
    return changes


def compare_memory(arm):
    frames, delivery_frames, changes = [], [], []
    for seed in [1001, 2002]:
        run = f"{arm}-requests-{seed}"
        results = decisions(source(run, "p30-memory"))
        changes.append(buzz_outcomes(run, results).assign(seed=seed))
        delivery_frames.append(delivery(run).assign(seed=seed))
        plans = source(run, "p30-development")
        keys = KEY + ["artist"]
        actual = results[results.wait.ge(0)][keys]
        funded = plans[plans.action.eq("funded")][keys]
        # The plan retains its signing tier. Memory is active only at current majors and mid-tiers.
        matched = actual.merge(funded, on=keys, how="outer", indicator=True, validate="1:1")
        outside = matched[matched._merge.eq("right_only")].merge(
            source(run, "p30-resources", ["week","label","tier"]), on=["week","label"], how="left", validate="m:1")
        if matched._merge.eq("left_only").any() or not outside.tier.isin(["Independent","Small","Boutique"]).all():
            raise ValueError("Plan winner and booked session disagree")
        print(seed, "bookings after moving outside the tested tiers", len(outside))
        # A same-week terminal review may happen before or after another planning pass.
        # Use strictly earlier decisions for the overlap count.
        singles = plans[plans.purpose.isin(["ImmediateSingle","DevelopingPerformer"])]
        duration = singles.groupby(["artist","label"]).agg(signed=("signed","first"), end=("week","last"),
                                                           action=("action","last"))
        duration.loc[duration.action.isin(["assigned","funded","recut","approve"]), "end"] = 106
        results = results.join(duration, on=["artist","label"])
        results["parallelLP"] = results.format.eq("Album") & results.week.ge(results.signed) & results.week.lt(results.end)
        frames.append(results.assign(seed=seed))
    table = pd.concat(frames)
    pd.concat(changes).to_csv(LOGS / f"{arm}-buzz.csv", index=False)
    pd.concat(delivery_frames).to_csv(LOGS / f"{arm}-delivery.csv", index=False)
    table.to_csv(LOGS / f"{arm}-decisions.csv", index=False)
    for (tier, fmt), x in table.groupby(["tier", "format"]):
        print(tier, fmt, len(x), "parallel LPs", x.parallelLP.sum(), "contests", x.bidCount.gt(1).sum(),
              "incumbent wins vs bids", (x.wait.lt(0) & x.bidCount.gt(0) & ~x.dueLeader).sum())
        print({c: int(x[c].ne(x.artist).sum()) for c in table if c.startswith("without_")})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arm", default="p30g-memory")
    parser.add_argument("--controls", default="p30f-development")
    parser.add_argument("--check-run", help="Check a single run without computing first-year outcomes")
    args = parser.parse_args()
    if args.check_run:
        check_run(args.check_run)
    else:
        compare_memory(args.arm)
        compare(args.arm, args.controls)
