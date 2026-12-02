"""Recount issued singles and chart peaks from completed 104-week ChartAuditRunner worlds."""
import argparse
import re
from pathlib import Path

import pandas as pd


GROUPS = {"Band", "VocalGroup", "Trio"}
# MediaOutletCatalog.TeenFit >= .65, including pre-MapLegacy aliases.
TEEN_GENRES = set("TeenPop Bubblegum BritishInvasion BritishBeat GirlGroup RockAndRoll DooWop Motown "
                  "SurfRock SunshinePop PopRock Soul GarageRock BritishPop FolkRock Boogaloo Funk RnB".split())
OWN = {"ArtistWritten", "ArtistCowrittenWithProfessional"}
OUTSIDE = {"LabelStaffWriter", "ExternalProfessional"}
REUSED = {"CoverRecentHit", "CoverCatalogSong", "CoverStandard", "TraditionalPublicDomain", "AdaptedTraditional"}


def csv_path(root, run, name):
    path = root / f"{run}-{name}.csv"
    return path if path.exists() or not (root / f"{run}-{name}.csv.gz").exists() else root / f"{run}-{name}.csv.gz"


def log_path(root, run):
    log = root / f"{run}.log"
    return log if log.exists() else root / "group-fandom-handoff" / "logs" / log.name


