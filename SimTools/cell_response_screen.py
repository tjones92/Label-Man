"""Compare 105-week demographic runs with their no-talk and matched-talk controls.

Run after RunCellChannelScreen.ps1 -Arms off,matched,demo,demotalk -Seeds 1001,2002,3003,4004.
Existing complete controls can be reused. Chart units are restricted to Hot 100 rows.
"""
import argparse

import numpy as np
import pandas as pd

from fan_attachment_screen import read
from fame_scorer import SIMLOGS, entries
from keyed_fit_draws import KINK
from replay_attachment_economics import named_draw


def score(run):
    log = (SIMLOGS / f"{run}.log").read_text(encoding="utf-8")
    if f"CHART_AUDIT_COMPLETE run={run} weeks=105" not in log:
        raise ValueError(f"Incomplete run: {run}")
    records = read(run, "records", ["week", "recordId", "artistId", "currentPosition", "unitsThisWeek", "isPlayerOwned"])
    chart = records[records.currentPosition.between(1, 100)]
    hits = chart[chart.currentPosition.le(40)].sort_values("week").drop_duplicates("recordId")
    history = {act: g.week.to_numpy() for act, g in hits.groupby("artistId")}

    def hot(history, act, week):
        weeks = history.get(act, ())
        i = np.searchsorted(weeks, week, side="left")
        return i > 0 and week - weeks[i - 1] <= 13

    launches = read(run, "single-launch-quality", ["week", "singleId", "artistId"]).rename(
        columns={"week": "launch", "singleId": "recordId"})
    launches = launches[launches.launch.between(2, 79)].copy()
    chart_weeks = chart.merge(launches[["recordId", "launch"]], on="recordId", validate="many_to_one")
    window = chart_weeks[(chart_weeks.week - chart_weeks.launch).between(0, 25)].groupby("recordId")
    launches["peak"] = launches.recordId.map(window.currentPosition.min())
    launches["units"] = launches.recordId.map(window.unitsThisWeek.sum()).fillna(0)
    recent = launches[[hot(history, a, w) for a, w in zip(launches.artistId, launches.launch)]].copy()
    # Compare like ranges of the original national draw. Changing the simulation can change
    # the release slate, so matching generated record IDs across runs would be misleading.
    songs = read(run, "song-material", ["recordId", "songId"]).set_index("recordId").songId
    seed = int(run.rsplit("-", 1)[1])
    z = [named_draw(seed, rid, song if isinstance(song, str) and song else rid)
         for rid, song in zip(recent.recordId, recent.recordId.map(songs))]
    recent["draw"] = pd.cut(z, [-np.inf, 0, .36, KINK, np.inf], right=False,
                            labels=["below 0", "0 to .36", ".36 to threshold", "at or above threshold"])
    bands = []
    for band, group in recent.groupby("draw", observed=False):
        bands.append(dict(run=run, draw=band, launches=len(group), top10=group.peak.le(10).sum(),
                          mid=group.peak.between(11, 40).sum(), lower=group.peak.between(41, 100).sum(),
                          uncharted=group.peak.isna().sum()))

    debuts = entries(chart[~chart.isPlayerOwned].rename(
        columns={"recordId": "rec", "artistId": "act", "currentPosition": "position"}))
    debuts = debuts[~debuts.first_week & debuts.debut_week.le(79)]
    # The earlier entry screen measures recency among eligible debuts, excluding opening inventory.
    entry_history = {act: np.sort(g.t40_week.to_numpy()) for act, g in debuts.dropna(subset=["t40_week"]).groupby("act")}
    recent_entries = debuts[[hot(entry_history, a, w) for a, w in zip(debuts.act, debuts.debut_week)]]
    stats = dict(run=run, hotLaunches=len(recent), hotMid=recent.peak.between(11, 40).sum(),
                 hotTop10=recent.peak.le(10).sum(), hotUnits=recent.units.sum(), units=launches.units.sum(),
                 hotUnitShare=recent.units.sum()/launches.units.sum(), hotEntries=len(recent_entries),
                 hotEntryTop40=recent_entries.top40.mean(), newEntryTop40=debuts[debuts.prior.eq(0)].top40.mean())
    responses = [dict(run=run, **dict(field.split("=") for field in line.split()[1:]))
                 for line in log.splitlines() if line.startswith("CELL_RESPONSE ")]
    return stats, responses, bands


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--seeds", type=int, nargs="+", default=[1001, 2002, 3003, 4004])
    parser.add_argument("--arms", nargs="+", default=["off", "demo", "talk5-like15-matched", "talk5-like15-demotalk"])
    args = parser.parse_args()
    rows, groups, draws = [], [], []
    for seed in args.seeds:
        for arm in args.arms:
            row, by_group, by_draw = score(f"followup-cell-mh067-{arm}-requests-{seed}")
            rows.append(row)
            groups.extend(by_group)
            draws.extend(by_draw)
    result = pd.DataFrame(rows)
    print(result.round(4).to_string(index=False))
    result.to_csv(SIMLOGS / "cell-response-summary.csv", index=False)
    pd.DataFrame(draws).to_csv(SIMLOGS / "cell-response-draws.csv", index=False)
    if groups:
        pd.DataFrame(groups).to_csv(SIMLOGS / "cell-response-teens.csv", index=False)
