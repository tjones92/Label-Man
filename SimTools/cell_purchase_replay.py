"""Reprice the archived 105-week affinity controls using --cell-fandom=audit.

Use RunCellChannelScreen.ps1 with the affinity settings and -Fandom audit.
The audit learns commitment without spending it. Check the control before
combining the shadow prices with the original sales, inventory and chart.
"""
from io import StringIO
import argparse
import filecmp

import numpy as np
import pandas as pd

from cell_recognition_path import SEEDS, SIMLOGS, launches, read, run_name
from keyed_fit_draws import KINK

KEY = ["recordId", "region", "age"]
PRICES = ["cold", "actual", "wider", "mild", "strong", "everyone"]
FIELDS = """week weekStartStock serviceableDemand clearedUnits rawDemand fanAnonymousRaw
fanRaw likeRaw dieHardIntent dieHardCleared fanLaunchHeads fanPurchasedToDate
soundContinuity knowsShare potentialAudience fitExposureAge afterContactAwareness""".split()


def shadow(seed):
    control, audit = run_name(seed), run_name(seed, "audit")
    log = (SIMLOGS / f"{audit}.log").read_text(encoding="utf8")
    if (f"CHART_AUDIT_COMPLETE run={audit} weeks=105" not in log or "FANDOM_ARM audit" not in log
            or (SIMLOGS / f"{audit}-errors.log").stat().st_size):
        raise ValueError(f"Unfinished or failed audit {audit}")
    for table in ("records", "single-demand-stages", "cell-knows-launch", "single-launch-quality",
                  "market-clearing-weekly"):
        paths = [SIMLOGS / f"{name}-{table}.csv.gz" for name in (control, audit)]
        if not filecmp.cmp(*paths, shallow=False):
            raise ValueError(f"Changed control {seed} {table}")

    def rows(prefix, fields):
        lines = (line[len(prefix):] for line in log.splitlines() if line.startswith(prefix))
        return pd.read_csv(StringIO("\n".join(lines)), names=fields)

    price = rows("FANDOM_PRICE ", KEY + ["commitment", *PRICES])
    supply = rows("FANDOM_SUPPLY ", KEY + ["jitter", "shelf"])
    pairs = rows("FAME_PAIR ", ["recordId", "region", "genre", "z", "plain", "styled", "live", "shift", "fan"])
    return price, supply, pairs


