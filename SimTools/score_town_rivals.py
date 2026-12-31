"""TownHitsDesign.md phase 4: the rival guards, control against on, per seed, counted as the city-reach comparison counted them.
  python SimTools/score_town_rivals.py PREFIX CTL ON LOGDIR SEED [SEED ...]
Reads SimLogs/PREFIX-{CTL,ON}-SEED-*.csv[.gz] and LOGDIR/{CTL,ON}-SEED.log."""
import os, sys
import pandas as pd

def read(run, name):
    path = f"SimLogs/{run}-{name}.csv"
    return pd.read_csv(path if os.path.exists(path) else path + ".gz")

def score(prefix, arm, logs, seed):
    run = f"{prefix}-{arm}-{seed}"
    sales = read(run, "label-sales-weekly"); sales = sales[sales.format == "Single"]
    off = read(run, "offchart-singles")
    majors = sales[sales.labelId.isin(set(off.labelId))]
    conc = read(run, "concentration")          # one row a year
    total = lambda *cols: int(sum(conc[c].sum() for c in cols))
    log = open(f"{logs}/{arm}-{seed}.log", encoding="utf-8", errors="replace").read()
    return {
        "majorAllSingles%": 100 * (majors.units.sum() + off.units.sum()) / (sales.units.sum() + off.units.sum()),
        "indieTop40": total("top40Small", "top40Boutique", "top40Independent"),
        "midTierTop40": total("top40MidTier"),
        "majorTop40": total("top40Major"),
        "closures": log.count("has closed. Reason:"),
        "townPickups": log.count("TOWN_RIVAL_PICKUP"),
        "townLines": log.count("TOWN_RIVAL_LINE"),
    }

prefix, ctl, on, logs, *seeds = sys.argv[1:]
rows = [(s, score(prefix, ctl, logs, s), score(prefix, on, logs, s)) for s in seeds]
keys = list(rows[0][1])
print("seed  " + " ".join(f"{k:>20}" for k in keys))
for seed, a, b in rows:
    print(f"{seed}  " + " ".join(f"{a[k]:>8.1f} -> {b[k]:>8.1f}" for k in keys))
mean = lambda i, k: sum(r[i][k] for r in rows) / len(rows)
print("mean  " + " ".join(f"{mean(1, k):>8.1f} -> {mean(2, k):>8.1f}" for k in keys))
