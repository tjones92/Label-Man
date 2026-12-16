"""Trace the 260-week Circle and Confirm replays. No new world or RNG state.

RunCellChannelScreen.ps1 -Arms demo -Weeks 260 -TagSuffix '-career5' -Relationships
    -GroupDraws -GroupVariance .25 -Enthusiasm -RequestCutoff -ActAffinity
    -Fandom circle -Replay -Seeds 1001,2002,3003
Repeat with -Fandom confirm. See StationTrackRecordDesign.md for interpretation.
"""
import argparse
from io import StringIO

import numpy as np
import pandas as pd

from cell_response_replay import VALUES
from fame_scorer import SIMLOGS
from fan_attachment_screen import read
from keyed_fit_draws import KINK, national_z, ncdf, normal

KEY = ["recordId", "region"]
SEEDS = (1001, 2002, 3003)
ARMS = ("circle", "confirm")
PROBES = {"evidence": "REGIONAL_FIT_EVIDENCE on", "advance": "CELL_WAVE_ADVANCE on",
          "q3": "QUALITY_RESPONSE womOnce=False purchaseExponent=3.00 qRef=0.68",
          "q2": "QUALITY_RESPONSE womOnce=False purchaseExponent=2.00 qRef=0.68"}
FIT_MEAN = (np.exp(-2.5 * KINK + .5 * 2.5**2) * ncdf(KINK - 2.5)
            + np.exp(-KINK + .5) * (1 - ncdf(KINK - 1)))
STAGES = """age week fitExposureAge fitExposureCause awareBuyers fanAnonymousRaw
    rawDemand serviceableDemand clearedUnits weekStartStock fanLaunchHeads
    fanPurchasedToDate dieHardCleared dieHardIntent intrinsicQualityFactor
    knowsShare soundContinuity""".split()


def read_replay(run, arm, selected, probe):
    cells, groups = StringIO(), StringIO()
    markers = [f"CHART_AUDIT_COMPLETE run={run} weeks=260", f"FANDOM_ARM {arm}",
               "CELL_EXPERIMENT relationships=True groupDraws=True enthusiasm=True requestCutoff=True variance=0.25"]
    if probe:
        markers.append(PROBES[probe])
    found = []
    with (SIMLOGS / f"{run}.log").open(encoding="utf-8") as log:
        for line in log:
            if line.startswith("CELL_REPLAY "):
                cells.write(line[12:])
            elif line.startswith("GROUP_REPLAY "):
                if line[13:].split(",", 1)[0] in selected:
                    groups.write(line[13:])
            elif line.startswith(("FANDOM_ARM ", "CELL_EXPERIMENT ", "CHART_AUDIT_COMPLETE ",
                                  "REGIONAL_FIT_EVIDENCE ", "CELL_WAVE_ADVANCE ", "QUALITY_RESPONSE ")):
                found.append(line.strip())
    if sorted(found) != sorted(markers) or (SIMLOGS / f"{run}-errors.log").stat().st_size:
        raise ValueError(f"Wrong or incomplete run {run}")
    cells.seek(0)
    groups.seek(0)
    columns = KEY + ["genre", "z", "threshold", *VALUES]
    replay = pd.read_csv(cells, names=columns, usecols=KEY + ["z", "threshold", *VALUES[-3:]])
    if (replay.duplicated(KEY).any() or not np.allclose(replay.threshold, KINK)
            or replay.groupby("recordId").z.nunique().ne(1).any()):
        raise ValueError("Expected a fixed national draw and the no-clock kink")
    weights = pd.read_csv(groups, header=None).rename(columns={0: KEY[0], 1: KEY[1]})
    if weights.duplicated(KEY).any():
        raise ValueError("Duplicate group weights")
    return replay.set_index(KEY), weights.set_index(KEY)


def curves(z, recognition, continuity):
    """Relative to the just-connected plateau, before regional taste and exposure.

    The archived no-clock profile has downside 2.5, upside 1, floor .12 and
    log normalizer about -.901. Recover the latter from the profile mean.
    """
    def price(start):
        log = np.maximum(0, z - KINK) + 2.5 * np.minimum(0, z - start)
        return np.maximum(.12 * FIT_MEAN, np.exp(log))

    familiar = recognition * continuity
    known = .25 + .55 * (1 - continuity)
    shift = .90 * familiar / (.10 + familiar)
    start = np.maximum(known, KINK - shift * np.clip(z / .35, 0, 1))
    # Probe moving the beginning of the familiarity ramp down by .20,
    # keeping its upper endpoint and recognition saturation unchanged.
    earlier = np.maximum(known, KINK - shift * np.clip((z + .20) / .55, 0, 1))
    return dict(cold=price(KINK), stranger=price(start), earlier=price(earlier),
                familiar=price(known - .15 * continuity),
                known=price(known), discount=price(known - .25 * continuity))


