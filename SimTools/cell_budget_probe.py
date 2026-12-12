"""Fixed weekly sales sensitivity for the archived demographic + talk screen.

Redirect part of estimated broad purchases to unmet ordinary fan and like intent.
Keep priority purchases intact. Fractional units, no feedback or new stock.
Run cell_followup_threshold.py first for the recent-hit cohort.
"""
import numpy as np
import pandas as pd

from fame_scorer import SIMLOGS
from fan_attachment_screen import read

ARM = "talk5-like15-demotalk"


def probe(seed, launches):
    data = read(f"followup-cell-mh067-{ARM}-requests-{seed}", "single-demand-stages",
                "week region recordId age fanAnonymousRaw fanRaw likeRaw dieHardCleared "
                "serviceableDemand weekStartStock clearedUnits".split())
    keys = [data.week, data.region]
    ordinary = data.clearedUnits - data.dieHardCleared
    attached = (data.fanRaw + data.likeRaw).where(data.age.le(26), 0)
    total = data.fanAnonymousRaw + attached
    filled = (ordinary * attached / total.where(total > 0)).fillna(0).clip(upper=attached)
    broad = ordinary - filled
    room = (np.minimum(data.serviceableDemand, data.weekStartStock) - data.clearedUnits).clip(lower=0)
    unmet = np.minimum(room, attached - filled)
    supply = broad.groupby(keys).transform("sum")
    need = unmet.groupby(keys).transform("sum")
    hot = launches[(launches.seed == seed) & (launches.z < 0)].set_index("recordId")
    mask = (data.week - data.recordId.map(hot.week)).between(0, 25)
    rows = []
    for fraction in (0, .05, .10, .20):
        moved = np.minimum(fraction * supply, need)
        delta = unmet * moved / need.where(need > 0, 1) - broad * moved / supply.where(supply > 0, 1)
        units = data.clearedUnits + delta
        if (units < data.dieHardCleared - 1e-6).any() or (delta > room + 1e-6).any() or (
                delta.groupby(keys).sum().abs().max() > 1e-6):
            raise ValueError("Priority, inventory or regional sales violated")
        peak = units[mask].groupby([data.recordId[mask], data.week[mask]]).sum().groupby(level=0).max()
        if fraction == 0 and not np.allclose(peak.reindex(hot.index), hot.bestUnits):
            raise ValueError("Baseline peaks differ from launch screen")
        rows.append(dict(seed=seed, fraction=fraction, gains=delta[mask].sum(),
                         displaced=delta.clip(lower=0).sum(), peakSum=peak.sum(), launches=len(peak)))
    return rows


if __name__ == "__main__":
    launches = pd.read_csv(SIMLOGS / f"cell-followup-threshold-{ARM}.csv")
    result = pd.DataFrame(row for seed in launches.seed.unique() for row in probe(seed, launches))
    result.to_csv(SIMLOGS / "cell-budget-probe.csv", index=False)
    pooled = result.groupby("fraction").sum()
    print(pooled.assign(meanPeak=pooled.peakSum / pooled.launches)[["gains", "displaced", "meanPeak"]].round(1))
