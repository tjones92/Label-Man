"""Audit Circle and Confirm singles allocation and reclassify priority at fixed demand."""
import numpy as np
import pandas as pd

from cell_career_conversion import ARMS, SEEDS, SIMLOGS, read, run_name

KEY = ["week", "region"]
OUT = SIMLOGS / "cell-clearing"


def rate(units, service, first):
    if ((first < 0) | (first > units) | (units > service) | (service <= first)).any():
        raise ValueError("Invalid regional budget")
    return (units - first) / (service - first)


def advantage(ordinary, demoted, original, revised):
    # Actual minus counterfactual. Existing ordinary buyers lose the rate
    # increase while demoted orders lose their guarantee.
    return demoted * (1 - revised) - ordinary * (revised - original)


def audit(arm, seed, targets):
    name = run_name(arm, seed)
    m = read(name, "market-clearing-weekly").rename(columns={"regionId": "region"}).set_index(KEY)
    checks = ["inventoryViolationCount", "allocationViolationCount", "reconciliationDelta", "settlementDelta"]
    if (not m.index.is_unique or len(m) != 260 * 7 or not m[checks].eq(0).all().all()
            or (SIMLOGS / f"{name}-errors.log").stat().st_size):
        raise ValueError(name)
    d = read(name, "single-demand-stages", KEY + "recordId age serviceableDemand clearedUnits dieHardCleared".split())
    launch = read(name, "single-launch-quality", ["singleId", "careerState"]).set_index("singleId")
    chart = read(name, "records", "recordId week currentPosition weeksSinceRelease unitsThisWeek".split())
    chart = chart[chart.week.gt(0) & chart.currentPosition.between(1, 100)]
    if (len(chart) != 26000 or chart.duplicated(["week", "currentPosition"]).any()
            or d.duplicated(KEY + ["recordId"]).any() or not d.age.between(1, 6).all()
            or d.dieHardCleared.gt(d.clearedUnits).any() or d.clearedUnits.gt(d.serviceableDemand).any()):
        raise ValueError("Invalid title ledger")
    d["ordinary"] = d.serviceableDemand - d.dieHardCleared
    d["late"] = d.dieHardCleared.where(d.age.ge(4), 0)
    g = d.groupby(KEY)
    m["first"] = g.dieHardCleared.sum()
    m["late"] = g.late.sum()
    m["older"] = m.serviceableSingleIntent - g.serviceableDemand.sum()
    m["olderSold"] = m.clearedSingleUnits - g.clearedUnits.sum()
    if (m[["first", "late", "older", "olderSold"]].isna().any().any()
            or not m.olderSold.between(0, m.older).all()):
        raise ValueError("Missing regional demand or impossible residual")
    m["ordinary"] = m.serviceableSingleIntent - m["first"]
    m["ordinarySold"] = m.clearedSingleUnits - m["first"]
    for col, priority in [("actual", m["first"]), ("equal", 0 * m["first"]),
                          ("noLate", m["first"] - m.late)]:
        m[col] = rate(m.clearedSingleUnits, m.serviceableSingleIntent, priority)
    # Sensitivity only. Keep all priorities, but reduce the weight of demand
    # past age six by 10% in the proportional allocation.
    discount = np.where(m.index.get_level_values("week") > 52, .1, 0)
    m["lessOlder"] = rate(m.clearedSingleUnits, m.serviceableSingleIntent - discount * m.older, m["first"])
    d = d.join(m[["actual", "equal", "noLate", "lessOlder"]], on=KEY)
    d["recentGain"] = d.ordinary * (d.lessOlder - d.actual)
    m["recentGain"] = m.older * (m.actual - (1 - discount) * m.lessOlder)
    if (d.groupby(KEY).recentGain.sum() - m.recentGain).abs().max() > 1e-5:
        raise ValueError("Age sensitivity changed the regional budget")
    d["error"] = (d.clearedUnits - d.dieHardCleared - d.actual * d.ordinary).abs()
    if d.error.isna().any() or d.error.max() > 2:
        raise ValueError("Ordinary allocation differs from recorded sales")
    m["maxError"] = d.groupby(KEY).error.max()
    for col, alt, demoted in [("priorityNet", "equal", "dieHardCleared"), ("lateNet", "noLate", "late")]:
        d[col] = advantage(d.ordinary, d[demoted], d.actual, d[alt])
        m[col] = advantage(m.older, 0, m.actual, m[alt])
        if (d.groupby(KEY)[col].sum() + m[col]).abs().max() > 1e-5:
            raise ValueError("Regional sales changed under reallocation")
    m["redirected"] = m["first"] * (1 - m.equal)
    m["lateRedirected"] = m.late * (1 - m.noLate)
    m["held"] = np.rint(m.baseCapacity / 1.12)
    m["ceiling"] = np.floor(.95 * m.held)
    m["atCeiling"] = m.singleFormatBudget.eq(m.ceiling)
    m["spill"] = m.clearedSingleUnits - m.localClearedSingleUnits
    m = m.reset_index()
    d["career"] = d.recordId.map(launch.careerState).fillna("Unknown")
    d["target"] = d.recordId.isin(targets)
    d["hasPriority"] = d.groupby("recordId").dieHardCleared.transform("sum").gt(0)
    d["ageBand"] = np.where(d.age.le(3), "1-3", "4-6")
    # Only the first six ages have regional title rows. The national Hot 100
    # supplies actual sales, but no regional demand split, for older titles.
    chart["band"] = pd.cut(chart.weeksSinceRelease, [0, 3, 6, 12, 26, np.inf],
                           labels=["1-3", "4-6", "7-12", "13-26", "27+"])
    chart["rank"] = pd.cut(chart.currentPosition, [0, 10, 40, 100], labels=["1-10", "11-40", "41-100"])
    recent = chart[chart.weeksSinceRelease.le(6)].set_index(["week", "recordId"])
    sold = d.groupby(["week", "recordId"]).clearedUnits.sum()
    if not recent.unitsThisWeek.eq(sold.reindex(recent.index)).all():
        raise ValueError("Chart does not reconcile to regional sales")
    for frame in (m, d, chart):
        frame["arm"], frame["seed"] = arm, seed
        frame["yearIndex"] = (frame.week - 1) // 52 + 1
    by = ["arm", "seed", "yearIndex"]
    totals = d.groupby(by + ["ageBand", "career", "target", "hasPriority"])[
        ["serviceableDemand", "clearedUnits", "dieHardCleared", "ordinary", "priorityNet", "lateNet", "recentGain"]].sum()
    ranks = chart.groupby(by + ["band", "rank"], observed=True).unitsThisWeek.sum()
    return m, totals.reset_index(), ranks.reset_index()


