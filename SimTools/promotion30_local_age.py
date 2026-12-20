"""Check unchanged worlds and summarize the fixed-contact playlist replay."""
import argparse

import numpy as np
import pandas as pd

from promotion30_meeting import LOGS, digest, source, verify


def validate(rows, seats):
    keys = ["record","station","week"]
    if rows.duplicated(keys).any() or rows.empty or not rows.dose.gt(0).all():
        raise ValueError("Invalid contact")
    if not rows.localAge.between(1,rows.age).all() or not rows.age.isin([1,2,3,4,6]).all():
        raise ValueError("Invalid local clock")
    if not rows.scenario.eq(np.where(rows.age.eq(6),"deferred","booked")).all():
        raise ValueError("Mixed schedules")
    if not rows.groupby(["record","age"]).region.nunique().eq(1).all():
        raise ValueError("Multiple target markets per side")
    taper = rows.localAge.map({1:1.,2:.9,3:.9,4:.6,5:.6,6:.3})
    if not np.allclose(rows.localFactor, np.maximum(rows.globalFactor,taper)):
        raise ValueError("Taper or hold mismatch")
    # The fourth-week target is hypothetical in the deferred arm. Count only earlier
    # service from weeks 1-3, and independent play on the unchanged world path.
    k = ["record","region"]
    paid = rows[rows.age.lt(4)].groupby(k).week.min()
    play = seats.groupby(k).week.min()
    first = pd.concat([paid,play],axis=1).min(axis=1)
    expected = (rows.week - pd.MultiIndex.from_frame(rows[k]).map(first) + 1).fillna(1).clip(lower=1)
    if not expected.eq(rows.localAge).all():
        raise ValueError("Service or play clock reset")
    changed = rows.newScore.ne(rows.oldScore)
    if (rows.newScore.lt(rows.oldScore).any() or
            (changed & (rows.localAge.eq(rows.age) | rows.rejection.notna())).any()):
        raise ValueError("Invalid pitch adjustment")
    booked = rows[rows.scenario.eq("booked")]
    live = pd.MultiIndex.from_frame(booked[keys]).map(seats.set_index(keys).tier)
    if not booked.oldTier.fillna("None").eq(live.fillna("None")).all():
        raise ValueError("Global-age replay differs from original station decision")


def summarize(rows):
    r = rows.copy()
    r["first"] = r.localAge.eq(1)
    r["eligible"] = r.rejection.isna()
    r["positive"] = r.oldScore.gt(0)
    r["changed"] = r.newScore.ne(r.oldScore)
    r["lift"] = 100 * (r.newScore / r.oldScore.where(r.positive) - 1)
    r["move"] = r.newTier.fillna("None").ne(r.oldTier.fillna("None"))
    r["won"] = r.newTier.notna() & r.oldTier.isna()
    r["lost"] = r.oldTier.notna() & r.newTier.isna()
    r["placed"] = r.oldTier.notna()
    return r.groupby(["scenario","age","localAge"]).agg(
        contacts=("record","nunique"), stations=("record","size"), eligible=("eligible","sum"),
        positive=("positive","sum"), changed=("changed","sum"), medianPct=("lift","median"),
        p95Pct=("lift",lambda x:x.quantile(.95)), maxPct=("lift","max"), placed=("placed","sum"),
        tierChanges=("move","sum"), won=("won","sum"), lost=("lost","sum")).reset_index()


def rep_results(visits, rows):
    booked = rows[rows.age.eq(4)]
    if visits.empty or visits.record.duplicated().any() or set(visits.record) != set(booked.record):
        raise ValueError("Expected one station per booked fourth contact")
    keys = ["week","record","station","region"]
    v = visits.merge(booked[keys+["dose","oldTier","rejection"]], on=keys, validate="1:1", suffixes=("","Ref"))
    if len(v) != len(visits) or not v.dose.eq(v.doseRef).all() or not v.before.fillna("-").eq(v.oldTier.fillna("-")).all():
        raise ValueError("Reference visit or baseline seat mismatch")
    v["won"] = v.before.isna() & v.after.notna()
    audition = v.reason.eq("audition")
    if (audition & (v.rejection.notna() | ~v.bid.gt(0))).any() or (v.won & ~audition).any():
        raise ValueError("Ineligible audition or add")
    return v.groupby("reason").agg(visits=("record","size"), alreadyPlaced=("before","count"), adds=("won","sum"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="p30m-localAge")
    parser.add_argument("--control", default="p30g-live")
    parser.add_argument("--rep",action="store_true")
    parser.add_argument("--seeds",type=int,nargs="+",default=[1001,2002])
    args = parser.parse_args()
    titles = pd.read_csv(LOGS / f"{args.control}-six-titles.csv")
    results = []
    for seed in args.seeds:
        run, control = [f"{t}-requests-{seed}" for t in [args.tag,args.control]]
        verify(control,run,105)
        for name in ["gatekeeper-seats","p30-slate","p30-roster","p30-resources","company-monthly"]:
            if digest(LOGS/f"{run}-{name}.csv.gz") != digest(LOGS/f"{control}-{name}.csv.gz"):
                raise ValueError(f"Replay changed {name}")
        seats = source(run,"gatekeeper-seats").rename(columns=dict(recordId="record",stationId="station",regionId="region"))
        rows = source(run,"p30-local-age")
        validate(rows,seats)
        follow = titles.loc[titles.seed.eq(seed),"recordId"]
        if args.rep:
            visits = source(run,"p30-rep")
            print(seed,rep_results(visits,rows).to_string())
            # Count displaced seats once per meeting, including competing offers.
            lost = visits.drop_duplicates(["week","station"]).displaced.dropna()
            print("Displaced seats", lost.str.split("|",regex=False).str.len().sum())
            print("Follow-ups", rep_results(visits[visits.record.isin(follow)],
                                            rows[rows.record.isin(follow)]).to_string())
        for sample,part in [("all",rows),("follow",rows[rows.record.isin(follow)])]:
            results.append(summarize(part).assign(seed=seed,sample=sample))
    out = pd.concat(results,ignore_index=True)
    out.to_csv(LOGS/f"{args.tag}-results.csv",index=False)
    print(out.groupby(["sample","scenario"])[["contacts","stations","positive","changed","placed","tierChanges","won","lost"]].sum().to_string())


if __name__ == "__main__":
    main()
