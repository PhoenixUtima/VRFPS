#!/bin/bash
# usage: run-tests.sh EditMode|PlayMode [filter]
cd "$(dirname "$0")/.."
UNITY="/c/Program Files/Unity/Hub/Editor/6000.4.10f1/Editor/Unity.exe"
P=$1; F="-testFilter ${2:-VRFPS}"
R="$(pwd)/.superpowers/logs/$P.xml"; L="$(pwd)/.superpowers/logs/$P.log"
rm -f "$R"
"$UNITY" -batchmode -projectPath . -runTests -testPlatform $P $F -testResults "$R" -logFile "$L"
code=$?
grep -E "error CS[0-9]+" "$L" | sort -u | head -20
if [ -f "$R" ]; then
  grep -o 'result="[A-Za-z()]*" total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' "$R" | head -1
  grep -o '<test-case [^>]*result="Failed"[^>]*' "$R" | grep -o 'fullname="[^"]*"' | head -20
  grep -A3 "<message>" "$R" | grep -vE "child tests|^\s*$|</?failure>|test-suite|properties" | head -30
else
  echo "NO RESULTS FILE (compile error?)"
fi
exit $code
