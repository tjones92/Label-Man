"""Read-only Promotion 30 follow-up trace. Ages start at one on release.
Station seats are playlist decisions. Demand uses the preceding reporter panel.
"""
import argparse

import numpy as np
import pandas as pd

from career30_screen import read_sim
from promotion30_meeting import LOGS, source

KEY = ["recordId", "age"]


def cohort(chart, issues):
    hits = chart[chart.position.le(40)].sort_values("week").drop_duplicates("rec")
    prior = hits.groupby("act").week.apply(list)
    s = issues[issues.week.between(2, 79)].set_index("singleId").rename_axis("recordId")
    if not s.index.is_unique:
        raise ValueError("Duplicate launch")
    s["prior"] = [np.searchsorted(prior.get(a, []), w) for a, w in zip(s.artistId, s.week)]
    s = s[s.prior.ge(2)].copy()
    window = chart[(chart.week - chart.rec.map(s.week)).between(0, 25)]
    s["peak"] = window.groupby("rec").position.min()
    s["firstHit"] = window[window.position.le(40)].groupby("rec").week.min() - s.week + 1
    s["result"] = pd.cut(s.peak.fillna(101), [0, 10, 40, 60, 100, 101],
                         labels=["Top10", "11-40", "41-60", "61-100", "Uncharted"])
    return s


def stations(seats, issues):
    if seats.duplicated(["stationId", "week", "recordId"]).any():
        raise ValueError("Duplicate playlist seat")
    counts = seats.groupby("week").stationId.nunique()
    if len(counts) != 105 or not counts.eq(seats.stationId.nunique()).all():
        raise ValueError("Incomplete station coverage")
    p = seats[seats.recordId.isin(issues.index) & seats.age.between(1, 7)].sort_values("age").copy()
    if not (p.week - p.recordId.map(issues.week) + 1).eq(p.age).all():
        raise ValueError("Station clock mismatch")
    by = p.groupby(["recordId", "stationId"])
    p["returning"] = by.age.diff().eq(1)
    p["retained"] = by.age.shift(-1).eq(p.age + 1)
    p["first"] = ~p.duplicated(["recordId", "stationId"])
    p["newRegion"] = ~p.duplicated(["recordId", "regionId"])
    p["frontier"] = p.age.eq(p.groupby(["recordId","regionId"]).age.transform("min"))
    p["strong"] = p.tier.isin(["High", "Mid"])
    # Age seven is used only to verify continuation of age-six placements.
    p = p[p.age.le(6)]
    totals = p.groupby(KEY).agg(stations=("stationId", "size"), regions=("regionId", "nunique"),
                                adds=("first", "sum"), repeats=("returning", "sum"),
                                expansions=("newRegion", "sum"), newMarketAdds=("frontier","sum"),
                                midHigh=("strong", "sum"))
    totals["existingMarketAdds"] = totals.adds - totals.newMarketAdds
    totals["reentries"] = totals.stations - totals.adds - totals.repeats
    trials = p[p["first"]].groupby(["age", "source"]).agg(adds=("first","size"), nextWeek=("retained","sum"))
    local = p.groupby(KEY + ["regionId"]).agg(seats=("stationId","size"), adds=("first","sum"),
                                               repeats=("returning","sum"), midHigh=("strong","sum"))
    return totals, trials, local.rename_axis(KEY + ["region"])


def demand(d):
    if d.duplicated(KEY + ["region"]).any() or not d.groupby(KEY).size().eq(7).all():
        raise ValueError("Incomplete region observations")
    d = d.copy()
    d["ordinary"] = d.clearedUnits - d.dieHardCleared
    if d.ordinary.lt(0).any():
        raise ValueError("Priority exceeds sales")
    d["stocked"] = d.weekStartStock.gt(0)
    d["tested"] = d.stocked & d.listenerPanel.gt(0)
    return d.groupby(KEY).agg(ordinary=("ordinary","sum"), priority=("dieHardCleared","sum"),
                              stocked=("stocked","sum"), tested=("tested","sum"),
                              launchFans=("fanLaunchHeads","sum"))


