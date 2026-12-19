"""Trace hit careers in the saved #30 circle runs and the recovered Hot 100."""
import pandas as pd
from cell_fandom_screen import SIMLOGS, benchmark, read
from fame_scorer import entries


def live_appeal(log):
    """FAME_PAIR records the combined song, performance and record draw before group taste."""
    values = {}
    for line in log.splitlines():
        if line.startswith("FAME_PAIR "):
            rec, _, _, value, _ = line[10:].split(",", 4)
            z = float(value)
            if values.setdefault(rec, z) != z:
                raise ValueError(f"National appeal changed across regions for {rec}")
    return values


def audit(chart, name, run=None):
    assert len(chart) == (10600 if run else 10500) and not chart.duplicated(["week", "position"]).any()
    e = entries(chart)
    hits = e[e.top40].sort_values("t40_week")
    counts = hits.groupby("act").size()
    print(name, "acts reaching 1..6", [int((counts >= k).sum()) for k in range(1, 7)])
    b = benchmark(chart, name)
    b["ten"] = b.best <= 10
    b["deep"] = b.best > 60
    b["double"] = b.duplicated(["act", "debut_week"], keep=False)
    if run:
        launches = read(run, "single-launch-quality").set_index("singleId")
        events = read(run, "artist-population-events", ["artistId", "eventType", "week"])
        expiry = read(run, "contract-expiry", ["artistId", "week", "outcome"])
        cols = "fanLaunchHeads knowsShare soundContinuity weekStartStock clearedUnits dieHardCleared".split()
        stages = read(run, "single-demand-stages", ["recordId", "age", *cols])
        first = stages[stages.age == 1]
        assert first.groupby("recordId").size().eq(7).all()
        audience = first.groupby("recordId")[cols].sum()
        audience[["knowsShare", "soundContinuity"]] /= 7
        launches = launches.join(audience)
        b = b.join(launches[cols + ["runtimeQuality", "weeksSinceLastSingle"]])
        b["national"] = b.index.map(live_appeal((SIMLOGS / f"{run}.log").read_text(encoding="utf-8")))
        assert b.national.notna().all()
        fourth = stages[stages.age == 4].groupby("recordId")
        b["week4"] = fourth.clearedUnits.sum()
        b["priority4"] = fourth.dieHardCleared.sum()
        b["ordinary4"] = b.week4 - b.priority4
        b["ordinary1"] = b.clearedUnits - b.dieHardCleared
        assert b.week4.notna().all()
        assert b[cols].notna().all().all()
    rows = []
    for k in (1, 2, 3, 4, 5):
        milestones = hits[hits.groupby("act").cumcount() == k-1]
        for m in milestones.itertuples():
            w = m.t40_week
            if w + 26 > 105:
                continue
            follow = e[(e.act == m.act) & e.debut_week.between(w+1, w+26)]
            row = dict(source=name, act=m.act, k=k, week=w,
                       nextHit=counts_in_window(hits, m.act, w+26) > k,
                       entries=len(follow), returned=len(follow)>0, debutWeeks=follow.debut_week.nunique(),
                       newHits=follow.t40_week.le(w+26).sum())
            if w + 38 <= 105:
                row["hits13"] = (follow.t40_week <= follow.debut_week + 12).sum()
            if run:
                def window(df):
                    return df[(df.artistId == m.act) & df.week.between(w+1, w+26)]
                s = window(launches).sort_values("week")
                ev = window(events)
                row.update(releases=len(s), released=len(s)>0,
                           drop=ev.eventType.eq("drop").any(),
                           exit=ev.eventType.isin(["disbandment", "retirement"]).any(),
                           expired=window(expiry).outcome.ne("renewed").any())
                if len(s):
                    first = s.iloc[0]
                    row["gap"] = first.week - w
                    row["sameLabel"] = first.labelId == launches.loc[m.rec, "labelId"] if m.rec in launches.index else None
                    if m.rec in launches.index:
                        before = launches.loc[m.rec]
                        for col in cols:
                            row["before_"+col] = before[col]
                            row["after_"+col] = first[col]
                    row["nextRecordHit"] = ((hits.rec == first.name) & (hits.t40_week <= w+26)).any()
            rows.append(row)
    return pd.DataFrame(rows), b


def counts_in_window(hits, act, end):
    return ((hits.act == act) & (hits.t40_week <= end)).sum()


def main():
    h = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv", parse_dates=["chartDate"])
    h["week"] = h.chartDate.rank(method="dense").astype(int)
    h["rec"] = h.artist + "\x1f" + h.title
    results = [audit(h[h.week <= 105].rename(columns={"artist": "act"}), "history")]
    for seed in (1001, 2002):
        run = f"demand26-30-requests-{seed}"
        c = read(run, "records", ["recordId", "artistId", "week", "currentPosition"])
        c = c[c.currentPosition.between(1, 100)].rename(
            columns=dict(recordId="rec", artistId="act", currentPosition="position"))
        # Include opening stock for the original entry benchmark.
        results.append(audit(c, str(seed), run))
    m, b = (pd.concat(frames) for frames in zip(*results))
    m.to_csv(SIMLOGS / "career30-milestones.csv", index=False)
    b.to_csv(SIMLOGS / "career30-entries.csv")
    m["sample"] = m.source.where(m.source == "history", "sim")
    print(m.groupby(["sample", "k"]).agg(acts=("act", "size"), advanced=("nextHit", "sum"),
          released=("released", "mean"), returned=("returned", "mean")))
    print(m[m.hits13.notna()].groupby(["sample", "k"]).agg(
          acts=("act", "size"), entries=("entries", "sum"), hits=("hits13", "sum")))
    sim = b[(b.source != "history") & (b.prior >= 2)]
    print(sim.groupby([sim.prior.clip(upper=4), pd.cut(sim.best, [0, 10, 40, 100])],
          observed=True)[["fanLaunchHeads", "clearedUnits", "week4", "priority4",
                          "ordinary4", "runtimeQuality", "national"]].median().to_string())


if __name__ == "__main__":
    main()