def report(m, titles, charts):
    for suffix, frame in [("regions", m), ("titles", titles), ("chart", charts)]:
        frame.to_csv(f"{OUT}-{suffix}.csv", index=False)
    annual = m.groupby("yearIndex").sum(numeric_only=True)
    annual["fill"] = annual.ordinarySold / annual.ordinary
    annual["equalFill"] = annual.clearedSingleUnits / annual.serviceableSingleIntent
    print(annual[["fill", "equalFill", "atCeiling", "spill"]].to_string())
    m, titles, charts = [x[x.yearIndex.ge(2)] for x in (m, titles, charts)]
    print("Years 2-5, weekly national means")
    fields = """baseCapacity held ceiling singleFormatBudget rawSingleDemand serviceableSingleIntent
                clearedSingleUnits first late ordinary ordinarySold redirected lateRedirected
                older olderSold priorityNet lateNet spill recentGain""".split()
    weekly = m[fields].sum() / (len(m) / 7)
    print(weekly.round(2).to_string())
    print("Fully budgeted region-weeks", m.atCeiling.sum(), "of", len(m))
    for key in ["region", "arm"]:
        g = m.groupby(key)[fields].sum()
        rates = pd.DataFrame(dict(fill=g.ordinarySold / g.ordinary,
                                  equalFill=g.clearedSingleUnits / g.serviceableSingleIntent,
                                  priorityShare=g["first"] / g.clearedSingleUnits,
                                  olderShare=g.older / g.serviceableSingleIntent))
        rates.to_csv(f"{OUT}-{key}-rates.csv")
        print(rates.round(4).to_string())
    print("max allocation error", m.maxError.max())
    shares = charts.groupby(["band", "rank"], observed=True).unitsThisWeek.sum().unstack() / m.clearedSingleUnits.sum()
    shares["total"] = shares.sum(axis=1)
    shares.to_csv(f"{OUT}-shares.csv")
    print(shares.round(5).to_string())
    for key in ("ageBand", "career", "target"):
        result = titles.groupby(key)[["serviceableDemand", "clearedUnits", "dieHardCleared",
                                     "priorityNet", "lateNet", "recentGain"]].sum()
        result["share"] = result.clearedUnits / m.clearedSingleUnits.sum()
        result["netPct"] = 100 * result.priorityNet / result.clearedUnits
        result["gainPct"] = 100 * result.recentGain / result.clearedUnits
        print(result.round(4).to_string())
    new = titles[titles.career.eq("NewSigning")].groupby("hasPriority")
    print(new[["clearedUnits", "priorityNet", "lateNet"]].sum().round().to_string())


if __name__ == "__main__":
    # Run cell_conversion_threshold.py first for the fully exposed ordinary cohort.
    sample = pd.read_csv(SIMLOGS / "cell-conversion-thresholds.csv")
    runs = []
    for arm in ARMS:
        for seed in SEEDS:
            print(arm, seed, flush=True)
            targets = sample[sample.arm.eq(arm) & sample.seed.eq(seed)].recordId
            runs.append(audit(arm, seed, targets))
    report(*(pd.concat(parts, ignore_index=True) for parts in zip(*runs)))
