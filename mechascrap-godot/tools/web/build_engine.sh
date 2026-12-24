#!/bin/bash
# 고도 4.8-stable + C# 웹 패치(PR #123930)를 웹용 정적 라이브러리로 굽는다.  사용: build_engine.sh [작업 폴더]
# 필요: git, python3, curl. 나머지(.NET 11 SDK, wasm-tools, emsdk, scons)는 작업 폴더에 받는다. 첫 빌드 20~40분, 디스크 6GB쯤.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); W=${1:-${WEB_WORK:-/tmp/claude-0/s/461985444350/scratchpad/webbuild}}; mkdir -p "$W"; cd "$W"; W=$PWD
SDK=11.0.101 EMS=6.0.2 TAG=4.8-stable; : "${JOBS:=3}" "${LTO:=none}"   # EMS 는 wasm-tools 워크로드가 쓰는 버전과 같아야 한다
cat > env.sh <<P
export DOTNET_ROOT=$W/dotnet PATH=$W/dotnet:$W/venv/bin:\$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME=$W/clihome NUGET_PACKAGES=$W/nuget
P
. ./env.sh
if [ ! -x dotnet/dotnet ]; then mkdir -p dotnet; curl -fsSL https://builds.dotnet.microsoft.com/dotnet/Sdk/$SDK/dotnet-sdk-$SDK-linux-x64.tar.gz | tar xz -C dotnet; fi
[ -d dotnet/packs/Microsoft.NET.Runtime.Emscripten.$EMS.Sdk.linux-x64 ] || dotnet workload install wasm-tools --skip-manifest-update
[ -d emsdk ] || git clone -q https://github.com/emscripten-core/emsdk emsdk
[ -d emsdk/upstream ] || ( cd emsdk && ./emsdk install $EMS && ./emsdk activate $EMS )
[ -x venv/bin/scons ] || { python3 -m venv venv; venv/bin/pip -q install scons zstandard; }
if [ ! -d godot ]; then git -c advice.detachedHead=false clone -q --depth 1 -b $TAG https://github.com/godotengine/godot godot; git -C godot apply "$here/patches/godot-4.8-dotnet-web.patch"; fi
. emsdk/emsdk_env.sh >/dev/null 2>&1; . ./env.sh
cd godot; off=""
for m in astcenc basis_universal bcdec betsy bmp camera csg cvtt dds enet etcpak fbx gdscript glslang gltf godot_physics_2d godot_physics_3d gridmap hdr interactive_music jolt_physics jpg jsonrpc ktx lightmapper_rd mbedtls meshoptimizer mobile_vr msdfgen multiplayer navigation_2d navigation_3d noise objectdb_profiler ogg openxr raycast svg ${TEXT_OFF:-text_server_adv} texture_streaming tga theora tilemap tinyexr upnp vhacd visionos_xr visual_shader vorbis webrtc websocket webxr xatlas_unwrap zip; do off="$off module_${m}_enabled=no"; done
nice -n 10 scons -j$JOBS platform=web target=template_release library_type=static_library module_mono_enabled=yes threads=no \
  scu_build=yes debug_symbols=no disable_exceptions=yes brotli=no module_text_server_fb_enabled=yes $off lto=$LTO \
  ccflags="-sWASM_LEGACY_EXCEPTIONS=0" linkflags="-sWASM_LEGACY_EXCEPTIONS=0" progress=no ${SCONS_ARGS:-}
# export_web.sh 가 쓰는 묶음
E=$W/engine; rm -rf "$E"; mkdir -p "$E"/{libs,post,worklet}
cp bin/libgodot.web.template_release.wasm32.nothreads.a "$E/libgodot.a" 2>/dev/null || cp bin/libgodot.web.template_release.wasm32.nothreads.mono.a "$E/libgodot.a"
for l in audio display emscripten fetch webmidi os runtime input webgl2 debugger javascript_singleton; do cp platform/web/js/libs/library_godot_$l.js "$E/libs/"; done
cp platform/web/js/patches/patch_em_gl.js "$E/post/"
cp platform/web/js/libs/audio.worklet.js "$E/worklet/audio.worklet.js"; cp platform/web/js/libs/audio.position.worklet.js "$E/worklet/audio.position.worklet.js"
ls -la "$E"
