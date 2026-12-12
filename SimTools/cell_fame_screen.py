"""Compare uniform variance settings, then test genre variance and earned affinity separately.

RunCellChannelScreen.ps1 -Arms demo -Seeds 1001,2002,3003,4004 -Weeks 105
    -Relationships -GroupDraws -GroupVariance .25 -Enthusiasm -RequestCutoff
Repeat at .15, .20 and .30. At the reference variance add -GenreVariance or -ActAffinity.
"""
import argparse
from io import StringIO

import numpy as np
import pandas as pd

from cell_candidate_screen import SEEDS, SIMLOGS, compare, read

BASE = "demo-relationships-groups-enthusiasm-cutoff-v"
STYLES = {"TeenPop", "GirlGroup", "BritishBeat", "BritishInvasion", "Bubblegum"}


def launches(config, seed, profile):
    run = f"followup-cell-mh067-{config}-requests-{seed}"
    records = read(run, "records", ["recordId", "week", "artistId", "currentPosition"])
    hits = records[records.currentPosition.between(1, 40)].sort_values("week").drop_duplicates("recordId")
    singles = read(run, "single-launch-quality", ["singleId", "artistId", "week", "genre"])
    singles = singles[singles.week.between(2, 79)].rename(columns={"singleId": "recordId"})
    pairs = singles.merge(hits[["artistId", "week"]], on="artistId", suffixes=("", "_hit"))
    recent = pairs.loc[(pairs.week - pairs.week_hit).between(1, 13), "recordId"]
    singles = singles.set_index("recordId")
    singles["recent"] = singles.index.isin(recent)
    span = records[(records.week - records.recordId.map(singles.week)).between(0, 25)]
    singles["peak"] = span.groupby("recordId").currentPosition.min()
    singles["weeks40"] = span[span.currentPosition.le(40)].groupby("recordId").size().reindex(singles.index, fill_value=0)
    singles["middle"] = singles.peak.between(11, 40)
    singles["hit"] = singles.peak.le(40)
    singles["top10"] = singles.peak.le(10)
    singles["style"] = np.select([singles.genre.isin(STYLES), singles.genre.isin(["TraditionalPop", "EasyListening"])],
                                  ["youth", "broad"], default="other")
    singles["seed"] = seed
    if profile:
        lines = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8").splitlines()
        evidence = pd.read_csv(StringIO("\n".join(s[10:] for s in lines if s.startswith("FAME_PAIR "))),
                               names=["recordId", "region", "primary", "z", "plain", "styled", "live", "absolute", "fanShift"])
        if evidence.duplicated(["recordId", "region"]).any() or not evidence.groupby("recordId").size().eq(7).all():
            raise ValueError(f"Incomplete paired profile: {run}")
        singles = singles.join(evidence.groupby("recordId").mean(numeric_only=True))
        if not np.isfinite(singles[["plain", "styled", "live", "absolute", "fanShift"]]).all().all():
            raise ValueError(f"Missing paired response: {run}")
        if profile == "affinity" and not np.allclose(singles.plain, singles.styled):
            raise ValueError("Genre adjustment leaked into affinity test")
        if profile == "genre" and not np.allclose(singles.styled, singles.live):
            raise ValueError("Affinity leaked into genre test")
    return singles


def screen(reference, profiles):
    arms = {f"v{v}": BASE + str(v / 100) for v in (15, 20, 25, 30)}
    for name in profiles:
        arms[name] = BASE + str(reference / 100) + "-" + name
    compare(arms, "cell-fame")
    rows = []
    for name, config in arms.items():
        for seed in SEEDS:
            data = launches(config, seed, name if name in profiles else None)
            for scope, frame in [("all", data), ("recent", data[data.recent])]:
                for style, part in [("all", frame), *frame.groupby("style")]:
                    row = dict(arm=name, seed=seed, scope=scope, style=style, launches=len(part),
                               top40=part.hit.sum(), middle=part.middle.sum(), top10=part.top10.sum(),
                               weeks40=part.weeks40.sum())
                    if name in profiles:
                        row.update(plain=part.plain.sum(), styled=part.styled.sum(), live=part.live.sum(),
                                   absShift=part.absolute.sum(), fanShift=part.fanShift.sum(),
                                   helped=(part.live > part.plain + 1e-7).sum(),
                                   hurt=(part.live < part.plain - 1e-7).sum())
                    rows.append(row)
    results = pd.DataFrame(rows)
    results.to_csv(SIMLOGS / "cell-fame-styles-by-seed.csv", index=False)
    pooled = results.drop(columns="seed").groupby(["arm", "scope", "style"]).sum(min_count=1)
    pooled["top40Pct"] = 100 * pooled.top40 / pooled.launches
    if profiles:
        pooled["pairedBroadPct"] = 100 * (pooled.live / pooled.plain - 1)
        pooled["meanAbsShift"] = pooled.absShift / pooled.launches
    pooled.to_csv(SIMLOGS / "cell-fame-styles.csv")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reference", type=int, choices=[15, 20, 25, 30], default=25)
    parser.add_argument("--profiles", nargs="*", choices=["genre", "affinity"], default=[])
    args = parser.parse_args()
    screen(args.reference, args.profiles)
