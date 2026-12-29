import re,json,glob,os,html,sys,collections
def load(p):
    t=open(p,encoding='utf-8').read(); i=t.find('new ModsView(')
    if i<0: return None
    return json.JSONDecoder().raw_decode(t[i+13:])[0]
def txt(s):
    s=re.sub(r'<br\s*/?>','\n',s); s=re.sub(r'<[^>]+>','',s); s=html.unescape(s).replace('\u2014','–')
    return '\n'.join(re.sub(r'\s+',' ',x).strip() for x in s.split('\n') if x.strip())
if __name__=='__main__':
    cats=collections.Counter(); 
    for p in sorted(glob.glob('modraw/us_*.html')):
        d=load(p); n=os.path.basename(p)[3:-5]
        if not d: print('NONE',n); continue
        c={k:len(v) for k,v in d.items() if isinstance(v,list) and v}
        cats.update(c); q='modraw/th_'+n+'.html'
        same='-'
        if os.path.exists(q):
            e=load(q); same=e and {k:len(v) for k,v in e.items() if isinstance(v,list) and v}==c
        print(n,same,c)
    print(cats)
    d=load('modraw/us_Body_Armours_int.html')
    for k in d:
        if isinstance(d[k],list) and d[k]: 
            x=dict(d[k][0]); x.pop('hover',0); print('\n##',k,txt(x.get('str','')),json.dumps(x)[:700])
    print(d['gen'],d['config'],d['opt'])
