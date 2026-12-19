import struct, os, sys
def imports(path):
    d=open(path,'rb').read()
    pe=struct.unpack_from('<I',d,0x3c)[0]
    nsec=struct.unpack_from('<H',d,pe+6)[0]; optsz=struct.unpack_from('<H',d,pe+20)[0]
    opt=pe+24; magic=struct.unpack_from('<H',d,opt)[0]
    ddir=opt+(96 if magic==0x10b else 112)
    rva=struct.unpack_from('<I',d,ddir+8)[0]
    secs=[]; so=opt+optsz
    for i in range(nsec):
        va,vs,ra=struct.unpack_from('<III',d,so+i*40+12)[0],struct.unpack_from('<I',d,so+i*40+8)[0],struct.unpack_from('<I',d,so+i*40+20)[0]
        secs.append((va,vs,ra))
    def off(r):
        for va,vs,ra in secs:
            if va<=r<va+max(vs,1): return r-va+ra
    out=[]; o=off(rva)
    if o is None: return out
    while True:
        name_rva=struct.unpack_from('<I',d,o+12)[0]
        if name_rva==0: break
        no=off(name_rva); e=d.index(b'\0',no); out.append(d[no:e].decode())
        o+=20
    return out
root=sys.argv[1]; seen=set(); q=['tesseract.exe']
while q:
    f=q.pop()
    for n in imports(os.path.join(root,f)):
        if os.path.exists(os.path.join(root,n)) and n not in seen: seen.add(n); q.append(n)
tot=sum(os.path.getsize(os.path.join(root,x)) for x in seen|{'tesseract.exe'})
print(' '.join(sorted(seen))); print('MB', round(tot/1e6,1))
