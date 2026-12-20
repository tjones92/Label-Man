"""Replay default named-appeal variance and station support on a common slate.

Run with -Arms demo -Relationships -GroupDraws -Replay and ordinary requests.
"""
import argparse
from io import StringIO
from pathlib import Path

import numpy as np
import pandas as pd

from cell_response_replay import score
from keyed_fit_draws import national_z, normal


def replay(path):
    score(path)
    seed = int(path.stem.split("-")[-1])
    lines = path.read_text(encoding="utf-8").splitlines()
    config = next(line for line in lines if line.startswith("CELL_EXPERIMENT "))
    live = float(dict(item.split("=") for item in config.split()[1:]).get("variance", .2))
    if "groupDraws=True" not in config or "enthusiasm=False" not in config:
        raise ValueError("Use group draws with ordinary purchase-based requests for this replay")

    def extract(prefix):
        return pd.read_csv(StringIO("\n".join(line[len(prefix):] for line in lines if line.startswith(prefix))),
                           header=None)

    trials = extract("REQUEST_REPLAY ")
    trials.columns = ["week", "station", "record", "contacts", "purchase", "enthusiasm", "draw", "actual"]
    original = trials.draw < trials.actual
    results = []
    for source in ["purchase", "enthusiasm"]:
        for scale in ([1] if source == "purchase" else [.25, .5, .75, 1]):
            rate = trials[source] * scale
            for smooth in [False, True]:
                actionable = rate**2 / (rate + .0072) if smooth else (rate - .0072).clip(lower=0)
                calls = .1 * trials.contacts * actionable
                probability = 1 - (1 + calls) * np.exp(-calls)
                if source == "purchase" and not smooth and not np.allclose(probability, trials.actual, atol=1e-6):
                    raise ValueError("Request baseline mismatch")
                results.append(dict(source=source, scale=scale, smooth=smooth, trials=len(rate),
                                    expected=probability.sum(), supported=(trials.draw < probability).sum(),
                                    retained=((trials.draw < probability) & original).sum()))
    table = pd.DataFrame(results)
    table.to_csv(path.with_suffix(".requests.csv"), index=False)
    print(table.round(2).to_string(index=False))

    groups = extract("GROUP_REPLAY ")
    keys = ["recordId", "region"]
    regions = pd.read_csv(path.with_suffix(".regions.csv.gz")).set_index(keys)
    groups = groups.rename(columns={0: keys[0], 1: keys[1]}).set_index(keys).reindex(regions.index)
    weights, shifts, fans = groups.to_numpy().reshape(len(groups), -1, 3).transpose(2, 0, 1)
    for mix in [weights, fans]:
        if not np.allclose(mix.sum(axis=1), 1) or (mix < -1e-9).any():
            raise ValueError("Invalid audience weights")
    ids, idx = np.unique(regions.index.get_level_values(0), return_inverse=True)
    shared = np.array([national_z(seed, rid) for rid in ids])[idx, None]
    noise = np.array([[normal(seed, rid, "group-taste", 0x43460600 + 2*i)
                       for i in range(weights.shape[1])] for rid in ids])[idx]
    rows = []
    chart = pd.read_csv(path.with_name(path.stem + "-records.csv.gz"))
    launches = pd.read_csv(path.with_name(path.stem + "-single-launch-quality.csv.gz"))
    hits = chart[chart.currentPosition.between(1, 40)].sort_values("week").drop_duplicates("recordId")
    pairs = launches.merge(hits[["week", "artistId"]], on="artistId", suffixes=("", "_hit"))
    recent = pairs.loc[(pairs.week - pairs.week_hit).between(1, 13), "singleId"]
    for variance in sorted({0, .1, .2, .3, .4, .6, round(live, 12)}):
        adjusted = regions.z.to_numpy()[:, None] + shifts + np.sqrt(variance)*noise
        adjusted += (np.sqrt(.6-variance) - np.sqrt(.6))*shared
        above = adjusted >= regions.threshold.to_numpy()[:, None]
        connected = (weights * above).sum(axis=1)
        if abs(variance - live) < 1e-12 and not np.allclose(connected, regions.connected_both):
            raise ValueError("Group baseline mismatch")
        titles = regions.assign(connected=connected).groupby(level=0)[["z", "threshold", "connected"]].mean()
        for band, mask in [("below median", titles.z < 0), ("above threshold", titles.z >= titles.threshold),
                           ("recent below", (titles.z < 0) & titles.index.isin(recent))]:
            part = titles[mask].connected
            rows.append(dict(variance=variance, band=band, count=len(part), anyGroup=(part > 0).sum(),
                             meanPct=100*part.mean(), atLeast10pct=(part >= .1).sum()))
    table = pd.DataFrame(rows)
    table.to_csv(path.with_suffix(".variance.csv"), index=False)
    print(table.round(3).to_string(index=False))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log", type=Path)
    replay(parser.parse_args().log)
