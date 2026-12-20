"""Fixed-meeting comparisons for rep visits. Counterfactual bids never enter the live playlist."""
import pandas as pd
import numpy as np
from promotion30_meeting import LOGS, source, digest

SEEDS = [5101,5202,5303,5404,5505,5606]
V = ["seed","week","record"]
M = ["seed","week","station"]
K = V + ["station"]
CASES = ["live","exactRank","wideRank","noRank","linear","national","flatTaste","ear","wideEar","noSales","halfRank","exactWide","exactWideEar"]


def read(seed):
    run = f"p35-live-requests-{seed}"
    if f"CHART_AUDIT_COMPLETE run={run} weeks=52" not in (LOGS/f"{run}.log").read_text(encoding="utf8"):
        raise ValueError("Incomplete audit")
    for suffix in ["p30-visits","p30-reviews","p30-margins","gatekeeper-seats","listener-requests","retirement","weeks"]:
        path = f"{run}-{suffix}.csv.gz"
        if digest(LOGS/path) != digest(LOGS/path.replace("p35-","p33-")):
            raise ValueError(f"Changed live output: {path}")
    routes = source(run,"p30-routes").assign(seed=seed)
    v = source(run,"p30-visits").query("arm=='move'").assign(seed=seed)
    selected = routes[routes.selected].merge(v[V+["station","won","outcome"]],on=K,how="outer",
        validate="1:1",indicator=True,suffixes=("","_actual"))
    if not selected._merge.eq("both").all() or not selected.won.eq(selected.won_actual).all():
        raise ValueError("Routing does not reproduce actual visits")
    prices = source(run,"p30-mechanisms").assign(seed=seed)
    return routes, prices


def choice_sets(routes):
    if routes.duplicated(K).any() or not routes.groupby(V).selected.sum().eq(1).all():
        raise ValueError("Invalid choice set")
    eligible = routes.recent.eq(routes.groupby(V).recent.transform("max"))
    top = routes[eligible].copy()
    tied = top[top.fit.eq(top.groupby(V).fit.transform("max"))].copy()
    if not tied.sort_values("station").groupby(V).head(1).selected.all() or tied.selected.sum()!=routes.selected.sum():
        raise ValueError("Observed destination is not the first exact tie")
    return {"actual":routes[routes.selected].copy(), "equal top":tied, "recent pool":top, "compatible":routes}


def policy(pool):
    # One visit varies at a time. Weight each destination equally within the visit.
    g = pool.assign(first=pool.station.str.endswith("-00"),full=pool["format"].eq("FullService"),
                    eligible=pool.reason.eq("eligible"),city=pool.reason.eq("city-not-reached"),
                    reachWin=pool.reach*pool.won)
    return g.groupby(V)[["first","full","eligible","city","won","reachWin","reach"]].mean()


def route_results(routes):
    pools = choice_sets(routes)
    t = pools["equal top"]
    by = t.groupby(V)
    top = pools["actual"].set_index(V)
    top["choices"] = routes.groupby(V).size()
    top["ties"] = by.size()
    top["formats"] = by["format"].nunique()
    top["fullAll"] = by["format"].agg(lambda x:x.eq("FullService").all())
    top["otherWin"] = t[~t.selected].groupby(V).won.any().reindex(top.index,fill_value=False)
    top["anyWin"] = routes.groupby(V).won.any()
    top["recentCount"] = routes.groupby(V).recent.sum()
    top["maxFit"] = routes.groupby(V).fit.max()
    top["tiedWinRate"] = by.won.mean()
    top["tiedReach"] = by.reach.mean()
    top["dominantReach"] = top.reach.eq(by.reach.max())
    top["first"] = top.station.str.endswith("-00")
    top["full"] = top["format"].eq("FullService")
    pools["highest reach tie"] = t.sort_values(["reach","station"],ascending=[False,True]).drop_duplicates(V)
    table = []
    for name, pool in pools.items():
        p = policy(pool)
        table.append(dict(rule=name,visits=len(p),expectedWins=p.won.sum(),**p.mean().to_dict()))
    print(pd.DataFrame(table).round(4).to_string(index=False))
    print("Ties per visit",top.ties.value_counts().to_dict())
    print("multiple formats in top tie",top.formats.gt(1).sum(),"lower fit for recent",top.fit.lt(top.maxFit).sum())
    print("selected",top.reason.value_counts().to_dict())
    print("lost but other wins",top.loc[~top.won,["otherWin","anyWin"]].sum().to_dict())
    print("first and tied",(top["first"] & top.ties.gt(1)).sum(),"first highest reach",top[top["first"]].dominantReach.mean())
    print("fit saturated",top.fit.eq(1).sum(),"tied",top.ties.gt(1).sum())
    print(top.groupby("seed")[["won","tiedWinRate","first","full"]].sum())
    pd.DataFrame(table).to_csv(LOGS/"p35-route-policies.csv",index=False)
    return top.reset_index()


