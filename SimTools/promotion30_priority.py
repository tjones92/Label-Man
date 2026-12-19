"""Mid-tier single assignment experiment. Decision pairs are local, not cross-world artist matches."""
import argparse
from collections import defaultdict

import pandas as pd

from promotion30_debut import measure
from promotion30_meeting import LOGS, source


def decisions(slots, pairs):
    """Replay the observed slate in log order, including multiple choices at one meeting."""
    active = defaultdict(set)
    owner = {}
    snapshots = {}
    wanted = {(p.label, p.slot): p for p in pairs.itertuples()}
    if (len(wanted) != len(pairs) or pairs.newcomer.duplicated().any() or pairs.due.any()
            or pairs["rank"].le(1).any() or pairs.score.gt(pairs.originalScore).any()):
        raise ValueError("Invalid priority decisions")
    passed = set()
    used = set()
    for s in slots.itertuples():
        key = (s.label, s.slot)
        if s.reason == "displaced-by-newcomer":
            if key not in wanted or wanted[key].original != s.artist:
                raise ValueError("Missing original winner")
            passed.add(key)
        if s.event == "chosen":
            if s.reason == "selected-newcomer-priority":
                p = wanted[key]
                if (p.newcomer != s.artist or p.week != s.week or p.intended != s.intended
                        or s.artist in used or active[s.label, s.artist] or key in snapshots):
                    raise ValueError("Inconsistent newcomer opportunity")
                snapshots[key] = (s.Index, len(active[s.label, p.original]))
            used.add(s.artist)
        if s.event in ("chosen","passed","excluded"):
            continue
        old = owner.pop(key, None)
        if old is not None:
            active[s.label, old].discard(s.slot)
        if s.event not in ("Issued","Cancelled","AwaitingDelivery"):
            owner[key] = s.artist
            active[s.label, s.artist].add(s.slot)
    if passed != set(wanted) or set(snapshots) != set(wanted):
        raise ValueError("Unpaired slate decision")
    return pd.DataFrame([dict(label=k[0], slot=k[1], order=v[0], otherOpen=v[1])
                         for k,v in snapshots.items()])


def groups(frame, key):
    return {k: list(g.itertuples()) for k,g in frame.groupby(key, sort=False)}


def gaps(p, artist, picks, launches, albums, closes, issues, all_singles):
    """An issue after a lost decision may come from earlier work. Keep the two measures separate."""
    key = (p.label, artist)
    later = [s for s in picks.get(key, []) if s.Index > p.order]
    singles = [s for s in launches.get(key, []) if s.week > p.week]
    lps = [s for s in albums.get(key, []) if s.week > p.week]
    weeks = closes.get(key, set())
    replacements = [issues[p.label,s.slot] for s in later if (p.label,s.slot) in issues
                    and issues[p.label,s.slot].artist == artist]
    return dict(pick=later[0].week-p.week if later else None,
                nextIntended=later[0].intended-p.week if later else None,
                replacementIssue=min((s.week-p.week for s in replacements), default=None),
                otherLabelSingle=min((s.week-p.week for s in all_singles.get(artist, [])
                                      if s.label != p.label and s.week > p.week), default=None),
                single=min((s.week-p.week for s in singles), default=None),
                lp=min((s.week-p.week for s in lps), default=None),
                top40=min((s.hit-p.week for s in singles if pd.notna(s.hit)), default=None),
                present26=p.week+26 in weeks, present52=p.week+52 in weeks)


def compare_incumbents(out, roster, baseline):
    """Require a shared pre-intervention contract and the same sequence at decision time.

    Descriptive comparison only. Even the same date can have different competitors after divergence.
    """
    before = out.week.min() - 1
    control = source(baseline, "p30-roster")
    key = ["label","artist","sequence","start"]
    def contracts(frame):
        return set(frame.loc[frame.week.eq(before), key].itertuples(index=False, name=None))
    initial = contracts(control)
    if not before or contracts(roster) != initial:
        raise ValueError("No common roster before treatment")
    def members(frame):
        subset = frame[frame.artist.isin(out.original)]
        return set(subset[["week", *key]].itertuples(index=False, name=None))
    active = members(control) & members(roster)
    common = {(week,label,artist) for week,label,artist,seq,start in active
              if (label,artist,seq,start) in initial}
    slots = source(baseline, "p30-slate")
    winners = {(s.label,s.slot):s.artist for s in slots[slots.event.eq("chosen")].itertuples()}
    chart = source(baseline, "records", ["recordId","week","currentPosition"])
    hits = chart[chart.currentPosition.between(1,40)].groupby("recordId").week.min()
    singles = source(baseline, "single-launch-quality")
    singles["hit"] = singles.singleId.map(hits)
    catalogue = groups(singles, ["labelId","artistId"])
    rows = []
    for p in out.itertuples():
        matched = (p.week,p.label,p.original) in common
        records = [s for s in catalogue.get((p.label,p.original), []) if s.week > p.week] if matched else []
        rows.append(dict(sharedContract=matched,
                         wonBaselineSlot=matched and winners.get((p.label,p.slot)) == p.original,
                         baselineSingle=min((s.week-p.week for s in records), default=None),
                         baselineTop40=min((s.hit-p.week for s in records if pd.notna(s.hit)), default=None)))
    return out.join(pd.DataFrame(rows, index=out.index))


