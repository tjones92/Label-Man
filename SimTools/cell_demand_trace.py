"""Score the 105-week --demand-trace-26 Circle runs. See SingleDemandAge.md."""
import numpy as np
import pandas as pd

from cell_demand_age import chart
from cell_career_conversion import SIMLOGS, read, run_name
from cell_market_clearing import rate

KEY = ["week", "region"]
TITLE = ["week", "recordId"]
BANDS = ["1-3", "4-6", "7-12", "13-26"]


def peaks(d, c):
    # Complete calendar window even if the single retired before 26.
    x = d.groupby(["recordId", "age"]).clearedUnits.sum().unstack(fill_value=0)
    launch = d[d.age.eq(1)].groupby("recordId").week.min()
    x = x.loc[launch[launch.between(27, 80)].index]
    rank = c[c.age.between(1, 26)].groupby("recordId").position.min().reindex(x.index)
    tables = {}
    for limit in (10, 40, 100, "all"):
        y = x[x.max(axis=1).gt(0)] if limit == "all" else x[rank.le(limit)]
        peak = y.idxmax(axis=1)
        ratio = y.div(y.max(axis=1), axis=0)
        result = dict(n=len(y), peak=peak.median(), peak7_12=peak.between(7, 12).mean())
        for age in (6, 8, 10, 12, 15, 17, 20):
            result[f"age{age}"] = ratio[age].median()
        for offset in (2, 4, 6, 8):
            result[f"plus{offset}"] = np.median([ratio.loc[k, p + offset] for k, p in peak.items()
                                                  if p + offset <= 26])
        mid = y.loc[:, 7:12]
        result["throughPeak"] = mid.where(mid.columns.to_numpy() <= peak.to_numpy()[:, None], 0).sum().sum() / mid.sum().sum()
        result["past4"] = mid.where(mid.columns.to_numpy() >= peak.to_numpy()[:, None] + 4, 0).sum().sum() / mid.sum().sum()
        if limit == "all":
            demand = d[d.age.between(7, 12) & d.recordId.isin(y.index)]
            result["intentThroughPeak"] = demand.loc[demand.age.le(demand.recordId.map(peak)), "serviceableDemand"].sum() / demand.serviceableDemand.sum()
        tables[limit] = result
    return pd.DataFrame(tables).T.rename_axis("bestRankAtMost")


def post_peak_top40(c):
    """Top 40 weeks after the first best rank, including returns and zero tails."""
    rows = c[c.week.sub(c.age).add(1).between(27, 80) & c.age.between(1, 26)].sort_values("week")
    best = rows.loc[rows.groupby("recordId").position.idxmin()].set_index("recordId")
    middle = best[best.position.between(11, 40)]
    after = rows.position.le(40) & rows.week.gt(rows.recordId.map(middle.week))
    return after.sum() / len(middle) if len(middle) else np.nan


def audit_pool(d, overlap=1):
    # Only launches with a complete purchase history. The trace captures
    # cumulative Fan and Like purchases after that week's settlement.
    rows = d[d.week.ge(d.age) & d.soundContinuity.gt(0)].sort_values("week")
    groups = rows.groupby(["recordId", "region"])
    prior = (groups.clearedUnits.cumsum() - rows.clearedUnits
             - groups.fanPurchasedToDate.shift(fill_value=0)
             - groups.likePurchasedToDate.shift(fill_value=0))
    remaining = (rows.awareBuyers - overlap * prior.clip(lower=0)).clip(lower=0)
    # Float telemetry is rounded. Allow a unit of reconstruction error.
    if (rows.fanAnonymousRaw > remaining + 1).any():
        raise ValueError("Anonymous demand exceeds reconstructed buyer pool")
    return rows.loc[rows.week.gt(52), "fanAnonymousRaw"].sum() / d.loc[d.week.gt(52), "fanAnonymousRaw"].sum()


