"""RegionalHitLifecycleAudit.md: records on a city station's weekly list, against the Hot 100, 1960-64. Report only.
  python SimTools/analyze_station_survey_never_charted.py SIMLOGS_DIR [SURVEY_DIR for 1961-64]
A record is one title-and-performer line on a station's list. "Never" = no Hot 100 entry within a year either side, matched on the
title (fuzzy) and a performer word. A spelling the matcher misses counts as never, so the shares lean high; the printed Top 10
list at the end is there to be checked by eye."""
import difflib
import re
import sys

import pandas as pd

pd.set_option("display.width", 220, "display.max_columns", 30, "display.max_rows", 300)
main = sys.argv[1].rstrip("/") + "/"
extra = (sys.argv[2].rstrip("/") + "/") if len(sys.argv) > 2 else None
STOP = {"the", "and", "with", "his", "her", "orch", "orchestra", "chorus", "featuring", "group"}


def norm(s):
    return re.sub(r"\s+", " ", re.sub(r"[^a-z0-9 ]", " ", str(s).lower().replace("'", ""))).strip()


h = pd.read_csv(main + "historical-hot100-1960-64/hot100_weekly.csv")
h["d"] = pd.to_datetime(h.chartDate)
nat = h.groupby(["title", "artist"]).agg(debut=("d", "min"), peak=("position", "min")).reset_index()
LEAD = re.compile(r"^(?:the|its|i|a|an|oh|new) ")


def flat(t):
    return LEAD.sub("", t).replace(" ", "")


def variants(t):
    """A title as printed, without its bracket, and the bracket alone ("Don't Let The Rain Come Down (Crooked Little Man)")."""
    forms = {flat(norm(t)), flat(norm(re.sub(r"\(.*?\)", "", t)))} | {flat(norm(x)) for x in re.findall(r"\((.*?)\)", t) if len(x) > 8}
    return {f for f in forms if len(f) >= 3}


nat["forms"] = nat.title.map(variants)
nat["aw"] = nat.artist.map(lambda a: {w[:6] for w in norm(a).split() if len(w) > 2 and w not in STOP})
cand = list(nat.itertuples(index=False))
byword = {}
for i, c in enumerate(cand):
    for w in c.aw:
        byword.setdefault(w, []).append(i)

frames = [pd.read_csv(main + "historical-station-surveys/surveys_1960.csv")]
if extra:
    for y in (1961, 1962, 1963, 1964):
        frames.append(pd.read_csv(f"{extra}historical-station-surveys/surveys_{y}.csv"))
s = pd.concat(frames)
s = s[s["rank"] <= 40].copy()
s["d"] = pd.to_datetime(s.date)
s["year"] = s.d.dt.year
# The Hot 100 file runs January 1960 to December 1964: a record already falling in January 1960, or still climbing at the end, has no debut in it.
s = s[(s.d >= "1960-03-15") & (s.d <= "1964-10-15")]


def clean(t):
    t = re.sub(r"[\s|]+(?:\d{1,2}|new|--|debut)\s*$", "", str(t), flags=re.I)
    return norm(re.sub(r"^(?:[\d*#|.\-\s]+|HB\s|new\s(?!orleans)|debut\s|--\s)+", "", t, flags=re.I))


s["n"] = s.text.map(clean)
s = s[s.n.str.len() > 5]


def match(n, d):
    """The performer's chart records first; then, for sheets that print no performer (WLS) or misspell one, the title alone."""
    words, best, score, f = {w[:6] for w in n.split()}, None, 0, flat(n)
    for i in {i for w in words for i in byword.get(w, ())}:
        if abs((cand[i].debut - d).days) > 365:
            continue
        for t in cand[i].forms:
            r = 1 if len(t) > 4 and t in f else max(difflib.SequenceMatcher(None, f[k:k + len(t) + 1], t).ratio() for k in (0, 3))
            if r > .7 and r > score:
                best, score = i, r
    if best is not None:
        return best
    for i, c in enumerate(cand):
        gap = (c.debut - d).days
        if -200 < gap < 120:
            for t in c.forms:
                r = 1 if f == t or (len(t) >= 9 and f.startswith(t)) else difflib.SequenceMatcher(None, f, t).ratio() if abs(len(f) - len(t)) < 5 else 0
                if r > .84 and r > score:
                    best, score = i, r
    return best


uniq = s.sort_values("d").drop_duplicates("n")
hit = {r.n: match(r.n, r.d) for r in uniq.itertuples()}
s["m"] = s.n.map(hit)
# Unmatched lines of one record are spelt differently week to week: join them on their first 12 letters.
s["key"] = [f"H{int(m)}" if pd.notna(m) else "L" + n.replace(" ", "")[:12] for m, n in zip(s.m, s.n)]
s["never"] = s.m.isna()
s["natPeak"] = [cand[int(m)].peak if pd.notna(m) else None for m in s.m]
s["debut"] = [cand[int(m)].debut if pd.notna(m) else pd.NaT for m in s.m]
s.to_pickle("SimLogs/regional-hit/surveys.pkl")
rec = s.groupby(["station", "city", "year", "key"]).agg(best=("rank", "min"), weeks=("d", "nunique"), never=("never", "first"),
    natPeak=("natPeak", "first"), first=("d", "min"), debut=("debut", "first"), text=("n", "first")).reset_index()


def pc(x):
    return round(x.mean() * 100, 1)


def row(g):
    b, t = g[g.best <= 20], g[g.best <= 10]
    led = (g.debut - g["first"]).dt.days / 7
    led = led[~g.never]
    return pd.Series(dict(records=len(g), never=pc(g.never), neverTop20=pc(b.never), n10=len(t), neverTop10=pc(t.never),
        notNatTop40=pc(~(g.natPeak <= 40)), top10notNatTop40=pc(~(t.natPeak <= 40)), led2wk=pc(led >= 2), led4wk=pc(led >= 4),
        weeksNever=g[g.never].weeks.median(), weeksHit=g[~g.never].weeks.median()))


print("Surveys:\n", s.groupby(["station", "year"]).d.nunique().unstack().fillna(0).astype(int).to_string())
print("\nOne line a record, per station and year (%):")
print(rec.groupby(["station", "city", "year"]).apply(row, include_groups=False).to_string())
s["band"] = pd.cut(s["rank"], [0, 10, 20, 30, 40])
print("\nWeekly places held by records that never made the Hot 100 (%):")
print(s.pivot_table(index=["station", "year"], columns="band", values="never", aggfunc="mean", observed=True).mul(100).round(1).to_string())
q = rec[rec.never & (rec.best <= 10) & (rec.weeks >= 3)].sort_values(["station", "first"])
print("\nTop 10 on a station's list, listed 3+ weeks, never matched to the Hot 100:", len(q))
print(q[["station", "first", "best", "weeks", "text"]].to_string(index=False))
