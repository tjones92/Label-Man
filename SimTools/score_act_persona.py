"""Summarize the Phase 2 audit for one or more completed run names, excluding .log."""
import argparse

import pandas as pd

from fan_attachment_screen import read


def summarize(run):
    rows = read(run, "act-persona-audit")
    if rows.empty or rows.recordId.duplicated().any():
        raise ValueError(f"{run} needs one row per issued record with a plan")
    print(run, len(rows), "issues")
    print(pd.crosstab(rows.intent, rows.format))
    singles = rows[rows.format.eq("Single")]
    print("Single production")
    print(pd.crosstab(singles.intent, singles.production.fillna("Unknown")))
    repeat = singles[singles.artistId.duplicated(keep=False)]
    groups = repeat.groupby("artistId")
    print(len(repeat), "singles from", groups.ngroups, "repeat acts")
    # Give each act one vote. With two singles the mean still contains half
    # the within-act variance. Report the estimated correction separately.
    features = ["danceability", "controversy", "polish"]
    variance = groups[features].var()
    between = groups[features].mean().var()
    adjusted = between - variance.div(groups.size(), axis=0).mean()
    print(pd.DataFrame(dict(within=variance.mean(), between=between,
                            adjusted_between=adjusted)).round(6))
    albums = rows[rows.format.eq("Album")]
    if len(albums):
        print(albums.groupby("albumFormat").agg(
            issues=("recordId", "size"), cohesion=("cohesion", "mean"),
            ambition=("ambition", "mean"), conceptual=("concept", "mean"),
            auteur=("auteur", "mean"), live=("livePerformance", "mean")).round(3))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    for name in parser.parse_args().runs:
        summarize(name)
