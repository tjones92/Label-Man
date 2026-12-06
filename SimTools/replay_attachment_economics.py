"""Reprice archived F3 purchase intent on the same titles and regional weeks. No world tick."""
from math import sqrt

import numpy as np
import pandas as pd

import keyed_fit_draws as fit
from fan_attachment_screen import cover_counts, read, score, star_counts


ORIGINAL = "f3-f4-audit-fixes-v2-attachment"
FLAT = "f3-stranger-familiarity-v1-attachment"
SMOOTH = "f3-stranger-smooth-cap-v1-attachment"
KEY = ["recordId", "region", "age"]
COLUMNS = KEY + [
    "week", "potentialAudience", "knowsShare", "likeLaunchHeads", "fanLaunchHeads",
    "fitExposureAge", "soundContinuity", "fanAnonymousRaw", "fanRaw", "likeRaw",
    "dieHardIntent", "likePurchasedToDate", "fanPurchasedToDate", "clearedUnits",
]


def named_draw(seed, record, song):
    return (sqrt(.2) * fit.normal(seed, song, "song", 0x43460300)
            + sqrt(.2) * fit.normal(seed, record, "performance", 0x43460400)
            + sqrt(.6) * fit.national_z(seed, record))


def fixed_inputs(run, seed, records=None, through_week=None):
    data = read(run, "single-demand-stages", COLUMNS)
    data = data[data.week.le(through_week) if through_week is not None else data.recordId.isin(records)].copy()
    data = data.sort_values(KEY)
    if data.duplicated(KEY).any():
        raise ValueError("Duplicate regional demand snapshot")
    material = read(run, "song-material", ["recordId", "songId"]).set_index("recordId")
    draws = {rid: named_draw(seed, rid, material.at[rid, "songId"]) for rid in data.recordId.unique()}
    data["z"] = data.recordId.map(draws)
    groups = data.groupby(["recordId", "region"])
    if not groups.age.diff().fillna(data.age).eq(1).all():
        raise ValueError("Missing prior settlement for a regional purchase cohort")
    # Purchased-to-date includes this week's settlement. The launch audience is frozen.
    data["ordinaryHeads"] = (data.fanLaunchHeads - groups.fanPurchasedToDate.shift().fillna(0)
                             - 3 * data.dieHardIntent / (.5 + .5 * data.soundContinuity)).clip(lower=0)
    data["likeHeads"] = (data.likeLaunchHeads - groups.likePurchasedToDate.shift().fillna(0)).clip(lower=0)
    knows = data.knowsShare * groups.potentialAudience.transform("first")
    data["broadShare"] = (1 - (data.likeLaunchHeads + data.fanLaunchHeads) / data.potentialAudience).clip(0, 1)
    data["knowsOnly"] = ((knows - data.likeLaunchHeads - data.fanLaunchHeads)
                         / data.potentialAudience).clip(0, data.broadShare)
    return data


def broad_fit(data, width, slope, half_saturation):
    """Regional scale cancels when repricing the same observation."""
    z = data.z
    k = fit.KINK
    recognized_start = np.minimum(k, .25 + .55 * (1 - data.soundContinuity))
    familiarity = data.knowsShare * data.soundContinuity
    shift = width * familiarity
    if half_saturation is not None:
        shift /= half_saturation + familiarity
    shift *= (z / .35).clip(0, 1)
    start = np.maximum(recognized_start, k - shift)

    def factor(below):
        log = np.where(z < k, below, z - k) - fit.LOG_NORM
        log = np.maximum(np.log(fit.FLOOR), log)
        return np.exp(np.where(data.age < data.fitExposureAge, np.minimum(log, fit.UNEXPOSED_CAP), log))

    strangers = factor(slope * (np.maximum(z, start) - k) + fit.SIGMA * np.minimum(0, z - start))
    knows = factor(fit.SIGMA * np.minimum(0, z - recognized_start))
    cap = factor(np.zeros(len(z)))
    return (data.broadShare - data.knowsOnly) * strangers + data.knowsOnly * knows, cap


