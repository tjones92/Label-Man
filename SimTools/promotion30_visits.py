"""Score complete matched worlds. Join field outcomes only within the issuing world."""
import argparse
import numpy as np
import pandas as pd

from promotion30_group_taste import study
from promotion30_meeting import LOGS, source
from promotion30_isolation import first_year

SEEDS = [5101,5202,5303,5404,5505,5606]


def check_calendar(v, scope, reference):
    if v.empty or (scope != "all" and not v.label.eq(scope).all()):
        raise ValueError("Unexpected visit scope")
    if v.record.duplicated().any() or not v.share.gt(0).all():
        raise ValueError("Repeated or unfunded contact")
    live = v[~v.arm.eq("pass")].copy()
    if live.empty or live.duplicated(["week","label"]).any():
        raise ValueError("Empty or overbooked visit schedule")
    if not live.arm.isin(["reference"] if reference else ["hold","move"]).all():
        raise ValueError("Wrong treatment")
    if not live.station.eq(live.target.where(live.arm.eq("move"),live.original)).all():
        raise ValueError("Wrong station")
    if not (live.stock.gt(0) & live.inbound.eq(0) & live.value.gt(0) & live.sales.gt(0)
            & live.target.ne(live.original) & live.outcome.eq("won").eq(live.won.eq(1))).all():
        raise ValueError("Invalid offer or station result")
    return live


def effects(run, fields, scope, reference, budgets):
    v = check_calendar(source(run,"p30-visits"),scope,reference)
    pool = budgets.rename(columns={"labelId":"label"})[["week","label","tier","promotionBooked","promotionPool"]]
    v = v.merge(pool,on=["week","label"],how="left",validate="m:1")
    v["abovePool"] = v.promotionBooked.gt(v.promotionPool+.01)
    seats = source(run,"gatekeeper-seats",["week","stationId","recordId","regionId"])
    seats = seats.rename(columns={"recordId":"record","stationId":"station","regionId":"region"})
    prior = seats.groupby(["record","region"]).week.min()
    first = pd.MultiIndex.from_arrays([v.record,v.destination]).map(prior)
    if (first < v.week).any():
        raise ValueError("Previously played destination")
    at = pd.MultiIndex.from_frame(v[["week","station","record"]])
    placed = at.isin(pd.MultiIndex.from_frame(seats[["week","station","record"]]))
    if not np.array_equal(placed,v.outcome.isin(["already","won"])):
        raise ValueError("Station decision mismatch")
    # Keep transfers and missing or censored closes out of the same-owner comparison.
    f = fields[fields.record.isin(v.record)].set_index(["week","label","record","region"])
    if not f.index.is_unique:
        raise ValueError("Duplicate field report")
    def lookup(region,lag):
        return f.reindex(pd.MultiIndex.from_arrays([v.week+lag,v.label,v.record,region])).set_axis(v.index)
    previous = [lookup(v.destination,-i) for i in [1,2,3]]
    a,b,c = previous
    if not (a.sold.eq(v.sales) & a.stock.eq(v.stock) & a.inTransit.eq(0) & a.sold.gt(b.sold)
            & a.sold.gt(c.sold) & a.age.eq(3) & b.age.eq(2) & c.age.eq(1)
            & a.covered.eq(1) & b.covered.eq(1) & c.covered.eq(1)
            & a.booking.eq(v.week-3) & a.share.gt(0)).all():
        raise ValueError("Offer disagrees with previous dealer evidence or booking")
    volume = 4*(a.sold+b.sold+c.sold)/3
    if not np.allclose(v.value,.2*np.minimum(.1*volume,a.stock-volume)):
        raise ValueError("Forecast mismatch")
    spins = seats.groupby(["week","record","region"]).size()
    for lag in [1,2,4]:
        for name, region in [("target",v.destination),("source",v.origin)]:
            obs = lookup(region,lag)
            v[f"{name}Sales{lag}"] = obs.sold
            keys = pd.MultiIndex.from_arrays([v.week+lag,v.record,region])
            v[f"{name}Play{lag}"] = pd.Series(keys.map(spins),index=v.index).fillna(0).where(obs.age.notna())
        v[f"net{lag}"] = lookup(v.destination,lag).net-a.net
    v["differentMarket"] = v.origin.ne(v.destination)
    v["sameStationNext"] = pd.MultiIndex.from_arrays([v.week+1,v.station,v.record]).isin(
        pd.MultiIndex.from_frame(seats[["week","station","record"]]))
    v["sameStationNext"] = v.sameStationNext.astype("boolean").where(v.week.lt(105))
    v["lost"] = v.displaced.fillna("").str.split("|",regex=False).str.len().where(v.displaced.notna(),0)
    v.loc[v.duplicated(["week","station"]),"lost"] = 0
    v.to_csv(LOGS/f"{run}-responses.csv",index=False)
    return v


