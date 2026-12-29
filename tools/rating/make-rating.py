# -*- coding: utf-8 -*-
# Turns what people really wear (moba.json = 659 rares from 33 public 1.0 guides, ninja.json = poe.ninja class pages, level 90-95)
# compared with what drops at random (pool.json = mod weights) into data\slots.json weights + data\market.json.  Run: python tools/rating/make-rating.py
import json,os,sys,collections,random
sys.stdout.reconfigure(encoding='utf-8')
H=os.path.dirname(os.path.abspath(__file__)); os.chdir(H); sys.path.insert(0,H); import ana
DATA=os.path.join(H,'..','..','data')
old=json.load(open(os.path.join(H,'slots-before.json'),encoding='utf8'))
pop={c:v['found'] for c,v in ana.N.items() if c!='ALL'}
end=[i for i in ana.items if i['end']]
GROUP={'ring':['ring'],'amulet':['amulet'],'belt':['belt'],'boots':['boots'],'gloves':['gloves'],'helmet':['helmet'],'body':['body-armour'],'melee':['dagger','two-hand-sword'],'ranged':['bow','crossbow'],'quiver':['quiver']}
FIX={'physf':'atkf','elef':'atkf'}   # guide writers pick the weapon version of "adds damage" on rings and gloves
def usage(slots,armour):
    its=[i for i in end if i['slot'] in slots]; cc=collections.Counter(i['cls'] for i in its); W={id(i):pop[i['cls']]/cc[i['cls']] for i in its}; tot=sum(W.values())
    use=collections.Counter(); dr=collections.Counter(); rng=random.Random(1); K=3000
    for i in its:
        for c in {FIX.get(c,c) if armour else c for _,t,cs,_ in i['m'] if t<=4 for c in cs}: use[c]+=.5*W[id(i)]/tot+.5/len(its)
    for _ in range(K):
        for c in {c for _,t,cs,_ in ana.drop(rng.choice(slots),80,rng) if t<=4 for c in cs}: dr[c]+=1/K
    return len(its),{c:(use[c],dr[c],use[c]/max(dr[c],.004)) for c in set(use)|set(dr)}
def weight(u,l): return 3 if u>=.2 and l>=4 else 2 if (u>=.35 and l>=1.2) or (u>=.3 and l>=1.5) or (u>=.1 and l>=3) else 1 if u>=.1 and l>=.7 else 0
# spell and minion players are few among the guides (Infernalist mostly): their mods keep a hand-set weight; Engine lets only one side count per item
HAND={'ring':{'resall':2,'cs':2,'mana':1,'attrall':1,'pctpool':2},'amulet':{'resall':2,'lvlall':3,'lvlspell':3,'lvlmin':2,'lvltrap':2,'cs':1,'mana':1,'attrall':1,'critd':1,'pctpool':2},'gloves':{'critd':1,'lvltrap':2,'attr':1},
 'helmet':{'lvlmin':2,'lvlall':3,'mana':1},'body':{'lvlall':3,'pctpool':2,'es':2,'esrate':1},'melee':{'critd':2,'extra':2,'eleatk':1},'ranged':{'crit':2,'critd':2,'lvltrap':3,'arrow':2,'extra':2,'eleatk':1},'quiver':{'crit':1,'critd':1,'arrow':2},'boots':{'es':2}}
rep={}; new={}
for s,d in old.items():
    n=json.loads(json.dumps(d))
    if s in GROUP:
        k,U=usage(GROUP[s],s not in('melee','ranged')); rep[s]={'n':k,'mods':{c:[round(100*u,1),round(100*r,1),round(l,1)] for c,(u,r,l) in U.items()}}
        w={c:weight(u,l) for c,(u,_,l) in U.items()}
        for c,v in HAND.get(s,{}).items(): w[c]=max(v,w.get(c,0))
        n['w']={c:v for c,v in sorted(w.items(),key=lambda x:(-x[1],x[0])) if v}
        n['craft']={c:t for c,t in d['craft'].items() if n['w'].get(c)}
    new[s]=n
# off-hands and caster weapons: too few examples (12 and 19), so the old weights stay, plus the new groups
new['off']['w'].update(armele=1,defl=1); new['off']['w']['attr']=1
new['caster']['w']['mana']=1
json.dump(new,open(os.path.join(DATA,'slots.json'),'w',encoding='utf8'),ensure_ascii=False,indent=1)
json.dump(rep,open('usage.json','w',encoding='utf8'),ensure_ascii=False,indent=0)
A=ana.N['ALL']['items']; sq=ana.N['Knight']['last'].get('Rare Quarterstaff',0)*pop['Knight']/ana.N['ALL']['found']
g=lambda k:A.get('Rare '+k,0)
use=[('Quarterstaves|ไม้พลองวรยุทธ์',round(g('Quarterstaff')+sq,1)),('Spears|หอก',g('Spear')),('Bucklers|บัคเลอร์',g('Buckler')),('Claws|กรงเล็บ',g('Claw')),('Flails|ลูกตุ้ม',g('Flail')),('Axes|ขวาน',g('Two Handed Axe')+g('One Handed Axe')),('Talismans|เครื่องราง',g('Talisman')),
 ('One Hand Swords|ดาบมือเดียว',g('One Handed Sword')),('Traps|กับดัก',g('Trap')),('Two Hand Swords|ดาบ',g('Two Handed Sword')),('Daggers|มีด',g('Dagger')),('Crossbows|หน้าไม้',g('Crossbow')),('Bows|^ธนู$',g('Bow')),
 ('Rings|แหวน',g('Ring')),('Amulets|สร้อย',g('Amulet')),('Belts|เข็มขัด',g('Belt')),('Boots|รองเท้า',g('Boots')),('Gloves|ถุงมือ',g('Gloves')),('Helmets|หมวก',g('Helmet')),('Body Armours|เสื้อเกราะ',g('Body Armour'))]
# a base worn by 10%+ of the examples of its slot: its implicit is wanted too
bases={}
for s in('ring','amulet','belt','boots','gloves','helmet','body-armour','dagger','two-hand-sword','bow'):
    its=[i for i in end if i['slot']==s]; c=collections.Counter(i['base'].replace('Runeforged ','').replace('Runemastered ','') for i in its)
    for b,k in c.items():
        if k/len(its)>=.10 and k>=5: bases[b]=round(100*k/len(its))
json.dump({'few':3,'use':use,'bases':bases,
 'sides':{'attack':['atkf','as','lvlatk','lvltrap','physp','physf','elef','eleatk','acc','proj','arrow'],'spell':['cs','spell','lvlspell','eled'],'minion':['lvlmin','minion']}},open(os.path.join(DATA,'market.json'),'w',encoding='utf8'),ensure_ascii=False,indent=1)
for s in GROUP: print(s,rep[s]['n'],new[s]['w'])
print(use);print(bases)
