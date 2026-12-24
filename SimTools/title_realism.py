"""How real do the generated titles look, year by year?

  python title_realism.py --kind songs  --real hot100.csv  --game title-years-songs-1001.tsv [more.tsv ...] [--out report.txt]
  python title_realism.py --kind albums --real b200.csv    --game title-years-albums-1001.tsv

The game files come from: TitleCensus 0 0 <seed> --by-year 1500 --out <dir>  (year<TAB>genre<TAB>title[<TAB>act])
The real file is a weekly chart CSV; date/title/artist columns are found by name. A record counts in its first chart year.

Four readings, each beside a noise floor (one random half of history against the other):
  shape      share of titles with a feature; a star marks a gap larger than sampling noise (|z| > 3)
  words      which words the game overuses and underuses in that year
  tell-tale  AUC of a small classifier told to spot the generated title, on titles it hasn't seen. 0.50 = can't tell.
             It also lists the titles it is surest are generated: the best to-do list for the templates.
  drift      does the game move the way history moved between the first and last years?
Real titles are only counted and compared; the report never lists them.
"""
import argparse, csv, datetime, math, re, zlib
from collections import Counter, defaultdict
import numpy as np

SHAPES = {
    'parenthetical': r'\(', 'question opener': r"^(will|where|why|do|does|can|what|who|how|is|are|did|have|would)\b",
    'one word': r'^\S+$', 'two words': r'^\S+ \S+$', 'three-four words': r'^\S+ \S+ \S+( \S+)?$', 'five+ words': r'^(\S+ ){4,}\S+$',
    'opens "The"': r'^the ', 'you / your': r"\b(you|your|you're|you've|you'll|ya)\b", 'I / me / my': r"\b(i|i'm|i'll|i've|i'd|me|my|mine)\b",
    'he / she / him / her': r"\b(he|she|him|her|his|he's|she's)\b", 'we / us / our': r"\b(we|us|our|we're|we'll|let's)\b",
    'love': r'\blov', 'baby': r'\bbab(y|e)', 'girl / boy': r'\b(girl|boy)s?\b', 'heart / tears / cry': r'\b(heart|tear|cry|cri)',
    'negation': r"(n't\b|\bnot\b|\bno\b|\bnever\b|\bain't)", 'to be': r"\b(is|are|am|was|be|been|it's|that's|i'm|you're|he's|she's)\b",
    "dropped g (-in')": r"\w{3,}in'", 'dance word': r'\b(twist|danc|mashed|pony|popeye|monkey|jerk|swim|stomp|hop|limbo|watusi|slop|boogaloo|shingaling|shake)',
    'number': r'\b(\d+|one|two|three|four|five|six|seven|ten|hundred|thousand|million)\b', 'part / theme': r'(\bpart\b|\bpt\b|\btheme\b)',
    'and': r"\b(and|'n'|&)\b", 'colour': r'\b(red|blue|green|white|black|yellow|purple|gold|golden|silver|brown|pink|gray|grey|orange)\b'}
ALBUM_SHAPES = {
    'named for the act': None, 'act named in title': None, 'greatest / best / golden hits': r'\b(greatest|best of|hits|golden)\b', 'live / at the / concert': r'\b(live|in concert|at the|in person|on stage)\b',
    'sings / plays': r'\b(sings?|plays?|swings?)\b', 'soundtrack words': r'\b(soundtrack|original cast|theme|movie|film|music from)\b',
    'songs / music / sound': r'\b(songs?|music|sounds?|melod|ballads?)\b', 'and other': r'\band other\b', 'volume': r'\b(vol\.?|volume)\b', 'christmas': r'\bchristmas\b'}
clean = lambda t: re.sub(r'\s+', ' ', t.replace('’', "'")).strip()
words = lambda t: re.findall(r"[a-z]+(?:'[a-z]*)?", t.lower())


def mask(title, act):
    """The act's own name in its album title becomes one word, so a classifier judges the wording, not whose name it is."""
    for part in sorted((re.sub(r'^the ', '', p, flags=re.I) for p in re.split(r'\s+(?:&|and|with|featuring)\s+|, ', act) if p), key=len, reverse=True):
        title = re.sub(r'(\bthe )?\b' + re.escape(part) + r'(?!\w)', 'Zact', title, flags=re.I)
        if len(part.split()) == 2:   # Sinatra's ..., Connie Sings ...
            for w in part.split():
                if len(w) > 3: title = re.sub(r'\b' + re.escape(w) + r'(?!\w)', 'Zact', title)
    return title


