"""Audit Promotion 30 visit graduation margins against the exact p32 station histories."""
import pandas as pd
from promotion30_meeting import LOGS, digest, source

SEEDS = [5101,5202,5303,5404,5505,5606]
KEY = ["week","station","record"]


def measure(seed):
    run = f"p33-live-requests-{seed}"
    log = (LOGS/f"{run}.log").read_text(encoding="utf8")
    if f"CHART_AUDIT_COMPLETE run={run} weeks=52" not in log:
        raise ValueError(f"Unfinished run {run}")
    for suffix in ("gatekeeper-seats","p30-visits","p30-reviews","listener-requests","retirement","weeks"):
        name = f"{run}-{suffix}.csv.gz"
        if digest(LOGS/name) != digest(LOGS/name.replace("p33-","p32-")):
            raise ValueError(f"Audit changed {name}")
    m = source(run,"p30-margins")
    reviews = source(run,"p30-reviews")
    visits = source(run,"p30-visits")
    wins = visits.loc[visits.won.eq(1) & visits.week.lt(52),KEY+["arm"]].copy()
    wins.week += 1
    a = m[m.stage.eq("review")].drop(columns="stage")
    b = m[m.stage.eq("follow")].drop(columns="stage").copy()
    b.week -= 1
    r = reviews.merge(a,on=KEY,how="outer",validate="1:1",suffixes=("","_actual"),indicator=True)
    if not r._merge.eq("both").all() or not r.seat.fillna("-").eq(r.seat_actual.fillna("-")).all():
        raise ValueError("Review and margin logs disagree")
    r = r.drop(columns=["_merge","seat_actual"]).merge(wins,on=KEY,how="outer",validate="1:1",indicator=True)
    if not r._merge.eq("both").all():
        raise ValueError("Missing visit")
    r = r.drop(columns="_merge").merge(b,on=KEY,how="outer",validate="1:1",suffixes=("","Next"),indicator=True)
    r["extra"] = r.seat.eq("request-continued")
    if not r._merge.eq("both").eq(r.extra & r.week.lt(52)).all() or r._merge.eq("right_only").any():
        raise ValueError("Unmatched follow-up")
    r = r.drop(columns="_merge")
    ret = source(run,"retirement").rename(columns={"recordId":"record"})
    ret = ret[ret.status.eq("retired")]
    seats = source(run,"gatekeeper-seats",["week","recordId","source","age"]).rename(columns={"recordId":"record"})
    affected = seats.merge(ret[["week","record","weeksOnChart"]],on=["week","record"],validate="m:1")
    totals = seats.groupby("source").size().rename("placements").to_frame()
    totals["sameClose"] = affected.groupby("source").size()
    totals["records"] = affected.groupby("source").record.nunique()
    totals["ageFive"] = affected[affected.age.eq(5)].groupby("source").size()
    totals["neverCharted"] = affected[affected.weeksOnChart.eq(0)].groupby("source").size()
    r = r.merge(ret[["week","record","weeksOnChart","weeksSinceSalesAboveFloor","unitsThisWeek","status"]],
                on=["week","record"],how="left",validate="m:1")
    r["retired"] = r.status.eq("retired")
    r["seed"] = seed
    for suffix in ("","Next"):
        cutoff = r["threshold"+suffix]
        r["fraction"+suffix] = r["score"+suffix] / cutoff
        if cutoff.le(0).any() or not r["fraction"+suffix].ge(1).eq(r["seat"+suffix].eq("graduated")).all():
            raise ValueError("Measured score inconsistent with graduation")
    if r.fraction.isna().any() or (r.extra & r.week.lt(52) & ~r.retired & r.fractionNext.isna()).any():
        raise ValueError("Unexplained missing threshold")
    # Verify the five-week national sales path using the final retirement row for age five.
    if (r.extra & r.retired).any():
        field = source(run,"p30-field",["week","record","sold"])
        for i, row in r[r.extra & r.retired].iterrows():
            sales = field[field.record.eq(row.record)].groupby("week").sold.sum()
            history = [int(sales.loc[w]) for w in range(row.week-4,row.week)] + [int(row.unitsThisWeek)]
            if max(history)>=50 or row.weeksOnChart!=0 or row.weeksSinceSalesAboveFloor!=5:
                raise ValueError("Unexpected retirement")
            r.loc[i,"salesHistory"] = "|".join(map(str,history))
    return r, totals.fillna(0).astype(int)


def main():
    frames, counts = zip(*(measure(seed) for seed in SEEDS))
    r = pd.concat(frames,ignore_index=True)
    totals = pd.concat(counts).groupby(level=0).sum()
    print(totals)
    totals.to_csv(LOGS/"p33-same-close-retirements.csv")
    events = pd.read_csv(LOGS/"p32-strength-events.csv")
    key = ["seed"]+KEY+["displaced"]
    cols = ["noOther","silent","returned","win_first40","lost_first40","lost_station1","lost_national0"]
    r = r.merge(events[key+cols],on=key,how="outer",validate="1:1",indicator=True)
    if not r._merge.eq("both").eq(r.extra).all() or r._merge.eq("right_only").any():
        raise ValueError("Inconsistent displacement history")
    r = r.drop(columns="_merge")
    r.to_csv(LOGS/"p33-rotation-margins.csv",index=False)
    x = r[r.extra].copy()
    print(r.groupby(["arm",r.seat.fillna("dropped")]).fraction.agg(["size","min","median","max"]))
    print(x.groupby("seed").fraction.agg(["size","min","median","max"]))
    print(x.loc[x.retired | x.seatNext.eq("graduated"),
        ["seed","record","fraction","fractionNext","salesHistory","lost_station1","lost_national0"]].to_string(index=False))
    active = x[x.fractionNext.notna()]
    print("Paired",len(active),"improved",active.fractionNext.gt(active.fraction).sum())
    print(active[["fraction","fractionNext"]].median())
    bins = [0,.25,.50,.75,.90,1]
    print(x.groupby(pd.cut(x.fraction,bins,right=False),observed=False).agg(
        extensions=("week","size"),followed=("fractionNext","count"),
        graduated=("seatNext",lambda s:s.eq("graduated").sum()),noOther=("noOther","sum"),
        silent=("silent","sum"),observed4=("silent","count"),returned=("returned","sum")))
    print(pd.cut(active.fractionNext,bins+[float("inf")],right=False).value_counts(sort=False))


if __name__ == "__main__":
    main()
