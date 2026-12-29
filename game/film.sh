#!/bin/sh
# Makes the trailer from the real app: game/out/film/Caro5D-trailer.mp4 and Caro5D-trailer-vi.mp4. Needs build.sh first, and
# ffmpeg. Opens no window and plays no sound. The script is in SelfCheck.Film.cs, the music in rules/Caro5D.Lab/Film.cs.
cd "$(dirname "$0")" || exit 1
app="$PWD/out/Caro 5D.app/Contents/MacOS/Caro 5D"
out=$PWD/out/film
ffmpeg=$(command -v ffmpeg) || { echo "ffmpeg is not installed"; exit 1; }
rm -rf "$out"
mkdir -p "$out"
[ -d out/instruments ] || Sounds/make.py || exit 1
../rules/dotnet.sh build ../rules/Caro5D.Lab -c Release -v q > "$out/lab.log" 2>&1 || { cat "$out/lab.log"; exit 1; }

# film <name> <arguments>
film() {
    name=$1
    shift
    mkdir -p "$out/$name.parts"
    if ! "$app" -batchmode -logFile "$out/$name.parts/log" -film "$out/$name.parts" -animate -size 1920x1080 -scale 1.5 \
        -duel "$PWD/Film/duel.txt" -ffmpeg "$ffmpeg" "$@" > "$out/$name.parts/out" 2>&1; then
        echo "FAILED $name"
        grep -hE "^(Error|Exception)" "$out/$name.parts/out" "$out/$name.parts/log" | sort -u | head -5
        touch "$out/failed"
        return
    fi
    ../rules/dotnet.sh ../rules/artifacts/bin/Caro5D.Lab/release/Caro5D.Lab.dll film "$out/$name.parts/cues.txt" "$out/$name.parts/sound.wav" \
        && "$ffmpeg" -y -loglevel error -i "$out/$name.parts/pictures.mp4" -i "$out/$name.parts/sound.wav" -map 0:v -map 1:a -shortest \
            -c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p -color_primaries bt709 -color_trc bt709 -colorspace bt709 \
            -c:a aac -b:a 256k -movflags +faststart "$out/$name.mp4" || touch "$out/failed"
}
film Caro5D-trailer &
film Caro5D-trailer-vi -vietnamese &
wait
ls -la "$out"/*.mp4
[ ! -e "$out/failed" ]
