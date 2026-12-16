#!/bin/bash
# Runs the real stage clock (OffbeatStagePlayer) frame by frame against a pretend audio system
# (stage_test.cs) and checks: song loaded before it is scheduled, clock follows a late song, audio delay,
# no flash of the old arena after a blackout, grey DDR arrows, player centred, song fade at the end.
#   ./stage_sim.sh        run everything, ends with "FAILURES: 0"
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
OUT=/tmp/offbeat_check/stagesim
mkdir -p "$OUT"
python3 "$HERE/make_raw_sprites.py" >/dev/null || exit 1
dotnet "$CSC" -nologo -t:exe -out:$OUT/stage.dll -langversion:9 -nullable:disable -nowarn:$NOWARN \
  $REFS $SRC "$HERE/stage_test.cs" || exit 1
cat > $OUT/stage.runtimeconfig.json <<'J'
{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}
J
cd $OUT && dotnet stage.dll "$@"
