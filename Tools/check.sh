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
    (cd Artifacts/full && "$exe" --capture --all --size 1920 1080 >run.log 2>&1)
    (cd Artifacts/wide && "$exe" --capture --size 2560 1080 >run.log 2>&1)
    (cd Artifacts && "$exe" --bench --size 1366 768 >optimized.log 2>&1)
    grep BENCH Artifacts/optimized.log
    for p in full/yard full/portrait0 full/portrait1 full/portrait2 full/portrait3 full/roster full/house full/meal full/story full/result wide/yard loopback/host loopback/client; do
        test -s "Artifacts/$p.png"
    done
    if grep -E 'ERROR:|WARNING: SHADER:' Artifacts/full/run.log Artifacts/wide/run.log Artifacts/optimized.log; then exit 1; fi
fi
