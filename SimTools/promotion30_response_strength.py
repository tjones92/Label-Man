"""Compare listener signals on observed, contested extensions. No playlist changes."""
import argparse
import pandas as pd
from promotion30_meeting import LOGS, source
from promotion30_visit_requests import score

ORIGINAL = [5101, 5202, 5303, 5404]
CHECK = [5505, 5606]
# Rounded medians of the 27 original extensions, fixed before scoring the two new seeds.
CUTS = {"requests": 50, "response": .014}
MEETING = ["seed", "week", "station"]


def concordance(values, graduated):
    """Fraction of graduate vs non-graduate pairs ranked correctly, splitting ties."""
    if values.isna().any() or graduated.isna().any():
        raise ValueError("Incomplete comparison")
    n = int(graduated.sum())
    if n == 0 or n == len(graduated):
        return float("nan")
    return (values.rank()[graduated].sum() - n*(n+1)/2) / (n*(len(values)-n))


def link(reviews, events):
    """Only attribute individual displacements when there is a single change at a meeting."""
    extra = reviews[reviews.extra].copy()
    if extra.duplicated(MEETING).any():
        raise ValueError("Multiple extensions in a meeting require set comparisons")
    def side(role, prefix):
        data = events[events.role.eq(role)].drop(columns="role")
        return data.rename(columns={k:prefix+k for k in data if k not in MEETING})
    df = extra.merge(side("continued","win_"), on=MEETING, how="outer", validate="1:1")
    df = df.merge(side("displaced","lost_"), on=MEETING, how="outer", validate="1:1")
    if not df.record.eq(df.win_record).all() or not df.displaced.fillna("-").eq(df.lost_record.fillna("-")).all():
        raise ValueError("Mismatched meeting records")
    df["requests"] = df.support
    df["response"] = df.regionalConversion
    if not (df.checked & df.backed & df.requests.gt(0) & df.response.gt(0)).all():
        raise ValueError("Invalid extension evidence")
    df["graduated"] = df.win_station1.eq("graduated").where(df.win_station1.notna())
    df["noOther"] = df.lost_national0.eq(0).where(df.displaced.notna())
    df["noLocal"] = df.lost_local0.eq(0).where(df.displaced.notna())
    df["silent"] = df[[f"lost_national{i}" for i in range(5)]].eq(0).all(axis=1).where(df.lost_station4.notna())
    df["returned"] = df[[f"lost_station{i}" for i in range(1,5)]].ne("absent").any(axis=1).where(df.lost_station4.notna())
    df["retained4"] = df.win_station4.ne("absent").where(df.win_station4.notna())
    return df


def study(seed):
    reviews, events = score("p32", seed, 52)
    df = link(reviews, events)
    df["sample"] = "original" if seed in ORIGINAL else "check"
    run = f"p32-live-requests-{seed}"
    charts = source(run, "records", ["recordId","currentPosition","week"])
    first = charts[charts.currentPosition.between(1,40)].groupby("recordId").week.min()
    for prefix in ["win_", "lost_"]:
        debut = df[prefix+"record"].map(first)
        eligible = df[prefix+"station4"].notna() & ~debut.le(df.week)
        df[prefix+"first40"] = debut.between(df.week+1,df.week+4).where(eligible)
    # Same close as the request decision. Field rank is descriptive, not exact station scoring.
    field = source(run, "p30-field", ["week","record","region","sold"])
    field["salesRank"] = field.groupby(["week","region"]).sold.rank(method="min", ascending=False)
    df = df.merge(field.rename(columns={"region":"win_region"}), on=["week","record","win_region"],
                  how="left", validate="m:1")
    retired = source(run, "retirement", ["recordId","week","status"])
    df["retired"] = pd.MultiIndex.from_frame(df[["week","record"]]).isin(
        pd.MultiIndex.from_frame(retired[retired.status.eq("retired")][["week","recordId"]]))
    if (df.salesRank.isna() & ~df.retired).any():
        raise ValueError("Missing review-week field report without retirement")
    return df


def summary(df):
    rows = []
    for sample, group in [("original",df[df["sample"].eq("original")]),
                          ("check",df[df["sample"].eq("check")]), ("all",df)]:
        for signal, cutoff in CUTS.items():
            for high, g in group.groupby(group[signal].ge(cutoff)):
                row = dict(sample=sample,signal=signal,high=high,extensions=len(g),displaced=g.displaced.count())
                for col in ["graduated","retained4","win_first40","noOther","noLocal","silent","returned","lost_first40"]:
                    row[col] = int(g[col].sum())
                    row[col+"N"] = g[col].count()
                rows.append(row)
    return pd.DataFrame(rows)


def compare(df):
    g = df[df.graduated.notna()].copy()
    results = {}
    for s in ["requests","response","salesRank"]:
        observed = g.dropna(subset=[s])
        values = -observed[s] if s=="salesRank" else observed[s]
        results[s] = round(float(concordance(values, observed.graduated.astype(bool))),3)
    return results


def benchmark():
    # Different route and release ages. Keep separate from the visit population.
    t = pd.read_csv(LOGS / "p31D-retention.csv", low_memory=False)
    names = t[t.saved & t.observed2].copy()
    names["graduated"] = names.next2.eq("graduated")
    names = names.rename(columns={"expectedRequests":"requests","regionalConversion":"response",
                                  "salesRank":"priorRank","reviewRank":"salesRank"})
    print("Name continuations only", compare(names))
    for signal in CUTS:
        print(names.groupby(names[signal].ge(CUTS[signal])).graduated.agg(["size","sum"]))
    print(pd.DataFrame([dict(seed=s, **compare(g)) for s,g in names.groupby("seed")]))
    bands = pd.cut(names.salesRank, [0,50,100,200,float("inf")])
    strong = names.response.ge(CUTS["response"])
    print(names.groupby([bands,strong], observed=True).graduated.agg(["size","sum","mean"]))
    print(names.groupby([names.seed,strong]).graduated.mean().unstack())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--original-only", action="store_true")
    args = parser.parse_args()
    seeds = ORIGINAL if args.original_only else ORIGINAL + CHECK
    data = pd.concat([study(seed) for seed in seeds], ignore_index=True)
    table = summary(data)
    stem = "p32-original-strength" if args.original_only else "p32-strength"
    table.to_csv(LOGS / f"{stem}-summary.csv", index=False)
    data.to_csv(LOGS / f"{stem}-events.csv", index=False)
    print(table.to_string(index=False))
    for name,g in data.groupby("sample"):
        print(name, compare(g))
    print("Pooled", compare(data))
    print(data.groupby("seed").graduated.agg(["size","count","sum"]))
    print(data.dropna(subset=["salesRank"]).groupby(["sample",data.salesRank.le(100)]).graduated.agg(["size","count","sum"]))
    benchmark()
