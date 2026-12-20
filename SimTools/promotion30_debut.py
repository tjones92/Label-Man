"""Compare uninterrupted 105-week #30 runs with only debut spacing changed."""
import argparse

import pandas as pd

from promotion30_expiry import access, validate_run
from promotion30_first_year import observe
from promotion30_meeting import LOGS, source

TIERS = ("Major", "MidTier", "Independent", "Small", "Boutique")


def timing(acts):
    lp = acts.route.eq("LP")
    idle = acts.route.eq("neither")
    return dict(signed=len(acts), **{f"by{w}": acts["first"].lt(w).sum() for w in (8, 13, 26, 52)},
                singleFirst=acts.route.eq("single").sum(), lpFirst=lp.sum(),
                simultaneous=acts.route.eq("both").sum(), neither=idle.sum(),
                lpFirstBefore18=(lp & acts.lp.lt(18)).sum(), lpFirstAt18=(lp & acts.lp.eq(18)).sum(),
                medianLPFirst=acts.loc[lp, "lp"].median(),
                singleBefore6=acts.single.lt(6).sum(), singleBy52=acts.single.lt(52).sum(),
                lpBy52=acts.lp.lt(52).sum(), noSingleChoiceIdle=(idle & acts.chosenAt.isna()).sum(),
                readySingleIdle=(idle & acts.ReadyAt.notna()).sum())


def followups(singles, chart):
    # First observed Top 40 per artist/launch label from new singles in the run.
    # Each pair gets 26 further weeks. Same-week issues cannot be a response.
    keys = ["artistId", "labelId"]
    first = chart[chart.currentPosition.between(1, 40)].groupby("recordId").week.min()
    hits = singles.assign(hit=singles.singleId.map(first))
    hits = hits[hits.hit.between(hits.week, 79)].sort_values("hit").drop_duplicates(keys)
    later = singles[keys + ["week"]].merge(hits[keys + ["hit"]], on=keys, validate="m:1")
    later["gap"] = later.week - later.hit
    soonest = later[later.gap.gt(0)].groupby(keys).gap.min()
    return hits.join(soonest, on=keys)


def measure(arm, seed):
    run = f"{arm}-requests-{seed}"
    validate_run(run)
    clock = source(run, "p30-clock")
    if clock.week.tolist() != list(range(1, 106)) or not clock.week.eq(clock.programmeWeek).all():
        raise ValueError(f"Unaligned or incomplete programme clock in {run}")
    access(run, verbose=False)
    acts = observe(seed, arm, TIERS)
    acts.to_csv(LOGS / f"{run}-first-year.csv", index=False)
    singles = source(run, "single-launch-quality")
    chart = source(run, "records", ["recordId", "week", "currentPosition"])
    hits = followups(singles, chart)
    projects = source(run, "album-projects")
    albums = projects[projects.terminalState.eq("Released")]
    album_dates = albums.merge(source(run, "album-composition", ["recordId","artistId"]),
                               left_on="albumRecordId", right_on="recordId", validate="1:1")
    money = source(run, "market-revenue")
    money = money[money.period.eq("weekly") & money.releaseFormat.eq("All")]
    resources = source(run, "programme-resources")
    rows = []
    for tier in (*TIERS, "All"):
        def select(frame, column="tier"):
            return frame if tier == "All" else frame[frame[column].eq(tier)]
        h = select(hits)
        r = select(resources)
        cohort = select(acts)
        # Across all subsequent observed launches by these artists, even after a label change.
        tracks = singles[singles.artistId.isin(cohort.artist)].sort_values("week")
        short = tracks[tracks.groupby("artistId").week.diff().lt(6)]
        lps = album_dates[album_dates.artistId.isin(cohort.artist)].sort_values("dropWeek")
        m = money[money.labelTier.eq(tier)]
        if len(m) != 105:
            raise ValueError(f"Incomplete financial series for {tier}")
        rows.append(dict(arm=arm, seed=seed, tier=tier, **timing(cohort),
                         shortSingleGaps=len(short), shortPromoGaps=short.strategy.eq("AlbumWithPromo").sum(),
                         shortAlbumGaps=lps.groupby("artistId").dropWeek.diff().lt(18).sum(),
                         singles=len(select(singles)), albums=len(select(albums, "tierAtSchedule")),
                         hitPairs=len(h), next13=h.gap.le(13).sum(), next26=h.gap.le(26).sum(),
                         dueActWeeks=r.dueFollowUps.sum(), unplannedActWeeks=r.unplannedFollowUps.sum(),
                         units=m.totalMarketUnits.sum(), labelNet=round(m.labelNet.sum(), 2)))
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", default="p30a-meeting")
    parser.add_argument("--debut", default="p30c-debut")
    args = parser.parse_args()
    rows = []
    for seed in (1001, 2002):
        runs = [f"{arm}-requests-{seed}" for arm in (args.baseline, args.debut)]
        for suffix in ("p30-clock", "weeks"):
            pd.testing.assert_frame_equal(source(runs[0], suffix).head(1), source(runs[1], suffix).head(1))
        for arm in (args.baseline, args.debut):
            rows.extend(measure(arm, seed))
    summary = pd.DataFrame(rows)
    summary.to_csv(LOGS / f"{args.debut}-summary.csv", index=False)
    print(summary.to_string(index=False))