def load_real(path, lo, hi, part='all'):
    first = {}
    with open(path, encoding='utf-8-sig', newline='') as f:
        rd = csv.DictReader(f)
        col = lambda *names: next(c for c in rd.fieldnames if c.strip().lower().replace('_', ' ') in names)
        d, t, a = col('chartdate', 'chart week', 'chart date', 'date', 'week'), col('title', 'song', 'album'), col('artist', 'performer', 'act')
        weeks = next((c for c in rd.fieldnames if c.lower() == 'wks_on_chart'), None)
        for r in rd:
            if r[d][:4].isdigit() and lo - 1 <= int(r[d][:4]) <= hi and r[t]:
                k, day = (clean(r[t]), r[a]), r[d]
                # A record already charting when the file begins is dated from its weeks on the chart.
                if weeks and r[weeks].isdigit(): day = str(datetime.date.fromisoformat(day) - datetime.timedelta(7 * (max(1, int(r[weeks])) - 1)))
                first[k] = min(first.get(k, '9'), day)
    out = defaultdict(list)
    for (t, a), d in first.items():
        y = int(d[:4])
        if part != 'all' and (zlib.crc32(t.lower().encode()) % 2 == 0) != (part == 'tune'): continue
        if y >= lo or (weeks is None and d >= f'{lo - 1}-12-25'): out[max(y, lo)].append((t, a))   # the chart dated the last days of the year before
    return out


def load_game(paths, lo, hi):
    out = defaultdict(list)
    for p in paths:
        for line in open(p, encoding='utf-8'):
            f = line.rstrip('\n').split('\t')
            if lo <= int(f[0]) <= hi: out[int(f[0])].append((clean(f[2]), f[3] if len(f) > 3 else ''))
    return out


def share(rows, name, rx):
    if name == 'act named in title': return sum('Zact' in mask(t, a) for t, a in rows) / len(rows)
    if rx is None: return sum(a != '' and re.sub(r'\W', '', a.lower()) == re.sub(r'\W', '', t.lower()) for t, a in rows) / len(rows)
    q = re.compile(rx, re.I); return sum(bool(q.search(t)) for t, _ in rows) / len(rows)


DIM = 1 << 13
def features(titles):
    """Words, word pairs, the pattern of small words with content words masked, and length."""
    rows = []
    for t in titles:
        w = ['^'] + words(t) + ['$']
        small = [x if len(x) <= 4 or x in ('^', '$') else '_' for x in w]
        f = w[1:-1] + [a + ' ' + b for a, b in zip(w, w[1:])] + ['~' + ' '.join(small[j:j + 3]) for j in range(len(small) - 2)] + [f'#len{min(len(w) - 2, 9)}']
        rows.append(sorted({zlib.crc32(x.encode()) % DIM for x in f}))
    # each row's feature numbers, padded with DIM (a slot whose weight stays zero)
    idx = np.full((len(rows), max(map(len, rows))), DIM)
    for i, r in enumerate(rows): idx[i, :len(r)] = r
    return idx, 1 / np.sqrt([max(1, len(r)) for r in rows])


def auc(score, y):
    order = np.argsort(score, kind='stable'); s = score[order]; ranks = np.empty(len(s))
    _, inv, n = np.unique(s, return_inverse=True, return_counts=True); end = np.cumsum(n)
    ranks[order] = (end - (n - 1) / 2)[inv]; p = y.sum()
    return (ranks[y == 1].sum() - p * (p + 1) / 2) / (p * (len(y) - p))


