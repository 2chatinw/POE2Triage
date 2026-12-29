import re,sys,time,urllib.request,os,threading
src=open(sys.argv[1],encoding='utf-8').read(); out=sys.argv[2]
names=sorted(set(re.findall(r'href="(?:/us/)?([A-Z][A-Za-z_]+(?:_(?:str|dex|int))*)#ModifiersCalc',src)))
def run(l):
    for n in names:
        p=os.path.join(out,l+'_'+n+'.html')
        if os.path.exists(p): continue
        for k in range(3):
            try:
                r=urllib.request.Request('https://poe2db.tw/%s/%s'%(l,n),headers={'User-Agent':'poe2-triage/1.0 (personal tool)'})
                b=urllib.request.urlopen(r,timeout=40).read(); open(p,'wb').write(b); break
            except Exception as e:
                print(l,n,e,flush=True); time.sleep(5)
        time.sleep(1)
ts=[threading.Thread(target=run,args=(l,)) for l in('us','th')]
[t.start() for t in ts];[t.join() for t in ts]
print('done',len(names),len(os.listdir(out)))
