"""Run after promotion30_retention.py to measure regional contact at review."""
import pandas as pd
from promotion30_retention import LOGS


def exposure(item):
    seed, trials = item
    cols = ["week","recordId","region","listenerPanel","potentialAudience"]
    demand = pd.read_csv(LOGS / f"p31D-live-requests-{seed}-single-demand-stages.csv.gz",
                         usecols=cols).rename(columns={"region":"regionId"})
    # Demand settles before the meeting, so the seat first feeds the next close.
    demand.week -= 1
    retired = pd.read_csv(LOGS / f"p31D-live-requests-{seed}-retirement.csv.gz")
    retired = retired.loc[retired.status.eq("retired"), ["week","recordId"]]
    trials = trials.merge(retired.assign(week=retired.week-1, retiredNext=True),
                          on=["week","recordId"], how="left", validate="m:1")
    return trials.merge(demand, how="left", on=["week","recordId","regionId"], validate="m:1")


if __name__ == "__main__":
    from concurrent.futures import ThreadPoolExecutor
    import numpy as np
    rows = pd.read_csv(LOGS / "p31D-retention.csv", low_memory=False)
    with ThreadPoolExecutor(3) as workers:
        data = pd.concat(workers.map(exposure, rows[rows.reviewable].groupby("seed")))
    data["contactShare"] = -np.expm1(-3 * data.listenerPanel)
    data.to_csv(LOGS / "p31D-exposure.csv", index=False)
    print(data.groupby(["group","age","kept"]).contactShare.agg(["size","count","median","min","max"]))


    moved = data[data.group.eq("move")].copy()
    moved["rising"] = moved.reviewSales.gt(moved.sold)
    moved["bothFilled"] = moved.filled.eq(2)
    if not (moved.reviewSales.isna() == moved.retiredNext.eq(True)).all():
        raise ValueError("Unexplained missing sales report")
    print(moved.groupby("kept").agg(reports=("reviewSales","count"), rising=("rising","sum"),
          medianSales=("reviewSales","median"), full=("bothFilled","sum"), later=("next4","count")))
    print(data[data.saved & data.observed2].next2.fillna("absent").value_counts())
