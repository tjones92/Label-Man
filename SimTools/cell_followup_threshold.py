"""Trace the recent-hit cohort from cell_response_screen through demand and the Hot 100."""
import argparse

import numpy as np
import pandas as pd

from fame_scorer import SIMLOGS
from fan_attachment_screen import read
from keyed_fit_draws import KINK
from replay_attachment_economics import named_draw


def trace(run, seed):
    if f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in (SIMLOGS / f"{run}.log").read_text(encoding="utf-8"):
        raise ValueError(f"Incomplete run: {run}")
    chart = read(run, "records", ["recordId", "week", "artistId", "currentPosition", "chartPoints"])
    hits = chart[chart.currentPosition.between(1, 40)].sort_values("week").drop_duplicates("recordId")
    launches = read(run, "single-launch-quality", ["week", "singleId", "artistId", "runtimeQuality"])
    launches = launches[launches.week.between(2, 79)].rename(columns={"singleId": "recordId"})
    recent = launches.merge(hits[["artistId", "week"]], on="artistId", suffixes=("", "_hit"))
    hot = recent[(recent.week - recent.week_hit).between(1, 13)].drop_duplicates("recordId").set_index("recordId")
    songs = read(run, "song-material", ["recordId", "songId"]).set_index("recordId").songId
    hot["z"] = [named_draw(seed, rid, song if isinstance(song, str) and song else rid)
                for rid, song in songs.reindex(hot.index).items()]
    hot["band"] = pd.cut(hot.z, [-np.inf, -.35, 0, .36, KINK, np.inf], right=False,
                         labels=["low", "nearBelow", "nearAbove", "upper", "connected"])
    cutoff = chart[chart.currentPosition.eq(40)].set_index("week").chartPoints
    window = chart[(chart.week - chart.recordId.map(hot.week)).between(0, 25)].copy()
    window["ratio"] = window.chartPoints / window.week.map(cutoff)
    hot["peak"] = window.groupby("recordId").currentPosition.min()
    hot["bestRatio"] = window.groupby("recordId").ratio.max()
    hot["top40"] = hot.peak.le(40)
    hot["entered"] = hot.peak.notna()
    requests = read(run, "listener-requests", ["week", "recordId", "supported"])
    requests = requests[(requests.week - requests.recordId.map(hot.week)).between(0, 25)]
    hot["tested"] = hot.index.isin(requests.recordId)
    hot["supported"] = hot.index.isin(requests[requests.supported.eq(1)].recordId)
    cols = ("awareBuyers fanAnonymousRaw fanRaw likeRaw dieHardIntent dieHardCleared rawDemand serviceableDemand clearedUnits "
            "fanLaunchHeads likeLaunchHeads potentialAudience weekStartStock").split()
    data = read(run, "single-demand-stages", ["recordId", "age", "knowsShare", "soundContinuity", "fitExposureAge", *cols])
    data = data[data.recordId.isin(hot.index) & data.age.between(1, 26)].copy()
    data["known"] = data.knowsShare * data.potentialAudience
    data["exposed"] = data.fitExposureAge.le(data.age).astype(int)
    weekly = data.groupby(["recordId", "age"])[cols + ["known", "exposed"]].sum().reset_index()
    weekly["awarePct"] = 100 * weekly.awareBuyers / weekly.potentialAudience
    weekly["knownPct"] = 100 * weekly.known / weekly.potentialAudience
    weekly["attached"] = weekly.fanRaw + weekly.likeRaw + weekly.dieHardIntent
    opening = weekly[weekly.age.eq(1)].set_index("recordId")
    hot["continuity"] = data.groupby("recordId").soundContinuity.first()
    hot = hot.join(opening.drop(columns="age"), validate="one_to_one")
    fourth = weekly[weekly.age.eq(4)].set_index("recordId")
    hot = hot.join(fourth[["fanAnonymousRaw", "attached", "rawDemand", "serviceableDemand",
                           "clearedUnits", "awarePct"]].add_suffix("4"))
    if hot[["clearedUnits", "clearedUnits4"]].isna().any().any():
        raise ValueError(f"Missing launch or week-four demand: {run}")
    hot["priorityShare"] = hot.dieHardCleared / hot.clearedUnits
    ordinary = hot.serviceableDemand - hot.dieHardCleared
    hot["ordinaryFill"] = (hot.clearedUnits - hot.dieHardCleared) / ordinary.where(ordinary > 0)
    hot["bestRaw"] = weekly.groupby("recordId").rawDemand.max()
    hot["bestUnits"] = weekly.groupby("recordId").clearedUnits.max()
    hot["openingPeak"] = hot.clearedUnits.eq(hot.bestUnits)
    hot["intentUpSalesDown"] = hot.rawDemand4.gt(hot.rawDemand) & hot.clearedUnits4.lt(hot.clearedUnits)
    hot["seed"] = seed
    return hot.reset_index()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arm", default="talk5-like15-demotalk")
    parser.add_argument("--seeds", nargs="+", type=int, default=[1001, 2002, 3003, 4004])
    args = parser.parse_args()
    pool = pd.concat([trace(f"followup-cell-mh067-{args.arm}-requests-{s}", s) for s in args.seeds])
    pool.to_csv(SIMLOGS / f"cell-followup-threshold-{args.arm}.csv", index=False)
    g = pool.groupby("band", observed=True)
    print(g[["entered", "top40", "tested", "supported", "openingPeak", "intentUpSalesDown"]]
          .sum().assign(launches=g.size()).to_string())
    print(g[["runtimeQuality", "knownPct", "awarePct", "fanLaunchHeads", "likeLaunchHeads",
             "weekStartStock", "exposed", "fanAnonymousRaw", "fanRaw", "likeRaw", "dieHardIntent", "rawDemand",
             "serviceableDemand", "dieHardCleared", "fanAnonymousRaw4", "attached4", "clearedUnits4", "awarePct4",
             "priorityShare", "ordinaryFill", "clearedUnits", "bestRaw", "bestUnits", "bestRatio"]].median().round(3).T)
