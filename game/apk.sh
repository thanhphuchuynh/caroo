#!/bin/sh
# Builds "game/out/Caro5D.apk" for Android phones and tablets. The log is game/out/apk.log. The first time takes minutes.
cd "$(dirname "$0")" || exit 1
mkdir -p out
/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity \
    -batchmode -quit -nographics -projectPath . -buildTarget Android -executeMethod Build.Android -logFile out/apk.log
status=$?
grep -E "(error|warning) CS[0-9]+|^Shader (error|warning)|^BUILD " out/apk.log | sort -u
[ $status -eq 0 ] && exit 0
grep -iE "error|exception" out/apk.log | sort -u | head -20
exit 1
