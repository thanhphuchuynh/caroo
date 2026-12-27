#!/bin/sh
# Draws the pictures to look at into game/out/shots, without opening a window. Needs build.sh first.
# The app does not run in this directory, so every path is a full one.
cd "$(dirname "$0")" || exit 1
app="$PWD/out/Caro 5D.app/Contents/MacOS/Caro 5D"
games=$PWD/Checks
out=$PWD/out/shots
rm -rf "$out"
mkdir -p "$out"

# shot <name> <game> <arguments>. The game "-" is the start screen.
shot() {
    name=$1
    game=$2
    shift 2
    [ "$game" = - ] || set -- -open "$games/$game.txt" "$@"
    "$app" -batchmode -logFile "$out/$name.log" -shot "$out/$name.png" "$@" > "$out/$name.out" 2>&1 && return
    echo "FAILED $name"
    grep -hE "^(Error|Exception|Assert)|too slow|Exception:" "$out/$name.log" "$out/$name.out" | sort -u | head -5
    touch "$out/failed"
}

shot trick trick &
shot cards cards -frame "-1 21 2 24" &
shot cross-win cross -frame "0 14 1 17" &
wait
shot timelines trick -look timelines &
shot history cards -moves 36 -look history &
shot cross-win-in-depth cross -look timelines &
wait
shot jump-with-rotation before-jump -moves 4 -preview "0 2 -1 0 rot90" &
shot flipped-axes before-jump -moves 4 -look timelines -preview "0 2 -1 0 fliph" &
shot two-sizes cross -moves 20 -frame "0 9 1 14" &
shot not-a-line not-a-line -hover "0 5 2 0" &
wait
shot start - &
shot start-small - -vietnamese -size 900x640 &
shot start-choices - -start -stop choices &
shot start-choices-small - -start -stop choices -vietnamese -size 900x640 &
shot rules - -rules &
shot vietnamese before-jump -moves 4 -vietnamese -preview "0 2 -1 0 rot90" &
shot price before-jump -hover "0 2 1 -2" &
wait
shot rotation-locked before-jump -moves 8 -preview "0 5 2 2 expand" &
shot no-near-wins trick -plain &
shot small-window before-jump -moves 4 -size 900x640 -preview "0 2 -1 0 expand" &
wait
shot lesson-back - -lesson -steps 2 &
shot lesson-end - -lesson &
shot lesson-again - -lesson -steps 6 &
shot lesson-drifts - -lesson -steps 7 -vietnamese &
shot waiting-threats before-jump -moves 4 -preview "0 0 1 1" &
shot computer-jumped - -computer O -level Normal -steps 7 &
shot two-places two-places -near-wins &
shot two-places-small two-places -near-wins -size 900x640 &
shot full-game - -follow "$games/two-timelines.txt" -until 5 &
shot two-timelines two-timelines -moves 8 -frame "0 2 1 4" &
wait
shot light-table trick -light 1 &
shot light-table-in-depth cross -moves 25 -look timelines -light 1 &
shot light-table-win cross -light 1 &
wait
# A jump and a flip, stopped on the way.
shot moving-1 before-jump -moves 4 -look timelines -preview "0 2 -1 0 flipv" -freeze .3 &
shot moving-2 before-jump -moves 4 -look timelines -preview "0 2 -1 0 flipv" -freeze .75 &
shot long long -moves 202 -time &
wait
# The puzzles: the list, and each one as it begins.
shot puzzle-list - -puzzle-list &
shot puzzle-list-small - -puzzle-list -vietnamese -size 900x640 &
for number in 1 2 3 4; do shot puzzle-$number - -puzzle $number & done
wait
for number in 5 6 7 8 9 10 11 12; do shot puzzle-$number - -puzzle $number & done
wait
# Points and a run: what a turn paid, the shop, the end of a run, the boss as O, the Magnifier, and every item.
shot points-turn - -points -stop turn &
shot points-win - -points -stop win &
shot points-win-small - -points -stop win -vietnamese -size 900x640 &
shot shop - -run -stop bought &
wait
shot shop-small - -run -stop bought -vietnamese -size 900x640 &
shot run-lost - -run -stop lost &
shot run-end - -run -stop end &
shot run-end-small - -run -stop end -vietnamese -size 900x640 &
wait
shot boss - -boss &
shot shop-full - -full &
shot rule-items - -rule-items &
shot time-machine - -time-machine &
shot last-boss - -against 8 -vietnamese -size 900x640 &
shot advice - -help -stop advice &
shot items cards -items &
shot rules-small - -rules -vietnamese -size 900x640 &
mkdir -p "$out/time-machine" "$out/overview"
shot drifting - -time-machine -animate -pictures "$out/time-machine" &
shot overview cards -overview -pictures "$out/overview" &
wait
grep -h "boards:" "$out/long.out" "$out/long.log" | sort -u

[ ! -e "$out/failed" ]
