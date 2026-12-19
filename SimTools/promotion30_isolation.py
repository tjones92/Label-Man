"""Pair major-label accounts by seed. Read only completed 105-week Promotion 30 runs."""
import argparse

import pandas as pd

from promotion30_expiry import validate_run
from promotion30_meeting import LOGS, source
from promotion30_memory import check_run, delivery


SEEDS = (1001, 2002)
POLICIES = ("link", "hear", "rights", "second", "cool", "withoutRights")
RIGHTS_PARTS = ("idle", "masters", "penalty", "retention")
ACCOUNT = ["recordGross", "costOfSalesAndWriteOffs", "serviceIncome", "recording",
           "campaigns", "artistAdvances", "licensing", "distributionOperations",
           "tradeSupport", "recordExcise", "payroll", "pretaxEarnings"]


def format_bridge(old_units, old_net, units, net):
    """Midpoint decomposition. Per-unit yield includes mix within the format."""
    if min(old_units, units) <= 0:
        raise ValueError("Empty format")
    before, after = old_net / old_units, net / units
    return (units - old_units) * (after + before) / 2, (after - before) * (units + old_units) / 2


def paired(before, after):
    if before["seed"] != after["seed"]:
        raise ValueError("Cannot pair different worlds")
    change = {k: after[k] - before[k] for k in before if k not in ("arm", "seed")}
    for fmt in ("Album", "Single"):
        units, net = fmt + "Units", fmt + "Net"
        change[fmt + "Volume"], change[fmt + "Yield"] = format_bridge(
            before[units], before[net], after[units], after[net])
    change["otherNet"] = change["net"] - change["AlbumNet"] - change["SingleNet"]
    return dict(seed=after["seed"], arm=after["arm"], reference=before["arm"], **change)


def openings(run):
    rows = source(run, "demand-release-census")
    keys = ["recordId", "artistId", "labelId", "format", "genre"]
    return rows.loc[rows.observationKind.eq("Opening"), keys].sort_values(keys).reset_index(drop=True)


def first_year(run, projects, launches, membership=None):
    events = source(run, "artist-population-events", ["eventType","week","labelTier","labelId","artistId"])
    acts = events[events.eventType.eq("signing") & events.week.between(1,54)].rename(
        columns={"labelTier":"tier", "week":"signed"})
    if acts.artistId.duplicated().any():
        raise ValueError("Repeated first deal")
    albums = projects[projects.terminalState.eq("Released")].merge(
        source(run, "album-composition", ["recordId","artistId"]), left_on="albumRecordId",
        right_on="recordId", how="left", validate="1:1")
    if albums.artistId.isna().any():
        raise ValueError("Unmatched LP")
    if membership is not None:
        albums = albums.merge(membership, on=["artistId","originalLabelId"], how="left", validate="m:1")
    albums = albums.rename(columns={"currentLabelId":"labelId","dropWeek":"week"})
    keys = ["labelId","artistId"]
    for name, frame in [("single", launches), ("lp", albums)]:
        dates = frame[keys + ["week"]].merge(acts[keys + ["signed"]], on=keys, validate="m:1")
        elapsed = dates.week - dates.signed
        acts[name] = acts.artistId.isin(dates.loc[elapsed.between(0,51), "artistId"])
    return acts, albums


def first_change(left, right):
    """First differing weekly value, including the first close. Equality later need not imply realignment."""
    if not left.index.equals(right.index):
        raise ValueError("Clock mismatch")
    changed = left.ne(right)
    return changed[changed].index.min() if changed.any() else None


def delivery_counts(slots):
    risk = slots[slots.termRisk]
    # A spare issue slot cannot be used in the recording week. Other gates still apply.
    ready = (risk.masterWeek + 1).lt(risk.expires)
    return dict(bookings=len(slots), issuedSlots=slots.issued.sum(), unavailable=slots.rights.sum(),
                termRisk=len(risk), riskIssued=risk.issued.sum(), riskUnavailable=risk.rights.sum(),
                riskReadyInTime=ready.sum(),
                riskBeforeExpiry=risk.issueWeek.lt(risk.expires).sum())


