# full mod list + base items (th+en) -> <POE2Triage>/data/mods/mods.json and the pictures beside it
# {types:[[id,th,group,pic,[max prefix,max suffix],sockets,desecrate 0/1]], S:[text], P:[picture files], sect:{section:pic}, bases:{id:[[name,pic,level,[props th],[implicit th],[props en],[implicit en],+prefix,+suffix,sockets|0]]},
#  items:{id:{section:[[affix 1 prefix 2 suffix,th,en,[tags],[[level,weight,values th,name th,values en,name en,pic|-1],.. best first],[family],unique 0/1],..]}}}
import json,re,collections,sys,os,shutil
from bases import bases
from build_mods import build,num
o=build('modraw')
A={'str':'STR','dex':'DEX','int':'INT'}
N={'Amulets':('สร้อย','เครื่องประดับ'),'Rings':('แหวน','เครื่องประดับ'),'Belts':('เข็มขัด','เครื่องประดับ'),'Charms':('ของขลัง (Charm)','ขวดยา'),'Life_Flasks':('ขวดยาพลังชีวิต','ขวดยา'),'Mana_Flasks':('ขวดยามานา','ขวดยา'),
'Body_Armours':('เสื้อเกราะ','เสื้อเกราะ'),'Helmets':('หมวก','หมวก'),'Gloves':('ถุงมือ','ถุงมือ'),'Boots':('รองเท้า','รองเท้า'),
'Bucklers':('บัคเลอร์ (DEX)','โล่ และของมือซ้าย'),'Tower_Shields':('โล่สูง (STR)','โล่ และของมือซ้าย'),'Crest_Shields':('โล่สลักตรา (STR/INT)','โล่ และของมือซ้าย'),'Targes':('ทาร์จ (STR/DEX)','โล่ และของมือซ้าย'),'Foci':('โฟกัส (INT)','โล่ และของมือซ้าย'),'Quivers':('ซองธนู','โล่ และของมือซ้าย'),
'Wands':('ไม้กายสิทธิ์','อาวุธมือเดียว'),'Sceptres':('คทา','อาวุธมือเดียว'),'Daggers':('มีด','อาวุธมือเดียว'),'Claws':('กรงเล็บ','อาวุธมือเดียว'),'Flails':('ลูกตุ้ม','อาวุธมือเดียว'),'Spears':('หอก','อาวุธมือเดียว'),'One_Hand_Axes':('ขวานมือเดียว','อาวุธมือเดียว'),'One_Hand_Maces':('กระบองมือเดียว','อาวุธมือเดียว'),'One_Hand_Swords':('ดาบมือเดียว','อาวุธมือเดียว'),'Traps':('กับดัก','อาวุธมือเดียว'),
'Staves':('ไม้พลอง (Staff)','อาวุธสองมือ'),'Quarterstaves':('ไม้พลองวรยุทธ์ (Quarterstaff)','อาวุธสองมือ'),'Bows':('ธนู','อาวุธสองมือ'),'Crossbows':('หน้าไม้','อาวุธสองมือ'),'Talismans':('เครื่องราง (Talisman)','อาวุธสองมือ'),'Two_Hand_Axes':('ขวานสองมือ','อาวุธสองมือ'),'Two_Hand_Maces':('กระบองสองมือ','อาวุธสองมือ'),'Two_Hand_Swords':('ดาบสองมือ','อาวุธสองมือ'),
'Ruby':('Ruby','จิวเวล'),'Emerald':('Emerald','จิวเวล'),'Sapphire':('Sapphire','จิวเวล'),'Diamond':('Diamond','จิวเวล'),'Strongbox':('หีบสมบัติ (Strongbox)','แผนที่')}
def nm(n):
    if n in N: return N[n]
    m=re.match(r'(.*?)((?:_(?:str|dex|int))+)$',n)
    if m: return ('%s (%s)'%(N[m[1]][0],'/'.join(A[x] for x in m[2][1:].split('_'))),N[m[1]][1])
    G={'Abyss':'อะบิส','Breach':'บรีช','Delirium':'เดลิเรียม','Expedition':'กองสำรวจ','Irradiated':'อาบรังสี','Overseer':'ผู้คุม','Ritual':'พิธีกรรม','Temple':'วิหาร','Amphora':'โถ','Coffer':'กำปั่น','Incense':'ธูป','Seal':'ตรา','Tapestry':'พรม','Urn':'ไห','Vase':'แจกัน'}
    if n.endswith('_Tablet'): return ('แผ่นหิน'+G[n[:-7]],'แผนที่')
    if n.endswith('_Relic'): return (G[n[:-6]]+'ตกทอด','ของตกทอด (Relic)')
    raise SystemExit('no name '+n)

S=[];ix={}
def s(t):
    if t not in ix: ix[t]=len(S); S.append(t)
    return ix[t]
J=json.load(open('pics.json')); P=[]; px={}
def pic(f):
    if f is None: return -1
    if f not in px: px[f]=len(P); P.append(f)
    return px[f]
