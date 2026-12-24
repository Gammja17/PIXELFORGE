#!/bin/bash
# 원본 ui.js 와 화면 글(HTML) 비교: tools/uidump.sh [시나리오...]   (JS=0 이면 원본 쪽은 다시 돌리지 않는다)
cd "$(dirname "$0")/.."; export MECHAFORGE=${MECHAFORGE:-/home/user/PIXELFORGE/mechaforge}
[ "$JS" = 0 ] || node tools/uidump/js.mjs "$@"
for n in ${@:-$(python3 -c "import json;print(*[s['name'] for s in json.load(open('tools/uidump/scenarios.json'))])")}; do
  S=$(python3 -c "import json,sys;print('x'.join(map(str,[s['size'] for s in json.load(open('tools/uidump/scenarios.json')) if s['name']==sys.argv[1]][0])))" $n)
  T=300 tools/run.sh $S -- uidump $n | grep -aE "^cs |ERR|Exception|ERROR|   at " | cut -c1-400 | head -${ERRS:-40}
done
python3 tools/uidump/cmp.py "$@"
