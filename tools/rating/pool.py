import re,json,html,sys
sys.stdout.reconfigure(encoding='utf-8')
T=r'D:\ClaudeProduct\POE2Triage\data\\'
cats=[(c[0],re.compile(c[2],re.I)) for c in json.load(open(T+'categories.json',encoding='utf8'))]
NEW=[('armele','applies to Elemental Damage'),('defl','as (extra )?Deflection|Deflection Rating'),('lvltrap','Level of all Trap'),('arrow','additional Arrow'),('esrate','Energy Shield Recharge')]
cats+=[(a,re.compile(b,re.I)) for a,b in NEW]
def clean(s):
    s=re.sub(r'<br\s*/?>','\n',s); s=html.unescape(re.sub(r'<[^>]+>','',s))
    return [re.sub(r'\s+',' ',l).strip() for l in s.split('\n') if l.strip()]
def norm(l):
    l=re.sub(r'\([-\d.]+[^\d)]{1,3}[-\d.]+\)','#',l); return re.sub(r'\d+(\.\d+)?','#',l)
def catof(lines):
    o=[]
    for l in lines:
        for c,r in cats:
            if c not in o and r.search(norm(l)): o.append(c)
    return o
SL={'Rings':'ring','Amulets':'amulet','Belts':'belt','Boots_int':'boots','Boots_dex':'boots','Boots_str':'boots','Gloves_int':'gloves','Gloves_dex':'gloves','Gloves_str':'gloves','Helmets_int':'helmet','Helmets_dex':'helmet','Helmets_str':'helmet','Body_Armours_int':'body','Body_Armours_dex_int':'body','Body_Armours_str':'body','Daggers':'dagger','Two_Hand_Swords':'two-hand-sword','Bows':'bow','Quivers':'quiver','Sceptres':'sceptre','Staves':'staff','Wands':'wand','Foci':'focus','Crossbows':'crossbow','Quarterstaves':'warstaff','Spears':'spear'}
pool={}
for p in SL:
    t=open(f'db/{p}.html',encoding='utf8',errors='replace').read()
    d,_=json.JSONDecoder().raw_decode(t[t.find('new ModsView(')+13:])
    fam={}
    for m in d['normal']:
        if m['ModGenerationTypeID'] not in('1','2'): continue
        L=clean(m['str']); k=(m['ModGenerationTypeID'],'|'.join(m['ModFamilyList']),re.sub(r'#','',norm(' / '.join(L))))
        fam.setdefault(k,[]).append((int(m['Level']),int(m['DropChance'] or 0),L))
    out=[]
    for (g,f,_),v in fam.items():
        v.sort(key=lambda x:-x[0]); out.append(dict(gen='P' if g=='1' else 'S',fam=f,cats=catof(v[0][2]),text=norm(' / '.join(v[0][2])),tiers=[(a,b) for a,b,_ in v]))
    pool[p]=out
json.dump(dict(slot=SL,pool=pool),open('pool.json','w',encoding='utf8'),ensure_ascii=False)
if __name__=='__main__':
    for p in('Rings','Boots_str','Gloves_dex','Daggers'):
        print('==',p)
        for f in pool[p]: print(f['gen'],f['fam'],f['cats'],f['text'][:70],len(f['tiers']),sum(w for l,w in f['tiers'] if l<=80),f['tiers'][0])
