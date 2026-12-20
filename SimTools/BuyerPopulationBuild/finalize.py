"""Religion imputation (BuyerPopulationResearch.md §6.2) and the cell table.
Usage: py -I finalize.py SCRATCH_DIR REPO_DIR"""
import sys, os
import numpy as np, pandas as pd

S, REPO = sys.argv[1], sys.argv[2]
rep = open(os.path.join(S, "finalize_report.txt"), "w", encoding="utf-8")
def log(*a):
    s = " ".join(str(x) for x in a); print(s); rep.write(s + "\n"); rep.flush()

REGIONS = ["eastcoast", "greatlakes", "greatplains", "deepsouth", "southwest", "rockies", "westcoast"]
GROUPS = ["british", "irish", "german_central", "scandinavian", "polish_slavic", "russian_ussr", "italian", "other_european",
          "canadian", "mexican", "caribbean_latin", "asian", "other_foreign", "african_american", "american_indian", "old_stock"]
COHORTS = ["1956-60", "1951-55", "1946-50", "1941-45", "1936-40", "1931-35", "1926-30", "1921-25", "1916-20", "1915-older"]
RACES = ["white", "black", "other"]
REL = ["baptist", "methodist", "lutheran", "presbyterian", "other_protestant", "catholic", "jewish", "other_religion", "no_religion"]
PROT = [0, 1, 2, 3, 4]

pre = pd.read_parquet(os.path.join(S, "precells.parquet"))
pre = pre[pre.reg >= 0]
SUMS = ["w", "w14", "inc_s", "inc_w", "ftot_s", "ftot_w", "fi0", "fi1", "fi2", "fi3", "w25", "hs", "col", "w524", "enr", "span", "gq"]
pre["meas"] = pre.w * (pre.src != 5)
cells = pre.groupby(["reg", "coh", "sex", "r3", "grp", "urb"], observed=True)[SUMS + ["meas"]].sum().reset_index()
cells = cells[cells.w > 0].reset_index(drop=True)
log("cells with any weight:", len(cells))

# ---------- sources ----------
sheet = pd.read_csv(os.path.join(REPO, "Data", "BuyerPopulation1960.csv"))
r48 = sheet[sheet.table == "religion_1957_14plus"]
name = {"Baptist": 0, "Methodist": 1, "Lutheran": 2, "Presbyterian": 3, "Other Protestant": 4, "Roman Catholic": 5,
        "Jewish": 6, "Other religion": 7, "No religion": 8}
def get(key, sub):
    v = r48[(r48.key == key) & (r48.subkey == sub)].value
    return float(v.iloc[0]) if len(v) else np.nan
# (1) color x sex x religion, Not reported dropped
RS = {(0, 1): "white_male", (0, 2): "white_female", (1, 1): "nonwhite_male", (1, 2): "nonwhite_female"}
T1 = {}
for k, sub in RS.items():
    v = np.array([get(n, sub) for n in name]); T1[k] = v / v.sum()
# (2) urban/rural: Protestant total, Catholic, Jewish, Other, None (denominations not split by residence)
T2 = {}
for u, sub in [(1, "urban"), (0, "rural")]:
    v = np.array([get("Protestant", sub), get("Roman Catholic", sub), get("Jewish", sub), get("Other religion", sub), get("No religion", sub)])
    T2[u] = v / v.sum()
# (3) NCC 1952 regional indexes (white religion)
r52 = sheet[sheet.table == "religion_1952_region"].copy(); r52["value"] = r52.value.astype(float)
pv = r52.pivot(index="key", columns="subkey", values="value")
popsh = pv.population_1950 / pv.population_1950.sum()
memsh = pv.all_members / pv.all_members.sum()
def idx(col):
    # composition index: the body's share of the region's church members over its national share of members
    # (dividing by population instead would fold each region's churched rate into every religion's index)
    return (pv[col] / pv[col].sum()) / memsh
