"""Compare second-year chart entries and diagnose release demand on the saved affinity runs."""
import numpy as np
import pandas as pd

from cell_fame_screen import BASE, SEEDS, SIMLOGS, launches, read
from fame_scorer import entries


def benchmark(chart, source):
    # Include opening inventory in prior counts. Give every debut 13 chart weeks.
    e = entries(chart)
    e = e[e.debut_week.between(53, 93)].set_index("rec")
    span = chart[(chart.week - chart.rec.map(e.debut_week)).between(0, 12)]
    e["best"] = span.groupby("rec").position.min()
    e["weeks40in13"] = span.position.le(40).groupby(span.rec).sum()
    peaks = span[span.position.eq(span.rec.map(e.best))]
    e["peakAge"] = peaks.groupby("rec").week.min() - e.debut_week + 1
    first = span[span.position.le(40)].groupby("rec").week.min()
    e["hitAge"] = first - e.debut_week + 1
    e["source"] = source
    e["hit"] = e.best.le(40)
    e["middle"] = e.best.between(11, 40)
    e["strong"] = e.debut.le(60)
    return e


def configuration(arm):
    suffix = {"control": "", "sustain": "-sustain-fixed", "calls": "-calls-retry"}.get(arm, "-" + arm)
    return BASE + "0.25-affinity" + suffix


def diagnose(seed, arm="control"):
    config = configuration(arm)
    run = f"followup-cell-mh067-{config}-requests-{seed}"
    chart = read(run, "records", ["recordId", "artistId", "week", "currentPosition", "chartPoints"])
    chart = chart[chart.currentPosition.between(1, 100)].rename(
        columns=dict(recordId="rec", artistId="act", currentPosition="position"))
    if chart.week.max() != 105:
        raise ValueError(run)
    e = benchmark(chart, "sim")
    e["seed"] = seed
    d = launches(config, seed, "affinity")
    hits = chart[chart.position.le(40)].sort_values("week").drop_duplicates("rec")
    by_act = hits.groupby("act").week.apply(list)
    d["prior"] = [np.searchsorted(by_act.get(a, []), w) for a, w in zip(d.artistId, d.week)]
    d = d[d.prior.gt(0)].copy()
    d["lift"] = 100 * (d.live / d.plain - 1)
    d["entered"] = d.peak.notna()
    requests = read(run, "listener-requests", ["recordId", "week", "supported"])
    requests = requests[(requests.week - requests.recordId.map(d.week)).between(0, 3)]
    d["tested"] = d.index.isin(requests.recordId)
    d["supported"] = d.index.isin(requests[requests.supported.eq(1)].recordId)
    cutoff = chart[chart.position.eq(40)].set_index("week").chartPoints
    span = chart[(chart.week - chart.rec.map(d.week)).between(0, 25)]
    d["ratio"] = (span.chartPoints / span.week.map(cutoff)).groupby(span.rec).max()
    cols = ("potentialAudience fanLaunchHeads likeLaunchHeads dieHardIntent dieHardCleared "
            "fanRaw likeRaw fanAnonymousRaw rawDemand serviceableDemand clearedUnits weekStartStock awareBuyers").split()
    data = read(run, "single-demand-stages", ["recordId", "age", "knowsShare", "soundContinuity",
                                            "region", "fanPurchasedToDate", "clearedFanUnits", *cols])
    data = data[data.recordId.isin(d.index) & data.age.between(1, 26)].copy()
    if (data.fanPurchasedToDate.gt(data.fanLaunchHeads + .01).any() or
            data.dieHardCleared.gt(data.clearedUnits).any() or data.clearedUnits.gt(data.weekStartStock).any()):
        raise ValueError("Fan or stock limit exceeded")
    bought = data.sort_values("age").groupby(["recordId", "region"]).clearedFanUnits.cumsum()
    if (data.fanPurchasedToDate - bought).abs().max() > .05:
        raise ValueError("Regional fan settlement did not reconcile")
    d["fanUptake"] = data.groupby("recordId").clearedFanUnits.sum() / data[data.age.eq(1)].groupby("recordId").fanLaunchHeads.sum()
    after = span[span.week.ge(span.rec.map(d.week) + 6) & span.position.le(40)]
    d["hitAfterSix"] = d.index.isin(after.rec)
    data["known"] = data.knowsShare * data.potentialAudience
    d["continuity"] = data.groupby("recordId").soundContinuity.first()
    weekly = data.groupby(["recordId", "age"])[cols + ["known"]].sum().reset_index()
    weekly["knownPct"] = 100 * weekly.known / weekly.potentialAudience
    weekly["awarePct"] = 100 * weekly.awareBuyers / weekly.potentialAudience
    weekly["attached"] = weekly.fanRaw + weekly.likeRaw + weekly.dieHardIntent
    for age in (1, 2, 4):
        stage = weekly[weekly.age.eq(age)].set_index("recordId")
        d = d.join(stage.add_suffix(str(age)))
    if d.clearedUnits4.isna().any():
        raise ValueError("Missing demand")
    d["bestUnits"] = weekly.groupby("recordId").clearedUnits.max()
    d["openingPeak"] = d.bestUnits.eq(d.clearedUnits1)
    d["retention"] = d.clearedUnits4 / d.clearedUnits1.where(d.clearedUnits1.gt(0))
    tail = weekly[weekly.age.between(4, 6)]
    d["latePriority"] = tail.groupby("recordId").dieHardCleared.sum()
    d["sixWeekPriority"] = weekly[weekly.age.le(6)].groupby("recordId").dieHardCleared.sum()
    d["sixWeekUnits"] = weekly[weekly.age.le(6)].groupby("recordId").clearedUnits.sum()
    return e, d


