"""Read-only Promotion 30 replay. Run after RunPromotion30.ps1 for both arms.

Decision inputs are whitelisted at read time. No random draws or simulator calls.
All prices and response assumptions below are screening scenarios, not fitted effects.
"""
import argparse
import gzip
import hashlib
import re
from pathlib import Path

import numpy as np
import pandas as pd

LOGS = Path(__file__).resolve().parents[1] / "SimLogs"
MARKET = ["record", "region"]
OWNER = ["label", "artist", "sequence"]
TERM = OWNER + ["netStart", "expires"]
CLOSE = ["week", "label"]
KEY = CLOSE + MARKET
VISIT_COST, UNIT_MARGIN, PRESS, SHIPPING = 15., .20, .14, 5.
VISIT_LIFT = .10
CHECKS = ["inventoryViolationCount", "allocationViolationCount", "reconciliationDelta", "settlementDelta"]


def source(run, name, cols=None):
    return pd.read_csv(LOGS / f"{run}-{name}.csv.gz", usecols=cols, low_memory=False)


def digest(path):
    with gzip.open(path, "rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def check_resume(full, resumed, after):
    """Require the same remaining weeks and reports, allowing row reordering."""
    for name in ["weeks", "records", "label-finance", "p30-clock", "p30-roster", "p30-slate",
                 "p30-resources", "p30-field", "single-demand-stages"]:
        before = source(full, name)
        tail = source(resumed, name)
        # ChartAuditRunner publishes the loaded opening chart as week zero
        # before advancing the first actual continuation week.
        if name == "records":
            tail = tail[tail.week.ne(0)]
        expected = before[before.week.gt(after)]
        if expected.empty or tail.empty:
            raise ValueError(f"Missing continuation data for {name}")
        def canonical(d):
            return d.sort_values(list(d.columns)).reset_index(drop=True)
        pd.testing.assert_frame_equal(canonical(expected), canonical(tail), check_dtype=False,
                                      check_exact=True, obj=name)
    print(resumed, "matched uninterrupted weeks after", after)


def verify(control, run, weeks):
    for name in [control, run]:
        log = (LOGS / f"{name}.log").read_text(encoding="utf-8")
        if (f"CHART_AUDIT_COMPLETE run={name} weeks={weeks}" not in log.splitlines()
                or "FANDOM_ARM circle" not in log or (LOGS / f"{name}-errors.log").stat().st_size):
            raise ValueError(f"Incomplete or failed audit: {name}")
    names = ["p30-clock", "weeks", "records", "label-finance", "market-clearing-weekly",
             "record-campaigns", "programme-resources", "artist-population-events",
             "roster-lifecycle", "single-launch-quality", "contract-expiry",
             "retirement", "release-campaign-costs", "programme-material-search",
             "single-demand-stages", "label-sales-weekly", "album-chart"]
    for name in names:
        hashes = [digest(LOGS / f"{r}-{name}.csv.gz") for r in [control, run]]
        if hashes[0] != hashes[1]:
            raise ValueError(f"{run}: logging changed {name}")
    clock = source(run, "p30-clock")
    if clock.week.tolist() != list(range(1, weeks + 1)):
        raise ValueError("Missing weekly witness")
    market = source(run, "market-clearing-weekly", ["week", "regionId", *CHECKS])
    if (len(market) != weeks * 7 or market.duplicated(["week", "regionId"]).any()
            or not market[CHECKS].eq(0).all().all()):
        raise ValueError("Market reconciliation failed")
    print(run, len(names), "identical audit streams,", len(market), "clean regional closes", flush=True)


def reports(run):
    fields = source(run, "p30-field", lambda c: c != "panel")
    if fields.duplicated(["week", *MARKET]).any():
        raise ValueError("Duplicate field report")
    # Reporter play as of the preceding playlist. The optional linear-rotation
    # scratch field is not populated by #30. Never substitute zero after age 26.
    panel = source(run, "single-demand-stages", ["week", "recordId", "region", "listenerPanel",
                                                    "weekStartStock"]).rename(
        columns={"recordId": "record", "listenerPanel": "play"})
    fields = fields.merge(panel, on=["week", *MARKET], how="left", validate="1:1")
    fields.loc[fields.awaiting.eq(1) | fields.covered.isna(), "play"] = np.nan
    launches = source(run, "single-launch-quality", ["singleId", "genre", "week", "labelId"])
    # Genre is fixed at issue. Never look up opening titles via eventual charts.
    launch = launches.set_index("singleId")
    known = fields.week.ge(fields.record.map(launch.week))
    fields["genre"] = fields.record.map(launch.genre).where(known)
    fields["issueLabel"] = fields.record.map(launch.labelId).where(known)
    clock = source(run, "p30-clock", ["week", "chartWeek", "programmeWeek"])
    fields = fields.merge(clock, on="week", validate="m:1")
    fields["booked"] = (fields.programmeWeek - fields.booking).between(0, 3) & fields.share.gt(0)
    fields["expiring"] = fields.booked & (fields.programmeWeek - fields.booking).eq(3)
    fields["observed"] = fields.covered.notna() & fields.awaiting.eq(0)
    fields["stocked"] = fields.observed & fields.weekStartStock.gt(0)
    fields["sellout"] = fields.stocked & fields.preRestock.eq(0)
    return fields


def propose(f):
    """One local alternative per issue/market, including explicit zero-cost passes."""
    f = f.sort_values(KEY).copy()
    # A transfer interrupts the former owner's private sales history.
    by = f.groupby(MARKET, sort=False)
    same = by.label.shift().eq(f.label) & by.week.diff().eq(1)
    for col in ["sold", "play", "stocked", "shipped", "preRestock"]:
        f[col + "1ago"] = by[col].shift().where(same)
        f[col + "2ago"] = by[col + "1ago"].shift().where(same)
    # Use only known sales from stocked reports. A sellout is a lower bound.
    prior = f.stocked1ago.eq(True) & f.stocked2ago.eq(True)
    usable = prior & f.stocked
    volume = (f.sold + f.sold1ago + f.sold2ago) / 3
    rising = usable & f.sold.gt(f.sold1ago) & f.sold.gt(f.sold2ago)
    f["velocity"] = volume.where(usable)
    f["forecast"] = np.minimum(4 * f.velocity, f.stock + f.inTransit)
    # Format plausibility proxy: another issue of this genre is actually
    # heard here, or the station panel has already sampled this issue.
    sample = f.groupby(["week", "region", "genre"], sort=False).play.transform("max")
    f["formatEvidence"] = sample.gt(0) | f.play.gt(0)
    f["growing"] = rising & f.play.gt(0)
    f["otherGrowing"] = f.groupby(CLOSE + ["record"]).growing.transform("sum") - f.growing.astype(int)
    thin = f.stock.lt(volume) & f.inTransit.eq(0)
    short = thin & (f.sellout | f.preRestock1ago.eq(0)) & f.sold.gt(0)
    # 'requested' is automated logistics telemetry, never a dealer order
    # or an input to the estimates. Ignore uncovered hypothetical demand.
    playing = f.play.gt(0)
    sampled = f.play1ago.gt(0) & f.play2ago.gt(0)
    fade = sampled & f.play.lt(f.play1ago) & f.play1ago.le(f.play2ago)
    weak = (sampled & f.sold.lt(f.sold1ago) & f.sold1ago.lt(f.sold2ago)
            & f.preRestock.gt(0) & f.preRestock1ago.gt(0) & f.preRestock2ago.gt(0))
    f["action"] = np.select([
        f.awaiting.eq(1), ~f.observed | f.weekStartStock.isna(), ~f.stocked, ~prior, f.inTransit.gt(0), short,
        thin, f.play.isna() | f.play1ago.isna() | f.play2ago.isna(), weak,
        ~f.formatEvidence, ~playing & rising & f.otherGrowing.gt(0),
        ~playing & rising, playing & fade & rising, playing & rising],
        ["awaiting-arrival", "unknown", "no-stock", "build-history", "in-transit", "replenish",
         "monitor-stock", "no-panel", "pause", "no-fit-report", "expand",
         "service", "defend", "self-sustaining"], default="watch")
    visit = f.action.isin(["service", "expand", "defend"])
    supply = f.action.eq("replenish")
    f["visits"] = visit.astype(int)
    f["copies"] = np.ceil((volume - f.stock).clip(lower=0)).where(supply, 0).astype(int)
    f["cost"] = np.where(visit, VISIT_COST, np.where(supply, SHIPPING + PRESS * f.copies, 0))
    # Assume half the one-week shortfall survives automatic replenishment.
    # Pressing already included in margin on sold units, expense only leftover copies.
    f["units"] = np.where(visit, np.minimum(f.forecast * VISIT_LIFT,
                                          (f.stock - f.forecast).clip(lower=0)), .5 * f.copies)
    f["increment"] = (f.units * UNIT_MARGIN - f.cost + PRESS * f.units.where(supply, 0)).round(2)
    f["marginPerCopy"] = UNIT_MARGIN
    f["withWork"] = f.forecast + f.units
    f["zeroLift"] = -f.cost
    f["reviewWeek"] = f.week + 1
    return f


def rank(f, resources):
    """A single marginal choice per label, never a purchase or a new booking."""
    r = resources.copy()
    r["freeCash"] = r.cash - r.holds - r.reserve
    # One marginal visit requires at least 1/10 of an employee-week.
    r["staff"] = r.promoEmployees + r.founder
    x = f.merge(r[CLOSE + ["tier", "freeCash", "room", "staff"]], on=CLOSE,
                how="left", validate="m:1")
    visit = x.visits.gt(0)
    x["reason"] = np.select([
        x.cost.eq(0), x.increment.le(0), x.freeCash.isna() | (visit & (x.room.isna() | x.staff.isna())),
        x.cost.gt(x.freeCash), visit & x.cost.gt(x.room), visit & x.staff.lt(.1)],
        ["no-action", "economics", "unknown-resources", "cash", "bookings", "staff"], default="outbid")
    eligible = x[x.reason.eq("outbid")].sort_values(
        ["increment", "record", "region", "action"], ascending=[False, True, True, True])
    winners = eligible.drop_duplicates(CLOSE)
    x.loc[winners.index, "reason"] = "preferred"
    pick = winners[CLOSE + ["record", "region", "action", "increment"]].rename(
        columns=lambda c: c if c in CLOSE else "best_" + c)
    x = x.merge(pick, how="left", on=CLOSE, validate="m:1")
    # A possible donor, not evidence a visit occurred. Restrict to campaigns
    # still paid next week. Never assume an expired booking frees a rep today.
    donor = x[x.action.eq("self-sustaining") & x.booked & ~x.expiring
              & x.play1ago.gt(0) & x.preRestock.gt(0)
              & x.stock.ge(2 * x.velocity)]
    donor = donor.sort_values(["play", "record", "region"], ascending=[False, True, True])
    donor = donor.drop_duplicates(CLOSE)[CLOSE + MARKET].rename(
        columns={"record": "donorRecord", "region": "donorRegion"})
    return x.merge(donor, how="left", on=CLOSE, validate="m:1")


def responses(x):
    """Point observations, not sums. No response crosses a gap or ownership change."""
    x = x.sort_values(KEY).copy()
    g = x.groupby(MARKET, sort=False)
    boundary = ~(g.week.diff().eq(1) & g.label.shift().eq(x.label))
    x["ownerRun"] = boundary.groupby([x.record, x.region]).cumsum()
    g = x.groupby(MARKET + ["ownerRun"], sort=False)
    for h in [1, 2, 4]:
        for col in ["sold", "play", "stock", "rank", "net"]:
            x[f"{col}After{h}"] = g[col].shift(-h)
        x[f"netChange{h}"] = x.pop(f"netAfter{h}") - x.net
    return x.drop(columns="ownerRun")


def issue_terms(first, roster):
    # Issue can precede departure within the same tick. Require the same
    # label AND signing sequence at the last close, never a later owner.
    link = ["week", *OWNER]
    current = roster[["week", *TERM]]
    previous = current.assign(week=current.week + 1)
    matches = first.merge(current, on=link, how="left", validate="m:1")
    missing = matches.netStart.isna()
    prior = matches.loc[missing, link].merge(previous, on=link, how="left", validate="m:1")
    matches.loc[missing, ["netStart", "expires"]] = prior[["netStart", "expires"]].to_numpy()
    matches["lastClose"] = missing & matches.netStart.notna()
    return matches.set_index("record")


def history(run, x):
    """Link events to end-of-week rosters. Keep unissued artists in the denominator."""
    roster = source(run, "p30-roster").rename(columns={"dealNet": "retiredNet"})
    slots = source(run, "p30-slate")
    clock = source(run, "p30-clock").set_index("programmeWeek").week
    slots["week"] = slots.week.map(clock)
    keys = CLOSE + ["artist"]
    counts = slots.groupby(keys + ["event"]).size().unstack(fill_value=0)
    for col in ["chosen", "passed", "excluded", "Issued", "Ready", "Postponed", "Cancelled", "InPreparation"]:
        if col not in counts:
            counts[col] = 0
    counts["eligible"] = counts.chosen + counts.passed
    postponed = slots[slots.event.eq("Postponed")]
    blockers = postponed.groupby(keys).reason.agg(lambda a: "|".join(sorted(set(a.dropna()))))
    materials = source(run, "programme-material-search", ["week", "slotId", "labelId", "artistId", "state"])
    materials = materials[materials.slotId.str.contains(r"\|Single\|", na=False)].rename(
        columns={"labelId": "label", "artistId": "artist"})
    materials["week"] = materials.week.map(clock)
    material = materials.groupby(keys).state.last()
    roster = roster.join(counts, on=keys).join(blockers.rename("blockers"), on=keys)
    roster[counts.columns] = roster[counts.columns].fillna(0).astype(int)
    roster = roster.join(material.rename("material"), on=keys)
    roster = roster.merge(source(run, "p30-resources")[CLOSE + ["tier"]], on=CLOSE, validate="m:1")
    roster = roster.sort_values(["artist", "week"])
    roster["eligibleWeeks"] = roster.eligible.gt(0).groupby([roster[c] for c in TERM]).cumsum()

    # Fix the original roster term when a new single first appears. Do not
    # backfill an unobserved opening term or allocate a buyer the seller's act.
    first = x[x.age.eq(1)].drop_duplicates("record")[["record", "week", "issueLabel", "artist", "sequence"]]
    first = first.rename(columns={"issueLabel": "label"})
    terms = issue_terms(first, roster)
    x["issueTermStart"] = x.record.map(terms.netStart)
    x["issueTermExpiry"] = x.record.map(terms.expires)
    x["tested"] = x.stocked & x.play.gt(0)
    x["preferred"] = x.reason.eq("preferred")
    log = (LOGS / f"{run}.log").read_text(encoding="utf-8")
    plugs = dict(re.findall(r"^PROMO_PLUG .*?record=(\S+) .*?outcome=(\w+)", log, re.M))
    # Regional evidence is counted by territory. Net and booking occur once per issue.
    titles = x.groupby(["week", "record"], sort=False).agg(
        age=("age", "first"), owner=("label", "first"), rank=("rank", "first"),
        booked=("booked", "first"), net=("net", "first"), units=("sold", "sum"),
        preferred=("preferred", "any"), reports=("play", "count"), stocked=("stocked", "sum"),
        growing=("growing", "sum"), tested=("tested", "sum"), sellouts=("sellout", "sum"),
        awaiting=("awaiting", "sum"))
    titles = titles.reset_index().join(terms[TERM], on="record")
    titles["lastClose"] = titles.record.map(terms.lastClose)
    titles["plug"] = titles.record.map(plugs)
    titles["launch"] = titles.age.eq(1)
    titles["routine"] = titles.launch & titles.plug.isin(["Routine", "HeldPlug"])
    payments = source(run, "record-campaigns").rename(columns={"recordId": "record"})
    pay = payments.groupby(["week", "record"]).spend.sum()
    titles = titles.join(pay.rename("extra"), on=["week", "record"])
    titles["extra"] = titles.extra.fillna(0)
    active = titles[titles.owner.eq(titles.label)]
    roll = active.groupby(["week", *TERM]).agg(
        issues=("launch", "sum"), routine=("routine", "sum"), active=("record", "size"),
        booked=("booked", "sum"), extra=("extra", "sum"), reports=("reports", "sum"),
        stocked=("stocked", "sum"), tested=("tested", "sum"), sellouts=("sellouts", "sum"),
        units=("units", "sum"), preferred=("preferred", "sum"))
    roster = roster.join(roll, on=["week", *TERM])
    roster[roll.columns] = roster[roll.columns].fillna(0)
    roster["issuedToDate"] = roster.groupby(TERM).issues.cumsum()
    leaving = terms[terms.lastClose].copy()
    leaving["week"] -= 1
    roster = roster.join(leaving.groupby(["week", *TERM]).size().rename("exitWeekIssuesNext"),
                         on=["week", *TERM])

    events = source(run, "artist-population-events",
                    ["week", "artistId", "eventType", "dropReason", "contractSequence"]).rename(
        columns={"artistId": "artist", "contractSequence": "sequence"})
    signed = events[events.eventType.isin(["signing", "re-signing"])]
    departures = events[events.eventType.isin(["performance-departure", "drop", "retirement", "disbandment"])].copy()
    departures["exit"] = departures.dropReason.where(departures.eventType.isin(["drop", "performance-departure"]),
                                                     departures.eventType)
    # Exit events have no label. Join by artist and signing sequence, only to
    # the immediately preceding close. Never feed this future column to proposals.
    departures["week"] -= 1
    expiry = source(run, "contract-expiry", ["week", "labelId", "artistId", "outcome"]).rename(
        columns={"labelId": "label", "artistId": "artist"})
    expiry["week"] -= 1
    roster = roster.join(expiry.groupby(keys).outcome.first().rename("optionNext"), on=keys)
    identity = ["week", "artist", "sequence"]
    roster = roster.join(signed.groupby(identity).eventType.first().rename("signed"), on=identity)
    roster = roster.join(departures.groupby(identity).exit.first().rename("exitNext"), on=identity)
    return roster, titles


def summarize(run, x, roster, titles, weeks):
    paid = x[x.cost.gt(0)]
    choice = paid[paid.preferred]
    visits = choice[choice.visits.eq(1)]
    first = visits[visits.play.eq(0) & visits.playAfter2.notna()]
    candidates = paid[(paid.increment > 0) & paid.visits.eq(1)]
    counts = dict(run=run, weeks=weeks, reports=len(x), labelWeeks=len(source(run, "p30-resources")),
                  localOptions=len(paid), positiveVisits=len(candidates), preferred=len(choice),
                  visitPicks=len(visits), stockPicks=len(choice)-len(visits),
                  visitTitles=visits.record.nunique(), followable=len(first), gained=int(first.playAfter2.gt(0).sum()),
                  expiredPicks=int(((visits.programmeWeek - visits.booking) >= 4).sum()),
                  lastWeekPicks=int(visits.expiring.sum()),
                  cutPicks=int(visits.tranches.lt(0).sum()),
                  noDistribution=int(visits.covered.eq(0).sum()))
    paired = candidates[candidates.donorRecord.notna() & candidates.staff.ge(.1)]
    counts["pairedLabelWeeks"] = len(paired.drop_duplicates(CLOSE))
    counts["preferredWithDonor"] = int(visits.donorRecord.notna().sum())
    counts["lastOrExpired"] = int((visits.expiring | (visits.programmeWeek - visits.booking).ge(4)).sum())
    counts["distinctVisitMarkets"] = len(visits.drop_duplicates(MARKET))
    for pct in (5, 10, 20):
        visit = paid[paid.visits.eq(1)]
        extra = np.minimum(visit.forecast * pct / 100, (visit.stock - visit.forecast).clip(lower=0))
        counts[f"positive{pct}"] = int((extra * UNIT_MARGIN - visit.cost).round(2).gt(0).sum())
    for reason in ["cash", "bookings", "staff", "outbid", "unknown-resources"]:
        counts[reason] = int(candidates.reason.eq(reason).sum())
    # All first signings with 26 weeks of observation time, including early exits.
    cohort = roster[roster.signed.eq("signing") & roster.week.le(weeks-25)][TERM + ["week"]]
    observed = roster.merge(cohort.rename(columns={"week": "signedWeek"}), on=TERM, validate="m:1")
    window = observed[(observed.week - observed.signedWeek).between(0, 25)].copy()
    window["issues"] += window.exitWeekIssuesNext.fillna(0).where(window.week < window.signedWeek+25, 0)
    acts = window.groupby(TERM).agg(issues=("issues", "sum"), eligible=("eligible", "sum"),
                                   chosen=("chosen", "sum"), worked=("tested", "sum"),
                                   delayed=("Postponed", "sum"), closes=("week", "size"))
    idle = acts[acts.issues.eq(0)]
    congestion = window.blockers.str.contains("promotion-congestion", na=False)
    ever = congestion.groupby([window[c] for c in TERM]).any()
    counts.update(signings=len(acts), unissued=len(idle), noReview=int(idle.eligible.eq(0).sum()),
                  lostSlots=int((idle.eligible.gt(0) & idle.chosen.eq(0)).sum()),
                  chosenIdle=int(idle.chosen.gt(0).sum()), fullIdle=int(idle.closes.eq(26).sum()),
                  issuedNoTest=int((acts.issues.gt(0) & acts.worked.eq(0)).sum()),
                  idleCongestion=int(ever.reindex(idle.index).sum()))
    delayed = roster[roster.Postponed.gt(0)]
    counts["delayedActWeeks"] = len(delayed)
    for tag, reason in [("promo", "promotion-congestion"), ("money", "insufficient-unreserved-cash"),
                        ("material", "hold-for-stronger-material")]:
        counts[tag] = int(delayed.blockers.str.contains(reason, na=False).sum())

    # At age four, restrict to the prior-hit launch cohort. Count titles once.
    chart = source(run, "records", ["week", "artistId", "recordId", "currentPosition"])
    hits = chart[chart.currentPosition.between(1, 40)].sort_values("week").drop_duplicates("recordId")
    prior = hits.groupby("artistId").week.apply(list)
    early = titles[titles.age.eq(4) & titles.week.between(5, weeks-23)].copy()
    early["prior"] = [np.searchsorted(prior.get(a, []), w-3) for a, w in zip(early.artist, early.week)]
    early["firstHit"] = early.record.map(hits.set_index("recordId").week)
    early = early[early.prior.ge(2) & ~early.firstHit.le(early.week)]
    early["hit"] = early.firstHit.le(early.week+22)
    options = x[x.age.eq(4) & x.visits.eq(1) & x.increment.gt(0)]
    early["proposal"] = early.record.isin(options.record)
    early["picked"] = early.record.isin(options[options.preferred].record)
    early["broad"] = early.tested.ge(4)
    early["regional"] = early.growing.ge(3)
    early["narrowStock"] = early.stocked.lt(4)
    for group in ["proposal", "picked", "broad", "regional", "narrowStock"]:
        counts[group+"4"] = int(early[group].sum())
        counts[group+"Hits4"] = int((early[group] & early.hit).sum())
    counts.update(early=len(early), earlyHits=int(early.hit.sum()))
    # Avoid survival bias: keep a separate missing flag for records without
    # an age-six close. A stock count requires a start-of-week observation.
    later = titles[titles.age.eq(6)].set_index("record")
    early["tested6"] = early.record.map(later.tested)
    early["stocked6"] = early.record.map(later.stocked)
    early["awaiting6"] = early.record.map(later.awaiting)
    early["additional6"] = early.record.map(later.extra)
    early.to_csv(LOGS / f"{run}-p30-age4.csv", index=False)
    counts.update(missing6=int(early.tested6.isna().sum()),
                  wideStockNarrowPlay6=int((early.stocked6.ge(4) & early.tested6.lt(4)).sum()),
                  narrowStock6=int(early.stocked6.lt(4).sum()))
    return counts


def analyze(run, weeks):
    x = responses(rank(propose(reports(run)), source(run, "p30-resources")))
    roster, titles = history(run, x)
    counts = summarize(run, x, roster, titles, weeks)
    print(counts, flush=True)
    for name, frame in [("meeting", x), ("opportunity", roster), ("issues", titles)]:
        frame.to_csv(LOGS / f"{run}-p30-{name}.csv.gz", index=False,
                     compression={"method": "gzip", "compresslevel": 1, "mtime": 0})
    return counts


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tag")
    parser.add_argument("--weeks", type=int, default=105)
    parser.add_argument("--seeds", type=int, nargs="+", default=[1001, 2002])
    parser.add_argument("--check-resume", nargs=2, metavar=("RESUMED_TAG", "AFTER_WEEK"))
    args = parser.parse_args()
    rows = []
    for seed in args.seeds:
        run = f"{args.tag}-meeting-requests-{seed}"
        if args.check_resume:
            tag, week = args.check_resume
            check_resume(run, f"{tag}-meeting-requests-{seed}", int(week))
            continue
        verify(f"{args.tag}-control-requests-{seed}", run, args.weeks)
        rows.append(analyze(run, args.weeks))
    if rows:
        pd.DataFrame(rows).to_csv(LOGS / f"{args.tag}-p30-summary.csv", index=False)


if __name__ == "__main__":
    main()
