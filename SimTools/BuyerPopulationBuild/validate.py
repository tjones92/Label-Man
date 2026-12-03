"""Validate the 1960 5% microdata and the pre-cells against Data/BuyerPopulation1960.csv and CensusPopulation.
Usage: py -I validate.py SCRATCH_DIR REPO_DIR"""
import sys, os, json
import numpy as np, pandas as pd, pyarrow.parquet as pq

S, REPO = sys.argv[1], sys.argv[2]
rep = open(os.path.join(S, "validate_report.txt"), "w", encoding="utf-8")
def log(*a):
    s = " ".join(str(x) for x in a); print(s); rep.write(s + "\n"); rep.flush()
sheet = pd.read_csv(os.path.join(REPO, "Data", "BuyerPopulation1960.csv"))
d = pq.read_table(os.path.join(S, "p1960.parquet"), columns=["STATEFIP", "PERWT", "AGE", "RACE", "SEX", "SPANNAME", "NATIVITY"],
                  filters=[("SAMPLE", "=", 196002)]).to_pandas()
W = d.PERWT.astype(float)

# 1. age x color, national (50 states)
log("== 1. age x color (1960 5%, all 50 states + DC) vs PC(S1)-28 Table 161 ==")
ab = np.minimum(d.AGE // 5, 17)
labels = sheet[(sheet.table == "age_by_color") & (sheet.subkey == "all")].key.tolist()
nonw = d.RACE != 1
maxd = 0
for i, lab in enumerate(labels):
    m = ab == i
    for col, mm in [("all", m), ("white", m & ~nonw), ("nonwhite", m & nonw)]:
        src = float(sheet[(sheet.table == "age_by_color") & (sheet.key == lab) & (sheet.subkey == col)].value.iloc[0])
        got = W[mm].sum()
        if col == "all" or abs(got / src - 1) > .02:
            log(f"  {lab:>6} {col:<8} ipums {got:>12,.0f}  census {src:>12,.0f}  diff {100*(got/src-1):+5.2f}%")
        maxd = max(maxd, abs(got / src - 1))
log(f"  total ipums {W.sum():,.0f} vs census 179,325,653; largest band difference {100*maxd:.2f}%")
log(f"  sex: male {W[d.SEX==1].sum():,.0f} female {W[d.SEX==2].sum():,.0f}")

# 2. foreign stock by group
log("== 2. foreign stock (foreign born + native of foreign/mixed parentage) by heritage group vs Table 162 ==")
fs = sheet[(sheet.table == "foreign_stock_by_origin") & (sheet.subkey == "total") & sheet.note.fillna("").str.startswith("proposed group")].copy()
fs["grp"] = fs.note.str.replace("proposed group: ", "", regex=False)
fs["value"] = fs.value.astype(float)
src_g = fs.groupby("grp").value.sum()
ov = pd.read_csv(os.path.join(S, "origin_validation.csv"))
GROUPS = ["british", "irish", "german_central", "scandinavian", "polish_slavic", "russian_ussr", "italian", "other_european",
          "canadian", "mexican", "caribbean_latin", "asian", "other_foreign", "african_american", "american_indian", "old_stock"]
o = ov[ov.src.isin([1, 2]) & ~ov.pr].groupby("grp").PERWT.sum()
o.index = [GROUPS[i] for i in o.index]
for g in GROUPS[:13]:
    got = o.get(g, 0); src = src_g.get(g, np.nan)
    log(f"  {g:<16} ipums {got:>11,.0f}  table162 {src:>11,.0f}  diff {100*(got/src-1) if src==src else float('nan'):+6.1f}%")
log(f"  all foreign stock excl. Puerto Rico: ipums {o.sum():,.0f} vs census 34,050,354 ({100*(o.sum()/34050354-1):+.1f}%)")
pr = ov[ov.pr & ov.src.isin([1, 2, 3])].PERWT.sum()
log(f"  Puerto Rican birth or parentage (excluded above; IPUMS codes PR-born as NATIVITY 5): {pr:,.0f}")
log("  heritage source of everyone (1 foreign-born, 2 second gen, 3 linked third gen, 4 surname/race, 5 backcast pool):")
log("   ", (ov.groupby("src").PERWT.sum() / ov.PERWT.sum()).round(4).to_dict())

# 3. Spanish surname (white persons) by state
log("== 3. white persons of Spanish surname vs PC(2)-1B Table 1 ==")
ss = sheet[sheet.table == "spanish_surname_1960"].copy(); ss["value"] = ss.value.astype(float)
F = {"Arizona": 4, "California": 6, "Colorado": 8, "New Mexico": 35, "Texas": 48}
for st, f in F.items():
    m = (d.STATEFIP == f) & (d.SPANNAME == 2) & (d.RACE == 1)
    parts = {"total": m, "native_parentage": m & (d.NATIVITY == 1), "foreign_or_mixed_parentage": m & d.NATIVITY.between(2, 4), "foreign_born": m & (d.NATIVITY == 5)}
    line = []
    for k, mm in parts.items():
        src = ss[(ss.key == st) & (ss.subkey == k)].value.iloc[0]
        line.append(f"{k} {W[mm].sum():,.0f}/{src:,.0f} ({100*(W[mm].sum()/src-1):+.1f}%)")
    log(f"  {st:<11} " + "; ".join(line))
mall = (d.SPANNAME == 2) & (d.RACE == 1)
log(f"  five states: {W[mall].sum():,.0f} vs 3,464,999; all races {W[d.SPANNAME==2].sum():,.0f}")

# 4. region population and Black share vs CensusPopulation
log("== 4. region totals vs CensusPopulation.Census1960 / CensusBlackShare1960 ==")
FIPS2NAME = json.load(open(os.path.join(S, "fips.json")))
names = {s["name"]: s.get("region") for s in json.load(open(os.path.join(REPO, "Data", "Map", "UsStates.json"), encoding="utf-8"))["states"]}
d["reg"] = d.STATEFIP.map(lambda f: names.get(FIPS2NAME.get(str(int(f)))))
C60 = {"greatlakes": 39.3, "greatplains": 15.4, "eastcoast": 54.8, "westcoast": 20.3, "deepsouth": 29.9, "rockies": 4.6, "southwest": 14.2}
CB = {"greatlakes": .079, "greatplains": .036, "eastcoast": .090, "westcoast": .047, "deepsouth": .263, "rockies": .014, "southwest": .099}
for r in C60:
    m = d.reg == r
    pop = W[m].sum() / 1e6; bl = W[m & (d.RACE == 2)].sum() / W[m].sum()
    log(f"  {r:<12} pop {pop:6.2f}M vs {C60[r]:5.1f}M ({100*(pop/C60[r]-1):+5.1f}%)   Black {bl:.3f} vs {CB[r]:.3f}")
m = d.reg.notna()
log(f"  48 states + DC: {W[m].sum():,.0f} (Gibson & Jung 178,464,236); Black {W[m & (d.RACE==2)].sum():,.0f} (18,860,117)")

# 5. urban (imputed) by region and Spanish-surname urban
pre = pd.read_parquet(os.path.join(S, "precells.parquet"))
REG = ["eastcoast", "greatlakes", "greatplains", "deepsouth", "southwest", "rockies", "westcoast"]
log("== 5. imputed urban share by region (all persons) ==")
for i, r in enumerate(REG):
    m = pre.reg == i
    log(f"  {r:<12} urban {pre.w[m & (pre.urb==1)].sum()/pre.w[m].sum():.3f}")
log(f"  48 states + DC urban {pre.w[(pre.reg>=0)&(pre.urb==1)].sum()/pre.w[pre.reg>=0].sum():.3f} (1960 census, 50 states: 69.9%)")
span_u = pre[pre.urb == 1].groupby("reg").span.sum() / pre.groupby("reg").span.sum()
src_u = {"southwest": ("Arizona", "New Mexico", "Texas"), "westcoast": ("California",), "rockies": ("Colorado",)}
for r, sts in src_u.items():
    su = ss[(ss.key.isin(sts)) & (ss.subkey == "urban")].value.sum() / ss[(ss.key.isin(sts)) & (ss.subkey == "total")].value.sum()
    log(f"  Spanish surname urban, {r}: imputed {span_u.get(REG.index(r)):.3f} vs PC(2)-1B {su:.3f} (all races vs white)")
rep.close()
