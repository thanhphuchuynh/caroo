#!/bin/sh
# Draws the pictures to look at into game/out/shots, without opening a window. Needs build.sh first.
# The app does not run in this directory, so every path is a full one.
cd "$(dirname "$0")" || exit 1
app="$PWD/out/Caro 5D.app/Contents/MacOS/Caro 5D"
games=$PWD/Checks
out=$PWD/out/shots
rm -rf "$out"
mkdir -p "$out"

shot() {
    name=$1
    game=$2
    shift 2
    "$app" -batchmode -logFile "$out/$name.log" -open "$games/$game.txt" -shot "$out/$name.png" "$@" > "$out/$name.out" 2>&1 && return
    echo "FAILED $name"
    grep -hE "^(Error|Exception|Assert)|too slow|Exception:" "$out/$name.log" "$out/$name.out" | sort -u | head -5
    touch "$out/failed"
}

shot trick trick &
shot cards cards -frame "-1 21 2 24" &
shot cards-tilted cards -tilt -frame "-1 21 2 24" &
wait
shot cross-win cross -frame "0 14 1 17" &
shot jump-with-rotation before-jump -preview "0 4 0 2 rot90" &
shot two-sizes cross -moves 20 -frame "0 9 1 14" &
wait
shot not-a-line not-a-line -hover "0 5 2 0" &
shot long long -moves 202 -time &
wait
grep -h "boards:" "$out/long.out" "$out/long.log" | sort -u

[ ! -e "$out/failed" ]
