"""Check a completed Phase 6 replay against the same seed and weeks on Phase 5."""
import argparse
import csv
import gzip
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "SimLogs"


def rows(run, stem):
    with gzip.open(ROOT / f"{run}-{stem}.csv.gz", "rt", encoding="utf-8-sig", newline="") as stream:
        yield from csv.DictReader(stream)


def compare(control, replay):
    for run in (control, replay):
        if (ROOT / f"{run}-errors.log").stat().st_size:
            raise ValueError(f"Errors in {run}")
        with (ROOT / f"{run}.log").open(encoding="utf-8", errors="replace") as log:
            if not any(f"CHART_AUDIT_COMPLETE run={run} " in line for line in log):
                raise ValueError(f"Incomplete run {run}")
    for stem in ("weeks", "records", "artist-project-identity", "act-persona-audit"):
        total = dated = leads = linked = 0
        dates = {}
        for a, b in zip(rows(control, stem), rows(replay, stem), strict=True):
            total += 1
            if any(b.get(key) != value for key, value in a.items()):
                raise ValueError(f"Replay differs in {stem} row {total}")
            if stem != "act-persona-audit":
                continue
            issued = datetime.strptime(b["issued"], "%m/%d/%Y")
            if b["recorded"]:
                cut = datetime.strptime(b["recorded"], "%m/%d/%Y")
                if cut > issued:
                    raise ValueError(f"Future session on {b['recordId']}")
                dated += 1
                if b["project"] and dates.setdefault(b["project"], cut) != cut:
                    raise ValueError(f"Inconsistent recording date on {b['project']}")
            leads += bool(b["recordedLead"])
            linked += bool(b["historyMaster"])
        if not total:
            raise ValueError(f"Empty {stem}")
        print(stem, total, "identical rows on shared columns")
        if stem == "act-persona-audit":
            print(dated, "session dates,", leads, "named lead IDs,", linked, "master IDs")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control")
    parser.add_argument("replay")
    args = parser.parse_args()
    compare(args.control, args.replay)
