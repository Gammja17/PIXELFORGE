#!/bin/bash
# 원본과 모양/표 비교: tools/golden.sh [모듈...]
cd "$(dirname "$0")/.."; export PATH=/opt/dotnet:$PATH DOTNET_ROOT=/opt/dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1
SRC=${JS_SRC:-/home/user/PIXELFORGE/mechaforge}; [ -e ../mechaforge ] || ln -s "$SRC" ../mechaforge
node tools/golden/run.mjs "$@" && timeout 120 gdm --headless --path . -- golden "$@" 2>&1 | grep -aE "golden|ERROR|Exception" ; python3 tools/golden/cmp.py "$@"
