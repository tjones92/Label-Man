"""Calendar pressure in the existing mid-tier single programme, with no simulation edits."""
import argparse
import pandas as pd
from promotion30_meeting import LOGS, source


def match_calendar(acts, slots, weeks, allow_existing):
    """Count distinct dated intentions, not repeated reviews or unobserved spare capacity.

    Give each first signing one turn in signing order. The earliest proposed session
    is the next week and its issue slot must be at least a week later. Use original
    plans only. Actual readiness, funding and displacement are separate questions.
    """
    claimed = set()
    result = []
    by_label = {label: list(group.itertuples()) for label, group in
                slots.sort_values(["intended", "slot"]).groupby("label")}
    for a in acts.sort_values(["signed", "label", "artist"]).itertuples():
        choices = [s for s in by_label.get(a.label, [])
                   if (s.label, s.slot) not in claimed
                   and a.signed + 2 <= s.intended <= a.signed + weeks + 1
                   and s.week <= s.intended - 2 and (allow_existing or s.week >= a.signed)]
        # Prefer the act's own intention when available in this retrospective window.
        slot = next((s for s in choices if s.artist == a.artist), choices[0] if choices else None)
        row = dict(label=a.label, artist=a.artist, signed=a.signed, weeks=weeks,
                   existing=allow_existing, matched=slot is not None, same=False, prior=False)
        if slot is not None:
            claimed.add((slot.label, slot.slot))
            row.update(slot=slot.slot, winner=slot.artist, same=slot.artist == a.artist,
                       prior=slot.week < a.signed, session=slot.intended-1)
        result.append(row)
    return pd.DataFrame(result)


def visible_slots(acts, slots, slate, material, roster):
    """Use only the signing close. Protect every hit act and any sign of work on a slot."""
    keys = ["label","slot"]
    # Anything beyond the initial proposal, including a breakout reassignment,
    # disqualifies the slot. Do not read the eventual outcome as of signing.
    moved = slate[~slate.event.isin(["chosen","passed","excluded"]) &
                  ~slate.reason.eq("programme-review")].groupby(keys).week.min()
    touched = material.rename(columns={"labelId":"label","slotId":"slot"}).groupby(keys).week.min()
    dated = slots.join(moved.rename("change"), on=keys).join(touched.rename("search"), on=keys)
    dated = dated.rename(columns={"artist":"winner","week":"planned"})
    days = acts[["label","signed","artist"]].merge(dated, on="label")
    days = days[days.planned.le(days.signed) & (days.intended - days.signed).between(2,9)]
    owners = roster.rename(columns={"week":"signed","artist":"winner"})
    days = days.merge(owners[["label","signed","winner","hits"]], on=["label","signed","winner"],
                      how="left", validate="m:1")
    clean = days[(days.change.isna() | days.change.gt(days.signed)) &
                 (days.search.isna() | days.search.gt(days.signed)) &
                 (days.hits.eq(0) | days.artist.eq(days.winner))]
    options = {artist: list(g.itertuples()) for artist, g in
               clean.sort_values(["intended","slot"]).groupby("artist")}
    claimed, assignments = set(), []
    for a in acts.sort_values(["signed","label","artist"]).itertuples():
        available = [s for s in options.get(a.artist, []) if (s.label,s.slot) not in claimed]
        if available:
            pick = next((s for s in available if s.winner == a.artist), available[0])
            assignments.append(pick)
            claimed.add((pick.label,pick.slot))
    return len(set(days.artist)), len(assignments), sum(s.artist == s.winner for s in assignments)


def estimate(arm, seed):
    run = f"{arm}-requests-{seed}"
    acts = pd.read_csv(LOGS / f"{run}-access.csv")
    acts = acts[acts.tier.eq("MidTier")]  # Weeks 1–80. All windows end inside the run.
    slate = source(run, "p30-slate")
    clock = source(run, "p30-clock")
    if not clock.week.eq(clock.programmeWeek).all():
        raise ValueError("Use a continuous run with aligned calendar weeks")
    slots = slate[slate.event.eq("chosen")]
    if slots.duplicated(["label","slot"]).any():
        raise ValueError("Repeated original slot")
    visible = visible_slots(acts, slots, slate, source(run, "programme-material-search"),
                            source(run, "p30-roster"))
    print(seed, "any visible, untouched assigned, own winner", visible)
    rows = pd.concat([match_calendar(acts, slots, w, existing)
                      for w in (8,13) for existing in (False,True)], ignore_index=True)
    rows["seed"] = seed
    # Only after matching: what was on the other side of these dates?
    issued = slate.loc[slate.event.eq("Issued"), ["label","slot","artist","record"]].rename(
        columns={"artist":"issuedArtist"})
    rows = rows.merge(issued, on=["label","slot"], how="left", validate="m:1")
    chart = source(run, "records", ["recordId", "currentPosition"])
    rows["changed"] = rows.matched & ~rows.same
    rows["issuedOther"] = rows.changed & rows.record.notna() & rows.issuedArtist.ne(rows.artist)
    rows["hitOther"] = rows.issuedOther & rows.record.isin(chart.loc[chart.currentPosition.between(1,40), "recordId"])
    launches = source(run, "single-launch-quality")
    singles = launches[launches.tier.eq("MidTier") & launches.strategy.eq("OrphanSingle")
                       & launches.careerState.eq("NewSigning")]
    costs = singles.merge(source(run, "release-campaign-costs"), left_on="singleId", right_on="recordId",
                          validate="1:1")
    print(seed, len(costs), "new-signing standalone singles, median production",
          round(costs.productionCost.median(), 2))
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--arm", default="p30a-meeting")
    arm = parser.parse_args().arm
    out = pd.concat([estimate(arm, seed) for seed in (1001, 2002)])
    out.to_csv(LOGS / f"{arm}-session-calendar.csv", index=False)
    print(out.groupby(["seed","weeks","existing"]).agg(
        signed=("artist","size"), matched=("matched","sum"), same=("same","sum"), prior=("prior","sum"),
        changed=("changed","sum"), issued=("issuedOther","sum"), hits=("hitOther","sum")).to_string())