def inputs(seed, price, supply, pairs):
    run = run_name(seed)
    d = read(run, "single-demand-stages", KEY + FIELDS)
    d = d[d.week.gt(d.age)].copy()
    d = d.merge(price, how="left", on=KEY, validate="1:1").merge(supply, how="left", on=KEY, validate="1:1")
    if (d.actual.isna() & (d.knowsShare.gt(0) | d.fanLaunchHeads.gt(0))).any():
        raise ValueError("Missing prices")
    live = d.actual.notna()
    if (not np.isfinite(d.loc[live, PRICES + ["commitment", "jitter", "shelf"]]).all().all()
            or not d.loc[live, "commitment"].between(0, 1).all()
            or (d.loc[live, PRICES] < 0).any().any()
            or (d.actual.eq(0) & d.fanAnonymousRaw.gt(0)).any()):
        raise ValueError("Invalid prices or commitment")
    opening = d[live & d.age.eq(1)].merge(pairs, on=KEY[:2], how="left", validate="1:1")
    if not np.allclose(opening.actual, opening.live, rtol=1e-6, atol=1e-8):
        raise ValueError("Original paired broad fit not reproduced")
    d[PRICES] = d[PRICES].fillna(1)
    d["commitment"] = d.commitment.fillna(0)
    d["jitter"] = d.jitter.fillna(1)
    d["shelf"] = d.shelf.fillna(d.weekStartStock)
    # Only weeks one to six have per-title telemetry. Keep all older titles
    # in the regional totals as a single block of ordinary demand.
    m = read(run, "market-clearing-weekly",
             ["week", "regionId", "serviceableSingleIntent", "clearedSingleUnits"])
    m = m.rename(columns={"regionId": "region"}).set_index(["week", "region"])
    totals = d.groupby(["week", "region"])[["serviceableDemand", "dieHardCleared", "clearedUnits"]].sum()
    m = m.join(totals.fillna(0)).fillna(0)
    m["rest"] = m.serviceableSingleIntent - m.serviceableDemand
    m["restUnits"] = m.clearedSingleUnits - m.clearedUnits
    m["rate"] = (m.clearedSingleUnits - m.dieHardCleared) / (m.serviceableSingleIntent - m.dieHardCleared)
    if not m.restUnits.between(0, m.rest).all() or not m.rate.between(0, 1).all():
        raise ValueError("Inconsistent market totals")
    d = d.join(m.rate, on=["week", "region"])
    d["rounding"] = d.clearedUnits - d.dieHardCleared - d.rate * (d.serviceableDemand - d.dieHardCleared)
    error = d.rounding.abs()
    print(seed, "ordinary allocation mean/max absolute unit error", error.mean(), error.max())
    # Local settlement and spillover each use integer largest remainders.
    if error.isna().any() or error.max() > 2:
        raise ValueError("Check proportional market assumption")
    d = d.sort_values(["week", "region", "recordId"]).reset_index(drop=True)
    groups = d.groupby(KEY[:2])
    if not groups.cumcount().add(1).eq(d.age).all():
        raise ValueError("Missing settlement history")
    d["bought"] = groups.fanPurchasedToDate.shift(fill_value=0)
    d["item"] = groups.ngroup()
    # In the control the week-two priority schedule is .35 * fan response.
    # Recover the frozen response for the priority experiment at all later ages.
    second = d[d.age.eq(2)].set_index("item")
    response = 3 * second.dieHardIntent / (.2 * .35 * second.fanLaunchHeads.where(second.fanLaunchHeads.gt(0))
                                           * (.5 + .5 * second.soundContinuity))
    d["response"] = d["item"].map(response.clip(0, 1)).fillna(0)
    artist = read(run, "single-launch-quality", ["artistId", "singleId"]).set_index("singleId").artistId
    # A few non-slate inventory rows have no recorded launch artist.
    act = d.recordId.map(artist).fillna(d.recordId)
    overlap = d.recordId.groupby([d.week, act, d.age.le(3)]).transform("nunique")
    d["attention"] = (1 / overlap).where(d.age.le(3), 1)
    if not np.isfinite(d[FIELDS + ["attention", "response"]]).all().all():
        raise ValueError("Non-finite retail inputs")
    return d, m


def priced(raw, stock, shelf, jitter):
    limit = np.minimum(stock, shelf)
    return np.minimum(limit, np.rint(np.minimum(raw, limit) * jitter))


# Doses are extra purchase probabilities for the committed fraction of fans.
# They are sensitivities, not fitted estimates. No eligibility by chart history.
EVEN = np.ones(6) / 6
FRONT = np.array([.5, .3, .2, 0., 0., 0.])
RUSH = np.array([0, .5, .25, .125, .0625, .03125])
ARMS = {arm: (arm, 0., EVEN, False) for arm in PRICES}
ARMS.update(earned10=("actual", .10, EVEN, True), earned25=("actual", .25, EVEN, True),
            ordinary25=("actual", .25, EVEN, False), early25=("actual", .25, FRONT, True),
            combined=("strong", .25, EVEN, True), rush=("actual", .80, RUSH, True),
            rushHalf=("actual", .40, RUSH, True), wave=("actual", .80, EVEN, True),
            slow=("actual", .80, EVEN, True), relay=("actual", .80, EVEN, True))