def accounts(run, arm, seed):
    validate_run(run)
    check_run(run)
    market = source(run, "market-revenue")
    market = market[market.period.eq("weekly") & market.labelTier.eq("Major")]
    if market.duplicated(["week","releaseFormat"]).any() or market.groupby("releaseFormat").size().to_dict() != {
            "All":105, "Single":105, "Album":105}:
        raise ValueError("Incomplete major format ledger")
    money = market.groupby("releaseFormat")[["totalMarketUnits","labelNet","gross"]].sum()
    finance = source(run, "label-finance")
    majors = finance[finance.labelTier.eq("Major")]
    ids = sorted(majors.labelId.unique())
    company = source(run, "company-monthly")
    company = company[company.tier.eq("Major")]
    if (len(ids) != 5 or majors.duplicated(["week","labelId"]).any() or len(majors) != 525
            or sorted(company.labelId.unique()) != ids or company.duplicated(["period","labelId"]).any()
            or len(company) != 120 or company.cashReconciliationError.abs().max() > .01):
        raise ValueError("Check major membership or company reporting periods")
    firms = majors.groupby("labelId").agg(name=("labelName","first"), net=("weeklyNet","sum"))
    firms = firms.join(company.groupby("labelId")[ACCOUNT].sum())
    sales = source(run, "label-sales-weekly")
    sales = sales[sales.labelId.isin(ids)]
    albums = sales[sales.format.eq("Album")].groupby("labelId")[["units","chartedUnits","top10Units"]].sum()
    firms = firms.join(albums)
    if abs(firms.net.sum() - money.loc["All","labelNet"]) > 50:
        raise ValueError("Major firm net does not reconcile")
    budget = source(run, "budget-finance-weekly")
    clubs = source(run, "record-club-annual")
    publishing = source(run, "publishing-ledger")
    row = dict(arm=arm, seed=seed, net=money.loc["All","labelNet"],
               clubNet=clubs[clubs.labelId.isin(ids)].net.sum(),
               budgetNet=budget[budget.ownerId.isin(ids)].net.sum(),
               publishingReceived=publishing[publishing.labelId.isin(ids)].publishingReceived.sum(),
               **company[ACCOUNT].sum().to_dict())
    for fmt in ("Single","Album"):
        x = sales[sales.format.eq(fmt)]
        if x.units.sum() != money.loc[fmt,"totalMarketUnits"]:
            raise ValueError("Settlement quantities disagree")
        row.update({fmt+"Net":money.loc[fmt,"labelNet"], fmt+"Gross":money.loc[fmt,"gross"],
                    fmt+"Units":x.units.sum(), fmt+"Top10":x.top10Units.sum(),
                    fmt+"RestChart":x.chartedUnits.sum()-x.top10Units.sum(),
                    fmt+"Outside":x.units.sum()-x.chartedUnits.sum()})
    row["residual"] = row["net"] - sum(row[k] for k in (
        "SingleNet","AlbumNet","clubNet","budgetNet","publishingReceived"))
    if abs(row["residual"]) > 50:
        raise ValueError(f"Unreconciled non-format income in {run}: {row['residual']}")
    projects = source(run, "album-projects")
    demand = source(run, "album-project-demand")
    measured = projects[projects.tierAtSchedule.eq("Major")].merge(
        demand, on=["projectId","strategy","albumRecordId"], how="left", validate="1:1")
    if measured.suppressedDemand.isna().any():
        raise ValueError("Missing album demand")
    row["rawLPDemand"] = measured.rawDemandBeforeCannibalization.sum()
    row["suppressedLPDemand"] = measured.suppressedDemand.sum()
    row["linkedLPs"] = measured.strategy.eq("AlbumWithPromo").sum()
    issued = projects[projects.tierAtSchedule.eq("Major") & projects.terminalState.eq("Released")]
    launches = source(run, "single-launch-quality")
    singles = launches[launches.tier.eq("Major")]
    slots = delivery(run)
    events = source(run, "p30-development")
    roster = source(run, "p30-roster", ["week","start","artist","label","hits"])
    membership = roster[roster.week.eq(1) & roster.start.eq(0) & roster.label.isin(ids)][
        ["artist","label","hits"]].sort_values(["artist","label"]).reset_index(drop=True)
    membership = membership.rename(columns={"artist":"artistId","label":"originalLabelId"})
    newcomers, albums = first_year(run, projects, launches, membership)
    released = albums[albums.tierAtSchedule.eq("Major")].merge(
        demand[["projectId","rawDemandBeforeCannibalization"]], on="projectId", validate="1:1")
    for group, mask in [("NoHit",released.hits.eq(0)), ("Hit",released.hits.gt(0)), ("Other",released.hits.isna())]:
        subset = released[mask]
        row[group+"LPs"] = len(subset)
        row[group+"Demand"] = subset.rawDemandBeforeCannibalization.sum()
    for tier in ("Major", "MidTier"):
        acts = newcomers[newcomers.tier.eq(tier)]
        row.update({tier+"Signed":len(acts), tier+"Single52":acts.single.sum(),
                    tier+"Either52":(acts.single | acts.lp).sum()})
    row.update(albums=len(issued), singles=len(singles), advances=singles.strategy.eq("AlbumWithPromo").sum(),
               substitutions=events.action.eq("fulfilled-via-advance").sum(),
               **delivery_counts(slots))
    weekly = market[market.releaseFormat.eq("All")].set_index("week").labelNet
    rng = source(run, "p30-clock").set_index("week").rng
    return row, firms.assign(seed=seed, arm=arm).reset_index(), weekly, rng, membership


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--prefix", default="p30i")
    parser.add_argument("--control", default="p30g-live")
    parser.add_argument("--idle-reference", help="Reuse a previous idle arm for a masters-only comparison")
    parser.add_argument("--combined", default="p30h-combined")
    parser.add_argument("--policies", nargs="+", choices=POLICIES + RIGHTS_PARTS, default=POLICIES)
    parser.add_argument("--seeds", nargs="+", type=int, default=SEEDS)
    args = parser.parse_args()
    arms = dict(live=args.control)
    if not set(args.policies).issubset(RIGHTS_PARTS):
        arms["combined"] = args.combined
    arms.update({a:f"{args.prefix}-{a}" for a in args.policies})
    if args.idle_reference:
        if "masters" not in arms or "idle" in arms:
            parser.error("--idle-reference requires masters and replaces an explicit idle arm")
        arms["idle"] = args.idle_reference
    if "hear" in arms and "link" not in arms:
        parser.error("Include link for the incremental hear comparison")
    levels, changes, firms = [], [], []
    for seed in args.seeds:
        rows, weekly, rng = {}, {}, {}
        opening = None
        for arm, tag in arms.items():
            run = f"{tag}-requests-{seed}"
            row, labels, weekly[arm], rng[arm], membership = accounts(run, arm, seed)
            names = labels.set_index("labelId").name
            if opening is None:
                opening = names
                catalogue = openings(run)
                cohort = membership
            pd.testing.assert_series_equal(opening, names)
            pd.testing.assert_frame_equal(catalogue, openings(run))
            pd.testing.assert_frame_equal(cohort, membership)
            levels.append(row)
            firms.append(labels)
            rows[arm] = row
        pairs = [("live", arm) for arm in arms if arm != "live"]
        if "masters" in rows and "idle" in rows:
            pairs.append(("idle", "masters"))
        if "hear" in rows:
            pairs.append(("link", "hear"))
        if "withoutRights" in rows:
            pairs.append(("withoutRights", "combined"))
        for ref, arm in pairs:
            changes.append(dict(paired(rows[ref], rows[arm]),
                                firstNet=first_change(weekly[ref], weekly[arm]),
                                firstRng=first_change(rng[ref], rng[arm])))
    comparisons = pd.DataFrame(changes)
    for suffix, table in [("levels", pd.DataFrame(levels)), ("changes", comparisons),
                          ("firms", pd.concat(firms, ignore_index=True))]:
        table.to_csv(LOGS / f"{args.prefix}-isolation-{suffix}.csv", index=False)
    columns = ["net","AlbumNet","SingleNet","otherNet","pretaxEarnings","recording","campaigns"]
    print((comparisons.groupby(["arm","reference"])[columns].sum()/1e6).round(3).to_string())


if __name__ == "__main__":
    main()
