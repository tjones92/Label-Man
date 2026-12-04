"""Read the audience ledger (F1, GenreRollAndFameHandoff.md "F1 design") against each launch's outcome.

    python ledger_report.py RUN [--simlogs=PATH] [--act=ARTIST_ID] [--folds=5]

Joins <run>-audience-ledger-launch rows to the record's peak (records CSV) and the act's prior Top 40s at launch
(counted as fame_scorer.py counts them). Prints:
  1. by prior Top 40s (0, 1, 2-3, 4+): Top 40 rate, the clock (actRecord) and the rungs, and rung ratios (fans and likes
     per known name; in-reach shares). The second-record stall would show as a low fans-per-name at 1 prior.
  2. how well each predicts a Top 40 (logistic, cross-validated AUC): quality alone, + the clock, + the ledger, + both.
  3. the rungs against weeks since the last Top 40, beside the clock's 0.5^(weeks/26).
  4. with --act, that act's launches.
actRecord is rebuilt from weeksSinceTop40 as the sim reads it: 0.5^(w/26) up to 104 weeks, else 0.
"""
import sys
from pathlib import Path

import numpy as np
import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from replay_plan import SIMLOGS, find, launches_with_priors  # noqa: E402


def load(run, simlogs):
    led = pd.read_csv(find(simlogs, run, "audience-ledger-launch"))
    r = pd.read_csv(find(simlogs, run, "records"), usecols=["recordId", "currentPosition", "totalUnitsSold"])
    on = r[(r.currentPosition >= 1) & (r.currentPosition <= 100)].groupby("recordId").currentPosition.min()
    units = r.groupby("recordId").totalUnitsSold.max()
    led["peak"] = on.reindex(led.recordId).fillna(999).astype(int).values
    led["units"] = units.reindex(led.recordId).fillna(0).values
    pri = launches_with_priors(run, simlogs).drop_duplicates("singleId").set_index("singleId").prior
    led["prior"] = pri.reindex(led.recordId).fillna(0).astype(int).values
    led["band"] = pd.cut(led.prior, [-1, 0, 1, 3, 10**6], labels=["0", "1", "2-3", "4+"])
    w = led.weeksSinceTop40
    led["actRecord"] = np.where((w >= 0) & (w <= 104), 0.5 ** (w.clip(lower=0) / 26), 0.0)
    led["t40"] = (led.peak <= 40).astype(int)
    safe = lambda a, b: np.where(b > 0, a / np.where(b > 0, b, 1), np.nan)
    led["fansPerName"] = safe(led.fans, led.knows)
    led["likesPerName"] = safe(led.likes, led.knows)
    led["knowsShareIn"] = safe(led.knowsIn, led.reachIn)
    led["fansShareIn"] = safe(led.fansIn, led.reachIn)
    led["fansOutOfReach"] = safe(led.fans - led.fansIn, led.fans)
    return led


def logistic(X, y, iters=50, ridge=1e-6):
    X = np.column_stack([np.ones(len(X)), X])
    b = np.zeros(X.shape[1])
    for _ in range(iters):
        p = 1 / (1 + np.exp(-np.clip(X @ b, -30, 30)))
        W = p * (1 - p)
        H = X.T @ (X * W[:, None]) + ridge * np.eye(X.shape[1])
        step = np.linalg.solve(H, X.T @ (y - p))
        b += step
        if np.abs(step).max() < 1e-8: break
    return b


def auc(score, y):
    order = pd.Series(score).rank().values
    pos = y == 1
    n1, n0 = pos.sum(), (~pos).sum()
    return (order[pos].sum() - n1 * (n1 + 1) / 2) / (n1 * n0) if n1 and n0 else np.nan


def cv_auc(X, y, folds, seed=1):
    idx = np.random.default_rng(seed).permutation(len(y))
    score = np.empty(len(y))
    for k in range(folds):
        test = idx[k::folds]
        train = np.setdiff1d(idx, test)
        mu, sd = X[train].mean(0), X[train].std(0) + 1e-12
        b = logistic((X[train] - mu) / sd, y[train])
        score[test] = np.column_stack([np.ones(len(test)), (X[test] - mu) / sd]) @ b
    return auc(score, y)


