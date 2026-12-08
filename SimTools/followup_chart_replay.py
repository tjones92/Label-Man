"""Read the archived chart and launch tables without advancing the simulation."""

import argparse
from collections import Counter, defaultdict
import csv
import gzip
from pathlib import Path
from statistics import mean


def rows(prefix, table):
    with gzip.open(f"{prefix}-{table}.csv.gz", "rt", newline="", encoding="utf-8") as stream:
        yield from csv.DictReader(stream)


def write_table(path, records):
    if records:
        with path.open("w", newline="", encoding="utf-8") as stream:
            writer = csv.DictWriter(stream, fieldnames=records[0])
            writer.writeheader()
            writer.writerows(records)


def raw_credit(chart_weeks, top_ten_weeks, regions):
    return .020 * min(chart_weeks / 40, 1) + .030 * min(top_ten_weeks / 12, 1) + .020 * min(regions / 6, 1)


def replay(prefix, output):
    history = defaultdict(dict)
    by_artist = defaultdict(list)
    cutoff = {}
    for row in rows(prefix, "records"):
        week = int(row["week"])
        rank = int(row["currentPosition"])
        if not 1 <= rank <= 100:
            continue
        record = row["recordId"]
        if not history[record]:
            by_artist[row["artistId"]].append(record)
        history[record][week] = row
        if rank == 10:
            cutoff[week] = float(row["chartPoints"])
    first_hit = {
        record: min(week for week, row in run.items() if int(row["currentPosition"]) <= 40)
        for record, run in history.items() if any(int(row["currentPosition"]) <= 40 for row in run.values())
    }
    hits = {artist: sorted((first_hit[record], record) for record in records if record in first_hit)
            for artist, records in by_artist.items()}
    third = {artist: milestones[2] for artist, milestones in hits.items()
             if len(milestones) > 2 and 2 <= milestones[2][0] <= 79}
    launches = {row["recordId"]: float(row["recognition"]) for row in rows(prefix, "audience-ledger-launch")}
    cohort = []
    for launch in rows(prefix, "single-launch-quality"):
        artist = launch["artistId"]
        if artist not in third:
            continue
        hit_week, hit_record = third[artist]
        week = int(launch["week"])
        if not hit_week < week <= hit_week + 26:
            continue
        run = history[hit_record]
        start = min(run)
        end = start
        while end + 1 in run:
            end += 1
        control = launches.get(launch["singleId"])
        legacy_exit_seen = week > end + 1
        # Raw control for the focal record while the first exit is still pending.
        # At exit the archive omits the exact adjudication inputs.
        legacy_raw = None if legacy_exit_seen else 0.0
        left_censored = start == 0 or int(run[start]["weeksOnChart"]) != 1
        observed = [run[t] for t in range(start, min(week - 1, end) + 1)]
        max_concurrent = max(int(row["regionalBreakoutCount"]) for row in observed)
        if left_censored or legacy_exit_seen:
            upper = lower = delta_upper = None
        else:
            top_ten = sum(int(row["currentPosition"]) <= 10 for row in observed)
            lower = raw_credit(len(observed), top_ten, max_concurrent)
            # The chart archive supplies counts. Without identities, the union may be larger.
            upper = raw_credit(len(observed), top_ten, sum(int(row["regionalBreakoutCount"]) for row in observed))
            delta_upper = None if control is None else (1 - control) * upper
        cohort.append(dict(artistId=artist, recordId=launch["singleId"], launchWeek=week, thirdHit=hit_record,
                           thirdHitWeek=hit_week, firstRunStart=start, firstRunEnd=end,
                           launchDuringRun=int(week <= end), controlRecognition=control, exitRawAtLaunch=legacy_raw,
                           rawWeeklyLower=lower, rawWeeklyUpper=upper, stockDeltaUpperFromThirdHit=delta_upper))
    write_table(output.with_name(output.name + "-launches.csv"), cohort)
    active = [row for row in cohort if row["launchDuringRun"]]
    covered = [row["stockDeltaUpperFromThirdHit"] for row in active if row["stockDeltaUpperFromThirdHit"] is not None]
    print(f"{prefix.name}: {len(cohort)} launches, {len(active)} during the third hit's first run, "
          f"{len(covered)} with focal-hit credit bounds")
    if covered:
        print(f"  Mean focal-hit stock lift ceiling: {mean(covered):.6f}")

    trace = []
    conversions = Counter()
    entrants = defaultdict(list)
    for artist, milestones in hits.items():
        for entry, record in milestones:
            run = history[record]
            if min(run) == 0:
                continue
            prior_hits = sum(hit_week < entry for hit_week, _ in milestones)
            bucket = str(prior_hits) if prior_hits < 2 else "2–3" if prior_hits <= 3 else "4+"
            top_ten = any(int(row["currentPosition"]) <= 10 for row in run.values())
            conversions[bucket, "entrants"] += 1
            conversions[bucket, "top10"] += top_ten
            at_entry = run[entry]
            peak_week = min(run, key=lambda w: (int(run[w]["currentPosition"]), w))
            entrant = (record, entry, int(at_entry["currentPosition"]), int(at_entry["weeksSinceRelease"]),
                       int(at_entry["coveredRegionCount"]), top_ten)
            entrants[bucket].append(entrant)
            for week in sorted(w for w in run if entry <= w <= peak_week):
                row = run[week]
                points = float(row["chartPoints"])
                trace.append(dict(recordId=record, artistId=artist, title=row["title"], priorHits=prior_hits,
                                  entryWeek=entry, entryRank=at_entry["currentPosition"],
                                  entryAge=at_entry["weeksSinceRelease"], entryCoverage=at_entry["coveredRegionCount"],
                                  week=week, rank=row["currentPosition"], units=row["unitsThisWeek"],
                                  panelShare=row["radioPanelShare"], radioHeat=row["radioHeat"],
                                  awareness=row["awareness"], coveredRegions=row["coveredRegionCount"],
                                  chartPoints=points, tenthPlacePoints=cutoff[week], distanceFromTopTen=points - cutoff[week]))
    trace_keys = {(row["recordId"], row["week"]) for row in trace}
    retail = defaultdict(lambda: [0, 0.0, 0.0, 0])
    for row in rows(prefix, "single-demand-stages"):
        key = (row["recordId"], int(row["week"]))
        if key not in trace_keys:
            continue
        totals = retail[key]
        totals[0] += int(float(row["weekStartStock"]))
        totals[1] += float(row["serviceableDemand"])
        totals[2] += float(row["clearedUnits"])
        totals[3] += 1
    for row in trace:
        evidence = retail.get((row["recordId"], row["week"]))
        row.update(zip(("openingStock", "serviceableDemand", "regionalClearedUnits", "observedRegions"),
                       evidence if evidence else (None, None, None, 0)))
    write_table(output.with_name(output.name + "-top10.csv"), trace)
    pairs = []
    for bucket in ("0", "1", "2–3", "4+"):
        print(f"  {bucket} observed prior Top 40s: {conversions[bucket, 'top10']}/{conversions[bucket, 'entrants']} Top 10")
        if bucket not in ("1", "2–3"):
            continue
        available = entrants["0"].copy()
        matches = []
        for case in sorted(entrants[bucket], key=lambda item: (item[1], item[0])):
            comparable = [control for control in available if control[3:5] == case[3:5]
                          and abs(control[2] - case[2]) <= 2 and abs(control[1] - case[1]) <= 13]
            if not comparable:
                continue
            best = min(comparable, key=lambda item: (abs(item[2] - case[2]), abs(item[1] - case[1]), item[0]))
            available.remove(best)
            matches.append((case, best))
        print(f"    Matched {len(matches)}/{len(entrants[bucket])}: "
              f"{sum(case[-1] for case, _ in matches)} vs {sum(control[-1] for _, control in matches)} Top 10")
        for case, control in matches:
            pairs.append(dict(priorHits=bucket, caseId=case[0], controlId=control[0], caseEntryWeek=case[1],
                              controlEntryWeek=control[1], caseRank=case[2], controlRank=control[2],
                              releaseAge=case[3], coveredRegions=case[4], caseTopTen=int(case[-1]),
                              controlTopTen=int(control[-1])))
    write_table(output.with_name(output.name + "-matched-top10.csv"), pairs)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive_prefix", type=Path)
    parser.add_argument("output_prefix", type=Path)
    args = parser.parse_args()
    replay(args.archive_prefix, args.output_prefix)