def trace(arm, seed, baseline):
    run = f"{arm}-requests-{seed}"
    slots = source(run, "p30-slate")
    pairs = source(run, "p30-priority")
    snapshots = decisions(slots, pairs)
    pairs = pairs.merge(snapshots, on=["label","slot"], validate="1:1").sort_values("order")
    names = source(run, "label-directory", ["labelId","labelName"]).set_index("labelId").labelName
    pairs["labelName"] = pairs.label.map(names)
    artists = pd.concat([source(run, stream, ["artistId","stageName"]) for stream in
                         ("lineup-events","musician-recognition","lineup-credits")]).groupby("artistId").stageName.last()
    for role in ("original","newcomer"):
        pairs[role+"Name"] = pairs[role].map(artists)
    pairs["seed"] = seed
    pairs["firstLoss"] = ~pairs.original.duplicated()
    pairs["observed"] = source(run, "p30-clock").week.max() - pairs.week
    keys = ["label","artist"]
    roster = source(run, "p30-roster")
    closes = roster.groupby(keys).week.agg(set).to_dict()
    status = roster[["week","label","artist","start","sequence","releases","hits"]].rename(
        columns={"artist":"original","start":"originalStart","sequence":"originalSequence",
                 "releases":"originalTermReleases","hits":"originalPriorHits"})
    pairs = pairs.merge(status, on=["week","label","original"], how="left", validate="m:1")
    events = source(run, "artist-population-events")
    signed = events[events.eventType.eq("signing")].set_index("artistId")
    pairs["signed"] = pairs.newcomer.map(signed.week)
    if not (pairs.week - pairs.signed).between(0,51).all() or not pairs.label.eq(pairs.newcomer.map(signed.labelId)).all():
        raise ValueError("Priority given outside a first signing")
    chart = source(run, "records", ["recordId","week","currentPosition"])
    hits = chart[chart.currentPosition.between(1,40)].groupby("recordId").week.min()
    singles = source(run, "single-launch-quality").rename(columns={"artistId":"artist","labelId":"label"})
    singles["hit"] = singles.singleId.map(hits)
    projects = source(run, "album-projects")
    albums = projects[projects.terminalState.eq("Released")].merge(
        source(run,"album-composition",["recordId","artistId"]), left_on="albumRecordId",
        right_on="recordId", validate="1:1").rename(columns={"currentLabelId":"label","artistId":"artist","dropWeek":"week"})
    issued = {(s.label,s.slot):s for s in slots[slots.event.eq("Issued")].itertuples()}
    args = (groups(slots[slots.event.eq("chosen")], keys), groups(singles,keys), groups(albums,keys),
            closes, issued, groups(singles,"artist"))
    first_issue = pd.concat([singles[["artist","week"]],albums[["artist","week"]]]).groupby("artist").week.min()
    pairs["originalPriorIssueInRun"] = pairs.original.map(first_issue).le(pairs.week)
    pairs["originalFirstSigning"] = pairs.original.map(signed.week)
    history = groups(slots[~slots.event.isin(["passed","excluded","chosen"])], ["label","slot"])
    rows = []
    for p in pairs.itertuples(index=False):
        row = p._asdict()
        trail = history[p.label,p.slot]
        last = trail[-1]
        row.update(lastEvent=last.event, lastReason=last.reason, lastArtist=last.artist,
                   issueWeek=last.week if last.event == "Issued" else None,
                   issueRecord=last.record if last.event == "Issued" else None,
                   slotHit=hits.get(last.record) if last.event == "Issued" else None,
                   prepared=any(s.artist == p.newcomer and s.event == "Ready" for s in trail),
                   blockers="|".join(sorted({s.reason for s in trail if s.event=="Postponed" and s.artist==p.newcomer})))
        for role in ("original","newcomer"):
            stats = gaps(p, getattr(p,role), *args)
            row.update({role+"_"+k: v for k,v in stats.items()})
        rows.append(row)
    out = compare_incumbents(pd.DataFrame(rows), roster, f"{baseline}-requests-{seed}")
    out.to_csv(LOGS / f"{run}-displacements.csv", index=False)
    return out


