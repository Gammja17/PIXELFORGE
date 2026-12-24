#!/bin/bash
export PATH=/opt/dotnet:$PATH DOTNET_ROOT=/opt/dotnet
# 화면 없는 리눅스에서 게임 돌리기: tools/run.sh [WxH] [-- 게임 인자]
cd "$(dirname "$0")/.."; R=${1:-1280x720}; shift
timeout ${T:-60} xvfb-run -a -s "-screen 0 ${R}x24" gdm --path . --audio-driver Dummy --resolution $R "$@" 2>&1 | grep -vE "ALSA|^$|leaked|Leaked|_free_rids|~Dependency|PagedAllocator|Utilities|V-Sync|set_use_vsync|cleanup|RID allocations"
