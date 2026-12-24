#!/bin/bash
# 고도 C# 프로젝트 → 정적 웹 폴더.  사용: export_web.sh <프로젝트 폴더> <출력 폴더>
# 환경 변수: WEB_WORK(작업 폴더, build_engine.sh 결과가 있는 곳)  AOT=1|0  GZ=1|0  SYMBOLS=0|1  GODOT=gdm
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); src=$(cd "$1" && pwd); mkdir -p "$2"; out=$(cd "$2" && pwd)
: "${WEB_WORK:?WEB_WORK=작업 폴더 를 넣어 주세요 (build_engine.sh 결과가 있는 곳)}" "${AOT:=1}" "${GZ:=1}" "${SYMBOLS:=0}" "${GODOT:=gdm}" "${ENGINE:=$WEB_WORK/engine}"
name=$(sed -n 's/^project\/assembly_name="\(.*\)"/\1/p' "$src/project.godot"); [ -n "$name" ] || { echo "assembly_name 없음"; exit 1; }
work=$WEB_WORK/export/$name-$([ "$AOT" = 1 ] && echo aot || echo interp); proj=$work/proj; mkdir -p "$proj"
# .godot(가져오기·컴파일 캐시)만 남기고 새로 복사
find "$proj" -mindepth 1 -maxdepth 1 ! -name .godot -exec rm -rf {} +
tar c -C "$src" --exclude=./.godot --exclude=./build --exclude=./tools --exclude=./export_presets.cfg --exclude=./.git --exclude=./webdist . | tar x -C "$proj"
# 솔루션 파일이 있어야 편집기가 pck 에 dotnet 기능 표시를 남긴다 (없으면 웹에서 C# 이 켜지지 않는다)
[ -s "$proj/$name.sln" ] || printf 'Microsoft Visual Studio Solution File, Format Version 12.00\n' > "$proj/$name.sln"

# 엔진에서 물리를 뺐으므로 '물리 엔진 없음' 경고가 뜨지 않게 밝혀 둔다 (복사본만)
grep -q '^3d/physics_engine' "$proj/project.godot" || printf '\n[physics]\n\n2d/physics_engine="Dummy"\n3d/physics_engine="Dummy"\n' >> "$proj/project.godot"

# --- 1. 리소스 묶음(.pck) ---
cat > "$proj/export_presets.cfg" <<P
[preset.0]
name="Web"
platform="Web"
runnable=true
advanced_options=true
dedicated_server=false
custom_features=""
export_filter="all_resources"
include_filter="${INCLUDE:-assets/ui/*,assets/fonts/*.txt,*.md.txt}"
exclude_filter="tools/*,docs/*,launch/store/*,build/*,webdist/*"
export_path="game.pck"
[preset.0.options]
variant/extensions_support=false
variant/thread_support=false
vram_texture_compression/for_desktop=true
vram_texture_compression/for_mobile=false
P
( export PATH=/opt/dotnet:$PATH DOTNET_ROOT=/opt/dotnet
  timeout 300 "$GODOT" --headless --path "$proj" --import >"$work/import.log" 2>&1 || true
  rm -f "$work/game.pck"; timeout 300 "$GODOT" --headless --path "$proj" --export-pack Web "$work/game.pck" >"$work/pack.log" 2>&1 || true )
[ -s "$work/game.pck" ] || { echo "pck 실패"; tail -20 "$work/pack.log"; exit 1; }

# --- 2. C# + 엔진 정적 링크 ---
. "$WEB_WORK/env.sh"
mkdir -p "$proj/_web"; cp "$here"/bootstrap/*.cs "$proj/_web/"
python3 - "$proj/$name.csproj" "$here/msbuild" <<'P'
import re,sys
p,d=sys.argv[1:]; s=open(p,encoding='utf-8-sig').read()
s=re.sub(r'(<Project\b[^>]*>)',lambda m:m[1]+f'\n  <Import Project="{d}/Web.props" />',s,count=1)
s=re.sub(r'<TargetFramework>[^<]*</TargetFramework>','<TargetFramework>net11.0</TargetFramework>',s)
s=re.sub(r'<(EnableDynamicLoading|OutputType|DebugType|DebugSymbols)>[^<]*</\1>','',s)
s=s.replace('</Project>',f'  <Import Project="{d}/Web.targets" />\n</Project>'); open(p,'w').write(s)
P
pub=$work/publish; rm -rf "$pub"
( cd "$proj" && nice -n 10 dotnet publish "$name.csproj" -c ExportRelease -r browser-wasm -maxcpucount:3 -nodeReuse:false \
    -p:GodotSdkImportsMicrosoftNetSdk=false -p:PublishDir="$pub/" -p:WebAot=$([ "$AOT" = 1 ] && echo true || echo false) \
    -p:WebSymbols=$([ "$SYMBOLS" = 1 ] && echo true || echo false) -p:WebEngineDir="$ENGINE" ${PUBLISH_ARGS:-} ) >"$work/publish.log" 2>&1 \
  || { grep -E "error|Error" "$work/publish.log" | sort -u | cut -c1-600 | head -30; echo "publish 실패: $work/publish.log"; exit 1; }

# --- 3. 모으기 ---
find "$out" -mindepth 1 -delete
cp -r "$pub/wwwroot/_framework" "$out/"; cp "$work/game.pck" "$out/"; cp "$ENGINE"/worklet/*.js "$out/"; cp "$here/shell/loader.js" "$out/"; cp -r "$here/shell/licenses" "$out/"
cp "$src/${ICON:-icon.png}" "$out/icon.png" 2>/dev/null || true
find "$out" -name '*.map' -delete; find "$out" -name '*.symbols' -delete
python3 - "$out" "$src/project.godot" "$here/shell/index.html" "$GZ" <<'P'
import sys,os,re,json,gzip,hashlib
out,pg,shell,gz=sys.argv[1:]; s=open(pg,encoding='utf-8').read()
title=(re.search(r'^config/name="(.*)"',s,re.M) or [0,'Game'])[1]
m=re.search(r'^boot_splash/bg_color=Color\(([^)]*)\)',s,re.M); c=[float(x) for x in m[1].split(',')[:3]] if m else [0,0,0]
bg='#'+''.join('%02x'%round(x*255) for x in c); h=hashlib.sha1(); sizes={}; gzl=[]
for r,_,fs in sorted(os.walk(out)):
  for f in sorted(fs):
    p=os.path.join(r,f); d=open(p,'rb').read(); h.update(f.encode()+d)
    if f.endswith(('.wasm','.dat','.pck','.dll')):
      sizes[f]=len(d)
      if gz=='1':
        z=gzip.compress(d,9,mtime=0)
        if len(z)<len(d)*.97: open(p+'.gz','wb').write(z); os.remove(p); gzl.append(f)
ver=h.hexdigest()[:10]
html=open(shell,encoding='utf-8').read()
cfg=dict(ver=ver,args=[],sizes=sizes,gz=gzl)
for k,v in dict(BG=bg,TITLE=title,VER=ver,CONFIG=json.dumps(cfg)).items(): html=html.replace('@'+k+'@',v)
open(out+'/index.html','w',encoding='utf-8').write(html); open(out+'/.nojekyll','w').close()
P
echo "완료: $out"; du -sh "$out"; find "$out" -type f -printf '%s %P\n' | sort -rn | head -12