def summarize(x, weeks):
    complete = x[x.observed.ge(weeks)]
    unique = complete[complete.firstLoss]
    issued = complete.issueWeek.le(complete.week + weeks) & complete.lastArtist.eq(complete.newcomer)
    result = dict(window=weeks, changes=len(complete), artists=len(unique), preexisting=unique.otherOpen.gt(0).sum(),
                  assignedIssued=issued.sum(), assignedTop40=(issued & complete.slotHit.le(complete.week+weeks)).sum(),
                  sameMeeting=unique.original_pick.eq(0).sum(), pickBy8=unique.original_pick.le(8).sum(),
                  stillPresentNoSingle=(unique["original_present"+str(weeks)] & ~unique.original_single.le(weeks)).sum())
    for role, frame in (("original",unique),("newcomer",complete)):
        for field in ("pick","single","lp","top40","replacementIssue","otherLabelSingle"):
            result[role+"_"+field] = frame[role+"_"+field].le(weeks).sum()
        result[role+"_neither"] = (~frame[role+"_single"].le(weeks) & ~frame[role+"_lp"].le(weeks)).sum()
    if "sharedContract" in unique:
        matched = unique[unique.sharedContract]
        result.update(matched=len(matched), sameSlot=matched.wonBaselineSlot.sum(),
                      controlIssued=matched.baselineSingle.le(weeks).sum(),
                      trialIssued=matched.original_single.le(weeks).sum(),
                      controlHits=matched.baselineTop40.le(weeks).sum(),
                      trialHits=matched.original_top40.le(weeks).sum())
    return result


def artist_table(pairs):
    """One row per world and displaced artist, with absolute dates and explicit censoring."""
    x = pairs[pairs.firstLoss].copy()
    x["losses"] = x.original.map(pairs.original.value_counts())
    x["lastLoss"] = x.original.map(pairs.groupby("original").week.max())
    for col in ("original_pick","original_single","original_lp","original_replacementIssue",
                "original_top40","original_otherLabelSingle","baselineSingle"):
        x[col] = (x.week + x[col]).astype("Int64")
    x["at26"] = "incomplete"
    seen = x.observed.ge(26)
    x.loc[seen,"at26"] = "neither"
    x.loc[seen & x.original_lp.le(x.week+26),"at26"] = "LP only"
    x.loc[seen & x.original_single.le(x.week+26),"at26"] = "single"
    headings = dict(seed="seed",labelName="label",original="artistId",originalName="artist",
                    originalState="careerAtLoss",hot="recentHit",otherOpen="otherOpenSingles",
                    losses="timesDisplaced",week="firstLossWeek",lastLoss="lastLossWeek",
                    intended="firstLostDate",original_pick="nextSelectionWeek",
                    original_single="nextSingleWeek",original_replacementIssue="newSelectionIssuedWeek",
                    original_lp="nextAlbumWeek",original_top40="newSingleTop40Week",
                    original_otherLabelSingle="otherLabelSingleWeek",at26="sameLabelWithin26",
                    observed="remainingWeeks",sharedContract="comparableContract",
                    wonBaselineSlot="wonExactDateInBaseline",baselineSingle="baselineNextSingleWeek")
    return x[list(headings)].rename(columns=headings).sort_values(
        ["timesDisplaced","firstLossWeek"], ascending=[False,True])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", default="p30a-meeting")
    parser.add_argument("--priority", default="p30d-priority")
    options = parser.parse_args()
    worlds, losses, artists = [], [], []
    for seed in (1001, 2002):
        for arm in (options.baseline, options.priority):
            worlds.extend(measure(arm, seed))
        pairs = trace(options.priority, seed, options.baseline)
        artists.append(artist_table(pairs))
        first = pairs.week.min()
        for name in ("weeks","p30-clock"):
            a,b = [source(f"{arm}-requests-{seed}",name) for arm in (options.baseline, options.priority)]
            pd.testing.assert_frame_equal(a[a.week.lt(first)], b[b.week.lt(first)])
        print(seed, "first change", first, "all decisions", len(pairs), "unique artists", pairs.original.nunique())
        for weeks in (26,52):
            losses.append(dict(seed=seed, **summarize(pairs,weeks)))
    pd.concat(artists, ignore_index=True).to_csv(LOGS / f"{options.priority}-artists.csv", index=False)
    for data, suffix in [(worlds,"summary"),(losses,"followup")]:
        table = pd.DataFrame(data)
        table.to_csv(LOGS / f"{options.priority}-{suffix}.csv", index=False)
        print(table.to_string(index=False))
