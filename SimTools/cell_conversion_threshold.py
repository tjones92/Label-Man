"""How much additional ordinary demand would reach #40 on the existing charts?"""
import numpy as np
import pandas as pd

from cell_career_conversion import ARMS, SEEDS, SIMLOGS, load, read, run_name


def marginal(extra, service, room, market, budget):
    """One title at a time. Preserve existing rounding by differencing allocations."""
    added = np.minimum(extra, room)
    return ((service + added) * np.minimum(1, budget / (market + added))
            - service * np.minimum(1, budget / market))


def required(gap, broad, service, room, market, budget):
    """Minimum proportional lift in broad intent per scored week across seven regions."""
    def sales(lift):
        return marginal(broad * lift[:, None], service, room, market, budget).sum(axis=1)

    # The largest regional room/intent ratio fills every reachable shelf.
    hi = np.divide(room, broad, out=np.zeros_like(broad), where=broad > 0).max(axis=1)
    possible = sales(hi) >= gap
    lo = np.zeros_like(hi)
    for _ in range(48):
        mid = (hi + lo) / 2
        enough = sales(mid) >= gap
        hi, lo = np.where(enough, mid, hi), np.where(enough, lo, mid)
    return np.where(gap <= 0, 0, np.where(possible, hi, np.inf))


def screen(arm, seed):
    s, d, span, chart = load(arm, seed, None, 4)
    s = s[s.full & s.prior.ge(3) & s.z.between(-.35, .36, inclusive="left")].copy()
    market = read(run_name(arm, seed), "market-clearing-weekly",
                  ["week", "regionId", "serviceableSingleIntent", "clearedSingleUnits"])
    keys = ["week", "region"]
    market = market.rename(columns={"regionId": "region"}).set_index(keys)
    # load() filters to the launch cohort. Include all competing titles here,
    # even those opening after the cohort cutoff during its follow-up.
    ledger = read(run_name(arm, seed), "single-demand-stages", keys + ["dieHardCleared"])
    first = ledger.groupby(keys).dieHardCleared.sum().reindex(market.index, fill_value=0)
    market["budget"] = market.clearedSingleUnits - first
    market["pool"] = market.serviceableSingleIntent - first
    data = d[d.recordId.isin(s.index)].join(market, on=keys)
    data["service"] = data.serviceableDemand - data.dieHardCleared
    data["room"] = data.weekStartStock - data.serviceableDemand
    error = data.clearedUnits - data.dieHardCleared - data.service * data.budget / data.pool
    if (data.room.lt(0).any() or data.pool.le(0).any() or data.budget.lt(0).any()
            or error.isna().any() or error.abs().max() > 2):
        raise ValueError(f"Ordinary allocation failed in {arm} {seed}")

    scored = span[span.recordId.isin(s.index) & span.age.le(6)].set_index(["recordId", "age"])
    cutoff = chart[chart.currentPosition.eq(40)].set_index("week").chartPoints
    gap = (scored.week.map(cutoff) - scored.chartPoints) / scored.surveySample
    data = data.set_index(["recordId", "age", "region"])

    def regions(field):
        values = data[field].unstack().reindex(scored.index).to_numpy(dtype=float)
        if values.shape[1] != 7 or not np.isfinite(values).all():
            raise ValueError("Missing region in scored week")
        return values

    if not np.array_equal(regions("clearedUnits").sum(axis=1), scored.unitsThisWeek):
        raise ValueError("Chart sales mismatch")
    inputs = [regions(key) for key in ("fanAnonymousRaw", "service", "room", "pool", "budget")]
    s["scores"] = scored.groupby(level=0).size().reindex(s.index, fill_value=0)
    # Separate stock pressure from rationing. The two relaxed cases are
    # diagnostics for lifts up to 200%, not alternative clearing policies.
    broad, service, room, pool, budget = inputs
    for name, capacity, purse in (("need", room, budget),
                                  ("stockFree", np.maximum(room, 2 * broad), budget),
                                  ("fullFill", room, pool + room)):
        lift = required(gap.to_numpy(), broad, service, capacity, pool, purse)
        scored["lift"] = np.maximum(lift, 1e-12)
        # Keep any Top 40 weeks after week six. Only additional weeks need a lift.
        missing = scored[scored.currentPosition.gt(40)].sort_values("lift").copy()
        missing["order"] = missing.groupby(level=0).cumcount() + 1
        for target in (1, 3):
            needed = target - s.weeks40
            which = missing.order.eq(missing.index.get_level_values(0).map(needed))
            threshold = missing[which].lift.droplevel("age").reindex(s.index)
            s[f"{name}{target}"] = threshold.mask(needed.le(0), 0)
    s["strangerLift"] = s.earlier / s.stranger - 1
    s["knownLift"] = s.familiar / s.known - 1
    s["positive"] = s.z.gt(0)
    s["maxError"] = error.abs().max()
    return s.reset_index()


def summarize(data):
    rows = []
    for label, sub in [("all", data), *data.groupby("positive")]:
        for target in (1, 3):
            need = sub[f"need{target}"]
            eligible = need[need.gt(0)]
            rows.append(dict(positive=label, target=target, existing=need.eq(0).sum(),
                             unscored=need.isna().sum(), stockLimited=np.isinf(eligible).sum(),
                             possible=np.isfinite(eligible).sum(),
                             **{f"plus{pct}": eligible.le(pct / 100).sum()
                                for pct in (10, 25, 50, 100, 200)},
                             fromMiss50=(~sub.hit & need.le(.5)).sum(),
                             stockFree50=sub[f"stockFree{target}"].between(0, .5, inclusive="right").sum(),
                             fullFill50=sub[f"fullFill{target}"].between(0, .5, inclusive="right").sum(),
                             strangerOnly=eligible.le(sub.strangerLift.loc[eligible.index]).sum(),
                             knownOnly=eligible.le(sub.knownLift.loc[eligible.index]).sum()))
    return pd.DataFrame(rows)


if __name__ == "__main__":
    parts = []
    for arm in ARMS:
        for seed in SEEDS:
            print(arm, seed, flush=True)
            parts.append(screen(arm, seed))
    data = pd.concat(parts, ignore_index=True)
    data.to_csv(SIMLOGS / "cell-conversion-thresholds.csv", index=False)
    summary = summarize(data)
    summary.to_csv(SIMLOGS / "cell-conversion-threshold-summary.csv", index=False)
    print(summary.to_string(index=False))
    print(data.groupby("positive")[["strangerLift", "knownLift"]].median())