def screen(plateau, seed):
    run = f"demand26-{plateau}-requests-{seed}"
    m = read(run, "market-clearing-weekly").rename(columns={"regionId": "region"}).set_index(KEY)
    checks = ["inventoryViolationCount", "allocationViolationCount", "reconciliationDelta", "settlementDelta"]
    if (len(m) != 105 * 7 or not m.index.is_unique or not m[checks].eq(0).all().all()
            or (SIMLOGS / f"{run}-errors.log").stat().st_size):
        raise ValueError(run)
    c = chart(run)
    overlap = {"bounded": 1, "half": .5, "30-half": .5}.get(plateau)
    pool_cols = ["soundContinuity", "fanPurchasedToDate", "likePurchasedToDate"] if overlap else []
    d = read(run, "single-demand-stages", KEY + pool_cols + """recordId age rawDemand serviceableDemand clearedUnits
        fanAnonymousRaw fanRaw likeRaw dieHardIntent dieHardCleared purchaseExposure exhaustion
        awareBuyers fitExposureAge""".split())
    if d.duplicated(KEY + ["recordId"]).any() or not d.age.between(1, 26).all():
        raise ValueError("Invalid demand rows")
    p = peaks(d, c)
    # Same-seed control check against the existing five-year world.
    if plateau == 20:
        ref = chart(run_name("circle", seed))
        if not c.equals(ref[ref.week.le(105)]):
            raise ValueError("Original Circle chart diverged " + run)
    new = c.groupby("recordId").week.transform("min").eq(c.week)
    counts = {"postPeak40": post_peak_top40(c)}
    if pool_cols:
        counts["poolCoverage"] = audit_pool(d, overlap)
    for rank in (10, 40, 100):
        entries = c[c.position.le(rank)].groupby("recordId").week.min()
        counts[f"new{rank}"] = entries.gt(52).sum() / 53
        counts[f"young{rank}"] = c[c.position.le(rank) & c.age.le(6) & c.week.gt(52)].shape[0] / 53
    counts["lateDebuts"] = c[new & c.week.gt(52)].age.between(7, 12).mean()
    counts["firstBy6"] = (new & c.week.gt(52) & c.age.le(6)).sum() / 53
    # All releases in this launch window have 26 calendar weeks of follow-up.
    entrants = c[c.week.sub(c.age).add(1).between(27, 80) & c.age.le(26)]
    lengths = entrants.groupby("recordId").agg(best=("position", "min"), life=("week", "size"))
    for lo, hi in ((1, 10), (11, 40), (41, 100)):
        life = lengths.loc[lengths.best.between(lo, hi), "life"]
        counts[f"life{lo}to{hi}"] = life.mean()
    # Score a full year of sales with the first year washed out.
    d = d[d.week.gt(52)].copy()
    m = m[m.index.get_level_values("week") > 52].copy()
    sold = d.groupby(TITLE).clearedUnits.sum()
    check = c[c.age.between(1, 26) & c.week.gt(52)].set_index(TITLE)
    if not check.unitsThisWeek.eq(sold.reindex(check.index)).all():
        raise ValueError("Chart did not reconcile")
    prev = c.assign(week=c.week + 1).set_index(TITLE).position
    d = d.join(prev.rename("prev"), on=TITLE)
    d["band"] = pd.cut(d.age, [0, 3, 6, 12, 26], labels=BANDS)
    d["previous40"] = d.prev.le(40)
    d["lateFit"] = d.fitExposureAge.gt(1) & d.fitExposureAge.le(d.age)
    d["ordinary"] = d.serviceableDemand - d.dieHardCleared
    # Fixed-purse sensitivity: replace the rank weight in ordinary allocation
    # with the off-chart weight only for incumbent top 40 singles aged 7-12.
    # This is a change of allocation weights, not reconstructed inventory.
    off = d.loc[d.rawDemand.gt(0) & d.purchaseExposure.gt(0), "purchaseExposure"].min()
    target = d.age.between(7, 12) & d.previous40
    d["cut"] = d.ordinary * (1 - off / d.purchaseExposure.clip(lower=off)).where(target, 0)
    m["priority"] = d.groupby(KEY).dieHardCleared.sum()
    m["cut"] = d.groupby(KEY).cut.sum()
    m["base"] = rate(m.clearedSingleUnits, m.serviceableSingleIntent, m.priority)
    m["alt"] = rate(m.clearedSingleUnits, m.serviceableSingleIntent - m.cut, m.priority)
    d = d.join(m[["base", "alt"]], on=KEY)
    d["delta"] = (d.ordinary - d.cut) * d.alt - d.ordinary * d.base
    remaining = m.serviceableSingleIntent - d.groupby(KEY).serviceableDemand.sum()
    if (remaining.lt(0).any() or (d.groupby(KEY).delta.sum() + remaining * (m.alt - m.base)).abs().max() > 1e-5
            or (d.ordinary * d.base + d.dieHardCleared - d.clearedUnits).abs().max() > 1):
        raise ValueError("Budget mismatch")
    launch = read(run, "single-launch-quality", ["singleId", "careerState"]).set_index("singleId")
    rookie = d.recordId.map(launch.careerState).eq("NewSigning") & d.age.le(6)
    counts["newSigned"] = d.loc[rookie, "clearedUnits"].sum() / 53
    counts["rookieTitles"] = d.loc[rookie, "recordId"].nunique()
    counts["newGain"] = d.loc[rookie, "delta"].sum() / 53
    counts["weekly"] = m.clearedSingleUnits.sum() / 53
    counts["off"] = off
    counts["maxExposure"] = d.purchaseExposure.max()
    counts["incumbentLoss"] = d.loc[target, "delta"].sum() / 53
    counts["youngGain"] = d.loc[d.age.le(6), "delta"].sum() / 53
    # Gross anonymous demand implied by replacing only the direct multiplier,
    # holding local scale, awareness, realised fit and all other inputs fixed.
    d["offRaw"] = d.fanAnonymousRaw * off / d.purchaseExposure.clip(lower=off)
    d["noExhaustionRaw"] = d.fanAnonymousRaw / d.exhaustion.where(d.exhaustion.gt(0), 1)
    d["aware"] = d.awareBuyers * d.serviceableDemand
    for col in ("purchaseExposure", "exhaustion", "previous40", "lateFit"):
        d[col] = d[col] * d.serviceableDemand
    cols = ["rawDemand", "serviceableDemand", "clearedUnits", "fanAnonymousRaw", "fanRaw", "likeRaw",
            "dieHardIntent", "dieHardCleared", "purchaseExposure", "exhaustion", "previous40", "lateFit", "delta"]
    measures = cols + ["offRaw", "noExhaustionRaw", "aware"]
    b = pd.concat([d.groupby("band", observed=True)[measures].sum(),
                   d.groupby("age")[measures].sum().rename(index=lambda a: f"w{a}")]).rename_axis("band")
    if not np.allclose(b.iloc[:4].sum(), b.iloc[4:].sum()):
        raise ValueError("Age bands do not reconcile")
    b["aware"] /= b.serviceableDemand
    b["offRaw"] /= b.fanAnonymousRaw
    b["noExhaustionRaw"] /= b.fanAnonymousRaw
    for col in ("purchaseExposure", "exhaustion", "previous40", "lateFit"):
        b[col] /= b.serviceableDemand
    b["cohortRatio"] = b[["fanAnonymousRaw", "fanRaw", "likeRaw", "dieHardIntent"]].sum(axis=1) / b.rawDemand
    b["anon"] = b.fanAnonymousRaw / (b.rawDemand * b.cohortRatio)
    for col, total in [("rawDemand", "rawSingleDemand"), ("serviceableDemand", "serviceableSingleIntent"),
                       ("clearedUnits", "clearedSingleUnits")]:
        b[col + "Share"] = b[col] / m[total].sum()
        b[col] /= 53
    b["delta"] /= 53
    b["dieHardCleared"] /= 53
    b["fill"] = b.clearedUnits / b.serviceableDemand
    b = b.drop(columns=["fanAnonymousRaw", "fanRaw", "likeRaw", "dieHardIntent"])
    return b, p, pd.Series(counts)


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--experiments", action="store_true", help="Include #30 and bounded buyers at #20")
    modes.add_argument("--buyers", action="store_true", help="Compare half and full owner overlap at #20")
    modes.add_argument("--combined", action="store_true", help="Compare #20 and #30 with and without half overlap")
    args = parser.parse_args()
    arms, prefix = (20, 40), "demand26"
    if args.experiments:
        arms, prefix = (20, 30, 40, "bounded"), "demand26-experiments"
    elif args.buyers:
        arms, prefix = (20, "half", "bounded"), "demand26-buyers"
    elif args.combined:
        arms, prefix = (20, 30, "half", "30-half"), "demand26-combined"
    data = {(r, s): screen(r, s) for r in arms for s in (1001, 2002)}
    if args.combined:
        for seed in (1001, 2002):
            for control, treatment in ((20, "half"), (30, "30-half")):
                weights = ["off", "maxExposure"]
                if not data[control, seed][2][weights].equals(data[treatment, seed][2][weights]):
                    raise ValueError(f"Retail weights differ for {treatment}, seed {seed}")
    index_name = "plateau" if prefix == "demand26" else "arm"
    for i, name in enumerate(["bands", "peaks", "charts"]):
        result = pd.concat({k: v[i] for k, v in data.items()}, names=[index_name, "seed"])
        if i == 2:
            result = result.unstack()
        print((result.groupby(level=[0, 1]).head(4) if i == 0 else result).round(4).to_string())
        result.to_csv(SIMLOGS / f"{prefix}-{name}.csv")
