"""Build the 1960 buyer population pre-cells from IPUMS USA 1960 5% (+1% urban donor) and 1980 5% (ancestry backcast).
Usage: py -I build.py SCRATCH_DIR REPO_DIR
Writes SCRATCH_DIR/precells.parquet (aggregated, no person records) and SCRATCH_DIR/build_report.txt."""
import sys, json, os
import numpy as np, pandas as pd, pyarrow.parquet as pq

S, REPO = sys.argv[1], sys.argv[2]
P60 = os.path.join(S, "p1960.parquet"); P80 = os.path.join(S, "p1980.parquet")
rep = open(os.path.join(S, "build_report.txt"), "w", encoding="utf-8")
def log(*a):
    s = " ".join(str(x) for x in a); print(s); rep.write(s + "\n"); rep.flush()

FIPS = {1:"Alabama",2:"Alaska",4:"Arizona",5:"Arkansas",6:"California",8:"Colorado",9:"Connecticut",10:"Delaware",
 11:"District of Columbia",12:"Florida",13:"Georgia",15:"Hawaii",16:"Idaho",17:"Illinois",18:"Indiana",19:"Iowa",20:"Kansas",
 21:"Kentucky",22:"Louisiana",23:"Maine",24:"Maryland",25:"Massachusetts",26:"Michigan",27:"Minnesota",28:"Mississippi",
 29:"Missouri",30:"Montana",31:"Nebraska",32:"Nevada",33:"New Hampshire",34:"New Jersey",35:"New Mexico",36:"New York",
 37:"North Carolina",38:"North Dakota",39:"Ohio",40:"Oklahoma",41:"Oregon",42:"Pennsylvania",44:"Rhode Island",
 45:"South Carolina",46:"South Dakota",47:"Tennessee",48:"Texas",49:"Utah",50:"Vermont",51:"Virginia",53:"Washington",
 54:"West Virginia",55:"Wisconsin",56:"Wyoming"}
states = json.load(open(os.path.join(REPO, "Data", "Map", "UsStates.json"), encoding="utf-8"))["states"]
name2reg = {s["name"]: s.get("region") for s in states}
REGIONS = ["eastcoast", "greatlakes", "greatplains", "deepsouth", "southwest", "rockies", "westcoast"]
fips2reg = {f: name2reg.get(n) for f, n in FIPS.items()}
log("unmapped states:", [FIPS[f] for f, r in fips2reg.items() if not r])
REGIDX = {r: i for i, r in enumerate(REGIONS)}
fips2ri = np.full(100, -1, np.int8)
for f, r in fips2reg.items():
    if r: fips2ri[f] = REGIDX[r]
SW5 = {4, 6, 8, 35, 48}

# ---------- heritage groups ----------
GROUPS = ["british", "irish", "german_central", "scandinavian", "polish_slavic", "russian_ussr", "italian", "other_european",
          "canadian", "mexican", "caribbean_latin", "asian", "other_foreign", "african_american", "american_indian", "old_stock"]
G = {g: i for i, g in enumerate(GROUPS)}
NONE = -1
def bpl_group(b):
    """IPUMS BPL general code (>=100) -> heritage group (approved groups in Data/BuyerPopulation1960.csv notes)."""
    if b in (410, 411, 412, 413): return G["british"]
    if b == 414: return G["irish"]       # 1960 BPL 414 covers Ireland incl. Northern Ireland at the general level
    if b in (400, 401, 402, 403, 404, 405, 419): return G["scandinavian"]
    if b in (423, 425, 426, 450, 453, 422): return G["german_central"]
    if b in (420, 421, 424, 429, 430, 431, 432, 433, 435, 436, 437, 438, 439, 440, 499): return G["other_european"]
    if b == 434: return G["italian"]
    if b in (451, 452, 454, 455, 456, 457, 458, 459, 460, 461, 462, 463): return G["polish_slavic"]
    if b == 465: return G["russian_ussr"]
    if b in (150, 155): return G["canadian"]
    if b == 200: return G["mexican"]
    if b in (110, 115, 210, 250, 260, 299, 300, 160): return G["caribbean_latin"]
    if 500 <= b <= 519: return G["asian"]
    if 100 <= b < 1000: return G["other_foreign"]   # 100/105/120 outlying, 199, 520-599 S/SW Asia + Middle East, Africa, Oceania, 900 abroad ns, 950
    return NONE
