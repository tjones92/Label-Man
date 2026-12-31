# Projects girl groups' share of the Hot 100 for a set of all-women rates, without a new game run: every vocal group's
# real singles and hits, weighted by the chance its genre, year and cohort would have made it all women. The rates move no
# other draw, so this uses about 100 vocal-group hits a year per run where counting girl-group hits uses 4 to 18.
# Run from the worktree root; reads SimLogs/<run>-act-release-years and -artist-population-events.
import csv,gzip,os,collections as C
import sys
RUNS=sys.argv[1:] or ['girltime-1001-209','vg-ctl-1001','vg-pat-1001']
real={1960:1.4,1961:2.9,1962:3.4,1963:6.6}; realVG={1960:12.9,1961:19.7,1962:15.9,1963:21.0}
rd=lambda p:csv.DictReader(gzip.open(p,'rt',encoding='utf-8'))
I=lambda r,k:int(float(r[k] or 0))
data=[]
for run in RUNS:
    info={}
    for r in rd(f'SimLogs/{run}-artist-population-events.csv.gz'):
        info.setdefault(r['artistId'],(r['formationPrimaryGenre'],int(r['formedYear']),r['cohort']))
    rows=list(rd(f'SimLogs/{run}-act-release-years.csv.gz')); miss=0
    tot=C.Counter(); vg=[]
    for r in rows:
        y=int(r['year'])
        if y>1963: continue
        tot[y]+=I(r,'hot100Records')
        if r['artistType']=='VocalGroup':
            i=info.get(r['artistId'])
            if not i: miss+=1; i=('RnB',1959,'InitialLegacy')
            vg.append((y,i,I(r,'singles'),I(r,'hot100Records'),I(r,'top10AtStart'),r['allWomanGroup'].lower() in('1','true'),r['careerStateAtStart']))
    data.append((run,tot,vg)); print(run,'VG rows',len(vg),'unknown origin',miss)
def rate(peak,yr,leg,res):
    def f(i):
        g,fy,c=i
        if g in('GirlGroup',): return 1
        if g=='Motown': return .4
        p=peak.get(g,0)
        return p*(leg if c=='InitialLegacy' else res if c=='EnabledInitialReserve' else yr.get(fy,yr[max(yr)] if fy>1960 else yr[1960]))
    return f
now=dict(TeenPop=.38,Soul=.35,RnB=.30,DooWop=.10)
A=rate(now,{1960:.5,1961:.65,1962:1,1963:1},.3,.5)
B=rate(now,{1960:.75,1961:1,1962:1,1963:1},.3,.75)
Cc=rate(dict(TeenPop=.50,Soul=.42,RnB=.38,DooWop=.12),{1960:.75,1961:1,1962:1,1963:1},.25,.8)
D=rate(dict(TeenPop=.60,Soul=.50,RnB=.45,DooWop=.15),{1960:.75,1961:1,1962:1,1963:1},.2,.8)
def show(n,f):
    print('\n'+n)
    for y in range(1960,1964):
        hs=[sum(f(i)*h for yy,i,s,h,_,_,_ in vg if yy==y)/tot[y] for _,tot,vg in data]
        sg=sum(f(i)*s for _,_,vg in data for yy,i,s,*_ in vg if yy==y); S=sum(s for _,_,vg in data for yy,i,s,*_ in vg if yy==y)
        v=sum(h for _,_,vg in data for yy,i,s,h,*_ in vg if yy==y)/sum(t[y] for _,t,_ in data)
        m=sum(hs)/len(hs)
        print(f'{y} expected girl share of Hot 100 {m:.1%} (by run {" ".join(f"{x:.1%}" for x in hs)}) real {real[y]}% | of VG singles {sg/S:.0%} | of VG hits {m/v:.0%} (real {real[y]/realVG[y]:.0%}) | VG share {v:.1%} (real {realVG[y]}%)')
show('current rates',A); show('B: a year earlier, same peaks',B); show('C: earlier + peaks about +30%',Cc); show('D: earlier + peaks about +55%',D)
