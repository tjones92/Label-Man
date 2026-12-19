"""Audit funded sessions, individual paid takes and first-contract access."""
import argparse

import pandas as pd

from promotion30_debut import measure
from promotion30_expiry import validate_run
from promotion30_meeting import LOGS, source
from promotion30_protected import opening_cohort

REVIEWS = {"approve", "recut", "shelve"}
ISSUES = {"issued-through-existing-finance-and-catalogue", "issued-delayed-lp"}


def check_resume(original, resumed, checkpoint):
    for suffix in ["p30-development", "p30-clock", "weeks", "p30-slate", "p30-roster",
                   "p30-resources", "single-launch-quality", "artist-population-events"]:
        x, y = source(original, suffix), source(resumed, suffix)
        if suffix == "single-launch-quality":
            # The audit-only lastSingleAuditWeek starts empty after loading. Reconstruct
            # intervals from the actual launches on both sides of the checkpoint.
            prefix = x[x.week.le(checkpoint)]
            y = pd.concat([prefix, y[y.week.gt(checkpoint)]])
            y["weeksSinceLastSingle"] = y.groupby("artistId").week.diff().fillna(-1)
        pd.testing.assert_frame_equal(x[x.week.gt(checkpoint)].reset_index(drop=True),
                                      y[y.week.gt(checkpoint)].reset_index(drop=True),
                                      check_dtype=False, check_exact=True)


def replay(events):
    """One active booking per desk. A new take requires a new allocation."""
    plans, desks, records, slots = {}, {}, set(), set()
    for row in events.itertuples():
        key = row.label, row.artist, row.sequence
        desk = row.label, row.desk
        if row.action == "assigned":
            if key in plans or row.attempt != 0:
                raise ValueError("Duplicate assignment")
            plans[key] = ("waiting", 0, None, None)
            continue
        state, attempt, slot, record = plans[key]
        if row.action == "funded":
            if (state != "waiting" or not row.held > 0 or row.desk < 1 or desk in desks
                    or row.attempt != attempt + 1 or row.attempt > 2 or pd.isna(row.slot)
                    or (row.label, row.slot) in slots):
                raise ValueError("Invalid commitment")
            desks[desk] = key
            slots.add((row.label, row.slot))
            plans[key] = ("funded", row.attempt, row.slot, None)
            continue
        if state == "waiting":
            if row.action not in {"master-deal", "rights-ended", "returned-to-roster"}:
                raise ValueError("Unexpected end of wait")
            del plans[key]
            continue
        if desks[desk] != key or row.slot != slot or row.attempt != attempt:
            raise ValueError("Booking changed owner")
        if row.action in REVIEWS:
            if (state != "funded" or not row.paid > 0 or row.held != 0 or pd.isna(row.record)
                    or row.record in records):
                raise ValueError("Invalid master payment")
            records.add(row.record)
            if row.action == "recut":
                if attempt != 1 or row.purpose == "LpArtist":
                    raise ValueError("Invalid recut")
                del desks[desk]
                plans[key] = ("waiting", attempt, None, None)
            else:
                plans[key] = (row.action, attempt, slot, row.record)
            continue
        if row.action in ISSUES and (state != "approve" or row.record != record):
            raise ValueError("Unapproved issue")
        if row.action == "fulfilled-via-advance":
            if (row.purpose == "LpArtist" or pd.isna(row.advanceIssue) or row.advanceIssue in records
                    or row.held != 0 or state not in {"funded", "approve"}):
                raise ValueError("Invalid advance substitution")
            records.add(row.advanceIssue)
        if (state == "shelve") != (row.action == "development-shelve"):
            raise ValueError("Inconsistent shelving")
        del desks[desk]
        del plans[key]


def check_advances(events, launches, slate):
    linked = events[events.action.eq("fulfilled-via-advance")]
    if linked.empty:
        return
    issued = launches[launches.strategy.eq("AlbumWithPromo")].rename(columns={
        "artistId":"artist", "labelId":"label", "singleId":"advanceIssue"})
    keys = ["week", "artist", "label", "advanceIssue"]
    if not linked.merge(issued[keys], on=keys, how="left", validate="1:1", indicator=True)._merge.eq("both").all():
        raise ValueError("Advance substitution without matching issue")
    # Within a week the event stream preserves review order. A cancelled booking
    # must never return when the remaining entries in the work queue are processed.
    slot = ["label", "artist", "slot"]
    last = slate.drop_duplicates(slot, keep="last")
    closed = last[last.event.eq("Cancelled") & last.reason.eq("fulfilled-via-advance")]
    if not linked.merge(closed[slot + ["week"]], on=slot + ["week"], how="outer",
                        validate="1:1", indicator=True)._merge.eq("both").all():
        raise ValueError("Advance substitution without terminal slate cancellation")


