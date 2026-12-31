"""RegionalHitLifecycleAudit.md: how rival singles move between a region's Top 30 and the Hot 100. Report only.
Reads RUN-single-demand-stages, -records and -label-geography (.csv.gz) from a full-telemetry ChartAuditRunner run.
  python SimTools/analyze_regional_hit_lifecycle.py SIMLOGS_DIR RUN [RUN...]
A region's list is ranked on the week's cleared units, as TradeCharts.BuildRegional ranks it."""
import sys, os
import numpy as np, pandas as pd
pd.set_option("display.width", 230, "display.max_columns", 40, "display.max_rows", 200)
folder, runs = sys.argv[1], sys.argv[2:]
LAST_RELEASE = 78                                    # leaves half a year to chart in a 104-week run

def load(run):
    p = os.path.join(folder, run)
    d = pd.read_csv(p + "-single-demand-stages.csv.gz", usecols=["week", "recordId", "region", "age", "clearedUnits"],
                    dtype={"week": "int16", "region": "category", "age": "int16", "clearedUnits": "int32"})
    r = pd.read_csv(p + "-records.csv.gz", usecols=["week", "recordId", "labelId", "labelTier", "currentPosition", "unitsThisWeek",
                    "regionalBreakoutCount", "coveredRegionCount", "launchCareerState"])
    g = pd.read_csv(p + "-label-geography.csv.gz", usecols=["labelId", "homeRegion"]).drop_duplicates("labelId")
    return d, r.merge(g, on="labelId", how="left")

records, levels, overlaps, slots, weeksout = [], [], [], [], []
for run in runs:
    d, r = load(run)
    d["rank"] = d[d.clearedUnits > 0].groupby(["week", "region"], observed=True).clearedUnits.rank(ascending=False, method="first")
    r["pos"] = r.currentPosition.where(r.currentPosition.between(1, 100))
    d = d.merge(r[["week", "recordId", "pos"]], on=["week", "recordId"], how="left")
    singles = set(d.recordId.unique()); r = r[r.recordId.isin(singles)]
    # The bar: copies a week behind a place in each region, beside the Hot 100's.
    late = d.week > 12
    for k in (10, 30, 40): levels.append(d[late & (d["rank"] == k)].groupby("region", observed=True).clearedUnits.median().rename((run, f"region #{k}")))
    h = r[(r.week > 12) & r.pos.notna()].groupby("pos").unitsThisWeek.median()
    print(run, "Hot 100 median copies a week:", {p: int(h[p]) for p in (10, 40, 75, 100)}, "| region share of single units %:",
          (d.groupby("region", observed=True).clearedUnits.sum() / d.clearedUnits.sum() * 100).round(1).to_dict())
    # Overlap between regions' lists, and how much of a list is on the Hot 100.
    for k in (10, 30):
        t = d[late & (d["rank"] <= k)]
        sets = t.groupby(["week", "region"], observed=True).recordId.agg(set).unstack()
        cols = list(sets.columns)
        ov = [len(sets.at[w, a] & sets.at[w, b]) / k for w in sets.index for i, a in enumerate(cols) for b in cols[i + 1:]]
        overlaps.append(dict(run=run, top=k, overlap=np.mean(ov) * 100, distinct=t.groupby("week").recordId.nunique().mean(),
                             onHot100=t.pos.notna().mean() * 100, onHot100SameOrLater=t.recordId.isin(r[r.pos.notna()].recordId).mean() * 100))
    # One row a live single: when and where it placed.
    first = d.groupby("recordId").agg(release=("week", "min"), age0=("age", "min"))
    live = first[(first.age0 <= 1) & (first.release > 1) & (first.release <= LAST_RELEASE)].index
    x = d[d.recordId.isin(live)]
    lab = r.sort_values("week").groupby("recordId").agg(tier=("labelTier", "first"), career=("launchCareerState", "first"), home=("homeRegion", "first"),
        covered0=("coveredRegionCount", "first"), breakouts=("regionalBreakoutCount", "max"), natPeak=("pos", "min"))
    o = lab.loc[lab.index.isin(live)].copy(); o["run"] = run; o["release"] = first.release
    o["natFirst"] = r[r.pos.notna()].groupby("recordId").week.min(); o["nat40"] = r[r.pos <= 40].groupby("recordId").week.min()
    for k in (10, 30):
        t = x[x["rank"] <= k]; o[f"r{k}First"] = t.groupby("recordId").week.min(); o[f"r{k}Regions"] = t.groupby("recordId").region.nunique()
    o["regPeak"] = x.groupby("recordId")["rank"].min(); o["units"] = x.groupby("recordId").clearedUnits.sum()
    xh = x.merge(o[["home"]], left_on="recordId", right_index=True); xh["isHome"] = xh.region.astype(str) == xh.home.astype(str)
    share = d.groupby("region", observed=True).clearedUnits.sum() / d.clearedUnits.sum(); o["homePop"] = o.home.map(share.to_dict()).astype(float)
    for name, a, b in (("w1_2", 1, 2), ("w3_5", 3, 5), ("w6_10", 6, 10), ("life", 0, 99)):
        s = xh[xh.age.between(a, b)]; tot = s.groupby("recordId").clearedUnits.sum(); hm = s[s.isHome].groupby("recordId").clearedUnits.sum()
        o["home_" + name] = (hm / tot.where(tot >= 50)); o["n_" + name] = tot
    peak = x.sort_values("clearedUnits").groupby(["recordId", "region"], observed=True).tail(1)
    o["bestRegionShare"] = x.groupby(["recordId", "region"], observed=True).clearedUnits.sum().groupby("recordId").max() / o.units
    hr = xh[xh.isHome].groupby("recordId")["rank"].min(); o["homePeak"] = hr
    pk = peak[peak.clearedUnits >= 20].groupby("recordId").week.agg(["min", "max", "count"]); o["peakSpread"] = (pk["max"] - pk["min"]).where(pk["count"] >= 4)
    records.append(o.reset_index())