oth = pv.other_members + pv.lds_members   # LDS assumed counted as "Other Protestant" by the CPS (open issue)
IDX = pd.DataFrame({0: idx("baptist_members"), 1: idx("methodist_members"), 2: idx("lutheran_members"), 3: idx("presbyterian_members"),
                    4: (oth / oth.sum()) / memsh, 5: idx("catholic_members"), 6: idx("jewish_members"), 7: 1.0, 8: 1.0}).reindex(REGIONS)
log("regional indexes used:\n" + IDX.round(2).to_string())

# ---------- origin priors (authored starting values; the fit to the marginals decides the levels) ----------
PRIOR = {
 "british":         [.14, .20, .02, .14, .38, .07, .00, .01, .04],
 "old_stock":       [.30, .22, .03, .07, .30, .04, .00, .01, .03],
 "irish":           [.04, .04, .01, .04, .06, .78, .00, .01, .02],
 "german_central":  [.05, .10, .30, .05, .18, .28, .02, .00, .02],
 "scandinavian":    [.03, .07, .65, .04, .14, .04, .00, .01, .02],
 "polish_slavic":   [.01, .01, .04, .01, .04, .80, .06, .02, .01],
 "russian_ussr":    [.01, .01, .02, .01, .05, .10, .70, .07, .03],
 "italian":         [.01, .01, .00, .01, .04, .90, .00, .01, .02],
 "other_european":  [.02, .03, .01, .02, .06, .66, .02, .16, .02],
 "canadian":        [.06, .08, .03, .06, .17, .55, .01, .01, .03],
 "mexican":         [.03, .03, .00, .01, .05, .85, .00, .01, .02],
 "caribbean_latin": [.04, .04, .00, .01, .08, .80, .00, .01, .02],
 "asian":           [.03, .05, .00, .03, .12, .20, .00, .35, .22],
 "other_foreign":   [.02, .03, .01, .02, .10, .35, .10, .30, .07],
 "african_american":[.50, .14, .00, .01, .23, .06, .00, .02, .04],
 "american_indian": [.15, .10, .02, .03, .25, .25, .00, .05, .15],
}
P0 = np.array([PRIOR[GROUPS[g]] for g in cells.grp.values], float)
white = (cells.r3.values == 0)
P0[white] *= IDX.values[cells.reg.values[white]]          # regional index for white persons
P0 /= P0.sum(axis=1, keepdims=True)
w14 = cells.w14.values.astype(float)
X = P0 * w14[:, None]
col2 = (cells.r3.values > 0).astype(int)
sex = cells.sex.values; urb = cells.urb.values; reg = cells.reg.values

# national white targets by religion (for the regional constraint)
for it in range(300):
    # (1) color x sex
    for (c, s), t in T1.items():
        m = (col2 == c) & (sex == s)
        cur = X[m].sum(axis=0); tgt = t * w14[m].sum()
        X[m] *= np.where(cur > 0, tgt / np.maximum(cur, 1e-9), 1)
    # (2) urban/rural (Protestant denominations scaled together)
    for u, t in T2.items():
        m = urb == u
        cur = X[m].sum(axis=0); tot = w14[m].sum()
        f = np.ones(9)
        f[PROT] = t[0] * tot / cur[PROT].sum(); f[5] = t[1] * tot / cur[5]; f[6] = t[2] * tot / cur[6]
        f[7] = t[3] * tot / cur[7]; f[8] = t[4] * tot / cur[8]
        X[m] *= f
    # (3) white region x religion, distributed by index with the national white total kept
    natw = X[white].sum(axis=0)
    wreg = np.array([w14[white & (reg == r)].sum() for r in range(7)])
    tgt = IDX.values * wreg[:, None]; tgt *= natw / tgt.sum(axis=0)
    for r in range(7):
        m = white & (reg == r)
        cur = X[m].sum(axis=0)
        X[m] *= np.where(cur > 0, tgt[r] / np.maximum(cur, 1e-9), 1)
    # rows sum to the cell's persons 14+
    rs = X.sum(axis=1); X *= np.where(rs > 0, w14 / np.maximum(rs, 1e-9), 0)[:, None]
