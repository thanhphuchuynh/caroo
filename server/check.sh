#!/bin/sh
# Everything about the server: its own tests, then computer players who meet through it while it is stopped and started again.
cd "$(dirname "$0")" || exit 1
unformatted=$(gofmt -l .)
[ -z "$unformatted" ] || { echo "not formatted: $unformatted"; exit 1; }
go vet ./... && go test -race ./... || exit 1

../rules/dotnet.sh build ../rules/Caro5D.Lab -c Release -v q || exit 1
mkdir -p out && go build -o out/caro5d-server . || exit 1
rooms=$(mktemp -d)
port=${PORT:-8799}
start() {
    ./out/caro5d-server -listen 127.0.0.1:$port -data "$rooms" >> out/server.log 2>&1 &
    server=$!
}
: > out/server.log
start
../rules/dotnet.sh ../rules/artifacts/bin/Caro5D.Lab/release/Caro5D.Lab.dll online "${1:-25}" "http://127.0.0.1:$port/" &
lab=$!
for restart in 1 2; do
    sleep 2
    kill -9 $server
    wait $server 2>/dev/null
    sleep .5
    start
done
kill -0 $lab 2>/dev/null || { echo "the games were over before the second restart"; touch out/too-late; }
wait $lab
result=$?
kill $server
[ ! -e out/too-late ] || { rm out/too-late; result=1; }
grep -v listening out/server.log
rm -rf "$rooms"
exit $result