BPLG = np.full(1000, NONE, np.int8)
for b in range(100, 1000): BPLG[b] = bpl_group(b)

def anc_group(a, sw):
    """IPUMS ANCESTR1/2 general code -> heritage group; -2 = residual (no specific foreign heritage), -3 = skip."""
    if a in (11, 12, 13, 14, 15, 22, 79, 87, 88, 97): return G["british"]
    if a in (50, 81): return G["irish"]
    if a in (20, 23, 24, 25, 49, 75, 82, 89, 90, 98): return G["scandinavian"]
    if a in (1, 3, 4, 21, 29, 77, 91, 92, 95, 96, 122, 76) or 32 <= a <= 43: return G["german_central"]
    if a in (30,) or 51 <= a <= 73: return G["italian"]
    if a in (2, 5, 6, 8, 9, 10, 16, 17, 18, 19, 26, 27, 28, 46, 47, 48, 78, 80, 84, 85, 86, 100, 181, 183, 185, 187, 190, 195) \
            or 200 <= a <= 206: return G["other_european"]
    if a in (103, 105, 109, 111, 112, 115, 116, 117, 118, 119, 124, 125, 126, 128, 129, 130, 142, 143, 144, 145, 146, 147,
             152, 153, 154, 155, 176, 178, 179): return G["polish_slavic"]
    if a in (101, 102, 108, 120, 123, 132, 133, 140, 148, 150, 156, 157, 158, 159, 160, 163, 164, 165, 169, 171): return G["russian_ussr"]
    if a in (931, 933, 934, 935, 936): return G["canadian"]
    if a in (210, 211, 213, 218, 219): return G["mexican"]
    if a in (290, 291, 295, 296): return G["mexican"] if sw else G["caribbean_latin"]
    if 221 <= a <= 289 or 300 <= a <= 380: return G["caribbean_latin"]
    if 600 <= a <= 796: return G["asian"]
    if 400 <= a <= 599 or 800 <= a <= 870: return G["other_foreign"]
    return -2   # 900/902 Afro-American, 913-923 American Indian, 924 White, 930, 939-994 American/state, 995-999
ANC = {sw: np.array([anc_group(a, sw) for a in range(1000)], np.int8) for sw in (False, True)}

def cohort_of(by):
    """Birth-cohort band (BandFameRedesignDirective §3.1): 0 = born 1956-60, 1 = 1951-55, ..., 8 = 1916-20, 9 = 1915 and older."""
    c = (1960 - by) // 5
    return np.clip(c, 0, 9).astype(np.int8)
