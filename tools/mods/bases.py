import re,glob,os,json,html
from parse import txt
SPL=re.compile(r'<div class="col">')
def cls(x): return [(c,txt(b)) for c,b in re.findall(r'<div class="(property|requirements|implicitMod|enchantMod|explicitMod)[^"]*">(.*?)</div>(?=<|$)',x,re.S)]
def bases(p):
    t=open(p,encoding='utf-8').read()
    t=t.split('<footer')[0]
    panes=re.split(r'(?=<div[^>]*class="tab-pane|<div[^>]*id="[^"]*"[^>]*class="tab-pane)',t); best=[]
    for seg in panes:
        i=re.search(r'id="([^"]+)"',seg[:200]); i=i[1] if i else ''
        if 'Ref' in i or 'Unique' in i or 'ยูนิค' in i: continue
        out=[]
        for x in SPL.split(seg)[1:]:
            a=re.search(r'<a class="whiteitem ([^"]*)"[^>]*href="([^"]+)"><img[^>]*src="([^"]+)"',x)
            n=re.search(r'<a class="whiteitem[^>]*href="[^"]+">([^<]+)</a>',x)
            if a and n: out.append(dict(id=a[2],cls=a[1],img=a[3],n=html.unescape(n[1]),l=cls(x[n.end():])))
        if len(out)>len(best) and re.search('Item|ไอเทม',i): best=out
    return best
if __name__=='__main__':
    z=[]
    for p in sorted(glob.glob('modraw/us_*.html')):
        n=os.path.basename(p)[3:-5]; a=bases(p); b=bases(p.replace('us_','th_')); 
        if not a: z.append(n); continue
        ok=[x['id'] for x in a]==[x['id'] for x in b]
        print(n,len(a),len(b),'' if ok else 'DIFF', b[-1]['n'] if b else '', b[-1]['l'] if b and len(a)<30 else '')
    print('NONE',z)
