"""Compare completed Phase 4 and Phase 5 runs. All counts refer to observed issues."""
import argparse
from collections import deque

import pandas as pd

from fan_attachment_screen import SIMLOGS, read


def summarize(run):
    error = SIMLOGS / f"{run}-errors.log"
    with (SIMLOGS / f"{run}.log").open(encoding="utf-8", errors="replace") as log:
        if error.stat().st_size or not any(f"CHART_AUDIT_COMPLETE run={run} " in line for line in deque(log, 20)):
            raise ValueError(f"{run} incomplete or errors logged")
    rows = read(run, "act-persona-audit")
    identity = read(run, "artist-project-identity", ["recordId", "year", "formationPrimaryGenre"])
    rows = rows.merge(identity, on="recordId", validate="one_to_one", how="left")
    if rows.year.isna().any():
        raise ValueError("Missing project year")
    print(run, len(rows), "issued records with plans,", rows.artistId.nunique(), "acts")
    singles = rows[rows.format == "Single"]
    albums = rows[rows.format == "Album"]
    annual = pd.crosstab(singles.year, singles.genre).reindex(
        columns=["Folk", "FolkRock", "DooWop", "TraditionalPop", "Country", "Soul"], fill_value=0)
    annual["fromFolk"] = (singles.genre.eq("FolkRock") & singles.formationPrimaryGenre.eq("Folk")).groupby(singles.year).sum()
    annual["singles"] = singles.groupby("year").size()
    annual["LPs"] = albums.groupby("year").size()
    annual["Concept"] = albums.albumFormat.eq("Concept").groupby(albums.year).sum()
    annual["LayeredSingles"] = singles.production.eq("Layered").groupby(singles.year).sum()
    print(annual.to_string())
    if "producer" not in rows:
        return
    # One vote per paid project with a visible original issue. Suppress LP promos and extractions.
    projects = rows[rows.recordId.eq(rows.project)]
    returning = projects[projects.previousProducer.notna()]
    print(len(projects), "projects,", projects.producer.isna().sum(), "without producer,",
          returning.producer.eq(returning.previousProducer).sum(), "same producer of", len(returning), "returns")
    print("Arranged by act", projects.arranger.str.startswith("act:", na=False).sum(),
          "co-produced", projects.coProducer.count(), "self-produced", projects.selfProduced.eq(True).sum())
    print("Projects with professional writers", projects.writers.count(), "with teams",
          projects.writers.str.contains("team:", na=False).sum(), "with repeat writers", projects.repeatWriters.gt(0).sum())
    for roles in projects.crewRoles.dropna().str.split("|", regex=False):
        if len(roles) != len(set(roles)):
            raise ValueError("Duplicate seat")
    players = projects.crew.dropna().str.split("|", regex=False).explode()
    print("Crewed projects", projects.crew.count(), "distinct players", players.nunique(), "seats", len(players),
          "returning", int(projects.repeatCrew.sum()), "same pool without personal ties", int(projects.withoutTies.sum()))
    print("Projects gaining a return", projects.repeatCrew.gt(projects.withoutTies).sum(),
          "losing a return", projects.repeatCrew.lt(projects.withoutTies).sum())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    for name in parser.parse_args().runs:
        summarize(name)
