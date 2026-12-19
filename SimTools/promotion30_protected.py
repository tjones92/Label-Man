"""Compare original scheduling, newcomer priority and priority with repeat protection."""
import argparse

import pandas as pd

from promotion30_debut import measure
from promotion30_expiry import validate_run
from promotion30_priority import LOGS, artist_table, groups, source, summarize, trace


def replay(slots, signings, protected):
    """Count decisions in file order. An intervening selection can be in the same meeting."""
    pending, saves, repeats = {}, [], []
    blocked = {}
    for s in slots[slots.reason.eq("newcomer-blocked-by-protection")].itertuples():
        if (s.label, s.slot) in blocked or s.event != "passed":
            raise ValueError("Ambiguous blocked candidate")
        blocked[s.label, s.slot] = s.artist
    for s in slots[slots.event.eq("chosen") | slots.reason.eq("displaced-by-newcomer")].itertuples():
        key = (s.label, s.artist)
        prior = pending.get(key)
        if prior and any(prior.week < w <= s.week for w in signings.get(s.artist, ())):
            pending.pop(key)
            prior = None
        if s.event == "chosen":
            if s.reason == "protected-repeat-winner":
                if not protected or prior is None:
                    raise ValueError("Protected win without an outstanding loss")
                saves.append(dict(week=s.week, label=s.label, slot=s.slot, intended=s.intended,
                                  order=s.Index, artist=s.artist, lossWeek=prior.week, lostSlot=prior.slot,
                                  blocked=blocked.pop((s.label, s.slot))))
            pending.pop(key, None)
        else:
            if prior:
                repeats.append((s.week, s.label, s.artist))
            pending[key] = s
    if blocked or (protected and repeats):
        raise ValueError("Unpaired protected choice or repeated loss without a win")
    return saves, repeats


def protected_dates(run, seed, slots, saves):
    keys = ["label", "artist"]
    picks = groups(slots[slots.event.eq("chosen")], keys)
    singles = source(run,"single-launch-quality").rename(columns={"labelId":"label","artistId":"artist"})
    launches = groups(singles, keys)
    projects = source(run, "album-projects")
    albums = projects[projects.terminalState.eq("Released")].merge(
        source(run,"album-composition",["recordId","artistId"]), left_on="albumRecordId",
        right_on="recordId", validate="1:1").rename(columns={"currentLabelId":"label","artistId":"artist","dropWeek":"week"})
    lps = groups(albums, keys)
    chart = source(run,"records",["week","recordId","currentPosition"])
    hits = chart[chart.currentPosition.between(1,40)].groupby("recordId").week.min()
    labels = source(run,"label-directory",["labelId","labelName"]).set_index("labelId").labelName
    names = pd.concat([source(run, stream, ["artistId","stageName"]) for stream in
                       ("lineup-events","musician-recognition","lineup-credits")]).groupby("artistId").stageName.last()
    final = {(s.label,s.slot):s for s in slots[~slots.event.isin(["chosen","passed","excluded"])].itertuples()}
    for row in saves:
        label, week = row["label"], row["week"]
        last = final[label,row["slot"]]
        own = last.event == "Issued" and last.artist == row["artist"]
        row.update(seed=seed, labelName=labels.get(label), lastEvent=last.event, lastReason=last.reason,
                   lastArtist=last.artist, ownIssue=last.week if own else None,
                   ownHit=hits.get(last.record) if own else None)
        for role in ("artist","blocked"):
            key = (label,row[role])
            row[role+"Name"] = names.get(row[role])
            row[role+"NextPick"] = min((s.week for s in picks.get(key,[]) if s.Index > row["order"]), default=None)
            for suffix, releases in (("Single",launches),("Album",lps)):
                row[role+suffix] = min((s.week for s in releases.get(key,[]) if s.week > week), default=None)
    return pd.DataFrame(saves)


def loss_counts(pairs, weeks):
    x = pairs[pairs.firstLoss & pairs.observed.ge(weeks)].copy()
    first = pairs.groupby("original").week.transform("min")
    n = pairs[pairs.week.le(first + weeks)].groupby("original").size()
    repeat = x.original.map(n).gt(1)
    singles = x.original_single.le(weeks)
    return dict(repeatArtists=repeat.sum(), repeatWithSingle=(repeat & singles).sum(),
                singleBy13=x.original_single.le(13).sum(),
                medianWaitIssued=x.loc[singles,"original_single"].median(),
                selectionBy13=x.original_pick.le(13).sum())


