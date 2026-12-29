import json,re,random,collections,sys
sys.stdout.reconfigure(encoding='utf-8')
D=json.load(open('pool.json',encoding='utf8'));POOL=D['pool'];SL=D['slot']
items=json.load(open('moba.json',encoding='utf8'));N=json.load(open('ninja.json',encoding='utf8'))
# slug (without level) -> groups; first match wins
M=[(r'^MovementVelocity',['ms']),(r'^IncreasedLife$',['life']),(r'^MaximumLifeIncrease|^MaximumManaIncrease|^EssenceBreach|SoulInfluenceIncreasedLifeAndMana',['pctpool']),
(r'GlobalDefences|AllDefences|FromEquippedBody',['defp']),(r'^IncreasedEnergyShieldPercent|^IncreasedEvasionRatingPercent|^IncreasedPhysicalDamageReductionRatingPercent|^AlloyLocalWard',['defp']),
(r'^Local(Increased)?(Armour|Evasion|EnergyShield).*AndLife',['defp','life']),(r'^LocalIncreasedEnergyShieldAndMana|^LocalIncreasedArmourAndMana',['defp','mana']),(r'^LocalIncreasedEvasionAndBase|^LocalIncreasedEvasionAndEnergyShieldAndBase|^LocalIncreasedEnergyShieldAndBase',['defp','deff']),
(r'^Local(Increased)?(Armour|Evasion|EnergyShield).*StunThreshold',['defp']),(r'^LocalIncreased(EnergyShieldPercent|EvasionRatingPercent|PhysicalDamageReductionRatingPercent|EvasionAndEnergyShield|ArmourAndEvasion|ArmourAndEnergyShield)$',['defp']),
(r'^LocalBase|^IncreasedEvasionRating$|^IncreasedPhysicalDamageReductionRating$|^LocalIncreasedEvasionRating$|^LocalIncreasedPhysicalDamageReductionRating$',['deff']),(r'^(Local)?IncreasedEnergyShield$',['es']),
(r'ChaosResistance$',['chaos','res']),(r'^ChaosResist',['chaos']),(r'^(Fire|Cold|Lightning)Resist',['res']),(r'^AllResistances',['resall']),(r'^AllAttributes',['attrall']),(r'^(Strength|Dexterity|Intelligence)$|SuffixStrengthAnd|SuffixDexterityAnd|^AssassinCoinPrefix(Str|Dex|Int)|^EssencePercentStrength',['attr']),(r'^AssassinCoinPrefix(Fire|Cold|Lightning)',['res']),
(r'Spirit(Percent|AndMana)?$|^IncreasedSpirit',['spirit']),(r'^IncreasedMana',['mana']),(r'ManaRegeneration',['manareg']),(r'^LifeRegeneration',['lifereg']),(r'^ItemFoundRarity',['rarity']),
(r'NearbyAllies|AuraEffect',['ally']),(r'AttackSpeed',['as']),(r'CastSpeed',['cs']),(r'PercentAndAccuracy',['physp','acc']),(r'^LocalIncreasedPhysicalDamagePercent',['physp']),(r'^LocalAddedPhysical',['physf']),(r'^LocalAdded',['elef']),(r'^Added',['atkf']),
(r'^Global(Melee|Projectile)Skill|^EssenceAttackSkillLevel',['lvlatk']),(r'^GlobalTrap',['lvltrap']),(r'^GlobalMinion',['lvlmin']),(r'^Global.*Spell',['lvlspell']),(r'SpellDamageGained|AsExtra|DamageAsChaos|asExtra',['extra']),(r'SpellDamage',['spell']),
(r'^(Fire|Cold|Lightning|Chaos|Physical)Damage(Percent|Prefix)',['eled']),(r'WeaponElementalDamage',['eleatk']),(r'^JewelMinion|^Minion|MinionDamage',['minion']),(r'CriticalStrikeChance|CriticalHitChance',['crit']),(r'Critical.*Multiplier',['critd']),(r'^(Life|Mana)Leech',['leech']),
(r'^LocalIncreasedAccuracy|^IncreasedAccuracy|^LightRadiusAndAccuracy',['acc']),(r'^LocalBlock',['block']),(r'ProjectileSpeed|DamageWithBows',['proj']),(r'^Belt|Flask|Charm',['flask']),(r'Gain(ed|Per)|OnKill|onKill',['onhit']),(r'^ArmourApplies|ArmourAppliesToChaos',['armele']),(r'Deflection',['defl']),(r'AdditionalArrow',['arrow']),(r'EnergyShieldRecharge',['esrate'])]
M=[(re.compile(a),b) for a,b in M]
def split(s):
    m=re.match(r'^(.*?)(\d+)?_*$',s); return m[1],int(m[2] or 0)