def mechanism_results(prices,top):
    margins = pd.read_csv(LOGS/"p33-rotation-margins.csv")
    context = pd.read_csv(LOGS/"p33-commercial-context.csv")
    prices["review"] = prices.week-prices.stage.eq("follow").astype(int)
    review = margins.rename(columns={"week":"review","seat":"actual","score":"original","station":"meetingStation"})
    cols = ["seed","review","meetingStation","record","extra","actual","original","seatNext","scoreNext",
            "fraction","fractionNext","support","retired","arm","silent","noOther"]
    x = prices.merge(review[cols],on=["seed","review","record"],how="left",validate="m:1")
    x = x.merge(context[["seed","record","peak9"]],on=["seed","record"],how="left",validate="m:1")
    if not x.station.eq(x.meetingStation).all() or x.duplicated(K+["variant"]).any():
        raise ValueError("Invalid focus records")
    if set(x.variant)!=set(CASES) or not x.groupby(K).size().eq(len(CASES)).all():
        raise ValueError("Missing comparison")
    live = x[x.variant.eq("live")].copy()
    follow = live.stage.eq("follow")
    if (not live.seat.fillna("-").eq(live.actual.where(~follow,live.seatNext).fillna("-")).all()
        or not np.allclose(live.score,live.original.where(~follow,live.scoreNext))
        or live.regularLost.sum() or live.removed.notna().any()
        or len(live)!=len(margins)+margins.fractionNext.count()):
        raise ValueError("Baseline replay mismatch")
    if live.duplicated(M).any():
        raise ValueError("Deduplicate before summing meeting losses")
    x["graduate"] = x.seat.eq("graduated")
    x["gone"] = x.removed.fillna("").str.count(r"\|")+x.removed.notna().astype(int)
    x["top40"] = x.peak9.le(40)
    live["floor"] = live.standing.le(.020001)
    live["sales"] = live.support ** live.exponent
    live["rankTerm"] = live.standing ** live.exponent
    live["ratioTerm"] = live.ratio ** live.exponent
    ext = live[live.extra & ~follow].copy()
    visit = top.copy()
    visit.week += 1
    ext = ext.merge(visit[K+["first","full","choices","ties","reach","tiedReach","formats","fullAll","otherWin","bid"]],on=K,validate="1:1",how="left")
    print("Extension factors",ext[["rank","perceived","standing","ratio","sales","rankTerm","ratioTerm","taste","ear","exponent","fraction"]].describe().round(4).to_string())
    print("Extension counts",ext[["first","full","fullAll","otherWin","floor"]].sum().to_dict(),"ties",ext.ties.gt(1).sum(),"above bar",ext.ear.ge(0).sum())
    print("Spearman",ext[["bid","ear","taste","fraction","sales","support","rank","perceived"]].corr(method="spearman").round(3).to_string())
    print("Top40",ext.groupby(ext.peak9.le(40))[["rank","perceived","standing","ratio","taste","fraction"]].median())
    print("Above 90% of peak",ext.ratio.ge(.9).sum())
    print("graduates by case")
    rows = []
    for name, g in x.groupby("variant"):
        first = g[g.stage.eq("review")]
        h = first[first.extra]
        followup = g[g.stage.eq("follow")]
        rows.append(dict(variant=name,allReview=first.graduate.sum(),keptDirect=first[first.actual.eq("graduated")].graduate.sum(),
            extensions=h.graduate.sum(),hit=h[h.top40].graduate.sum(),next=followup.graduate.sum(),
            keptNext=followup[followup.seatNext.eq("graduated")].graduate.sum(),lostRegular=h.regularLost.sum(),
            lostAll=h.gone.sum(),meetingChanges=h.regularLost.gt(0).sum(),retired=h[h.retired].graduate.sum()))
    summary = pd.DataFrame(rows).set_index("variant").loc[CASES]
    print(summary)
    summary.to_csv(LOGS/"p35-cases.csv")
    ext.to_csv(LOGS/"p35-extensions.csv",index=False)
    x.to_csv(LOGS/"p35-decisions.csv",index=False)


if __name__=="__main__":
    routes, prices = [pd.concat(parts,ignore_index=True) for parts in zip(*(read(s) for s in SEEDS))]
    top = route_results(routes)
    top.to_csv(LOGS/"p35-destinations.csv",index=False)
    mechanism_results(prices,top)