def trace(tag, seed):
    run, chart, plugs, fit = read_sim(tag, seed, {tag:tag})
    s = cohort(chart, source(run, "single-launch-quality"))
    s["plug"] = s.index.map(plugs)
    s["national"] = s.index.map(fit)
    slate = source(run, "p30-slate")
    issued = slate[slate.event.eq("Issued") & slate.record.isin(s.index)]
    chosen = slate[slate.event.eq("chosen")]
    keys = ["label","artist","slot"]
    matched = issued.merge(chosen[keys+["week"]].rename(columns={"week":"chosenWeek"}),
                           on=keys, how="left", validate="1:1")
    if not (matched.week.eq(matched.record.map(s.week)) & matched.artist.eq(matched.record.map(s.artistId))
            & matched.label.eq(matched.record.map(s.labelId))).all():
        raise ValueError("Issue identity mismatch")
    s = s.join(matched.set_index("record")[["slot","chosenWeek","intended"]])
    s["lead"] = s.week - s.chosenWeek
    if s.lead.lt(0).any():
        raise ValueError("Future booking")
    memory = source(run, "p30-memory")
    picks = memory[memory.selected & memory.format.eq("Single")].set_index("slot")
    s["choiceRank"] = s.slot.map(picks["rank"])
    s["choiceScore"] = s.slot.map(picks.score)
    air, trials, local = stations(source(run, "gatekeeper-seats"), s)
    cols = KEY + ["week","region","clearedUnits","dieHardCleared","listenerPanel","weekStartStock","fanLaunchHeads"]
    d = source(run, "single-demand-stages", cols)
    d = d[d.recordId.isin(s.index) & d.age.between(1, 6)]
    if not (d.week - d.recordId.map(s.week) + 1).eq(d.age).all():
        raise ValueError("Demand clock mismatch")
    sales = demand(d)
    index = pd.MultiIndex.from_product([s.index, range(1, 7)], names=KEY)
    if len(index.difference(sales.index)):
        raise ValueError("Missing demand week")
    weekly = sales.join(air.reindex(index, fill_value=0))
    field = source(run, "p30-field", ["record","week","age","region","sold","booking","share","label","net",
                                      "covered","preRestock","requested","shipped","inTransit","awaiting"])
    field = field[field.record.isin(s.index) & field.age.between(1, 6)].rename(columns={"record":"recordId"})
    if field.duplicated(KEY + ["region"]).any() or not (field.week - field.recordId.map(s.week) + 1).eq(field.age).all():
        raise ValueError("Field clock or duplicate")
    f = field.groupby(KEY).agg(sold=("sold","sum"), booking=("booking","first"), share=("share","first"),
                               owner=("label","first"), net=("net","first"), reports=("region","size"))
    weekly = weekly.join(f)
    if not weekly.reports.eq(7).all() or not weekly.sold.eq(weekly.priority + weekly.ordinary).all():
        raise ValueError("Stock reports and sales disagree")
    w = weekly.reset_index()
    w["week"] = w.recordId.map(s.week) + w.age - 1
    w["booked"] = (w.week - w.booking).between(0,3) & w.share.gt(0)
    w["position"] = pd.MultiIndex.from_frame(w[["recordId","week"]]).map(chart.set_index(["rec","week"]).position)
    markets = KEY + ["region"]
    regional = d.set_index(markets).join(local.reindex(d.set_index(markets).index, fill_value=0))
    regional = regional.join(field.set_index(markets)[["covered","preRestock","requested","shipped","inTransit","awaiting"]])
    regional["ordinary"] = regional.clearedUnits - regional.dieHardCleared
    regional = regional.reset_index().sort_values(["recordId","region","age"])
    previous = regional.groupby(["recordId","region"]).seats.shift(fill_value=0)
    if not regional.listenerPanel.gt(0).eq(previous.gt(0)).all():
        raise ValueError("Listener panel timing differs from previous playlist")
    return (s.reset_index().assign(seed=seed), w.assign(seed=seed), trials.reset_index().assign(seed=seed),
            regional.assign(seed=seed))


def local_comparison(titles, weekly, regional):
    """Research comparison only. Actual station counts need not be visible to a label."""
    title = ["seed","recordId"]
    key = title + ["region"]
    w = weekly[weekly.age.le(5)].sort_values("age")
    stable = w.groupby(title).owner.nunique().eq(1)
    active = w[w.age.eq(3)].set_index(title).booked
    outside = ~titles.set_index(title).firstHit.le(3)
    sample = stable & active & outside
    data = regional[regional.age.le(3)].copy()
    data["observed"] = data.weekStartStock.gt(0) & data.awaiting.eq(0) & data.covered.notna()
    history = data.groupby(key)
    x = data[data.age.eq(3)].set_index(key).copy()
    x["growing"] = x.clearedUnits.gt(data[data.age.lt(3)].groupby(key).clearedUnits.max())
    x["silent"] = history.seats.max().eq(0)
    x = x[history["observed"].sum().eq(3) & x.covered.eq(1) & x.preRestock.gt(0)
          & (x.silent | x.seats.between(1,2))].reset_index()
    x = x.merge(sample[sample].rename("included"), on=title, validate="m:1")
    # Outcomes are attached only after identifying the age-three comparison groups.
    x = x.set_index(key)
    x["added"] = regional[regional.age.eq(4)].set_index(key).adds.gt(0).reindex(x.index)
    x["change"] = regional[regional.age.eq(5)].set_index(key).ordinary.reindex(x.index) - x.ordinary
    if x[["added","change"]].isna().any().any():
        raise ValueError("Missing local outcome")
    x = x.reset_index()
    matched = x[x.growing].groupby(title + ["seats","added"]).change.mean().unstack("added")
    matched = matched.reindex(columns=[False,True]).dropna()
    matched["difference"] = matched[True] - matched[False]
    return x, matched.rename(columns={False:"noAdd", True:"add"}).reset_index()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="p30g-live")
    parser.add_argument("--seeds", type=int, nargs="+", default=[1001,2002])
    args = parser.parse_args()
    runs = [trace(args.tag, seed) for seed in args.seeds]
    titles, weekly, adds, regions = [pd.concat(parts, ignore_index=True) for parts in zip(*runs)]
    local, matched = local_comparison(titles, weekly, regions)
    detail = weekly.merge(titles[["seed","recordId","result","firstHit"]], on=["seed","recordId"], validate="m:1")
    summary = detail.groupby(["result","age"], observed=True).agg(
        records=("recordId","size"), stations=("stations","median"), regions=("regions","median"),
        ordinary=("ordinary","median"), priority=("priority","median"), net=("net","median"),
        adds=("adds","sum"), repeats=("repeats","sum")).reset_index()
    for name, data in zip(["titles","weekly","adds","regions","local","matched","summary"],
                          [titles, weekly, adds, regions, local, matched, summary]):
        print(name, len(data))
        data.to_csv(LOGS / f"{args.tag}-six-{name}.csv", index=False)


if __name__ == "__main__":
    main()
