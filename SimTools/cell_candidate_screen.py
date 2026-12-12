"""Paired 105-week demographic screen. Reuse the archived demo controls.

RunCellChannelScreen.ps1 -Arms demo -Seeds 1001,2002,3003,4004 -Weeks 105
    -Relationships -GroupDraws -GroupVariance .3 -Enthusiasm -RequestCutoff
"""
import pandas as pd

from cell_response_screen import score
from fame_scorer import SIMLOGS
from fan_attachment_screen import read

SEEDS = (1001, 2002, 3003, 4004)
ARMS = {"control": "demo", "candidate": "demo-relationships-groups-enthusiasm-cutoff-v0.3"}


def measure(arm, seed, configuration=None):
    configuration = configuration or ARMS[arm]
    run = f"followup-cell-mh067-{configuration}-requests-{seed}"
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    if (SIMLOGS / f"{run}-errors.log").stat().st_size:
        raise ValueError(f"Check errors in {run}")
    variance = configuration.split("-v")[-1].split("-")[0]
    expected = f"CELL_EXPERIMENT relationships=True groupDraws=True enthusiasm=True requestCutoff=True variance={variance}"
    if (expected + "\n" not in log if configuration != "demo" else "CELL_EXPERIMENT" in log):
        raise ValueError(f"Wrong switches: {run}")
    if "CELL_FAME" in log or "-genre" in configuration or "-affinity" in configuration:
        profile = f"CELL_FAME genreVariance={'-genre' in configuration} affinity={'-affinity' in configuration} "
        if profile not in log:
            raise ValueError(f"Wrong profile switches: {run}")
    stats, _, bands = score(run)
    records = read(run, "records", ["week", "recordId", "artistId", "currentPosition", "unitsThisWeek"])
    chart = records[records.week.between(1, 105) & records.currentPosition.between(1, 100)]
    if len(chart) != 10500 or chart.duplicated(["week", "currentPosition"]).any():
        raise ValueError(f"Incomplete chart: {run}")
    # Use launch career state so an artist can qualify even when the release never charts.
    releases = read(run, "single-launch-quality", ["week", "singleId", "careerState", "artistId"])
    releases = releases[releases.week.between(2, 79)].set_index("singleId")
    window = chart[(chart.week - chart.recordId.map(releases.week)).between(0, 25)]
    releases["peak"] = window.groupby("recordId").currentPosition.min()
    releases["peakUnits"] = window.groupby("recordId").unitsThisWeek.max()
    new = releases[releases.careerState.eq("NewSigning")]
    head = releases[releases.peak.le(10)]
    requests = read(run, "listener-requests", ["supported", "recordId", "week"])
    weak = bands[0]
    if weak["draw"] != "below 0" or sum(b["launches"] for b in bands) != stats["hotLaunches"]:
        raise ValueError(f"Bad draw coverage: {run}")
    stats.update(arm=arm, seed=seed, launches=len(releases), hot40=stats["hotMid"] + stats["hotTop10"],
                 weak=weak["launches"], weak40=weak["mid"] + weak["top10"], weakLower=weak["lower"],
                 new=len(new), new100=new.peak.notna().sum(), new40=new.peak.le(40).sum(),
                 new10=new.peak.le(10).sum(), newHitActs=new[new.peak.le(40)].artistId.nunique(),
                 top10=len(head), medianTop10Peak=head.peakUnits.median(),
                 headUnits=window.loc[window.currentPosition.le(10), "unitsThisWeek"].sum(),
                 trials=len(requests), supported=requests.supported.sum())
    return stats, [dict(arm=arm, seed=seed, **b) for b in bands]


def rates(frame):
    frame = frame.copy()
    for key, denom in [("hot40", "hotLaunches"), ("hotMid", "hotLaunches"), ("hotTop10", "hotLaunches"),
                       ("weak40", "weak"), ("new40", "new"), ("new100", "new"), ("new10", "new"),
                       ("headUnits", "units"), ("hotUnits", "units"), ("supported", "trials")]:
        frame[key + "Pct"] = 100 * frame[key] / frame[denom]
    return frame


def compare(arms, prefix):
    runs, bands = [], []
    for arm, config in arms.items():
        for seed in SEEDS:
            row, draws = measure(arm, seed, config)
            runs.append(row)
            bands.extend(draws)
    by_seed = rates(pd.DataFrame(runs))
    by_seed.to_csv(SIMLOGS / f"{prefix}-seeds.csv", index=False)
    draws = pd.DataFrame(bands)
    draws.to_csv(SIMLOGS / f"{prefix}-draws.csv", index=False)
    pooled = pd.DataFrame(runs).drop(columns=["seed", "hotUnitShare", "hotEntryTop40", "newEntryTop40",
                                             "medianTop10Peak"]).groupby("arm").sum(numeric_only=True)
    pooled = rates(pooled)
    pooled["meanOfSeedMedianTop10Peaks"] = by_seed.groupby("arm").medianTop10Peak.mean()
    # Equalize national draw composition at the pooled band weights for both arms.
    grouped = draws.groupby(["arm", "draw"])[["launches", "top10", "mid", "lower", "uncharted"]].sum()
    weights = grouped.launches.groupby("draw").sum() / grouped.launches.sum()
    for measure_name, count in [("adjustedHot40Pct", grouped.top10 + grouped.mid), ("adjustedMidPct", grouped.mid)]:
        pooled[measure_name] = 100 * (count / grouped.launches).unstack().mul(weights).sum(axis=1)
    pooled.to_csv(SIMLOGS / f"{prefix}-summary.csv")
    print(by_seed[["seed", "arm", "hotLaunches", "hotMid", "hotTop10", "hot40Pct",
                   "weak40", "new40Pct", "medianTop10Peak", "supportedPct"]].round(2).to_string(index=False))
    print(grouped.to_string())
    print(pooled.T.round(3).to_string())


if __name__ == "__main__":
    compare(ARMS, "cell-candidate")
