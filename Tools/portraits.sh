#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
dotnet build Tools/Desktop -c Release -p:UseSharedCompilation=false
mkdir -p Artifacts/portraits
(cd Artifacts/portraits && ../../Tools/Desktop/bin/Release/net8.0/Socium.Yard --portraits)
cp Artifacts/portraits/Portraits.png Assets/Socium/Art/Resources/Portraits.png
python3 Tools/metadata.py