def reprice(data, width, slope, half_saturation, cap, reference=(.90, 0, .10)):
    original, _ = broad_fit(data, *reference)
    revised, ceiling = broad_fit(data, width, slope, half_saturation)
    # fanAnonymousRaw already includes retail availability and actual listening contact.
    raw_per_fit = data.fanAnonymousRaw.div(original.where(original > 0)).fillna(0)
    public_rate = raw_per_fit * ceiling / data.potentialAudience
    if cap and original.eq(0).any():
        raise ValueError("A zero broad share needs direct cohort pricing")
    return pd.DataFrame({
        "broad": raw_per_fit * revised,
        "fans": np.minimum(data.fanRaw, data.ordinaryHeads * public_rate) if cap else data.fanRaw,
        "likes": np.minimum(data.likeRaw, data.likeHeads * public_rate) if cap else data.likeRaw,
    }, index=data.index)


def launch_validation(seed):
    columns = ["fanAnonymousRaw", "fanRaw", "likeRaw"]
    cold = read(f"{ORIGINAL}-{seed}", "single-demand-stages", ["week", *KEY, *columns]).set_index(KEY)
    for tag, config in [(FLAT, (.90, 0, .10, False)), (SMOOTH, (.95, .95, .20, True))]:
        run = f"{tag}-{seed}"
        observed = read(run, "single-demand-stages", ["week", *KEY, *columns]).set_index(KEY)
        opening = cold[cold.week.le(26)]
        difference = (opening[columns] - observed[columns].reindex(opening.index)).abs()
        week = int(opening.week[difference.max(axis=1).gt(.01)].min())
        first = fixed_inputs(run, seed, through_week=week).set_index(KEY, drop=False)
        first = first[first.week.eq(week)].copy()
        if not cold[cold.week.eq(week)].index.sort_values().equals(first.index.sort_values()):
            raise ValueError("Slates differ before the first measurable change")
        first[columns] = cold.loc[first.index, columns]
        projected = reprice(first, *config, reference=(0, 0, None))
        observed = observed.loc[first.index, columns].set_axis(projected.columns, axis=1)
        error = (projected - observed).abs()
        print(f"{tag} {seed} first changed week {week}: {len(error)} region rows, maximum absolute intent error",
              error.max().round(4).to_dict(), "largest archive delta", difference.loc[first.index].max().round(3).to_dict())
        if error.max().max() > .1:
            raise ValueError("Fixed-input replay failed to reproduce archived regional intent within 0.1 unit")


def main():
    # F3 screens use the default profile's zero launch weight and unit upside with the act clock off.
    fit.configure(launch_weight=0, upside=1)
    tables = []
    for seed in (1001, 2002):
        launch_validation(seed)
        run = f"{FLAT}-{seed}"
        launches, _ = score(run, 53, 12)
        data = fixed_inputs(run, seed, launches.loc[launches.priors.eq("2-3"), "rec"])
        data = data[data.age.between(1, 5)].copy()
        for name, config in [
            ("original", (0, 0, None, False)), ("flat", (.90, 0, .10, False)),
            ("smooth curve only", (.95, .95, .20, False)), ("smooth with cap", (.95, .95, .20, True)),
            ("proposed curve only", (1.15, .70, .20, False)),
        ]:
            priced = reprice(data, *config)
            if name == "proposed curve only" and (priced.broad > data.fanAnonymousRaw + 1e-6).any():
                raise ValueError("The proposed curve exceeded the flat fit on an identical regional input")
            priced["total"] = priced.sum(axis=1) + data.dieHardIntent
            priced["recordId"] = data.recordId
            priced["age"] = data.age
            priced["band"] = np.select([data.z.ge(fit.KINK), data.z.ge(.25)], ["connected", "borderline"], default="lower")
            titles = priced.groupby(["band", "recordId", "age"]).sum().reset_index()
            titles["arm"], titles["seed"] = name, seed
            tables.append(titles)
        print(f"Archived chart counts, seed {seed} (star releases/entries/Top 40, repeat songs/entries/Top 40)")
        for tag in (ORIGINAL, FLAT, SMOOTH):
            archive = f"{tag}-{seed}"
            frame, _ = score(archive, 53, 12) if tag != FLAT else (launches, None)
            print(tag, list(map(int, star_counts(frame))), list(map(int, cover_counts(archive))))
    titles = pd.concat(tables)
    print("Mean pre-purse intent per observed title-week, ages 1–5")
    for keys in (["seed", "band", "arm"], ["band", "arm"]):
        print(titles.groupby(keys).agg(title_weeks=("recordId", "size"), broad=("broad", "mean"),
                                       fans=("fans", "mean"), likes=("likes", "mean"), total=("total", "mean")).round(1).to_string())


if __name__ == "__main__":
    main()