if __name__ == "__main__":
    history = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv", parse_dates=["chartDate"])
    history["week"] = history.chartDate.rank(method="dense").astype(int)
    history["rec"] = history.artist + "\x1f" + history.title
    charts = [benchmark(history.rename(columns={"artist": "act"}), "history")]
    releases = []
    for seed in SEEDS:
        e, d = diagnose(seed)
        charts.append(e)
        releases.append(d)
    cohort = pd.concat(charts)
    pool = pd.concat(releases)
    for name, frame in [("entries", cohort), ("launches", pool)]:
        frame["band"] = frame.prior.clip(upper=4)
        frame.to_csv(SIMLOGS / f"cell-fandom-{name}.csv")
    print(cohort.groupby(["source", "band"]).agg(n=("hit", "size"), hits=("hit", "sum"),
          middle=("middle", "sum"), strong=("strong", "sum"), debut=("debut", "median")))
    print(pool.groupby("band").agg(n=("hit", "size"), entered=("entered", "sum"), hits=("hit", "sum"),
          middle=("middle", "sum"), recent=("recent", "sum")))
    metrics = ("z knownPct1 awarePct1 fanLaunchHeads1 likeLaunchHeads1 absolute fanShift lift continuity "
               "dieHardIntent1 dieHardCleared1 fanRaw1 likeRaw1 fanAnonymousRaw1 weekStartStock1 "
               "clearedUnits1 attached4 fanAnonymousRaw4 clearedUnits4 bestUnits ratio").split()
    print(pool.groupby("band")[metrics].median().round(4).T)
    late = cohort[cohort.band.eq(4)]
    paired = late.duplicated(["source", "seed", "act", "debut_week"], keep=False)
    print(late.groupby(["source", "seed", paired], dropna=False).hit.agg(["size", "sum"]))
    mature = pool[pool.band.eq(4)]
    print(mature.groupby("hit")[metrics + ["serviceableDemand4", "retention"]].median().round(4).T)
    print(mature.groupby("hit")[["openingPeak", "tested", "supported"]].sum())
    print(mature.groupby([mature.z.ge(0), "style"]).hit.agg(["size", "sum"]))
    print("Misses within 20% of #40 points:", (~mature.hit & mature.ratio.ge(.8)).sum())
