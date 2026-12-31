"""Billboard 200 dataset (Kaggle, snapcrack/the-billboard-200-acoustic-data) -> the weekly CSV title_realism.py reads.

  python -I album_chart_csv.py billboard-200.db album-chart-1963-69.csv

The dataset's weeks before 17 August 1963 are one chart copied back to January, so they are dropped. Casts, soundtracks
and various-artists albums are dropped too: the game titles those elsewhere. For measuring only; no licence is stated.
"""
import csv, sqlite3, sys

db = sqlite3.connect(f'file:{sys.argv[1]}?mode=ro', uri=True)
rows = db.execute("select date, album, artist, rank from albums where date >= '1963-08-17' and date < '1970' "
                  "and artist not in ('Soundtrack', 'Original Cast', 'Various Artists') order by date, cast(rank as int)").fetchall()
with open(sys.argv[2], 'w', encoding='utf-8', newline='') as f:
    w = csv.writer(f); w.writerow(['chart_week', 'title', 'performer', 'rank']); w.writerows(rows)
print(len(rows), 'rows', len({r[1:3] for r in rows}), 'albums')
