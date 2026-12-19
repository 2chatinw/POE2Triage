# like eval-runes.sh, but waits for each run (bash does not wait for a window program: the scores could be the previous run's)
cd "$(dirname "$0")/.."
exe=${EXE:-POE2Triage.exe}
while read f x y want; do
  [ -z "$f" ] && continue
  rm -f test/runes/$f.out.txt
  powershell -NoProfile -Command "Start-Process -Wait -FilePath .\\$exe -ArgumentList '--test-runes','test/runes/$f','test/runes/$f.out.txt','$x','$y'" < /dev/null
  got=$(sed -n '/^time/,$p' test/runes/$f.out.txt | tail -n +2 | sed 's/^[0-9]*x //; s/ \/ .*//; s/ *? .*//' | tr -d '\r' | paste -sd'|')
  ok=0; n=0; IFS='|' read -ra W <<< "$want"; IFS='|' read -ra G <<< "$got"
  for i in "${!W[@]}"; do n=$((n+1)); [ "${W[$i]}" = "${G[$i]}" ] && ok=$((ok+1)); done
  echo "$f $ok/$n  ${got}"
done < test/runes/expected.txt
