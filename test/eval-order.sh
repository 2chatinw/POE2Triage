#!/bin/sh
# re-run the four captures with known in-game order and count rows paired right
cd D:/ClaudeProduct/POE2Triage
ok=0; all=0
while IFS='|' read -r id rest; do
  rm -f test/order.txt
  POE2T_ORDER=test/order.txt ./POE2Triage.new.exe --test test/real/$id-adv.txt - test/real/$id-screen.jpg test/x.png; sleep 0.6
  PYTHONIOENCODING=utf-8 python - "$id" "$rest" <<'PY'
import sys,io,re
id,rest=sys.argv[1],sys.argv[2].split('|')
t=io.open('test/order.txt',encoding='utf-8').read().splitlines()
lines={int(m.group(1)):m.group(2) for m in (re.match(r'line (\d+) w\d+ (.*)',l) for l in t) if m}
picks=[int(m.group(1)) for m in (re.search(r'->(\d+)',l) for l in t if l.startswith('row')) if m]
got=[lines[p] for p in picks]
good=sum(1 for a,b in zip(got,rest) if a==b)
print(id, '%d/%d'%(good,len(rest)), '' if good==len(rest) else ' wrong: '+'; '.join('%s<-%s'%(b,a) for a,b in zip(got,rest) if a!=b))
PY
done < test/expected-order.txt
