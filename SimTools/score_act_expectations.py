"""Phase 4, pass completed run names including seed. All chart outcomes are through the audit cutoff."""
import argparse

import pandas as pd

from fan_attachment_screen import read


def summarize(run):
    chart = read(run, "records", ["artistId", "recordId", "currentPosition", "week"])
    peaks = chart[chart.currentPosition.between(1, 40)].groupby(["artistId", "recordId"]).agg(
        first=("week", "min"), peak=("currentPosition", "min")).reset_index()
    hits = peaks.groupby("artistId").size()
    # Count a follow-up only after a distinct earlier chart week. Tied debuts are peers.
    repeat = peaks[peaks["first"] > peaks.groupby("artistId")["first"].transform("min")]
    print(run, "Top 40 records", len(peaks), "acts with 2..6+ hits",
          [int(hits.ge(i).sum()) for i in range(2, 7)], "repeat peaks 11-40",
          int(repeat.peak.between(11, 40).sum()), "of", len(repeat))
    # Opening chart entries establish history but are not this run's discoveries.
    entries = peaks[peaks["first"].gt(0)]
    first = peaks.groupby("artistId")["first"].min()
    opening = read(run, "act-arcs", ["artistId", "openingHits"]).groupby("artistId").openingHits.max()
    newcomers = entries.artistId.map(opening).eq(0) & entries.artistId.map(first).eq(entries["first"])
    print("First hits with no opening credits", int(newcomers.sum()), "of", len(entries), "new chart entries")
    proposals = read(run, "supply-selections")
    if "arProfile" not in proposals:
        return
    released = read(run, "act-persona-audit")
    singles = released[released.format == "Single"]
    print("Singles with local evidence", int(singles.observedMarkets.gt(0).sum()), "of", len(singles),
          "formula", int(singles.formula.sum()))
    trials = read(run, "station-track-record")
    print("Closed trials", trials.outcome.value_counts().to_dict())
    requests = read(run, "listener-requests")
    extensions = requests[requests.seat.eq("track-record") & requests.seatWithoutRequests.isna()]
    print("Station weeks retained by requests", len(extensions))
    pitches = proposals[proposals.arProfile.notna()].copy()
    pitches["agreed"] = pitches.proposedGenre == pitches.chosenProjectGenre
    masters = read(run, "lp-assembly", ["slotId", "artistId", "recordId"]).rename(columns={"slotId": "proposalId"})
    pitches = pitches.merge(masters, on=["artistId", "proposalId"], how="left", validate="one_to_one")
    if not pitches.loc[pitches.agreed, "available"].ge(pitches.loc[pitches.agreed, "exposure"]).all():
        raise ValueError("Pitch accepted above available funds")
    pitches["paid"] = pitches.recordId.notna()
    pitches["issued"] = pitches.recordId.isin(released.loc[released.format.eq("Album"), "recordId"])
    pitches["charted"] = pitches.recordId.isin(read(run, "album-chart", ["recordId"]).recordId)
    pitches["budgetCovered"] = pitches.available >= pitches.exposure
    pitches["pitches"] = 1
    for groups in (["agreed"], ["arProfile"], ["creativeControl", "priorRepertoire", "budgetCovered"]):
        print(pitches.groupby(groups)[["pitches", "agreed", "paid", "issued", "charted"]].sum().to_string())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    for name in parser.parse_args().runs:
        summarize(name)
