#!/usr/bin/env bash
set -eo pipefail
ROOT="D:/OpenSource/KFramework.WebGame/KFramework.Pikafish/.tools"
export EM_CONFIG="$ROOT/emsdk/emconfig_local"
EMCC="python $ROOT/emsdk/upstream/emscripten/emcc.py"
OUT="$ROOT/build/strong"
cd "$ROOT/Pikafish/src"
mapfile -t sources < <(find -L . \( -path '*/universal/*' -o -path '*/temp_builds/*' \) -prune -o -name '*.cpp' -print | sort)
echo "sources: ${#sources[@]}"
$EMCC "${sources[@]}" \
  -I. -std=c++17 -O3 -funroll-loops -DNDEBUG -DIS_64BIT -DNO_PREFETCH -DUSE_POPCNT \
  -DARCH=wasm32 -pthread -DUSE_SLOPPY_ATOMICS -Wno-pthreads-mem-growth \
  -sWASM=1 -sMODULARIZE=1 -sEXPORT_NAME=Pikafish -sENVIRONMENT=web,worker -sEXPORT_ES6=0 \
  -sEXPORTED_FUNCTIONS=_pikafish_initialize,_pikafish_command,_main,_malloc,_free \
  -sEXPORTED_RUNTIME_METHODS=cwrap,FS \
  -sINITIAL_MEMORY=64MB -sALLOW_MEMORY_GROWTH=1 -sSTACK_SIZE=3MB -sNO_EXIT_RUNTIME=1 \
  -sINVOKE_RUN=0 -sFILESYSTEM=1 -sASSERTIONS=0 \
  -sMAXIMUM_MEMORY=1GB -sPTHREAD_POOL_SIZE=8 -sPTHREAD_POOL_SIZE_STRICT=2 \
  -DUSE_SSE2 -msse2 -DUSE_SSSE3 -mssse3 -DUSE_SSE41 -msse4.1 -msimd128 \
  -o "$OUT/pikafish.js"
ls -la "$OUT"
