"""Paired read of the follower buying switches: analyze_follower_buying.py CONTROL_PREFIX ARM_PREFIX (paths without the -name.csv.gz)."""
import sys
import pandas as pd

def read(p, name, **k):
    return pd.read_csv(f"{p}-{name}.csv.gz", **k)

for p in sys.argv[1:]:
    print("==", p.split("/")[-1])
    m = read(p, "market-clearing-weekly", usecols=["serviceableSingleIntent", "clearedSingleUnits", "serviceableAlbumIntent", "clearedAlbumUnits"]).sum()
    print(f"units M: singles {m.clearedSingleUnits/1e6:.1f}, LPs {m.clearedAlbumUnits/1e6:.1f}; clear rate {m.clearedSingleUnits/m.serviceableSingleIntent:.3f} / {m.clearedAlbumUnits/m.serviceableAlbumIntent:.3f}")
    f = read(p, "following"); a = f[f.kind == "act"].groupby("artistId")[["young", "adult"]].mean()
    ys = a.young / (a.young + a.adult).clip(lower=1)
    t = read(p, "album-demand-trace")
    first = t.groupby("recordId").age.transform("min"); t = t[(first <= 2) & (t.week - t.age <= 25)]
    t["grp"] = t.artistId.map(ys).map(lambda v: None if v != v else "young" if v >= .8 else "mixed" if v >= .4 else "adult")
    print("fan share of charted LP units %.2f" % (t.followerUnits.sum() / t.units.sum()))
    for g, x in t.groupby("grp"):
        n = x.recordId.nunique(); w = x.groupby("age")[["units", "followerUnits"]].sum() / n
        c = w.followerUnits.cumsum() / max(1, w.followerUnits.sum())
        run = x[x.position > 0].groupby("recordId").age.nunique()
        print(f"{g}: LPs {n}, median weeks charted {run.median()}, fan units per LP {w.followerUnits.sum():.0f}, units per LP {w.units.sum():.0f}")
        print("   units by week", {int(k): int(v) for k, v in w.units.items() if k in (1, 2, 3, 4, 5, 6, 8, 12, 20)}, "fan cum", {k: round(float(c[k]), 2) for k in (1, 3, 4, 7, 13, 26) if k in c.index})
    r = read(p, "album-chart", usecols=["week", "position", "genre", "artistId", "unitsThisWeek", "recordId"])
    top = r[(r.position <= 10) & (r.week > 4)]
    print("top-10 LP slots by act audience", (top.artistId.map(ys).map(lambda v: "none" if v != v else "young" if v >= .8 else "mixed" if v >= .4 else "adult")).value_counts(normalize=True).round(3).to_dict(), "distinct", top.recordId.nunique(), "#10 mean units", r[(r.position == 10) & (r.week > 4)].unitsThisWeek.mean())
