"""Compare chart persistence and regional demand in Circle retail plateau probes."""
import numpy as np
import pandas as pd

from cell_career_conversion import ARMS, SEEDS, SIMLOGS, read, run_name


def chart(run):
    c = read(run, "records", "week recordId weeksSinceRelease currentPosition unitsThisWeek".split())
    return c.rename(columns={"weeksSinceRelease": "age", "currentPosition": "position"})


def turnover(c):
    # The historical series begins with the last chart of 1959.
    out = {}
    for rank in (10, 40, 100):
        rows = c[c.position.le(rank)]
        first = rows.groupby("recordId").week.min()
        window = rows[rows.week.between(53, 260)]
        out[f"new{rank}"] = first.between(53, 260).sum() / 208
        out[f"stay{rank}"] = window.assign(week=window.week - 1).merge(
            rows, on=["recordId", "week"]).shape[0] / len(window)
    return out


def longevity(c):
    # Observe the same first 26 chart-calendar weeks even for fast exits
    # and re-entries. Ties use the first week at the best rank.
    rows = c.sort_values("week").copy()
    rows["start"] = rows.groupby("recordId").week.transform("min")
    rows = rows[rows.start.between(53, 235) & (rows.week - rows.start).lt(26)]
    best = rows.loc[rows.groupby("recordId").position.idxmin()].set_index("recordId")
    rows["relative"] = rows.week - rows.recordId.map(best.week)
    result = {}
    for label, lo, hi in [("top10", 1, 10), ("11-40", 11, 40), ("41-100", 41, 100)]:
        cohort = best[best.position.between(lo, hi)]
        subset = rows[rows.recordId.isin(cohort.index)]
        result[label] = dict(n=len(cohort), chartWeeks=len(subset) / len(cohort),
                             before=subset.relative.lt(0).sum() / len(cohort),
                             after=subset.relative.gt(0).sum() / len(cohort),
                             top40=subset.position.le(40).sum() / len(cohort))
    return pd.DataFrame(result).T


def history():
    h = pd.read_csv(SIMLOGS / "historical-hot100-1960-64/hot100_weekly.csv")
    h["week"] = pd.factorize(h.chartDate, sort=True)[0]
    h["recordId"] = h.artist + "\x1f" + h.title
    rows = {"history": turnover(h)}
    runs = {"history": longevity(h)}
    for arm in ARMS:
        for seed in SEEDS:
            c = chart(run_name(arm, seed))
            row = turnover(c)
            runs[f"{arm}{seed}"] = longevity(c)
            mid = c[c.week.gt(52) & c.age.between(7, 12)].copy()
            mid["first"] = mid.recordId.map(c.groupby("recordId").week.min()).eq(mid.week)
            row["firstInBand"] = mid["first"].sum() / c.groupby("recordId").week.min().gt(52).sum()
            row["top40Units"] = mid.loc[mid.position.le(40), "unitsThisWeek"].sum() / mid.unitsThisWeek.sum()
            rows[f"{arm}{seed}"] = row
    print(pd.DataFrame(rows).T.round(4).to_string())
    print(pd.concat(runs).round(2).to_string())


if __name__ == "__main__":
    history()