def settle(d, markets, arm):
    curve, dose, schedule, priority = ARMS[arm]
    x = {col: d[col].to_numpy() for col in d}
    regions = markets.index.levels[1]
    loc = regions.get_indexer(d.region)
    if (loc < 0).any():
        raise ValueError("Unknown region")
    n = d.item.max() + 1
    inventory_delta, fan_total, converted = np.zeros(n), np.zeros(n), np.zeros(n)
    last_primary = np.zeros(n)
    broad = x["fanAnonymousRaw"] * (d[curve] / d.actual.where(d.actual.gt(0))).fillna(1).to_numpy()
    available = np.maximum(0, x["fanLaunchHeads"] - x["bought"])
    reserved = 3 * x["dieHardIntent"] / (.5 + .5 * x["soundContinuity"])
    ordinary = np.maximum(0, available - reserved)
    prob = np.divide(x["fanRaw"], ordinary, out=np.zeros(len(d)), where=ordinary > 0)
    extra = dose * x["fanLaunchHeads"] * x["commitment"] * schedule[x["age"] - 1]
    extra *= .5 + .5 * x["soundContinuity"]
    if schedule is RUSH:
        extra *= x["response"] * x["attention"]
    original = priced(x["rawDemand"], x["weekStartStock"], x["shelf"], x["jitter"])
    output = np.zeros((len(d), 5))
    older, unused = [], []
    for week, ix in d.groupby("week", sort=False).indices.items():
        m = markets.loc[week].reindex(regions)
        r, i = loc[ix], x["item"][ix]
        def total(values):
            return np.bincount(r, weights=values, minlength=len(regions))

        # Same deliveries and withdrawals. Subtract any copies already sold.
        stock = np.maximum(0, x["weekStartStock"][ix] + inventory_delta[i])
        shelf = x["shelf"][ix]
        remaining = np.maximum(0, x["fanLaunchHeads"][ix] - fan_total[i])
        pool = np.maximum(0, remaining - reserved[ix])
        if arm in ("wave", "slow", "relay"):
            size = (dose * x["fanLaunchHeads"][ix] * x["commitment"][ix] * x["response"][ix]
                    * (.5 + .5 * x["soundContinuity"][ix]))
            share = np.divide(converted[i], size, out=np.zeros(len(ix)), where=size > 0)
            imitation = 2 if arm == "slow" else 3.5
            chance = -np.expm1(-(.10 * x["afterContactAwareness"][ix] + imitation * share))
            seekers = np.maximum(0, size - converted[i]) * chance * x["attention"][ix]
            add = np.where(x["age"][ix] >= 2, np.minimum(pool, seekers), 0)
            if arm == "relay":
                primary = add
                friends = (.5 * last_primary[i] * (1 - x["commitment"][ix]) * x["response"][ix]
                           * (.5 + .5 * x["soundContinuity"][ix]) * x["attention"][ix])
                add = np.minimum(pool, primary + friends)
        else:
            add = np.minimum(pool, extra[ix])
        # A fan seeking a copy cannot also try as an ordinary customer this week.
        fans = (pool - add) * prob[ix] + (0 if priority else add)
        request = x["dieHardIntent"][ix] + (add if priority else 0)
        raw = (x["rawDemand"][ix] + (broad[ix] - x["fanAnonymousRaw"][ix])
               + (fans - x["fanRaw"][ix]) + (add if priority else 0))
        # Preserve the control's post-jitter media adjustment in units.
        service = x["serviceableDemand"][ix] + priced(raw, stock, shelf, x["jitter"][ix]) - original[ix]
        service = np.clip(service, 0, np.minimum(stock, shelf))
        first = np.minimum(service, np.floor(request))
        # The printed intent occasionally rounds up across an integer boundary.
        first = np.where((request == x["dieHardIntent"][ix]) & (x["dieHardCleared"][ix] <
                         x["serviceableDemand"][ix]), np.minimum(service, x["dieHardCleared"][ix]), first)
        rest = m.rest.to_numpy()
        budget = m.clearedSingleUnits.to_numpy()
        rate = np.minimum(1, (budget - total(first)) / (rest + total(service - first)))
        if np.any(rate < 0):
            raise ValueError("Exhausted purse")
        # Keep the observed sub-unit rounding residual. Older titles absorb
        # fractional rounding after clipping, as well as their share of crowd-out.
        sold = first + np.clip(rate[r] * (service - first) + x["rounding"][ix], 0, service - first)
        sold = np.where(rate[r] == 1, service, sold)
        older_units = np.minimum(rest, budget - total(sold))
        if np.any(older_units < 0):
            raise ValueError("Invalid residual allocation")
        older.append((older_units - m.restUnits.to_numpy()).sum())
        unused.append((budget - total(sold) - older_units).sum())
        general = broad[ix] + fans + x["likeRaw"][ix]
        fill = np.divide(sold - first, general, out=np.zeros(len(ix)), where=general > 0)
        returning = first + fans * np.minimum(1, fill)
        if arm in ("wave", "slow", "relay"):
            regulars = primary if arm == "relay" else add
            last_primary[i] = first * np.divide(regulars, request, out=np.zeros(len(ix)), where=request > 0)
            converted[i] += last_primary[i]
        if np.any(returning > remaining + .01) or np.any(sold > stock + 1e-6):
            raise ValueError("Duplicate buyer or stock overrun")
        fan_total[i] += returning
        change = sold - x["clearedUnits"][ix]
        inventory_delta[i] = stock - x["weekStartStock"][ix] - change
        output[ix] = np.column_stack((sold, first, returning, service, add))
    result = pd.DataFrame(output, columns=["units", "priority", "returning", "service", "additional"])
    result["broad"] = broad
    result["delta"] = result.units - d.clearedUnits
    if not np.isfinite(output).all() or abs(result.delta.sum() + sum(older) + sum(unused)) > 1e-4:
        raise ValueError("Lost market units")
    return result, dict(older=sum(older), unused=sum(unused))


