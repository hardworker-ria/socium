#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
dotnet build Tools/Desktop -c Release
exe="$PWD/Tools/Desktop/bin/Release/net8.0/Socium.Yard"
mkdir -p Artifacts/loopback
cd Artifacts/loopback

run_pair() {
"$exe" --check "$@" --host --size 1366 768 >host.log 2>&1 &
host_pid=$!
sleep 2
"$exe" --check "$@" --join --size 1366 768 >client.log 2>&1 &
guest_pid=$!
rc=0
wait "$host_pid" || rc=1
wait "$guest_pid" || rc=1
grep -E 'COOP .*OK|Traffic|Exception|ERROR' host.log client.log
test "$rc" -eq 0
grep -q 'COOP .*OK host' host.log
grep -q 'COOP .*OK client' client.log
}
run_pair
run_pair --shift
run_pair --route
run_pair --shift --bedrooms
