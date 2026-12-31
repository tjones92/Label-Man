"""RegionalHitLifecycleAudit.md: what a sales-only Top 40 for each town would have shown in a finished run. Report only; nothing is fed back.
  python SimTools/analyze_city_top40_counterfactual.py SIMLOGS_DIR RUN [TAU ...]      (needs the RUN-reg.pkl / RUN-rec.pkl caches, SimLogs/regional-hit/cache.py)
A region's weekly copies are split over its towns. In the label's own region the home town holds pop + (1 - pop) * exp(-age / TAU) of them and
the rest of the region shares the remainder by population; everywhere else each town takes its population share. TAU=0: by population only.
Region totals are the run's own, so this shows what a town list would print, not what the sim would do with one."""
import re
import sys

import numpy as np
import pandas as pd

pd.set_option("display.width", 200, "display.max_columns", 30)
main, run, taus = sys.argv[1].rstrip("/") + "/", sys.argv[2], [float(t) for t in sys.argv[3:]] or [3.5]
src = open("Systems/RegionalGenreTaste.cs", encoding="utf-8").read()
pop = {m[0]: float(m[1]) for m in re.findall(r'new\("([a-z_]+)", ([\d.]+)f, \.', src)}
city = pd.read_csv(main + run + "-city-roster.csv.gz")[["cityId", "parentRegionId"]]
city["pop"] = city.cityId.map(pop)
scene = open("chart_manager.tscn", encoding="utf-8").read()
rp = {}
for block in scene.split("[sub_resource"):
    a, b = re.search(r'\nregionId = "(\w+)"', block), re.search(r"\npopulation = ([\d.]+)", block)
    if a and b:
        rp[a[1]] = float(b[1])
city["share"] = city["pop"] / city.parentRegionId.map(rp)
city = city.dropna()
reg, rec = pd.read_pickle(f"SimLogs/regional-hit/{run}-reg.pkl"), pd.read_pickle(f"SimLogs/regional-hit/{run}-rec.pkl")
prof = pd.read_csv(main + run + "-label-geography.csv.gz", usecols=["labelId", "homeRegion", "homeCityId"]).drop_duplicates("labelId").set_index("labelId")
r = rec.sort_values("week").groupby("recordId", observed=True).agg(label=("labelId", "first"), tier=("labelTier", "first"), career=("launchCareerState", "first"),
    first=("week", "min"), age0=("weeksSinceRelease", "min"))
c = rec[rec.currentPosition > 0].groupby("recordId", observed=True).agg(natFirst=("week", "min"), natPeak=("currentPosition", "min"))
r = r.join(c)
r["homeCity"], r["homeRegion"] = r.label.astype(str).map(prof.homeCityId), r.label.astype(str).map(prof.homeRegion)
r["release"] = r["first"] - r.age0
r = r[(r.release >= 2) & (r.release <= 78)]
print(run, "towns", len(city), "| singles", len(r), "| with a known home town", int(r.homeCity.notna().sum()))
SM = ["Small", "Independent", "Boutique"]
d = reg[reg.clearedUnits > 0].copy()
d["recordId"] = d.recordId.astype(str)
r.index = r.index.astype(str)
hc = rec.drop_duplicates("recordId").set_index("recordId").labelId.astype(str)
hc.index = hc.index.astype(str)
d["homeCity"] = d.recordId.map(hc).map(prof.homeCityId)
d["homeRegion"] = d.recordId.map(hc).map(prof.homeRegion)

