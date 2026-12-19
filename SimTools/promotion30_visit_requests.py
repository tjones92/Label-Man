"""Score visit-only request reviews, including the records displaced in the same meeting."""
import argparse
import pandas as pd
from promotion30_meeting import LOGS, source

KEY = ["week", "station", "record"]
PICKS = ["trial", "name-trial", "request-continued"]


def score(tag, seed, weeks):
    run = f"{tag}-live-requests-{seed}"
    log = (LOGS / f"{run}.log").read_text(encoding="utf8")
    if "PROMOTION_VISIT_REQUESTS enabled" not in log or f"CHART_AUDIT_COMPLETE run={run} weeks={weeks}" not in log:
        raise ValueError(f"Incomplete or wrong profile: {run}")
    def read(name, cols=None):
        return source(run, name, cols).rename(columns={
            "stationId":"station", "recordId":"record", "regionId":"region"})

    seats = read("gatekeeper-seats")
    visits = read("p30-visits")
    reviews = read("p30-reviews")
    requests = read("listener-requests")
    records = read("records", ["week","recordId","currentPosition","title"])
    wins = visits[visits.won.eq(1) & visits.week.lt(weeks)][KEY+["arm"]].copy()
    wins.week += 1
    r = wins.merge(reviews, how="outer", on=KEY, validate="1:1", indicator=True)
    if not r._merge.eq("both").all():
        raise ValueError("Missing or spurious visit review")
    r = r.drop(columns="_merge").merge(requests[KEY+["supported","expectedRequests","regionalConversion"]],
        on=KEY, how="left", validate="1:1")
    r["checked"] = r.expectedRequests.notna()
    r["backed"] = r.support.gt(0)
    r["extra"] = r.seat.eq("request-continued")
    r["kept"] = r.seat.notna()
    r["regular"] = r.without.eq("graduated")
    r["seed"] = seed
    if not r.extra.eq(r.kept & ~r.regular).all() or (r.extra & ~r.backed).any():
        raise ValueError("Unexpected extension or changed ranked seat")
    if not r.backed.eq(r.supported.isin([True,1,"True","true"])).all():
        raise ValueError("Support differs from the listener audit")
    counts = seats[seats.source.isin(PICKS)].groupby(KEY[:2]).size()
    if seats.week.max() != weeks or counts.max() > 2 or seats.duplicated(KEY).any():
        raise ValueError("Wrong horizon or capacity")
    played = seats.set_index(KEY).source
    actual = played.reindex(pd.MultiIndex.from_frame(r[KEY])).reset_index(drop=True)
    if not actual.fillna("-").eq(r.seat.fillna("-")).all():
        raise ValueError("Review differs from live playlist")
    if (r.displaced.notna() & (~r.extra | ~r.source.isin(PICKS))).any():
        raise ValueError("Unexpected displacement")
    first = r.loc[r.extra, "week"].min()
    # Before the first changed meeting the original visit world must reproduce exactly.
    old = source(f"p31D-live-requests-{seed}", "gatekeeper-seats").rename(
        columns={"stationId":"station", "recordId":"record", "regionId":"region"})
    def opening(frame):
        return frame[frame.week.lt(weeks+1 if pd.isna(first) else first)].sort_values(KEY).reset_index(drop=True)
    pd.testing.assert_frame_equal(opening(seats), opening(old))
    # Retain station-week identity. Multiple changes at one meeting are a set, not causal pairs.
    gained = r.loc[r.extra, KEY].assign(role="continued")
    lost = r.loc[r.displaced.notna(), ["week","station","displaced"]].rename(
        columns={"displaced":"record"}).assign(role="displaced")
    events = pd.concat([gained,lost], ignore_index=True)
    events["seed"] = seed
    regions = seats[["station","region"]].drop_duplicates()
    events = events.merge(regions, on="station", validate="m:1", how="left")
    # The lean chart export omits uncharted titles. Recover identity independently.
    titles = pd.concat([read("lifecycles", ["recordId","title"]), records[["record","title"]]]).drop_duplicates()
    artists = read("song-material", ["recordId","artistId"]).drop_duplicates()
    events = events.merge(titles, on="record", how="left", validate="m:1")
    events = events.merge(artists, on="record", how="left", validate="m:1")
    if not pd.isna(first):
        # Only the first changed week shares an identical history with the archive.
        def seat_set(frame):
            return set(frame.loc[frame.week.eq(first), KEY].itertuples(index=False, name=None))
        if seat_set(old)-seat_set(seats) != seat_set(lost) or seat_set(seats)-seat_set(old) != seat_set(gained):
            raise ValueError("First replay change differs from archived control")
    regional = seats.groupby(["week","region","record"]).size()
    national = seats.groupby(["week","record"]).size()
    positions = records.set_index(["week","record"]).currentPosition
    archive = old.set_index(KEY).source
    for lag in range(5):
        def lookup(series):
            index = events[series.index.names].copy()
            index.week += lag
            return series.reindex(pd.MultiIndex.from_frame(index)).reset_index(drop=True)
        observed = events.week + lag <= weeks
        events[f"station{lag}"] = lookup(played).fillna("absent").where(observed)
        events[f"control{lag}"] = lookup(archive).fillna("absent").where(observed & events.week.eq(first))
        events[f"local{lag}"] = lookup(regional).fillna(0).where(observed)
        events[f"national{lag}"] = lookup(national).fillna(0).where(observed)
        events[f"top40_{lag}"] = lookup(positions).between(1,40).where(observed)
    if not events.station0.eq("absent").eq(events.role.eq("displaced")).all():
        raise ValueError("Displaced record still playing")
    if events[events.role.eq("continued")].station1.eq("request-continued").any():
        raise ValueError("Repeated extension")
    return r, events


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--tag", default="p32")
    p.add_argument("--weeks", type=int, default=52)
    p.add_argument("--seeds", type=int, nargs="+", default=[5101,5202,5303,5404])
    args = p.parse_args()
    results = [score(args.tag,s,args.weeks) for s in args.seeds]
    r, e = [pd.concat(frames, ignore_index=True) for frames in zip(*results)]
    r.to_csv(LOGS / f"{args.tag}-review-results.csv", index=False)
    e.to_csv(LOGS / f"{args.tag}-seat-followup.csv", index=False)
    print(r.groupby(["seed","arm"]).agg(n=("week","size"), checks=("checked","sum"),
        supported=("backed","sum"), ordinary=("regular","sum"), added=("extra","sum"),
        kept=("kept","sum"), displaced=("displaced","count")).to_string())
    print(pd.crosstab(r.backed, r.seat.fillna("absent")))
    print(r.source.value_counts())
    for role, g in e.groupby("role"):
        print(role, len(g), "unique records", g.drop_duplicates(["seed","record"]).shape[0])
        print(g.station1.value_counts(dropna=False))
        h = g[g.station4.notna()]
        alone = h[h.national0.eq(0)]
        print("no other seat at review", g.national0.eq(0).sum(), "none in region", g.local0.eq(0).sum(),
              "no seat through +4", alone[[f"national{i}" for i in range(1,5)]].eq(0).all(axis=1).sum())
        print("four weeks", len(h), "at original", h.station4.ne("absent").sum(),
              "any return", h[[f"station{i}" for i in range(1,5)]].ne("absent").any(axis=1).sum(),
              "any local", h[[f"local{i}" for i in range(1,5)]].gt(0).any(axis=1).sum(),
              "any national", h[[f"national{i}" for i in range(1,5)]].gt(0).any(axis=1).sum(),
              "any Top 40", h[[f"top40_{i}" for i in range(1,5)]].eq(True).any(axis=1).sum())


if __name__ == "__main__":
    main()