def matched_curves(seed, opening, groups):
    # GROUP_REPLAY saves total buyer weights, deterministic shifts including
    # affinity, and fan weights. Compare both relationships on the SAME mix.
    x = opening.reindex(groups.index)
    weights, shifts, _ = groups.to_numpy().reshape(len(groups), -1, 3).transpose(2, 0, 1)
    if not np.allclose(weights.sum(axis=1), 1) or np.any(weights < 0):
        raise ValueError("Invalid buyer mix")
    titles, index = np.unique(x.index.get_level_values(0), return_inverse=True)
    shared = np.array([national_z(seed, rid) for rid in titles])
    noise = np.array([[normal(seed, rid, "group-taste", 0x43460600 + 2*i)
                       for i in range(weights.shape[1])] for rid in titles])
    z = x.z.to_numpy()[:, None] + shifts + .5 * noise[index]
    z += (np.sqrt(.35) - np.sqrt(.6)) * shared[index, None]
    if not np.allclose((weights * (z >= KINK)).sum(axis=1), x.connected_both):
        raise ValueError("Reconstructed group draws disagree with live connected weight")
    result = {}
    # Move only the national component, keeping taste, affinity, recognition,
    # continuity and the buyer population identical within each paired contrast.
    for suffix, draw in [("", z), ("Low", z - x.z.to_numpy()[:, None] - .15),
                         ("High", z - x.z.to_numpy()[:, None] + .15)]:
        prices = curves(draw, x.knowsShare.to_numpy()[:, None], x.soundContinuity.to_numpy()[:, None])
        for key, value in prices.items():
            result[key + suffix] = (weights * value).sum(axis=1)
    return pd.DataFrame(result, index=x.index).groupby(level=0).mean()


def quality_ratio(quality, power, baseline=4):
    """Multiplier relative to the recorded curve, preserving the .68 pivot."""
    return (quality / .68)**(power - baseline)


def run_name(arm, seed, probe=None):
    suffix = f"-{probe}" if probe else ""
    return (f"followup-cell-mh067-demo-career5-relationships-groups-enthusiasm-cutoff-v0.25-"
            f"affinity-{arm}{suffix}-replay-requests-{seed}")


