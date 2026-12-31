# Vocal groups on the 1960-64 Hot 100 by sex (all women / mixed / men) and genre: source of ArtistManager.AllWomanGroupShare.
# The tags are judgement; instrumental bands, orchestras, duos and folk groups are left out. Run: python vocal_group_sex_census.py
import csv,collections as C
R='C:/Project/Label-Man/SimLogs/Research/'
L=lambda s:{x.strip() for x in s.split(';') if x.strip()}
# judgement tags from knowledge of the acts. T = Teen Pop, B = R&B / soul / doo-wop. w all women, x mixed, m men
T=dict(
w=L('The Singing Belles;The Angels;The Paris Sisters;Paris Sisters;The Castle Sisters;The Toy Dolls;The Murmaids;The Pixies Three;The Secrets;The Caravelles;The Shepherd Sisters;The Shangri-Las;The Dixie Cups;The Bermudas;The Rag Dolls;The Butterflys;The Girlfriends;The Percells'),
x=L('The Fleetwoods;The Little Dippers;Cathy Jean and The Roommates;Rosie And The Originals;The Orlons;The Jamies;Anita & Th\' So-And-So\'s;The Essex;The Essex Featuring Anita Humes;The Raindrops;The Jelly Beans;The Carefrees;The Skyliners;The Springfields;Gabriel And The Angels;The Shacklefords'),
m=L('Danny & The Juniors;Danny & The Juniors with Freddy Cannon;Dante and the Evergreens;Dion & The Belmonts;Jimmy Charles and The Revelletts;Royal Teens;Safaris with The Phantom\'s Band;The Fireflies Featuring Ritchie Adams;The Four Preps;The Innocents;The Ivy Three;The Playmates;The Statues;The Belmonts;The Castells;The Dovells;The Four Sportsmen;The Lettermen;The Roommates;The Tokens;The 3 Friends;The 4 Seasons;The 4 Seasons Featuring Frankie Valli;The 4 Seasons Featuring the "Sound of Frankie Valli";Jay & The Americans;Little Joey And The Flips;Tico And The Triumphs;Barry & The Tamerlanes;Randy & The Rainbows;The Cascades;The Ran-Dells;The Rip Chords;The Rocky Fellers;The Matys Bros.;The Newbeats;The Reflections;The Bachelors;The Detergents;The Four-Evers;The Hippies (Formerly The Tams);The Regents;The Excels;Teddy & The Twilights'))
B=dict(
w=L('The Bobbettes;The Chiffons;The Shirelles;The Blossoms;The Chantels;The Crystals;The Marvelettes;The Starlets;Pearlettes;The Blue-Belles;Patti LaBelle And The Blue Belles;The Cookies;The Ikettes;The Sherrys;The Supremes;Martha & The Vandellas;The Charmettes;The Dixiebelles;The Jaynetts;The Ronettes;The Velvelettes;Candy & The Kisses;The Hearts'),
x=L('The Demensions;The Platters;The Platters Featuring Tony Williams;The Sensations;The Sensations Featuring Yvonne;Yvonne Baker and the Sensations;The Exciters;Gladys Knight And The Pips;Pips;Ruby And The Romantics;Bob B. Soxx And The Blue Jeans;The Majors;Baby Jane & The Rockabyes;Birdlegs & Pauline And Their Versatility Birds;The Sapphires;Patty & The Emblems;The Jewels;The Drew-Vels;The Ribbons;The Alley Cats;The Tunetoppers'),
m=L('Hank Ballard And The Midnighters;James Brown And The Famous Flames;Little Anthony And The Imperials;Maurice Williams & The Zodiacs;Nat Kendrick And The Swans;The Blue Notes;The Bluenotes;The Chimes;The Clovers;The Coasters;The Crests;The Crests featuring Johnny Mastro;The Drifters;The Five Satins;The Flamingos;The Heartbeats;The Miracles (featuring Bill "Smokey" Robinson);The Miracles;The Olympics;The Paradons;The Rays;The Rivieras;The Shells;The Temptations;The Videls;Collay & the Satellites;Donnie and The Dreamers;Herb Lance & The Classics;Little Caesar and The Romans;Mello-Kings;Nino & The Ebb Tides;Otis Williams And His Charms;Rochell And The Candles With Johnny Wyatt;Shep And The Limelites;The "5" Royales;The Blue Jays;The Capris;The Chanters;The Cleftones;The Corsairs Featuring Jay "Bird" Uzzell;The Delacardos;The Dreamlovers;Dreamlovers;The Dukays;Dukays;The Echoes;The Edsels;The Enchanters;The Flares;The G-Clefs;The Halos;The Harptones;The Impressions;The Jarmels;The Jive Five With Joe Rene And Orchestra;The Jive Five With Eugene Pitts;The Larks;The Ly - Dells;The Marathons;The Marcels;The Paragons;The Pentagons;The Preludes Five;The Sevilles;The Showmen;The Spinners;The Stereos;The Timetones;The Van Dykes;Van Dykes;The Velvets featuring Virgil Johnson;The Vibrations;The Wanderers;Valadiers;Nathaniel Mayer And The Fabulous Twilights;Ronnie and The Hi-Lites;The Contours;The Dells;The Duprees;The Duprees featuring Joey Vann;The Earls;The Emotions;The Excellents;The Falcons & Band (Ohio Untouchables);The Fiestas;The Isley Brothers;The Radiants;The Rivingtons;The Tams;The Valentinos;The Valentinos (The Lovers);The Volume\'s;Billy Abbott And The Jewels;Donald Jenkins & The Delighters;Garnet Mimms & The Enchanters;The Classics;The Five Du-Tones;The O\'Jays;The Tymes;Vito & The Salutations;The Devotions;The Monarchs;Four Tops;The Superbs;Wallace Brothers;Don Covay & The Goodtimers;Cookie And His Cupcakes;The Dynamics;The Furys'))
rows=[r for r in csv.DictReader(open(R+'billboard-utdata/hot-100-current.csv',encoding='utf-8')) if '1955'<=r['chart_week'][:4]<='1964']
rows.sort(key=lambda r:r['chart_week'])
seen=set();first={};E=C.defaultdict(C.Counter);A=C.defaultdict(lambda:C.defaultdict(set));N=C.defaultdict(C.Counter);tot=C.Counter();slot=C.defaultdict(C.Counter);st=C.Counter()
tag={}
for g,D in(('T',T),('B',B)):
    for s,names in D.items():
        for a in names: tag[a]=(g,s)
