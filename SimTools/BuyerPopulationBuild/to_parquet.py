"""Stream an IPUMS CSV extract into a compact Parquet file (narrow int types), and print a profile.
Usage: py -I to_parquet.py IN.csv OUT.parquet"""
import sys
import pyarrow as pa, pyarrow.csv as pcsv, pyarrow.parquet as pq, pyarrow.compute as pc

src, dst = sys.argv[1], sys.argv[2]
DROP = {"YEAR", "CLUSTER", "HHWT", "RELATED", "EDUCD", "MBPLD", "FBPLD", "RACED"}
I8 = {"STATEFIP", "METRO", "URBAN", "GQ", "SEX", "RACE", "NATIVITY", "SPANNAME", "SCHOOL", "EDUC", "RELATE", "HISPAN"}
I16 = {"PERNUM", "MOMLOC", "POPLOC", "AGE", "BIRTHYR", "BPL", "MBPL", "FBPL", "STRATA", "ANCESTR1", "ANCESTR2"}
I32 = {"SAMPLE", "SERIAL", "INCTOT", "FTOTINC", "BPLD", "ANCESTR1D", "ANCESTR2D"}
F32 = {"PERWT"}

reader = pcsv.open_csv(src, read_options=pcsv.ReadOptions(block_size=64 << 20))
names = [f.name for f in reader.schema]
keep = [n for n in names if n not in DROP]
def t(n):
    return pa.int8() if n in I8 else pa.int16() if n in I16 else pa.int32() if n in I32 else pa.float32() if n in F32 else pa.int64()
schema = pa.schema([(n, t(n)) for n in keep])
writer = pq.ParquetWriter(dst, schema, compression="zstd")
rows = 0
by_sample = {}
for batch in reader:
    cols = [pc.cast(batch.column(names.index(n)), schema.field(n).type) for n in keep]
    tb = pa.Table.from_arrays(cols, schema=schema)
    writer.write_table(tb)
    rows += tb.num_rows
    s = tb.column("SAMPLE").to_numpy()
    w = tb.column("PERWT").to_numpy()
    import numpy as np
    for v in np.unique(s):
        m = s == v
        a = by_sample.setdefault(int(v), [0, 0.0])
        a[0] += int(m.sum()); a[1] += float(w[m].sum())
writer.close()
print("columns:", names)
print("rows:", rows)
for k, (n, w) in sorted(by_sample.items()):
    print(f"sample {k}: {n:,} records, weighted {w:,.0f}")
