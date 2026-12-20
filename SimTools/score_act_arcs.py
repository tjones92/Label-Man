"""Summarize settled career chapters and check for single-genre stars stuck in Formative."""
import argparse

from fan_attachment_screen import read


def summarize(run):
    rows = read(run, "act-arcs").sort_values(["artistId", "week"])
    if rows.empty or rows.duplicated(["artistId", "week"]).any():
        raise ValueError(f"{run} needs one observation per tracked act per week")
    rows["hits"] = rows.openingHits + rows.newHits
    # A legacy total may contain repeat versions. Report the stricter observed
    # cohort as well as the inclusive opening-history check.
    stable = rows.era.eq(0) & rows.groupby("artistId").genre.transform("nunique").eq(1)
    print(run, int(rows.week.max()), "weeks")
    for column in ("hits", "newHits"):
        stars = rows[stable & rows[column].ge(2)]
        stuck = stars[stars.phase.eq("Formative")]
        print(column, stars.artistId.nunique(), "repeat-hit acts,", stuck.artistId.nunique(), "stuck")
        if not stuck.empty:
            raise AssertionError(stuck.head().to_string())
    latest = rows.groupby("artistId").tail(1)
    print("Last observed chapter")
    print(latest.phase.value_counts().to_string())
    changes = rows.drop_duplicates(["artistId", "chapterWeek"])
    returns = changes[changes.phase.eq("Comeback")]
    print(len(returns), "comebacks,", rows.loc[rows.resting, "artistId"].nunique(), "acts on studio breaks,",
          rows.loc[rows.lineupChange.gt(0), "artistId"].nunique(), "acts with audible lineup changes")
    if len(returns):
        print(returns.reason.value_counts().to_string())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    for name in parser.parse_args().runs:
        summarize(name)
