#!/bin/sh
# Builds TempoMap for Linux (quick when nothing changed) and starts it. A file argument opens it:
#   tools/run-linux.sh                 tools/run-linux.sh ~/osu/Songs/song/map.osu
# Needs the .NET SDK; DOTNET_ROLL_FORWARD lets a newer runtime (e.g. .NET 11 only) run the net10.0 build.
set -e
root=$(cd "$(dirname "$0")/.." && pwd)
dotnet build "$root/src/TimingAnalyzer.App" -c Release -r linux-x64 -o "$root/artifacts/linux" -nologo -v quiet
DOTNET_ROLL_FORWARD=Major exec "$root/artifacts/linux/TempoMap" "$@"