def check_prefix(a, b, first):
    for suffix in ("weeks","p30-clock"):
        x,y = source(a,suffix),source(b,suffix)
        pd.testing.assert_frame_equal(x[x.week.lt(first)], y[y.week.lt(first)])


def opening_cohort(run):
    """A fixed set at risk, independent of whether either policy later displaces the act."""
    keys = ["label","artist"]
    roster = source(run,"p30-roster",["week","label","artist","start"])
    resources = source(run,"p30-resources",["week","label","tier"])
    labels = resources.loc[resources.week.eq(1) & resources.tier.eq("MidTier"),"label"]
    acts = roster[roster.week.eq(1) & roster.start.eq(0) & roster.label.isin(labels)]
    acts = acts[keys].sort_values(keys).reset_index(drop=True)
    singles = source(run,"single-launch-quality",["labelId","artistId","week","singleId"]).rename(
        columns={"labelId":"label","artistId":"artist"})
    projects = source(run,"album-projects")
    albums = projects[projects.terminalState.eq("Released")].merge(
        source(run,"album-composition",["recordId","artistId"]), left_on="albumRecordId",
        right_on="recordId", validate="1:1").rename(columns={"currentLabelId":"label","artistId":"artist","dropWeek":"week"})
    chart = source(run,"records",["week","recordId","currentPosition"])
    singles["hit"] = singles.singleId.map(chart[chart.currentPosition.between(1,40)].groupby("recordId").week.min())
    for col,data in [("single",singles),("album",albums)]:
        acts = acts.join(data.groupby(keys).week.min().rename(col),on=keys)
    acts = acts.join(singles.groupby(keys).hit.min().rename("hit"),on=keys)
    return acts


def compare(baseline, priority, protected):
    # Reuse the two complete prior arms scored by promotion30_priority.py.
    existing = pd.read_csv(LOGS / f"{priority}-summary.csv")
    if set(existing.arm) != {baseline,priority}:
        raise ValueError("Regenerate the unrestricted comparison against the requested baseline")
    worlds, counts, windows, protections, artists = existing.to_dict("records"), [], [], [], []
    cohorts = []
    for seed in (1001,2002):
        base, unres, trial = [f"{a}-requests-{seed}" for a in (baseline,priority,protected)]
        validate_run(base)
        validate_run(unres)
        worlds.extend(measure(protected,seed))
        opening = None
        for arm,run in [(baseline,base),(priority,unres),(protected,trial)]:
            acts = opening_cohort(run)
            if opening is None:
                opening = acts[["label","artist"]]
            else:
                pd.testing.assert_frame_equal(opening,acts[["label","artist"]])
            cohorts.append(acts.assign(seed=seed,arm=arm))
        for arm,run in [(priority,unres),(protected,trial)]:
            policy = arm == protected
            pairs = trace(arm,seed,baseline) if policy else pd.read_csv(LOGS / f"{run}-displacements.csv")
            slots = source(run,"p30-slate")
            events = source(run,"artist-population-events",["artistId","week","eventType"])
            signings = events[events.eventType.isin(["signing","re-signing"])].groupby("artistId").week.agg(list)
            saves, repeats = replay(slots, signings, policy)
            if len(pairs) != slots.reason.eq("displaced-by-newcomer").sum():
                raise ValueError("Inconsistent loss file")
            if policy:
                check_prefix(base,trial,pairs.week.min())
                check_prefix(unres,trial,saves[0]["week"])
                protections.append(protected_dates(run,seed,slots,saves))
                artists.append(artist_table(pairs))
            losses = pairs.original.value_counts()
            counts.append(dict(arm=arm,seed=seed,decisions=len(pairs),artists=len(losses),
                               repeatArtists=losses.gt(1).sum(),maxLosses=losses.max(),
                               lossesBeforeNewWin=len(repeats),protectedWins=len(saves)))
            for weeks in (26,52):
                windows.append(dict(arm=arm,seed=seed,**summarize(pairs,weeks),**loss_counts(pairs,weeks)))
    for suffix,frame in [("summary",pd.DataFrame(worlds)),("decisions",pd.DataFrame(counts)),
                         ("followup",pd.DataFrame(windows)),("protected-dates",pd.concat(protections)),
                         ("artists",pd.concat(artists)),("opening",pd.concat(cohorts))]:
        frame.to_csv(LOGS / f"{protected}-{suffix}.csv",index=False)
    print(pd.DataFrame(counts).to_string(index=False))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", default="p30a-meeting")
    parser.add_argument("--priority", default="p30d-priority")
    parser.add_argument("--protected", default="p30e-protected")
    args = parser.parse_args()
    compare(args.baseline,args.priority,args.protected)