def diagnostics(run,case):
    pilot = case in ("pilot","ref")
    scope = "label_0005" if pilot else "all"
    log = (LOGS/f"{run}.log").read_text(encoding="utf8")
    expected = case in ("D","pilot","ref")
    if ("PROMOTION_VISITS scope=" in log) != expected:
        raise ValueError("Unexpected visit policy")
    fields = source(run,"p30-field",["week","label","record","region","covered","age","stock","sold",
                                     "inTransit","preRestock","booking","share","net","artist","sequence"])
    companies = source(run,"company-monthly")
    if companies.cashReconciliationError.abs().max() > .01:
        raise ValueError("Cash reconciliation failed")
    budgets = source(run,"programme-resources")
    finance = source(run,"label-finance")
    launches = source(run,"single-launch-quality")
    acts,_ = first_year(run,source(run,"album-projects"),launches)
    chart = source(run,"records",["week","recordId","currentPosition"])
    hits = chart[chart.currentPosition.between(1,40)].groupby("recordId").week.min()
    singles = launches.merge(acts[["artistId","labelId","signed"]],on=["artistId","labelId"])
    singles["hit"] = singles.singleId.map(hits)
    hit = singles[(singles.week >= singles.signed) & (singles.hit-singles.signed).between(0,51)]
    departures = source(run,"artist-population-events")
    dropped = departures[departures.eventType.eq("drop")]
    # Drop events clear the employer ID. Contract sequence belongs to the artist
    # and the field rows carry the sequence at issue, even across a transfer.
    stocked = fields[fields.age.between(1,4) & (fields.stock.gt(0) | fields.sold.gt(0))]
    keys = ["artist","sequence"]
    opportunities = stocked.groupby(keys).week.min()
    dropkeys = pd.MultiIndex.from_frame(dropped[["artistId","contractSequence"]])
    observed = dropped.contractStartWeek.gt(0)
    test = pd.Series(dropkeys.map(opportunities),index=dropped.index)
    without = observed & ~(test.ge(dropped.contractStartWeek) & test.le(dropped.week))
    summary = dict(signed=len(acts),firstSingles=acts.single.sum(),firstHits=hit.artistId.nunique(),
                   firstRelease=(acts.single|acts.lp).sum(),observedDrops=observed.sum(),untestedDrops=without.sum(),
                   stockouts=(fields.preRestock.eq(0)&fields.sold.gt(0)&fields.age.between(1,4)).sum(),
                   failures=finance.loc[finance.insolventMonthEnds.ge(2),"labelId"].nunique(),
                   commitmentsAbovePool=(budgets.promotionBooked>budgets.promotionPool+.01).sum(),
                   industryPretax=companies.pretaxEarnings.sum(),industryCampaigns=companies.campaigns.sum(),
                   writeOffs=companies.inventoryWriteOffs.sum())
    expiry = source(run,"contract-expiry")
    for reason in ("renewed","not-wanted","unaffordable"):
        summary[reason] = expiry.outcome.eq(reason).sum()
    for reason in ("LabelClosure","ContractExpired"):
        summary[reason] = dropped.dropReason.eq(reason).sum()
    summary["stockedTests"] = stocked.record.nunique()
    summary["stockedArtists"] = stocked.artist.nunique()
    summary["stockedMarkets"] = stocked.drop_duplicates(["record","region"]).shape[0]
    summary["regionalRenewals"] = (expiry.contractRegionalBreakouts.gt(0) & expiry.outcome.eq("renewed")).sum()
    summary["regionalDecisions"] = (expiry.contractRegionalBreakouts.gt(0) & expiry.outcome.ne("bidder")).sum()
    tiers = companies.groupby("tier")[["campaigns","pretaxEarnings","inventoryWriteOffs"]].sum()
    tiers.join(acts.groupby("tier").size().rename("signings")).to_csv(LOGS/f"{run}-allocation-tiers.csv")
    if pilot:
        firm = companies[companies.labelId.eq(scope)]
        summary.update(firmPretax=firm.pretaxEarnings.sum(),firmCampaigns=firm.campaigns.sum(),
                       firmNet=finance.loc[finance.labelId.eq(scope),"weeklyNet"].sum())
    if expected:
        if f"PROMOTION_VISITS scope={scope} reference={case=='ref'}" not in log:
            raise ValueError("Visit profile mismatch")
        v = effects(run,fields,scope,case=="ref",budgets)
        summary.update(visits=len(v),moves=v.arm.eq("move").sum(),won=v.won.sum(),lost=v.lost.sum())
        print(v.groupby("arm")[["won","lost","net4"]].agg({"won":["size","sum"],"lost":"sum","net4":"mean"}))
    return summary


