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
replay two two-timelines &
replay interference interference &
wait
replay retina cards -size 2560x1600 -scale 2 &
replay timelines cards -look timelines &
replay history cards -look history &
replay from-behind cards -turn "45 150" &
check cannot-save -replay "$games/cards.txt" -saves /dev/null/games -expect-notice &
wait
check drag -drag -saves "$out/drag" &
check orbit -orbit &
check start -start &
check start-small -start -size 900x640 &
check lesson -lesson &
check undo -undo &
check computer -computer X -saves "$out/computer" &
check computer-first -computer O -level Normal &
check computer-full -computer X -full -level Normal -saves "$out/computer-full" &
check computer-hard -computer X -full -level Hard &
check lights -open "$games/before-jump.txt" -lights &
check near-wins -open "$games/two-places.txt" -near-wins &
check near-wins-small -open "$games/two-places.txt" -near-wins -size 900x640 &
check near-wins-echo -open "$games/echo-warning.txt" -near-wins &
check near-wins-echo-small -open "$games/echo-prepared.txt" -near-wins -vietnamese -size 900x640 &
check signs -open "$games/two-places.txt" -signs &
check broken-computer -broken-computer &
check tally -tally &
check tally-animated -tally -animate &
check review -review &
check sounds -open "$games/cards.txt" -moves 10 -sounds &
check puzzles -puzzles &
check puzzles-vietnamese -puzzles -vietnamese -size 900x640 &
check puzzles-animated -puzzles -first 4 -animate &
check win-at-once -open "$games/cross.txt" -moves -1 -win-drawn &
check win-six-at-once -open "$games/six.txt" -moves -1 -win-drawn &
check hits -open "$games/cards.txt" -hits &
check cancel -open "$games/cards.txt" -moves 10 -cancel "0 10 1 -1 expand" &
wait

# Points in a game, and a run: the shop, the end, the things that help, the boss as O. Their own turn at the machine,
# because each plays several games.
check points -points &
check points-animated -points -animate &
check points-vietnamese -points -vietnamese -size 900x640 &
check run -run &
check run-animated -run -animate &
check run-vietnamese -run -vietnamese -size 900x640 &
wait
check help -help &
check help-animated -help -animate &
check boss -boss &
check boss-small -boss -vietnamese -size 900x640 &
check full -full &
check rule-items -rule-items &
check time-machine -time-machine &
check time-machine-small -time-machine -vietnamese -size 900x640 &
check time-machine-animated -time-machine -animate &
check rules -rules &
check rules-small -rules -vietnamese -size 900x640 &
check overview -open "$games/cards.txt" -overview &
check overview-small -open "$games/cards.txt" -overview -vietnamese -size 900x640 &
wait
phone="-touch -size 2340x1080 -scale 1.8"
check fingers $phone -fingers &
check fingers-vietnamese $phone -fingers -vietnamese &
check tall-preview-phone $phone -open "$games/tall-preview.txt" -cancel "-1 9 3 -2" &
check tall-preview-phone-vietnamese $phone -vietnamese -open "$games/tall-preview.txt" -cancel "-1 9 3 -2" &
check tall-preview-small -vietnamese -size 900x640 -open "$games/tall-preview.txt" -cancel "-1 9 3 -2" &
check fingers-tablet -touch -size 1920x1200 -scale 1.6667 -fingers &
check full-small -full -vietnamese -size 900x640 &
wait

# Over the internet, with the real server on this machine. Each check has one of its own, with five seconds for a turn.
(cd ../server && mkdir -p out && go build -o out/caro5d-server .) || touch "$out/failed"
port=8820
online() {
    name=$1
    port=$((port + 1))
    shift
    (
        mkdir -p "$out/$name-rooms"
        ../server/out/caro5d-server -listen 127.0.0.1:$port -data "$out/$name-rooms" -turn 5s 2> "$out/$name-server.log" &
        server=$!
        check "$name" -server "http://127.0.0.1:$port/" "$@"
        kill $server
        wait $server 2> /dev/null
    )
}
online online -online &
port=8830 online online-small -online -vietnamese -size 900x640 &
port=8840 online online-animated -online -animate &
port=8850 online online-touch $phone -online &
port=8860 online strangers -strangers &
port=8870 online strangers-animated -strangers -animate &
port=8880 online strangers-touch $phone -strangers -vietnamese &
check no-server -no-server &
wait

# Nobody touches the camera, and still every move can be made.
for game in cards cross long two-timelines interference; do check camera-$game -follow "$games/$game.txt" & done
check camera-small -size 900x640 -follow "$games/cards.txt" &
wait

# These look at single frames, so they do not share the machine with twenty others.
check win-drawn -open "$games/cross.txt" -moves -1 -win-drawn -animate &
check win-on-one-board -open "$games/cards.txt" -moves -1 -win-drawn -animate &
check win-six -open "$games/six.txt" -moves -1 -win-drawn -animate &
wait

# As in a real window, where boards and the camera take their time.
replay animated before-jump -animate &
replay animated-look before-jump -animate -look history &
replay interference-animated interference -animate &
check double-click -double -animate &
check lesson-animated -lesson -animate &
check computer-animated -computer X -steps 6 -animate &
wait

[ ! -e "$out/failed" ]
