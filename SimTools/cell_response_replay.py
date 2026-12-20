"""Score one completed RunCellChannelScreen -Replay log. Each region gets equal weight within a release."""
import argparse
from io import StringIO
from pathlib import Path

import numpy as np
import pandas as pd

ARMS = ("neither", "genre", "performer", "both")
METRICS = ("conversion", "listener", "connected")
VALUES = [f"{metric}_{arm}" for arm in ARMS for metric in METRICS]


def score(path):
    log = path.read_text(encoding="utf-8")
    if f"CHART_AUDIT_COMPLETE run={path.stem} weeks=" not in log:
        raise ValueError("Incomplete simulation")
    lines = [line.removeprefix("CELL_REPLAY ") for line in log.splitlines() if line.startswith("CELL_REPLAY ")]
    if not lines:
        raise ValueError("No replay observations")
    keys = ["recordId", "region", "genre", "z", "threshold"]
    rows = pd.read_csv(StringIO("\n".join(lines)), names=keys + VALUES)
    if rows.duplicated(keys[:2]).any() or not np.isfinite(rows[keys[3:] + VALUES]).all().all():
        raise ValueError("Duplicate or incomplete replay")
    if (rows[VALUES] < -1e-10).any().any() or (rows.filter(like="connected_") > 1 + 1e-10).any().any():
        raise ValueError("Invalid response or connected weight")
    if (rows.connected_both + 1e-10 < rows.connected_genre).any() or (
            rows.connected_performer + 1e-10 < rows.connected_neither).any():
        raise ValueError("Nonnegative performer appeal reduced connected weight")
    launches = pd.read_csv(path.with_name(path.stem + "-single-launch-quality.csv.gz"),
                           usecols=["week", "singleId"])
    live = launches.loc[launches.week >= 2, "singleId"]
    if set(live) != set(rows.recordId) or not rows.groupby("recordId").region.nunique().eq(7).all():
        raise ValueError("Expected every post-opening launch in all seven regions")
    if "groupDraws=True" not in log and not np.allclose(rows.connected_neither, (rows.z >= rows.threshold).astype(float)):
        raise ValueError("Baseline does not reproduce national connection")
    if (rows.groupby("recordId")[keys[2:]].nunique() > 1).any().any():
        raise ValueError("National inputs changed between regions")
    records = rows.groupby(["recordId", "genre", "z", "threshold"], as_index=False)[VALUES].mean()
    records["gap"] = records.threshold - records.z
    records["band"] = pd.cut(records.gap, [-np.inf, 0, .2, .45, np.inf],
                             labels=["connected", "within .20", ".20 to .45", "over .45"])
    summary = []
    for band, group in [("all", records), *records.groupby("band", observed=True)]:
        for metric in METRICS:
            base, genre, performer, both = [group[f"{metric}_{arm}"] for arm in ARMS]
            summary.append(dict(band=band, releases=len(group), metric=metric, neither=base.mean(),
                                genre=genre.mean(), performer=performer.mean(), both=both.mean(),
                                genreDelta=(genre-base).mean(), performerDelta=(performer-base).mean(),
                                combinedDelta=(both-base).mean(), interaction=(both-genre-performer+base).mean()))
    rows.to_csv(path.with_suffix(".regions.csv.gz"), index=False)
    records.to_csv(path.with_suffix(".releases.csv"), index=False)
    return pd.DataFrame(summary)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log", type=Path)
    args = parser.parse_args()
    table = score(args.log)
    table.to_csv(args.log.with_suffix(".summary.csv"), index=False)
    print(table.round(6).to_string(index=False))
