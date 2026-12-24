#!/bin/sh
# Plays the recorded games again in the app, with mouse events and without a window. Needs build.sh first.
# With an argument, checks that app instead of game/out/Caro 5D.app.
cd "$(dirname "$0")" || exit 1
app="${1:-$PWD/out/Caro 5D.app}/Contents/MacOS/Caro 5D"
games=$PWD/Checks
out=$PWD/out/check
rm -rf "$out"
mkdir -p "$out"

# check <name> <arguments>: "ok" when the app finds nothing wrong.
check() {
    name=$1
    shift
    if "$app" -batchmode -logFile "$out/$name.log" "$@" > "$out/$name.out" 2>&1; then
        echo "ok      $name"
    else
        echo "FAILED  $name"
        grep -hE "^(Error|Exception|Assert)" "$out/$name.out" "$out/$name.log" | sort -u | head -5
        touch "$out/failed"
    fi
}

# replay <name> <game> <arguments>: also compares the file that the app saved.
replay() {
    name=$1
    game=$games/$2.txt
    shift 2
    check "$name" -replay "$game" -saves "$out/$name" "$@"
    cmp "$out/$name"/*.txt "$game" || touch "$out/failed"
}

replay cards cards &
replay cross cross &
replay long long &
replay tall cards -size 900x1200 &
wait
replay retina cards -size 2560x1600 -scale 2 &
replay tilted cards -tilt &
check drag -drag -saves "$out/drag" &
check cannot-save -replay "$games/cards.txt" -saves /dev/null/games -expect-notice &
wait

[ ! -e "$out/failed" ]