unk=collections.Counter()
def cof(s):
    b,_=split(s)
    for r,c in M:
        if r.search(b): return c
    unk[b]+=1; return []
PG={}
for p,s in SL.items(): PG.setdefault({'body':'body-armour'}.get(s,s),[]).append(p)
NT={}   # number of tiers per slot, group-set, gen
for s,ps in PG.items():
    for p in ps:
        for f in POOL[p]:
            k=(s,f['gen'],tuple(f['cats'])); NT[k]=max(NT.get(k,0),len(f['tiers']))
def tier(slot,gen,s):
    b,n=split(s); c=cof(s)
    if re.search('Abyss|Essence|Alloy|Conquerors|SoulInfl|Marksman|AssassinCoin|Berserk',b): return 1,c
    k=NT.get((slot,gen,tuple(c))) or NT.get((slot,gen,tuple(c[:1]))) or 8
    if n==0: return 3,c
    return max(1,k-n+1),c
def conv(i):
    o=[]
    for g,l in(('P',i['pre']),('S',i['suf'])):
        for s in l:
            t,c=tier(i['slot'],g,s); o.append((g,t,c,s))
    return o
for i in items:
    i['m']=conv(i); ts=[t for _,t,_,_ in i['m']]
    i['end']=len(ts)>=3 and sum(t<=4 for t in ts)*2>=len(ts)
def drop(slot,ilvl,rng):
    p=rng.choice(PG[slot]); fam=POOL[p]; n=rng.choices([4,5,6],[8,3,1])[0]; used=set();out=[];cnt={'P':0,'S':0}
    for _ in range(n):
        c=[(f,t,w) for f in fam if cnt[f['gen']]<3 and f['fam'] not in used for t,(l,w) in enumerate(f['tiers'],1) if l<=ilvl and w]
        if not c: break
        f,t,_=rng.choices(c,[x[2] for x in c])[0]; used.add(f['fam']);cnt[f['gen']]+=1; out.append((f['gen'],t,f['cats'],f['text']))
    return out
if __name__=='__main__':
    end=[i for i in items if i['end']]; print(len(end),collections.Counter(i['src'] for i in end),collections.Counter(i['slot'] for i in end))
    print('unk',unk.most_common(40))
    pop={c:v['found'] for c,v in N.items() if c!='ALL'}
    rng=random.Random(1);RES={}
    for slot in PG:
        its=[i for i in end if i['slot']==slot]
        if len(its)<4: continue
        cc=collections.Counter(i['cls'] for i in its); W={id(i):pop[i['cls']]/cc[i['cls']] for i in its}; tot=sum(W.values())
        # damp: mean of class-weighted and plain share, few guides per class
        use=collections.Counter();dr=collections.Counter();K=3000
        for i in its:
            for c in {c for _,t,cs,_ in i['m'] if t<=4 for c in cs}: use[c]+=.5*W[id(i)]/tot+.5/len(its)
        for _ in range(K):
            for c in {c for _,t,cs,_ in drop(slot,80,rng) if t<=4 for c in cs}: dr[c]+=1/K
        RES[slot]={c:(round(100*use[c]),round(100*dr[c],1),round(use[c]/max(dr[c],.004),1)) for c in set(use)|set(dr)}
        print('\n##',slot,len(its),dict(cc)); print(' '.join(f'{c}:{u}/{d}/x{l}' for c,(u,d,l) in sorted(RES[slot].items(),key=lambda x:-x[1][0]) if u>=3 or d>=15))
    json.dump(RES,open('res.json','w'))
    # pairs
    for slot in RES:
        c2=collections.Counter(); n=0
        for i in end:
            if i['slot']!=slot: continue
            n+=1; cs=sorted({c for _,t,x,_ in i['m'] if t<=4 for c in x})
            for a in range(len(cs)):
                for b in range(a+1,len(cs)): c2[cs[a]+'+'+cs[b]]+=1
        print(slot,n,c2.most_common(10))
    print('unk',unk.most_common(60))