def cohort(seed, d, pairs):
    pool, chart = launches(seed)
    pool["z"] = pairs.groupby("recordId").z.first()
    if pool.z.isna().any():
        raise ValueError("Missing national draw")
    launch = d[d.age.eq(1)].copy()
    launch["committed"] = launch.fanLaunchHeads * launch.commitment
    launch["recognized"] = launch.potentialAudience * launch.knowsShare
    by_title = launch.groupby("recordId")
    pool["fans"] = by_title.fanLaunchHeads.sum()
    pool["share"] = by_title.committed.sum() / pool.fans.where(pool.fans.gt(0))
    pool["recognition"] = by_title.recognized.sum() / by_title.potentialAudience.sum()
    pool["opening"] = by_title.clearedUnits.sum()
    pool["sales"] = d.groupby("recordId").clearedUnits.sum()
    pool["fanSales"] = d.groupby("item").tail(1).groupby("recordId").fanPurchasedToDate.sum()
    pool["prioritized"] = d.groupby("recordId").dieHardCleared.sum()
    by_title = d.groupby("recordId")
    pool["intent"] = by_title.fanAnonymousRaw.sum()
    pool["serviceable"] = by_title.serviceableDemand.sum()
    pool["weeks"] = by_title.age.max()
    pool["exposed"] = (d.age >= d.fitExposureAge).groupby(d.recordId).mean()
    pool["stockBound"] = (d.rawDemand >= d.weekStartStock).groupby(d.recordId).mean()
    span = chart[(chart.week - chart.recordId.map(pool.week)).between(0, 25)].copy()
    pool["peak"] = span.groupby("recordId").currentPosition.min()
    pool["hit"] = pool.peak.le(40)
    pool["top10"] = pool.peak.le(10)
    span["age"] = span.week - span.recordId.map(pool.week) + 1
    # Chart points are only observed on the chart. Hold the survey multiplier,
    # airplay and each weekly threshold fixed. No score is invented for absences.
    for rank in (10, 40):
        span[f"cut{rank}"] = span.week.map(chart[chart.currentPosition.eq(rank)].set_index("week").chartPoints)
    span = span[span.age.le(6)].copy()
    span["gap"] = (span.cut40 - span.chartPoints) / span.surveySample
    span = span.set_index(["recordId", "age"])
    weekly = d.groupby(["recordId", "age"])
    span["stock"] = weekly.weekStartStock.sum()
    if not span.unitsThisWeek.eq(weekly.clearedUnits.sum().reindex(span.index)).all():
        raise ValueError("Chart units do not reconcile")
    pool["gap"] = span.groupby(level=0).gap.min()
    pool["stockRoom"] = (span.stock - span.unitsThisWeek - span.gap).groupby(level=0).max()
    pool["fourth"] = d[d.age.eq(4)].groupby("recordId").clearedUnits.sum()
    pool["baseRatio"] = (span.chartPoints / span.cut40).groupby(level=0).max()
    pool["baseRatio10"] = (span.chartPoints / span.cut10).groupby(level=0).max()
    return pool, span