def load(arm, seed, probe, exponent):
    run = run_name(arm, seed, probe)
    errors = "inventoryViolationCount allocationViolationCount reconciliationDelta settlementDelta".split()
    market = read(run, "market-clearing-weekly", ["week", "regionId", *errors])
    if (len(market) != 260 * 7 or market.duplicated(["week", "regionId"]).any()
            or not market[errors].eq(0).all().all()):
        raise ValueError(f"Market settlement failed in {run}")
    chart = read(run, "records", "recordId artistId week currentPosition chartPoints surveySample unitsThisWeek".split())
    chart = chart[chart.currentPosition.between(1, 100)]
    live = chart[chart.week.between(1, 260)]
    if len(live) != 26000 or live.duplicated(["week", "currentPosition"]).any():
        raise ValueError(f"Incomplete chart in {run}")
    hits = chart[chart.currentPosition.le(40)].sort_values("week").drop_duplicates("recordId")
    history = hits.groupby("artistId").week.apply(list)
    s = read(run, "single-launch-quality", "singleId week artistId careerState runtimeQuality".split())
    s = s[s.week.between(2, 235)].rename(columns={"singleId": "recordId"}).set_index("recordId")
    if not s.index.is_unique:
        raise ValueError(f"Duplicate release in {run}")
    s["prior"] = [np.searchsorted(history.get(a, []), w) for a, w in zip(s.artistId, s.week)]
    s["arm"], s["seed"] = arm, seed
    s["act"] = str(seed) + "/" + s.artistId
    span = chart[(chart.week - chart.recordId.map(s.week)).between(0, 25)].copy()
    span["age"] = span.week - span.recordId.map(s.week) + 1
    s["peak"] = span.groupby("recordId").currentPosition.min()
    top = span[span.currentPosition.le(40)]
    s["first40"] = top.groupby("recordId").age.min()
    s["weeks40"] = top.groupby("recordId").size().reindex(s.index, fill_value=0)
    s["hit"] = s.weeks40.gt(0)
    s["durable"] = s.weeks40.ge(3)
    s["afterSix"] = s.index.isin(top[top.age.gt(6)].recordId)
    selected = set(s.index[s.prior.ge(3)])
    replay, groups = read_replay(run, arm, selected, probe)
    d = read(run, "single-demand-stages", KEY + STAGES)
    d = d[d.recordId.isin(s.index)].sort_values(KEY + ["age"])
    g = d.groupby(KEY)
    expected = s.runtimeQuality**4 * quality_ratio(s.runtimeQuality, exponent)
    if (not g.cumcount().add(1).eq(d.age).all() or not d.week.eq(d.recordId.map(s.week) + d.age - 1).all()
            or not d.groupby(["recordId", "age"]).size().eq(7).all()
            or not d.groupby("recordId").age.max().reindex(s.index).between(4, 6).all()
            or not np.allclose(d.intrinsicQualityFactor, d.recordId.map(expected), atol=3e-6)
            or d.clearedUnits.gt(d.weekStartStock).any() or d.dieHardCleared.gt(d.clearedUnits).any()
            or d.fanPurchasedToDate.gt(d.fanLaunchHeads + .1).any()):
        raise ValueError(f"Incomplete or inconsistent settlement in {run}")
    d["exposed"] = d.fitExposureAge.le(d.age)
    opening = d[d.age.eq(1)].set_index(KEY).join(replay, validate="1:1")
    if (opening.z.isna().any() or len(groups) != 7 * len(selected)
            or not np.allclose(opening[opening.exposed].conversion_both, opening[opening.exposed].listener_both)
            or (opening.conversion_both > opening.listener_both + 1e-7).any()):
        raise ValueError("Purchase and uncapped hearing mismatch")
    s["z"] = opening.groupby(level=0).z.first()
    s["regions"] = opening.groupby(level=0).exposed.sum()
    s["held"] = 7 - s.regions
    s["full"] = s.held.eq(0)
    s["fit"] = opening.groupby(level=0).conversion_both.mean()
    s["uncapped"] = opening.groupby(level=0).listener_both.mean()
    s["recognition"] = opening.groupby(level=0).knowsShare.mean()
    s["fans"] = opening.groupby(level=0).fanLaunchHeads.sum()
    s["capDelta"] = (opening.fanAnonymousRaw * (opening.listener_both / opening.conversion_both - 1)).groupby(level=0).sum()
    s = s.join(matched_curves(seed, opening, groups))
    # Exposure is scheduled after settlement. Count only arrivals actually seen.
    arrivals = d[d.exposed & d.fitExposureAge.gt(1)].drop_duplicates(KEY)
    requests = arrivals.fitExposureCause.isin(["station-requests", "neighbour-requests"])
    s["spread"] = arrivals.groupby("recordId").size().reindex(s.index, fill_value=0)
    s["requests"] = arrivals[requests].groupby("recordId").size().reindex(s.index, fill_value=0)
    if s.spread.gt(s.held).any() or (probe != "evidence" and (s.z.le(0) & s.spread.ne(s.requests)).any()):
        raise ValueError("Unexpected spread below gate or outside held regions")
    return s, d, span, chart