SH = X / np.maximum(X.sum(axis=1, keepdims=True), 1e-9)
# cells without anyone 14+ (rare) take their prior
nz = w14 <= 0; SH[nz] = P0[nz]

# fit report
def dev(m, t, lab):
    cur = X[m].sum(axis=0); cur = cur / cur.sum()
    log(f"  {lab:<18}" + " ".join(f"{REL[k][:8]:>9}:{100*cur[k]:5.1f}/{100*t[k]:5.1f}" for k in range(9)))
log("fit vs Statistical Abstract 1959 No. 48 (imputed / source, % of persons 14+, Not reported dropped):")
for (c, s), t in T1.items(): dev((col2 == c) & (sex == s), t, RS[(c, s)])
for u, t in T2.items():
    m = urb == u; cur = X[m].sum(axis=0); cur = cur / cur.sum()
    log(f"  {'urban' if u else 'rural':<18} prot {100*cur[PROT].sum():5.1f}/{100*t[0]:5.1f} cath {100*cur[5]:5.1f}/{100*t[1]:5.1f} "
        f"jew {100*cur[6]:5.1f}/{100*t[2]:5.1f} other {100*cur[7]:5.1f}/{100*t[3]:5.1f} none {100*cur[8]:5.1f}/{100*t[4]:5.1f}")
log("white regional religion mix (imputed, % of white 14+) and implied index vs NCC 1952 index:")
natw = X[white].sum(axis=0) / X[white].sum()
for r in range(7):
    m = white & (reg == r); cur = X[m].sum(axis=0) / X[m].sum()
    log(f"  {REGIONS[r]:<12}" + " ".join(f"{REL[k][:8]:>9}:{100*cur[k]:5.1f} ({cur[k]/natw[k]:.2f}/{IDX.values[r,k]:.2f})" for k in range(7)))
allm = np.ones(len(cells), bool)
ec = reg == 0
log(f"eastcoast Jewish share of all persons 14+: {100*X[ec,6].sum()/X[ec].sum():.1f}% (CPS 1957 Northeast 8.5%; eastcoast also holds MD/DE/DC/VA/WV)")
log("heritage religion (imputed, % of 14+):")
for g in range(len(GROUPS)):
    m = cells.grp.values == g
    if X[m].sum() <= 0: continue
    cur = X[m].sum(axis=0) / X[m].sum()
    log(f"  {GROUPS[g]:<17} prot {100*cur[PROT].sum():5.1f} cath {100*cur[5]:5.1f} jew {100*cur[6]:5.1f} other {100*cur[7]:5.1f} none {100*cur[8]:5.1f}")

