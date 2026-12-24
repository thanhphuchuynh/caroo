#!/bin/sh
# Builds "game/out/Caro 5D.app" without opening the editor. The log is game/out/build.log.
cd "$(dirname "$0")" || exit 1
mkdir -p out
/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity \
    -batchmode -quit -nographics -projectPath . -executeMethod Build.Mac -logFile out/build.log
status=$?
grep -E "(error|warning) CS[0-9]+|^Shader (error|warning)|^BUILD " out/build.log | sort -u
[ $status -eq 0 ] && exit 0
grep -iE "error|exception" out/build.log | sort -u | head -20
exit 1
