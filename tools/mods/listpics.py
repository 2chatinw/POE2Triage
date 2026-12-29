# list of pictures of the base items and of the crafting materials -> pics.json, then node fetchpics.js
import glob,os,re,io,json,sys,threading,queue,urllib.request,time
from bases import bases
from parse import load
OUT='pics'; os.makedirs(OUT,exist_ok=True)
S={}
for p in glob.glob('modraw/us_*.html'):
    n=os.path.basename(p)[3:-5]
    for x in bases(p): S[x['img']]=92
    d=load(p)
    if not d: continue
    t=open(p,encoding='utf-8').read()
    m=re.search(r'https://cdn\.poe2db\.tw/image/Art/2DItems/(?:Jewels|Relics|Currency/PrecursorTablets)/[^"\\]+\.webp',t)
    if n in('Diamond','Emerald','Ruby','Sapphire') or n.endswith('_Tablet') or n.endswith('_Relic'): S[m[0]]=92; S['#'+n]=m[0]
    for k,v in d.items():
        if isinstance(v,list):
            for m in v:
                a=re.search(r'src="([^"]+)"',(m.get('Name') or '') if isinstance(m,dict) else '')
                if a: S.setdefault(a[1],40)
    for k,v in d['config'].items():
        a=re.search(r'src="([^"]+)"',v.get('icon') or '') if isinstance(v,dict) else None
        if a and d.get(k): S.setdefault(a[1],40); S['@'+k]=a[1]
def fn(u): return re.sub(r'[^A-Za-z0-9]','_',u.split('/image/')[1].rsplit('.',1)[0].replace('Art/2DItems/','')).lower()+'.png'
json.dump({'size':{fn(u):S[u] for u in S if u[0] not in '#@'},'pic':{u:fn(u) for u in S if u[0] not in '#@'},'one':{k[1:]:fn(v) for k,v in S.items() if k[0]=='#'},'sect':{k[1:]:fn(v) for k,v in S.items() if k[0]=='@'}},open('pics.json','w'))
print(len(S))