def funnel(acts, events):
    keys = ["artist", "label", "tier", "signed"]
    assigned = events.loc[events.action.eq("assigned"), keys + ["purpose", "desk"]]
    cohort = acts[acts.tier.isin(["Major", "MidTier"])].merge(assigned, on=keys, how="left", validate="1:1")
    if cohort.purpose.isna().any():
        raise ValueError("First signing without a purpose")
    rows = events[events.week.sub(events.signed).between(0, 51)]
    for name, actions in [("funded", {"funded"}), ("recorded", REVIEWS), ("approved", {"approve"}),
                          ("recut", {"recut"}), ("shelved", {"shelve"}), ("issuedPlan", ISSUES),
                          ("viaAdvance", {"fulfilled-via-advance"})]:
        hit = rows[rows.action.isin(actions)]
        cohort[name] = cohort.artist.isin(hit.artist)
    cohort["released"] = cohort["first"].lt(52)
    cohort["lastAction"] = cohort.artist.map(rows.groupby("artist").action.last())
    cohort["spent"] = cohort.artist.map(rows[rows.action.isin(REVIEWS)].groupby("artist").paid.sum()).fillna(0)
    cohort["fundingDelay"] = cohort.artist.map(rows[rows.action.eq("funded")].groupby("artist").week.min()) - cohort.signed
    return cohort


def displaced_singles(run, events):
    """Only single meetings expose the ordinary winner. Follow each first loss at the same label."""
    slate = source(run, "p30-slate")
    keys = ["label", "slot", "week"]
    choices = slate.loc[slate.reason.eq("funded-first-session"), keys + ["artist"]]
    bids = events[events.action.eq("funded") & events.purpose.ne("LpArtist")]
    audit = choices.merge(bids, on=keys + ["artist"], how="outer", indicator=True, validate="1:1")
    if not audit._merge.eq("both").all():
        raise ValueError("Single choice and funding do not agree")
    original = slate.loc[slate.reason.eq("displaced-by-session"), keys + ["artist"]]
    losses = original.merge(bids[keys + ["artist","tier"]].rename(columns={"artist":"newcomer"}),
                            on=keys, how="left", validate="1:1")
    if losses.newcomer.isna().any():
        raise ValueError("Unpaired displacement")
    losses["firstLoss"] = ~losses.artist.duplicated()
    losses["observed"] = 105 - losses.week
    singles = source(run, "single-launch-quality", ["labelId","artistId","week"]).rename(
        columns={"labelId":"label", "artistId":"artist", "week":"released"})
    after = losses.merge(singles, on=["artist","label"])
    after["gap"] = after.released - after.week
    return losses.join(after[after.gap.gt(0)].groupby(keys).gap.min(), on=keys)


def compare(arm, controls):
    old = pd.read_csv(LOGS / f"{controls}-summary.csv")
    results, funnels, openings, losses = [], [], [], []
    previous = pd.read_csv(LOGS / f"{controls}-opening.csv")
    for seed in (1001, 2002):
        run = f"{arm}-requests-{seed}"
        for control in old.arm.unique():
            validate_run(f"{control}-requests-{seed}")
        results.extend(measure(arm, seed))
        events = source(run, "p30-development")
        replay(events)
        check_advances(events, source(run, "single-launch-quality"), source(run, "p30-slate"))
        losses.append(displaced_singles(run, events).assign(seed=seed))
        acts = pd.read_csv(LOGS / f"{run}-first-year.csv")
        cohort = funnel(acts, events)
        funnels.append(cohort)
        opening = opening_cohort(run)
        for _, group in previous[previous.seed.eq(seed)].groupby("arm"):
            pd.testing.assert_frame_equal(group[["artist","label"]].reset_index(drop=True),
                                          opening[["artist","label"]])
        openings.append(opening.assign(arm=arm, seed=seed))
    tables = {"summary": pd.concat([old, pd.DataFrame(results)]), "plans": pd.concat(funnels),
              "losses": pd.concat(losses),
              "opening": pd.concat([previous, *openings])}
    for suffix, frame in tables.items():
        frame.to_csv(LOGS / f"{arm}-{suffix}.csv", index=False)
    print(tables["plans"].groupby(["tier","purpose"]).agg(
        signed=("artist","size"), **{c:(c,"sum") for c in
        ("funded","recorded","approved","recut","shelved","issuedPlan","viaAdvance","released")}).to_string())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arm", default="p30f-development")
    parser.add_argument("--controls", default="p30e-protected")
    args = parser.parse_args()
    compare(args.arm, args.controls)
