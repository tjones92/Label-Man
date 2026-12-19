"""Trace trial outcomes within each archived Promotion 30 visit world."""
from pathlib import Path
import pandas as pd

LOGS = Path(__file__).resolve().parents[1] / "SimLogs"
KEY = ["week", "stationId", "recordId"]


def trace(seed):
    prefix = LOGS / f"p31D-live-requests-{seed}"
    def read(name, cols=None):
        return pd.read_csv(f"{prefix}-{name}.csv.gz", usecols=cols)

    seats = read("gatekeeper-seats")
    visits = read("p30-visits").query("won == 1").rename(
        columns={"station": "stationId", "record": "recordId"})
    trials = seats[seats.source.isin(["trial", "name-trial"])].merge(
        visits[KEY + ["arm"]], how="left", on=KEY, validate="1:1")
    if trials.arm.count() != len(visits):
        raise ValueError("Visit win outside trial seats")
    trials["group"] = trials.arm.fillna(trials.source)
    trials["seed"] = seed
    trials["reviewable"] = trials.week < seats.week.max()
    requests = read("listener-requests")
    for lag in (1, 2, 4):
        future = seats[KEY + ["source"]].rename(columns={"source": f"next{lag}"})
        trials = trials.merge(future.assign(week=future.week-lag), how="left", on=KEY, validate="1:1")
        trials[f"observed{lag}"] = trials.week + lag <= seats.week.max()
    trials = trials.merge(requests.assign(week=requests.week-1), how="left", on=KEY, validate="1:1")
    trials["checked"] = trials.expectedRequests.notna()
    trials["kept"] = trials.next1.notna()
    trials["ranked"] = trials.next1.eq("graduated")
    trials["saved"] = trials.kept & trials.checked & trials.seatWithoutRequests.isna()
    field = read("p30-field", ["week","region","record","sold","preRestock","panel"]).rename(
        columns={"region":"regionId","record":"recordId"})
    market = ["week","regionId","recordId"]
    field["salesRank"] = field.groupby(market[:2]).sold.rank(method="min", ascending=False)
    trials = trials.merge(field, on=market, how="left", validate="m:1")
    trials = trials.merge(field[market+["sold"]].assign(week=field.week+1).rename(
        columns={"sold":"before"}), on=market, how="left", validate="m:1")
    close = field[market + ["sold","salesRank","preRestock"]].rename(
        columns={"sold":"reviewSales","salesRank":"reviewRank","preRestock":"reviewStock"})
    trials = trials.merge(close.assign(week=close.week-1), on=market, how="left", validate="m:1")
    slots = seats[seats.source.isin(["trial","name-trial","request-continued"])].groupby(
        KEY[:2]).size().rename("filled").reset_index()
    trials = trials.merge(slots.assign(week=slots.week-1), on=KEY[:2], how="left", validate="m:1")
    trials["filled"] = trials.filled.fillna(0).where(trials.reviewable)
    if not trials.loc[trials.reviewable, "checked"].equals(
            trials.loc[trials.reviewable, "source"].eq("name-trial")):
        raise ValueError("Unexpected request coverage")
    if trials.filled.max() > 2 or seats.week.max() != 105:
        raise ValueError("Unexpected playlist profile or horizon")
    return trials


if __name__ == "__main__":
    rows = pd.concat([trace(s) for s in (5101,5202,5303,5404,5505,5606)], ignore_index=True)
    rows.to_csv(LOGS / "p31D-retention.csv", index=False)
    reviewed = rows[rows.reviewable]
    print(reviewed.groupby("group").agg(n=("week","size"), checked=("checked","sum"),
        kept=("kept","sum"), ranked=("ranked","sum"), saved=("saved","sum")))
    print(pd.crosstab([reviewed.group, reviewed.age], reviewed.next1.fillna("absent")))
    print(reviewed[reviewed.group.eq("move")].groupby("seed").kept.agg(["size","sum"]))

