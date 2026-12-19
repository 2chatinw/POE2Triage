# score the "ชุดรูปอักขระ" reader on test/runes/expected.txt (picture, cursor x y, expected rewards top to bottom)
cd "$(dirname "$0")/.."
exe=${EXE:-POE2Triage.exe}
while read f x y want; do
  [ -z "$f" ] && continue
  ./$exe --test-runes test/runes/$f test/runes/$f.out.txt $x $y
  got=$(sed -n '/^time/,$p' test/runes/$f.out.txt | tail -n +2 | sed 's/^[0-9]*x //; s/ \/ .*//' | tr -d '\r' | paste -sd'|')
  ok=0; n=0; IFS='|' read -ra W <<< "$want"; IFS='|' read -ra G <<< "$got"
  for i in "${!W[@]}"; do n=$((n+1)); [ "${W[$i]}" = "${G[$i]}" ] && ok=$((ok+1)); done
  echo "$f $ok/$n  ${got}"
done < test/runes/expected.txt