for tau in taus:
    parts, bars = [], []
    for t in city.itertuples():
        q = d[d.region == t.parentRegionId]
        k = np.exp(-q.age.clip(lower=0) / tau) if tau > 0 else 0.0
        at_home = (q.homeRegion == t.parentRegionId) & q.homeCity.notna()
        share = np.where(q.homeCity == t.cityId, t.share + (1 - t.share) * k, np.where(at_home, t.share * (1 - k), t.share))
        x = pd.DataFrame(dict(week=q.week.values, recordId=q.recordId.values, u=q.clearedUnits.values * share, home=(q.homeCity == t.cityId).values))
        x = x[x.u >= 1]
        x["rank"] = x.groupby("week").u.rank(ascending=False, method="first")
        x = x[x["rank"] <= 40]
        bars.append(dict(city=t.cityId, share=round(t.share, 3), **{f"#{n}": round(x[x["rank"] == n].u.median()) for n in (1, 10, 20, 40)}))
        x["city"] = t.cityId
        parts.append(x)
    x = pd.concat(parts)
    print(f"\n=== TAU {tau}: median copies a week behind a town place")
    print(pd.DataFrame(bars).to_string(index=False))
    rows = rec[rec.currentPosition > 0][["week", "recordId"]].copy()
    rows["recordId"], rows["on"] = rows.recordId.astype(str), True
    y = x.merge(rows, how="left", on=["week", "recordId"])
    y["never"] = ~y.recordId.isin(c.index.astype(str))
    y["band"] = pd.cut(y["rank"], [0, 10, 20, 30, 40])
    print("town places: not on the Hot 100 that week / never on it (%)")
    print(pd.DataFrame(dict(notNow=y.groupby("band", observed=True).on.apply(lambda s: s.isna().mean() * 100), never=y.groupby("band", observed=True).never.mean() * 100)).round(1).to_string())
    one = y.groupby(["city", "recordId"]).never.first()
    print("records on a town's Top 40 that never made the Hot 100: %.1f%%" % (one.mean() * 100))
    s10 = {k: set(v) for k, v in x[x["rank"] <= 10].groupby(["week", "city"]).recordId}
    s40 = {k: set(v) for k, v in x.groupby(["week", "city"]).recordId}
    trio = [("los_angeles", "chicago"), ("los_angeles", "new_york"), ("chicago", "minneapolis"), ("los_angeles", "minneapolis"), ("new_york", "chicago")]
    for n, s in ((10, s10), (40, s40)):
        print(f"Top {n} shared between two towns:", {a[:3] + "-" + b[:3]: round(np.mean([len(s[w, a] & s[w, b]) / n for w in range(5, 100) if (w, a) in s and (w, b) in s]), 2) for a, b in trio})
    g = x.groupby("recordId").agg(best=("rank", "min"), towns=("city", "nunique"), firstTown=("week", "min"))
    home = x[x.home].groupby("recordId").agg(homeBest=("rank", "min"), homeFirst=("week", "min"))
    z = r.join(g).join(home)
    out = []
    for name, q in [("Small", z[z.tier == "Small"]), ("Independent", z[z.tier == "Independent"]), ("Boutique", z[z.tier == "Boutique"]),
                    ("new acts, these three", z[z.tier.isin(SM) & (z.career == "NewSigning")]), ("MidTier", z[z.tier == "MidTier"]), ("Major", z[z.tier == "Major"])]:
        h = q[q.homeBest.notna()]
        both = h[h.natFirst.notna()]
        out.append(dict(group=name, n=len(q), home40=100 * q.homeBest.notna().mean(), home20=100 * (q.homeBest <= 20).mean(), home10=100 * (q.homeBest <= 10).mean(), any40=100 * q.best.notna().mean(),
            hot100=100 * q.natPeak.notna().mean(), homeOnly=100 * (q.homeBest.notna() & q.natPeak.isna()).mean(), thenCharted=100 * h.natPeak.notna().mean(),
            thenTop40=100 * (h.natPeak <= 40).mean(), leadWk=(both.natFirst - both.homeFirst).median(), lead2=100 * ((both.natFirst - both.homeFirst) >= 2).mean(), oneTown=100 * (h.towns == 1).mean()))
    print("share of each group's singles (%), and for those on the home-town Top 40: how many then charted, and weeks before the Hot 100")
    print(pd.DataFrame(out).round(1).to_string(index=False))
