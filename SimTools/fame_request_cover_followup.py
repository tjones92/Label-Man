"""Compare the four cover follow-ups against their paired controls and archived weeks."""
import argparse

import pandas as pd

from fan_attachment_screen import SIMLOGS, read


CASES = (
    (2002, 25, "deepsouth-stn-07", "gen_4345"),
    (2002, 80, "deepsouth-stn-03", "gen_13742"),
    (1001, 38, "westcoast-stn-09", "gen_6468"),
    (1001, 68, "eastcoast-stn-06", "gen_11739"),
)


def window(run, stem, week, columns=None):
    rows = read(run, stem, columns)
    return rows[rows.week.between(week, week + 4)].reset_index(drop=True)


def release_slate(run, week):
    singles = window(run, "single-launch-quality", week, ["week", "singleId", "artistId", "labelId", "strategy"])
    songs = read(run, "song-material", ["recordId", "songId"]).set_index("recordId").songId
    return singles.assign(songId=singles.singleId.map(songs))


def programme_issues(run, week):
    issues = read(run, "release-slate", ["actualWeek", "actualDate", "slotId", "labelId", "artistId", "format", "state", "recordId"])
    return issues[issues.state.eq("Issued") & issues.actualWeek.between(week, week + 4)].reset_index(drop=True)


def focal_trace(run, week, station, record):
    chart = window(run, "records", week, ["week", "recordId", "currentPosition", "unitsThisWeek", "radioHeat",
                                         "chartPoints", "chartCutoffPoints", "distanceFrom100Cutoff"])
    chart = chart[chart.recordId.eq(record)].set_index("week").drop(columns="recordId")
    if list(chart.index) != list(range(week, week + 5)):
        raise ValueError(f"{run} lacks a complete trace for {record}")
    seats = window(run, "gatekeeper-seats", week, ["week", "recordId", "stationId", "source"])
    seats = seats[seats.recordId.eq(record)]
    focal = seats[seats.stationId.eq(station)].set_index("week").source
    return chart.assign(focalSeat=focal, stations=seats.groupby("week").stationId.nunique().reindex(chart.index, fill_value=0))


def compare(seed, week, station, record, tag):
    archive = f"f4-listener-v1-requests-{seed}"
    control = f"{tag}-w{week}-on-requests-{seed}"
    treatment = f"{tag}-w{week}-off-requests-{seed}"
    marker = f"FAME_REQUEST_PICK_RESTORED week={week} station={station} record={record}"
    if (SIMLOGS / f"{treatment}.log").read_text(encoding="utf-8").splitlines().count(marker) != 1:
        raise ValueError(f"{treatment} did not restore its target exactly once")
    traces = [focal_trace(run, week, station, record) for run in (control, treatment)]
    if pd.notna(traces[0].loc[week, "focalSeat"]) or traces[1].loc[week, "focalSeat"] != "trial":
        raise ValueError(f"{treatment} did not swap the target pick")
    control_chart = window(control, "records", week)
    control_chart = control_chart[control_chart.currentPosition.between(1, 100)].reset_index(drop=True)
    archived_chart = window(archive, "records", week)
    archived_chart = archived_chart[archived_chart.currentPosition.between(1, 100)].reset_index(drop=True)
    pd.testing.assert_frame_equal(control_chart, archived_chart)
    for stem in ("gatekeeper-seats", "market-clearing-weekly"):
        pd.testing.assert_frame_equal(window(control, stem, week), window(archive, stem, week))
    slate = [release_slate(run, week) for run in (archive, control, treatment)]
    pd.testing.assert_frame_equal(slate[0], slate[1])
    issues = [programme_issues(run, week) for run in (archive, control, treatment)]
    pd.testing.assert_frame_equal(issues[0], issues[1])
    equal_weeks = [w for w in range(week, week + 5) if
                   slate[1][slate[1].week.eq(w)].reset_index(drop=True).equals(
                       slate[2][slate[2].week.eq(w)].reset_index(drop=True)) and
                   issues[1][issues[1].actualWeek.eq(w)].reset_index(drop=True).equals(
                       issues[2][issues[2].actualWeek.eq(w)].reset_index(drop=True))]
    for run in (control, treatment):
        clearing = window(run, "market-clearing-weekly", week, ["week", "inventoryViolationCount", "allocationViolationCount"])
        if clearing.iloc[:, 1:].to_numpy().any():
            raise ValueError(f"{run} has market-clearing violations")
    print(f"\nSeed {seed}, week {week}, {station}, {record}")
    print(f"Control matches archived chart, station, release and clearing rows. Matching release slates by week: {equal_weeks}.")
    print(pd.concat(traces, keys=["requests on", "pick restored"], names=["arm"]).to_string())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", default="f4-cover-followup-v2")
    parser.add_argument("--weeks", nargs="+", type=int, default=[25, 80, 38, 68])
    args = parser.parse_args()
    for case in CASES:
        if case[1] in args.weeks:
            compare(*case, args.tag)
