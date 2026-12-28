#!/bin/sh
# Films two short games as a player sees them, with the sounds of the game and no music: game/out/film/Caro5D-gameplay.mp4.
# Needs build.sh first, and ffmpeg. Opens no window. The script is Demo in SelfCheck.Film.cs. Arguments go to the app.
cd "$(dirname "$0")" || exit 1
parts=$PWD/out/film/gameplay.parts
ffmpeg=$(command -v ffmpeg) || { echo "ffmpeg is not installed"; exit 1; }
mkdir -p "$parts"
../rules/dotnet.sh build ../rules/Caro5D.Lab -c Release -v q > "$parts/lab.log" 2>&1 || { cat "$parts/lab.log"; exit 1; }
"$PWD/out/Caro 5D.app/Contents/MacOS/Caro 5D" -batchmode -logFile "$parts/log" -demo "$parts" -animate -size 1920x1080 -scale 1.5 \
    -ffmpeg "$ffmpeg" "$@" > "$parts/out" 2>&1 || { grep -hE "^(Error|Exception)" "$parts/out" "$parts/log" | sort -u; exit 1; }
seconds=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$parts/pictures.mp4" | cut -d. -f1)
../rules/dotnet.sh ../rules/artifacts/bin/Caro5D.Lab/release/Caro5D.Lab.dll film "$parts/cues.txt" "$parts/sound.wav" "$((seconds + 1))" || exit 1
"$ffmpeg" -y -loglevel error -i "$parts/pictures.mp4" -i "$parts/sound.wav" -shortest -c:v libx264 -preset medium -crf 20 -pix_fmt yuv420p \
    -c:a aac -b:a 192k -movflags +faststart "$parts/../Caro5D-gameplay.mp4"