def vals(t): return ' / '.join(re.sub(r'^\+?\(?|\)$','',x).replace('(','').strip() for x in num.findall(t))
def name(t): return num.sub(lambda m:('+' if m[0][0]=='+' else '')+'#',t)
order=['เครื่องประดับ','หมวก','เสื้อเกราะ','ถุงมือ','รองเท้า','โล่ และของมือซ้าย','อาวุธมือเดียว','อาวุธสองมือ','จิวเวล','ขวดยา','แผนที่','ของตกทอด (Relic)']
LIM={'จิวเวล':[2,2],'ขวดยา':[1,1],'ของตกทอด (Relic)':[1,1]}
items={}; types=[]; B={}; odd=[]
def allow(l,w):
    m=re.search(r'([+-]\d+) '+w+' Modifiers? allowed',l); return int(m[1]) if m else 0
for n,i in o.items():
    th,g=nm(n); it={}
    for sec,gs in i['sect'].items():
        L=[]
        for x in gs:
            ts=sorted(x['t'],key=lambda t:-t['l']); one=len(ts)==1
            if name(ts[0]['th']).count('#')!=name(ts[0]['en']).count('#') and not one: odd.append((n,sec,ts[0]['th'],ts[0]['en']))
            hide=sec.startswith('corrup')
            # "Strength, Dexterity or Intelligence" stands three times, once for each family: the item gets one of them
            if x['f'] in ('Strength','Dexterity','Intelligence','PercentageStrength','PercentageDexterity','PercentageIntelligence'):
                w=x['f'].replace('Percentage','')
                for t in ts:
                    if 'Strength, Dexterity or Intelligence' in t['en']: t['en']=t['en'].replace('Strength, Dexterity or Intelligence',w); t['th']=re.sub('Strength, Dexterity หรือ Intelligence',w,t['th']); t['nt']+=' · สุ่มได้ 1 ใน 3 (STR / DEX / INT)'; t['n']+=' · one of STR / DEX / INT at random'; assert 'หรือ' not in t['th'],t['th']
            L.append([int(x['a']),s(ts[0]['th'] if one else name(ts[0]['th'])),s(ts[0]['en'] if one else name(ts[0]['en'])),[s(a) for a in dict.fromkeys(x['tags'])],
                [[t['l'],t['w'],s(vals(t['th'])),s('' if hide else t['nt']),s(vals(t['en'])),s('' if hide else t['n']),pic(J['pic'].get(t['pic']) if t['pic'] else None)] for t in ts],[s(f) for f in x['f'].split('/')],1 if any(t['u'] for t in ts) else 0])
        it[sec]=L
    items[n]=it
    a,b=bases('modraw/us_%s.html'%n),bases('modraw/th_%s.html'%n); R=[]
    cl=lambda l:re.sub(r'[{}]','',l).replace('\n',' ')
    for x,y in zip(a,b):
        assert x['id']==y['id']
        P2=lambda z:[cl(l) for c,l in z['l'] if c=='property' and 'Base Movement' not in l and ('ระยะของอาวุธ' not in l and 'Weapon Range' not in l)]+[cl(l) for c,l in z['l'] if c=='requirements']
        I=lambda z:[cl(q) for c,l in z['l'] if c=='implicitMod' for q in (l.split('\n') if 'allowed' in l or 'ได้สูงสุด' in l else [l])]
        lv=re.search(r'Level (\d+)',' '.join(l for c,l in x['l'] if c=='requirements')); im=' '.join(I(x))
        so=re.search(r'Has (\d+) Sockets',im); so=int(so[1]) if so else -1 if 'to maximum Sockets' in im else 0
        R.append([x['n'],pic(J['pic'][x['img']]),int(lv[1]) if lv else 0,P2(y),I(y),P2(x),I(x),allow(im,'Prefix'),allow(im,'Suffix'),so])
    if not R and n in J['one']: R=[[{'Diamond':'Diamond','Emerald':'Emerald','Ruby':'Ruby','Sapphire':'Sapphire'}.get(n,n.replace('_',' ')),pic(J['one'][n]),0,[],[],[],[],0,0,0]]
    B[n]=R
    eq=g in order[:8]; two=g=='อาวุธสองมือ' or n.startswith('Body')
    pl=[r for r in R if not re.match('Runeforged|Runemastered',r[0])]; best=max(pl,key=lambda r:r[2]) if pl else None
    types.append([n,th,g,best[1] if best else -1,LIM.get(g,[3,3] if eq else [2,2]),(2 if two else 1) if any(k in it for k in('Rune','SoulCore')) else 0,1 if eq or g=='จิวเวล' else 0])
types.sort(key=lambda t:(order.index(t[2]),t[1]))
OUT=sys.argv[1]; os.makedirs(OUT,exist_ok=True)
json.dump({'types':types,'S':S,'P':P,'sect':{k:pic(v) for k,v in J['sect'].items()},'bases':B,'items':items},open(OUT+'/mods.json','w',encoding='utf-8'),ensure_ascii=False,separators=(',',':'))
for f in P: shutil.copyfile('pics/'+f,OUT+'/'+f)
print(len(types),'types',len(S),'texts',len(P),'pictures',os.path.getsize(OUT+'/mods.json')); print('different number of values th/en:',len(odd),odd[:5])
print('values in another order:',sum(1 for i in items.values() for L in i.values() for g in L for t in g[4] if S[t[2]]!=S[t[4]]))