def main(argv):
    opts = {a.split("=", 1)[0]: a.split("=", 1)[1] for a in argv if a.startswith("--") and "=" in a}
    run = [a for a in argv if not a.startswith("--")][0]
    simlogs = Path(opts.get("--simlogs", SIMLOGS))
    led = load(run, simlogs)
    pd.set_option("display.width", 240)
    fmt = lambda v: f"{v:.3g}"

    print(f"== {run}: {len(led)} AI single launches with a ledger row")
    g = led.groupby("band", observed=True)
    t = pd.DataFrame({
        "n": g.size(), "top40%": 100 * g.t40.mean(), "actRecord": g.actRecord.mean(),
        "recognition": g.recognition.median(), "followers": g.followers.median(), "fanHeads": g.fanHeads.median(),
        "knows": g.knows.median(), "likes": g.likes.median(), "fans": g.fans.median(),
        "fansPerName": g.fansPerName.median(), "likesPerName": g.likesPerName.median(),
        "knowsShareIn": g.knowsShareIn.median(), "fansShareIn": g.fansShareIn.median(), "fansOutOfReach": g.fansOutOfReach.median()})
    print("\n1. By prior Top 40s at launch (medians; actRecord and top40% are means)")
    print(t.to_string(float_format=fmt))

    y = led.t40.values
    q = led.quality.values[:, None]
    clock = led[["actRecord"]].values
    ledger = np.column_stack([np.log1p(led.fansIn), np.log1p(led.likesIn), led.knowsShareIn.fillna(0)])
    folds = int(opts.get("--folds", 5))
    print(f"\n2. Predicting a Top 40 ({y.sum()} of {len(y)}): {folds}-fold cross-validated AUC")
    for name, X in [("quality", q), ("quality + clock", np.hstack([q, clock])), ("quality + ledger", np.hstack([q, ledger])),
                    ("quality + clock + ledger", np.hstack([q, clock, ledger])), ("ledger alone", ledger), ("clock alone", clock)]:
        print(f"   {name:26s} {cv_auc(X, y, folds):.3f}")
    known = led.prior > 0
    if known.sum() > 50 and led.t40[known].sum() > 5:
        yk = y[known.values]
        print(f"   among acts with a prior Top 40 ({known.sum()} launches, {yk.sum()} Top 40):")
        for name, X in [("clock", clock), ("ledger", ledger), ("clock + ledger", np.hstack([clock, ledger]))]:
            print(f"     {name:24s} {cv_auc(np.hstack([q, X])[known.values], yk, folds):.3f}  (with quality)")

    bins = [-2, -1, 13, 26, 52, 104, 10**6]
    labels = ["never", "0-13", "14-26", "27-52", "53-104", "105+"]
    led["since"] = pd.cut(led.weeksSinceTop40, bins, labels=labels)
    g = led.groupby("since", observed=True)
    f = pd.DataFrame({"n": g.size(), "top40%": 100 * g.t40.mean(), "actRecord": g.actRecord.mean(),
                      "fans": g.fans.median(), "likes": g.likes.median(), "knowsShareIn": g.knowsShareIn.median(),
                      "fansPerName": g.fansPerName.median()})
    print("\n3. Rungs against weeks since the last Top 40 (medians)")
    print(f.to_string(float_format=fmt))

    checks = led[["likesRaised", "knowsRaised", "overReach"]].describe().loc[["mean", "max"]]
    print("\nNesting fixes per launch read (cells):")
    print(checks.to_string(float_format=fmt))

    if "--act" in opts:
        a = led[led.artistId == opts["--act"]]
        print(f"\n4. {opts['--act']}")
        print(a[["week", "recordId", "genre", "quality", "prior", "weeksSinceTop40", "actRecord", "recognition", "fans", "likes",
                 "knows", "fansIn", "fansOutOfReach", "peak", "units"]].to_string(index=False, float_format=fmt))


if __name__ == "__main__":
    main(sys.argv[1:])