def summarize(tag,seeds):
    """Keep seed-level paired contrasts and meetings separate from individual contacts."""
    rows = pd.concat([pd.read_csv(LOGS/f"{tag}-{s}-comparison.csv") for s in seeds],ignore_index=True)
    if (rows.duplicated(["case","seed"]).any() or set(rows.seed) != set(seeds) or
            not all(set(g.case)==set("ABCD") for _,g in rows.groupby("seed"))):
        raise ValueError("Expected all four arms in every seed")
    rows.to_csv(LOGS/f"{tag}-worlds.csv",index=False)
    metrics = ["multiMid","multiTen","multiFourWeeks","followHits","zeroTen","acts6","firstHits",
               "industryPretax","pretaxEarnings","industryCampaigns","stockouts","failures","untestedDrops"]
    changes = []
    for treatment,control in ["BA","CB","DB"]:
        def by_seed(case):
            return rows[rows.case.eq(case)].set_index("seed")[metrics]
        changes.append((by_seed(treatment)-by_seed(control)).assign(comparison=treatment+"-"+control))
    pd.concat(changes).to_csv(LOGS/f"{tag}-paired.csv")
    v = pd.concat([pd.read_csv(LOGS/f"{tag}D-live-requests-{s}-responses.csv").assign(seed=s)
                   for s in seeds],ignore_index=True)
    v["repeat"] = v.sameStationNext.astype("Int64").where(v.won.eq(1))
    v["outcome"].groupby([v.seed,v.arm]).value_counts().unstack(fill_value=0).to_csv(LOGS/f"{tag}-outcomes.csv")
    for level in ["seed","tier"]:
        v.groupby([level,"arm"]).agg(visits=("record","size"),wins=("won","sum"),
            repeats=("repeat","sum"),observableWins=("repeat","count"),net4=("net4","mean"),
            measured=("net4","count"),abovePool=("abovePool","sum")).to_csv(LOGS/f"{tag}-visits-{level}.csv")
    tiers = pd.concat([pd.read_csv(LOGS/f"{r.arm}-requests-{r.seed}-allocation-tiers.csv")
                       .assign(seed=r.seed,case=r.case) for r in rows.itertuples()])
    tiers.to_csv(LOGS/f"{tag}-tiers.csv",index=False)
    print(rows.groupby("case")[metrics].sum().T.to_string())


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--tag",default="p31")
    p.add_argument("--pilot",action="store_true")
    p.add_argument("--summarize",action="store_true",help="Combine completed per-seed scores without re-reading raw logs")
    p.add_argument("--seeds",type=int,nargs="+")
    args = p.parse_args()
    cases = ["ref","pilot"] if args.pilot else list("ABCD")
    seeds = args.seeds or ([3003] if args.pilot else SEEDS)
    if args.summarize:
        return summarize(args.tag,seeds)
    rows = []
    for seed in seeds:
        for case in cases:
            arm = f"{args.tag}{case}-live"
            run = f"{arm}-requests-{seed}"
            row, opening, roster = study(arm,seed,.25 if case=="A" else .5,case=="C")
            if case == cases[0]:
                baseline = opening,roster
            else:
                pd.testing.assert_frame_equal(baseline[0],opening)
                pd.testing.assert_frame_equal(baseline[1],roster)
            row.update(case=case,**diagnostics(run,case))
            rows.append(row)
            print(run,row["followHits"],row["multiMid"],row["pretaxEarnings"],flush=True)
        pd.DataFrame(rows[-len(cases):]).to_csv(LOGS/f"{args.tag}-{seed}-comparison.csv",index=False)
    if args.pilot:
        print(pd.DataFrame(rows).groupby("case").sum(numeric_only=True).T.to_string())
    else:
        summarize(args.tag,seeds)


if __name__ == "__main__":
    main()
