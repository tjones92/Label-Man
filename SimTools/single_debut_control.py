"""Validate dated singles against the historical weekly panel and compare matched debut cohorts."""
from pathlib import Path

import pandas as pd

from cell_career_conversion import ARMS, SEEDS, SIMLOGS, read, run_name


def debuts(chart):
    chart = chart.sort_values("week")
    first = chart.drop_duplicates("recordId").copy()
    hits = chart[chart.position.le(40)].drop_duplicates("recordId")
    by_act = {a: g.week.to_numpy() for a, g in hits.groupby("artist")}
    first["prior"] = [a in by_act and by_act[a][0] < w for a, w in zip(first.artist, first.week)]
    first["peak"] = first.recordId.map(chart.groupby("recordId").position.min())
    return first


def control():
    h = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv")
    h["week"] = pd.factorize(h.chartDate, sort=True)[0]
    h["recordId"] = h.artist + "|" + h.title
    h["artist"] = h.artist.replace({"Little Stevie Wonder": "Stevie Wonder"})
    h.loc[h.artist.str.startswith("Elvis Presley"), "artist"] = "Elvis Presley"
    h.loc[h.artist.eq("Elvis Presley"), "recordId"] = "Presley|" + h.title
    d = pd.read_csv(Path(__file__).with_name("single_debut_control.csv"))
    d["artist"] = d.artist.replace({"Little Stevie Wonder": "Stevie Wonder"})
    d.loc[d.artist.str.startswith("Elvis Presley"), "artist"] = "Elvis Presley"
    result = d.merge(debuts(h), left_on=["artist", "title", "debut", "peak"],
                     right_on=["artist", "title", "chartDate", "peak"], validate="m:1")
    days = (pd.to_datetime(result.debut) - pd.to_datetime(result.anchor)).dt.days
    if (len(result) != len(d) or not days.eq(result.days).all()
            or not result.age.eq(days // 7 + 1).all() or d.duplicated(["source", "artist", "title"]).any()):
        raise ValueError("Check historical anchors or changed chart keys")
    return result


def simulation(run):
    c = read(run, "records", "week recordId artistId weeksSinceRelease currentPosition".split())
    d = debuts(c.rename(columns={"artistId": "artist", "weeksSinceRelease": "age", "currentPosition": "position"}))
    return d[d.week.between(53, 260)]


def distribution(d):
    return pd.Series(dict(n=len(d), median=d.age.median(), early=d.age.le(3).mean(),
                          middle=d.age.between(4, 6).mean(), late=d.age.between(7, 12).mean(),
                          later=d.age.gt(12).mean(), top40=d.peak.le(40).mean()))


if __name__ == "__main__":
    sample = control()
    sim = pd.concat([simulation(run_name(a, s)) for a in ARMS for s in SEEDS], ignore_index=True)
    results = {k: distribution(g) for k, g in sample.groupby("source")}
    for name, d in [("Motown", sample[sample.source.eq("Motown")]), ("sim", sim)]:
        results[name] = distribution(d)
        for prior, g in d.groupby("prior"):
            results[f"{name} prior={prior}"] = distribution(g)
        for hit, g in d.groupby(d.peak.le(40)):
            results[f"{name} top40={hit}"] = distribution(g)
    print(pd.DataFrame(results).T.round(4).to_string())
    m = sample[sample.source.eq("Motown")]
    print("7-12 if historical ages shift -1, 0, +1", [sum((m.age + i).between(7, 12)) for i in (-1, 0, 1)])
    weights = pd.crosstab(m.prior, m.peak.le(40))
    rates = pd.crosstab(sim.prior, sim.peak.le(40), sim.age.between(7, 12), aggfunc="mean")
    print(weights, rates, sep="\n")
    for label, group, target in [("prior", sim.prior, m.prior), ("top40", sim.peak.le(40), m.peak.le(40))]:
        by_group = sim.age.between(7, 12).groupby(group).mean()
        print("Simulation at Motown mix by", label, by_group.dot(target.value_counts(normalize=True)))
    print("Simulation at Motown mix", (weights * rates).to_numpy().sum() / len(m))
    for name, d in [("Motown", m), ("sim", sim)]:
        print(name, pd.crosstab(d.prior, d.age.clip(upper=13), normalize="index").round(3).to_string())
