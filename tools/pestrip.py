# drop the debug sections (names "/N", DWARF) from the end of a MinGW PE file; everything the loader uses stays as it was
import struct, sys
src, dst = sys.argv[1], sys.argv[2]
d = bytearray(open(src, 'rb').read())
pe = struct.unpack_from('<I', d, 0x3c)[0]
nsec = struct.unpack_from('<H', d, pe + 6)[0]; optsz = struct.unpack_from('<H', d, pe + 20)[0]
opt = pe + 24; magic = struct.unpack_from('<H', d, opt)[0]; salign = struct.unpack_from('<I', d, opt + 32)[0]
so = opt + optsz
secs = []
for i in range(nsec):
    s = so + i * 40
    secs.append(dict(name=bytes(d[s:s + 8]).rstrip(b'\0'), vs=struct.unpack_from('<I', d, s + 8)[0], va=struct.unpack_from('<I', d, s + 12)[0],
                     rs=struct.unpack_from('<I', d, s + 16)[0], rp=struct.unpack_from('<I', d, s + 20)[0], ch=struct.unpack_from('<I', d, s + 36)[0]))
first = next(i for i, x in enumerate(secs) if x['name'].startswith(b'/'))
assert all(x['name'].startswith(b'/') for x in secs[first:]), 'debug sections not all at the end'
keep = secs[:first]
end = max(x['rp'] + x['rs'] for x in keep)
assert all(x['rp'] >= end for x in secs[first:] if x['rs']), 'debug data not after the kept data'
ddir = opt + (96 if magic == 0x10b else 112)
# certificate table would sit at the end of the file: refuse if present
cert = struct.unpack_from('<II', d, ddir + 4 * 8)
if cert[1]: assert cert[0] >= end; struct.pack_into('<II', d, ddir + 4 * 8, 0, 0); print('signature dropped')
# the debug directory (index 6) must not point into a dropped section
dbg_rva, dbg_sz = struct.unpack_from('<II', d, ddir + 6 * 8)
if dbg_sz: assert any(x['va'] <= dbg_rva < x['va'] + max(x['vs'], x['rs']) for x in keep)
struct.pack_into('<H', d, pe + 6, first)
struct.pack_into('<II', d, pe + 8, 0, 0)   # no COFF symbol table any more
last = max(keep, key=lambda x: x['va'])
img = (last['va'] + max(last['vs'], 1) + salign - 1) // salign * salign
struct.pack_into('<I', d, opt + 56, img)
for i in range(first, nsec): d[so + i * 40: so + i * 40 + 40] = b'\0' * 40
open(dst, 'wb').write(bytes(d[:end]))
print(src.split('/')[-1], len(d) // 1000000, 'MB ->', end // 1000000, 'MB')
