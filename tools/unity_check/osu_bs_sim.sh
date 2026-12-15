#!/bin/bash
# Runs the real osu orb (OffbeatOrbShrink), osu slider (OffbeatSlider) and Beat Saber block
# (DirectionalBlock + OffbeatBlockSplit) code frame by frame (osu_bs_test.cs) and checks it.
#   ./osu_bs_sim.sh        run everything, ends with "FAILURES: 0"
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
OUT=/tmp/offbeat_check/osubs
mkdir -p "$OUT"
python3 "$HERE/make_raw_sprites.py" >/dev/null || exit 1
dotnet "$CSC" -nologo -t:exe -out:$OUT/osubs.dll -langversion:9 -nullable:disable -nowarn:$NOWARN \
  $REFS $SRC "$HERE/osu_bs_test.cs" || exit 1
cat > $OUT/osubs.runtimeconfig.json <<'J'
{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}
J
cd $OUT && dotnet osubs.dll "$@"
