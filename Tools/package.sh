#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
dest="$PWD/Artifacts/win-x64"
dotnet publish Tools/Desktop/Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:UseSharedCompilation=false -o "$dest"
for asset in Socium.Yard.exe Socium.Yard.dll raylib.dll coreclr.dll Data/Yard.bytes Data/Portraits.png Data/OpenSans-Regular.ttf Data/Bite.wav Data/PathStep.wav Data/Latch.wav Data/Hammer.wav Data/SawStroke.wav Data/SawReturn.wav Data/Click.wav Data/FloorStep.wav Data/Shower.wav Data/Arrival.wav yard.vert.glsl yard.frag.glsl ink.frag.glsl shadow.frag.glsl; do
    test -s "$dest/$asset"
done
printf '%s\r\n' '@echo off' 'start "" "%~dp0Socium.Yard.exe" --shift' > "$dest/Workshop.cmd"
printf '%s\r\n' '@echo off' 'start "" "%~dp0Socium.Yard.exe" --yard' > "$dest/Yard.cmd"
cp Tools/quickstart.txt "$dest/START.txt"
printf '%s\r\n' '@echo off' 'start "" "%~dp0Socium.Yard.exe" --host' > "$dest/Host.cmd"
printf '%s\r\n' '@echo off' 'start "" "%~dp0Socium.Yard.exe" --join' > "$dest/Join.cmd"
printf '%s\r\n' '@echo off' 'start "" "%~dp0Socium.Yard.exe" --eco' > "$dest/Economy.cmd"
(cd "$dest" && zip -q -FS -r ../SOCIUM-Yard-win-x64.zip . -x '*.pdb')
unzip -tq Artifacts/SOCIUM-Yard-win-x64.zip
