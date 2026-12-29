import json,glob,os,re,collections,sys
from parse import load,txt
SECT=['normal','desecrated','essence','perfect_essence','bloodmark','breach_otherworldly','breach_minion','breach_caster','corrupted','corruption_upgrade','liquid','soul','chronomancy','marksman','decay','destruction','berserking','rotmother','Rune','SoulCore','UniqueRune','Idol','AbyssalEye','CongealedMist','bonded']
num=re.compile(r'[+-]?\(?-?\d[\d.,]*(?:[–-]-?\d[\d.,]*\))?')
def tmpl(s): return num.sub('#',s)
def build(raw):
    out={}
    for p in sorted(glob.glob(raw+'/us_*.html')):
        n=os.path.basename(p)[3:-5]; q=raw+'/th_'+n+'.html'
        d,e=load(p),load(q)
        if not d or not e: print('skip',n); continue
        it={'name':txt(e['baseitem'].get('cn','')) if isinstance(e['baseitem'],dict) else n,'sect':{}}
        for s in d:
            if not isinstance(d[s],list) or not d[s] or s in('ids',): continue
            if s not in SECT: print('NEW SECTION',n,s,len(d[s]))
            groups=collections.OrderedDict()
            assert len(d[s])==len(e[s]),(n,s)
            for a,b in zip(d[s],e[s]):
                assert a.get('Level')==b.get('Level') and a.get('ModFamilyList')==b.get('ModFamilyList') and a.get('ModGenerationTypeID')==b.get('ModGenerationTypeID'),(n,s,a,b)
                en,th=txt(a['str']),txt(b['str'])
                key=(str(a['ModGenerationTypeID']),'/'.join(a['ModFamilyList']),tmpl(en))
                g=groups.setdefault(key,{'a':key[0],'f':key[1],'tags':[txt(x) for x in b.get('mod_no',[])],'tagsEn':[txt(x) for x in a.get('mod_no',[])],'t':[]})
                g['t'].append({'n':txt(a['Name']),'nt':txt(b['Name']),'pic':(re.search(r'src="([^"]+)"',a['Name'] or '') or [0,None])[1],'u':1 if a.get('Unique') else 0,'l':int(a['Level']),'w':int(a.get('DropChance') or 0),'en':en,'th':th})
            it['sect'][s]=list(groups.values())
        out[n]=it
    return out
if __name__=='__main__':
    o=build('modraw'); json.dump(o,open('mods-full.json','w',encoding='utf-8'),ensure_ascii=False)
    print(len(o),'types',sum(len(g['t']) for i in o.values() for s in i['sect'].values() for g in s),'rows',os.path.getsize('mods-full.json'))
    th=re.compile('[\u0e00-\u0e7f]'); no=collections.Counter()
    for n,i in o.items():
        for s,gs in i['sect'].items():
            for g in gs:
                for t in g['t']:
                    if not th.search(t['th']): no[t['th']]+=1
    print('no Thai text:',len(no),no.most_common(25))
    for g in o['Gloves_int']['sect']['normal']:
        ts=g['t']; print(g['a'],g['f'],len(ts),[ (t['l'],t['w']) for t in ts], ts[-1]['th'].replace('\n',' | '),'||',ts[-1]['en'].replace('\n',' | '),g['tags'])
    for s in o['Gloves_int']['sect']:
        print('##',s,len(o['Gloves_int']['sect'][s])); 
        if s!='normal': 
            for g in o['Gloves_int']['sect'][s][:4]: print('  ',g['a'],g['t'][-1])