def retime(priority, room, earlier):
    """Move half of weeks 5/6 earlier or weeks 4/5 later, within each region.

    An earlier purchase must fit in that week's unused stock. Later purchases
    bring the saved stock with them. Keep the six-week total exactly constant.
    """
    moved = np.zeros_like(priority)
    if earlier:
        moved[:, :-1] = np.minimum(priority[:, 1:] // 2, room[:, :-1])
        delta = moved - np.roll(moved, 1, axis=1)
    else:
        moved[:, 1:] = priority[:, :-1] // 2
        delta = moved - np.roll(moved, -1, axis=1)
    if (delta.sum(axis=1).any() or (delta + priority < 0).any()
            or (delta.cumsum(axis=1) > room).any()):
        raise ValueError("Invalid transfer of priority units")
    return delta


def timing(d, span, chart):
    # Late priority is entirely wave. Earlier weeks also include collectors.
    # Do not invent points for weeks off chart or demand for retired singles.
    tail = d[d.age.between(4, 6)].copy()
    tail = tail[tail.groupby(KEY).age.transform("size").eq(3)].sort_values(KEY + ["age"])
    priority = tail.dieHardCleared.to_numpy().reshape(-1, 3)
    room = (tail.weekStartStock - tail.clearedUnits).to_numpy().reshape(-1, 3)
    tail["early"] = retime(priority, room, True).ravel()
    tail["late"] = retime(priority, room, False).ravel()
    totals = tail.groupby(["recordId", "age"])[["early", "late", "clearedUnits", "dieHardCleared"]].sum()
    scored = span[span.age.between(4, 6)].set_index(["recordId", "age"])
    week = totals.join(scored, validate="1:1")
    cutoff = chart[chart.currentPosition.eq(40)].set_index("week").chartPoints
    observed = week.week.notna()
    if not week.loc[observed, "clearedUnits"].eq(week.loc[observed, "unitsThisWeek"]).all():
        raise ValueError("Chart units differ from settlement")
    result = week.dieHardCleared.unstack().add_prefix("priority")
    result["scored"] = observed.groupby(level=0).sum()
    for arm in ("early", "late"):
        points = week.chartPoints + week.surveySample * week[arm]
        # Keep the observed rank if no copies moved, including ties.
        above = points.ge(week.week.map(cutoff)).where(week[arm].ne(0), week.currentPosition.le(40))
        result[arm + "40"] = above.groupby(level=0).sum()
    result["base40"] = week.currentPosition.le(40).groupby(level=0).sum()
    return result


def trace(arm, seed, probe=None):
    exponent = {"q2": 2, "q3": 3}.get(probe, 4)
    s, d, span, chart = load(arm, seed, probe, exponent)
    s["probe"] = probe or "control"
    # Ages 1-4 exist even for titles withdrawn before week six.
    start = d[d.age.le(4)]
    sums = start.groupby("recordId")[["fanAnonymousRaw", "awareBuyers", "rawDemand",
                                       "serviceableDemand", "clearedUnits", "dieHardCleared"]].sum()
    s["per1000"] = 1000 * sums.fanAnonymousRaw / sums.awareBuyers
    s["ordinaryFill"] = ((sums.clearedUnits - sums.dieHardCleared)
                         / (sums.serviceableDemand - sums.dieHardCleared).replace(0, np.nan))
    s["broad"] = sums.fanAnonymousRaw
    s["raw"] = sums.rawDemand
    for power in (2, 3, 4):
        # QualityResponseProbe scales only broad conversion in this screen.
        # Leave audience, radio, feedback and all attached intent frozen.
        ratio = quality_ratio(s.runtimeQuality, power, exponent)
        s[f"q{power}Delta"] = s.broad * (ratio - 1)
        s[f"q{power}Pct"] = 100 * s[f"q{power}Delta"] / s.raw
    s = s.join(timing(d, span, chart))
    s["ordinary"] = s.z.between(-.35, .36, inclusive="left")
    s["positive"] = s.z.gt(0)
    return s.reset_index()


def match_acts(national):
    """One opposite-sign pair per act within a world. Select without chart outcomes."""
    keys = ["arm", "act"]  # act includes the seed
    metrics = "recordId week runtimeQuality fans fit per1000 ordinaryFill priority4 hit durable".split()
    low = national.loc[~national.positive, keys + metrics]
    high = national.loc[national.positive, keys + metrics]
    pairs = low.merge(high, on=keys, suffixes=("Low", "High"))
    pairs["qualityGap"] = (pairs.runtimeQualityHigh - pairs.runtimeQualityLow).abs()
    pairs["weekGap"] = (pairs.weekHigh - pairs.weekLow).abs()
    return pairs.sort_values(["qualityGap", "weekGap", "recordIdLow", "recordIdHigh"]).drop_duplicates(keys)


def report(data, prefix):
    mature = data[data.prior.ge(3)].copy()
    ordinary = mature[mature.ordinary].copy()
    national = ordinary[ordinary.full].copy()
    for key in ["cold", "stranger", "known", "earlier", "discount"]:
        national[key + "Gap"] = 100 * (national[key + "High"] / national[key + "Low"] - 1)
    national["earlierPct"] = 100 * (national.earlier / national.stranger - 1)
    national["discountPct"] = 100 * (national.discount / national.known - 1)

    def table(name, rows):
        rows.to_csv(f"{prefix}-{name}.csv")
        print(name, rows.round(3).to_string(), sep="\n")

    def gate(frame, keys):
        return frame.groupby(keys).agg(n=("hit", "size"), acts=("act", "nunique"), hits=("hit", "sum"),
            durable=("durable", "sum"), held=("held", "sum"), opened=("spread", "sum"),
            requests=("requests", "sum"), capDelta=("capDelta", "median"), fit=("fit", "median"),
            q=("runtimeQuality", "median"), per1000=("per1000", "median"), fill=("ordinaryFill", "median"))

    table("exposure", gate(ordinary, ["arm", "full", "positive"]))
    table("national", gate(national, ["positive"]))
    pairs = match_acts(national)
    pairs.to_csv(f"{prefix}-pairs.csv", index=False)
    comparisons = []
    for limit in (1, .05, .025):
        sample = pairs[pairs.qualityGap.le(limit)]
        for metric in "runtimeQuality fans fit per1000 ordinaryFill priority4 hit durable".split():
            low, high = sample[metric + "Low"], sample[metric + "High"]
            comparisons.append(dict(maxGap=limit, metric=metric, pairs=len(sample),
                                    lowMean=low.mean(), highMean=high.mean(),
                                    higher=(high > low).sum(), lower=(high < low).sum()))
    table("within-act", pd.DataFrame(comparisons).set_index(["maxGap", "metric"]))
    table("all-near", gate(data[data.z.abs().le(.1)], ["arm", "positive"]))
    table("near", gate(mature[mature.z.abs().le(.1)], ["arm", "full", "positive"]))
    table("seeds", gate(national, ["arm", "seed", "positive"]))
    metrics = "cold stranger known earlierPct discountPct coldGap strangerGap knownGap earlierGap discountGap".split()
    curves_by_arm = national.groupby(["arm", "positive"])[metrics].median()
    curves_by_arm.loc[("pooled", "both"), :] = national[metrics].median()
    table("curves", curves_by_arm)
    table("pivot", national.groupby(national.runtimeQuality.ge(.68).rename("aboveOrAtPivot")).agg(
        n=("hit", "size"), q3=("q3Delta", "median"), q2=("q2Delta", "median"),
        rawPct3=("q3Pct", "median"), rawPct2=("q2Pct", "median")))
    national["quality"] = pd.cut(national.runtimeQuality, [0, .68, .75, 1], right=False,
                                 labels=["under .68", ".68-.75", ".75+"])
    table("quality", national.groupby(["arm", "quality", "positive"], observed=True).agg(
        n=("hit", "size"), hits=("hit", "sum"), q=("runtimeQuality", "median"), fit=("fit", "median"),
        broad=("broad", "median"), q3=("q3Delta", "median"), q2=("q2Delta", "median"),
        rawPct3=("q3Pct", "median"), rawPct2=("q2Pct", "median")))
    wave = ordinary[ordinary.scored.notna()].copy()
    wave["observed"] = wave.scored.gt(0)
    for shift in ("early", "late"):
        delta = wave[shift + "40"] - wave.base40
        wave[shift + "Gain"] = delta.clip(lower=0)
        wave[shift + "Loss"] = -delta.clip(upper=0)
        wave[shift + "New"] = ~wave.hit & delta.gt(0)
        wave[shift + "Lost"] = wave.hit & (wave.weeks40 + delta).eq(0)
        wave[shift + "Once"] = ~wave.hit & delta.eq(1)
        wave[shift + "Durable"] = (wave.weeks40 + delta).ge(3)
    group = wave.groupby(["arm", "full", "positive"])
    timing_counts = group.agg(n=("hit", "size"), hits=("hit", "sum"), afterSix=("afterSix", "sum"),
                              scored=("scored", "sum"), base40=("base40", "sum"))
    changes = [x + y for x in ("early", "late") for y in ("Gain", "Loss", "New", "Lost", "Once", "Durable")]
    table("timing", timing_counts.join(group[["priority4", "priority5", "priority6"]].median())
          .join(group[changes].sum()))
    table("duration", wave.groupby("arm")[["observed", "hit", "durable", "afterSix", *changes]].sum())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--seeds", nargs="+", type=int, choices=SEEDS, default=SEEDS)
    parser.add_argument("--arms", nargs="+", choices=ARMS, default=ARMS)
    parser.add_argument("--probe", choices=PROBES)
    args = parser.parse_args()
    if len(set(args.seeds)) != len(args.seeds) or len(set(args.arms)) != len(args.arms):
        parser.error("Duplicate seed or arm")
    prefix = SIMLOGS / ("cell-conversion-" + "-".join(args.arms) + "-" + "-".join(map(str, args.seeds)))
    if args.probe:
        prefix = prefix.with_name(prefix.name + "-" + args.probe)
    parts = []
    for arm in args.arms:
        for seed in args.seeds:
            print(arm, seed, flush=True)
            parts.append(trace(arm, seed, args.probe))
    data = pd.concat(parts, ignore_index=True)
    data.to_csv(f"{prefix}-launches.csv.gz", index=False)
    report(data, prefix)
