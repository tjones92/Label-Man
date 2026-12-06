"""Score full-seat differences from fixed-input listener-request replays."""
import argparse
import gzip
import hashlib
import json

import pandas as pd

from fame_gatekeeper_screen import known_hit_versions
from fan_attachment_screen import SIMLOGS, cover_counts, read


def telemetry_hash(run, stem):
    path = SIMLOGS / f"{run}-{stem}.csv.gz"
    with gzip.open(path, "rb") as stream:
        return hashlib.file_digest(stream, "sha256").digest()


def score(run, archive):
    stems = ("weeks", "records", "single-launch-quality", "market-clearing-weekly",
             "gatekeeper-seats", "song-material", "single-demand-stages", "listener-requests")
    mismatches = [stem for stem in stems if telemetry_hash(run, stem) != telemetry_hash(archive, stem)]
    if mismatches:
        raise ValueError(f"{run} differs from {archive} in {', '.join(mismatches)}")
    path = SIMLOGS / f"{run}-request-seat-changes.jsonl"
    with path.open(encoding="utf-8") as stream:
        changes = pd.json_normalize(json.loads(line) for line in stream)

    keys = ["week", "stationId", "recordId"]
    changes = changes.reindex(columns=keys + ["withRequests.Source", "withoutRequests.Source"])
    if changes.duplicated(keys).any():
        raise ValueError(f"{run} contains duplicate seat changes")
    on = changes["withRequests.Source"]
    off = changes["withoutRequests.Source"]
    gained = changes[on.notna() & off.isna()]
    lost = changes[off.notna() & on.isna()].copy()
    evidence = read(run, "listener-requests")
    expected = evidence[evidence.seat.notna() & evidence.seatWithoutRequests.isna()]
    if set(gained[keys].itertuples(index=False, name=None)) != set(expected[keys].itertuples(index=False, name=None)):
        raise ValueError(f"{run} gains disagree with the archived request audit")

    records = read(run, "records", ["week", "recordId", "artistId", "currentPosition"])
    chart = records[records.currentPosition.between(1, 100)]
    material = read(run, "song-material", ["week", "recordId", "artistId", "songId", "isCover", "songSource"])
    known = known_hit_versions(run, chart, cover_counts(run)[0], material)
    material = material.set_index("recordId")
    lost["cover"] = lost.recordId.map(material.isCover).eq(True)
    lost["recent hit source"] = lost.recordId.map(material.songSource).eq("CoverRecentHit")
    lost["known hit cohort"] = lost.recordId.isin(known.recordId)
    lost["debut"] = lost.recordId.map(chart.groupby("recordId").week.min())
    lost["before or without debut"] = lost.debut.isna() | lost.week.lt(lost.debut)

    print(f"\n{run} (all {len(stems)} archived telemetry files matched)")
    print(f"Extra holds: {len(gained)}. Seats lost: {len(lost)}. "
          f"Seat source, tier or trial-clock changes for records seated either way: {len(changes) - len(gained) - len(lost)}.")
    print(lost.groupby("withoutRequests.Source").agg(
        seats=("recordId", "size"), records=("recordId", "nunique"), covers=("cover", "sum"),
        recent_hit_source=("recent hit source", "sum"), known_hit_cohort=("known hit cohort", "sum")
    ).to_string())
    cover_losses = lost[lost.cover | lost["known hit cohort"] | lost["recent hit source"]]
    predebut = cover_losses[cover_losses["before or without debut"]]
    print(f"Cover seats lost before debut or for records that never charted: {len(predebut)} "
          f"({predebut.debut.notna().sum()} for covers that later charted in the requests-on run).")
    if not cover_losses.empty:
        print(cover_losses[keys + ["withoutRequests.Source", "recent hit source", "known hit cohort", "debut"]]
              .sort_values(keys).to_string(index=False))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="f4-request-seat-audit")
    parser.add_argument("--archive", default="f4-listener-v1")
    parser.add_argument("--seeds", nargs="+", type=int, default=[2002, 1001])
    args = parser.parse_args()
    for seed in args.seeds:
        score(f"{args.tag}-requests-{seed}", f"{args.archive}-requests-{seed}")
