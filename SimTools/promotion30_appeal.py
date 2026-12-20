"""Separate shared song/performance appeal from the record-only draw in the archived #30 Circle runs."""
from math import sqrt
import numpy as np
import pandas as pd

from keyed_fit_draws import national_z, normal
from promotion30_meeting import LOGS, source


def components(seed, a, tag):
    run = f"{tag}-requests-{seed}"
    material = source(run, "song-material", ["recordId","songId"]).set_index("recordId")
    a = a.join(material, on="recordId", validate="1:1")
    a["residual"] = [national_z(seed,r) for r in a.recordId]
    a["performance"] = [normal(seed,r,"performance",0x43460400) for r in a.recordId]
    a["song"] = [normal(seed,r,"song",0x43460300) for r in a.songId.fillna(a.recordId)]
    # Validate against FAME_PAIR, which includes cover adjustments when applicable.
    a["audible"] = sqrt(.2)*(a.song + a.performance)
    if not np.allclose(a.national, a.audible + sqrt(.6)*a.residual, atol=1e-10, rtol=0):
        raise ValueError("Check song identity, cover adjustment or profile")
    a["common"] = a.audible + sqrt(.35)*a.residual
    rows = []
    with (LOGS / f"{run}.log").open(encoding="utf8") as log:
        for line in log:
            if line.startswith("FAME_PAIR "):
                record, region, _, _, _, before, after, shift, _ = line[10:].split(",")
                rows.append((record,region,float(before),float(after),float(shift)))
    fields = pd.DataFrame(rows, columns=["recordId","region","before","after","affinity"])
    fields = fields[fields.recordId.isin(a.recordId)]
    if fields.duplicated(["recordId","region"]).any() or len(fields)!=7*len(a):
        raise ValueError("Incomplete response evidence")
    x = fields.groupby("recordId")[["before","after","affinity"]].mean()
    a = a.join(x,on="recordId")
    a["memoryChange"] = a.after/a.before - 1
    d = source(run, "single-demand-stages", ["recordId","age","region","fitExposureAge","fitExposureCause"])
    d = d[d.recordId.isin(a.recordId) & d.age.eq(6)]
    if d.duplicated(["recordId","region"]).any() or len(d)!=7*len(a):
        raise ValueError("Incomplete age-six exposure data")
    d["held"] = d.fitExposureAge.gt(0)
    d["arrived"] = d.fitExposureAge.between(1,6)
    d["byRequest"] = d.arrived & d.fitExposureCause.str.contains("request",na=False)
    a = a.join(d.groupby("recordId")[["held","arrived","byRequest"]].sum(),on="recordId")
    return a


def pairs(a):
    # Same act on the same label within a seed. No sales or chart outcomes used in selection.
    key = ["seed","artistId","labelId"]
    p = a.merge(a,on=key,suffixes=("Hi","Lo"))
    selected = ((p.residualHi-p.residualLo >= 1) & (p.runtimeQualityHi-p.runtimeQualityLo).abs().le(.08)
                & (p.audibleHi-p.audibleLo).abs().le(.4))
    p = p[selected].copy()
    p["distance"] = (p.audibleHi-p.audibleLo).abs()/.4 + (p.runtimeQualityHi-p.runtimeQualityLo).abs()/.08
    p = p.sort_values(["distance","recordIdHi","recordIdLo"])
    p["closest"] = ~p.duplicated(["seed","artistId"])
    return p


def main():
    tag = "p30g-live"
    t = pd.read_csv(LOGS / f"{tag}-six-titles.csv")
    w = pd.read_csv(LOGS / f"{tag}-six-weekly.csv")
    a = pd.concat([components(seed,group,tag) for seed,group in t.groupby("seed")])
    for age in (1,2,4,6):
        age_rows = w[w.age.eq(age)].set_index(["seed","recordId"])
        a = a.join(age_rows[["launchFans","ordinary","priority","stations","net"]].add_suffix(str(age)),
                   on=["seed","recordId"],validate="1:1")
    a["hit"] = a.peak.le(40)
    a["middle"] = a.peak.between(11,40)
    a["top10"] = a.peak.le(10)
    a["opened"] = a.stations1.gt(0)
    p = pairs(a)
    a.to_csv(LOGS / f"{tag}-appeal.csv",index=False)
    p.to_csv(LOGS / f"{tag}-appeal-pairs.csv",index=False)
    for col in ("national","residual","common"):
        print(a.groupby(pd.cut(a[col],[-np.inf,-.5,0,.5,np.inf]), observed=True).agg(
            launches=("hit","size"), opened=("opened","sum"), middle=("middle","sum"), top10=("top10","sum"),
            qual=("runtimeQuality","median"),fans=("launchFans1","median"),ordinary=("ordinary4","median"),
            priority=("priority4","median"),response=("after","median")).round(3).to_string())
    p = p[p.closest]
    print("Closest pair per act and seed",len(p))
    for side in ("Hi","Lo"):
        print(p.groupby("seed")[[v+side for v in ["hit","middle","top10"]]].sum())


if __name__ == "__main__":
    main()