def score(seed, pool, span, d, markets, arm):
    result, market = settle(d, markets, arm)
    if arm == "actual":
        if (result.delta.abs().max() > 1 or
                (result.returning.groupby(d.item).cumsum() - d.fanPurchasedToDate).abs().max() > 1):
            raise ValueError("Control sales or unique buyers failed to replay within one unit")
    result["recordId"] = d.recordId
    result["age"] = d.age
    result["gross"] = result.delta.clip(lower=0)
    result["lost"] = result.delta.clip(upper=0)
    market.update(seed=seed, arm=arm, gained=result.gross.sum(), displaced=-result.lost.sum())
    summary = result.groupby("recordId").sum(numeric_only=True).drop(columns="age")
    weekly = result.groupby(["recordId", "age"]).delta.sum()
    summary["launchDelta"] = weekly.xs(1, level=1)
    summary["fourthDelta"] = weekly.xs(4, level=1)
    for age in (2, 3, 5, 6):
        summary[f"delta{age}"] = weekly.xs(age, level=1)
    summary["arm"] = arm
    prices = span.chartPoints + span.surveySample * weekly.reindex(span.index)
    for rank in (10, 40):
        summary[f"ratio{rank}"] = (prices / span[f"cut{rank}"]).groupby(level=0).max()
    out = pool.join(summary)
    out["intentPct"] = 100 * (out.broad / out.intent.where(out.intent.gt(0)) - 1)
    out["unitsPct"] = 100 * out.delta / out.sales.where(out.sales.gt(0))
    out["fanDelta"] = out.returning - out.fanSales
    out["intentDelta"] = out.broad - out.intent
    out["serviceDelta"] = out.service - out.serviceable
    out["priorityDelta"] = out.priority - out.prioritized
    out["retention"] = (out.fourth + out.fourthDelta) / (out.opening + out.launchDelta).replace(0, np.nan)
    # A suppressed title can already outscore a published cutoff.
    out["cross40"] = ~out.hit & out.baseRatio.lt(1) & out.ratio40.ge(1)
    out["cross10"] = ~out.top10 & out.baseRatio10.lt(1) & out.ratio10.ge(1)
    if arm == "actual" and (out.cross40.any() or out.cross10.any()):
        raise ValueError("Baseline produced a new crossing")
    return out, market


def replay(seed):
    price, supply, pairs = shadow(seed)
    d, markets = inputs(seed, price, supply, pairs)
    pool, span = cohort(seed, d, pairs)
    parts, totals = [], []
    for arm in ARMS:
        out, market = score(seed, pool, span, d, markets, arm)
        parts.append(out)
        totals.append(market)
    return pd.concat(parts).reset_index(), pd.DataFrame(totals)


def summarize(data):
    ordinary = data.z.between(-.35, .36, inclusive="left")
    mature = data.prior.ge(3)
    early = data.week.le(79)
    below = ~data.hit
    scopes = {
        "all": early, "new": early & data.careerState.eq("NewSigning"),
        "one": early & data.prior.eq(1), "two": early & data.prior.eq(2),
        "three": early & data.prior.eq(3), "fourPlus": early & data.prior.ge(4),
        "mature": early & mature, "matureMiss": early & mature & below,
        "matureOrdinary": early & mature & ordinary,
        "matureWeak": early & mature & data.z.lt(-.35),
        "matureUpper": early & mature & data.z.between(.36, KINK, inclusive="left"),
        "matureConnected": early & mature & data.z.ge(KINK),
        "fourPlusMiss": early & data.prior.ge(4) & below,
        "lateOrdinary": ~early & mature & ordinary,
    }
    medians = ("share recognition fans fanSales sales opening fourth gap baseRatio exposed stockBound "
               "additional intentPct intentDelta serviceDelta priorityDelta fanDelta launchDelta fourthDelta "
               "retention unitsPct delta ratio40").split()
    summaries = {}
    for name, mask in scopes.items():
        g = data[mask].groupby("arm")
        summaries[name] = g[medians].median().join(g.agg(
            n=("act", "size"), acts=("act", "nunique"), hits=("hit", "sum"), charted=("gap", "count"),
            cross40=("cross40", "sum"), cross10=("cross10", "sum"), net=("delta", "sum"),
            gains=("gross", "sum"), losses=("lost", "sum")))
        if name in ("matureOrdinary", "fourPlusMiss", "lateOrdinary"):
            print(name, summaries[name][["n", "intentPct", "intentDelta", "serviceDelta", "delta", "unitsPct",
                  "fanDelta", "retention", "cross40", "cross10"]].round(3).to_string(), sep="\n")
    return pd.concat(summaries, names=["scope", "arm"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--seeds", nargs="+", type=int, choices=SEEDS, default=SEEDS)
    args = parser.parse_args()
    if len(set(args.seeds)) != len(args.seeds):
        parser.error("Duplicate seed")
    prefix = SIMLOGS / "cell-purchase"
    for seed in args.seeds:
        data, market = replay(seed)
        data.to_csv(f"{prefix}-{seed}.csv.gz", index=False)
        market.to_csv(f"{prefix}-market-{seed}.csv", index=False)
    if set(args.seeds) == set(SEEDS):
        data = pd.concat(pd.read_csv(f"{prefix}-{s}.csv.gz") for s in SEEDS)
        summarize(data).to_csv(f"{prefix}-summary.csv")
