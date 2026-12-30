#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
: "${UNITY:?Set UNITY to the Unity 6000.3.31f1 Editor executable}"
mkdir -p TestResults
task=${1:-generate}
log="$PWD/TestResults/$task.log"
case "$task" in
    generate) set -- -quit -executeMethod Socium.Editor.Demo.Generate ;;
    windows) set -- -quit -buildTarget Win64 -executeMethod Socium.Editor.Demo.BuildWindows ;;
    EditMode|PlayMode) set -- -runTests -testPlatform "$task" -testResults "$PWD/TestResults/$task.xml" ;;
    *) echo 'generate | EditMode | PlayMode | windows' >&2; exit 2 ;;
esac
"$UNITY" -batchmode -projectPath "$PWD" -logFile "$log" "$@"
test -s "$log"
if grep -E 'error CS[0-9]+|Shader error|Aborting batchmode' "$log"; then exit 1; fi
case "$task" in
    generate) test -s Assets/Socium/Generated/Demo.unity ;;
    windows) test -s Builds/Windows/Socium.exe && test -s Builds/Windows/UnityPlayer.dll && test -d Builds/Windows/Socium_Data ;;
    *) python3 -c 'import sys,xml.etree.ElementTree as ET; r=ET.parse(sys.argv[1]).getroot(); assert int(r.attrib["passed"]) and not int(r.attrib["failed"]) and r.attrib["result"]=="Passed"' "TestResults/$task.xml" ;;
esac
