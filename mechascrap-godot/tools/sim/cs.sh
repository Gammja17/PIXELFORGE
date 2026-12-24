#!/bin/bash
# 흐름 비교(이식 쪽)를 시나리오마다 한 프로세스씩: tools/sim/cs.sh [이름 일부...]   (JOBS=동시에 몇 개)
export PATH=/opt/dotnet:$PATH DOTNET_ROOT=/opt/dotnet
cd "$(dirname "$0")/../.."
python3 - "$@" <<'PY' | xargs -P ${JOBS:-3} -I{} sh -c 'timeout ${T:-600} gdm --headless --path . -- sim {} 2>&1 | grep -E "^cs |sim ERR|Exception" | cut -c1-600 || true'
import json,sys
w=sys.argv[1:]
for s in json.load(open('tools/sim/scenarios.json')):
    if not w or any((s['name']==q[:-1]) if q.endswith('$') else q in s['name'] for q in w): print(s['name'])
PY
