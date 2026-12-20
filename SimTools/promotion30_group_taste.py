"""Compare independent purchase taste settings. Never align post-treatment record IDs."""
import argparse
import pandas as pd

from career30_screen import event_chart, read_sim, score
from promotion30 import chart_results
from promotion30_isolation import accounts, openings
from promotion30_meeting import LOGS, source
from promotion30_six import cohort


def exposure(d):
    if d.duplicated(["recordId","region"]).any() or not d.groupby("recordId").size().eq(7).all():
        raise ValueError("Incomplete age-six exposure")
    arrived = d.fitExposureAge.between(1,6)
    return dict(observed=d.recordId.nunique(), held=d.fitExposureAge.gt(0).sum(), arrived=arrived.sum(),
                requests=(arrived & d.fitExposureCause.str.contains("request",na=False)).sum(),
                spreadTitles=d.loc[arrived,"recordId"].nunique())


def study(tag, seed, variance, evidence=False, strong=False):
    run, chart, _, draws = read_sim(tag,seed,{tag:tag})
    log = (LOGS / f"{run}.log").read_text(encoding="utf8")
    if ("CELL_STRONG_AFFINITY on" in log) != strong:
        raise ValueError(f"Wrong affinity profile in {run}")
    if ("REGIONAL_FIT_EVIDENCE on" in log) != evidence or "REGIONAL_FIT_EXPOSURE on" not in log:
        raise ValueError(f"Wrong spread profile in {run}")
    if f"CELL_EXPERIMENT relationships=True groupDraws=True enthusiasm=True requestCutoff=True variance={variance}\n" not in log:
        raise ValueError(f"Wrong variance or cell profile in {run}")
    summary = chart_results(chart,tag,seed)
    events = score(event_chart(chart),tag,seed,"event")
    for metric in ["multiEntries","multiMid","multiTen","advance2","eligible2"]:
        summary["event_"+metric] = events[metric]
    launches = source(run,"single-launch-quality")
    d = source(run,"single-demand-stages",["age","recordId","region","fitExposureAge","fitExposureCause"])
    d = d[d.age.eq(6) & d.recordId.isin(launches.loc[launches.week.between(2,79),"singleId"])]
    summary["issued"] = launches.week.between(2,79).sum()
    if d.empty:
        raise ValueError("No age-six observations")
    summary.update(exposure(d))
    summary.update(variance=variance,evidence=evidence,strong=strong)
    follow = cohort(chart, launches)
    follow["national"] = follow.index.map(draws)
    if follow.national.isna().any():
        raise ValueError("Missing national draw")
    for name, group in [("follow",follow), ("low",follow[follow.national.lt(-.5)]),
                        ("moderate",follow[follow.national.between(-.5,.5)]), ("high",follow[follow.national.gt(.5)])]:
        summary.update({name+"Launches":len(group),name+"Middle":group.result.eq("11-40").sum(),
                        name+"Hits":group.peak.le(40).sum(),name+"Top10":group.peak.le(10).sum()})
        summary.update({name+k[0].upper()+k[1:]:v for k,v in exposure(d[d.recordId.isin(group.index)]).items()})
    row, _, _, _, membership = accounts(run,tag,seed)
    for key in ["net","pretaxEarnings","SingleNet","AlbumNet","campaigns","MajorSigned","MajorSingle52"]:
        summary[key] = row[key]
    ledger = source(run,"market-revenue")
    singles = ledger[ledger.period.eq("weekly") & ledger.releaseFormat.eq("Single")]
    summary["singleUnits"] = singles[singles.labelTier.eq("All")].totalMarketUnits.sum()
    if summary["singleUnits"] != singles[singles.labelTier.ne("All")].totalMarketUnits.sum():
        raise ValueError("Industry unit totals do not reconcile")
    summary["launches"] = len(launches)
    return summary, openings(run), membership


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="p30n-groupTaste")
    parser.add_argument("--control", default="p30g-live")
    parser.add_argument("--variance", type=float, default=.60)
    parser.add_argument("--evidence", action="store_true")
    parser.add_argument("--strong", action="store_true")
    parser.add_argument("--seeds", nargs="+", type=int, default=[1001,2002])
    args = parser.parse_args()
    rows = []
    for seed in args.seeds:
        base, records, artists = study(args.control,seed,.25)
        alternative, opening, roster = study(args.tag,seed,args.variance,args.evidence,args.strong)
        pd.testing.assert_frame_equal(records,opening)
        pd.testing.assert_frame_equal(artists,roster)
        rows.extend([base,alternative])
    out = pd.DataFrame(rows)
    out.to_csv(LOGS / f"{args.tag}-study.csv",index=False)
    print(out[["arm","seed","multiEntries","multiMid","multiTen","multiDeep","eligible2","advance2","acts6"]].to_string(index=False))


if __name__ == "__main__":
    main()
