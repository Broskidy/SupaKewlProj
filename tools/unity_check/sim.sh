#!/bin/bash
# Runs the real hold-arrow / piano-tile code frame by frame (sim_test.cs) and checks it.
#   ./sim.sh                      run everything, ends with "FAILURES: 0"
#   SIMARGS=debug ./sim.sh        also print the first frames of each run
#   SIMARGS="export out.txt 60fps-Up" ./sim.sh   write one run's frames to a file
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
OUT=/tmp/offbeat_check/sim
mkdir -p "$OUT"
python3 "$HERE/make_raw_sprites.py" >/dev/null || exit 1
dotnet "$CSC" -nologo -t:exe -out:$OUT/sim.dll -langversion:9 -nullable:disable -nowarn:$NOWARN \
  $REFS $SRC "$HERE/sim_test.cs" || exit 1
cat > $OUT/sim.runtimeconfig.json <<'J'
{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}
J
cd $OUT && dotnet sim.dll $SIMARGS
