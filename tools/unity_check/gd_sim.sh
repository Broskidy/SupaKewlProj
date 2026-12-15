#!/bin/bash
# Runs the real Geometry Dash phase (OffbeatGdMode.cs) frame by frame (gd_test.cs) and checks it.
#   ./gd_sim.sh        run everything, ends with "FAILURES: 0"
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
OUT=/tmp/offbeat_check/gdsim
mkdir -p "$OUT"
python3 "$HERE/make_raw_sprites.py" >/dev/null || exit 1
dotnet "$CSC" -nologo -t:exe -out:$OUT/gd.dll -langversion:9 -nullable:disable -nowarn:$NOWARN \
  $REFS $SRC "$HERE/gd_test.cs" || exit 1
cat > $OUT/gd.runtimeconfig.json <<'J'
{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}
J
cd $OUT && dotnet gd.dll "$@"