o = pd.concat(records, ignore_index=True); o[["r10Regions", "r30Regions"]] = o[["r10Regions", "r30Regions"]].fillna(0)
o.to_pickle("SimLogs/regional-hit/lifecycle.pkl")
print("\nCopies a week behind a regional place (median, after week 12):"); print(pd.concat(levels, axis=1).round(0).to_string())
print("\nLists:"); print(pd.DataFrame(overlaps).round(1).to_string(index=False))
unknown = ~o.career.isin(["Star", "Superstar", "Established"])

def table(g):
    n = len(g); nat, reg = g.natPeak.notna(), g.r30Regions > 0
    return pd.Series(dict(n=n, hot100=nat.mean()*100, top40=(g.natPeak <= 40).mean()*100, regTop30=reg.mean()*100, regTop10=(g.r10Regions > 0).mean()*100,
        regOnly=(reg & ~nat).mean()*100, natOnly=(nat & ~reg).mean()*100, breakoutStage=(g.breakouts > 0).mean()*100,
        homeTop30=(g.homePeak <= 30).mean()*100, medUnits=g.units.median()))
print("\nBy tier, all acts:"); print(o.groupby("tier").apply(table, include_groups=False).round(1).to_string())
print("\nBy tier, acts below Established at release:", o.career.value_counts().to_dict()); print(o[unknown].groupby("tier").apply(table, include_groups=False).round(1).to_string())

def order(g):
    b = g[g.natPeak.notna() & (g.r30Regions > 0)]; lead = b.natFirst - b.r30First
    return pd.Series(dict(both=len(b), leadMed=lead.median(), regFirst1=(lead >= 1).mean()*100, regFirst2=(lead >= 2).mean()*100, same=(lead == 0).mean()*100,
        natFirst=(lead < 0).mean()*100, relToHot100=(g.natFirst - g.release).median(), relToR30=(g.r30First - g.release).median(), top40=len(g[g.natPeak <= 40]),
        t40R10lead2=((g.nat40 - g.r10First)[g.natPeak <= 40] >= 2).mean()*100, oneRegion=(g.r30Regions == 1).sum(), twoRegions=(g.r30Regions == 2).sum(),
        threePlus=(g.r30Regions >= 3).sum(), peakSpreadMed=g.peakSpread.median()))
small = o.tier.isin(["Small", "Independent", "Boutique"])
print("\nWhich came first, a Regional Top 30 or the Hot 100 (weeks):"); print(o.groupby("tier").apply(order, include_groups=False).round(1).to_string())
print("\nSmall-label singles by how many regions' Top 30 they made, against national peak:")
print(pd.crosstab(o[small].r30Regions.clip(upper=7), pd.cut(o[small].natPeak.fillna(999), [0, 10, 40, 100, 999], labels=["Top 10", "11-40", "41-100", "never"])).to_string())

def home(g):
    q = lambda c: (g[c].median()*100)
    return pd.Series(dict(n=len(g), homeShareOfMarket=g.homePop.median()*100, wk1_2=q("home_w1_2"), wk3_5=q("home_w3_5"), wk6_10=q("home_w6_10"), life=q("home_life"),
        bestRegion=g.bestRegionShare.median()*100, covered0=g.covered0.median()))
o["fate"] = np.where(o.natPeak <= 40, "1 Top 40", np.where(o.natPeak.notna(), "2 41-100", np.where(o.units >= 5000, "3 none, 5,000+", "4 none, under 5,000")))
print("\nHome region's share of copies by weeks out (median %, singles with 50+ copies in the window), small labels:")
print(o[small].groupby(["tier", "fate"]).apply(home, include_groups=False).round(1).to_string())