def load_world(root, run):
    def read(name, fields=None):
        return pd.read_csv(csv_path(root, run, name), usecols=fields)

    log = log_path(root, run)
    lines = log.read_text(encoding="utf-8-sig", errors="replace").splitlines()
    if not any(re.fullmatch(rf"CHART_AUDIT_COMPLETE run={re.escape(run)} weeks=\d+", line) for line in lines):
        raise ValueError(f"Incomplete run: {run}")
    opens = pd.DataFrame([dict(re.findall(r"(\w+)=(\S+)", line)) for line in lines
                          if line.startswith("OPENING_CAREER artist=")]).set_index("artist")
    assert opens.index.is_unique
    launches = read("single-launch-attribution").rename(columns={"singleId": "recordId", "week": "launchWeek"})
    material = read("song-material", ["recordId", "week", "songSource", "compositionHook", "hookStrengthAtRelease",
                                      "songId", "isCover"]).rename(columns={"week": "firstObserved"})
    positions = read("records", ["week", "recordId", "artistId", "currentPosition", "totalUnitsSold", "isPlayerOwned"])
    assert not positions.isPlayerOwned.any()
    peaks = positions.assign(peak=positions.currentPosition.where(positions.currentPosition > 0)).groupby("recordId").agg(
        peak=("peak", "min"), units=("totalUnitsSold", "max"), artistId=("artistId", "first"))
    hit_weeks = positions.loc[positions.currentPosition.between(1, 10)].groupby("recordId").week.min()
    peaks["top10Week"] = hit_weeks
    identity = read("artist-project-identity", ["recordId", "formationPrimaryGenre", "format"])
    identity = identity.loc[identity.format == "Single", ["recordId", "formationPrimaryGenre"]].drop_duplicates()
    events = read("artist-population-events", ["artistId", "artistType"])
    types = events.drop_duplicates("artistId").set_index("artistId").artistType
    credited = read("lineup-credits", ["artistId", "type"]).set_index("artistId").type
    types = opens.type.combine_first(types).combine_first(credited)
    picks = read("release-judgements-shadow", ["recordId", "outcome"])
    data = peaks.reset_index().merge(material, how="left", validate="1:1").merge(identity, how="left", validate="1:1")
    data = data.merge(launches[["recordId", "artistId", "launchWeek", "strategy", "artistName"]],
                      how="outer", on=["recordId", "artistId"], validate="1:1").merge(picks, how="left", validate="1:1")
    census = read("demand-release-census", ["recordId", "format", "observationKind", "retiredAuditWeek"])
    singles = census[census.format == "Single"]
    # A carry-in can retire at the first settlement before a weekly chart observation.
    missing = singles[~singles.recordId.isin(data.recordId)]
    assert set(data.recordId) <= set(singles.recordId)
    assert (missing.observationKind.eq("Opening") & missing.retiredAuditWeek.eq(1)).all()
    census_launches = set(singles.loc[singles.observationKind == "Launch", "recordId"])
    assert set(launches.recordId) <= census_launches
    # A single issued by a path with no release-strategy row has no launch attribution row (1 in gwa52-on-1004).
    unattributed = census_launches - set(launches.recordId)
    if unattributed:
        print(f"WARNING {run}: {len(unattributed)} census launch(es) without attribution: {sorted(unattributed)[:5]}")
    assert len(unattributed) <= max(2, len(census_launches) // 1000)
    endings = read("lifecycles", ["recordId", "lifetimeUnitsSold"]).set_index("recordId")
    data["unitsAtExit"] = data.recordId.map(endings.lifetimeUnitsSold)
    data["type"] = data.artistId.map(types)
    data["youth"] = data.type.isin(GROUPS) & data.formationPrimaryGenre.isin(TEEN_GENRES)
    data["star"] = data.artistId.map(opens.rung).isin(["Star", "Superstar"])
    data["own"] = data.songSource.isin(OWN)
    data["top10"] = data.peak.le(10)
    data["priorSingleSeen"] = data.firstObserved.gt(data.groupby("songId").firstObserved.transform("min"))
    data["route"] = data.songSource.map({**dict.fromkeys(OWN, "own"), **dict.fromkeys(OUTSIDE, "outside"),
                                         **dict.fromkeys(REUSED, "reused")}).fillna("unknown")
    return data


def describe(rows):
    hits = rows[rows.top10]
    by_act = hits.groupby("artistId").agg(hits=("top10", "size"), own=("own", "sum"))
    return dict(records=len(rows), acts=rows.artistId.nunique(), hits=len(hits),
                own=int(rows.own.sum()), outside=int((rows.route == "outside").sum()),
                own_hits=int(hits.own.sum()), outside_hits=int((hits.route == "outside").sum()),
                reused_hits=int((hits.route == "reused").sum()), unknown_hits=int((hits.route == "unknown").sum()),
                own_hits_by_one_hit_act=int(by_act.loc[by_act.hits == 1, "own"].sum()),
                repeat_own_hit_acts=int((by_act.own >= 2).sum()), max_own_hits=int(by_act.own.max()) if len(by_act) else 0)


def followup_routes(groups):
    counts = {}
    for _, releases in groups.groupby("artistId"):
        first_week = releases.top10Week.min()
        if pd.isna(first_week) or first_week > 78:
            continue
        first_hits = releases[releases.top10Week.eq(first_week)]
        if len(first_hits) != 1 or not first_hits.own.iloc[0] or pd.isna(first_hits.launchWeek.iloc[0]):
            continue
        later = releases[releases.launchWeek.between(first_week + 1, first_week + 26)]
        next_singles = later[later.launchWeek.eq(later.launchWeek.min())]
        if next_singles.empty:
            outcome = "no issue in 26 weeks"
        elif len(next_singles) > 1:
            outcome = "simultaneous issues"
        else:
            outcome = next_singles.route.iloc[0]
        counts[outcome] = counts.get(outcome, 0) + 1
    return counts


def report(root, run, examples):
    data = load_world(root, run)
    launches = data[data.launchWeek.notna()].sort_values(["launchWeek", "recordId"])
    print(f"\n{run} | observed {len(data)}, launches {len(launches)}, unknown type {data.type.isna().sum()}, "
          f"unknown formation genre {data.formationPrimaryGenre.isna().sum()}, missing launch material {launches.songSource.isna().sum()}")
    cohorts = {"period youth incl carry-in": data[data.youth], "live youth": launches[launches.youth],
               "live youth opening stars": launches[launches.youth & launches.star],
               "live true solos": launches[launches.type.isin(["SoloMale", "SoloFemale"])],
               "live solo opening stars": launches[launches.type.isin(["SoloMale", "SoloFemale"]) & launches.star],
               "all live": launches}
    print(pd.DataFrame({name: describe(rows) for name, rows in cohorts.items()}).T.to_string())
    untyped = data[data.type.isna() & data.formationPrimaryGenre.isin(TEEN_GENRES) & data.top10]
    print("Unclassified teen-genre Top 10 records, by route:", untyped.route.value_counts().to_dict())
    print("Next issue within 26 weeks of first observed, newly issued own Top 10, youth:",
          followup_routes(data[data.youth]))
    print("Observed source tags:", data.songSource.value_counts(dropna=False).to_dict())
    outside = data[data.route == "outside"]
    print("Outside-route singles / distinct songs:", len(outside), outside.songId.nunique(),
          "known youth outside Top 10s with earlier single seen:", (outside.youth & outside.top10 & outside.priorSingleSeen).sum())
    print("Live source route: count, median composition / recorded hook, count reaching Top 10")
    print(launches.groupby("route").agg(n=("recordId", "size"), raw=("compositionHook", "median"),
          recorded=("hookStrengthAtRelease", "median"), hits=("top10", "sum")).round(3).to_string())
    mature = launches[launches.launchWeek <= 91]
    print("Issued by week 91, same week-104 endpoint:", describe(mature))
    for name in ("live youth", "live youth opening stars", "live true solos", "all live"):
        own = cohorts[name].loc[lambda x: x.own]
        print(name, "composition hook >= .90", int(own.compositionHook.ge(.9).sum()), "/", len(own),
              "Top 10 picks", own.loc[own.top10, "outcome"].value_counts().to_dict())
        print(name, "own pick counts", own.outcome.fillna("unlogged").value_counts().to_dict())
        for ordinal in (4, 8):
            pairs = [(group.compositionHook.iloc[0], group.compositionHook.iloc[ordinal - 1])
                     for _, group in own.groupby("artistId") if len(group) >= ordinal]
            if pairs:
                pair = pd.DataFrame(pairs, columns=["first", "later"])
                print(name, "own single", ordinal, "paired acts", len(pair), "means", pair.mean().round(3).to_dict(),
                      "mean change", round((pair.later - pair["first"]).mean(), 3))
            else:
                print(name, "own single", ordinal, "paired acts 0")
        if name == "live true solos":
            print("Solo acts with most own Top 10s:", own[own.top10].groupby(["artistId", "artistName"]).size()
                  .sort_values(ascending=False).head(3).to_dict())
    if examples:
        print(launches[launches.artistId.isin(examples)][["artistId", "launchWeek", "recordId", "songSource", "outcome",
              "compositionHook", "hookStrengthAtRelease", "peak", "units", "unitsAtExit"]].to_string(index=False))


# ---- --writer-song-stock A/B (SimTools/WriterSongStockDirective.md §7) ------------------------------------------------

HISTORY = {  # 1960-61 targets from the directive's §2 tally; None where history has no counterpart.
    "youth Top 10s (period)": None, "youth own share": 15 / 35, "youth own by one-hit acts": 10 / 15,
    "youth groups >=2 own Top 10s": 1, "most own Top 10s, one group": 2,
    "solo Top 10s (period)": None, "solo own share": 40 / 150, "solo own by repeat self-writers": 19 / 40,
    "solos >=2 own Top 10s": 7, "most own Top 10s, one solo": 4,
}
MIX_1960 = {"self": .22, "staff/pro": .30, "standards": .20, "recent-hit covers": .18, "traditional": .10}
MIX_ROUTE = {"ArtistWritten": "self", "ArtistCowrittenWithProfessional": "self", "LabelStaffWriter": "staff/pro",
             "ExternalProfessional": "staff/pro", "CoverStandard": "standards", "CoverCatalogSong": "standards",
             "CoverRecentHit": "recent-hit covers", "TraditionalPublicDomain": "traditional", "AdaptedTraditional": "traditional"}


def nth_mean(frame, key, order, value, n):
    rows = frame.sort_values([key, order]).groupby(key)[value].apply(list)
    picked = [r[n - 1] for r in rows if len(r) >= n]
    return (round(sum(picked) / len(picked), 3), len(picked)) if picked else (None, 0)


def wss_metrics(root, run):
    data = load_world(root, run)
    m = {}
    hits = data[data.top10]
    for name, rows in (("youth", data[data.youth]), ("solo", data[data.type.isin(["SoloMale", "SoloFemale"])])):
        d = describe(rows)
        by_act = rows[rows.top10].groupby("artistId").own.sum()
        m[f"{name} Top 10s (period)"] = d["hits"]
        m[f"{name} own share"] = round(d["own_hits"] / d["hits"], 3) if d["hits"] else None
        if name == "youth":
            m["youth own by one-hit acts"] = round(d["own_hits_by_one_hit_act"] / d["own_hits"], 3) if d["own_hits"] else None
            m["youth own Top 10s / by one-hit acts"] = f'{d["own_hits"]} / {d["own_hits_by_one_hit_act"]}'
            m["youth groups >=2 own Top 10s"] = d["repeat_own_hit_acts"]
            m["most own Top 10s, one group"] = d["max_own_hits"]
        else:
            repeat = int(by_act[by_act >= 2].sum())
            m["solo own by repeat self-writers"] = round(repeat / d["own_hits"], 3) if d["own_hits"] else None
            m["solos >=2 own Top 10s"] = d["repeat_own_hit_acts"]
            m["most own Top 10s, one solo"] = d["max_own_hits"]
    # Opening youth-group stars: own / all live Top 10s and Top 10 chart weeks by year.
    launches = data[data.launchWeek.notna()]
    stars = launches[launches.youth & launches.star]
    m["opening youth stars own / all live Top 10s"] = f"{int(stars[stars.top10].own.sum())} / {int(stars.top10.sum())}"
    positions = pd.read_csv(csv_path(root, run, "records"), usecols=["week", "recordId", "artistId", "currentPosition"])
    star_ids = set(data.loc[data.youth & data.star, "artistId"])
    top = positions[positions.currentPosition.between(1, 10) & positions.artistId.isin(star_ids)]
    m["opening youth stars Top 10 weeks 1960 / 1961"] = f"{(top.week <= 52).sum()} / {(top.week > 52).sum()}"
    # Hooks of issued own singles by act, 1st / 4th / 8th.
    own = launches[launches.own]
    for n in (1, 4, 8):
        mean, acts = nth_mean(own, "artistId", "launchWeek", "compositionHook", n)
        m[f"issued own hook #{n} (acts)"] = f"{mean} ({acts})"
    # The single after an act's first own Top 10 (launched by week 90, next launch within 26 weeks).
    nxt = []
    for _, rel in launches.sort_values("launchWeek").groupby("artistId"):
        h = rel[rel.top10]
        if h.empty or not h.own.iloc[0] or h.launchWeek.iloc[0] > 90:
            continue
        after = rel[(rel.launchWeek > h.launchWeek.iloc[0]) & (rel.launchWeek <= h.launchWeek.iloc[0] + 26)]
        if not after.empty:
            nxt.append(after.iloc[0])
    nxt = pd.DataFrame(nxt)
    m["after first own Top 10: n / own / mean hook / Top 10"] = (
        f"{len(nxt)} / {int(nxt.own.sum())} / {round(nxt.compositionHook.mean(), 3)} / {int(nxt.top10.sum())}" if len(nxt) else "0")
    # Volume, outside supply and first-hit opportunities.
    m["singles issued"] = len(launches)
    m["outside professional singles issued"] = int((launches.route == "outside").sum())
    m["own singles issued"] = int(launches.own.sum())
    top40 = launches[launches.peak.le(40)]
    m["acts with a Top 40 launch"] = top40.artistId.nunique()
    m["...of them not opening-career acts"] = top40.loc[~top40.artistId.isin(set(data.loc[data.star | data.artistId.isin(
        load_opening_ids(root, run)), "artistId"])), "artistId"].nunique()
    slate = pd.read_csv(csv_path(root, run, "release-slate"), usecols=["slotId", "format", "state", "reason"]).drop_duplicates("slotId", keep="last")
    m["single slots missed (window expired)"] = int(((slate.format == "Single") & (slate.state == "Cancelled") & (slate.reason == "window-expired")).sum())
    projects = pd.read_csv(csv_path(root, run, "programme-projects"), usecols=["action"])
    m["record-own-session reviews"] = int((projects.action == "record-own-session").sum())
    log = log_path(root, run).read_text(encoding="utf-8-sig", errors="replace")
    empties = re.findall(r"own-session-empty .*fallback=(\S+)", log)
    m["own-session-empty (outside/wait/miss)"] = "/".join(str(empties.count(k)) for k in ("outside-song", "wait", "miss"))
    year1 = launches[launches.launchWeek <= 52]
    mix = year1.songSource.map(MIX_ROUTE).value_counts(normalize=True)
    m["1960 mix self/pro/std/hit/trad"] = "/".join(f"{mix.get(k, 0):.2f}" for k in MIX_1960)
    # Drafted (finished) hooks from the writer-song export, switch-on worlds only.
    songs_path = root / f"{run}-writer-songs.csv"
    if songs_path.exists():
        songs = pd.read_csv(songs_path)
        clock = songs[songs.opening == 0]
        m["book songs: opening kept / clock written"] = f"{int(songs.opening.sum())} / {len(clock)}"
        m["mean hook: opening book / clock"] = f"{songs[songs.opening == 1].hook.mean():.3f} / {clock.hook.mean():.3f}"
        for n in (1, 4, 8):
            mean, acts = nth_mean(clock, "leadWriter", "ordinal", "hook", n)
            m[f"drafted clock hook #{n} (writers)"] = f"{mean} ({acts})"
        m["spent by route"] = (songs.recordId.fillna("").str.extract(r"^(opening|gen|player)")[0].value_counts().to_dict())
        summary = re.findall(r"WRITER_SONG_STOCK summary (.*)", log)
        if summary:
            m["counters"] = summary[-1][:400]
    return m


def load_opening_ids(root, run):
    log = log_path(root, run)
    return set(re.findall(r"^OPENING_CAREER artist=(\S+)", log.read_text(encoding="utf-8-sig", errors="replace"), re.M))


def wss_report(root, runs):
    """Pairs <prefix>-on-<seed> with <prefix>-ctl-<seed>; prints each seed separately against the history targets."""
    by_seed = {}
    for run in runs:
        arm, seed = run.split("-")[-2:]
        by_seed.setdefault(seed, {})[arm] = run
    for seed, arms in sorted(by_seed.items()):
        cols = {arm: wss_metrics(root, run) for arm, run in sorted(arms.items())}
        keys = list(dict.fromkeys(k for c in cols.values() for k in c))
        table = pd.DataFrame({arm: [c.get(k, "") for k in keys] for arm, c in cols.items()}, index=keys)
        table["history 1960-61"] = [HISTORY.get(k, "") if HISTORY.get(k) is not None else "" for k in keys]
        table.loc["1960 mix self/pro/std/hit/trad", "history 1960-61"] = "/".join(f"{v:.2f}" for v in MIX_1960.values())
        print(f"\n== seed {seed} ==")
        with pd.option_context("display.max_colwidth", 90, "display.width", 220):
            print(table.to_string())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", nargs="+")
    parser.add_argument("--root", type=Path, default=Path("SimLogs"))
    parser.add_argument("--examples", nargs="+", default=[])
    parser.add_argument("--wss", action="store_true", help="score <prefix>-{on,ctl}-<seed> pairs for --writer-song-stock")
    args = parser.parse_args()
    if args.wss:
        wss_report(args.root, args.runs)
    else:
        for run_name in args.runs:
            report(args.root, run_name, args.examples)