for r in rows:
    a=r['performer'];y=int(r['chart_week'][:4]); 
    if y>=1960: st[y]+=1; slot[y][tag.get(a)]+=1
    if (a,r['title']) in seen: continue
    seen.add((a,r['title']))
    new=a not in first; first.setdefault(a,y)
    if y<1960: continue
    tot[y]+=1
    if a in tag: E[y][tag[a]]+=1;A[y][tag[a]].add(a);N[y][tag[a]]+=new
pc=lambda c,g:' '.join(f'{s}:{c[g,s]}' for s in'wxm')+f" -> women {100*c[g,'w']/max(1,sum(c[g,s] for s in 'wxm')):.0f}%"
for g,n in(('T','TEEN POP vocal groups'),('B','R&B/SOUL/DOO-WOP vocal groups')):
    print('\n'+n)
    for y in range(1960,1965):
        print(y,'acts charting',pc({k:len(v) for k,v in A[y].items()} | {(g,s):len(A[y].get((g,s),())) for s in'wxm'},g),'| first-time',pc(C.Counter(N[y]),g),'| entries',pc(E[y],g))
print()
for y in range(1960,1965): 
    v=sum(E[y].values()); print(y,'vocal groups share of all entries %.1f%% (teen pop %.1f, r&b %.1f), weekly places %.1f%%'%(100*v/tot[y],100*sum(E[y]['T',s] for s in'wxm')/tot[y],100*sum(E[y]['B',s] for s in'wxm')/tot[y],100*sum(n for k,n in slot[y].items() if k)/st[y]))