def telltale(real, fake, rng, folds=5):
    """Cross-validated logistic regression, real vs generated, equal numbers. Returns AUC and each fake title's score."""
    n = min(len(real), len(fake)); real, fake = [[v[i] for i in rng.permutation(len(v))[:n]] for v in (real, fake)]
    T = real + fake; X, norm = features(T); y = np.r_[np.zeros(n), np.ones(n)]
    # the same title on both sides of a split would leak, so folds go by title
    fold = np.array([zlib.crc32(('f' + t.lower()).encode()) % folds for t in T]); out = np.zeros(2 * n)
    for k in range(folds):
        tr, te = fold != k, fold == k; Xt, nt, yt = X[tr], norm[tr], y[tr]
        w, b, v = np.zeros(DIM + 1), 0.0, np.zeros(DIM + 1)
        for _ in range(120):
            e = 1 / (1 + np.exp(-(w[Xt].sum(1) * nt + b))) - yt
            g = np.bincount(Xt.ravel(), np.repeat(e * nt, Xt.shape[1]), DIM + 1) / len(yt) + 3e-4 * w
            v = 0.9 * v - 4.0 * g; v[DIM] = 0; w += v; b -= 0.5 * e.mean()
        out[te] = w[X[te]].sum(1) * norm[te] + b
    return auc(out, y), sorted(zip(out[n:], fake), reverse=True)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('--kind', choices=['songs', 'albums'], default='songs')
    ap.add_argument('--real', required=True); ap.add_argument('--game', nargs='+', required=True)
    ap.add_argument('--from', dest='lo', type=int, default=1960); ap.add_argument('--to', dest='hi', type=int, default=1969); ap.add_argument('--out')
    ap.add_argument('--part', choices=['all', 'tune', 'hold'], default='all', help='score against one fixed half of history: tune on one, confirm on the other')
    a = ap.parse_args(); rng = np.random.default_rng(7); lines = []
    def P(s=''): print(s); lines.append(s)
    H, G = load_real(a.real, a.lo, a.hi, a.part), load_game(a.game, a.lo, a.hi)
    years = [y for y in sorted(H) if len(H[y]) >= 60 and y in G]
    P(f'title realism: {a.kind}, {years[0]}-{years[-1]}; real {sum(len(H[y]) for y in years)}, generated {sum(len(G[y]) for y in years)}')

    P('\n== tell-tale: can a classifier pick out the generated title? (0.50 = no; halves of history against each other = floor)')
    fakes = []; album = a.kind == 'albums'
    for y in years:
        real, fake = [mask(t, x) if album else t for t, x in H[y]], [mask(t, x) if album else t for t, x in G[y]]
        s, top = telltale(real, fake, rng); fakes += [(v, y, t) for v, t in top[:40]]
        idx = rng.permutation(len(real)); h = len(real) // 2
        floor, _ = telltale([real[i] for i in idx[:h]], [real[i] for i in idx[h:]], rng)
        P(f'{y}  AUC {s:.3f}   floor {floor:.3f}')
    allr, allg = [mask(t, x) if album else t for y in years for t, x in H[y]], [mask(t, x) if album else t for y in years for t, x in G[y]]
    s, top = telltale(allr, allg, rng); P(f'all   AUC {s:.3f}')
    P('most obviously generated: ' + ' | '.join(t for _, t in top[:40]))
    P('least obviously generated: ' + ' | '.join(t for _, t in top[-25:]))

    P('\n== shape by year, % of titles: real/game, * = beyond sampling noise')
    P(f'{"":<30}' + ''.join(f'{y:>14}' for y in years) + '     drift real/game')
    shapes = dict(SHAPES, **(ALBUM_SHAPES if a.kind == 'albums' else {})); stars = Counter()
    for name, rx in shapes.items():
        row, r0 = '', []
        for y in years:
            h, g = share(H[y], name, rx), share(G[y], name, rx); n, m = len(H[y]), len(G[y]); p = (h * n + g * m) / (n + m)
            z = (g - h) / math.sqrt(max(p * (1 - p), 1e-6) * (1 / n + 1 / m)); star = '*' if abs(z) > 3 else ' '
            stars[y] += star == '*'; r0.append((h, g)); row += f'{100*h:>6.1f}/{100*g:<5.1f}{star} '
        P(f'{name:<30}{row}   {100*(r0[-1][0]-r0[0][0]):+5.1f}/{100*(r0[-1][1]-r0[0][1]):+5.1f}')
    P(f'{"features off":<30}' + ''.join(f'{stars[y]:>10}/{len(shapes)} ' for y in years))
    P(f'{"mean words":<30}' + ''.join(f'{np.mean([len(t.split()) for t,_ in H[y]]):>7.2f}/{np.mean([len(t.split()) for t,_ in G[y]]):<6.2f}' for y in years))

    P('\n== words by year (% of titles, real/game), largest gaps beyond noise')
    for y in years:
        h, g = [Counter(w for t, _ in rows for w in set(words(t))) for rows in (H[y], G[y])]; n, m = len(H[y]), len(G[y]); z = {}
        for w in set(h) | set(g):
            p = (h[w] + g[w]) / (n + m); z[w] = (g[w] / m - h[w] / n) / math.sqrt(p * (1 - p) * (1 / n + 1 / m))
        f = lambda w: f'{w} {100*h[w]/n:.1f}/{100*g[w]/m:.1f}'
        o = sorted(z, key=z.get)
        P(f'{y} too rare:  ' + ', '.join(f(w) for w in o[:16] if z[w] < -2.5)); P(f'     too often: ' + ', '.join(f(w) for w in o[::-1][:16] if z[w] > 2.5))
    if a.out: open(a.out, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')


if __name__ == '__main__': main()
