"""Separate national commercial performance from a loss at one station in p32."""
import pandas as pd
from promotion30_meeting import LOGS, source

SEEDS = [5101,5202,5303,5404,5505,5606]


def cohort(seed):
    run = f"p32-live-requests-{seed}"
    f = source(run,"p30-field",["week","age","record","region","sold"])
    f = f[f.age.eq(4) & f.week.ge(4)].copy()
    # Fourth-week sales settle before the rep audition.
    base = f.groupby("record").agg(visit=("week","min"),units=("sold","sum"),markets=("region","size"))
    if not base.markets.eq(7).all():
        raise ValueError("Incomplete national totals")
    base["launch"] = base.visit-3
    base["review"] = base.visit+1
    base["percentile"] = base.groupby("visit").units.rank(pct=True)
    visits = source(run,"p30-visits",["week","record","station","arm","outcome"])
    base = base.join(visits.set_index("record"),validate="1:1")
    if (base.week.notna() & base.week.ne(base.visit)).any():
        raise ValueError("Visit timing mismatch")
    margins = pd.read_csv(LOGS/"p33-rotation-margins.csv")
    m = margins[margins.seed.eq(seed)].set_index("record")
    if not m.index.isin(base.index).all():
        raise ValueError("Missing fourth-week release")
    base = base.join(m[["fraction","extra","seat","localRank","fractionNext"]],validate="1:1")
    charts = source(run,"records",["recordId","week","currentPosition"]).rename(columns={"recordId":"record"})
    charts = charts[charts.currentPosition.gt(0)].join(base[["launch"]],on="record",how="inner")
    charts["age"] = charts.week-charts.launch+1
    for age in [4,5,9,13]:
        peak = charts[charts.age.between(1,age)].groupby("record").currentPosition.min()
        base[f"peak{age}"] = peak.reindex(base.index).fillna(101).where(base.launch+age-1<=52)
    seats = source(run,"gatekeeper-seats",["recordId","stationId","week","source","age","regionId","format"])
    stations = seats[["stationId","regionId","format"]].drop_duplicates().set_index("stationId")
    base["targetRegion"] = base.station.map(stations.regionId)
    base["targetFormat"] = base.station.map(stations.format)
    seats = seats.rename(columns={"recordId":"record"}).join(base[["station","launch"]],on="record",how="inner")
    if not seats.age.eq(seats.week-seats.launch+1).all():
        raise ValueError("Seat age mismatch")
    regular = seats[seats.source.isin(["ranked","graduated","research-graduated","readd","track-record-graduated"])]
    for name, lo, hi in [("before",1,4),("atReview",5,5),("after",6,9)]:
        elsewhere = regular[regular.age.between(lo,hi) & regular.stationId.ne(regular.station.fillna(""))]
        base[name] = elsewhere.groupby("record").stationId.nunique().reindex(base.index,fill_value=0).where(base.launch+hi-1<=52)
    local = elsewhere.regionId.eq(elsewhere.record.map(base.targetRegion))
    similar = elsewhere["format"].eq(elsewhere.record.map(base.targetFormat))
    for k, subset in {"anywhere":elsewhere,"local":elsewhere[local],"similar":elsewhere[similar],
                      "both":elsewhere[local & similar]}.items():
        weeks = subset.groupby(["record","stationId"]).week.nunique().groupby(level=0).max()
        base[k] = weeks.reindex(base.index,fill_value=0).where(base.launch+8<=52)
    base["seed"] = seed
    return base.reset_index()


def report(g,age):
    x = g[g[f"peak{age}"].notna()]
    peak = x[f"peak{age}"]
    return dict(n=len(x),medianUnits=x.units.median(),medianPercentile=x.percentile.median(),
        pre40=x.peak4.le(40).sum(),hit40=peak.le(40).sum(),other100=peak.between(41,100).sum(),
        missed=peak.gt(100).sum(),otherRegular=x.after.gt(0).sum(),neither=(peak.gt(100)&x.after.eq(0)).sum())


if __name__ == "__main__":
    data = pd.concat([cohort(s) for s in SEEDS],ignore_index=True)
    extra = data[data.extra.eq(True)].copy()
    extra.to_csv(LOGS/"p33-commercial-context.csv",index=False)
    move = data[data.arm.eq("move")]
    groups = {"all age four":data,"redirected":move,"outbid":move[move.outcome.eq("outbid")],
              "won":move[move.outcome.eq("won")],"extended":extra,
              "under25":extra[extra.fraction.lt(.25)],"above25":extra[extra.fraction.ge(.25)]}
    for age in [9,13]:
        print(age,pd.DataFrame({name:report(g,age) for name,g in groups.items()}).T.to_string())
    g = extra[extra.peak9.notna()].copy()
    g["result"] = pd.cut(g.peak9,[0,40,100,101],labels=["Top40","41-100","off"])
    print(g.groupby("result",observed=True).agg(n=("record","size"),medianUnits=("units","median"),
        medianLocalRank=("localRank","median"),medianFraction=("fraction","median"),
        before=("before",lambda x:x.gt(0).sum()),atReview=("atReview",lambda x:x.gt(0).sum()),
        after=("after",lambda x:x.gt(0).sum()),graduated=("fractionNext",lambda x:x.ge(1).sum())))
    print(pd.crosstab(g.result,g.fraction.lt(.25)))
    for col in ["anywhere","local","similar","both"]:
        print(col, pd.crosstab(g.result,g[col]).to_string())
    print(pd.crosstab(g.targetFormat,g.result))
    print(g.groupby("result",observed=True)[["fraction","localRank","units","atReview","after"]].median())
    print("below median sales",g.percentile.lt(.5).sum(),"all 51",extra.percentile.lt(.5).sum())