COHORTS = ["1956-60", "1951-55", "1946-50", "1941-45", "1936-40", "1931-35", "1926-30", "1921-25", "1916-20", "1915-older"]
def bband(by):
    """Backcast band: 5-year bands 1900-04..1956-60 (index 0..11), everyone born before 1900 pooled as -1 -> 12."""
    b = np.where(by < 1900, 12, np.clip((by - 1900) // 5 - (by == 1960), 0, 11))
    return b.astype(np.int8)
def race3(r):  # 0 white, 1 black, 2 other (American Indian, Chinese, Japanese, other Asian, other)
    return np.where(r == 1, 0, np.where(r == 2, 1, 2)).astype(np.int8)
def ageband(a):
    return np.select([a < 15, a < 25, a < 45, a < 65], [0, 1, 2, 3], 4).astype(np.int8)

# ---------- 1. Urban donor model from the 1960 1% sample ----------
d1 = pq.read_table(P60, columns=["STATEFIP", "URBAN", "METRO", "PERWT", "RACE", "AGE", "NATIVITY"],
                   filters=[("SAMPLE", "=", 196001)]).to_pandas()
d1 = d1[(d1.URBAN > 0) & (d1.STATEFIP != 24)]
d1["r3"] = race3(d1.RACE.values); d1["ab"] = ageband(d1.AGE.values); d1["fs"] = (d1.NATIVITY > 1).astype(np.int8)
d1["uw"] = (d1.URBAN == 2) * d1.PERWT
KEYS = [["STATEFIP", "METRO", "r3", "ab", "fs"], ["STATEFIP", "METRO", "r3"], ["STATEFIP", "METRO"], ["STATEFIP"]]
models = []
for k in KEYS:
    g = d1.groupby(k).agg(uw=("uw", "sum"), w=("PERWT", "sum"), n=("PERWT", "size")).reset_index()
    g["p"] = g.uw / g.w
    models.append((k, g[g.n >= 30][k + ["p"]]))
targets = d1.groupby(["STATEFIP", "r3"]).agg(uw=("uw", "sum"), w=("PERWT", "sum")).reset_index()
targets["share"] = targets.uw / targets.w
TGT = {(int(a), int(b)): s for a, b, s in targets[["STATEFIP", "r3", "share"]].itertuples(index=False)}
# how good is METRO alone? weighted Brier on the 1% itself
def predict(df):
    p = pd.Series(np.nan, index=df.index)
    for k, m in models:
        q = df[k].merge(m, on=k, how="left")["p"].values
        p = p.where(p.notna(), pd.Series(q, index=df.index))
    return p.fillna(0.7).values
p_full = predict(d1)
pm = d1.groupby(["STATEFIP", "METRO"]).agg(uw=("uw", "sum"), w=("PERWT", "sum")).reset_index(); pm["pm"] = pm.uw / pm.w
p_sm = d1[["STATEFIP", "METRO"]].merge(pm, on=["STATEFIP", "METRO"], how="left")["pm"].values
pmo = d1.groupby("METRO").agg(uw=("uw", "sum"), w=("PERWT", "sum")); pmo = (pmo.uw / pmo.w)
p_m = d1.METRO.map(pmo).values
y = (d1.URBAN == 2).values; w = d1.PERWT.values
for nm, p in [("METRO only", p_m), ("state x METRO", p_sm), ("state x METRO x race x age x foreign stock", p_full)]:
    log(f"urban model on the 1% itself, {nm}: weighted Brier {np.average((p - y) ** 2, weights=w):.4f}")
log("1% P(urban | METRO):", {int(k): round(float(v), 3) for k, v in pmo.items()})
del d1

# ---------- 2. 1980 ancestry backcast shares by birth state x birth band ----------
e = pq.read_table(P80, columns=["BPL", "BIRTHYR", "PERWT", "ANCESTR1", "ANCESTR2"]).to_pandas()
e = e[(e.BPL >= 1) & (e.BPL <= 56)]
e["bb"] = bband(e.BIRTHYR.values)
sw = e.BPL.isin(SW5).values
a1 = np.where(sw, ANC[True][e.ANCESTR1.values], ANC[False][e.ANCESTR1.values])
a2 = np.where(sw, ANC[True][e.ANCESTR2.values], ANC[False][e.ANCESTR2.values])
has2 = (e.ANCESTR2.values != 999) & (e.ANCESTR2.values != 0)
NG = len(GROUPS); RES = NG  # residual column index
shares = np.zeros((57, 13, NG + 1)); counts = np.zeros((57, 13))
bpl = e.BPL.values; bb = e.bb.values; pw = e.PERWT.values
def addto(gidx, frac):
    gi = np.where(gidx >= 0, gidx, RES)
    np.add.at(shares, (bpl, bb, gi), pw * frac)
addto(a1, np.where(has2, 0.5, 1.0))
addto(np.where(has2, a2, 0), np.where(has2, 0.5, 0.0))
np.add.at(counts, (bpl, bb), 1)
log(f"1980 US-born persons used for backcast: {len(e):,} records, weighted {pw.sum():,.0f}")
# national ancestry check on the 1980 file for born 1941-60
yb = (e.BIRTHYR >= 1941).values
nat = np.zeros(NG + 1)
np.add.at(nat, np.where(a1[yb] >= 0, a1[yb], RES), pw[yb] * np.where(has2[yb], .5, 1))
np.add.at(nat, np.where(has2[yb] & (a2[yb] >= 0), a2[yb], RES), pw[yb] * np.where(has2[yb], .5, 0))
log("1980, US-born 1941-60, first-or-half ancestry shares:", {GROUPS[i] if i < NG else "residual": round(nat[i] / nat.sum(), 3) for i in range(NG + 1)})
del e, a1, a2, has2, bpl, bb, pw
# back off thin cells (<300 records) to birth-region x band
for s in range(1, 57):
    r = fips2ri[s] if s < 100 else -1
    for b in range(13):
        if counts[s, b] < 300 and r >= 0:
            peers = [t for t in range(1, 57) if fips2ri[t] == r]
            shares[s, b] = shares[peers, b].sum(axis=0)
tot = shares.sum(axis=2, keepdims=True); tot[tot == 0] = 1
H = shares / tot   # H[bstate, bband, group|residual]

# ---------- 3. Persons of the 5% sample, state by state ----------
COLS = ["SERIAL", "STATEFIP", "METRO", "GQ", "PERNUM", "PERWT", "MOMLOC", "POPLOC", "SEX", "AGE", "BIRTHYR", "RACE", "BPL",
        "MBPL", "FBPL", "NATIVITY", "SPANNAME", "SCHOOL", "EDUC", "INCTOT", "FTOTINC"]
KEY = ["reg", "coh", "sex", "r3", "urb", "grp", "src", "bst", "bb"]
SUMS = ["w", "w14", "inc_s", "inc_w", "ftot_s", "ftot_w", "fi0", "fi1", "fi2", "fi3", "w25", "hs", "col", "w524", "enr", "span", "gq"]
URB60 = json.load(open(os.path.join(S, "urban1960.json")))
URBLOG = []
regional_pool = []   # for URBAN-N/A states: P(urban | region, METRO, race, age band) from imputed states
agg_parts = []
origin_rows = []      # validation: foreign stock by group (IPUMS definition, PR excluded separately)
na_states = [10, 24, 32, 38, 44, 49, 50, 56, 2, 15]   # 24 Maryland: 1% suppresses its urban part
order = [f for f in FIPS if f not in na_states] + na_states
for f in order:
    d = pq.read_table(P60, columns=COLS, filters=[("SAMPLE", "=", 196002), ("STATEFIP", "=", f)]).to_pandas()
    if d.empty: continue
    d["r3"] = race3(d.RACE.values); d["ab"] = ageband(d.AGE.values); d["fs"] = (d.NATIVITY > 1).astype(np.int8)
    # --- urban probability ---
    if f not in na_states:
        p = pd.Series(np.nan, index=d.index)
        for k, m in models:
            q = d[k].merge(m, on=k, how="left")["p"].values
            p = p.where(p.notna(), pd.Series(q, index=d.index))
        p = p.fillna(float(np.nanmean(p))).to_numpy(copy=True)
        # rake to the 1% urban share within state x race (the 1% is the unbiased estimate; METRO codes differ between samples)
        for r in range(3):
            m = d.r3.values == r
            if not m.any() or (f, r) not in TGT: continue
            t = TGT[(f, r)]
            for _ in range(30):
                cur = np.average(p[m], weights=d.PERWT.values[m])
                if abs(cur - t) < 1e-5 or cur <= 0: break
                odds = p[m] / np.clip(1 - p[m], 1e-6, None) * (t / (1 - t + 1e-9)) / (cur / (1 - cur + 1e-9))
                p[m] = np.clip(odds / (1 + odds), 0, 1)
        d["pu"] = p
        regional_pool.append(d.assign(reg=fips2ri[f], uw=d.PERWT * p).groupby(["reg", "METRO", "r3", "ab"]).agg(uw=("uw", "sum"), w=("PERWT", "sum")).reset_index())
    else:
        pool = pd.concat(regional_pool).groupby(["reg", "METRO", "r3", "ab"]).sum().reset_index()
        pool["pu"] = pool.uw / pool.w
        pool2 = pd.concat(regional_pool).groupby(["reg", "METRO"]).sum().reset_index(); pool2["pu2"] = pool2.uw / pool2.w
        reg = fips2ri[f]
        dd = d.assign(reg=reg)
        q = dd[["reg", "METRO", "r3", "ab"]].merge(pool[["reg", "METRO", "r3", "ab", "pu"]], how="left", on=["reg", "METRO", "r3", "ab"])["pu"].values
        q2 = dd[["reg", "METRO"]].merge(pool2[["reg", "METRO", "pu2"]], how="left", on=["reg", "METRO"])["pu2"].values
        d["pu"] = np.where(np.isnan(q), np.where(np.isnan(q2), 0.6, q2), q)
    # final step for every state: shift the odds so the state's urban share equals the 1960 census count
    # (Census Bureau, Urban and Rural Population: 1900 to 1990, Table 1, released Oct. 1995)
    pu_model = float(np.average(d.pu.values, weights=d.PERWT.values))
    tot, urbc = URB60[FIPS[f]]; t = urbc / tot
    pv = d.pu.to_numpy(copy=True)
    for _ in range(60):
        cur = np.average(pv, weights=d.PERWT.values)
        if abs(cur - t) < 1e-6 or t >= 0.9999: break
        odds = pv / np.clip(1 - pv, 1e-6, None) * (t / (1 - t)) / (cur / (1 - cur))
        pv = np.clip(odds / (1 + odds), 0, 1)
    if t >= 0.9999: pv[:] = 1.0
    d["pu"] = pv
    URBLOG.append((FIPS[f], pu_model, t))
    # --- origin: own birthplace, then father's, then mother's (Table 162 convention: father's country first) ---
    bplv = d.BPL.values.astype(int); fb = d.FBPL.values.astype(int); mb = d.MBPL.values.astype(int)
    own = np.where(bplv >= 100, BPLG[np.clip(bplv, 0, 999)], NONE)
    fgrp = np.where(fb >= 100, BPLG[np.clip(fb, 0, 999)], NONE)
    mgrp = np.where((mb >= 100) & (mb != 900), BPLG[np.clip(mb, 0, 999)], NONE)
    par = np.where(fgrp >= 0, fgrp, mgrp)
    grp = np.where(own >= 0, own, par).astype(np.int8)
    src = np.where(own >= 0, 1, np.where(par >= 0, 2, 0)).astype(np.int8)   # 1 foreign-born, 2 second generation
    # third generation measured: a linked parent's own origin (their birthplace or their parents')
    d["og"] = grp
    look = d[["SERIAL", "PERNUM", "og"]].set_index(["SERIAL", "PERNUM"])["og"]
    def parent_origin(loc):
        k = pd.MultiIndex.from_arrays([d.SERIAL.values, d[loc].values])
        v = look.reindex(k).values
        return np.where((d[loc].values > 0) & ~np.isnan(v), np.nan_to_num(v, nan=-1), -1).astype(int)
    pop = parent_origin("POPLOC"); mom = parent_origin("MOMLOC")
    linked = np.where(pop >= 0, pop, mom)
    m3 = (grp < 0) & (linked >= 0)
    grp = np.where(m3, linked, grp).astype(np.int8); src = np.where(m3, 3, src).astype(np.int8)
    # Spanish surname (5 southwestern states) without a foreign origin: Tejano / Hispano / later-generation Mexican American
    ms = (grp < 0) & (d.SPANNAME.values == 2)
    grp = np.where(ms, G["mexican"], grp); src = np.where(ms, 4, src)
    r = d.RACE.values
    for rc, g in [(2, "african_american"), (3, "american_indian"), (4, "asian"), (5, "asian"), (6, "asian")]:
        mm = (grp < 0) & (r == rc); grp = np.where(mm, G[g], grp); src = np.where(mm, 4, src)
    # rest (white and 'other race' natives of native parentage, no linked foreign-stock parent): backcast later (grp -1, src 5)
    src = np.where(grp < 0, 5, src)
    d["grp"] = grp.astype(np.int8); d["src"] = src.astype(np.int8)
    d["bst"] = np.where((bplv >= 1) & (bplv <= 56), bplv, f).astype(np.int8)
    d["bb"] = bband(d.BIRTHYR.values)
    d["reg"] = fips2ri[f]; d["coh"] = cohort_of(d.BIRTHYR.values)
    origin_rows.append(d.assign(pr=(bplv == 110) | (fb == 110) | ((fb < 100) & (mb == 110))).groupby(["grp", "src", "r3", "pr"]).PERWT.sum().reset_index())
    # --- summaries ---
    w = d.PERWT.values.astype(float)
    a14 = d.AGE.values >= 14
    inc = d.INCTOT.values; incok = a14 & (inc < 9999998)
    ft = d.FTOTINC.values; ftok = ft < 9999998
    e_ = d.EDUC.values; a25 = d.AGE.values >= 25
    cols = {
        "w": w, "w14": w * a14, "inc_s": w * np.where(incok, inc, 0), "inc_w": w * incok,
        "ftot_s": w * np.where(ftok, ft, 0), "ftot_w": w * ftok,
        "fi0": w * (ftok & (ft < 3000)), "fi1": w * (ftok & (ft >= 3000) & (ft < 6000)),
        "fi2": w * (ftok & (ft >= 6000) & (ft < 10000)), "fi3": w * (ftok & (ft >= 10000)),
        "w25": w * a25, "hs": w * (a25 & (e_ >= 6) & (e_ < 99)), "col": w * (a25 & (e_ >= 7) & (e_ < 99)),
        "w524": w * ((d.AGE.values >= 5) & (d.AGE.values <= 24)), "enr": w * ((d.AGE.values >= 5) & (d.AGE.values <= 24) & (d.SCHOOL.values == 2)),
        "span": w * (d.SPANNAME.values == 2), "gq": w * (d.GQ.values >= 3),
    }
    base = pd.DataFrame({k: d[k].values for k in ["reg", "coh", "SEX", "r3", "grp", "src", "bst", "bb"]}).rename(columns={"SEX": "sex"})
    pu = d.pu.values
    for urb, fac in [(1, pu), (0, 1 - pu)]:
        part = base.assign(urb=np.int8(urb), **{k: v * fac for k, v in cols.items()})
        agg_parts.append(part.groupby(KEY, observed=True)[SUMS].sum().reset_index())
    log(f"state {f:2d} {FIPS[f]:<22} records {len(d):>8,}  weighted {w.sum():>12,.0f}  urban share {np.average(pu, weights=w):.3f}")
    del d, base

log("urban share before the census rake (model) vs census, by state:")
for nm, pm_, t in URBLOG:
    log(f"  {nm:<22} model {pm_:.3f}  census {t:.3f}  diff {100*(pm_-t):+5.1f} pts")
pre = pd.concat(agg_parts).groupby(KEY, observed=True)[SUMS].sum().reset_index()
pd.concat(origin_rows).groupby(["grp", "src", "r3", "pr"]).PERWT.sum().reset_index().to_csv(os.path.join(S, "origin_validation.csv"), index=False)

# ---------- 4. Backcast for natives of native parentage without a measured origin ----------
# For each birth state x band: expected heritage of all US-born = H x (US-born total); subtract what is already assigned
# to natives (2nd gen, linked 3rd gen, Spanish surname, race groups); spread the backcast pool over the positive
# remainders; whatever the pool exceeds is old stock (no specific foreign heritage).
nat = pre[pre.bst.between(1, 56)]
T = nat.groupby(["bst", "bb"]).w.sum()
A = nat[(nat.src.isin([2, 3, 4]))].groupby(["bst", "bb", "grp"]).w.sum()
Pool = nat[nat.src == 5].groupby(["bst", "bb"]).w.sum()
Dist = {}
for (s, b), pool in Pool.items():
    if pool <= 0: continue
    exp = H[s, b, :NG] * T[(s, b)]
    rem = np.zeros(NG)
    for g in range(NG):
        if g in (G["african_american"], G["american_indian"], G["old_stock"]): continue
        rem[g] = max(0.0, exp[g] - A.get((s, b, g), 0.0))
    tot_rem = rem.sum()
    if tot_rem > pool: rem *= pool / tot_rem
    rem[G["old_stock"]] = pool - rem.sum()
    Dist[(s, b)] = rem / pool
# Refile (§9.6): a 1980 English/German/Irish answer from a native of native parentage is mostly colonial-era stock,
# not a recent immigrant family. Keep the backcast group only where 1960 still held a distinct ethnic community:
#  - british: always old_stock (late British arrivals were few and assimilated within a generation);
#  - irish: old_stock if born in the South or Missouri (Scots-Irish) or living rural; urban non-South stays irish;
#  - german_central: old_stock if born in the South outside Texas (Shenandoah/Piedmont colonial Germans) or living
#    in rural Pennsylvania (Pennsylvania Dutch); Texas Hill Country, the Midwest and Plains stay german_central.
SOUTH = {10, 11, 24, 51, 54, 37, 45, 13, 12, 21, 47, 1, 28, 5, 22, 40, 48}   # Census South
IRISH_OLD = SOUTH | {29}
GERMAN_OLD = SOUTH - {48}
def refile(g, bst, urb):
    if g == G["british"]: return np.ones(len(bst), bool)
    if g == G["irish"]: return np.isin(bst, list(IRISH_OLD)) | (urb == 0)
    if g == G["german_central"]: return np.isin(bst, list(GERMAN_OLD)) | ((bst == 42) & (urb == 0))
    return np.zeros(len(bst), bool)
bc = pre[pre.src == 5]
rows = []; moved = np.zeros(NG)
for (s, b), sub in bc.groupby(["bst", "bb"]):
    dist = Dist.get((s, b))
    if dist is None: dist = np.eye(NG)[G["old_stock"]]
    for g in np.nonzero(dist > 0)[0]:
        x = sub.copy()
        mv = refile(g, x.bst.values, x.urb.values)
        x["grp"] = np.where(mv, G["old_stock"], g).astype(np.int8)
        for c in SUMS: x[c] = x[c] * dist[g]
        moved[g] += x.w.values[mv].sum()
        rows.append(x)
log("backcast refiled to old_stock (persons):", {GROUPS[g]: round(moved[g]) for g in range(NG) if moved[g] > 0})
pre = pd.concat([pre[pre.src != 5]] + rows)
pre.to_parquet(os.path.join(S, "precells.parquet"))
log("pre-cells:", len(pre), "weighted total", round(pre.w.sum()))
log("heritage source shares (1 foreign-born, 2 second gen, 3 linked third gen, 4 surname/race, 5 backcast):",
    (pre.groupby("src").w.sum() / pre.w.sum()).round(4).to_dict())
rep.close()