# ---------- write the cell table ----------
def sdiv(a, b): return np.where(b > 0, a / np.maximum(b, 1e-9), np.nan)
out = pd.DataFrame({
    "region": [REGIONS[i] for i in cells.reg], "cohort": [COHORTS[i] for i in cells.coh],
    "sex": np.where(cells.sex == 1, "male", "female"), "race": [RACES[i] for i in cells.r3],
    "heritage": [GROUPS[i] for i in cells.grp], "urban": np.where(cells.urb == 1, "urban", "rural"),
    "persons": cells.w.round(0).astype(int), "effective_records": (cells.w / 20).round(1), "persons_14plus": cells.w14.round(0).astype(int),
    "heritage_measured_share": sdiv(cells.meas, cells.w).round(3),
    "spanish_surname_share": sdiv(cells.span, cells.w).round(3),
    "group_quarters_share": sdiv(cells.gq, cells.w).round(3),
    "enrolled_share_5to24": sdiv(cells.enr, cells.w524).round(3),
    "hs_grad_share_25plus": sdiv(cells.hs, cells.w25).round(3),
    "college_any_share_25plus": sdiv(cells.col, cells.w25).round(3),
    "mean_income_14plus": sdiv(cells.inc_s, cells.inc_w).round(0),
    "mean_family_income": sdiv(cells.ftot_s, cells.ftot_w).round(0),
    "family_income_under3k": sdiv(cells.fi0, cells.ftot_w).round(3),
    "family_income_3to6k": sdiv(cells.fi1, cells.ftot_w).round(3),
    "family_income_6to10k": sdiv(cells.fi2, cells.ftot_w).round(3),
    "family_income_10kplus": sdiv(cells.fi3, cells.ftot_w).round(3),
})
for k, r in enumerate(REL): out["rel_" + r] = SH[:, k].round(4)
out = out[out.persons > 0].sort_values(["region", "cohort", "sex", "race", "heritage", "urban"])
dst = os.path.join(REPO, "Data", "BuyerPopulationCells1960.csv")
with open(dst, "w", encoding="utf-8", newline="") as fh:
    fh.write("# 1960 buying public, weighted cells (48 states + DC; Alaska and Hawaii are not sim regions). Aggregated counts only, no person records.\n")
    fh.write("# Source: Steven Ruggles et al., IPUMS USA, Minneapolis, MN: IPUMS (usa.ipums.org): 1960 5% sample (persons), 1960 1% sample (urban donor), 1980 5% sample (ancestry backcast).\n")
    fh.write("# Religion is imputed (Statistical Abstract 1959 No. 48 and NCC 1952 regional indexes); method and validation in SimTools/BuyerPopulationResearch.md section 9.\n")
    out.to_csv(fh, index=False, lineterminator="\n")
log("wrote", dst, "rows", len(out), "persons", out.persons.sum())

# ---------- occupancy and panel ratio ----------
p = out.persons.values
log("occupied cells:", len(out), " of possible", 7 * 10 * 2 * 3 * 16 * 2)
qs = np.percentile(p, [1, 5, 10, 25, 50, 75, 90, 99])
log("cell size percentiles (persons) 1/5/10/25/50/75/90/99:", [int(x) for x in qs])
for lim in [1000, 4000, 10000, 50000]:
    log(f"  cells under {lim:,}: {int((p < lim).sum())} holding {p[p < lim].sum():,} persons ({100*p[p<lim].sum()/p.sum():.2f}%)")
N = p.sum()
for ratio in [250, 500]:
    for floor in [0, 16]:
        agents = np.where(p > 0, np.maximum(np.round(p / ratio), max(floor, 1)), 0)
        log(f"  every cell, ratio 1:{ratio} floor {floor:>2}: agents {int(agents.sum()):,}, effective ratio 1:{N/agents.sum():.0f}")
# recommended: a cell keeps its own agents only if it is big enough; smaller cells pool by region x cohort x sex x race x urban
# (heritage merged), pools below the bar pool again by region x cohort x race x urban
for T in [2000, 4000, 8000]:
    for ratio in [250]:
        big = out.persons >= T
        a_big = np.maximum(np.round(out.persons[big] / ratio), 16)
        small = out[~big]
        pool1 = small.groupby(["region", "cohort", "sex", "race", "urban"]).persons.sum()
        ok1 = pool1[pool1 >= T]; rest = pool1[pool1 < T].reset_index()
        pool2 = rest.groupby(["region", "cohort", "race", "urban"]).persons.sum()
        a1 = np.maximum(np.round(ok1 / ratio), 16); a2 = np.maximum(np.round(pool2 / ratio), 16)
        tot = a_big.sum() + a1.sum() + a2.sum()
        log(f"  bar {T:>5,} persons, 1:{ratio}, floor 16: own cells {int(big.sum()):,} ({100*out.persons[big].sum()/N:.2f}% of persons), "
            f"heritage pools {len(ok1):,}, coarse pools {len(pool2):,} (smallest {int(pool2.min()) if len(pool2) else 0:,} persons); "
            f"agents {int(tot):,}, effective 1:{N/tot:.0f}, lifted by floor {int((np.round(out.persons[big]/ratio) < 16).sum() + (np.round(ok1/ratio) < 16).sum() + (np.round(pool2/ratio) < 16).sum())}")
rep.close()
