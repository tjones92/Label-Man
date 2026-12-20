"""Compare single intent at the same reach, fan response, stock and shelf capacity."""
import numpy as np
import pandas as pd

from fan_attachment_screen import read, score


def measure(seed):
    run = f"f3-matched-intent-attachment-{seed}"
    archive = f"f3-discovery-audit-attachment-{seed}"
    chart_columns = ["week", "recordId", "currentPosition", "unitsThisWeek", "chartPoints"]
    pd.testing.assert_frame_equal(read(run, "records", chart_columns), read(archive, "records", chart_columns))
    launches, guards = score(run, 53, 5)
    assert guards["allocation violations"] == guards["inventory violations"] == 0
    cohort = launches[launches.priors.eq("2-3")]

    columns = [
        "recordId", "age", "rawDemand", "serviceableDemand", "likeRaw", "coldLikeRaw",
        "floorStrangerRaw", "floorColdLikeRaw", "legacyFollowerIntent", "salesJitter",
        "intentLimit", "grantLimit",
    ]
    demand = read(run, "single-demand-stages", columns)
    demand = demand[demand.recordId.isin(cohort.rec)].copy()
    keys = ["week", "recordId", "region", "likePurchasedToDate", "rawDemand", "serviceableDemand", "clearedUnits"]
    pd.testing.assert_frame_equal(read(run, "single-demand-stages", keys), read(archive, "single-demand-stages", keys))

    def serviceable(raw):
        # The regular intent is rounded after jitter. The legacy grant joins after that step.
        rounded = np.rint(np.minimum(raw, demand.intentLimit).astype("float32") * demand.salesJitter.astype("float32"))
        return np.minimum(rounded, demand.grantLimit)

    baseline = serviceable(demand.rawDemand)

    cold = demand.rawDemand - demand.likeRaw + demand.coldLikeRaw
    cold_with_floor = demand.rawDemand - demand.likeRaw + demand.floorColdLikeRaw + demand.floorStrangerRaw
    rung_with_floor = demand.rawDemand + demand.floorStrangerRaw

    def grant(base):
        return np.minimum(np.floor(demand.legacyFollowerIntent), (demand.grantLimit - base).clip(lower=0))

    demand["base before promotion"] = baseline
    demand["recorded after promotion"] = demand.serviceableDemand
    demand["rungs over cold"] = baseline - serviceable(cold)
    demand["grant on cold"] = grant(serviceable(cold))
    demand["floor on rungs"] = serviceable(rung_with_floor) - baseline
    demand["floor on cold"] = serviceable(cold_with_floor) - serviceable(cold)
    demand["legacy package over rungs"] = (
        serviceable(cold_with_floor) + grant(serviceable(cold_with_floor)) - baseline
    )
    demand["conversion raw"] = demand.likeRaw - demand.coldLikeRaw
    metrics = [
        "conversion raw", "legacyFollowerIntent", "base before promotion", "recorded after promotion", "rungs over cold", "grant on cold",
        "floor on rungs", "floor on cold", "legacy package over rungs",
    ]
    results = demand.groupby("age")[metrics].sum()
    floor_eligible = demand.groupby("recordId").floorStrangerRaw.max().gt(0).sum()
    return results, len(cohort), floor_eligible


if __name__ == "__main__":
    total = None
    release_count = 0
    for seed in (1001, 2002):
        counts, size, floor_eligible = measure(seed)
        total = counts if total is None else total + counts
        release_count += size
        print(f"Seed {seed}, {size} launches, {floor_eligible} with a binding recent-hit floor")
        print((counts / size).round(1).to_string())
    print(f"Both seeds, {release_count} launches, units of pre-purse intent per release")
    print((total / release_count).round(1).to_string())
