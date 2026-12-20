"""Read first-signing opportunity timing from the Promotion30Expiry baseline outputs."""
import pandas as pd
from promotion30_meeting import LOGS, source


def observe(seed, arm="p30a-meeting", tiers=("Major", "MidTier", "Independent")):
    run = f"{arm}-requests-{seed}"
    a = pd.read_csv(LOGS / f"{run}-access.csv")
    a = a[a.signed.le(54) & a.tier.isin(tiers)].copy()
    events = source(run, "artist-population-events")
    terms = events[events.eventType.eq("signing")].set_index("artistId")
    a["sides"] = a.artist.map(terms.contractSinglesObligation)
    a["genre"] = a.artist.map(terms.currentPrimaryGenre)
    a["first"] = a[["single", "lp"]].min(axis=1)
    a["route"] = "neither"
    a.loc[a.single.lt(52), "route"] = "single"
    a.loc[a.lp.lt(52) & a.lp.eq(a["first"]), "route"] = "LP"
    a.loc[a.single.lt(52) & a.single.eq(a.lp), "route"] = "both"
    slate = source(run, "p30-slate")
    slate["week"] = slate.week.map(source(run, "p30-clock").set_index("programmeWeek").week)
    rows = slate.merge(a[["label","artist","signed"]], on=["label","artist"], validate="m:1")
    rows["elapsed"] = rows.week - rows.signed
    rows = rows[rows.elapsed.between(0,51)]
    for event in ["passed","chosen","InPreparation","Ready","Cancelled"]:
        first = rows[rows.event.eq(event)].groupby("artist").elapsed.min()
        a[event+"At"] = a.artist.map(first)
    a["seed"] = seed
    roster = source(run, "p30-roster")
    first_lp = a[a.lp.lt(52) & ~a.single.lt(52)].copy()
    first_lp["week"] = first_lp.signed + first_lp.lp
    matched = first_lp.merge(roster, on=["artist", "label", "week"], validate="1:1", how="left")
    a["releaseCountAtLPOnlyDebut"] = a.artist.map(matched.set_index("artist").releases)
    return a


if __name__ == "__main__":
    acts = pd.concat([observe(1001), observe(2002)], ignore_index=True)
    acts.to_csv(LOGS / "p30a-first-year.csv", index=False)
    for tier, x in acts.groupby("tier"):
        print(tier, len(x), x.route.value_counts().to_dict(), x.sides.value_counts().to_dict())
        print("issues through weeks 8, 13, 26, 52", [int(x["first"].lt(w).sum()) for w in (8,13,26,52)])
        print("LP first median elapsed", x.loc[x.route.eq("LP"),"lp"].median())
        print("single first median elapsed", x.loc[x.route.eq("single"),"single"].median())
        print("no issue", x[x.route.eq("neither")].filter(regex="At$").count().to_dict())
        print("first issue timing",x["first"].value_counts().sort_index().head(12).to_dict())
        print("LP first by genre",x[x.route.eq("LP")].genre.value_counts().to_dict())
        print("LP only within 52", (x.lp.lt(52)&~x.single.lt(52)).sum())
        print("LP-only debut counter", x.releaseCountAtLPOnlyDebut.value_counts().to_dict())
        print("LP debut at 18 by seed", x[x.route.eq("LP") & x.lp.eq(18)].groupby("seed").size().to_dict())

