#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
python3 Tools/check_modules.py
dotnet run -c Release --project Tests
dotnet run -c Release --project Tests --no-build -- bench
dotnet build Tools/Desktop -c Release
if [ "${1:-}" = "--graphics" ]; then
    Tools/loopback.sh
    exe="$PWD/Tools/Desktop/bin/Release/net8.0/Socium.Yard"
    mkdir -p Artifacts/full Artifacts/wide
    mkdir -p Artifacts/shift Artifacts/route
    (cd Artifacts/route && "$exe" --capture --route --size 1920 1080 >run.log 2>&1)
    grep "ROUTE OK" Artifacts/route/run.log
    (cd Artifacts && "$exe" --bench --route --size 1366 768 >route-bench.log 2>&1)
    (cd Artifacts && "$exe" --bench --route --eco --size 1366 768 >route-economy.log 2>&1)
    (cd Artifacts/shift && "$exe" --capture --shift --size 1920 1080 >run.log 2>&1)
    (cd Artifacts/full && "$exe" --capture --all --size 1920 1080 >run.log 2>&1)
    (cd Artifacts/wide && "$exe" --capture --size 2560 1080 >run.log 2>&1)
    (cd Artifacts && "$exe" --bench --size 1366 768 >optimized.log 2>&1)
    (cd Artifacts && "$exe" --bench --eco --size 1366 768 >economy.log 2>&1)
    grep BENCH Artifacts/route-economy.log Artifacts/route-bench.log Artifacts/optimized.log Artifacts/economy.log
    for p in route/yard route/repair route/stove route/rain route/wait route/bus route/station route/aboard route/winter route/morning loopback/route-host loopback/route-guest shift/yard shift/work shift/haul shift/deliver shift/paid shift/partition shift/night loopback/bed-host loopback/bed-guest loopback/foreman loopback/guest full/yard full/portrait0 full/portrait1 full/portrait2 full/portrait3 full/roster full/house full/meal full/story full/result wide/yard loopback/host loopback/client; do
        test -s "Artifacts/$p.png"
    done
    if grep -E 'ERROR:|WARNING: SHADER:' Artifacts/route/run.log Artifacts/full/run.log Artifacts/shift/run.log Artifacts/wide/run.log Artifacts/optimized.log; then exit 1; fi
fi
